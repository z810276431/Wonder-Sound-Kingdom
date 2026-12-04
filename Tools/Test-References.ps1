param(
    [Parameter(Mandatory = $true)][string]$ReferenceRoot,
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot)
)
# Supplemental API compilation only. This does not import or run the Unity project.
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$standardDirectory = Join-Path $ReferenceRoot 'netstandard\ref\netstandard2.1'
$unityDirectory = Join-Path $ReferenceRoot 'unity-references\ref\net48'
$standardReferences = @(Get-ChildItem -LiteralPath $standardDirectory -Filter '*.dll' | ForEach-Object { '/r:' + $_.FullName })
$unityReferences = @(Get-ChildItem -LiteralPath $unityDirectory -Filter '*.dll' | Where-Object { $_.Name -like 'UnityEngine*' -or $_.Name -like 'Unity.InputSystem-*' -or $_.Name -like 'Unity.TextMeshPro-*' } | ForEach-Object { '/r:' + $_.FullName })
$sources = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets\_Project\Scripts') -Filter '*.cs' -Recurse | ForEach-Object { $_.FullName })
$output = Join-Path $ProjectRoot 'TestResults'
New-Item -ItemType Directory -Path $output -Force | Out-Null
& $compiler /noconfig /nologo /warnaserror /target:library /nostdlib ('/out:' + (Join-Path $output 'WonderSound.Runtime.ReferenceCheck.dll')) $standardReferences $unityReferences $sources
if ($LASTEXITCODE -ne 0) { throw 'Supplemental reference compilation failed.' }
Write-Output 'PASS: runtime/core compilation against Unity reference assemblies. This is not an editor build or runtime test.'
