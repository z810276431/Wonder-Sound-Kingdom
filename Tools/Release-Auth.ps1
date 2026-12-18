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

function Get-GitHubReleasesByTag([string]$GitHubCli, [string]$Repository, [string]$Tag) {
    # Ask gh's jq filter for only fields used by the release flow. This avoids
    # deserializing every release's potentially large metadata in PowerShell.
    $tagJson = ConvertTo-Json -InputObject $Tag -Compress
    $filter = '.[] | select(.tag_name == ' + $tagJson + ') | [.id, .draft] | @tsv'
    $endpoint = 'repos/' + $Repository + '/releases?per_page=100'
    for ($attempt = 1; $attempt -le 2; $attempt++) {
        $lines = @(& $GitHubCli api --paginate --jq $filter $endpoint 2>&1)
        $apiExitCode = $LASTEXITCODE
        if ($apiExitCode -eq 0) { break }
        if ($attempt -lt 2) { Start-Sleep -Milliseconds 250 }
    }
    if ($apiExitCode -ne 0) { throw '无法检查 GitHub 发布记录。' }

    $releases = [System.Collections.Generic.List[object]]::new()
    foreach ($line in $lines) {
        if ([string]::IsNullOrWhiteSpace([string]$line)) { continue }
        $fields = ([string]$line) -split "`t", 2
        if ($fields.Count -ne 2 -or $fields[0] -notmatch '^[1-9]\d*$' -or $fields[1] -notin @('true', 'false')) {
            throw 'GitHub returned an invalid release summary.'
        }
        $releases.Add([pscustomobject]@{ id = [long]$fields[0]; draft = ($fields[1] -eq 'true') })
    }
    return $releases.ToArray()
}
