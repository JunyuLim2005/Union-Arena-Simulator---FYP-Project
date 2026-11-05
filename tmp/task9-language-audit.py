import pathlib, re, json

root = pathlib.Path(r'C:\Users\Inori\Unity\FYP')
han = re.compile(r'[\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff]')
results = []
for rel, owned_root in [
    ('Assets/Scenes/UA/UA Tutorial Bootstrap.unity', None),
    ('Assets/Scenes/UA/UA Battle Zone.unity', 'Tutorial Overlay'),
]:
    source = (root / rel).read_text(encoding='utf-8-sig')
    docs = {int(match.group(1)): match.group(2) for match in re.finditer(r'^--- !u!\d+ &(-?\d+)\s*\n(.*?)(?=^--- !u!|\Z)', source, re.M | re.S)}
    names, transforms = {}, {}
    for file_id, text in docs.items():
        name = re.search(r'^  m_Name: (.*)$', text, re.M)
        if name and text.startswith('GameObject:'):
            names[file_id] = name.group(1).strip()
        game_object = re.search(r'^  m_GameObject: \{fileID: (-?\d+)\}', text, re.M)
        father = re.search(r'^  m_Father: \{fileID: (-?\d+)\}', text, re.M)
        if game_object and father:
            transforms[file_id] = (int(game_object.group(1)), int(father.group(1)))
    if owned_root:
        root_ids = [key for key, (go, parent) in transforms.items() if names.get(go) == owned_root]
        assert len(root_ids) == 1, root_ids
        owned_transforms = set(root_ids)
        while True:
            children = {key for key, (go, parent) in transforms.items() if parent in owned_transforms}
            if children <= owned_transforms:
                break
            owned_transforms |= children
        owned_go = {transforms[key][0] for key in owned_transforms}
    else:
        owned_go = set(names)
    texts = []
    for file_id, text in docs.items():
        go = re.search(r'^  m_GameObject: \{fileID: (-?\d+)\}', text, re.M)
        label = re.search(r'^  m_(?:text|Text): ?(.*)$', text, re.M)
        if not go or not label or int(go.group(1)) not in owned_go:
            continue
        visible = re.sub(r'\\u([0-9a-fA-F]{4})', lambda m: chr(int(m.group(1), 16)), label.group(1))
        texts.append({'gameObject': names.get(int(go.group(1))), 'text': visible, 'containsHan': bool(han.search(visible))})
    assert texts, rel
    assert not any(item['containsHan'] for item in texts), texts
    results.append({'scene': rel, 'ownedRoot': owned_root or 'all', 'ownedGameObjects': len(owned_go), 'visibleTextCount': len(texts), 'texts': texts})
print(json.dumps(results, ensure_ascii=False, indent=2))
print('TUTORIAL_OWNED_SCENE_VISIBLE_HAN=0')
