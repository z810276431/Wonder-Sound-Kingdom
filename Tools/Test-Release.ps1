param([string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
$root = Join-Path $ProjectRoot ('TestResults\ReleaseTests\' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root -Force | Out-Null
$publisher = Join-Path $ProjectRoot 'Tools\Publish-Release.ps1'
. (Join-Path $PSScriptRoot 'Release-Auth.ps1')
$previousFixture = $env:WSK_RELEASE_FIXTURE
$previousFailure = $env:WSK_RELEASE_FAILURE
function Assert-Release([bool]$Condition, [string]$Message) { if (-not $Condition) { throw $Message } }
function Fixture-Git([string]$Directory, [string[]]$Arguments) {
    $output = & git -C $Directory @Arguments
    if ($LASTEXITCODE -ne 0) { throw ('Fixture git failed: ' + ($Arguments -join ' ')) }
    return $output
}
function New-ReleaseFixture([string]$Name) {
    $directory = Join-Path $root $Name
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    $remote = Join-Path $directory 'remote.git'
    $null = & git init --bare --quiet $remote
    if ($LASTEXITCODE -ne 0) { throw 'Could not create local bare fixture.' }
    $work = Join-Path $directory 'work'
    New-Item -ItemType Directory -Path $work | Out-Null
    $null = Fixture-Git $work @('init', '--quiet', '-b', 'main')
    $null = Fixture-Git $work @('config', 'user.name', 'Release test')
    $null = Fixture-Git $work @('config', 'user.email', 'release-test@example.invalid')
    $official = 'https://github.com/z810276431/Wonder-Sound-Kingdom.git'
    $null = Fixture-Git $work @('remote', 'add', 'origin', 'git@github.com:z810276431/Wonder-Sound-Kingdom.git')
    # Every fetch/push goes to this local bare repository, never GitHub.
    $null = Fixture-Git $work @('config', '--add', ('url.' + $remote.Replace('\', '/') + '.insteadOf'), $official)
    $null = Fixture-Git $work @('config', '--add', ('url.' + $remote.Replace('\', '/') + '.insteadOf'), 'git@github.com:z810276431/Wonder-Sound-Kingdom.git')
    $null = Fixture-Git $work @('config', 'protocol.allow', 'never')
    $null = Fixture-Git $work @('config', 'protocol.file.allow', 'always')
    New-Item -ItemType Directory -Path (Join-Path $work 'Tools'), (Join-Path $work 'Documentation\Releases'), (Join-Path $work 'Assets') | Out-Null
    Set-Content -LiteralPath (Join-Path $work 'VERSION') -Value '0.4.1'
    Set-Content -LiteralPath (Join-Path $work '.gitignore') -Value "TestResults/`nBuilds/`n/Releases/`ncalls.txt`npublished"
    Set-Content -LiteralPath (Join-Path $work 'game.txt') -Value 'original'
    foreach ($name in @('Test-Core.ps1', 'Test-Updater.ps1', 'Test-GiteeRelease.ps1')) {
        Set-Content -LiteralPath (Join-Path $work ('Tools\' + $name)) -Value @'
param($ProjectRoot)
Add-Content -LiteralPath (Join-Path $env:WSK_RELEASE_FIXTURE 'calls.txt') -Value $MyInvocation.MyCommand.Name
if ($env:WSK_RELEASE_FAILURE -eq $MyInvocation.MyCommand.Name) { throw 'Deliberate verification failure.' }
'@
    }
    Set-Content -LiteralPath (Join-Path $work 'Tools\Unity.ps1') -Value @'
param($Mode, $UnityPath, $ProjectRoot, $OutputDirectory)
Add-Content -LiteralPath (Join-Path $env:WSK_RELEASE_FIXTURE 'calls.txt') -Value ('Unity-' + $Mode)
if ($Mode -eq 'Build') {
    foreach ($file in @('WonderSoundKingdom.exe','UnityPlayer.dll','WonderSoundKingdom_Data\globalgamemanagers','UpdateTools\WonderSoundUpdater.exe')) {
        $path = Join-Path $OutputDirectory $file
        New-Item -ItemType Directory -Path (Split-Path -Parent $path) -Force | Out-Null
        Set-Content -LiteralPath $path -Value 'Fixture game file'
    }
    Copy-Item -LiteralPath (Join-Path $ProjectRoot 'VERSION') -Destination (Join-Path $OutputDirectory 'WonderSoundKingdom.version')
} elseif ($Mode -eq 'Test') {
    $scene = Join-Path $ProjectRoot 'Assets/InitTestScene11111111-2222-3333-4444-555555555555.unity'
    Set-Content -LiteralPath $scene -Value "%YAML 1.1`nm_SceneGUID: 00000000000000000000000000000000"
    Set-Content -LiteralPath ($scene + '.meta') -Value 'generated fixture'
}
'@
    Set-Content -LiteralPath (Join-Path $work 'Tools\validate_assets.py') -Value 'print("Fixture asset check passed")'
    Set-Content -LiteralPath (Join-Path $directory 'Unity.exe') -Value 'Fixture only; never executed'
    $null = Fixture-Git $work @('add', '.')
    $null = Fixture-Git $work @('commit', '--quiet', '-m', 'Fixture initial source')
    $null = Fixture-Git $work @('push', '--quiet', '-u', 'origin', 'main')
    return $work
}
$cli = Join-Path $root 'gh-fixture.ps1'
Set-Content -LiteralPath $cli -Value @'
$global:LASTEXITCODE = 0
Add-Content -LiteralPath (Join-Path $env:WSK_RELEASE_FIXTURE 'calls.txt') -Value ('gh ' + ($args -join ' '))
if ($args[0] -eq 'api') {
    if ($args -contains 'user') {
        if ($env:WSK_RELEASE_FAILURE -eq 'scope') { 'X-OAuth-Scopes: repo, read:org' }
        else { 'X-OAuth-Scopes: repo, workflow' }
        return
    }
    if ($args[1] -eq 'repos/z810276431/Wonder-Sound-Kingdom') { '{"permissions":{"push":true}}'; return }
    if ($args -contains '--jq') {
        if ($env:WSK_RELEASE_FAILURE -eq 'release-list') { $global:LASTEXITCODE = 1; '{"message":"Deliberate release-list failure."}'; return }
        $retryMarker = Join-Path (Join-Path $env:WSK_RELEASE_FIXTURE '.git') 'release-list-failed-once'
        if ($env:WSK_RELEASE_FAILURE -eq 'release-list-once' -and -not (Test-Path -LiteralPath $retryMarker)) {
            Set-Content -LiteralPath $retryMarker -Value 'failed once'
            $global:LASTEXITCODE = 1; '{"message":"Deliberate transient release-list failure."}'; return
        }
        if ($args -notcontains 'repos/z810276431/Wonder-Sound-Kingdom/releases?per_page=100') { $global:LASTEXITCODE = 1; '{"message":"Unexpected release-list endpoint."}'; return }
        $filterIndex = [array]::IndexOf($args, '--jq')
        $filter = [string]$args[$filterIndex + 1]
        $tagMatch = [regex]::Match($filter, 'tag_name == "([^"]+)"')
        $isDraft = -not (Test-Path -LiteralPath (Join-Path $env:WSK_RELEASE_FIXTURE 'published'))
        if ($tagMatch.Success -and $tagMatch.Groups[1].Value -eq 'v0.4.2') { '123' + "`t" + $isDraft.ToString().ToLowerInvariant() }
        return
    }
    $assets = @(Get-ChildItem -LiteralPath (Join-Path $env:WSK_RELEASE_FIXTURE 'Releases\0.4.2') -File | ForEach-Object {
        @{ name = $_.Name; size = $_.Length; digest = 'sha256:' + (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() }
    })
    if ($env:WSK_RELEASE_FAILURE -eq 'digest') { $assets[0].digest = 'sha256:incorrect' }
    if (($args -join ' ') -match '/releases/tags/') { $global:LASTEXITCODE = 1; throw 'Draft tag endpoint returns HTTP 404.' }
    if ($args -contains 'PATCH') { Set-Content -LiteralPath (Join-Path $env:WSK_RELEASE_FIXTURE 'published') -Value 'published' }
    $release = @{ id = 123; tag_name = 'v0.4.2'; html_url = 'https://github.com/z810276431/Wonder-Sound-Kingdom/releases/tag/v0.4.2'; draft = -not (Test-Path -LiteralPath (Join-Path $env:WSK_RELEASE_FIXTURE 'published')); prerelease = $false; assets = $assets }
    if ($args -contains '--slurp') { ConvertTo-Json -InputObject @(,@($release)) -Depth 6 -Compress }
    else { $release | ConvertTo-Json -Depth 5 -Compress }
}
'@
$giteePublisher = Join-Path $root 'gitee-fixture.ps1'
Set-Content -LiteralPath $giteePublisher -Value @'
param($Version, $ProjectRoot, $TargetCommit, $GitHubCli)
Add-Content -LiteralPath (Join-Path $env:WSK_RELEASE_FIXTURE 'calls.txt') -Value ('gitee ' + $Version + ' ' + $TargetCommit)
if ($env:WSK_RELEASE_FAILURE -eq 'GiteeRelease') { throw 'Deliberate Gitee publication failure.' }
'@
function Run-Fixture([string]$Work, [switch]$CheckOnly) {
    $env:WSK_RELEASE_FIXTURE = $Work
    & $publisher -ProjectRoot $Work -UnityPath (Join-Path (Split-Path $Work -Parent) 'Unity.exe') -GitHubCli $cli -GiteePublisher $giteePublisher -PrepareSource -Version '0.4.2' -ReleaseNotes 'Fixture release notes.' -CheckOnly:$CheckOnly
}
try {
    $env:WSK_RELEASE_FAILURE = ''
    $work = New-ReleaseFixture 'success'
    $env:WSK_RELEASE_FIXTURE = $work
    $releaseSummaries = @(Get-GitHubReleasesByTag $cli 'z810276431/Wonder-Sound-Kingdom' 'v0.4.2')
    Assert-Release ($releaseSummaries.Count -eq 1 -and $releaseSummaries[0].id -eq 123 -and $releaseSummaries[0].draft) 'Filtered GitHub release lookup returned the wrong draft summary.'
    Assert-Release (@(Get-GitHubReleasesByTag $cli 'z810276431/Wonder-Sound-Kingdom' 'v0.4.1').Count -eq 0) 'Filtered GitHub release lookup returned an unrelated tag.'
    $env:WSK_RELEASE_FAILURE = 'release-list-once'
    $retriedSummaries = @(Get-GitHubReleasesByTag $cli 'z810276431/Wonder-Sound-Kingdom' 'v0.4.2')
    Assert-Release ($retriedSummaries.Count -eq 1 -and $retriedSummaries[0].id -eq 123) 'Transient GitHub release lookup failure was not retried.'
    $env:WSK_RELEASE_FAILURE = 'release-list'
    $rejected = $false
    try { Get-GitHubReleasesByTag $cli 'z810276431/Wonder-Sound-Kingdom' 'v0.4.2' | Out-Null } catch { $rejected = $true }
    Assert-Release $rejected 'GitHub release lookup failure was not propagated.'
    $env:WSK_RELEASE_FAILURE = ''
    $before = Fixture-Git $work @('rev-parse', 'HEAD')
    Run-Fixture $work -CheckOnly
    Assert-Release ((Fixture-Git $work @('rev-parse', 'HEAD')) -eq $before) 'Preflight changed HEAD.'
    Assert-Release ((Get-Content -LiteralPath (Join-Path $work 'VERSION') -Raw).Trim() -eq '0.4.1') 'Preflight changed VERSION.'
    Assert-Release (-not (Test-Path -LiteralPath (Join-Path $work 'Releases'))) 'Preflight packaged a release.'
    Run-Fixture $work
    Assert-Release (-not (Test-Path -LiteralPath (Join-Path $work 'Assets/InitTestScene11111111-2222-3333-4444-555555555555.unity'))) 'Generated Unity test scene was not cleaned before committing.'
    Assert-Release (-not (Test-Path -LiteralPath (Join-Path $work 'Assets/InitTestScene11111111-2222-3333-4444-555555555555.unity.meta'))) 'Generated Unity test scene metadata was not cleaned before committing.'
    Assert-Release ((Fixture-Git $work @('show', 'HEAD:VERSION')) -eq '0.4.2') 'Release version was not committed.'
    Assert-Release (((Fixture-Git $work @('show', 'HEAD:Documentation/Releases/0.4.2.md')) -join "`n") -match 'Fixture release notes') 'Release notes were not committed.'
    Assert-Release ((Fixture-Git $work @('rev-parse', 'HEAD')) -eq (Fixture-Git $work @('rev-parse', 'origin/main'))) 'Release commit not pushed.'
    Assert-Release ((Fixture-Git $work @('rev-parse', 'v0.4.2^{}')) -eq (Fixture-Git $work @('rev-parse', 'HEAD'))) 'Tag does not match release source.'
    Assert-Release (Test-Path -LiteralPath (Join-Path $work 'published')) 'Verified release was not published.'
    $calls = Get-Content -LiteralPath (Join-Path $work 'calls.txt')
    Assert-Release (($calls -join "`n") -match 'Test-Core.ps1\nTest-Updater.ps1\nTest-GiteeRelease.ps1\nUnity-Test\nUnity-Build') 'Verification order changed.'
    $rejected = $false
    try { Run-Fixture $work } catch { $rejected = $true }
    Assert-Release $rejected 'Existing version was overwritten.'
    Write-Output 'PASS preflight, version/notes, verification order, source commit/push, package/digest, draft publication and duplicate refusal'
    foreach ($failure in @('scope', 'Test-Core.ps1', 'digest', 'GiteeRelease')) {
        $work = New-ReleaseFixture $failure.Replace('.', '-')
        $env:WSK_RELEASE_FAILURE = $failure
        $rejected = $false
        try { Run-Fixture $work } catch { $rejected = $true }
        Assert-Release $rejected ('Failure was not propagated: ' + $failure)
        Assert-Release (-not (Test-Path -LiteralPath (Join-Path $work 'published'))) ('Release published after failure: ' + $failure)
        if ($failure -eq 'scope') {
            Assert-Release (-not ((Get-Content -LiteralPath (Join-Path $work 'calls.txt') -Raw) -match 'Test-Core.ps1|Unity-')) 'Missing workflow permission was detected after tests started.'
            Assert-Release ((Get-Content -LiteralPath (Join-Path $work 'VERSION') -Raw).Trim() -eq '0.4.1') 'Missing workflow permission changed VERSION.'
        }
        if ($failure -eq 'Test-Core.ps1') {
            Assert-Release (-not (Fixture-Git $work @('tag', '-l', 'v0.4.2'))) 'Failed tests created a tag.'
            Assert-Release ((Fixture-Git $work @('show', 'HEAD:VERSION')) -eq '0.4.1') 'Failed tests committed source.'
        }
        Write-Output ('PASS failure stops publication: ' + $failure)
        if ($failure -eq 'Test-Core.ps1') {
            $env:WSK_RELEASE_FAILURE = ''
            Run-Fixture $work
            Assert-Release (Test-Path -LiteralPath (Join-Path $work 'published')) 'Retry with the same version failed after fixing verification.'
            Write-Output 'PASS retry after verification failure reuses the prepared version'
        }
    }
    $env:WSK_RELEASE_FAILURE = ''
    $env:WSK_RELEASE_FIXTURE = $work
    & (Join-Path $PSScriptRoot 'Complete-Release.ps1') -Version '0.4.2' -GitHubCli $cli -ProjectRoot $work -CheckOnly
    Assert-Release (-not (Test-Path -LiteralPath (Join-Path $work 'published'))) 'CheckOnly published an existing draft.'
    & (Join-Path $PSScriptRoot 'Complete-Release.ps1') -Version '0.4.2' -GitHubCli $cli -ProjectRoot $work -GiteePublisher $giteePublisher
    Assert-Release (Test-Path -LiteralPath (Join-Path $work 'published')) 'Existing draft could not resume.'
    & (Join-Path $PSScriptRoot 'Complete-Release.ps1') -Version '0.4.2' -GitHubCli $cli -ProjectRoot $work -GiteePublisher $giteePublisher
    Write-Output 'PASS existing draft verification, resume and already-published verification'
    Write-Output 'RESULT: release integration fixtures passed; no real Gitee or GitHub release created.'
} finally {
    $env:WSK_RELEASE_FIXTURE = $previousFixture
    $env:WSK_RELEASE_FAILURE = $previousFailure
}
