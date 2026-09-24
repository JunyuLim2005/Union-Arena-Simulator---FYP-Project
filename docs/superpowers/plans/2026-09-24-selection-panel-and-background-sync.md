# Selection Panel 与主题背景同步实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 统一 Selection panel 的英文文案和按钮布局，永久隐藏旧事件日志，并让 Deck Builder 与 Battle Scene 使用 Main Menu 的深蓝背景。

**Architecture:** 文案继续由现有 Presenter/Executor 生成，Selection modal 只负责把最终 Label 设为单行并更新现有 `LayoutElement.preferredWidth`。事件 Presenter 保留事件游标和去重列表，只关闭玩家可见日志。背景直接修改两个 Scene 的 Main Camera clear color，并把 Battle 本地 `main` parity 例外限制为唯一的 Camera 背景标量。

**Tech Stack:** Unity 6.0.3、C#、TextMesh Pro、Unity UI、NUnit、Unity Test Framework、Unity YAML Scene。

## Global Constraints

- Life Trigger Selection panel 标题必须精确为 `Trigger Effect`。
- 所有精确的 `Confirm selection` 必须改为 `Confirm`。
- `Discard`、`Confirm order`、`Confirm bottom order` 必须保持不变。
- Selection panel 玩家可见提示词使用英文；Big image Effect 正文是唯一允许日文的位置。
- Confirm 与 Cancel Label 禁止换行；按钮宽度为 `max(160, preferredTextWidth + 32)`。
- Footer 的 `HorizontalLayoutGroup.spacing` 保持 `12`，不得修改任何 UI 的序列化位置、锚点或尺寸。
- `eventLogText` 必须保持空白且隐藏；事件 revision、index 和去重流程必须继续工作。
- Deck Builder 与 Battle Main Camera 背景必须为 `{r: 0.035, g: 0.055, b: 0.09, a: 1}`。
- Battle Scene 继续以本地 `main` 为视觉基准，只额外允许 Main Camera 背景色差异。
- 保留工作区现有 Scene 与 `.plastic`、`.superpowers/sdd`、Recovery 文件改动；不得清理、回退或混入无关提交。

---

## 文件职责

