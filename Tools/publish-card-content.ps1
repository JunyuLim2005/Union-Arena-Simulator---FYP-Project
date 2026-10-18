[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9][A-Za-z0-9._-]*$')][string]$Tag,
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$')][string]$Repository,
    [Parameter(Mandatory = $true)][string]$PublishRoot,
    [string]$PreviousRoot,
    [switch]$ValidateOnly,
    [string]$GhExecutable = 'gh',
    [scriptblock]$PublicDownloadCommand,
    [scriptblock]$CardDataValidationCommand
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Fail([string]$Message) { throw "Card content publish validation failed: $Message" }

function Get-Sha256Hex([string]$Path) {
    $sha = [Security.Cryptography.SHA256]::Create()
    $stream = [IO.File]::OpenRead($Path)
    try {
        return ([BitConverter]::ToString($sha.ComputeHash($stream)) -replace '-', '').ToLowerInvariant()
    }
    finally {
        $stream.Dispose()
        $sha.Dispose()
    }
}

function Get-CatalogHash([string]$Path) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $digest = $sha.ComputeHash($bytes)
        return ([BitConverter]::ToString($digest[0..15]) -replace '-', '').ToLowerInvariant()
    }
    finally { $sha.Dispose() }
}

function Invoke-ManifestValidation(
    [string]$Path,
    [string]$Platform,
    [string]$Root,
    [string]$ExpectedTag,
    [string]$ExpectedRepository,
    [string]$PredecessorRoot,
    [switch]$VerifyLocalAssets
) {
    $python = if ([string]::IsNullOrWhiteSpace($env:FYP_PYTHON)) { 'python' } else { $env:FYP_PYTHON }
    $validator = Join-Path $PSScriptRoot 'validate-card-content-manifest.py'
    $arguments = @(
        $validator,
        '--manifest', $Path,
        '--platform', $Platform,
        '--root', $Root,
        '--tag', $ExpectedTag,
        '--repository', $ExpectedRepository
    )
    if ($VerifyLocalAssets) { $arguments += '--verify-local-assets' }
    if (-not [string]::IsNullOrWhiteSpace($PredecessorRoot)) {
        $arguments += @('--previous-root', $PredecessorRoot)
    }
    $output = @(& $python @arguments 2>&1)
    if ($LASTEXITCODE -ne 0) {
        Fail (($output | ForEach-Object { [string]$_ }) -join [Environment]::NewLine)
    }
}

function Read-JsonObject([string]$Path) {
    return Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json
}

function Invoke-Gh([string[]]$Arguments) {
    & $GhExecutable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "gh $($Arguments -join ' ') failed with exit code $LASTEXITCODE." }
}

function Get-UploadBatches(
    [string[]]$Assets,
    [string[]]$FixedArguments,
    [int]$MaximumAssetCount = 50,
    [int]$MaximumCommandLineLength = 24000
) {
    $baseLength = $GhExecutable.Length + 3
    foreach ($argument in $FixedArguments) { $baseLength += $argument.Length + 3 }

    $batch = [Collections.Generic.List[string]]::new()
    $batchLength = $baseLength
    foreach ($asset in $Assets) {
        $assetLength = $asset.Length + 3
        if ($baseLength + $assetLength -gt $MaximumCommandLineLength) {
            Fail "Asset '$asset' cannot fit within the $MaximumCommandLineLength-character upload command-line budget."
        }
        if ($batch.Count -ge $MaximumAssetCount -or $batchLength + $assetLength -gt $MaximumCommandLineLength) {
            Write-Output -NoEnumerate ([string[]]$batch.ToArray())
            $batch = [Collections.Generic.List[string]]::new()
            $batchLength = $baseLength
        }
        $batch.Add($asset)
        $batchLength += $assetLength
    }
    if ($batch.Count -gt 0) { Write-Output -NoEnumerate ([string[]]$batch.ToArray()) }
}

