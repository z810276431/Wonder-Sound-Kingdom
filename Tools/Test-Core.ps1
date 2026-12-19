param([string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'The Windows .NET Framework C# compiler is required.' }
$output = Join-Path $ProjectRoot 'TestResults'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$files = @(Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets\_Project\Scripts\Core') -Filter '*.cs' | ForEach-Object { $_.FullName })
$files += Join-Path $ProjectRoot 'Assets\_Project\Tests\EditMode\CoreScenarios.cs'
$files += Join-Path $ProjectRoot 'Assets\_Project\Tests\EditMode\RegionScenarios.cs'
$files += Join-Path $ProjectRoot 'Assets\_Project\Tests\EditMode\LearningScenarios.cs'
$files += Join-Path $ProjectRoot 'Assets\_Project\Tests\EditMode\StoryWorkshopScenarios.cs'
$files += Join-Path $ProjectRoot 'Tools\CoreTestRunner.cs'
$exe = Join-Path $output 'CoreTests.exe'
& $compiler /nologo /warnaserror /target:exe /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/out:$exe" $files
if ($LASTEXITCODE -ne 0) { throw 'Core compilation failed.' }
& $exe (Join-Path $ProjectRoot 'Assets\_Project\Resources\Content.json') | Tee-Object -FilePath (Join-Path $output 'core-tests.txt')
if ($LASTEXITCODE -ne 0) { throw 'Core tests failed.' }