- `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`：权威 Selection panel 标题、说明和确认按钮文案。
- `Assets/Script/Battle/UA/UAActionExecutor.cs`：旧执行路径创建 Selection request 时的确认按钮文案。
- `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`：操作按钮 Label 单行规则与 `LayoutElement` 首选宽度。
- `Assets/Script/Network/Presentation/UABattlePresenter.cs`：事件接收、游标去重和可见事件日志状态。
- `Assets/Tests/EditMode/EffectSessionTests.cs`：权威 Selection 文案矩阵和 Trigger 标题。
- `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`：防止生产代码重新出现精确的 `Confirm selection`。
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`：Selection request、按钮布局、事件去重与日志隐藏行为。
- `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`：场景背景一致性与 Battle 本地 `main` parity。
- `Assets/Scenes/UA/UA Battle Zone.unity`：只增加 Main Camera 背景色修改，并保留原有未提交 UI 修改。
- `Assets/Scenes/UA/UA Deck Builder Scene.unity`：只增加 Main Camera 背景色修改，并保留原有未提交 UI 修改。

### Task 1: 统一 Selection panel 文案

**Files:**
- Modify: `Assets/Tests/EditMode/EffectSessionTests.cs:304-355`
- Modify: `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs:1-140`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:3676-3721`
- Modify: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs:824-851`
- Modify: `Assets/Script/Battle/UA/UAActionExecutor.cs:109-114,360-367,571-578`

**Interfaces:**
- Consumes: `EffectSessionSnapshot.RuleId`, `EffectSessionSnapshot.StepId`, `EffectSessionKind.LifeTriggerOrder`。
- Produces: `BuildCardTitle(EffectSessionSnapshot) -> string` 对 Life Trigger 返回 `Trigger Effect`；`BuildCardConfirmText(EffectSessionSnapshot) -> string` 默认返回 `Confirm`。

- [ ] **Step 1: 先修改文案测试，使当前生产代码失败**

把 `EffectSessionTests.EffectSessionCardCopyProjectsSentenceCaseSelectionModel` 与 `UABattlePresenterTests.CardEffectSelectionCopyUsesEnglishMatrixForKnownSteps` 中 `target`、`outside`、`add` 三个 case 的期望值改为 `Confirm`，保留三个特殊文案不变。然后在 `EffectSessionTests` 增加：

```csharp
[Test]
public void LifeTriggerSelectionUsesTriggerEffectTitle()
{
    EffectSessionSnapshot session = CreatePresentationSnapshot(
        "life-trigger-title",
        EffectSessionKind.LifeTriggerOrder.ToString(),
        "legacy", EffectChoiceKind.Cards, 1, 1, false,
        new[] { "Draw trigger" });
    Type presenter = Type.GetType(
        "UAEffectSessionPresenter, FYP.UA.Presentation", true);

    string title = (string)presenter.GetMethod("BuildCardTitle",
        BindingFlags.Static | BindingFlags.NonPublic)
        .Invoke(null, new object[] { session });

    Assert.That(title, Is.EqualTo("Trigger Effect"));
}
```

在 `UAEnglishUiAuditTests.cs` 加入 `using System.IO;`，并增加生产字符串审计：

```csharp
[Test]
public void ProductionSelectionCopyNeverUsesConfirmSelection()
{
    string projectRoot = Directory.GetParent(Application.dataPath).FullName;
    foreach (string path in new[]
    {
        "Assets/Script/Battle/UA/UAActionExecutor.cs",
        "Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs"
    })
    {
        Assert.That(File.ReadAllText(Path.Combine(projectRoot, path)),
            Does.Not.Contain("\"Confirm selection\""), path);
    }
}
```

- [ ] **Step 2: 运行 EditMode 测试确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: `LifeTriggerSelectionUsesTriggerEffectTitle`、文案矩阵或 `ProductionSelectionCopyNeverUsesConfirmSelection` 至少一项失败；失败值分别仍为 `Legacy` 或 `Confirm selection`。

- [ ] **Step 3: 做最小生产修改**

把 `UAEffectSessionPresenter` 的两个 helper 改为：

```csharp
private static string BuildCardTitle(EffectSessionSnapshot session) =>
    session.RuleId == EffectSessionKind.LifeTriggerOrder.ToString()
        ? "Trigger Effect" :
    session.RuleId == AttackEndSourceRule ? "Choose an attack end effect" :
    session.StepId == "target" ? "Choose a target" :
    session.StepId == "discard" ? "Discard cards" :
    session.StepId == "outside" ? "Choose cards from the top of the deck" :
    session.StepId == "top" ? "Order cards on top of the deck" :
    session.StepId == "add" ? "Choose a character to add to your hand" :
    session.StepId == "bottom" ? "Order cards on the bottom of the deck" :
    string.IsNullOrEmpty(session.StepId) ? "Choose cards" :
    char.ToUpperInvariant(session.StepId[0]) + session.StepId.Substring(1);

private static string BuildCardConfirmText(EffectSessionSnapshot session) =>
    session.StepId == "discard" ? "Discard" :
    session.StepId == "top" ? "Confirm order" :
    session.StepId == "bottom" ? "Confirm bottom order" :
    "Confirm";
```

把 `UAActionExecutor.cs` 中三处精确的：

```csharp
ConfirmText = "Confirm selection",
```

改为：

```csharp
ConfirmText = "Confirm",
```

- [ ] **Step 4: 运行 EditMode 与 PlayMode 文案覆盖确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 两个命令均退出 `0`；文案矩阵、Trigger 标题和生产字符串审计通过。

- [ ] **Step 5: 提交文案修改**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Script/Battle/UA/UAActionExecutor.cs' 'Assets/Tests/EditMode/EffectSessionTests.cs' 'Assets/Tests/EditMode/UAEnglishUiAuditTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "fix: unify selection panel copy"
```

### Task 2: 让操作按钮自适应宽度且保持单行

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:3817-3916`
- Modify: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs:8-145,336-525`

**Interfaces:**
- Consumes: `Button` 上现有 `LayoutElement` 与对应 `TMP_Text.preferredWidth`。
- Produces: `SetButtonText(Button, TMP_Text, string, string)`；统一设置 fallback、禁用换行并写入 `preferredWidth`。

