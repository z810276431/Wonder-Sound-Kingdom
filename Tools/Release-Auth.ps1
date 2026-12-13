# Shared by the interactive launcher and the non-interactive publisher.
function Test-ReleaseWorkflowScope([string]$GitHubCli) {
    # Inspect response headers only; never request or print the credential itself.
    $headers = & $GitHubCli api --include user --jq empty
    if ($LASTEXITCODE -ne 0) { throw '无法检查 GitHub 发布权限。' }
    $scopeHeader = @($headers | Where-Object { $_ -match '^X-OAuth-Scopes:' })
    # Fine-grained tokens do not expose OAuth scopes; GitHub enforces their repository permissions.
    if ($scopeHeader.Count -eq 0) { return $true }
    $scopes = ($scopeHeader[0] -replace '^X-OAuth-Scopes:\s*', '') -split ',\s*'
    return 'workflow' -in $scopes
}
