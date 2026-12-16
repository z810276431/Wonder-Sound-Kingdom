param(
    [string]$UnityPath = 'D:\Unity\Editors\6000.0.62f1\Editor\Unity.exe',
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$results = Join-Path $ProjectRoot 'TestResults'
New-Item -ItemType Directory -Path $results -Force | Out-Null
$log = Join-Path $results ('publish-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log')
$exitCode = 0
Start-Transcript -LiteralPath $log | Out-Null
try {
    if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'Please install PowerShell 7 before using this launcher: https://aka.ms/powershell-release?tag=stable' }
    Set-Location -LiteralPath $ProjectRoot
    Write-Host '奇妙声音王国 · 一键发布' -ForegroundColor Cyan
    Write-Host '将检查、测试和构建当前项目，自动提交全部项目改动、同步到 GitHub 与 Gitee，并发布双平台客户端。'
    Write-Host '请先保存编辑器中的修改，并关闭打开此项目的 Unity 编辑器。'
    foreach ($tool in @('git', 'python')) { $null = Get-Command $tool -ErrorAction Stop }
    if (-not (Test-Path -LiteralPath $UnityPath -PathType Leaf)) { throw ('找不到 Unity，请在 Tools/Start-Release.ps1 中设置 UnityPath，或通过参数指定。当前路径：' + $UnityPath) }
    $cli = Get-Command gh -ErrorAction SilentlyContinue
    $cachedCli = Join-Path $results 'ReleaseTools\bin\gh.exe'
    if ($cli) { $GitHubCli = $cli.Source }
    elseif (Test-Path -LiteralPath $cachedCli -PathType Leaf) { $GitHubCli = $cachedCli }
    else {
        if ($CheckOnly) { throw 'GitHub CLI is missing. Run the launcher normally to download the official portable CLI.' }
        Write-Host '首次运行：下载 GitHub 官方 CLI（仅保存在忽略的 TestResults 目录）。' -ForegroundColor Cyan
        $headers = @{ 'User-Agent' = 'WonderSoundKingdom-release' }
        $release = Invoke-RestMethod -Uri 'https://api.github.com/repos/cli/cli/releases/latest' -Headers $headers
        $asset = @($release.assets | Where-Object { $_.name -match '^gh_[\d.]+_windows_amd64\.zip$' })
        if ($asset.Count -ne 1 -or $asset[0].browser_download_url -notlike 'https://github.com/cli/cli/releases/download/*' -or $asset[0].digest -notmatch '^sha256:[a-fA-F0-9]{64}$') { throw '无法确认官方 CLI 下载文件和 SHA-256。' }
        $download = Join-Path $results ('gh-' + [guid]::NewGuid().ToString('N') + '.zip')
        Invoke-WebRequest -Uri $asset[0].browser_download_url -OutFile $download -Headers $headers
        if ((Get-FileHash -LiteralPath $download -Algorithm SHA256).Hash.ToLowerInvariant() -ne $asset[0].digest.Substring(7).ToLowerInvariant()) { throw 'GitHub CLI 下载校验失败。' }
        Expand-Archive -LiteralPath $download -DestinationPath (Join-Path $results 'ReleaseTools') -Force
        if (-not (Test-Path -LiteralPath $cachedCli -PathType Leaf)) { throw 'GitHub CLI 压缩包缺少 bin/gh.exe。' }
        $GitHubCli = $cachedCli
    }
    & $GitHubCli auth status --hostname github.com
    if ($LASTEXITCODE -ne 0) {
        if ($CheckOnly) { throw 'GitHub CLI is not signed in.' }
        Write-Host '需要首次 GitHub 登录，请按提示在浏览器完成授权。' -ForegroundColor Yellow
        & $GitHubCli auth login --hostname github.com --web --git-protocol https
        if ($LASTEXITCODE -ne 0) { throw 'GitHub 登录未完成。' }
    }
    . (Join-Path $PSScriptRoot 'Release-Auth.ps1')
    if (-not (Test-ReleaseWorkflowScope $GitHubCli)) {
        if ($CheckOnly) { throw 'GitHub 登录缺少 workflow 权限。请正常运行发布入口以补充授权。' }
        Write-Host '本次发布包含 CI 工作流，需要补充 workflow 权限。请在浏览器确认 GitHub 授权。' -ForegroundColor Yellow
        & $GitHubCli auth refresh --hostname github.com --scopes workflow
        if ($LASTEXITCODE -ne 0 -or -not (Test-ReleaseWorkflowScope $GitHubCli)) { throw 'workflow 授权未完成。重新双击脚本可继续使用当前版本号。' }
    }
    $current = (Get-Content -LiteralPath (Join-Path $ProjectRoot 'VERSION') -Raw).Trim()
    $parsed = [version]$current
    $next = '{0}.{1}.{2}' -f $parsed.Major, $parsed.Minor, ($parsed.Build + 1)
    $currentTag = & git -C $ProjectRoot tag -l ('v' + $current)
    if ($LASTEXITCODE -ne 0) { throw '无法读取本地版本标签。' }
    $remoteTag = & $GitHubCli api ('repos/z810276431/Wonder-Sound-Kingdom/git/matching-refs/tags/v' + $current)
    if ($LASTEXITCODE -ne 0) { throw '无法读取远端版本标签。' }
    $currentRemoteTag = @($remoteTag | ConvertFrom-Json) | Where-Object { $_.ref -eq ('refs/tags/v' + $current) }
    if (-not $currentTag -and -not $currentRemoteTag) { $next = $current }
    $releasePages = & $GitHubCli api --paginate --slurp 'repos/z810276431/Wonder-Sound-Kingdom/releases?per_page=100'
    if ($LASTEXITCODE -ne 0) { throw '无法检查已有发布草稿。' }
    $pending = @(foreach ($page in ($releasePages | ConvertFrom-Json)) { foreach ($release in $page) { if ($release.tag_name -eq ('v' + $current) -and $release.draft) { $release } } })
    if ($pending.Count -eq 1) {
        Write-Host ('继续已上传的 ' + $current + ' 草稿：校验原始附件后完成发布，不重新构建或上传。') -ForegroundColor Cyan
        & (Join-Path $PSScriptRoot 'Complete-Release.ps1') -Version $current -GitHubCli $GitHubCli -ProjectRoot $ProjectRoot -CheckOnly:$CheckOnly
        if (-not $?) { throw '草稿继续发布失败。' }
    } elseif ($CheckOnly) {
        & (Join-Path $PSScriptRoot 'Publish-Release.ps1') -ProjectRoot $ProjectRoot -UnityPath $UnityPath -GitHubCli $GitHubCli -PrepareSource -Version $next -ReleaseNotes 'Preflight check only.' -CheckOnly
    } else {
        $version = Read-Host ('发布版本号，直接回车使用 ' + $next)
        if ([string]::IsNullOrWhiteSpace($version)) { $version = $next }
        $version = $version.Trim()
        if ($version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$' -or [version]$version -lt $parsed) { throw '版本号不能小于当前版本，格式为 0.4.2；已有标签的版本不可重复发布。' }
        Write-Host '逐行填写本次更新说明，空行结束（已有对应版本说明时可直接空行复用）：'
        $lines = [System.Collections.Generic.List[string]]::new()
        while ($true) {
            $line = Read-Host
            if ([string]::IsNullOrWhiteSpace($line)) { break }
            $lines.Add($line)
        }
        $notes = $lines -join "`n"
        & (Join-Path $PSScriptRoot 'Publish-Release.ps1') -ProjectRoot $ProjectRoot -UnityPath $UnityPath -GitHubCli $GitHubCli -PrepareSource -Version $version -ReleaseNotes $notes
    }
    if (-not $?) { throw '发布步骤失败，请查看日志。' }
    Write-Host '操作完成。' -ForegroundColor Green
} catch {
    $exitCode = 1
    Write-Host ('操作失败：' + $_.Exception.Message) -ForegroundColor Red
    Write-Host '修复问题后可重试。若已创建标签或上传附件，请先检查 GitHub；脚本不会覆盖已有版本。'
} finally {
    Stop-Transcript | Out-Null
    Write-Host ('日志：' + $log)
}
exit $exitCode