function Invoke-PublicDownload([string]$Uri, [string]$OutFile) {
    $lastFailure = $null
    for ($attempt = 1; $attempt -le 4; $attempt++) {
        try {
            if ($null -ne $PublicDownloadCommand) { & $PublicDownloadCommand $Uri $OutFile }
            else { Invoke-WebRequest -Uri $Uri -OutFile $OutFile }
            return
        }
        catch {
            $lastFailure = $_
            if ($attempt -lt 4) { Start-Sleep -Milliseconds (250 * [Math]::Pow(2, $attempt - 1)) }
        }
    }
    throw "Public release verification download failed after 4 attempts for ${Uri}: $($lastFailure.Exception.Message)"
}

function Invoke-CardDataValidation {
    $projectRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
    $python = if ([string]::IsNullOrWhiteSpace($env:FYP_PYTHON)) { 'python' } else { $env:FYP_PYTHON }
    $identityScript = Join-Path $projectRoot 'Assets\Resources\UA-Cards\card_identity.py'
    $arguments = @(
        $identityScript,
        'validate-pair',
        '--cloud', (Join-Path $projectRoot 'Assets\Resources\UA-Cards\ua_cards_cloud.json'),
        '--unity', (Join-Path $projectRoot 'Assets\Resources\UA-Cards\ua_cards_unity.json'),
        '--resolutions', (Join-Path $projectRoot 'Assets\CardContent\Editor\card-identity-resolutions.json')
    )

    if ($null -eq $CardDataValidationCommand) {
        $output = @(& $python @arguments 2>&1)
        $exitCode = $LASTEXITCODE
    }
    else {
        $result = @(& $CardDataValidationCommand $python $arguments)
        if ($result.Count -ne 1 -or $result[0] -isnot [int]) {
            Fail 'CardDataValidationCommand must return one integer exit code.'
        }
        $output = @()
        $exitCode = [int]$result[0]
    }

    if ($exitCode -ne 0) {
        $report = ($output | ForEach-Object { [string]$_ }) -join [Environment]::NewLine
        Fail "card data validation exited with code $exitCode.$([Environment]::NewLine)$report"
    }
}

Invoke-CardDataValidation
$root = [IO.Path]::GetFullPath($PublishRoot)
if (-not (Test-Path -LiteralPath $root -PathType Container)) { Fail "PublishRoot does not exist: $root" }
$windowsManifestPath = Join-Path $root 'content-manifest-windows.json'
$androidManifestPath = Join-Path $root 'content-manifest-android.json'
if (-not (Test-Path -LiteralPath $windowsManifestPath -PathType Leaf) -or -not (Test-Path -LiteralPath $androidManifestPath -PathType Leaf)) { Fail 'Both fixed latest-discovery manifest assets are required.' }

Invoke-Gh @('auth','status')
$windowsManifest = Read-JsonObject $windowsManifestPath
$androidManifest = Read-JsonObject $androidManifestPath
$isVersionTwo = [int]$windowsManifest.SchemaVersion -eq 2
if ($isVersionTwo -ne ([int]$androidManifest.SchemaVersion -eq 2)) {
    Fail 'Windows and Android manifest schemas must match.'
}
$previous = $null
if ($isVersionTwo) {
    if ([string]::IsNullOrWhiteSpace($PreviousRoot)) {
        Fail 'SchemaVersion 2 requires -PreviousRoot.'
    }
    $previous = [IO.Path]::GetFullPath($PreviousRoot)
    if (-not (Test-Path -LiteralPath $previous -PathType Container)) {
        Fail "PreviousRoot does not exist: $previous"
    }
}
Invoke-ManifestValidation $windowsManifestPath 'WindowsPlayer' $root $Tag $Repository $previous -VerifyLocalAssets
Invoke-ManifestValidation $androidManifestPath 'Android' $root $Tag $Repository $previous -VerifyLocalAssets

if ($isVersionTwo) {
    $windowsPrevious = Read-JsonObject (Join-Path $previous 'content-manifest-windows.json')
    $androidPrevious = Read-JsonObject (Join-Path $previous 'content-manifest-android.json')
    if ($windowsManifest.PreviousContentVersion -cne $windowsPrevious.ContentVersion -or
        $androidManifest.PreviousContentVersion -cne $androidPrevious.ContentVersion -or
        $windowsPrevious.ContentVersion -cne $androidPrevious.ContentVersion) {
        Fail 'Candidate PreviousContentVersion does not match both predecessor manifests.'
    }
    foreach ($prior in @($windowsPrevious, $androidPrevious)) {
        if ([int]$prior.SchemaVersion -eq 2 -and
            $prior.PreviousContentVersion -ceq $Tag) {
            Fail 'Release lineage cycle detected.'
        }
    }
}

