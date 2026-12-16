param(
    [Parameter(Mandatory)][string]$Version,
    [string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$TargetCommit,
    [string]$GitHubCli = 'gh',
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'GiteeRelease.Common.ps1')
$repository = 'zhao-yuhai/Wonder-Sound-Kingdom'
$apiRoot = 'https://gitee.com/api/v5/repos/' + $repository
if ($Version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$') { throw 'Invalid release version.' }
$ProjectRoot = (Resolve-Path -LiteralPath $ProjectRoot).Path
$tag = 'v' + $Version
$directory = Join-Path $ProjectRoot ('Releases/' + $Version)
$zipName = 'WonderSoundKingdom-' + $Version + '-Windows-x64.zip'
$zip = Join-Path $directory $zipName
$checksum = Join-Path $directory 'SHA256SUMS.txt'
$notesPath = Join-Path $ProjectRoot ('Documentation/Releases/' + $Version + '.md')
foreach ($path in @($zip, $checksum, $notesPath)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw ('Missing Gitee release input: ' + $path) }
}
$chunkLimit = 90L * 1024 * 1024
$zipItem = Get-Item -LiteralPath $zip
$checksumItem = Get-Item -LiteralPath $checksum
if ($zipItem.Length -le 0 -or $zipItem.Length -gt 1073741824 -or $checksumItem.Length -le 0 -or $checksumItem.Length -gt 16384) { throw 'Release asset size is outside the supported range.' }
$zipHash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$checksumHash = (Get-FileHash -LiteralPath $checksum -Algorithm SHA256).Hash.ToLowerInvariant()
if ((Get-Content -LiteralPath $checksum -Raw).Trim() -ne ($zipHash + '  ' + $zipName)) { throw 'Local checksum file does not match the Windows package.' }
$notes = (Get-Content -LiteralPath $notesPath -Raw).TrimEnd()
if ($notes.Contains('<!--WSK-UPDATE-V1|') -or $notes.Contains('<!--WSK-UPDATE-V2|')) { throw 'Release notes already contain an update manifest.' }
if ($CheckOnly) {
    Write-Output ('Local Gitee release inputs are verified for ' + $tag + '. No network writes performed.')
    return
}
$token = $env:GITEE_TOKEN
if ([string]::IsNullOrWhiteSpace($token)) { $token = [Environment]::GetEnvironmentVariable('GITEE_TOKEN', 'User') }
if ([string]::IsNullOrWhiteSpace($token)) {
    $secureToken = Read-Host '请输入 Gitee 项目写入令牌（安全输入，不会显示）' -AsSecureString
    if ($null -eq $secureToken -or $secureToken.Length -eq 0) { throw 'Gitee token was not provided. No release was published.' }
    $tokenPointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureToken)
    try { $token = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($tokenPointer) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($tokenPointer); $secureToken.Dispose() }
}
$parts = Split-GiteePackage $zip $zipName (Join-Path $ProjectRoot ('TestResults/GiteeReleaseParts/' + $Version)) $chunkLimit
$manifest = New-GiteeUpdateManifest $zipName $zipItem.Length $zipHash $checksumItem.Length $checksumHash $parts
$body = $notes + "`n`n" + $manifest
if (-not $TargetCommit) {
    $TargetCommit = (& git -C $ProjectRoot rev-parse HEAD).Trim()
    if ($LASTEXITCODE -ne 0) { throw 'Could not determine the release source commit.' }
}
if ($TargetCommit -notmatch '^[0-9a-fA-F]{40}$') { throw 'Release source must be a full commit SHA.' }