- [ ] **Step 1: 增加失败的按钮布局测试**

在 `UABattlePresenterTests` 增加：

```csharp
[Test]
public void SelectionModalButtonsStaySingleLineAndSizeToTheirLabels()
{
    Type modalType = Type.GetType(
        "UACardSelectionModalUI, Assembly-CSharp", true);
    GameObject root = Track(new GameObject("selection-modal",
        typeof(RectTransform), typeof(CanvasGroup)));
    Component modal = root.AddComponent(modalType);
    SetField(modal, "canvasGroup", root.GetComponent<CanvasGroup>());
    SetField(modal, "cardGridContent", Child(root, "Cards"));
    GameObject footer = Track(new GameObject("Footer",
        typeof(RectTransform), typeof(HorizontalLayoutGroup)));
    footer.transform.SetParent(root.transform, false);
    HorizontalLayoutGroup group = footer.GetComponent<HorizontalLayoutGroup>();
    group.spacing = 12f;
    Button cancel = ButtonChild(footer, "Cancel");
    Button confirm = ButtonChild(footer, "Confirm");
    LayoutElement cancelLayout = cancel.gameObject.AddComponent<LayoutElement>();
    LayoutElement confirmLayout = confirm.gameObject.AddComponent<LayoutElement>();
    TMP_Text cancelLabel = TmpChild(cancel.gameObject, "CancelText");
    TMP_Text confirmLabel = TmpChild(confirm.gameObject, "ConfirmText");
    SetField(modal, "cancelButton", cancel);
    SetField(modal, "confirmButton", confirm);
    SetField(modal, "cancelButtonText", cancelLabel);
    SetField(modal, "confirmButtonText", confirmLabel);

    var request = new UAEffectCardSelectionRequest(
        "layout", "Order cards", 0, 0, true, true,
        Array.Empty<UAEffectCardCandidate>(),
        confirmText: "Confirm bottom order", cancelText: "Cancel");
    modalType.GetMethod("OpenAuthoritative").Invoke(modal,
        new object[]
        {
            request,
            new Action<IReadOnlyList<string>>(_ => { }),
            new Action(() => { })
        });

    Assert.That(confirmLabel.enableWordWrapping, Is.False);
    Assert.That(cancelLabel.enableWordWrapping, Is.False);
    Assert.That(confirmLayout.preferredWidth,
        Is.EqualTo(Mathf.Max(160f, confirmLabel.preferredWidth + 32f))
            .Within(0.01f));
    Assert.That(cancelLayout.preferredWidth,
        Is.EqualTo(Mathf.Max(160f, cancelLabel.preferredWidth + 32f))
            .Within(0.01f));
    Assert.That(confirmLayout.preferredWidth,
        Is.GreaterThanOrEqualTo(160f));
    Assert.That(cancelLayout.preferredWidth,
        Is.GreaterThanOrEqualTo(160f));
    Assert.That(group.spacing, Is.EqualTo(12f));
}
```

- [ ] **Step 2: 运行 PlayMode 测试确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: `SelectionModalButtonsStaySingleLineAndSizeToTheirLabels` 失败，因为当前 Label 仍允许换行且 `preferredWidth` 未按文字更新。

- [ ] **Step 3: 集中实现按钮文案和宽度更新**

在 `UACardSelectionModalUI` 增加：

```csharp
private const float MinimumButtonWidth = 160f;
private const float ButtonHorizontalPadding = 32f;

private static void SetButtonText(Button button, TMP_Text label,
    string value, string fallback)
{
    if (label == null)
        return;

    label.text = string.IsNullOrEmpty(value) ? fallback : value;
    label.enableWordWrapping = false;
    if (button == null)
        return;

    LayoutElement layout = button.GetComponent<LayoutElement>();
    if (layout == null)
        return;

    label.ForceMeshUpdate();
    layout.preferredWidth = Mathf.Max(MinimumButtonWidth,
        label.preferredWidth + ButtonHorizontalPadding);
    if (button.transform.parent is RectTransform parent)
        LayoutRebuilder.MarkLayoutForRebuild(parent);
}
```

