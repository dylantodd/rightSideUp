# Run on an interactive Windows desktop. No clicks or keyboard focus required.
param([Parameter(Mandatory)][string]$Exe, [string]$Screenshot)
$ErrorActionPreference = 'Stop'

# Some pwsh installations do not include the WPF desktop assemblies.
try {
    Add-Type -AssemblyName WindowsBase, UIAutomationClient, UIAutomationTypes
    if ([Threading.Thread]::CurrentThread.GetApartmentState() -ne 'STA') { throw 'STA required' }
} catch {
    if ($PSVersionTable.PSEdition -ne 'Core' -or !$IsWindows) { throw }
    $options = @('-NoProfile', '-NonInteractive', '-STA', '-File', $PSCommandPath, '-Exe', $Exe)
    if ($Screenshot) { $options += @('-Screenshot', $Screenshot) }
    & "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" @options
    if ($LASTEXITCODE) { throw 'Windows desktop smoke test failed.' }
    return
}

function Wait-Button([string]$Id, [bool]$Enabled) {
    $condition = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::AutomationIdProperty, $Id)
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $state = 'no window'
    while ($timer.Elapsed.TotalSeconds -lt 12) {
        Start-Sleep -Milliseconds 100
        $app.Refresh()
        if ($app.HasExited) { throw "App exited with code $($app.ExitCode) waiting for $Id" }
        if (!$app.MainWindowHandle.ToInt64()) { continue }
        $state = "title '$($app.MainWindowTitle)'"
        if (!$app.MainWindowTitle.Contains('Field Notes.pdf')) { continue }
        $window = [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
        $button = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
        if (!$button) { $state += ', control missing'; continue }
        $state += ", enabled=$($button.Current.IsEnabled)"
        if ($button.Current.IsEnabled -eq $Enabled) { return $button }
    }
    throw "Timed out waiting for $Id enabled=$Enabled ($state)"
}