function Invoke-GiteeApi([string]$Uri, [string]$Method = 'GET', [hashtable]$Form = $null, [switch]$AllowNotFound) {
    $request = @{ Uri = $Uri; Method = $Method; TimeoutSec = 180; SkipHttpErrorCheck = $true; Headers = @{ Accept = 'application/json'; 'User-Agent' = 'WonderSoundKingdom-release' } }
    $separator = if ($Uri.Contains('?')) { '&' } else { '?' }
    $request.Uri = $Uri + $separator + 'access_token=' + [uri]::EscapeDataString([string]$token)
    if ($Form) {
        if ($Form.ContainsKey('file')) { $request.Form = @{ file = $Form.file } }
        else { $request.Body = $Form; $request.ContentType = 'application/x-www-form-urlencoded' }
    }
    try { $response = Invoke-WebRequest @request }
    catch { throw 'Gitee API request failed. Check network access and retry; no existing asset was overwritten.' }
    $status = [int]$response.StatusCode
    if ($AllowNotFound -and $status -eq 404) { return $null }
    if ($status -ge 400) { throw ('Gitee API ' + $Method + ' ' + ([Uri]$Uri).AbsolutePath + ' failed with HTTP ' + $status + '. Check repository access and retry; no existing asset was overwritten.') }
    if ([string]::IsNullOrWhiteSpace($response.Content)) { return $null }
    try { return ConvertFrom-Json -InputObject $response.Content }
    catch { throw ('Gitee API returned invalid JSON for HTTP ' + $status + '.') }
}
function Get-GiteeAttachments([long]$ReleaseId) {
    $response = Invoke-GiteeApi ($apiRoot + '/releases/' + $ReleaseId + '/attach_files?per_page=100')
    if ($null -eq $response) { return @() }
    return @($response)
}
function Assert-GiteeStorageQuota([long]$CurrentReleaseId, [object[]]$CurrentFiles) {
    $plannedNames = @($CurrentFiles | ForEach-Object { $_.Name })
    $otherBytes = 0L; $page = 1
    while ($true) {
        $releases = @(Invoke-GiteeApi ($apiRoot + '/releases?per_page=100&page=' + $page))
        foreach ($item in $releases) {
            foreach ($asset in (Get-GiteeAttachments ([long]$item.id))) {
                if ($item.id -eq $CurrentReleaseId -and $asset.name -in $plannedNames) { continue }
                $otherBytes += [long]$asset.size
            }
        }
        if ($releases.Count -lt 100) { break }
        $page++
    }
    $currentBytes = 0L
    foreach ($file in $CurrentFiles) { $currentBytes += [long]$file.Size }
    if ($otherBytes + $currentBytes -gt 1073741824) { throw ('Gitee repository attachment quota would exceed 1 GiB; current releases use ' + $otherBytes + ' bytes and this package needs ' + $currentBytes + ' bytes.') }
}
function Invoke-GiteeGit([string[]]$GitArguments) {
    $previous = @{ Prompt = $env:GIT_TERMINAL_PROMPT; AskPass = $env:GIT_ASKPASS; Token = $env:GITEE_TOKEN; Username = $env:GITEE_GIT_USERNAME }
    $askpass = Join-Path $env:TEMP ('wsk-gitee-askpass-' + [guid]::NewGuid().ToString('N') + '.cmd')
    $script = "@echo off`r`necho %* | findstr /I /C:`"username`" >nul`r`nif not errorlevel 1 (echo %GITEE_GIT_USERNAME%) else (echo %GITEE_TOKEN%)`r`n"
    [IO.File]::WriteAllText($askpass, $script, [Text.Encoding]::ASCII)
    try {
        $env:GIT_TERMINAL_PROMPT = '0'; $env:GIT_ASKPASS = $askpass; $env:GITEE_TOKEN = $token; $env:GITEE_GIT_USERNAME = 'zhao-yuhai'
        $output = & git -C $ProjectRoot -c credential.helper= @GitArguments 2>&1
        $exitCode = $LASTEXITCODE
    } finally {
        foreach ($key in @('Prompt', 'AskPass', 'Token', 'Username')) {
            $name = switch ($key) { Prompt { 'GIT_TERMINAL_PROMPT' } AskPass { 'GIT_ASKPASS' } Token { 'GITEE_TOKEN' } Username { 'GITEE_GIT_USERNAME' } }
            $value = $previous[$key]
            if ($null -eq $value) { Remove-Item ('Env:' + $name) -ErrorAction SilentlyContinue }
            else { Set-Item ('Env:' + $name) -Value $value }
        }
        if (Test-Path -LiteralPath $askpass -PathType Leaf) { Remove-Item -LiteralPath $askpass -Force }
    }
    if ($exitCode -ne 0) { throw ('Gitee Git operation failed: git ' + ($GitArguments -join ' ') + '. Verify the Gitee token has project write access; no existing asset was overwritten.') }
    return $output
}
function Invoke-GitHubGit([string[]]$GitArguments) {
    $ghPath = (Resolve-Path -LiteralPath $GitHubCli).Path
    $helper = '!' + '"' + $ghPath.Replace('\', '/') + '" auth git-credential'
    $output = & git -C $ProjectRoot -c 'url.https://github.com/.insteadOf=git@github.com:' -c credential.helper= -c ('credential.https://github.com.helper=' + $helper) @GitArguments 2>&1
    $exitCode = $LASTEXITCODE
    if ($exitCode -ne 0) { throw ('GitHub source synchronization failed: git ' + ($GitArguments -join ' ') + '. Gitee release is intact; rerun to resume.') }
    return $output
}
function Assert-RemoteAsset([object]$Asset, [long]$ReleaseId, [string]$Name, [string]$Path, [string]$ExpectedHash) {
    if ($Asset.size -ne (Get-Item -LiteralPath $Path).Length -or $Asset.id -le 0) { throw ('Existing Gitee asset does not match local size: ' + $Name + '. Nothing was overwritten.') }
    $tempRoot = Join-Path $ProjectRoot 'TestResults/GiteeReleaseVerification'
    New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
    $temp = Join-Path $tempRoot ([guid]::NewGuid().ToString('N') + '.download')
    try {
        $downloadUri = 'https://gitee.com/' + $repository + '/releases/download/' + [uri]::EscapeDataString($tag) + '/' + [uri]::EscapeDataString($Name)
        Invoke-WebRequest -Uri $downloadUri -OutFile $temp -TimeoutSec 1800 -Headers @{ 'User-Agent' = 'WonderSoundKingdom-release' }
        if ((Get-Item -LiteralPath $temp).Length -ne (Get-Item -LiteralPath $Path).Length -or (Get-FileHash -LiteralPath $temp -Algorithm SHA256).Hash.ToLowerInvariant() -ne $ExpectedHash) {
            throw ('Existing Gitee asset contents do not match local file: ' + $Name + '. Nothing was overwritten.')
        }
    } catch {
        if ($_.Exception.Message -like 'Existing Gitee asset contents*') { throw }
        throw ('Could not verify the existing Gitee asset ' + $Name + '. Nothing was overwritten.')
    } finally {
        $rootFull = [IO.Path]::GetFullPath($tempRoot).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
        $tempFull = [IO.Path]::GetFullPath($temp)
        if ($tempFull.StartsWith($rootFull, [StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $tempFull -PathType Leaf)) { Remove-Item -LiteralPath $tempFull -Force }
    }
}

$giteeRemote = (& git -C $ProjectRoot config --get remote.gitee.url)
$expectedGiteeRemotes = @(('https://gitee.com/' + $repository + '.git'), ('https://gitee.com/' + $repository))
if ($LASTEXITCODE -ne 0 -or $giteeRemote.TrimEnd('/') -notin $expectedGiteeRemotes) { throw 'The gitee remote must point to https://gitee.com/zhao-yuhai/Wonder-Sound-Kingdom.git.' }
$localHead = (& git -C $ProjectRoot rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $localHead -notmatch '^[0-9a-fA-F]{40}$') { throw 'Could not determine local main commit.' }
& git -C $ProjectRoot merge-base --is-ancestor $TargetCommit $localHead
if ($LASTEXITCODE -ne 0) { throw 'The release tag commit must be an ancestor of local main.' }
$giteeBranch = Invoke-GiteeGit @('ls-remote', 'gitee', 'refs/heads/main')
if ($giteeBranch) {
    $giteeHead = (($giteeBranch | Select-Object -First 1).ToString() -split '\s+')[0]
    Invoke-GiteeGit @('fetch', 'gitee', 'main') | Out-Null
    & git -C $ProjectRoot merge-base --is-ancestor $giteeHead $localHead
    if ($LASTEXITCODE -ne 0) { throw 'Gitee main contains commits not present in local main. Merge gitee/main before publishing.' }
}
$remoteTagLines = Invoke-GiteeGit @('ls-remote', 'gitee', ('refs/tags/' + $tag), ('refs/tags/' + $tag + '^{}'))
$remoteTagCommit = $null
foreach ($line in $remoteTagLines) {
    $columns = ($line.ToString() -split '\s+')
    if ($columns.Count -ge 2 -and $columns[1] -eq ('refs/tags/' + $tag + '^{}')) { $remoteTagCommit = $columns[0] }
    elseif ($columns.Count -ge 2 -and $columns[1] -eq ('refs/tags/' + $tag) -and -not $remoteTagCommit) { $remoteTagCommit = $columns[0] }
}
if ($remoteTagCommit) {
    if ($remoteTagCommit -ne $TargetCommit) { throw ('Gitee already has a different tag for ' + $tag + '. Nothing was overwritten.') }
}
& git -C $ProjectRoot merge-base --is-ancestor $TargetCommit HEAD
if ($LASTEXITCODE -ne 0) { throw 'The release tag commit is not an ancestor of local main.' }
& git -C $ProjectRoot show-ref --verify --quiet ('refs/tags/' + $tag)
$localTagExit = $LASTEXITCODE
if ($localTagExit -eq 0) {
    $localTagCommit = (Invoke-GiteeGit @('rev-parse', ('refs/tags/' + $tag + '^{}'))).Trim()
    if ($localTagCommit -ne $TargetCommit) { throw ('Local release tag resolves to a different source commit than ' + $TargetCommit + '.') }
} elseif ($localTagExit -eq 1) {
    & git -C $ProjectRoot tag -a $tag $TargetCommit -m ('Release ' + $Version)
    if ($LASTEXITCODE -ne 0) { throw ('Could not create the local release tag ' + $tag + '.') }
} else {
    throw ('Could not inspect the local release tag ' + $tag + '.')
}
if (-not $remoteTagCommit) { Invoke-GiteeGit @('push', 'gitee', ('refs/tags/' + $tag + ':refs/tags/' + $tag)) | Out-Null }
Invoke-GiteeGit @('push', 'gitee', ($localHead + ':refs/heads/main')) | Out-Null

$files = @($parts | ForEach-Object { @{ Name = $_.Name; Path = $_.Path; Size = $_.Size; Hash = $_.Hash } }) + @(@{ Name = 'SHA256SUMS.txt'; Path = $checksum; Size = $checksumItem.Length; Hash = $checksumHash })
$releaseUri = $apiRoot + '/releases/tags/' + [uri]::EscapeDataString($tag)
try { $release = Invoke-GiteeApi $releaseUri -AllowNotFound }
catch {
    $status = Get-HttpStatus $_
    if ($status -eq 404) { $release = $null }
    else { throw }
}
Assert-GiteeStorageQuota $(if ($release) { [long]$release.id } else { 0L }) $files
if ($null -eq $release) {
    $form = @{ access_token = $token; tag_name = $tag; name = '奇妙声音王国 ' + $Version; body = $body; target_commitish = $TargetCommit; prerelease = 'true' }
    $release = Invoke-GiteeApi ($apiRoot + '/releases') 'POST' $form
}
if ($null -eq $release -or $release.id -le 0 -or $release.tag_name -ne $tag -or -not [string]$release.body -or ([string]$release.body).IndexOf($manifest, [StringComparison]::Ordinal) -lt 0) {
    throw ('Gitee release metadata does not match ' + $tag + '. No existing release was overwritten.')
}
$releaseId = [long]$release.id
$assetsUri = $apiRoot + '/releases/' + $releaseId + '/attach_files'
$assets = Get-GiteeAttachments $releaseId
foreach ($file in $files) {
    $matches = @($assets | Where-Object { $_.name -eq $file.Name })
    if ($matches.Count -gt 1) { throw ('Gitee has duplicate assets named ' + $file.Name + '. Inspect the release manually.') }
    if ($matches.Count -eq 1) {
        Assert-RemoteAsset $matches[0] $releaseId $file.Name $file.Path $file.Hash
        continue
    }
    $upload = @{ access_token = $token; file = (Get-Item -LiteralPath $file.Path) }
    $uploaded = Invoke-GiteeApi $assetsUri 'POST' $upload
    if ($null -eq $uploaded -or $uploaded.id -le 0 -or $uploaded.name -ne $file.Name -or $uploaded.size -ne (Get-Item -LiteralPath $file.Path).Length) { throw ('Gitee did not confirm the uploaded asset ' + $file.Name + '.') }
    $assets = Get-GiteeAttachments $releaseId
    $matches = @($assets | Where-Object { $_.name -eq $file.Name })
    if ($matches.Count -ne 1) { throw ('Gitee asset listing is inconsistent after upload: ' + $file.Name + '.') }
    Assert-RemoteAsset $matches[0] $releaseId $file.Name $file.Path $file.Hash
}
if ($release.prerelease) {
    $null = Invoke-GiteeApi ($apiRoot + '/releases/' + $releaseId) 'PATCH' @{
        access_token = $token
        tag_name = $release.tag_name
        name = $release.name
        body = $release.body
        target_commitish = $release.target_commitish
        prerelease = 'false'
    }
}
$published = Invoke-GiteeApi ($apiRoot + '/releases/' + $releaseId)
if ($published.tag_name -ne $tag -or $published.prerelease -or ([string]$published.body).IndexOf($manifest, [StringComparison]::Ordinal) -lt 0) { throw 'Could not confirm the Gitee release is final. Inspect it before retrying.' }
$assets = Get-GiteeAttachments $releaseId
foreach ($file in $files) {
    $matches = @($assets | Where-Object { $_.name -eq $file.Name })
    if ($matches.Count -ne 1) { throw ('Could not confirm published Gitee asset: ' + $file.Name) }
    Assert-RemoteAsset $matches[0] $releaseId $file.Name $file.Path $file.Hash
}
$manifestPath = Join-Path $ProjectRoot 'Updates/latest.json'
$publicManifest = New-GiteePublicUpdateManifest $Version $notes $zipName $zipItem.Length $zipHash $checksumItem.Length $checksumHash $parts
New-Item -ItemType Directory -Path (Split-Path -Parent $manifestPath) -Force | Out-Null
[IO.File]::WriteAllText($manifestPath, $publicManifest + "`n", [Text.UTF8Encoding]::new($false))
& git -C $ProjectRoot add -- Updates/latest.json
if ($LASTEXITCODE -ne 0) { throw 'Could not stage the public Gitee update manifest.' }
& git -C $ProjectRoot diff --cached --quiet
if ($LASTEXITCODE -eq 1) {
    & git -C $ProjectRoot commit -m ('Update Gitee manifest ' + $tag)
    if ($LASTEXITCODE -ne 0) { throw 'Could not commit the public Gitee update manifest.' }
} elseif ($LASTEXITCODE -ne 0) { throw 'Could not inspect staged Gitee manifest changes.' }
$manifestCommit = (& git -C $ProjectRoot rev-parse HEAD).Trim()
Invoke-GiteeGit @('push', 'gitee', ($manifestCommit + ':refs/heads/main')) | Out-Null
Invoke-GitHubGit @('push', 'origin', ($manifestCommit + ':refs/heads/main')) | Out-Null
Write-Output ('Published and SHA-256 verified Gitee release ' + $tag)
Write-Output ('https://gitee.com/' + $repository + '/releases/tag/' + $tag)
