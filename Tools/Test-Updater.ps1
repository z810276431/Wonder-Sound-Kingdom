param([string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $ProjectRoot).Path
$output = Join-Path $root 'TestResults\UpdaterTests'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$files = @('Assets\_Project\Scripts\Core\UpdatePolicy.cs','Assets\_Project\Scripts\Core\UpdatePackage.cs','Tools\Updater\UpdateTransaction.cs','Tools\Updater\UpdaterTests.cs') | ForEach-Object { Join-Path $root $_ }
$exe = Join-Path $output 'UpdaterTests.exe'
& $compiler /nologo /warnaserror /target:exe /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll ('/out:' + $exe) $files
if ($LASTEXITCODE -ne 0) { throw 'Updater tests did not compile.' }
$fixture = Join-Path $output ([Guid]::NewGuid().ToString('N'))
& $exe $fixture | Tee-Object -FilePath (Join-Path $root 'TestResults\updater-tests.txt')
if ($LASTEXITCODE -ne 0) { throw 'Updater regression failed.' }
