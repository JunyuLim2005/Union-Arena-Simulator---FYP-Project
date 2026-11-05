$ErrorActionPreference='Stop'
$audit=@()
foreach($scene in @(@('Assets/Scenes/UA/UA Tutorial Bootstrap.unity',''),@('Assets/Scenes/UA/UA Battle Zone.unity','Tutorial Overlay'))) {
    $source=Get-Content -Raw -Encoding UTF8 -LiteralPath $scene[0]
    $docs=@{}; $names=@{}; $transforms=@{}
    foreach($match in [regex]::Matches($source,'(?ms)^--- !u!\d+ &(-?\d+)\s*\r?\n(.*?)(?=^--- !u!|\z)')) {
        $id=$match.Groups[1].Value; $body=$match.Groups[2].Value; $docs[$id]=$body
        $name=[regex]::Match($body,'(?m)^  m_Name: (.*)$')
        if($name.Success -and $body.StartsWith('GameObject:')) { $names[$id]=$name.Groups[1].Value.Trim() }
        $go=[regex]::Match($body,'(?m)^  m_GameObject: \{fileID: (-?\d+)\}')
        $father=[regex]::Match($body,'(?m)^  m_Father: \{fileID: (-?\d+)\}')
        if($go.Success -and $father.Success) { $transforms[$id]=@($go.Groups[1].Value,$father.Groups[1].Value) }
    }
    $owned=@{}
    if($scene[1]) {
        $rootIds=@($transforms.Keys | Where-Object { $names[$transforms[$_][0]] -eq $scene[1] })
        if($rootIds.Count -ne 1) { throw 'Owned root must be unique.' }
        $tree=@{}; $tree[$rootIds[0]]=$true
        do { $count=$tree.Count; foreach($id in $transforms.Keys) { if($tree.ContainsKey($transforms[$id][1])) { $tree[$id]=$true } } } while($tree.Count -ne $count)
        foreach($id in $tree.Keys) { $owned[$transforms[$id][0]]=$true }
    } else { foreach($id in $names.Keys) { $owned[$id]=$true } }
    $texts=@()
    foreach($id in $docs.Keys) {
        $body=$docs[$id]
        $go=[regex]::Match($body,'(?m)^  m_GameObject: \{fileID: (-?\d+)\}')
        $label=[regex]::Match($body,'(?ms)^  m_(?:text|Text): ?(.*?)(?=^  [a-zA-Z_][a-zA-Z0-9_]*:|\z)')
        if($go.Success -and $label.Success -and $owned.ContainsKey($go.Groups[1].Value)) {
            $value=[regex]::Replace($label.Groups[1].Value.Trim(),'\\u([0-9a-fA-F]{4})',{param($m) [string][char][convert]::ToInt32($m.Groups[1].Value,16)})
            if($value -match '[\p{IsCJKUnifiedIdeographs}\p{IsCJKUnifiedIdeographsExtensionA}]') { throw "Player-visible Han: $value" }
            $texts += [pscustomobject]@{GameObject=$names[$go.Groups[1].Value];Text=$value}
        }
    }
    if(-not $texts.Count) { throw 'No owned visible texts found.' }
    $audit += [pscustomobject]@{Scene=$scene[0];OwnedRoot=$scene[1];OwnedGameObjects=$owned.Count;VisibleTextCount=$texts.Count;Texts=$texts}
}
$audit | ConvertTo-Json -Depth 6
Write-Output 'TUTORIAL_OWNED_SCENE_VISIBLE_HAN=0'

