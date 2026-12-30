param([switch]$Gui)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot 'test-output') | Out-Null
& $compiler /nologo /target:exe /platform:x64 /out:"$PSScriptRoot\test-output\DiskTrawler.Tests.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "$PSScriptRoot\DiskTrawler.cs" "$PSScriptRoot\Appearance.cs"
if ($LASTEXITCODE -ne 0) { throw 'Testkompileringen misslyckades.' }
if ($Gui) {
    & "$PSScriptRoot\test-output\DiskTrawler.Tests.exe" --self-test --render-ui
} else {
    & "$PSScriptRoot\test-output\DiskTrawler.Tests.exe" --self-test
}
if ($LASTEXITCODE -ne 0) { throw 'Testerna misslyckades. Se test-failure.txt.' }
Write-Host 'OK: ritning av små storleksstaplar, skanning, CSV, avbrott, liveuppdatering, navigering, temaväxling, sparat temaval, textkontrast och minsta fönsterstorlek.'
if ($Gui) { Write-Host 'Rendering sparad i test-output\gui-light.png och gui-dark.png.' }
