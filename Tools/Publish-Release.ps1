param(
    [string]$UnityPath = 'D:\Unity\Editors\6000.0.62f1\Editor\Unity.exe',
    [string]$GitHubCli = 'gh',
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot)
)
$ErrorActionPreference = 'Stop'
$ProjectRoot = (Resolve-Path -LiteralPath $ProjectRoot).Path
$version = (Get-Content -LiteralPath (Join-Path $ProjectRoot 'VERSION') -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'VERSION must be a stable major.minor.patch number.' }
$tag = 'v' + $version
$repository = 'z810276431/Wonder-Sound-Kingdom'
$notes = Join-Path $ProjectRoot ('Documentation\Releases\' + $version + '.md')
if (-not (Test-Path -LiteralPath $notes)) { throw 'Write the release notes for this version first.' }
& $GitHubCli auth status --hostname github.com
if ($LASTEXITCODE -ne 0) { throw 'Sign in with gh auth login before publishing.' }
$status = git -C $ProjectRoot status --porcelain
if ($LASTEXITCODE -ne 0 -or $status) { throw 'Commit the reviewed source before publishing a version.' }
$commit = (git -C $ProjectRoot rev-parse HEAD).Trim()
$remote = git -C $ProjectRoot ls-remote origin refs/heads/main
if ($LASTEXITCODE -ne 0 -or -not $remote.StartsWith($commit)) { throw 'Push the current commit to origin/main first.' }
& (Join-Path $ProjectRoot 'Tools\Unity.ps1') -Mode Test -UnityPath $UnityPath -ProjectRoot $ProjectRoot
if (-not $?) { throw 'Unity verification failed.' }
$build = Join-Path $ProjectRoot ('Builds\Windows-' + $version)
& (Join-Path $ProjectRoot 'Tools\Unity.ps1') -Mode Build -UnityPath $UnityPath -ProjectRoot $ProjectRoot -OutputDirectory $build
if (-not $?) { throw 'Windows build failed.' }
$releaseDirectory = Join-Path $ProjectRoot ('Releases\' + $version)
New-Item -ItemType Directory -Path $releaseDirectory -Force | Out-Null
$zipName = 'WonderSoundKingdom-' + $version + '-Windows-x64.zip'
$zip = Join-Path $releaseDirectory $zipName
if (Test-Path -LiteralPath $zip) { throw 'A package already exists for this version. Verify it or choose a new version; existing release files are not overwritten automatically.' }
Compress-Archive -Path (Join-Path $build '*') -DestinationPath $zip -CompressionLevel Optimal
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$checksum = Join-Path $releaseDirectory 'SHA256SUMS.txt'
($hash + '  ' + $zipName) | Set-Content -LiteralPath $checksum -Encoding ascii
$existingTag = git -C $ProjectRoot tag -l $tag
if ($existingTag) { throw 'The version tag already exists. Release a new version instead of replacing it.' }
git -C $ProjectRoot tag -a $tag -m ('Release ' + $version)
if ($LASTEXITCODE -ne 0) { throw 'Could not create release tag.' }
git -C $ProjectRoot push origin $tag
if ($LASTEXITCODE -ne 0) { throw 'Could not push release tag.' }
& $GitHubCli release create $tag $zip $checksum --repo $repository --verify-tag --draft --title ('奇妙声音王国 ' + $version) --notes-file $notes
if ($LASTEXITCODE -ne 0) { throw 'Release creation/upload failed. Inspect the draft in GitHub before retrying.' }
& $GitHubCli release edit $tag --repo $repository --draft=false --latest
if ($LASTEXITCODE -ne 0) { throw 'Assets were uploaded, but publishing the draft failed.' }
Write-Output ('Published ' + $tag + ' with a verified Windows package and checksums.')
