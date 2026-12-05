param(
    [ValidateSet('Prepare', 'Test', 'Build')][string]$Mode = 'Test',
    [string]$UnityPath = 'D:\Unity\Editors\6000.0.62f1\Editor\Unity.exe',
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
if ($OutputDirectory) { $env:WONDERSOUND_BUILD_OUTPUT = [IO.Path]::GetFullPath($OutputDirectory) }
if (-not (Test-Path -LiteralPath $UnityPath -PathType Leaf)) {
    throw 'Unity editor was not found. Install Unity 6000.0.62f1 with Windows Build Support, or pass -UnityPath with the full path to Unity.exe.'
}
$ProjectRoot = (Resolve-Path -LiteralPath $ProjectRoot).Path
$results = Join-Path $ProjectRoot 'TestResults'
New-Item -ItemType Directory -Path $results -Force | Out-Null
function Invoke-UnityStep([string]$Name, [string[]]$ExtraArguments) {
    $log = Join-Path $results ($Name + '.log')
    $arguments = @('-batchmode', '-projectPath', ('"{0}"' -f $ProjectRoot), '-logFile', ('"{0}"' -f $log)) + $ExtraArguments
    $process = Start-Process -FilePath $UnityPath -ArgumentList $arguments -WindowStyle Hidden -PassThru
    $process.WaitForExit()
    if ($process.ExitCode -ne 0) { throw ('Unity step {0} failed with code {1}. See {2}' -f $Name, $process.ExitCode, $log) }
}
if ($Mode -eq 'Build') {
    & (Join-Path $PSScriptRoot 'Updater\Build.ps1') -OutputDirectory (Join-Path $ProjectRoot 'TestResults\UpdaterBuild')
    if (-not $?) { throw 'Updater build failed.' }
    Invoke-UnityStep 'build-windows' @('-executeMethod', 'WonderSound.Editor.ProjectSetup.BuildWindows', '-quit')
    $buildRoot = if ($env:WONDERSOUND_BUILD_OUTPUT) { $env:WONDERSOUND_BUILD_OUTPUT } else { Join-Path $ProjectRoot 'Builds\Windows' }
    $builtGame = Join-Path $buildRoot 'WonderSoundKingdom.exe'
    if (-not (Test-Path -LiteralPath $builtGame)) { throw 'Unity returned without producing the Windows executable.' }
    Write-Output ('Windows game: ' + $builtGame)
} else {
    Invoke-UnityStep 'prepare' @('-executeMethod', 'WonderSound.Editor.ProjectSetup.Prepare', '-quit')
    if ($Mode -eq 'Test') {
        foreach ($platform in @('EditMode', 'PlayMode')) {
            $xmlPath = Join-Path $results ($platform + '.xml')
            if (Test-Path -LiteralPath $xmlPath) { Remove-Item -LiteralPath $xmlPath }
            Invoke-UnityStep $platform @('-runTests', '-testPlatform', $platform, '-testResults', ('"{0}"' -f $xmlPath))
            if (-not (Test-Path -LiteralPath $xmlPath)) { throw ('No test report produced for ' + $platform) }
            [xml]$report = Get-Content -LiteralPath $xmlPath -Raw
            if ([int]$report.'test-run'.total -le 0 -or [int]$report.'test-run'.failed -gt 0 -or $report.'test-run'.result -ne 'Passed') {
                throw ('The ' + $platform + ' report was empty or did not pass. See ' + $xmlPath)
            }
            Write-Output ('{0}: {1} tests passed.' -f $platform, $report.'test-run'.passed)
        }
    }
}
