param(
    [Parameter(Mandatory)][string]$Version,
    [string]$GitHubCli = 'gh',
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$GiteePublisher = (Join-Path $PSScriptRoot 'Publish-GiteeRelease.ps1'),
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$') { throw 'Invalid release version.' }
$repository = 'z810276431/Wonder-Sound-Kingdom'
$tag = 'v' + $Version
function Invoke-ReleaseApi {
    & $GitHubCli api @args
    if ($LASTEXITCODE -ne 0) { throw 'GitHub release request failed. Inspect the existing release before retrying.' }
}
# The tags endpoint does not find draft releases. Search all pages, then use the release ID.
$pages = (Invoke-ReleaseApi --paginate --slurp ('repos/' + $repository + '/releases?per_page=100')) | ConvertFrom-Json
$matches = @(foreach ($page in $pages) { foreach ($release in $page) { if ($release.tag_name -eq $tag) { $release } } })
if ($matches.Count -ne 1 -or $matches[0].id -le 0) { throw ('Expected one existing release for ' + $tag + '. No release was created or uploaded.') }
$endpoint = 'repos/' + $repository + '/releases/' + $matches[0].id
$draft = (Invoke-ReleaseApi $endpoint) | ConvertFrom-Json
if ($draft.tag_name -ne $tag -or $draft.prerelease) { throw 'Unexpected release tag or prerelease state.' }
$directory = Join-Path $ProjectRoot ('Releases/' + $Version)
$zipName = 'WonderSoundKingdom-' + $Version + '-Windows-x64.zip'
foreach ($name in @($zipName, 'SHA256SUMS.txt')) {
    $localPath = Join-Path $directory $name
    if (-not (Test-Path -LiteralPath $localPath -PathType Leaf)) { throw ('Missing original release file: ' + $localPath) }
    $assets = @($draft.assets | Where-Object { $_.name -eq $name })
    $hash = (Get-FileHash -LiteralPath $localPath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($assets.Count -ne 1 -or $assets[0].digest -ne ('sha256:' + $hash) -or $assets[0].size -ne (Get-Item -LiteralPath $localPath).Length) { throw ('Uploaded asset verification failed: ' + $name + '. Nothing was published or overwritten.') }
}
$zipHash = (Get-FileHash -LiteralPath (Join-Path $directory $zipName) -Algorithm SHA256).Hash.ToLowerInvariant()
if ((Get-Content -LiteralPath (Join-Path $directory 'SHA256SUMS.txt') -Raw).Trim() -ne ($zipHash + '  ' + $zipName)) { throw 'Checksum file disagrees with the original ZIP.' }
if ($CheckOnly) { Write-Output ('Verified existing release ' + $tag + ', ID ' + $draft.id + '. No publication performed.'); return }
$targetCommit = (& git -C $ProjectRoot rev-parse ($tag + '^{}')).Trim()
if ($LASTEXITCODE -ne 0 -or $targetCommit -notmatch '^[0-9a-fA-F]{40}$') { throw 'Could not resolve the release tag to a source commit.' }
& $GiteePublisher -Version $Version -ProjectRoot $ProjectRoot -TargetCommit $targetCommit -GitHubCli $GitHubCli
if (-not $?) { throw 'Gitee release did not finish. The GitHub release remains a draft and can be resumed after fixing the Gitee error.' }
if ($draft.draft) {
    $null = Invoke-ReleaseApi --method PATCH $endpoint -F draft=false -f make_latest=true
}
$published = (Invoke-ReleaseApi $endpoint) | ConvertFrom-Json
if ($published.draft -or $published.prerelease -or $published.tag_name -ne $tag) { throw 'Could not confirm publication. Inspect GitHub before retrying.' }
Write-Output ('Published and verified ' + $tag)
Write-Output $published.html_url
