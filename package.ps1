param([string]$Version = '')
$ErrorActionPreference = 'Stop'
if (!$Version) { $Version = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VERSION') -Raw).Trim() }
& (Join-Path $PSScriptRoot 'build.ps1') -Version $Version
& (Join-Path $PSScriptRoot 'test.ps1')
$releaseDir = Join-Path $PSScriptRoot 'release'
New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null
$exePath = Join-Path $PSScriptRoot 'dist/DiskTrawler.exe'
$builtVersion = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exePath).ProductVersion
if ($builtVersion -ne $Version) { throw "Oväntad programversion: $builtVersion" }
$readmePath = Join-Path $releaseDir 'LAS-MIG.txt'
(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'LAS-MIG.txt') -Raw) -replace 'DiskTrawler \d+\.\d+\.\d+', "DiskTrawler $Version" | Set-Content -LiteralPath $readmePath -Encoding utf8
$zipPath = Join-Path $releaseDir 'DiskTrawler-windows-x64.zip'
Compress-Archive -LiteralPath $exePath,$readmePath -DestinationPath $zipPath -Force
Copy-Item -LiteralPath $exePath -Destination (Join-Path $releaseDir 'DiskTrawler.exe') -Force
$checksums = foreach ($fileName in @('DiskTrawler-windows-x64.zip', 'DiskTrawler.exe')) {
    $hash = Get-FileHash -LiteralPath (Join-Path $releaseDir $fileName) -Algorithm SHA256
    '{0}  {1}' -f $hash.Hash.ToLowerInvariant(), $fileName
}
$checksums | Set-Content -LiteralPath (Join-Path $releaseDir 'SHA256SUMS.txt') -Encoding ascii
Write-Host "Klart: DiskTrawler $Version i $releaseDir"
