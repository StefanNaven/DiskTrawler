param([string]$OutputName = 'DiskTrawler.exe', [string]$Version = '')
$ErrorActionPreference = 'Stop'
if (!$Version) { $Version = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VERSION') -Raw).Trim() }
if ($Version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$' -or @($Version.Split('.') | Where-Object { [long]$_ -gt 65534 }).Count) { throw 'Version ska vara major.minor.patch, med delar mellan 0 och 65534.' }
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path (Join-Path $PSScriptRoot 'dist') | Out-Null
$icon = Join-Path $PSScriptRoot 'assets/DiskTrawler.ico'
if (!(Test-Path -LiteralPath $icon)) { & (Join-Path $PSScriptRoot 'tools/build-icon.ps1') }
$metadata = Join-Path $PSScriptRoot 'dist/Version.g.cs'
@"
[assembly: System.Reflection.AssemblyVersion("$Version.0")]
[assembly: System.Reflection.AssemblyFileVersion("$Version.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("$Version")]
"@ | Set-Content -LiteralPath $metadata -Encoding utf8
$manifest = Join-Path $PSScriptRoot 'dist/app.manifest'
(Get-Content -LiteralPath (Join-Path $PSScriptRoot 'app.manifest') -Raw) -replace '(<assemblyIdentity version=")[^"]+', "`${1}$Version.0" | Set-Content -LiteralPath $manifest -Encoding utf8
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /win32manifest:"$manifest" /win32icon:"$icon" "/resource:$icon,DiskTrawler.AppIcon" /out:"$PSScriptRoot\dist\$OutputName" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "$PSScriptRoot\DiskTrawler.cs" "$PSScriptRoot\Appearance.cs" "$metadata"
if ($LASTEXITCODE -ne 0) { throw 'Kompileringen misslyckades.' }
Write-Host "Klart: dist\$OutputName"
