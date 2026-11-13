param(
    [ValidateSet('EditMode','PlayMode','StandaloneWindows64')][string]$Platform = 'EditMode',
    [string]$Filter = '',
    [switch]$NoGraphics
)
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$runId = [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ') + '-' + $Platform
$runPath = Join-Path $projectPath ('Test Case Result\_report83_raw\' + $runId)
$null = New-Item -ItemType Directory -Path $runPath -Force
$unityPath = 'D:\Unity\6000.3.9f1\Editor\Unity.exe'
if (-not (Test-Path -LiteralPath $unityPath)) { throw "Unity executable missing: $unityPath" }
function Quote-Argument([string]$Value) {
    return '"' + [regex]::Replace([regex]::Replace($Value, '(\\*)"', '$1$1\"'), '(\\+)$', '$1$1') + '"'
}
function Save-SourceHashes([string]$Path) {
    $inputs = @(Get-ChildItem -LiteralPath (Join-Path $projectPath 'Assets') -Recurse -File |
        Where-Object { $_.Extension -in @('.cs','.asmdef','.json','.unity','.prefab','.asset','.shader','.shadervariants','.ttf','.otf') })
    $inputs += @(Get-ChildItem -LiteralPath (Join-Path $projectPath 'ProjectSettings') -File)
    $inputs += @(Get-Item -LiteralPath (Join-Path $projectPath 'Packages\manifest.json'),(Join-Path $projectPath 'Packages\packages-lock.json'))
    $runtimeFontHashes = @()
    $rows = $inputs |
        Sort-Object FullName | ForEach-Object {
            $relative = $_.FullName.Substring($projectPath.Length + 1)
            $fullHash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
            $sourceHash = $fullHash
            if ($relative -in @('Assets\Resources\UA-UI\Barlow-Regular SDF.asset','Assets\Resources\UA-UI\BarlowCondensed-Bold SDF.asset')) {
                # TMP persists generated glyph/kerning/atlas caches during graphics tests.
                # Hash authored font configuration and the source TTF, and separately retain full cache hashes.
                $fontText = Get-Content -Raw -LiteralPath $_.FullName
                $stable = [regex]::Replace($fontText, '(?ms)^  (?:m_GlyphTable|m_CharacterTable|m_AtlasTextures|m_AtlasTextureIndex|m_UsedGlyphRects|m_FreeGlyphRects|m_FontFeatureTable|m_ShouldReimportFontFeatures):.*?(?=^  [A-Za-z_][^:\r\n]*:|\z)', '')
                $stable = [regex]::Replace($stable, '(?ms)^--- !u!28 .*?(?=^--- |\z)', '')
                $hasher = [System.Security.Cryptography.SHA256]::Create()
                try { $sourceHash = [BitConverter]::ToString($hasher.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($stable))).Replace('-','') }
                finally { $hasher.Dispose() }
                $runtimeFontHashes += [pscustomobject]@{ path=$relative; full_sha256=$fullHash; authored_configuration_sha256=$sourceHash }
                $cacheSnapshot = $Path -replace '\.csv$', ''
                $null = New-Item -ItemType Directory -Path $cacheSnapshot -Force
                Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $cacheSnapshot $_.Name)
            }
            [pscustomobject]@{ path=$relative; sha256=$sourceHash }
        }
    $rows | Export-Csv -LiteralPath $Path -NoTypeInformation
    $runtimeFontHashes | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath ($Path -replace 'source-', 'font-cache-' -replace '\.csv$', '.json')
}
$unityArguments = @('-batchmode','-projectPath',$projectPath,'-runTests','-testPlatform',$Platform,
    '-testResults',(Join-Path $runPath 'results.xml'),'-logFile',(Join-Path $runPath 'Editor.log'))
if ($NoGraphics) { $unityArguments += '-nographics' }
if ($Filter) { $unityArguments += @('-testFilter',$Filter) }
if ($Platform -eq 'StandaloneWindows64') {
    $unityArguments += @('-buildTarget','StandaloneWindows64','-playerHeartbeatTimeout','180')
}
$metadata = [ordered]@{
    run_id=$runId; started_utc=[DateTime]::UtcNow.ToString('o'); platform=$Platform
    project=$projectPath; unity=$unityPath; filter=$Filter; graphics=(-not $NoGraphics)
    arguments=$unityArguments; git_commit=(& git -C $projectPath rev-parse HEAD)
    working_tree_dirty=([bool](& git -C $projectPath status --porcelain))
    os=[Environment]::OSVersion.VersionString; architecture=[Environment]::Is64BitOperatingSystem
}
$manifestPath = Join-Path $projectPath 'docs\testing\report-83-manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath)) { throw 'Build the report manifest before executing tests.' }
Copy-Item -LiteralPath $manifestPath -Destination (Join-Path $runPath 'manifest.json')
$metadata.manifest_sha256 = (Get-FileHash -LiteralPath $manifestPath -Algorithm SHA256).Hash
$metadata.font_fingerprint_policy = 'The two dynamic TMP font assets exclude generated glyph/kerning/atlas caches from authored-source hashes; full before/after cache hashes are separately retained. Source TTFs and authored font configuration remain hashed.'
Save-SourceHashes (Join-Path $runPath 'source-before.csv')
$metadata | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $runPath 'run-info.json') -Encoding UTF8
Write-Output "REPORT_RUN_PATH=$runPath"
$process = Start-Process -FilePath $unityPath -ArgumentList (($unityArguments | ForEach-Object { Quote-Argument $_ }) -join ' ') -PassThru -WindowStyle Hidden
@{ pid=$process.Id; run_path=$runPath } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $runPath 'process.json')
$process.WaitForExit()
Save-SourceHashes (Join-Path $runPath 'source-after.csv')
@{ exit_code=$process.ExitCode; finished_utc=[DateTime]::UtcNow.ToString('o') } | ConvertTo-Json |
    Set-Content -LiteralPath (Join-Path $runPath 'exit.json')
$xmlPath = Join-Path $runPath 'results.xml'
if (-not (Test-Path -LiteralPath $xmlPath)) {
    Get-Content -LiteralPath (Join-Path $runPath 'Editor.log') -Tail 35
    throw "Unity produced no result XML; exit=$($process.ExitCode). Run: $runPath"
}
[xml]$result = Get-Content -Raw -LiteralPath $xmlPath
Write-Output "RESULT total=$($result.'test-run'.total) passed=$($result.'test-run'.passed) failed=$($result.'test-run'.failed) skipped=$($result.'test-run'.skipped) exit=$($process.ExitCode)"
$result.SelectNodes('//test-case[@result="Failed"]') | ForEach-Object {
    Write-Output $_.fullname
    Write-Output $_.failure.message
}
if ($process.ExitCode -ne 0 -or [int]$result.'test-run'.failed -gt 0) { exit 1 }
