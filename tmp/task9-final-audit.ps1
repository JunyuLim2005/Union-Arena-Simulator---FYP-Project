$ErrorActionPreference='Stop'
Set-Location 'C:\Users\Inori\Unity\FYP'
$manifest=(Get-Content .superpowers/task9-protected-backup/manifest.json -Raw -Encoding UTF8 | ConvertFrom-Json)
$hasher=[Security.Cryptography.SHA256]::Create()
$differences=@()
foreach($entry in $manifest) {
    $actual='MISSING'
    if([IO.File]::Exists($entry.Path)) {
        $stream=[IO.File]::OpenRead($entry.Path)
        try { $actual=[BitConverter]::ToString($hasher.ComputeHash($stream)).Replace('-','') } finally { $stream.Dispose() }
    }
    if($actual -ne $entry.Hash) { $differences += $entry.Relative }
}
Write-Output "FINAL_PROTECTED_SHA256_MATCH=$($manifest.Count - $differences.Count)/$($manifest.Count)"
if($differences.Count) { $differences; throw 'Protected-file final hash mismatch.' }
$knownScenes=@($manifest | Where-Object { $_.Relative -match '\.unity(\.meta)?$' } | ForEach-Object { $_.Path })
$newScenes=@(Get-ChildItem Assets -File -Recurse | Where-Object { $_.Name -match '\.unity(\.meta)?$' -and $_.FullName -notin $knownScenes })
Write-Output "NEW_SCENE_OR_META_COUNT=$($newScenes.Count)"
if($newScenes.Count) { throw 'Unexpected new scene/meta.' }
$paths=@('Assets/Scenes/UA/UA Tutorial Bootstrap.unity','Assets/Scenes/UA/UA Main Menu.unity','Assets/Scenes/UA/UA Battle Zone.unity','ProjectSettings/EditorBuildSettings.asset')
foreach($path in $paths) {
    $head=git rev-parse "HEAD:$path"
    $working=git hash-object -- $path
    Write-Output "HEAD_BLOB_MATCH=$($head -eq $working) $path SHA256=$((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash)"
    if($head -ne $working) { throw 'Formal scene/settings differ from HEAD.' }
}
$expected=@('Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity','Assets/Scenes/UA/UA Main Menu.unity','Assets/Scenes/UA/UA Settings.unity','Assets/Scenes/UA/UA Tutorial Bootstrap.unity','Assets/Scenes/UA/UA Network Bootstrap.unity','Assets/Scenes/UA/UA Online Lobby.unity','Assets/Scenes/UA/UA Battle Zone.unity','Assets/Scenes/UA/UA Deck Builder Scene.unity')
$actualPaths=@(Select-String -LiteralPath ProjectSettings/EditorBuildSettings.asset -Pattern '^    path: (.*)$' | ForEach-Object { $_.Matches[0].Groups[1].Value })
if(($actualPaths -join '|') -ne ($expected -join '|')) { throw 'Build Settings order differs.' }
Write-Output 'BUILD_SETTINGS_EXACT_ORDER=8/8'
git diff --exit-code -- Assets ProjectSettings Tools
Write-Output "RUNTIME_TEST_SCENE_SETTINGS_DIFF_EXIT=$LASTEXITCODE"
if($LASTEXITCODE -ne 0) { throw 'Unexpected product diff.' }
git diff --check
Write-Output "GLOBAL_DIFF_CHECK_EXIT=$LASTEXITCODE"
git diff --check -- docs/testing/ua-tutorial-acceptance-checklist.md
Write-Output "DOC_SCOPED_DIFF_CHECK_EXIT=$LASTEXITCODE"
git status --short
