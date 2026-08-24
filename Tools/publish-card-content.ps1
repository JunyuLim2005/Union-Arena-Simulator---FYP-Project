[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9][A-Za-z0-9._-]*$')][string]$Tag,
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$')][string]$Repository,
    [Parameter(Mandatory = $true)][string]$PublishRoot,
    [switch]$ValidateOnly,
    [string]$GhExecutable = 'gh',
    [scriptblock]$PublicDownloadCommand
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

function Assert-ExactKeys([hashtable]$Value, [string[]]$Expected, [string]$Context) {
    $actual = @($Value.Keys | Sort-Object)
    $wanted = @($Expected | Sort-Object)
    if (($actual -join "`0") -ne ($wanted -join "`0")) { Fail "$Context has missing or unknown fields." }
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
    try { $value = $json | ConvertFrom-Json -AsHashtable -Depth 16 }
    catch { Fail "$Context is not valid JSON: $($_.Exception.Message)" }
    if ($null -eq $value -or -not ($value -is [hashtable])) { Fail "$Context must be an object." }
    return $value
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

function Assert-Manifest([hashtable]$Manifest, [string]$Platform, [string]$Root, [string]$ExpectedTag, [string]$ExpectedRepository, [switch]$VerifyLocalAssets) {
    Assert-ExactKeys $Manifest @('SchemaVersion','ContentVersion','Platform','CatalogUrl','CatalogHash','TotalBytes','Bundles') "$Platform manifest"
    if ($Manifest.SchemaVersion -ne 1) { Fail "$Platform manifest SchemaVersion must be 1." }
    if ($Manifest.ContentVersion -cne $ExpectedTag) { Fail "$Platform manifest ContentVersion does not match -Tag." }
    if ($Manifest.Platform -cne $Platform) { Fail "$Platform manifest Platform is incorrect." }
    $suffix = if ($Platform -eq 'WindowsPlayer') { 'windows' } elseif ($Platform -eq 'Android') { 'android' } else { Fail "Unsupported platform $Platform." }
    $catalogName = "catalog-$suffix.json"
    Assert-ReleaseUrl ([string]$Manifest.CatalogUrl) $catalogName $ExpectedTag $ExpectedRepository "$Platform CatalogUrl"
    if ([string]$Manifest.CatalogHash -notmatch '^[0-9a-f]{32}$') { Fail "$Platform CatalogHash is not 32 lowercase hexadecimal characters." }
    if ($null -eq $Manifest.Bundles -or -not ($Manifest.Bundles -is [Collections.IEnumerable])) { Fail "$Platform Bundles must be an array." }

    $names = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    [Int64]$total = 0
    foreach ($bundle in @($Manifest.Bundles)) {
        if (-not ($bundle -is [hashtable])) { Fail "$Platform bundle must be an object." }
        Assert-ExactKeys $bundle @('Name','Url','SizeBytes','Hash128','Sha256') "$Platform bundle"
        $name = [string]$bundle.Name
        Assert-SafeFileName $name "$Platform bundle Name"
        if (-not $names.Add($name)) { Fail "$Platform manifest contains duplicate bundle asset $name." }
        Assert-ReleaseUrl ([string]$bundle.Url) $name $ExpectedTag $ExpectedRepository "$Platform bundle Url"
        if ([string]$bundle.Hash128 -notmatch '^[0-9a-f]{32}$') { Fail "$Platform bundle $name Hash128 is invalid." }
        if ([string]$bundle.Sha256 -notmatch '^[0-9a-f]{64}$') { Fail "$Platform bundle $name Sha256 is invalid." }
        try { $total = $total + [Int64]$bundle.SizeBytes } catch { Fail "$Platform bundle $name SizeBytes overflows." }
        if ($bundle.SizeBytes -lt 0) { Fail "$Platform bundle $name SizeBytes is negative." }
        if ($VerifyLocalAssets) {
            $path = Join-Path $Root $name
            if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { Fail "$Platform bundle asset is missing: $name" }
            $item = Get-Item -LiteralPath $path
            if ($item.Length -ne [Int64]$bundle.SizeBytes) { Fail "$Platform bundle size does not match: $name" }
            if ((Get-Sha256Hex $path) -cne [string]$bundle.Sha256) { Fail "$Platform bundle SHA-256 does not match: $name" }
        }
    }
    if ($total -ne [Int64]$Manifest.TotalBytes) { Fail "$Platform TotalBytes is not the sum of bundle sizes." }
    if ($VerifyLocalAssets) {
        $catalogPath = Join-Path $Root $catalogName
        if (-not (Test-Path -LiteralPath $catalogPath -PathType Leaf)) { Fail "$Platform catalog asset is missing: $catalogName" }
        if ((Get-CatalogHash $catalogPath) -cne [string]$Manifest.CatalogHash) { Fail "$Platform catalog bytes do not match CatalogHash." }
    }
}

function Invoke-Gh([string[]]$Arguments) {
    & $GhExecutable @Arguments
    if ($LASTEXITCODE -ne 0) { throw "gh $($Arguments -join ' ') failed with exit code $LASTEXITCODE." }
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
foreach ($bundle in @($windowsManifest.Bundles) + @($androidManifest.Bundles)) {
    if (-not $releaseNames.Add([string]$bundle.Name)) { Fail "Windows and Android cannot share release asset name $($bundle.Name)." }
}

$assets = @(Get-ChildItem -LiteralPath $root -File | Sort-Object Name | ForEach-Object FullName)
if ($assets.Count -ne $releaseNames.Count) { Fail 'PublishRoot contains unexpected or missing release assets.' }
foreach ($asset in $assets) { if (-not $releaseNames.Contains([IO.Path]::GetFileName($asset))) { Fail "Unexpected release asset $asset." } }
if ($ValidateOnly) { Write-Output 'Card content publish validation passed (ValidateOnly).'; return }

$releaseCreated = $false
try {
    Invoke-Gh @('release','create',$Tag,'--repo',$Repository,'--title',$Tag,'--generate-notes','--draft')
    $releaseCreated = $true
    Invoke-Gh (@('release','upload',$Tag,'--repo',$Repository) + $assets)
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
        if ((Get-CatalogHash $catalogPath) -cne [string]$manifest.CatalogHash) { Fail "Public $platform catalog bytes do not match CatalogHash." }
        $sample = @($manifest.Bundles | Select-Object -First 1)
        if ($sample.Count -eq 0) { Fail "Public $platform manifest has no bundle to verify." }
        $bundlePath = Join-Path $temporary ([string]$sample[0].Name)
        Invoke-PublicDownload -Uri ([string]$sample[0].Url) -OutFile $bundlePath
        if ((Get-Item -LiteralPath $bundlePath).Length -ne [Int64]$sample[0].SizeBytes -or (Get-Sha256Hex $bundlePath) -cne [string]$sample[0].Sha256) { Fail "Public $platform sample bundle failed integrity verification." }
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
