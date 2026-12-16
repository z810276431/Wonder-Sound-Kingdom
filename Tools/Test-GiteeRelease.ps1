param([string]$ProjectRoot = (Split-Path -Parent $PSScriptRoot))
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'GiteeRelease.Common.ps1')
$testRoot = Join-Path $ProjectRoot ('TestResults/GiteeReleaseTests/' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testRoot -Force | Out-Null
try {
    $tokens = $null; $parseErrors = $null
    [System.Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'Publish-GiteeRelease.ps1'), [ref]$tokens, [ref]$parseErrors) | Out-Null
    if ($parseErrors.Count -gt 0) { throw 'Gitee publisher has PowerShell syntax errors.' }
    $zip = Join-Path $testRoot 'fixture.zip'
    $bytes = New-Object byte[] (2MB + 17)
    for ($i = 0; $i -lt $bytes.Length; $i++) { $bytes[$i] = [byte]($i % 251) }
    [IO.File]::WriteAllBytes($zip, $bytes)
    $zipName = 'WonderSoundKingdom-0.4.4-Windows-x64.zip'
    $parts = Split-GiteePackage $zip $zipName (Join-Path $testRoot 'parts') 1MB
    if ($parts.Count -ne 3 -or ($parts | Measure-Object -Property Size -Sum).Sum -ne $bytes.Length) { throw 'Package splitting lost or mis-sized data.' }
    foreach ($part in $parts) {
        if ($part.Size -gt 1MB -or (Get-FileHash -LiteralPath $part.Path -Algorithm SHA256).Hash.ToLowerInvariant() -ne $part.Hash) { throw ('Invalid split part: ' + $part.Name) }
    }
    $zipHash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    $checksumHash = ('b' * 64)
    $manifest = New-GiteeUpdateManifest $zipName $bytes.Length $zipHash 10 $checksumHash $parts
    if ($manifest -notmatch '^<!--WSK-UPDATE-V2\|WonderSoundKingdom-0\.4\.4-Windows-x64\.zip\|2097169\|[a-f0-9]{64}\|10\|b{64}\|3\|') { throw 'Manifest does not match the legacy Gitee release description contract.' }
    $public = New-GiteePublicUpdateManifest '0.4.4' 'Fixture notes.' $zipName $bytes.Length $zipHash 10 $checksumHash $parts | ConvertFrom-Json
    if ($public.tag_name -ne 'v0.4.4' -or $public.prerelease -or $public.releaseUrl -ne 'https://gitee.com/zhao-yuhai/Wonder-Sound-Kingdom/releases/tag/v0.4.4' -or $public.parts.Count -ne $parts.Count -or $public.checksumUrl -notlike 'https://gitee.com/zhao-yuhai/Wonder-Sound-Kingdom/releases/download/v0.4.4/SHA256SUMS.txt') { throw 'Public manifest does not match the anonymous Unity client contract.' }
    if ($public.parts[0].url -ne ('https://gitee.com/zhao-yuhai/Wonder-Sound-Kingdom/releases/download/v0.4.4/' + $parts[0].Name)) { throw 'Public package part URL is not the expected Gitee release direct link.' }
    $badParts = @($parts)
    $badParts[1] = @{ Name = 'wrong.part'; Size = $parts[1].Size; Hash = $parts[1].Hash }
    $rejected = $false
    try { New-GiteeUpdateManifest $zipName $bytes.Length $zipHash 10 $checksumHash $badParts | Out-Null } catch { $rejected = $true }
    if (-not $rejected) { throw 'Manifest accepted an out-of-order package part.' }
    [IO.File]::WriteAllBytes($zip, [byte[]]::new($bytes.Length))
    $rebuilt = Split-GiteePackage $zip $zipName (Join-Path $testRoot 'parts') 1MB
    $rebuiltHash = (Get-FileHash -LiteralPath $rebuilt[0].Path -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($rebuiltHash -eq $parts[0].Hash) { throw 'A new Windows build did not refresh an outdated cached package part.' }
    Write-Output 'PASS Gitee release splitting, part hashes, manifest contract and invalid part rejection.'
    Write-Output 'PASS Gitee retry regenerates stale local part cache after rebuild.'
    Write-Output 'PASS anonymous raw manifest matches Unity client metadata and direct download URLs.'
} finally {
    $allowedRoot = [IO.Path]::GetFullPath((Join-Path $ProjectRoot 'TestResults/GiteeReleaseTests')).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    $targetFull = [IO.Path]::GetFullPath($testRoot)
    if ($targetFull.StartsWith($allowedRoot, [StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $targetFull -PathType Container)) { Remove-Item -LiteralPath $targetFull -Recurse -Force }
}
