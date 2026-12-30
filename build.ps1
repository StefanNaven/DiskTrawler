param([string]$OutputName = 'DiskTrawler.exe')
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot 'dist') | Out-Null
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /win32manifest:"$PSScriptRoot\app.manifest" /out:"$PSScriptRoot\dist\$OutputName" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "$PSScriptRoot\DiskTrawler.cs" "$PSScriptRoot\Appearance.cs"
if ($LASTEXITCODE -ne 0) { throw 'Kompileringen misslyckades.' }
Write-Host "Klart: dist\$OutputName"