把 `Open(UACardSelectionRequest)`、`OpenTopDeck`、`OpenAuthoritative` 中重复的 Confirm/Cancel 赋值替换为：

```csharp
SetButtonText(confirmButton, confirmButtonText,
    request.ConfirmText, "Confirm");
SetButtonText(cancelButton, cancelButtonText,
    request.CancelText, "Cancel");
```

把三个只读 Viewer 中的 Cancel/Close 赋值替换为：

```csharp
SetButtonText(cancelButton, cancelButtonText, "Close", "Cancel");
```

不修改 Scene 中 Footer、Button 或 Label 的 RectTransform。

- [ ] **Step 4: 运行 PlayMode 测试确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 退出 `0`；新布局测试通过，现有 Authoritative Selection 和 Viewer 测试继续通过。

- [ ] **Step 5: 提交按钮布局修改**

```powershell
git add -- 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "fix: keep selection buttons on one line"
```

### Task 3: 永久隐藏 Battle 事件日志并保留去重

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:1791-1820,2059-2081`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs:90-140,275-326`

**Interfaces:**
- Consumes: 现有 `acceptedEventLines`、`eventRevision`、`eventIndex`。
- Produces: `HideEventLog()`；只清空和停用可见 `eventLogText`。

- [ ] **Step 1: 把现有事件测试改为新的可见性契约**

在 `NewMatchResetsSnapshotEventAndVisualCursors` 最后改为：

```csharp
Assert.That(fixture.EventLog.text, Is.Empty);
Assert.That(fixture.EventLog.gameObject.activeSelf, Is.False);
Assert.That(GetField<List<string>>(fixture.Presenter,
    "acceptedEventLines"), Has.Count.EqualTo(1));
```

把 `EventsAreOrderedAndDuplicateOrOldEventsAreIgnored` 改名为 `EventsRemainDeduplicatedWhileVisibleLogStaysHidden`，并在第一次 `ApplyEvents` 后验证：

```csharp
Assert.That(fixture.EventLog.text, Is.Empty);
Assert.That(fixture.EventLog.gameObject.activeSelf, Is.False);
Assert.That(GetField<List<string>>(fixture.Presenter,
    "acceptedEventLines"), Is.EqualTo(new[]
    {
        "2:0 CommandApplied first",
        "2:1 CardPlayed second"
    }));
```

第二次 `ApplyEvents` 后重复相同的内部列表断言，证明旧事件和重复事件仍被忽略。

- [ ] **Step 2: 运行 PlayMode 测试确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 两个事件日志测试失败，因为当前 Presenter 会把 `acceptedEventLines` 写回可见 Text。

- [ ] **Step 3: 增加唯一的可见日志关闭入口**

在 `UABattlePresenter` 增加：

```csharp
private void HideEventLog()
{
    SetText(eventLogText, string.Empty);
    if (eventLogText is Component component)
        component.gameObject.SetActive(false);
    else if (eventLogText is GameObject gameObject)
        gameObject.SetActive(false);
}
```

在 `Awake()` 与 `OnEnable()` 调用 `HideEventLog()`。在 `ResetForNewMatch()` 用 `HideEventLog()` 替换 `SetText(eventLogText, string.Empty)`；在 `ApplyEvents()` 保留排序、revision/index 更新和 `acceptedEventLines.Add(...)`，但把最后一行替换为：

```csharp
HideEventLog();
```

- [ ] **Step 4: 运行 PlayMode 测试确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 退出 `0`；日志始终为空且 inactive，内部列表仍按 revision/index 排序和去重。

- [ ] **Step 5: 提交事件日志修改**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "fix: hide legacy battle event log"
```

### Task 4: 同步两个 Scene 背景并收紧 Battle parity

**Files:**
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs:100-200,348-405`
- Modify: `Assets/Scenes/UA/UA Battle Zone.unity:10149`
- Modify: `Assets/Scenes/UA/UA Deck Builder Scene.unity:9758`

