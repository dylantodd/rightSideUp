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

function Save-WindowImage {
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
        $path = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Screenshot)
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
    $app = Start-Process -FilePath (Resolve-Path -LiteralPath $Exe).Path -ArgumentList ('"{0}"' -f $pdf) -PassThru
    Invoke-Button NextButton
    $null = Wait-Button NextButton $false
    $null = Wait-Button SaveButton $false
    Invoke-Button RotateRightButton
    $null = Wait-Button SaveButton $true
    if ($Screenshot) {
        try { Save-WindowImage } catch { Write-Warning "Screenshot unavailable: $_" }
    }
    Invoke-Button ResetButton
    $null = Wait-Button SaveButton $false
    Write-Host 'Passed PDF launch, navigation, rotation and reset.'
} finally {
    if ($app -and !$app.HasExited) {
        $app.Kill()
        [void]$app.WaitForExit(5000)
    }
    Remove-Item -LiteralPath $work -Recurse -Force
}
