param(
    [string]$UnityPath = 'D:\Unity\Editors\6000.0.62f1\Editor\Unity.exe',
    [string]$GitHubCli = 'gh',
    [string]$GiteePublisher = (Join-Path $PSScriptRoot 'Publish-GiteeRelease.ps1'),
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [switch]$PrepareSource,
    [string]$Version,
    [string]$ReleaseNotes,
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
$ProjectRoot = (Resolve-Path -LiteralPath $ProjectRoot).Path
$repository = 'z810276431/Wonder-Sound-Kingdom'
. (Join-Path $PSScriptRoot 'Release-Auth.ps1')
function Invoke-Git {
    # Use the same GitHub CLI credentials as the release API, including SSH origins.
    $helper = '!"' + $GitHubCli.Replace('\', '/') + '" auth git-credential'
    $output = & git -C $ProjectRoot -c 'url.https://github.com/.insteadOf=git@github.com:' -c credential.helper= -c ('credential.https://github.com.helper=' + $helper) @args 2>&1
    $gitExit = $LASTEXITCODE
    $messages = @($output | ForEach-Object { $_.ToString() })
    foreach ($line in $output) { if ($line -is [System.Management.Automation.ErrorRecord]) { Write-Host $line.ToString() } else { Write-Output $line } }
    if ($gitExit -ne 0) { throw (('Git command failed: ' + ($args -join ' ')) + "`n" + ($messages -join "`n")) }
}
function Invoke-GitHub {
    & $GitHubCli @args
    if ($LASTEXITCODE -ne 0) { throw ('GitHub command failed: ' + ($args -join ' ') + '. Inspect GitHub before retrying; the request may have reached the server.') }
}
function Invoke-ProjectStep([string]$Script, [hashtable]$Parameters) {
    Write-Host ('Running ' + $Script) -ForegroundColor Cyan
    & (Join-Path $ProjectRoot $Script) @Parameters
    if (-not $?) { throw ('Project step failed: ' + $Script) }
}
$currentVersion = (Get-Content -LiteralPath (Join-Path $ProjectRoot 'VERSION') -Raw).Trim()
if (-not $Version) { $Version = $currentVersion }
if ($Version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$') { throw 'Version must be a stable major.minor.patch number.' }
if ($PrepareSource -and [version]$Version -lt [version]$currentVersion) { throw 'Choose VERSION or a greater version. Existing tags cannot be replaced.' }
if (-not $PrepareSource -and $Version -ne $currentVersion) { throw 'Use -PrepareSource to change VERSION automatically.' }
$tag = 'v' + $Version
$notes = Join-Path $ProjectRoot ('Documentation\Releases\' + $Version + '.md')
if (-not (Test-Path -LiteralPath $notes) -and [string]::IsNullOrWhiteSpace($ReleaseNotes)) { throw 'Provide release notes before publishing.' }
if (-not (Test-Path -LiteralPath $UnityPath -PathType Leaf)) { throw 'Unity editor is missing. Pass -UnityPath with the path to Unity.exe.' }
$null = Get-Command git -ErrorAction Stop
$null = Get-Command python -ErrorAction Stop
$null = Get-Command $GitHubCli -ErrorAction Stop
$branch = Invoke-Git branch --show-current
if ($branch -ne 'main') { throw 'Switch to main before publishing.' }
$origin = Invoke-Git config --get remote.origin.url
if ($origin -notin @("git@github.com:$repository.git", "https://github.com/$repository.git", "https://github.com/$repository")) { throw 'origin must point to the official Wonder-Sound-Kingdom repository.' }
$conflicts = Invoke-Git diff --name-only --diff-filter=U
if ($conflicts) { throw 'Resolve merge conflicts before publishing.' }
$null = Invoke-Git var GIT_AUTHOR_IDENT
Invoke-GitHub auth status --hostname github.com
if (-not (Test-ReleaseWorkflowScope $GitHubCli)) { throw 'GitHub 登录缺少 workflow 权限。请双击发布游戏.cmd，按浏览器提示补充授权后重试；不需要更改版本号。' }
$access = (Invoke-GitHub api ('repos/' + $repository)) | ConvertFrom-Json
if (-not $access.permissions.push) { throw 'The signed-in GitHub account cannot publish to this repository.' }
$existingTag = Invoke-Git tag -l $tag
$remoteTag = Invoke-Git ls-remote origin ('refs/tags/' + $tag)
if ($existingTag -or $remoteTag) { throw 'This version tag already exists. Choose a new version; published versions are never replaced.' }
$releaseDirectory = Join-Path $ProjectRoot ('Releases\' + $Version)
$zipName = 'WonderSoundKingdom-' + $Version + '-Windows-x64.zip'
$zip = Join-Path $releaseDirectory $zipName
if (Test-Path -LiteralPath $zip) { throw ('A package already exists: ' + $zip + '. Inspect the previous attempt before retrying.') }
$status = Invoke-Git status --porcelain
if (-not $PrepareSource -and $status) { throw 'Commit the reviewed source first, or use the double-click launcher to prepare and commit it automatically.' }
if ($CheckOnly) { Write-Output ('Preflight passed for ' + $tag + '. No files changed or release published.'); return }
Invoke-Git fetch origin main
Invoke-Git merge-base --is-ancestor origin/main HEAD
if ($PrepareSource) {
    Set-Content -LiteralPath (Join-Path $ProjectRoot 'VERSION') -Value $Version -Encoding utf8
    if (-not [string]::IsNullOrWhiteSpace($ReleaseNotes)) {
        Set-Content -LiteralPath $notes -Value ("# 奇妙声音王国 $Version`n`n" + $ReleaseNotes.Trim() + "`n") -Encoding utf8
    }
    Write-Host 'Current project changes will be included in the release commit:' -ForegroundColor Yellow
    Invoke-Git status --short
}
Invoke-ProjectStep 'Tools\Test-Core.ps1' @{ ProjectRoot = $ProjectRoot }
Invoke-ProjectStep 'Tools\Test-Updater.ps1' @{ ProjectRoot = $ProjectRoot }
Invoke-ProjectStep 'Tools\Test-GiteeRelease.ps1' @{ ProjectRoot = $ProjectRoot }
& python (Join-Path $ProjectRoot 'Tools\validate_assets.py')
if ($LASTEXITCODE -ne 0) { throw 'Offline asset validation failed.' }
Invoke-ProjectStep 'Tools\Unity.ps1' @{ Mode = 'Test'; UnityPath = $UnityPath; ProjectRoot = $ProjectRoot }
# Unity Test Framework leaves an empty InitTestScene fixture in Assets. Do not
# accidentally include that generated scene in the release commit.
$assetsRoot = [IO.Path]::GetFullPath((Join-Path $ProjectRoot 'Assets')).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
foreach ($scene in Get-ChildItem -LiteralPath (Join-Path $ProjectRoot 'Assets') -Filter 'InitTestScene*.unity' -File) {
    if ($scene.Name -notmatch '^InitTestScene[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\.unity$') { continue }
    if ($scene.DirectoryName + [IO.Path]::DirectorySeparatorChar -ne $assetsRoot) { continue }
    $text = Get-Content -LiteralPath $scene.FullName -Raw
    if ($text -notmatch '(?m)^\s*m_SceneGUID: 0{32}\s*$') { continue }
    $meta = $scene.FullName + '.meta'
    Remove-Item -LiteralPath $scene.FullName -Force
    if (Test-Path -LiteralPath $meta -PathType Leaf) { Remove-Item -LiteralPath $meta -Force }
}
$build = Join-Path $ProjectRoot ('Builds\Windows-' + $Version)
Invoke-ProjectStep 'Tools\Unity.ps1' @{ Mode = 'Build'; UnityPath = $UnityPath; ProjectRoot = $ProjectRoot; OutputDirectory = $build }
$marker = Join-Path $build 'WonderSoundKingdom.version'
foreach ($file in @('WonderSoundKingdom.exe', 'UnityPlayer.dll', 'WonderSoundKingdom_Data\globalgamemanagers', 'UpdateTools\WonderSoundUpdater.exe', 'WonderSoundKingdom.version')) {
    if (-not (Test-Path -LiteralPath (Join-Path $build $file) -PathType Leaf)) { throw ('Missing game file: ' + $file) }
}
if ((Get-Content -LiteralPath $marker -Raw).Trim() -ne $Version) { throw 'Built game version disagrees with VERSION.' }
Invoke-Git diff --check
if ($PrepareSource) {
    Invoke-Git add --all -- .
    if (Invoke-Git diff --cached --name-only) { Invoke-Git commit -m ('Release ' + $Version) }
    Invoke-Git push origin HEAD:main
}
$status = Invoke-Git status --porcelain
if ($status) { throw 'Source changed during verification. Review changes and retry.' }
$commit = Invoke-Git rev-parse HEAD
$remote = Invoke-Git ls-remote origin refs/heads/main
if (-not $remote -or ($remote -split '\s+')[0] -ne $commit) { throw 'The current commit must match origin/main before publishing.' }
New-Item -ItemType Directory -Path $releaseDirectory -Force | Out-Null
Compress-Archive -Path (Join-Path $build '*') -DestinationPath $zip -CompressionLevel Optimal
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$checksum = Join-Path $releaseDirectory 'SHA256SUMS.txt'
($hash + '  ' + $zipName) | Set-Content -LiteralPath $checksum -Encoding ascii
Invoke-Git tag -a $tag $commit -m ('Release ' + $Version)
Invoke-Git push origin $tag
Invoke-GitHub release create $tag $zip $checksum --repo $repository --verify-tag --draft --title ('奇妙声音王国 ' + $Version) --notes-file $notes
& (Join-Path $PSScriptRoot 'Complete-Release.ps1') -Version $Version -GitHubCli $GitHubCli -ProjectRoot $ProjectRoot -GiteePublisher $GiteePublisher
if (-not $?) { throw 'Could not complete the uploaded release. Use the launcher to resume the existing draft.' }
