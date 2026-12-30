$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
New-Item -ItemType Directory -Force -Path (Join-Path $root 'dist') | Out-Null
$builder = Join-Path $root 'dist/IconBuilder.exe'
& $compiler /nologo /target:exe /main:IconBuilder /out:$builder /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'IconBuilder.cs') (Join-Path $root 'DiskTrawler.cs') (Join-Path $root 'Appearance.cs')
if ($LASTEXITCODE -ne 0) { throw 'Ikonverktyget kunde inte byggas.' }
& $builder (Join-Path $root 'assets/DiskTrawler.ico')
if ($LASTEXITCODE -ne 0) { throw 'Ikonen kunde inte skapas.' }
