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

function Assert-NoDuplicateJsonObjectKeys([string]$Json, [string]$Context) {
    try { $document = [Text.Json.JsonDocument]::Parse($Json) }
    catch { Fail "$Context is not valid strict JSON: $($_.Exception.Message)" }
    try {
        function Visit-JsonElement($Element, [string]$Path) {
            if ($Element.ValueKind -eq [Text.Json.JsonValueKind]::Object) {
                $names = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
                foreach ($property in $Element.EnumerateObject()) {
                    if (-not $names.Add($property.Name)) { Fail "$Context contains duplicate JSON key $Path$($property.Name)." }
                    Visit-JsonElement $property.Value "$Path$($property.Name)."
                }
            }
            elseif ($Element.ValueKind -eq [Text.Json.JsonValueKind]::Array) {
                $index = 0
                foreach ($item in $Element.EnumerateArray()) {
                    Visit-JsonElement $item "$Path[$index]."
                    $index++
                }
            }
        }
        Visit-JsonElement $document.RootElement ''
    }
    finally { $document.Dispose() }
}

function Read-JsonObject([string]$Path, [string]$Context) {
    $json = Get-Content -LiteralPath $Path -Raw
    Assert-NoDuplicateJsonObjectKeys $json $Context
    try { $document = [Text.Json.JsonDocument]::Parse($json) }
    catch { Fail "$Context is not valid JSON: $($_.Exception.Message)" }
    try {
        if ($document.RootElement.ValueKind -ne [Text.Json.JsonValueKind]::Object) { Fail "$Context must be an object." }
        return $document.RootElement.Clone()
    }
    finally { $document.Dispose() }
}

function Assert-ExactKeys([Text.Json.JsonElement]$Value, [string[]]$Expected, [string]$Context) {
    if ($Value.ValueKind -ne [Text.Json.JsonValueKind]::Object) { Fail "$Context must be an object." }
    $wanted = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($name in $Expected) { $null = $wanted.Add($name) }
    $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($property in $Value.EnumerateObject()) {
        if (-not $wanted.Contains($property.Name)) { Fail "$Context.$($property.Name) is unknown." }
        $null = $seen.Add($property.Name)
    }
    foreach ($name in $Expected) {
        if (-not $seen.Contains($name)) { Fail "$Context.$name is required." }
    }
}

function Get-RequiredJsonProperty([Text.Json.JsonElement]$Object, [string]$Name, [string]$Context) {
    $property = [Text.Json.JsonElement]::new()
    if (-not $Object.TryGetProperty($Name, [ref]$property) -or $property.ValueKind -eq [Text.Json.JsonValueKind]::Null) { Fail "$Context.$Name is required." }
    return $property
}

function Require-JsonString([Text.Json.JsonElement]$Object, [string]$Name, [string]$Context) {
    $property = Get-RequiredJsonProperty $Object $Name $Context
    if ($property.ValueKind -ne [Text.Json.JsonValueKind]::String -or [string]::IsNullOrWhiteSpace($property.GetString())) { Fail "$Context.$Name must be a non-empty string." }
    return $property.GetString()
}

function Require-JsonInt32([Text.Json.JsonElement]$Object, [string]$Name, [string]$Context) {
    $property = Get-RequiredJsonProperty $Object $Name $Context
    if ($property.ValueKind -ne [Text.Json.JsonValueKind]::Number) { Fail "$Context.$Name must be an integer." }
    try { return $property.GetInt32() }
    catch { Fail "$Context.$Name must be an Int32 integer." }
}

function Require-JsonInt64([Text.Json.JsonElement]$Object, [string]$Name, [string]$Context) {
    $property = Get-RequiredJsonProperty $Object $Name $Context
    if ($property.ValueKind -ne [Text.Json.JsonValueKind]::Number) { Fail "$Context.$Name must be an integer." }
    try { return $property.GetInt64() }
    catch { Fail "$Context.$Name must be an Int64 integer." }
}

