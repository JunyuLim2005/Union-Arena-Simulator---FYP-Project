# UA 战斗区域 Tile 样式一致化实施计划

> **供智能代理执行：** 必须使用 superpowers:subagent-driven-development（推荐）或 superpowers:executing-plans，按任务逐项实施。步骤使用复选框（`- [ ]`）追踪。

**目标：** 在不移动玩家三区位置的前提下，让玩家与对手的 Deck、Graveyard、Remove 采用同一套 Tile 视觉与交互结构，并同步网络实现分支的 Battle Screen 视觉字段。

**架构：** `UANetworkSceneBuilder` 继续作为场景迁移的唯一入口。它会把玩家既有三区的根 RectTransform 规范化成与对手相同的 `Image`、`Label`、`Count` 与按键结构，再把两个权威面板绑定到新控制项。场景建造器同时持久化 `abaafa47` 的 Phase Section、Opponent Zone Panel 与 SimHei 材质视觉字段；测试只验证这项新契约，避免修改既有响应式布局失败的断言。

**技术栈：** Unity 6000.3.9f1、C#、UGUI、TextMeshPro、Unity Test Framework、NUnit。

## 全局约束

- 工作目录：`C:/Users/Inori/Unity/FYP/.worktrees/ua-eva-network-impl`；目标分支：`codex/remote-card-art`。
- Battle Screen 视觉参考是 `codex/ua-eva-network-impl` 的提交 `abaafa47`（`ui update`），不是旧的 `network` 分支。
- 玩家 Deck、Graveyard、Remove 的锚点与尺寸分别保持 `(0.75, 0.48)`、`(0.75, 0.30)`、`(0.25, 0.30)`，且每个 Tile 尺寸保持 `(100, 140)`；不得改变位置。
- 玩家和对手 Tile 都使用 `new Color(0.12f, 0.17f, 0.24f, 0.9f)`、一个 `Label`、一个 `Count`；Deck 不含 `Button`，Graveyard 与 Remove 各含一个 `Button`。
- `Player` 与 `Opponent` 两个 `UAAuthoritativeZonePanelUI` 必须继续分别绑定到 `UABattlePresenter.localZonePanelProvider` 和 `opponentZonePanelProvider`；旧 `UABattleZonePanelUI` 保持停用。
- `Phase Section` 的 `anchoredPosition` 必须为 `(627.8, -170)`；`Opponent Zone Panel` 的 `anchoredPosition` 必须为 `(0, 0)`；使用 SimHei 的 Battle Scene TMP 文字必须共享 `SimHei SDF` 的默认材质。
- 不改变网络同步、卡图 Addressables、Build 场景顺序、Git 历史或非 Battle Screen 功能。
- 工作树已有未提交的 `Assets/AddressableAssetsData/AssetGroups/*.asset` 及 `Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset` 修改；不得还原、修改或加入本任务提交。
- `BattleButtonAndLayoutBuilderRunsTwiceWithoutDuplicates` 有已知的响应式布局契约冲突。不得删除、放宽或借此掩盖失败；新增独立的针对性测试。

## 文件职责

- `Assets/Script/Editor/UANetworkSceneBuilder.cs`：幂等地规范化双方三区 Tile、清理玩家旧子控制项、维持权威绑定，并应用参考分支的 Battle Screen 视觉字段。
- `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`：以独立 EditMode 测试锁定玩家位置、双方 Tile 结构/交互、权威 Provider 与参考视觉字段。
- `Assets/Scenes/UA/UA Battle Zone.unity`：运行建造器后保存的确定性场景。

---

### Task 1：统一三区 Tile 并保存参考 Battle Screen UI

**文件：**

