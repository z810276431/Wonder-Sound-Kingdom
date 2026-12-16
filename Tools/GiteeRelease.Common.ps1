function Split-GiteePackage([string]$ZipPath, [string]$PackageName, [string]$OutputDirectory, [long]$PartLimit) {
    if ($PartLimit -le 0 -or $PartLimit -gt (90L * 1024 * 1024)) { throw 'Gitee package part size must stay below the service limit.' }
    New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
    $source = [IO.File]::OpenRead($ZipPath)
    $parts = [System.Collections.Generic.List[object]]::new()
    try {
        $remaining = $source.Length; $index = 1; $buffer = New-Object byte[] 1048576
        while ($remaining -gt 0) {
            if ($index -gt 999) { throw 'Gitee package needs more than 999 parts.' }
            $name = $PackageName + '.part' + $index.ToString('D3', [Globalization.CultureInfo]::InvariantCulture)
            $path = Join-Path $OutputDirectory $name
            $temp = $path + '.' + [guid]::NewGuid().ToString('N') + '.tmp'
            $length = [Math]::Min($PartLimit, $remaining)
            $destination = [IO.File]::Open($temp, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write, [IO.FileShare]::None)
            try {
                $left = $length
                while ($left -gt 0) {
                    $count = $source.Read($buffer, 0, [int][Math]::Min($buffer.Length, $left))
                    if ($count -le 0) { throw 'Unexpected end of Windows package while splitting.' }
                    $destination.Write($buffer, 0, $count); $left -= $count
                }
            } finally { $destination.Dispose() }
            $hash = (Get-FileHash -LiteralPath $temp -Algorithm SHA256).Hash.ToLowerInvariant()
            if (Test-Path -LiteralPath $path -PathType Leaf) {
                if ((Get-Item -LiteralPath $path).Length -ne $length -or (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant() -ne $hash) {
                    Remove-Item -LiteralPath $path -Force
                    Move-Item -LiteralPath $temp -Destination $path
                } else {
                    Remove-Item -LiteralPath $temp -Force
                }
            } else { Move-Item -LiteralPath $temp -Destination $path }
            $parts.Add(@{ Name = $name; Path = $path; Size = $length; Hash = $hash })
            $remaining -= $length; $index++
        }
    } finally { $source.Dispose() }
    return ,$parts.ToArray()
}

function New-GiteeUpdateManifest([string]$PackageName, [long]$PackageSize, [string]$PackageHash, [long]$ChecksumSize, [string]$ChecksumHash, [object[]]$Parts) {
    if ([string]::IsNullOrWhiteSpace($PackageName) -or $PackageSize -le 0 -or $PackageSize -gt 1073741824 -or $ChecksumSize -le 0 -or $ChecksumSize -gt 16384 -or $PackageHash -notmatch '^[a-fA-F0-9]{64}$' -or $ChecksumHash -notmatch '^[a-fA-F0-9]{64}$' -or $null -eq $Parts -or $Parts.Count -lt 1 -or $Parts.Count -gt 999) { throw 'Invalid Gitee release manifest inputs.' }
    $total = 0L; $fields = [System.Collections.Generic.List[string]]::new(); $index = 1
    foreach ($part in $Parts) {
        $expectedName = $PackageName + '.part' + $index.ToString('D3', [Globalization.CultureInfo]::InvariantCulture)
        if ($part.Name -ne $expectedName -or $part.Size -le 0 -or $part.Size -gt (90L * 1024 * 1024) -or $part.Hash -notmatch '^[a-fA-F0-9]{64}$') { throw 'Invalid Gitee package part manifest entry.' }
        $total += [long]$part.Size
        $fields.Add($part.Name + '~' + $part.Size + '~' + $part.Hash.ToLowerInvariant())
        $index++
    }
    if ($total -ne $PackageSize) { throw 'Gitee package parts do not match the full package size.' }
    return '<!--WSK-UPDATE-V2|' + $PackageName + '|' + $PackageSize + '|' + $PackageHash.ToLowerInvariant() + '|' + $ChecksumSize + '|' + $ChecksumHash.ToLowerInvariant() + '|' + $Parts.Count + '|' + ($fields -join '|') + '-->'
}

function New-GiteePublicUpdateManifest([string]$Version, [string]$Notes, [string]$PackageName, [long]$PackageSize, [string]$PackageHash, [long]$ChecksumSize, [string]$ChecksumHash, [object[]]$Parts) {
    if ($Version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$') { throw 'Invalid public manifest version.' }
    $null = New-GiteeUpdateManifest $PackageName $PackageSize $PackageHash $ChecksumSize $ChecksumHash $Parts
    $tag = 'v' + $Version
    $base = 'https://gitee.com/zhao-yuhai/Wonder-Sound-Kingdom/releases/download/' + $tag + '/'
    $publicParts = @($Parts | ForEach-Object { @{ name = $_.Name; size = [long]$_.Size; sha256 = $_.Hash.ToLowerInvariant(); url = $base + [uri]::EscapeDataString($_.Name) } })
    return @{
        tag_name = $tag; notes = $Notes; releaseUrl = 'https://gitee.com/zhao-yuhai/Wonder-Sound-Kingdom/releases/tag/' + $tag; prerelease = $false
        packageName = $PackageName; packageSize = $PackageSize; packageSha256 = $PackageHash.ToLowerInvariant()
        checksumName = 'SHA256SUMS.txt'; checksumSize = $ChecksumSize; checksumSha256 = $ChecksumHash.ToLowerInvariant()
        checksumUrl = $base + 'SHA256SUMS.txt'; parts = $publicParts
    } | ConvertTo-Json -Depth 8
}
