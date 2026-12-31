# Run with Windows PowerShell 5.1 or PowerShell 7 and the .NET 10 SDK.
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    dotnet build src/RightSideUp.csproj -c Release
    if ($LASTEXITCODE -ne 0) { throw 'RightSideUp build failed.' }

    $bin = 'src/bin/Release/net48'
    $out = Join-Path $PSScriptRoot 'artifacts/RightSideUp'
    $zip = Join-Path $PSScriptRoot 'artifacts/RightSideUp-Windows.zip'
    New-Item -ItemType Directory -Path $out -Force | Out-Null
    # Skip PDFsharp's standalone demos, embedded sample fonts, charts and barcodes.
    $extras = 'PdfSharp.Quality.dll', 'PdfSharp.Snippets.dll', 'PdfSharp.WPFonts.dll',
        'PdfSharp.Charting.dll', 'PdfSharp.BarCodes.dll'
    $files = Copy-Item -Path "$bin/RightSideUp.exe", "$bin/RightSideUp.exe.config",
        "$bin/*.dll", 'LICENSE', 'THIRD-PARTY-NOTICES.txt' -Exclude $extras -Destination $out -PassThru

    # Preserve the notices supplied by shipped NuGet packages once per unique text.
    $assets = Get-Content src/obj/project.assets.json -Raw -Encoding UTF8 | ConvertFrom-Json
    $notices = Join-Path $out 'THIRD-PARTY-NOTICES.txt'
    $seen = @{}
    foreach ($pkg in $assets.targets.net48.PSObject.Properties) {
        if (!($pkg.Value.runtime.PSObject.Properties.Name -like '*.dll')) { continue }
        $path = Join-Path $assets.project.restore.packagesPath $assets.libraries.($pkg.Name).path
        $notice = Join-Path $path 'THIRD-PARTY-NOTICES.TXT'
        if (!(Test-Path -LiteralPath $notice)) { continue }
        $hash = (Get-FileHash -LiteralPath $notice).Hash
        if ($seen[$hash]) { continue }
        $seen[$hash] = $true
        [IO.File]::AppendAllText($notices, "`n`n$($pkg.Name)`n`n" + [IO.File]::ReadAllText($notice))
    }

    $sample = Join-Path $out "Field Notes.pdf"
    & "$PSScriptRoot/tests/Fixture.ps1" -Path $sample
    $files += Get-Item -LiteralPath $sample

    # Only include generated files. Keep symbols and any local documents out of the ZIP.
    Compress-Archive -LiteralPath $files.FullName -DestinationPath $zip -Force
    Write-Host "Built $zip"
}
finally {
    Pop-Location
}
