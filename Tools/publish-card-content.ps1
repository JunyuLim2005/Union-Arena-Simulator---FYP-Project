[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9][A-Za-z0-9._-]*$')][string]$Tag,
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$')][string]$Repository,
    [Parameter(Mandatory = $true)][string]$PublishRoot,
    [switch]$ValidateOnly,
    [string]$GhExecutable = 'gh',
    [scriptblock]$PublicDownloadCommand,
    [scriptblock]$CardDataValidationCommand
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Fail([string]$Message) { throw "Card content publish validation failed: $Message" }

function Get-Sha256Hex([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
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
Invoke-ManifestValidation $windowsManifestPath 'WindowsPlayer' $root $Tag $Repository -VerifyLocalAssets
Invoke-ManifestValidation $androidManifestPath 'Android' $root $Tag $Repository -VerifyLocalAssets
$windowsManifest = Read-JsonObject $windowsManifestPath
$androidManifest = Read-JsonObject $androidManifestPath

$releaseNames = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($manifestName in @('content-manifest-windows.json','content-manifest-android.json','catalog-windows.json','catalog-android.json')) {
    if (-not $releaseNames.Add($manifestName)) { Fail "Duplicate release asset $manifestName." }
}
foreach ($manifest in @($windowsManifest, $androidManifest)) {
    foreach ($bundle in @($manifest.Bundles)) {
        $name = $bundle.Name
        if (-not $releaseNames.Add($name)) { Fail "Windows and Android cannot share release asset name $name." }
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
        Invoke-ManifestValidation $manifestPath $platform $temporary $Tag $Repository
        $manifest = Read-JsonObject $manifestPath
        $catalogName = "catalog-$suffix.json"
        $catalogPath = Join-Path $temporary $catalogName
        Invoke-PublicDownload -Uri "https://github.com/$Repository/releases/download/$Tag/$catalogName" -OutFile $catalogPath
        if ((Get-CatalogHash $catalogPath) -cne $manifest.CatalogHash) { Fail "Public $platform catalog bytes do not match CatalogHash." }
        $bundles = @($manifest.Bundles)
        if ($bundles.Count -eq 0) { Fail "Public $platform manifest has no bundle to verify." }
        $sample = $bundles[0]
        $sampleName = $sample.Name
        $sampleSize = [Int64]$sample.SizeBytes
        $sampleSha = $sample.Sha256
        $bundlePath = Join-Path $temporary $sampleName
        Invoke-PublicDownload -Uri $sample.Url -OutFile $bundlePath
        if ((Get-Item -LiteralPath $bundlePath).Length -ne $sampleSize -or (Get-Sha256Hex $bundlePath) -cne $sampleSha) { Fail "Public $platform sample bundle failed integrity verification." }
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