- 修改：`Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- 修改：`Assets/Script/Editor/UANetworkSceneBuilder.cs`
- 修改（由建造器生成）：`Assets/Scenes/UA/UA Battle Zone.unity`

**接口：**

- 使用：`UANetworkSceneBuilder.EnsureBattlePassBlockButton()`。
- 扩展：`EnsureZoneTile(RectTransform rect, string title, TMP_FontAsset font, bool interactive, out Button button)`，它返回 Tile 的 `Count` 文字。
- 新增私有辅助方法：`RemoveLegacyZoneChildren(RectTransform rect)`、`EnsureReferenceBattleUi(GameObject[] roots, TMP_FontAsset font)`、`GetZoneTileRect(UAAuthoritativeZonePanelUI panel, string fieldName)` 与 `AssertZoneTile(...)`。
- 产出：同一场景内恰好两个权威区域面板；双方三区采用同一 Tile 契约，玩家位置不变，且场景视觉字段匹配 `abaafa47`。

- [ ] **步骤 1：先写独立的失败测试**

在 `UANetworkSceneBuilderTests` 的 `BattleButtonAndLayoutBuilderRunsTwiceWithoutDuplicates` 之后加入下列测试与辅助方法。此测试不调用或修改已知失败测试的响应式布局断言。

~~~csharp
[Test]
public void BattleZoneTilesMatchReferenceUiAtAuthoredPlayerPositions()
{
    FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();
    FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();

    GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
    UAAuthoritativeZonePanelUI[] panels = roots.SelectMany(root =>
        root.GetComponentsInChildren<UAAuthoritativeZonePanelUI>(true))
        .ToArray();
    var byKey = panels.ToDictionary(panel => new SerializedObject(panel)
        .FindProperty("panelKey").stringValue);
    Assert.That(byKey.Keys, Is.EquivalentTo(new[] { "Player", "Opponent" }));
    UAAuthoritativeZonePanelUI player = byKey["Player"];
    UAAuthoritativeZonePanelUI opponent = byKey["Opponent"];

    Assert.That(GetZoneTileRect(player, "deckCountText").anchorMin,
        Is.EqualTo(new Vector2(0.75f, 0.48f)));
    Assert.That(GetZoneTileRect(player, "graveyardButton").anchorMin,
        Is.EqualTo(new Vector2(0.75f, 0.30f)));
    Assert.That(GetZoneTileRect(player, "removeAreaButton").anchorMin,
        Is.EqualTo(new Vector2(0.25f, 0.30f)));
    foreach (string fieldName in new[]
    {
        "deckCountText", "graveyardButton", "removeAreaButton"
    })
    {
        Assert.That(GetZoneTileRect(player, fieldName).sizeDelta,
            Is.EqualTo(new Vector2(100f, 140f)), fieldName);
    }

    AssertZoneTile(GetZoneTileRect(player, "deckCountText"),
        GetZoneTileRect(opponent, "deckCountText"), "Deck", false);
    AssertZoneTile(GetZoneTileRect(player, "graveyardButton"),
        GetZoneTileRect(opponent, "graveyardButton"), "Graveyard", true);
    AssertZoneTile(GetZoneTileRect(player, "removeAreaButton"),
        GetZoneTileRect(opponent, "removeAreaButton"), "Remove", true);

    Assert.That((player.GetComponent<UABattleZonePanelUI>()).enabled,
        Is.False);
    UABattlePresenter presenter = roots.SelectMany(root =>
        root.GetComponentsInChildren<UABattlePresenter>(true)).Single();
    SerializedObject presenterState = new SerializedObject(presenter);
    Assert.That(presenterState.FindProperty("localZonePanelProvider")
        .objectReferenceValue, Is.EqualTo(player));
    Assert.That(presenterState.FindProperty("opponentZonePanelProvider")
        .objectReferenceValue, Is.EqualTo(opponent));

    Transform phase = roots.SelectMany(root =>
        root.GetComponentsInChildren<Transform>(true)).Single(item =>
        item.name == "Phase Section");
    Assert.That(((RectTransform)phase).anchoredPosition,
        Is.EqualTo(new Vector2(627.8f, -170f)));
    Assert.That(((RectTransform)opponent.transform).anchoredPosition,
        Is.EqualTo(Vector2.zero));
    TMP_FontAsset simHei = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
        "Assets/TextMesh Pro/Fonts/SimHei SDF.asset");
    Assert.That(simHei, Is.Not.Null);
    foreach (TMP_Text text in roots.SelectMany(root =>
        root.GetComponentsInChildren<TMP_Text>(true)))
    {
        if (text.font == simHei)
            Assert.That(text.fontSharedMaterial,
                Is.EqualTo(simHei.material), text.name);
    }
}

private static RectTransform GetZoneTileRect(
    UAAuthoritativeZonePanelUI panel, string fieldName)
{
    Component control = new SerializedObject(panel).FindProperty(fieldName)
        .objectReferenceValue as Component;
    Assert.That(control, Is.Not.Null, fieldName);
    return fieldName == "deckCountText"
        ? control.transform.parent as RectTransform
        : control.transform as RectTransform;
}

private static void AssertZoneTile(RectTransform player,
    RectTransform opponent, string title, bool interactive)
{
    foreach (RectTransform tile in new[] { player, opponent })
    {
        Image background = tile.GetComponent<Image>();
        Assert.That(background, Is.Not.Null, title);
        Assert.That(background.color, Is.EqualTo(
            new Color(0.12f, 0.17f, 0.24f, 0.9f)), title);
        TMP_Text label = tile.Find("Label").GetComponent<TMP_Text>();
        TMP_Text count = tile.Find("Count").GetComponent<TMP_Text>();
        Assert.That(label.text, Is.EqualTo(title));
        Assert.That(count, Is.Not.Null);
        Assert.That(tile.GetComponents<Button>(), interactive
            ? Has.Length.EqualTo(1) : Is.Empty, title);
        Assert.That(tile.childCount, Is.EqualTo(2), title);
    }
}
~~~

- [ ] **步骤 2：运行目标测试，确认 RED**

在 PowerShell 中解析 Unity 6000.3.9f1 路径并只执行新增测试：

~~~powershell
$project = 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl'
$editor = Get-Process Unity -ErrorAction SilentlyContinue |
  Where-Object { $_.Path -like '*6000.3.9f1*' } |
  Select-Object -First 1 -ExpandProperty Path
if (-not $editor) {
  $editor = Get-ChildItem 'C:\Program Files\Unity\Hub\Editor','C:\Unity\Hub\Editor','D:\Unity','D:\Unity\Hub\Editor' -Filter Unity.exe -Recurse -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -like '*6000.3.9f1*' } |
    Select-Object -First 1 -ExpandProperty FullName
}
if (-not $editor) { throw 'Unity 6000.3.9f1 Unity.exe was not found.' }
& $editor -batchmode -nographics -quit -projectPath $project -runTests -testPlatform EditMode -testFilter 'FYP.UA.EditorTests.UANetworkSceneBuilderTests.BattleZoneTilesMatchReferenceUiAtAuthoredPlayerPositions' -testResults "$project\TestResults-BattleZoneTiles.xml" -logFile "$project\Logs\BattleZoneTiles-red.log"
~~~

预期：失败。当前玩家三区缺少对手 Tile 的 `Label` / `Count` 结构，且 Phase Section 位置仍为 `(591.82, -164)`，因此新契约尚未满足。

- [ ] **步骤 3：最小实现共用 Tile 规范化与参考视觉字段**

在 `EnsureAuthoritativeZonePanels` 中，保留读取旧控制项和调用 `SetZoneAnchor` 的逻辑；将玩家面板绑定前的代码替换为：

~~~csharp
TMP_Text playerDeck = EnsureZoneTile(localDeckRect, "Deck", font,
    false, out _);
TMP_Text playerGraveyard = EnsureZoneTile(localGraveyardRect,
    "Graveyard", font, true, out Button playerGraveyardButton);
TMP_Text playerRemoved = EnsureZoneTile(localRemovedRect, "Remove",
    font, true, out Button playerRemovedButton);
UAAuthoritativeZonePanelUI playerPanel =
    GetOrAdd<UAAuthoritativeZonePanelUI>(legacy.gameObject);
BindZonePanel(playerPanel, "Player", selectionModal, playerDeck,
    playerGraveyard, playerRemoved, playerGraveyardButton,
    playerRemovedButton);
legacy.enabled = false;
~~~

在 `EnsureBattlePassBlockButton` 中，紧接 `EnsureAuthoritativeZonePanels(...)` 后加入：

~~~csharp
EnsureReferenceBattleUi(roots, tmpFont);
~~~

以以下实现替换 `EnsureZoneTile`，并在该方法前新增 `RemoveLegacyZoneChildren`。删除旧子物件发生在重新绑定前，因此旧玩家 `Text`／子按钮不会与新 Tile 重叠：

~~~csharp
private static void RemoveLegacyZoneChildren(RectTransform rect)
{
    foreach (Transform child in rect.Cast<Transform>().ToArray())
    {
        if (child.name != "Label" && child.name != "Count")
            UnityEngine.Object.DestroyImmediate(child.gameObject);
    }
}

private static TMP_Text EnsureZoneTile(RectTransform rect,
    string title, TMP_FontAsset font, bool interactive, out Button button)
{
    RemoveLegacyZoneChildren(rect);
    rect.gameObject.layer = 5;
    Image image = GetOrAdd<Image>(rect.gameObject);
    image.color = new Color(0.12f, 0.17f, 0.24f, 0.9f);
    Button existingButton = rect.GetComponent<Button>();
    if (!interactive && existingButton != null)
        UnityEngine.Object.DestroyImmediate(existingButton);
    button = interactive ? GetOrAdd<Button>(rect.gameObject) : null;
    TMP_Text label = FindOrCreateTmpText(rect, "Label", font);
    label.text = title;
    label.fontSize = 18f;
    label.alignment = TextAlignmentOptions.Top;
    label.rectTransform.anchorMin = Vector2.zero;
    label.rectTransform.anchorMax = Vector2.one;
    label.rectTransform.offsetMin = new Vector2(4f, 24f);
    label.rectTransform.offsetMax = new Vector2(-4f, -4f);
    TMP_Text count = FindOrCreateTmpText(rect, "Count", font);
    count.text = "0";
    count.fontSize = 24f;
    count.alignment = TextAlignmentOptions.Bottom;
    count.rectTransform.anchorMin = Vector2.zero;
    count.rectTransform.anchorMax = Vector2.one;
    count.rectTransform.offsetMin = new Vector2(4f, 4f);
    count.rectTransform.offsetMax = new Vector2(-4f, -24f);
    return count;
}
~~~

在 `FindOrCreateTmpText` 的末尾，在 `text.font = font;` 后加入：

~~~csharp
text.fontSharedMaterial = font.material;
~~~

在 `SetFixedRowHeight` 前新增以下方法。它仅写入参考提交所改的 Phase、Opponent Panel 和使用同一字体的 TMP 默认材质：

~~~csharp
private static void EnsureReferenceBattleUi(GameObject[] roots,
    TMP_FontAsset font)
{
    Transform phase = roots.SelectMany(root =>
        root.GetComponentsInChildren<Transform>(true)).Single(transform =>
        transform.name == "Phase Section");
    ((RectTransform)phase).anchoredPosition =
        new Vector2(627.8f, -170f);
    Transform opponent = roots.SelectMany(root =>
        root.GetComponentsInChildren<Transform>(true)).Single(transform =>
        transform.name == "Opponent Zone Panel");
    ((RectTransform)opponent).anchoredPosition = Vector2.zero;
    foreach (TMP_Text text in roots.SelectMany(root =>
        root.GetComponentsInChildren<TMP_Text>(true)))
    {
        if (text.font == font)
            text.fontSharedMaterial = font.material;
    }
}
~~~

- [ ] **步骤 4：重新运行目标测试，确认 GREEN，并保存场景**

重复步骤 2 的命令。预期：退出码为 `0`，`TestResults-BattleZoneTiles.xml` 中此测试通过，且 `Assets/Scenes/UA/UA Battle Zone.unity` 已由两次幂等建造保存。

随后运行场景建造器的现有全量 EditMode 脚本：

~~~powershell
Set-Location 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
~~~

预期：新增测试通过。若全量脚本仍以非零退出，则打开 `TestResults-EditMode.xml` 确认唯一失败仍是已记录的 `BattleButtonAndLayoutBuilderRunsTwiceWithoutDuplicates` 响应式布局断言；该失败必须在任务报告中明确记录。

- [ ] **步骤 5：检查场景差异与提交任务文件**

确认本任务只暂存三个文件，绝不暂存现有 Addressable / 字体工作树修改：

~~~powershell
Set-Location 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl'
git diff --check
git status --short
git add -- 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Scenes/UA/UA Battle Zone.unity'
git diff --cached --check
git diff --cached --stat
git commit -m 'fix: unify authoritative battle zone tiles'
~~~

预期：提交只包含场景建造器、场景建造器测试和生成后的 UA Battle Zone 场景；现有未提交 Addressable / 字体文件仍保持未暂存。
