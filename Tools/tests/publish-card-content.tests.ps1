$ErrorActionPreference = 'Stop'
$scriptPath = Join-Path $PSScriptRoot '..\publish-card-content.ps1'
$root = Join-Path ([IO.Path]::GetTempPath()) ('card-content-publish-test-' + [Guid]::NewGuid().ToString('N'))
$fakeRoot = Join-Path ([IO.Path]::GetTempPath()) ('card-content-publish-fake-gh-' + [Guid]::NewGuid().ToString('N'))

function Get-CatalogHash([string]$Path) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return ([BitConverter]::ToString($sha.ComputeHash($bytes)[0..15]) -replace '-', '').ToLowerInvariant() }
    finally { $sha.Dispose() }
}

function Write-Manifest([string]$Platform, [string]$Suffix, [string]$BundleName) {
    $catalog = Join-Path $root "catalog-$Suffix.json"
    [IO.File]::WriteAllBytes($catalog, [Text.Encoding]::UTF8.GetBytes("catalog-$Suffix"))
    $bundle = Join-Path $root $BundleName
    [IO.File]::WriteAllBytes($bundle, [Text.Encoding]::UTF8.GetBytes("bundle-$Suffix"))
    $sha = (Get-FileHash -LiteralPath $bundle -Algorithm SHA256).Hash.ToLowerInvariant()
    $manifest = [ordered]@{
        SchemaVersion = 1
        ContentVersion = 'cards-test.1'
        Platform = $Platform
        CatalogUrl = "https://github.com/JunyuLim2005/FYP/releases/download/cards-test.1/catalog-$Suffix.json"
        CatalogHash = Get-CatalogHash $catalog
        TotalBytes = (Get-Item -LiteralPath $bundle).Length
        Bundles = @([ordered]@{
            Name = $BundleName
            Url = "https://github.com/JunyuLim2005/FYP/releases/download/cards-test.1/$BundleName"
            SizeBytes = (Get-Item -LiteralPath $bundle).Length
            Hash128 = '0123456789abcdef0123456789abcdef'
            Sha256 = $sha
        })
    }
    $manifest | ConvertTo-Json -Depth 4 -Compress | Set-Content -LiteralPath (Join-Path $root "content-manifest-$Suffix.json") -NoNewline
}

try {
    New-Item -ItemType Directory -Path $root | Out-Null
    New-Item -ItemType Directory -Path $fakeRoot | Out-Null
    $fakeGh = Join-Path $fakeRoot 'fake-gh.ps1'
    Set-Content -LiteralPath $fakeGh -NoNewline -Value 'param([Parameter(ValueFromRemainingArguments=$true)][string[]]$Arguments) exit 0'
    Write-Manifest 'WindowsPlayer' 'windows' 'cards-windows.bundle'
    Write-Manifest 'Android' 'android' 'cards-android.bundle'

    & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP' -PublishRoot $root -ValidateOnly -GhExecutable $fakeGh
    if ($LASTEXITCODE -ne 0) { throw 'ValidateOnly path returned a nonzero exit code.' }

    $bad = Get-Content -LiteralPath (Join-Path $root 'content-manifest-android.json') -Raw | ConvertFrom-Json -AsHashtable
    $bad.Bundles[0].Sha256 = '0' * 64
    $bad | ConvertTo-Json -Depth 4 -Compress | Set-Content -LiteralPath (Join-Path $root 'content-manifest-android.json') -NoNewline
    try {
        & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP' -PublishRoot $root -ValidateOnly -GhExecutable $fakeGh
        throw 'Tampered SHA-256 manifest unexpectedly passed validation.'
    }
    catch {
        if ($_.Exception.Message -match 'unexpectedly passed') { throw }
        if ($_.Exception.Message -notmatch 'SHA-256') { throw }
    }

    $duplicate = Get-Content -LiteralPath (Join-Path $root 'content-manifest-windows.json') -Raw
    $duplicate = $duplicate -replace '"SchemaVersion":1', '"SchemaVersion":1,"SchemaVersion":1'
    Set-Content -LiteralPath (Join-Path $root 'content-manifest-windows.json') -Value $duplicate -NoNewline
    try {
        & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP' -PublishRoot $root -ValidateOnly -GhExecutable $fakeGh
        throw 'Duplicate JSON key manifest unexpectedly passed validation.'
    }
    catch {
        if ($_.Exception.Message -match 'unexpectedly passed') { throw }
        if ($_.Exception.Message -notmatch 'duplicate JSON key') { throw }
    }

    Write-Output 'publish-card-content PowerShell tests passed.'
}
finally {
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
    if (Test-Path -LiteralPath $fakeRoot) { Remove-Item -LiteralPath $fakeRoot -Recurse -Force }
}