**Interfaces:**
- Consumes: `CardContentBuildSceneOrder.MainMenuScenePath`、`BattleScenePath`、`DeckBuilderScenePath`。
- Produces: `WithoutUiTextOrThemeBackground(string) -> string`；只 canonicalize UI text 和唯一 Camera background scalar。

- [ ] **Step 1: 增加失败的背景一致性测试并收紧 parity helper**

在 `UANetworkSceneBuilderTests` 增加：

```csharp
[Test]
public void DeckBuilderAndBattleUseMainMenuThemeBackground()
{
    var expected = new Color(0.035f, 0.055f, 0.09f, 1f);
    Scene mainMenu = EditorSceneManager.OpenScene(
        CardContentBuildSceneOrder.MainMenuScenePath, OpenSceneMode.Single);
    Image background = mainMenu.GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren<Image>(true))
        .Single(image => image.name == "Background");
    Assert.That(background.color, Is.EqualTo(expected));

    foreach (string path in new[]
    {
        CardContentBuildSceneOrder.DeckBuilderScenePath,
        CardContentBuildSceneOrder.BattleScenePath
    })
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        Camera camera = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Camera>(true))
            .Single(item => item.name == "Main Camera");
        Assert.That(camera.clearFlags,
            Is.EqualTo(CameraClearFlags.SolidColor), path);
        Assert.That(camera.backgroundColor, Is.EqualTo(expected), path);
    }
}
```

把 `WithoutUiText` 重命名为 `WithoutUiTextOrThemeBackground`，更新三个调用点，并在 helper 中加入精确计数：

```csharp
int themeBackgroundCount = 0;

// 放在现有 foreach loop 内、UI text 判断之前。
if (trimmed.StartsWith("m_BackGroundColor:",
        StringComparison.Ordinal))
{
    themeBackgroundCount++;
    result.Append(line.Substring(0,
            line.IndexOf("m_BackGroundColor:", StringComparison.Ordinal)))
        .AppendLine("<theme-background>");
    continue;
}

// 放在 return 之前。
Assert.That(themeBackgroundCount, Is.EqualTo(1),
    "Battle YAML must contain exactly one Camera background scalar.");
```

每份 Battle YAML 必须恰好 canonicalize 一处 `m_BackGroundColor`，防止例外扩散到多个 Camera。

- [ ] **Step 2: 运行全部 EditMode 测试确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: `DeckBuilderAndBattleUseMainMenuThemeBackground` 失败，两个 Camera 仍为旧蓝色；原 parity 测试在 Scene 尚未修改前继续通过。

- [ ] **Step 3: 只修改两个 Camera 背景标量**

使用 `apply_patch` 在两个 Scene 中各替换唯一一行：

```diff
-  m_BackGroundColor: {r: 0.19215687, g: 0.3019608, b: 0.4745098, a: 0}
+  m_BackGroundColor: {r: 0.035, g: 0.055, b: 0.09, a: 1}
```

不得保存或重序列化整个 Scene，不得修改 RectTransform。修改后执行：

```powershell
rg -n 'm_BackGroundColor: \{r: 0\.035, g: 0\.055, b: 0\.09, a: 1\}' 'Assets/Scenes/UA/UA Battle Zone.unity' 'Assets/Scenes/UA/UA Deck Builder Scene.unity'
git diff --unified=0 -- 'Assets/Scenes/UA/UA Battle Zone.unity' 'Assets/Scenes/UA/UA Deck Builder Scene.unity'
```

Expected: `rg` 每个 Scene 命中一次；diff 中新增的本任务 Scene 修改只有两个 `m_BackGroundColor` hunk，原有 `Sideline` 和位置差异保持原样。

- [ ] **Step 4: 运行全部 EditMode 测试确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: 退出 `0`；背景一致性、Battle parity、English UI audit 和 Scene builder tests 全部通过。

- [ ] **Step 5: 只暂存本任务的 Scene 背景 hunk 与测试**

由于两个 Scene 已有用户未提交修改，不可直接 `git add` 整个 Scene。先运行 `git diff --cached --quiet`，预期退出 `0`。然后通过 `apply_patch` 临时创建 `.superpowers/sdd/main-theme-background-only.patch`，内容必须精确为：

