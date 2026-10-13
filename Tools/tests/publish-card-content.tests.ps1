$ErrorActionPreference = 'Stop'
$scriptPath = Join-Path $PSScriptRoot '..\publish-card-content.ps1'
$root = Join-Path ([IO.Path]::GetTempPath()) ('card-content-publish-test-' + [Guid]::NewGuid().ToString('N'))
$fakeRoot = Join-Path ([IO.Path]::GetTempPath()) ('card-content-publish-fake-gh-' + [Guid]::NewGuid().ToString('N'))
$passingCardValidation = { 0 }
$validationParameters = @{ CardDataValidationCommand = $passingCardValidation }

function Get-CatalogHash([string]$Path) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try { return ([BitConverter]::ToString($sha.ComputeHash($bytes)[0..15]) -replace '-', '').ToLowerInvariant() }
    finally { $sha.Dispose() }
}

function Write-Manifest(
    [string]$Platform,
    [string]$Suffix,
    [string[]]$BundleNames,
    [string]$Repository = 'JunyuLim2005/FYP-CardContent'
) {
    $catalog = Join-Path $root "catalog-$Suffix.json"
    [IO.File]::WriteAllBytes($catalog, [Text.Encoding]::UTF8.GetBytes("catalog-$Suffix"))
    [Int64]$totalBytes = 0
    $bundles = @(
        foreach ($bundleName in $BundleNames) {
            $bundle = Join-Path $root $bundleName
            [IO.File]::WriteAllBytes($bundle, [Text.Encoding]::UTF8.GetBytes("bundle-$Suffix"))
            $size = (Get-Item -LiteralPath $bundle).Length
            $totalBytes += $size
            [ordered]@{
                Name = $bundleName
                Url = "https://github.com/$Repository/releases/download/cards-test.1/$bundleName"
                SizeBytes = $size
                Hash128 = '0123456789abcdef0123456789abcdef'
                Sha256 = (Get-FileHash -LiteralPath $bundle -Algorithm SHA256).Hash.ToLowerInvariant()
            }
        }
    )
    $manifest = [ordered]@{
        SchemaVersion = 1
        ContentVersion = 'cards-test.1'
        Platform = $Platform
        CatalogUrl = "https://github.com/$Repository/releases/download/cards-test.1/catalog-$Suffix.json"
        CatalogHash = Get-CatalogHash $catalog
        TotalBytes = $totalBytes
        Bundles = $bundles
    }
    $manifest | ConvertTo-Json -Depth 4 -Compress | Set-Content -LiteralPath (Join-Path $root "content-manifest-$Suffix.json") -NoNewline
}

function Assert-StrictSchemaRejects([string]$Json, [string]$ExpectedMessage) {
    Set-Content -LiteralPath (Join-Path $root 'content-manifest-android.json') -Value $Json -NoNewline
    try {
        & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP-CardContent' -PublishRoot $root -ValidateOnly -GhExecutable $fakeGh @validationParameters
        throw "Strict schema validation unexpectedly accepted $ExpectedMessage."
    }
    catch {
        if ($_.Exception.Message -match 'unexpectedly accepted') { throw }
        if ($_.Exception.Message -notmatch $ExpectedMessage) { throw }
    }
    Write-Manifest 'Android' 'android' 'cards-android.bundle'
}