function Invoke-Button([string]$Id) {
    $button = Wait-Button $Id $true
    $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Wait-Page([string]$Title, [int]$Page, [int]$Degrees) {
    $expected = "Page $Page of 2, rotation adjustment $Degrees degrees"
    $condition = [Windows.Automation.PropertyCondition]::new(
        [Windows.Automation.AutomationElement]::AutomationIdProperty, 'Paper')
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $actual = 'not rendered'
    while ($timer.Elapsed.TotalSeconds -lt 15) {
        Start-Sleep -Milliseconds 125
        $app.Refresh()
        if ($app.HasExited) { throw "Viewer exited while rendering $expected" }
        if (!$app.MainWindowHandle.ToInt64() -or !$app.MainWindowTitle.Contains($Title)) {
            if ($Title -eq 'Field Notes - upright.pdf') {
                $popup = [Smoke.Dialog]::GetLastActivePopup($owner)
                if ($popup -ne [IntPtr]::Zero -and $popup -ne $owner) {
                    $window = [Windows.Automation.AutomationElement]::FromHandle($popup)
                    $actual = $window.Current.Name
                }
            }
            continue
        }
        $window = [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
        $image = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
        if (!$image) { continue }
        $actual = $image.Current.Name
        if ($actual -eq $expected -and $image.Current.BoundingRectangle.Width -gt 10) { return }
    }
    throw "Expected $expected in $Title. Got $actual in $($app.MainWindowTitle)."
}

function Confirm-Save {
    # Owned common dialogs may be nested under the main UIA element, rather
    # than appearing as children of the desktop. Follow this app's owner chain.
    Add-Type -Name Dialog -Namespace Smoke -MemberDefinition @'
[DllImport("user32.dll")]
public static extern IntPtr GetLastActivePopup(IntPtr owner);
[DllImport("user32.dll")]
public static extern IntPtr GetDlgItem(IntPtr dialog, int id);
[DllImport("user32.dll")]
public static extern bool PostMessage(IntPtr window, uint message, IntPtr command, IntPtr control);
'@
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $state = 'no popup'
    while ($timer.Elapsed.TotalSeconds -lt 15) {
        Start-Sleep -Milliseconds 150
        $hwnd = [Smoke.Dialog]::GetLastActivePopup($owner)
        if ($hwnd -eq [IntPtr]::Zero -or $hwnd -eq $owner) { continue }
        $dialog = [Windows.Automation.AutomationElement]::FromHandle($hwnd)
        $state = "popup '$($dialog.Current.Name)'"
        if ($dialog.Current.ProcessId -ne $app.Id -or $dialog.Current.Name -ne 'Save a new PDF') { continue }
        $handle = [Smoke.Dialog]::GetDlgItem($hwnd, 1)
        # The shell's native default button may not expose UIA InvokePattern.
        # Ask this dialog to execute IDOK without relying on keyboard focus.
        if (!$dialog.Current.IsEnabled) { continue }
        Start-Sleep -Milliseconds 350
        if (![Smoke.Dialog]::PostMessage($hwnd, 0x0111, [IntPtr]1, $handle)) {
            throw 'Unable to confirm the sample output path.'
        }
        Write-Host 'Confirmed the native Save dialog for the sample.'
        return
    }
    throw "Save dialog did not become ready ($state)."
}

function Save-WindowImage([string]$Target) {
    Add-Type -AssemblyName System.Drawing
    Add-Type -Name Window -Namespace Smoke -MemberDefinition @'
[DllImport("user32.dll")]
public static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
'@
    Start-Sleep -Milliseconds 500
    $window = [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
    $bounds = $window.Current.BoundingRectangle
    $image = [Drawing.Bitmap]::new([int]$bounds.Width, [int]$bounds.Height, [Drawing.Imaging.PixelFormat]::Format24bppRgb)
    try {
        $graphics = [Drawing.Graphics]::FromImage($image)
        try {
            $dc = $graphics.GetHdc()
            try {
                if (![Smoke.Window]::PrintWindow($app.MainWindowHandle, $dc, 2)) { throw 'PrintWindow failed' }
            } finally { $graphics.ReleaseHdc($dc) }
        } finally { $graphics.Dispose() }
        $path = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Target)
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
        $image.Save($path, [Drawing.Imaging.ImageFormat]::Png)
    } finally { $image.Dispose() }
}

$work = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString())
[void][IO.Directory]::CreateDirectory($work)
$pdf = Join-Path $work 'Field Notes.pdf'
$app = $null
try {
    & "$PSScriptRoot/Fixture.ps1" -Path $pdf
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $app = Start-Process -FilePath (Resolve-Path -LiteralPath $Exe).Path -ArgumentList ('"{0}"' -f $pdf) -PassThru
    $hash = (Get-FileHash -LiteralPath $pdf).Hash
    Wait-Page 'Field Notes.pdf' 1 0
    $clock.Stop()
    $app.Refresh()
    Write-Host ("First page observed after {0} ms (includes UI automation). Working set {1:N1} MiB, private bytes {2:N1} MiB." -f $clock.ElapsedMilliseconds, ($app.WorkingSet64 / 1MB), ($app.PrivateMemorySize64 / 1MB))
    Invoke-Button NextButton
    Wait-Page 'Field Notes.pdf' 2 0
    $null = Wait-Button NextButton $false
    $null = Wait-Button SaveButton $false
    Invoke-Button RotateRightButton
    Wait-Page 'Field Notes.pdf' 2 90
    $null = Wait-Button SaveButton $true
    if ($Screenshot) {
        try { Save-WindowImage $Screenshot } catch { Write-Warning "Screenshot unavailable: $_" }
        Invoke-Button ThemeButton
        Invoke-Button FitButton
        Wait-Page 'Field Notes.pdf' 2 90
        $alternate = [IO.Path]::ChangeExtension($Screenshot, 'Alternate.png')
        try { Save-WindowImage $alternate } catch { Write-Warning "Screenshot unavailable: $_" }
        Invoke-Button FitButton
        Wait-Page 'Field Notes.pdf' 2 90
    }
    Invoke-Button ResetButton
    $null = Wait-Button SaveButton $false
    Wait-Page 'Field Notes.pdf' 2 0
    Invoke-Button RotateRightButton
    Wait-Page 'Field Notes.pdf' 2 90
    $owner = $app.MainWindowHandle
    Invoke-Button SaveButton
    Confirm-Save
    Wait-Page 'Field Notes - upright.pdf' 2 0
    if (!(Test-Path -LiteralPath (Join-Path $work 'Field Notes - upright.pdf'))) { throw 'Missing output' }
    if ($hash -ne (Get-FileHash -LiteralPath $pdf).Hash) { throw 'Original was altered' }
    Write-Host 'Passed launch, rendering, navigation, rotation, reset, save copy and reopen.'
} finally {
    if ($app -and !$app.HasExited) {
        $app.Kill()
        [void]$app.WaitForExit(5000)
    }
    Remove-Item -LiteralPath $work -Recurse -Force
}