```diff
diff --git a/Assets/Scenes/UA/UA Battle Zone.unity b/Assets/Scenes/UA/UA Battle Zone.unity
--- a/Assets/Scenes/UA/UA Battle Zone.unity
+++ b/Assets/Scenes/UA/UA Battle Zone.unity
@@ -10149 +10149 @@ Camera:
-  m_BackGroundColor: {r: 0.19215687, g: 0.3019608, b: 0.4745098, a: 0}
+  m_BackGroundColor: {r: 0.035, g: 0.055, b: 0.09, a: 1}
diff --git a/Assets/Scenes/UA/UA Deck Builder Scene.unity b/Assets/Scenes/UA/UA Deck Builder Scene.unity
--- a/Assets/Scenes/UA/UA Deck Builder Scene.unity
+++ b/Assets/Scenes/UA/UA Deck Builder Scene.unity
@@ -9758 +9758 @@ Camera:
-  m_BackGroundColor: {r: 0.19215687, g: 0.3019608, b: 0.4745098, a: 0}
+  m_BackGroundColor: {r: 0.035, g: 0.055, b: 0.09, a: 1}
```

只对 index 应用该 patch，并用 `apply_patch` 删除临时 patch 文件：

```powershell
git apply --cached '.superpowers/sdd/main-theme-background-only.patch'
```

最后执行：

```powershell
git add -- 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs'
git diff --cached --check
git diff --cached --stat
git diff --cached -- 'Assets/Scenes/UA/UA Battle Zone.unity' 'Assets/Scenes/UA/UA Deck Builder Scene.unity'
```

Expected: staged Scene diff 只有两个背景色 hunk；`Sideline` 和所有位置改动仍只在 unstaged diff 中。

- [ ] **Step 6: 提交背景同步**

```powershell
git commit -m "fix: sync battle and deck backgrounds"
```

提交后再次运行 `git status --short`，确认先前 Scene 用户修改仍然存在且未暂存。

### Task 5: 全量验收与差异审计

**Files:**
- Verify only: all files changed in Tasks 1-4。

**Interfaces:**
- Consumes: 四个任务的测试与生产修改。
- Produces: 可复核的最终测试结果和范围审计。

- [ ] **Step 1: 运行最终自动化测试**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 两个命令均退出 `0`，结果 XML 的 `failed="0"`。

- [ ] **Step 2: 执行精确字符串和背景审计**

```powershell
rg -n 'Confirm selection' Assets/Script --glob '*.cs'
rg -n 'Confirm order|Confirm bottom order|Discard|Trigger Effect' Assets/Script Assets/Tests --glob '*.cs'
rg -n 'm_BackGroundColor: \{r: 0\.035, g: 0\.055, b: 0\.09, a: 1\}' 'Assets/Scenes/UA/UA Battle Zone.unity' 'Assets/Scenes/UA/UA Deck Builder Scene.unity'
git diff --check
```

Expected: 第一条无命中；保留文案与 `Trigger Effect` 有预期命中；两个 Scene 各有一个目标背景命中；`git diff --check` 无错误。

- [ ] **Step 3: 审计提交与未提交用户改动边界**

```powershell
git log -5 --oneline
git status --short
git diff -- 'Assets/Scenes/UA/UA Battle Zone.unity' 'Assets/Scenes/UA/UA Deck Builder Scene.unity'
```

Expected: Task 1-4 的提交存在；工作区原有 `.plastic`、`.superpowers/sdd`、Recovery 与 Scene 用户改动仍保留；本任务没有改变其他 UI 位置。

- [ ] **Step 4: 手动 Game View 验收**

在 Unity 的 `1920 × 1080` Game View 中依正常流程进入 Main Menu、Deck Builder、Network lobby 和 Battle：

1. Main Menu → Deck Builder 与 Main Menu → Play → Battle 的背景均保持同一深蓝主题；
2. Trigger 卡牌选择标题显示 `Trigger Effect`；
3. 普通确认按钮显示 `Confirm`；排序和弃牌按钮保留明确文案；
4. 长按钮文案保持单行，Confirm/Cancel 间距一致；
5. Battle 底部不再出现 `1:0`、`2:0` 等日志；
6. 所有 UI 仍位于修改前的位置。