$releaseNames = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($manifestName in @('content-manifest-windows.json','content-manifest-android.json','catalog-windows.json','catalog-android.json')) {
    if (-not $releaseNames.Add($manifestName)) { Fail "Duplicate release asset $manifestName." }
}
if ($isVersionTwo) {
    foreach ($stateName in @('addressables-content-state-windows.bin','addressables-content-state-android.bin')) {
        if (-not $releaseNames.Add($stateName)) { Fail "Duplicate release asset $stateName." }
        if (-not (Test-Path -LiteralPath (Join-Path $root $stateName) -PathType Leaf)) {
            Fail "Required content state asset is missing: $stateName"
        }
    }
    if ((Get-Sha256Hex (Join-Path $root 'addressables-content-state-windows.bin')) -ceq
        (Get-Sha256Hex (Join-Path $root 'addressables-content-state-android.bin'))) {
        Fail 'Windows and Android content state files must remain platform-distinct.'
    }
}
foreach ($manifest in @($windowsManifest, $androidManifest)) {
    foreach ($bundle in @($manifest.Bundles)) {
        $name = $bundle.Name
        $ownerTag = ([Uri]$bundle.Url).Segments[-2].TrimEnd('/')
        if (-not $isVersionTwo -or $ownerTag -ceq $Tag) {
            if (-not $releaseNames.Add($name)) { Fail "Windows and Android cannot share release asset name $name." }
        }
    }
}

if ($isVersionTwo) {
    foreach ($pair in @(
        @($windowsManifest, (Join-Path $root 'catalog-windows.json'), 'WindowsPlayer'),
        @($androidManifest, (Join-Path $root 'catalog-android.json'), 'Android')
    )) {
        $manifest = $pair[0]
        $catalog = Read-JsonObject $pair[1]
        $internalIds = @($catalog.m_InternalIds)
        $manifestUrls = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        foreach ($bundle in @($manifest.Bundles)) { [void]$manifestUrls.Add([string]$bundle.Url) }
        foreach ($bundle in @($manifest.Bundles)) {
            $matches = @($internalIds | Where-Object { $_ -ceq $bundle.Url })
            if ($matches.Count -ne 1) {
                Fail "$($pair[2]) catalog must contain exactly one InternalId equal to $($bundle.Url)."
            }
        }
        $remotePrefix = "https://github.com/$Repository/releases/download/"
        foreach ($internalId in $internalIds) {
            if ($internalId -is [string] -and
                $internalId.StartsWith($remotePrefix, [StringComparison]::Ordinal) -and
                -not $manifestUrls.Contains($internalId)) {
                Fail "$($pair[2]) catalog contains an unreferenced remote bundle InternalId: $internalId"
            }
        }
    }
}

$assets = [string[]]@(Get-ChildItem -LiteralPath $root -File | ForEach-Object FullName)
[Array]::Sort($assets, [StringComparer]::Ordinal)
if ($assets.Count -ne $releaseNames.Count) { Fail 'PublishRoot contains unexpected or missing release assets.' }
foreach ($asset in $assets) { if (-not $releaseNames.Contains([IO.Path]::GetFileName($asset))) { Fail "Unexpected release asset $asset." } }
if ($ValidateOnly) { Write-Output 'Card content publish validation passed (ValidateOnly).'; return }

$uploadArguments = @('release','upload',$Tag,'--repo',$Repository)
$uploadBatches = @(Get-UploadBatches -Assets $assets -FixedArguments $uploadArguments)