try {
    New-Item -ItemType Directory -Path $root | Out-Null
    New-Item -ItemType Directory -Path $fakeRoot | Out-Null
    $fakeGh = Join-Path $fakeRoot 'fake-gh.ps1'
    Set-Content -LiteralPath $fakeGh -NoNewline -Value @'
param([Parameter(ValueFromRemainingArguments=$true)][string[]]$Arguments)
if ($env:FYP_FAKE_GH_LOG) { Add-Content -LiteralPath $env:FYP_FAKE_GH_LOG -Value ($Arguments -join ' ') }
if ($env:FYP_FAKE_GH_UPLOAD_COUNT -and $Arguments.Count -ge 2 -and $Arguments[0] -eq 'release' -and $Arguments[1] -eq 'upload') {
    $uploadCount = if (Test-Path -LiteralPath $env:FYP_FAKE_GH_UPLOAD_COUNT) { [int](Get-Content -LiteralPath $env:FYP_FAKE_GH_UPLOAD_COUNT -Raw) } else { 0 }
    $uploadCount++
    Set-Content -LiteralPath $env:FYP_FAKE_GH_UPLOAD_COUNT -Value $uploadCount -NoNewline
    if ($env:FYP_FAKE_GH_FAIL_UPLOAD_NUMBER -and $uploadCount -eq [int]$env:FYP_FAKE_GH_FAIL_UPLOAD_NUMBER) { exit 1 }
}
if ($env:FYP_FAKE_GH_FAIL -and (($Arguments -join ' ') -like "*$env:FYP_FAKE_GH_FAIL*")) { exit 1 }
exit 0
'@
    Write-Manifest 'WindowsPlayer' 'windows' 'cards-windows.bundle'
    Write-Manifest 'Android' 'android' 'cards-android.bundle'

    $validationGhLog = Join-Path $fakeRoot 'validation-gh.log'
    $env:FYP_FAKE_GH_LOG = $validationGhLog
    try {
        & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP-CardContent' -PublishRoot $root -ValidateOnly -GhExecutable $fakeGh -CardDataValidationCommand { 23 }
        throw 'Publish unexpectedly accepted failed card data validation.'
    }
    catch {
        if ($_.Exception.Message -match 'unexpectedly accepted') { throw }
        if ($_.Exception.Message -notmatch 'card data validation') { throw }
    }
    if (Test-Path -LiteralPath $validationGhLog) {
        $validationGhCalls = Get-Content -LiteralPath $validationGhLog -Raw
        if ($validationGhCalls -match 'auth status|release create|release upload|release edit') {
            throw 'Failed card data validation invoked gh.'
        }
    }
    Remove-Item Env:FYP_FAKE_GH_LOG

    & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP-CardContent' -PublishRoot $root -ValidateOnly -GhExecutable $fakeGh @validationParameters
    if ($LASTEXITCODE -ne 0) { throw 'ValidateOnly path returned a nonzero exit code.' }

    $validAndroid = Get-Content -LiteralPath (Join-Path $root 'content-manifest-android.json') -Raw
    Assert-StrictSchemaRejects ($validAndroid -replace '"SchemaVersion"', '"schemaversion"') 'unknown'
    Assert-StrictSchemaRejects ($validAndroid -replace '"SchemaVersion":1', '"SchemaVersion":"1"') 'SchemaVersion'
    Assert-StrictSchemaRejects ($validAndroid -replace '"SchemaVersion":1', '"SchemaVersion":1.0') 'SchemaVersion'
    Assert-StrictSchemaRejects ($validAndroid -replace '"Bundles":\[', '"Bundles":' -replace '\]\}$', '}') 'Bundles'
    Assert-StrictSchemaRejects ($validAndroid -replace '"SizeBytes":14', '"SizeBytes":"14"') 'SizeBytes'
    Assert-StrictSchemaRejects ($validAndroid -replace '"Sha256"', '"sha256"') 'unknown'

    [IO.File]::AppendAllText((Join-Path $root 'catalog-android.json'), 'tamper')
    try {
        & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP-CardContent' -PublishRoot $root -ValidateOnly -GhExecutable $fakeGh @validationParameters
        throw 'Tampered catalog unexpectedly passed validation.'
    }
    catch {
        if ($_.Exception.Message -match 'unexpectedly passed') { throw }
        if ($_.Exception.Message -notmatch 'CatalogHash') { throw }
    }
    Write-Manifest 'Android' 'android' 'cards-android.bundle'

    [IO.File]::AppendAllText((Join-Path $root 'cards-android.bundle'), 'tamper')
    try {
        & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP-CardContent' -PublishRoot $root -ValidateOnly -GhExecutable $fakeGh @validationParameters
        throw 'Tampered bundle unexpectedly passed validation.'
    }
    catch {
        if ($_.Exception.Message -match 'unexpectedly passed') { throw }
        if ($_.Exception.Message -notmatch 'size') { throw }
    }
    Write-Manifest 'Android' 'android' 'cards-android.bundle'

    $bad = Get-Content -LiteralPath (Join-Path $root 'content-manifest-android.json') -Raw | ConvertFrom-Json -AsHashtable
    $bad.Bundles[0].Sha256 = '0' * 64
    $bad | ConvertTo-Json -Depth 4 -Compress | Set-Content -LiteralPath (Join-Path $root 'content-manifest-android.json') -NoNewline
    try {
        & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP-CardContent' -PublishRoot $root -ValidateOnly -GhExecutable $fakeGh @validationParameters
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
        & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP-CardContent' -PublishRoot $root -ValidateOnly -GhExecutable $fakeGh @validationParameters
        throw 'Duplicate JSON key manifest unexpectedly passed validation.'
    }
    catch {
        if ($_.Exception.Message -match 'unexpectedly passed') { throw }
        if ($_.Exception.Message -notmatch 'duplicate JSON key') { throw }
    }

    Write-Manifest 'WindowsPlayer' 'windows' 'cards-windows.bundle'
    Write-Manifest 'Android' 'android' 'cards-android.bundle'
    $unknown = Get-Content -LiteralPath (Join-Path $root 'content-manifest-android.json') -Raw | ConvertFrom-Json -AsHashtable
    $unknown.Unexpected = $true
    $unknown | ConvertTo-Json -Depth 4 -Compress | Set-Content -LiteralPath (Join-Path $root 'content-manifest-android.json') -NoNewline
    try {
        & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP-CardContent' -PublishRoot $root -ValidateOnly -GhExecutable $fakeGh @validationParameters
        throw 'Unknown manifest key unexpectedly passed validation.'
    }
    catch {
        if ($_.Exception.Message -match 'unexpectedly passed') { throw }
        if ($_.Exception.Message -notmatch 'unknown') { throw }
    }

    Write-Manifest 'WindowsPlayer' 'windows' 'cards-windows.bundle'
    Write-Manifest 'Android' 'android' 'cards-android.bundle'
    $ghLog = Join-Path $fakeRoot 'gh.log'
    $env:FYP_FAKE_GH_LOG = $ghLog
    $env:FYP_PUBLIC_DOWNLOAD_ATTEMPTS = '0'
    $publicDownload = {
        param([string]$Uri, [string]$OutFile)
        $attempt = [int]$env:FYP_PUBLIC_DOWNLOAD_ATTEMPTS + 1
        $env:FYP_PUBLIC_DOWNLOAD_ATTEMPTS = [string]$attempt
        if ($attempt -le 2) { throw 'simulated public CDN propagation delay' }
        $name = [IO.Path]::GetFileName(([Uri]$Uri).AbsolutePath)
        Copy-Item -LiteralPath (Join-Path $root $name) -Destination $OutFile
    }

    Get-ChildItem -LiteralPath $root -File | Remove-Item -Force
    $batchWindowsBundles = @(
        1..56 | ForEach-Object { 'cards-windows-{0:D3}.bundle' -f $_ }
        'I-1.bundle'
        'i-2.bundle'
        "`u{0130}-3.bundle"
        "`u{0131}-4.bundle"
    )
    Write-Manifest 'WindowsPlayer' 'windows' $batchWindowsBundles
    Write-Manifest 'Android' 'android' 'cards-android.bundle'
    $previousCulture = [Threading.Thread]::CurrentThread.CurrentCulture
    try {
        [Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::GetCultureInfo('tr-TR')
        & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP-CardContent' -PublishRoot $root -GhExecutable $fakeGh -PublicDownloadCommand $publicDownload @validationParameters
    }
    finally { [Threading.Thread]::CurrentThread.CurrentCulture = $previousCulture }
    $uploadLines = @(Get-Content -LiteralPath $ghLog | Where-Object { $_ -like 'release upload *' })
    if ($uploadLines.Count -lt 2) { throw 'A payload with more than 50 assets was not split across upload calls.' }
    foreach ($uploadLine in $uploadLines) {
        if (@($uploadLine -split ' ' | Select-Object -Skip 5).Count -gt 50) { throw 'An upload batch exceeded the 50-asset limit.' }
    }
    $uploadedNames = @(
        foreach ($uploadLine in $uploadLines) {
            foreach ($assetArgument in ($uploadLine -split ' ' | Select-Object -Skip 5)) { [IO.Path]::GetFileName($assetArgument) }
        }
    )
    $expectedNames = [string[]]@(Get-ChildItem -LiteralPath $root -File | ForEach-Object Name)
    [Array]::Sort($expectedNames, [StringComparer]::Ordinal)
    if (($uploadedNames -join '|') -cne ($expectedNames -join '|')) { throw 'Upload batches did not preserve deterministic asset ordering.' }

    Get-ChildItem -LiteralPath $root -File | Remove-Item -Force
    $middleFailureBundles = @(1..106 | ForEach-Object { 'cards-windows-{0:D3}.bundle' -f $_ })
    Write-Manifest 'WindowsPlayer' 'windows' $middleFailureBundles
    Write-Manifest 'Android' 'android' 'cards-android.bundle'
    Clear-Content -LiteralPath $ghLog
    $uploadCountPath = Join-Path $fakeRoot 'upload-count.txt'
    $env:FYP_FAKE_GH_UPLOAD_COUNT = $uploadCountPath
    $env:FYP_FAKE_GH_FAIL_UPLOAD_NUMBER = '2'
    try {
        & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP-CardContent' -PublishRoot $root -GhExecutable $fakeGh -PublicDownloadCommand $publicDownload @validationParameters
        throw 'Publish unexpectedly succeeded when the second upload batch failed.'
    }
    catch {
        if ($_.Exception.Message -match 'unexpectedly succeeded') { throw }
        if ($_.Exception.Message -notmatch 'gh release upload') { throw }
    }
    $middleFailureCalls = @(Get-Content -LiteralPath $ghLog)
    if (@($middleFailureCalls | Where-Object { $_ -like 'release delete *' }).Count -ne 1) { throw 'A middle upload failure did not delete the draft exactly once.' }
    if ($middleFailureCalls -match 'release edit') { throw 'A middle upload failure published the draft release.' }
    Remove-Item Env:FYP_FAKE_GH_FAIL_UPLOAD_NUMBER
    Remove-Item Env:FYP_FAKE_GH_UPLOAD_COUNT

    Get-ChildItem -LiteralPath $root -File | Remove-Item -Force
    Write-Manifest 'WindowsPlayer' 'windows' 'cards-windows.bundle'
    Write-Manifest 'Android' 'android' 'cards-android.bundle'
    Clear-Content -LiteralPath $ghLog
    $oversizedRepository = ('r' * 23900) + '/content'
    Write-Manifest 'WindowsPlayer' 'windows' 'cards-windows.bundle' $oversizedRepository
    Write-Manifest 'Android' 'android' 'cards-android.bundle' $oversizedRepository
    try {
        & $scriptPath -Tag 'cards-test.1' -Repository $oversizedRepository -PublishRoot $root -GhExecutable $fakeGh -PublicDownloadCommand $publicDownload @validationParameters
        throw 'Publish unexpectedly accepted an asset that cannot fit within the upload command-line budget.'
    }
    catch {
        if ($_.Exception.Message -match 'unexpectedly accepted') { throw }
        if ($_.Exception.Message -notmatch 'command-line budget') { throw }
    }
    if ((Get-Content -LiteralPath $ghLog -Raw) -match 'release create') { throw 'An oversized upload command created a release before rejecting the payload.' }

    Write-Manifest 'WindowsPlayer' 'windows' 'cards-windows.bundle'
    Write-Manifest 'Android' 'android' 'cards-android.bundle'
    Clear-Content -LiteralPath $ghLog
    & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP-CardContent' -PublishRoot $root -GhExecutable $fakeGh -PublicDownloadCommand $publicDownload @validationParameters
    if ($LASTEXITCODE -ne 0) { throw 'Publish with retrying public verification returned a nonzero exit code.' }
    if ([int]$env:FYP_PUBLIC_DOWNLOAD_ATTEMPTS -le 6) { throw 'Public verification did not retry after the simulated propagation delay.' }
    $ghCalls = Get-Content -LiteralPath $ghLog -Raw
    if ($ghCalls -notmatch 'release create cards-test.1' -or $ghCalls -notmatch 'release upload cards-test.1' -or $ghCalls -notmatch 'release edit cards-test.1') { throw 'Publish did not create, upload, and publish the release.' }

    Clear-Content -LiteralPath $ghLog
    $alwaysFailPublicDownload = { param([string]$Uri, [string]$OutFile) throw 'simulated permanent public verification failure' }
    try {
        & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP-CardContent' -PublishRoot $root -GhExecutable $fakeGh -PublicDownloadCommand $alwaysFailPublicDownload @validationParameters
        throw 'Publish unexpectedly succeeded after every public verification download failed.'
    }
    catch {
        if ($_.Exception.Message -match 'unexpectedly succeeded') { throw }
        if ($_.Exception.Message -notmatch 'Public release verification') { throw }
    }
    if ((Get-Content -LiteralPath $ghLog -Raw) -notmatch 'release delete cards-test.1') { throw 'A public verification failure did not delete the newly created release.' }

    foreach ($failurePoint in @('auth status', 'release create', 'release upload')) {
        Clear-Content -LiteralPath $ghLog
        $env:FYP_FAKE_GH_FAIL = $failurePoint
        try {
            & $scriptPath -Tag 'cards-test.1' -Repository 'JunyuLim2005/FYP-CardContent' -PublishRoot $root -GhExecutable $fakeGh -PublicDownloadCommand $publicDownload @validationParameters
            throw "Publish unexpectedly succeeded when fake gh failed at $failurePoint."
        }
        catch {
            if ($_.Exception.Message -match 'unexpectedly succeeded') { throw }
            if ($_.Exception.Message -notmatch 'gh ') { throw }
        }
        $failureCalls = Get-Content -LiteralPath $ghLog -Raw
        if ($failurePoint -eq 'auth status' -and $failureCalls -match 'release create') { throw 'Authentication failure attempted release creation.' }
        if ($failurePoint -eq 'release create' -and $failureCalls -match 'release delete') { throw 'Creation failure attempted to delete a release that was never created.' }
        if ($failurePoint -eq 'release upload' -and $failureCalls -notmatch 'release delete cards-test.1') { throw 'Upload failure did not delete the draft release.' }
    }
    Remove-Item Env:FYP_FAKE_GH_FAIL
    Remove-Item Env:FYP_FAKE_GH_LOG
    Remove-Item Env:FYP_PUBLIC_DOWNLOAD_ATTEMPTS

    Write-Output 'publish-card-content PowerShell tests passed.'
}
finally {
    Remove-Item Env:FYP_FAKE_GH_FAIL -ErrorAction SilentlyContinue
    Remove-Item Env:FYP_FAKE_GH_LOG -ErrorAction SilentlyContinue
    Remove-Item Env:FYP_FAKE_GH_FAIL_UPLOAD_NUMBER -ErrorAction SilentlyContinue
    Remove-Item Env:FYP_FAKE_GH_UPLOAD_COUNT -ErrorAction SilentlyContinue
    Remove-Item Env:FYP_PUBLIC_DOWNLOAD_ATTEMPTS -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
    if (Test-Path -LiteralPath $fakeRoot) { Remove-Item -LiteralPath $fakeRoot -Recurse -Force }
}
