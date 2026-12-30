$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build.ps1')
& (Join-Path $PSScriptRoot 'test.ps1')
$releaseDir = Join-Path $PSScriptRoot 'release'
New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null
$exePath = Join-Path $PSScriptRoot 'dist/DiskTrawler.exe'
$version = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exePath).ProductVersion
if ($version -ne '0.1.0') { throw "Oväntad programversion: $version" }
$zipPath = Join-Path $releaseDir 'DiskTrawler-windows-x64.zip'
Compress-Archive -LiteralPath $exePath,(Join-Path $PSScriptRoot 'LAS-MIG.txt') -DestinationPath $zipPath -Force
Copy-Item -LiteralPath $exePath -Destination (Join-Path $releaseDir 'DiskTrawler.exe') -Force
$checksums = foreach ($fileName in @('DiskTrawler-windows-x64.zip', 'DiskTrawler.exe')) {
    $hash = Get-FileHash -LiteralPath (Join-Path $releaseDir $fileName) -Algorithm SHA256
    '{0}  {1}' -f $hash.Hash.ToLowerInvariant(), $fileName
}
$checksums | Set-Content -LiteralPath (Join-Path $releaseDir 'SHA256SUMS.txt') -Encoding ascii
Write-Host "Klart: DiskTrawler $version i $releaseDir"