$releaseCreated = $false
try {
    Invoke-Gh @('release','create',$Tag,'--repo',$Repository,'--title',$Tag,'--generate-notes','--draft')
    $releaseCreated = $true
    foreach ($uploadBatch in $uploadBatches) { Invoke-Gh ($uploadArguments + $uploadBatch) }
    Invoke-Gh @('release','edit',$Tag,'--repo',$Repository,'--draft=false')
}
catch {
    $publishFailure = $_
    if ($releaseCreated) {
        try { Invoke-Gh @('release','delete',$Tag,'--repo',$Repository,'--yes') }
        catch { throw "Release publish failed and automatic release deletion also failed. Run 'gh release delete $Tag --repo $Repository --yes' after investigating. Original failure: $($publishFailure.Exception.Message). Cleanup failure: $($_.Exception.Message)" }
    }
    throw $publishFailure
}

$temporary = Join-Path ([IO.Path]::GetTempPath()) ("card-content-http-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temporary | Out-Null
try {
    foreach ($suffix in @('windows','android')) {
        $manifestName = "content-manifest-$suffix.json"
        $manifestPath = Join-Path $temporary $manifestName
        Invoke-PublicDownload -Uri "https://github.com/$Repository/releases/latest/download/$manifestName" -OutFile $manifestPath
        $platform = if ($suffix -eq 'windows') { 'WindowsPlayer' } else { 'Android' }
        Invoke-ManifestValidation $manifestPath $platform $temporary $Tag $Repository $previous
        $manifest = Read-JsonObject $manifestPath
        $catalogName = "catalog-$suffix.json"
        $catalogPath = Join-Path $temporary $catalogName
        Invoke-PublicDownload -Uri "https://github.com/$Repository/releases/download/$Tag/$catalogName" -OutFile $catalogPath
        if ((Get-CatalogHash $catalogPath) -cne $manifest.CatalogHash) { Fail "Public $platform catalog bytes do not match CatalogHash." }
        $bundles = @($manifest.Bundles)
        if ($bundles.Count -eq 0) { Fail "Public $platform manifest has no bundle to verify." }
        $verificationBundles = if ($isVersionTwo) {
            $current = @($bundles | Where-Object { ([Uri]$_.Url).Segments[-2].TrimEnd('/') -ceq $Tag })
            $inherited = @($bundles | Where-Object { ([Uri]$_.Url).Segments[-2].TrimEnd('/') -cne $Tag })
            @($current) + @($inherited | Select-Object -First 1)
        }
        else { @($bundles | Select-Object -First 1) }
        foreach ($sample in $verificationBundles) {
            $sampleName = $sample.Name
            $sampleSize = [Int64]$sample.SizeBytes
            $sampleSha = $sample.Sha256
            $bundlePath = Join-Path $temporary $sampleName
            Invoke-PublicDownload -Uri $sample.Url -OutFile $bundlePath
            if ((Get-Item -LiteralPath $bundlePath).Length -ne $sampleSize -or (Get-Sha256Hex $bundlePath) -cne $sampleSha) { Fail "Public $platform bundle failed integrity verification: $sampleName" }
        }
        if ($isVersionTwo) {
            $stateName = "addressables-content-state-$suffix.bin"
            $statePath = Join-Path $temporary $stateName
            Invoke-PublicDownload -Uri "https://github.com/$Repository/releases/download/$Tag/$stateName" -OutFile $statePath
            if ((Get-Sha256Hex $statePath) -cne (Get-Sha256Hex (Join-Path $root $stateName))) {
                Fail "Public $platform content state bytes do not match."
            }
        }
    }
}
catch {
    $verificationFailure = $_
    try {
        Invoke-Gh @('release','delete',$Tag,'--repo',$Repository,'--yes')
    }
    catch {
        throw "Public release verification failed and automatic release deletion also failed. Run 'gh release delete $Tag --repo $Repository --yes' after investigating. Original failure: $($verificationFailure.Exception.Message). Cleanup failure: $($_.Exception.Message)"
    }
    throw "Public release verification failed; the newly created release $Tag was deleted. Correct the payload and publish a new immutable tag. Failure: $($verificationFailure.Exception.Message)"
}
finally {
    if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary -Recurse -Force }
}

Write-Output "Card content release $Tag was published and independently verified over public HTTP."
