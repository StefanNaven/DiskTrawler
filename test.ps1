param([switch]$Gui)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$icon = Join-Path $PSScriptRoot 'assets/DiskTrawler.ico'
if (!(Test-Path -LiteralPath $icon)) { & (Join-Path $PSScriptRoot 'tools/build-icon.ps1') }
New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot 'test-output') | Out-Null
& $compiler /nologo /target:exe /platform:x64 "/resource:$icon,DiskTrawler.AppIcon" /win32icon:"$icon" /out:"$PSScriptRoot\test-output\DiskTrawler.Tests.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "$PSScriptRoot\DiskTrawler.cs" "$PSScriptRoot\Appearance.cs"
if ($LASTEXITCODE -ne 0) { throw 'Testkompileringen misslyckades.' }
if ($Gui) {
    & "$PSScriptRoot\test-output\DiskTrawler.Tests.exe" --self-test --render-ui
} else {
    & "$PSScriptRoot\test-output\DiskTrawler.Tests.exe" --self-test
}
if ($LASTEXITCODE -ne 0) {
    $failurePath = Join-Path (Get-Location) 'test-failure.txt'
    if (Test-Path -LiteralPath $failurePath) { Write-Host (Get-Content -LiteralPath $failurePath -Raw) }
    throw 'Testerna misslyckades. Se test-failure.txt.'
}
Write-Host 'OK: navigeringsstress, osynliga trädnoder, ikonresurser, layout vid 100–200 %, små storleksstaplar, skanning, CSV, avbrott, liveuppdatering, teman och textkontrast.'
if ($Gui) { Write-Host 'Rendering sparad i test-output\gui-light.png och gui-dark.png.' }
