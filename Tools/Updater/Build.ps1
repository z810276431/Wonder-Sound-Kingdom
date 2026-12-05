param([Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$root = Split-Path -Parent $root
$destination = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $destination -Force | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = @(
    (Join-Path $root 'Assets\_Project\Scripts\Core\UpdatePolicy.cs'),
    (Join-Path $root 'Assets\_Project\Scripts\Core\UpdatePackage.cs'),
    (Join-Path $PSScriptRoot 'UpdateTransaction.cs'),
    (Join-Path $PSScriptRoot 'Program.cs')
)
& $compiler /nologo /warnaserror /target:winexe /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Windows.Forms.dll ('/out:' + (Join-Path $destination 'WonderSoundUpdater.exe')) $sources
if ($LASTEXITCODE -ne 0) { throw 'Updater compilation failed.' }
Write-Output 'Standalone Windows updater ready.'