function Assert-SafeFileName([string]$Name, [string]$Context) {
    if ([string]::IsNullOrWhiteSpace($Name) -or [IO.Path]::IsPathRooted($Name) -or
        $Name.Contains('/') -or $Name.Contains('\') -or $Name.Contains('..') -or
        $Name.EndsWith('.') -or $Name.EndsWith(' ') -or $Name.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0) {
        Fail "$Context must be a safe single file name."
    }
    foreach ($character in $Name.ToCharArray()) {
        if ([int][char]$character -lt 32 -or '<>:"|?*'.IndexOf($character) -ge 0) { Fail "$Context must be a safe single file name." }
    }
    $baseName = $Name.Split('.')[0].ToUpperInvariant()
    if ($baseName -in @('CON','PRN','AUX','NUL') -or $baseName -match '^(COM|LPT)[1-9¹²³]$') { Fail "$Context must be a safe single file name." }
}

function Assert-ReleaseUrl([string]$Url, [string]$AssetName, [string]$ExpectedTag, [string]$ExpectedRepository, [string]$Context) {
    $expected = "https://github.com/$ExpectedRepository/releases/download/$ExpectedTag/$AssetName"
    if ($Url -cne $expected) { Fail "$Context must equal immutable release URL $expected." }
}

function Assert-Manifest([Text.Json.JsonElement]$Manifest, [string]$Platform, [string]$Root, [string]$ExpectedTag, [string]$ExpectedRepository, [switch]$VerifyLocalAssets) {
    Assert-ExactKeys $Manifest @('SchemaVersion','ContentVersion','Platform','CatalogUrl','CatalogHash','TotalBytes','Bundles') "$Platform manifest"
    if ((Require-JsonInt32 $Manifest 'SchemaVersion' "$Platform manifest") -ne 1) { Fail "$Platform manifest SchemaVersion must be 1." }
    if ((Require-JsonString $Manifest 'ContentVersion' "$Platform manifest") -cne $ExpectedTag) { Fail "$Platform manifest ContentVersion does not match -Tag." }
    if ((Require-JsonString $Manifest 'Platform' "$Platform manifest") -cne $Platform) { Fail "$Platform manifest Platform is incorrect." }
    $suffix = if ($Platform -eq 'WindowsPlayer') { 'windows' } elseif ($Platform -eq 'Android') { 'android' } else { Fail "Unsupported platform $Platform." }
    $catalogName = "catalog-$suffix.json"
    $catalogUrl = Require-JsonString $Manifest 'CatalogUrl' "$Platform manifest"
    Assert-ReleaseUrl $catalogUrl $catalogName $ExpectedTag $ExpectedRepository "$Platform CatalogUrl"
    $catalogHash = Require-JsonString $Manifest 'CatalogHash' "$Platform manifest"
    if ($catalogHash -notmatch '^[0-9a-f]{32}$') { Fail "$Platform manifest CatalogHash is not 32 lowercase hexadecimal characters." }
    $bundles = Get-RequiredJsonProperty $Manifest 'Bundles' "$Platform manifest"
    if ($bundles.ValueKind -ne [Text.Json.JsonValueKind]::Array) { Fail "$Platform manifest Bundles must be an array." }

    $names = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    [Int64]$total = 0
    $index = 0
    foreach ($bundle in $bundles.EnumerateArray()) {
        $context = "$Platform manifest Bundles[$index]"
        Assert-ExactKeys $bundle @('Name','Url','SizeBytes','Hash128','Sha256') $context
        $name = Require-JsonString $bundle 'Name' $context
        Assert-SafeFileName $name "$Platform bundle Name"
        if (-not $names.Add($name)) { Fail "$Platform manifest contains duplicate bundle asset $name." }
        Assert-ReleaseUrl (Require-JsonString $bundle 'Url' $context) $name $ExpectedTag $ExpectedRepository "$Platform bundle Url"
        $hash128 = Require-JsonString $bundle 'Hash128' $context
        if ($hash128 -notmatch '^[0-9a-f]{32}$') { Fail "$Platform bundle $name Hash128 is invalid." }
        $sha256 = Require-JsonString $bundle 'Sha256' $context
        if ($sha256 -notmatch '^[0-9a-f]{64}$') { Fail "$Platform bundle $name Sha256 is invalid." }
        $size = Require-JsonInt64 $bundle 'SizeBytes' $context
        try { $total = $total + $size } catch { Fail "$Platform bundle $name SizeBytes overflows." }
        if ($size -lt 0) { Fail "$Platform bundle $name SizeBytes is negative." }
        if ($VerifyLocalAssets) {
            $path = Join-Path $Root $name
            if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { Fail "$Platform bundle asset is missing: $name" }
            $item = Get-Item -LiteralPath $path
            if ($item.Length -ne $size) { Fail "$Platform bundle size does not match: $name" }
            if ((Get-Sha256Hex $path) -cne $sha256) { Fail "$Platform bundle SHA-256 does not match: $name" }
        }
        $index++
    }
    if ($total -ne (Require-JsonInt64 $Manifest 'TotalBytes' "$Platform manifest")) { Fail "$Platform manifest TotalBytes is not the sum of bundle sizes." }
    if ($VerifyLocalAssets) {
        $catalogPath = Join-Path $Root $catalogName
        if (-not (Test-Path -LiteralPath $catalogPath -PathType Leaf)) { Fail "$Platform catalog asset is missing: $catalogName" }
        if ((Get-CatalogHash $catalogPath) -cne $catalogHash) { Fail "$Platform catalog bytes do not match CatalogHash." }
    }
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
$windowsManifest = Read-JsonObject $windowsManifestPath 'Windows manifest'
$androidManifest = Read-JsonObject $androidManifestPath 'Android manifest'
Assert-Manifest $windowsManifest 'WindowsPlayer' $root $Tag $Repository -VerifyLocalAssets
Assert-Manifest $androidManifest 'Android' $root $Tag $Repository -VerifyLocalAssets

$releaseNames = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($manifestName in @('content-manifest-windows.json','content-manifest-android.json','catalog-windows.json','catalog-android.json')) {
    if (-not $releaseNames.Add($manifestName)) { Fail "Duplicate release asset $manifestName." }
}
foreach ($manifest in @($windowsManifest, $androidManifest)) {
    foreach ($bundle in $manifest.GetProperty('Bundles').EnumerateArray()) {
        $name = $bundle.GetProperty('Name').GetString()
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
        $manifest = Read-JsonObject $manifestPath "public $platform manifest"
        Assert-Manifest $manifest $platform $temporary $Tag $Repository
        $catalogName = "catalog-$suffix.json"
        $catalogPath = Join-Path $temporary $catalogName
        Invoke-PublicDownload -Uri "https://github.com/$Repository/releases/download/$Tag/$catalogName" -OutFile $catalogPath
        if ((Get-CatalogHash $catalogPath) -cne $manifest.GetProperty('CatalogHash').GetString()) { Fail "Public $platform catalog bytes do not match CatalogHash." }
        $sampleFound = $false
        foreach ($bundle in $manifest.GetProperty('Bundles').EnumerateArray()) { $sample = $bundle; $sampleFound = $true; break }
        if (-not $sampleFound) { Fail "Public $platform manifest has no bundle to verify." }
        $sampleName = $sample.GetProperty('Name').GetString()
        $sampleSize = $sample.GetProperty('SizeBytes').GetInt64()
        $sampleSha = $sample.GetProperty('Sha256').GetString()
        $bundlePath = Join-Path $temporary $sampleName
        Invoke-PublicDownload -Uri ($sample.GetProperty('Url').GetString()) -OutFile $bundlePath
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
