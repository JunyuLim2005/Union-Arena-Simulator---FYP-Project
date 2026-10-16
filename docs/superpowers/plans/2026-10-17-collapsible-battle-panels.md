# 对战操作 Panel 收缩功能实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 为所有对战操作／选择 Panel 增加统一的顶部状态条收缩能力，使玩家在不改变既有战斗、Trigger 与动画结算顺序的前提下，只读查看场上卡牌、叠放卡、墓地和移除区，然后展开原 Panel 继续原操作。

**Architecture:** 在 `FYP.UA.Presentation` 中建立无规则逻辑的 `UACollapsiblePanel`，由每个操作 Panel 提供稳定操作编号并保留原内容对象；收缩只切换 CanvasGroup、Raycast 和顶部状态条。新增独立 `UAReadOnlyCardInspector`，它拥有单独的只读 Modal 实例，通过 `IUAReadOnlyCardInspector` 被 Presenter 和区域按钮调用；`UABattlePresenter` 只在有 Panel 收缩时进入只读输入路由，绝不重新开启权威命令。

**Tech Stack:** Unity 6000.3.9f1、C#、UGUI、TextMeshPro、NUnit EditMode/PlayMode、现有 `Tools/RunUnityTests.ps1` 与 Editor batchmode 工具。

## 全局约束

- 仅操作／选择 Panel 可收缩；常驻 HUD、区域数量和状态栏不接入。
- 每个新操作首次出现时完整展开；同一操作的重复快照刷新保留展开／收缩状态。
- 收缩时保留选择集合、排列顺序、页签、回调和等待服务器响应的禁用状态。
- 收缩不得确认、取消、跳过或发送网络命令，也不得改变攻击、阻挡、Trigger、抽卡、登场、退场和返回卡组动画的相对顺序。
- 收缩期间只允许查看卡牌详情、叠放卡、墓地和移除区；墓地可发动卡也只能查看。
- `UAInputCommandAdapter` 的权威命令开关不因收缩而重新开启；只调整点击通知在命令被禁用时仍可到达 Presenter。
- Recovery、重连、新比赛和 `OnDisable` 必须关闭旧查看层并清除收缩状态、状态条与旧回调。
- 状态条顶部居中，宽度不超过 Canvas 约 70%，收缩／展开过渡为 0.2 秒；缺少动画引用时立即完成切换。
- 新增脚本必须提交 Unity 生成的 `.meta`；只暂存本计划列出的目标文件，不处理工作区内既有的 Addressables、卡牌资料、缓存和测试结果改动。
- 每个实现任务完成后提醒：D3D12 Player 中使用 `Win + Shift + S` 仍可能导致 `FYP.exe` 退出。

---

## 文件结构与责任边界

- 新建 `Assets/Script/Network/Presentation/UACollapsiblePanel.cs`：唯一负责操作编号、展开／收缩视觉状态、0.2 秒过渡和全局只读状态事件。
- 修改 `Assets/Script/Network/Presentation/UABattleUiContracts.cs`：为效果请求增加 `OperationId`，并定义只读查看接口；不把卡牌数据库类型泄漏进 Presentation 程序集。
- 新建 `Assets/Script/Battle/UA/UAReadOnlyCardInspector.cs`：包装一套独立的 `UACardSelectionModalUI`，只暴露查看和关闭。
- 修改 `UACardSelectionModalUI.cs`、`UAOptionSelectionModalUI.cs`：把已有选择 UI 接入收缩组件，不搬移选择状态和回调。
- 修改 `UAEffectSessionPresenter.cs`：为卡牌、选项、内嵌效果和攻击结束确认生成稳定操作编号及进度。
- 修改 `UAYesNoConfirmationDialog.cs`、`UAPhaseSectionUI.cs`、`UABattlePresenter.cs`：接入运行时确认 Panel、Mulligan、阻挡和额外抽卡。
- 修改 `UAAuthoritativeZonePanelUI.cs`、`UAInputCommandAdapter.cs`、`UAFieldCardActionMenu.cs`：收缩时将区域和场上卡牌点击安全路由为只读查看。
- 修改 `UANetworkSceneBuilder.cs`、`UANetworkBuildVerifier.cs` 和场景：幂等创建组件、独立查看层并验证引用。
- 测试文件按职责拆分：组件状态测试、Presenter/效果交互测试、场景构建与验证器测试。

---

### Task 1：建立 `UACollapsiblePanel` 状态模型与统一视觉

**Files:**
- Create: `Assets/Script/Network/Presentation/UACollapsiblePanel.cs`
- Create: `Assets/Script/Network/Presentation/UACollapsiblePanel.cs.meta`
- Create: `Assets/Tests/PlayMode/UACollapsiblePanelTests.cs`
- Create: `Assets/Tests/PlayMode/UACollapsiblePanelTests.cs.meta`

**Interfaces:**
- Consumes: UGUI `CanvasGroup`、`Button`、`RectTransform`，TextMeshPro `TMP_Text`。
- Produces:
  - `public static event Action<UACollapsiblePanel, bool> GlobalCollapseStateChanged`
  - `public static event Action<UACollapsiblePanel> GlobalExpandRequested`
  - `public static event Action<UACollapsiblePanel> GlobalOperationBegan`
  - `public bool IsOpen { get; }`
  - `public bool IsCollapsed { get; }`
  - `public string OperationId { get; }`
  - `public static UACollapsiblePanel Attach(GameObject operationRoot, GameObject fullContent, Graphic backdrop)`
  - `public void BeginOperation(string operationId, string title, string progressText = null)`
  - `public void UpdateStatus(string title, string progressText = null)`
  - `public void Collapse()` / `public void Expand()` / `public void EndOperation()` / `public void ResetForLifecycle()`

- [ ] **Step 1：先写失败的状态与视觉测试。**

在 `UACollapsiblePanelTests.cs` 建立 Canvas、全屏 Root、Backdrop Image 与 Content；测试以下具体行为：

```csharp
[UnityTest]
public IEnumerator SameOperationKeepsCollapseAndNewOperationExpands()
{
    UACollapsiblePanel panel = CreatePanel(out GameObject content,
        out Image backdrop);
    panel.BeginOperation("effect:s1:0:top", "Arrange cards", "1/2");
    panel.Collapse();
    yield return WaitForTransition();
    Assert.That(panel.IsCollapsed, Is.True);
    Assert.That(content.activeSelf, Is.False);
    Assert.That(backdrop.raycastTarget, Is.False);

    panel.BeginOperation("effect:s1:0:top", "Arrange cards", "2/2");
    Assert.That(panel.IsCollapsed, Is.True);

    panel.BeginOperation("effect:s1:1:bottom", "Arrange bottom", "0/1");
    Assert.That(panel.IsCollapsed, Is.False);
    Assert.That(content.activeSelf, Is.True);
}

[UnityTest]
public IEnumerator EndAndLifecycleResetClearOperationAndStatusBar()
{
    UACollapsiblePanel panel = CreatePanel(out _, out _);
    panel.BeginOperation("block:m1:attacker", "Block");
    panel.Collapse();
    panel.EndOperation();
    yield return null;
    Assert.That(panel.IsOpen, Is.False);
    Assert.That(panel.OperationId, Is.Null);
    Assert.That(FindChild(panel.transform, "Collapsed Status Bar")
        .gameObject.activeSelf, Is.False);

    panel.BeginOperation("block:m1:attacker", "Block");
    panel.Collapse();
    panel.ResetForLifecycle();
    Assert.That(panel.IsCollapsed, Is.False);
    Assert.That(panel.IsOpen, Is.False);
}
```

同时覆盖：重复 `Collapse`/`Expand` 幂等、空标题显示 `Action pending`、状态条 `anchorMin.x == anchorMax.x == 0.5`、`sizeDelta.x <= canvasRect.rect.width * 0.7f`、缺失 CanvasGroup 时无异常立即切换，以及禁用对象停止协程后回到确定状态。

- [ ] **Step 2：运行聚焦测试，确认因类型不存在而失败。**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: FAIL，编译错误明确指出 `UACollapsiblePanel` 尚不存在；不得出现无关测试程序集失败。

- [ ] **Step 3：实现最小且完整的组件。**

实现时保持以下状态转换，所有协程使用 unscaled time：

```csharp
public void BeginOperation(string operationId, string title,
    string progressText = null)
{
    string next = string.IsNullOrWhiteSpace(operationId)
        ? BuildFallbackOperationId(title)
        : operationId;
    bool sameOperation = IsOpen && string.Equals(OperationId, next,
        StringComparison.Ordinal);
    IsOpen = true;
    OperationId = next;
    UpdateStatus(title, progressText);
    EnsureVisuals();
    if (!sameOperation)
    {
        SetCollapsed(false, false);
        GlobalOperationBegan?.Invoke(this);
    }
    ApplyCurrentState(false);
}

public void Collapse()
{
    if (!IsOpen || IsCollapsed)
        return;
    SetCollapsed(true, true);
}

public void Expand()
{
    if (!IsOpen || !IsCollapsed)
        return;
    GlobalExpandRequested?.Invoke(this);
    SetCollapsed(false, true);
}

public void EndOperation()
{
    StopTransition();
    IsOpen = false;
    OperationId = null;
    SetCollapsed(false, false);
    ApplyCurrentState(false);
}
```

`EnsureVisuals()` 只能在没有同名子对象时创建：

- `Collapse Button` 放在完整内容右上角，文字为 `Minimize`。
- `Collapsed Status Bar` 挂在操作 Root 下，anchor/pivot 为顶部中央，内含状态文字和 `Expand` 按钮。
- 状态文字为标题；有进度时拼成 `Title · progress`。
- 使用 `ContentSizeFitter` 与 `LayoutElement.flexibleWidth`，另在 `OnRectTransformDimensionsChange()` 中把 `preferredWidth` 限制为 Canvas 宽度的 `0.7f`。
- 完整内容和 Backdrop 的 `CanvasGroup.alpha/interactable/blocksRaycasts` 在 0.2 秒内切换；过渡一开始就关闭即将隐藏一侧的 Raycast，结束时关闭完整内容对象。
- `OnDisable` 调用 `StopTransition()` 后立刻应用当前确定状态；`OnDestroy` 不保留静态订阅。

- [ ] **Step 4：运行聚焦测试并检查代码格式。**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
git diff --check -- 'Assets/Script/Network/Presentation/UACollapsiblePanel.cs' 'Assets/Tests/PlayMode/UACollapsiblePanelTests.cs'
```

Expected: `UACollapsiblePanelTests` 全部 PASS，`git diff --check` 无输出。

- [ ] **Step 5：只提交本任务文件。**

```powershell
git add -- 'Assets/Script/Network/Presentation/UACollapsiblePanel.cs' 'Assets/Script/Network/Presentation/UACollapsiblePanel.cs.meta' 'Assets/Tests/PlayMode/UACollapsiblePanelTests.cs' 'Assets/Tests/PlayMode/UACollapsiblePanelTests.cs.meta'
git commit -m 'feat: add collapsible battle panel component'
```

---

### Task 2：建立独立只读卡牌查看层

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattleUiContracts.cs`
- Create: `Assets/Script/Battle/UA/UAReadOnlyCardInspector.cs`
- Create: `Assets/Script/Battle/UA/UAReadOnlyCardInspector.cs.meta`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: 一套专用于查看的 `UACardSelectionModalUI` 实例；只消费快照已经公开的 definition ID 和 `UAUnderCardViewerItem.ShowCardBack`。
- Produces:

```csharp
public interface IUAReadOnlyCardInspector
{
    bool IsOpen { get; }
    string ViewerKey { get; }
    void OpenDefinitions(string viewerKey, string title,
        IReadOnlyList<string> definitionIds);
    void OpenUnderCards(string viewerKey, string title,
        IReadOnlyList<UAUnderCardViewerItem> items);
    void ShowDetail(string definitionId);
    void Close();
}
```

- [ ] **Step 1：写失败的只读安全测试。**

在 `UABattlePresenterTests.cs` 新增 `RecordingReadOnlyInspector : MonoBehaviour, IUAReadOnlyCardInspector`，记录最后一次请求但不持有 `UAInputCommandAdapter`。增加测试：

```csharp
[Test]
public void ReadOnlyInspectorOpensDefinitionsWithoutCommandCapability()
{
    UAReadOnlyCardInspector inspector = CreateInspectorWithDedicatedModal();
    inspector.OpenDefinitions("Player:graveyard", "Player Graveyard",
        new[] { "UA01BT-001", "UA01BT-002" });

    Assert.That(inspector.IsOpen, Is.True);
    Assert.That(inspector.ViewerKey, Is.EqualTo("Player:graveyard"));
    Assert.That(inspector.GetComponentsInChildren<Button>(true)
        .Where(button => button.gameObject.activeSelf)
        .Select(button => button.name), Is.EquivalentTo(new[] { "Cancel" }));
}

[Test]
public void OpeningReadOnlyInspectorDoesNotMutatePendingSelectionModal()
{
    UACardSelectionModalUI pending = CreateSelectionModal();
    OpenTwoCardAuthoritativeSelection(pending);
    pending.ToggleSelection(FindCandidate(pending, "candidate-a"));

    UAReadOnlyCardInspector inspector = CreateInspectorWithDedicatedModal();
    inspector.OpenDefinitions("Player:graveyard", "Player Graveyard",
        new[] { "UA01BT-001" });

    Assert.That(SelectedTokens(pending), Is.EqualTo(new[] { "candidate-a" }));
    Assert.That(pending.CurrentViewerKey, Is.Null);
}
```

再覆盖：叠放卡的未知 definition 仍显示卡背；`ShowDetail` 只调用 `IUACardDetailPresenter.ShowDetail`；`Close` 幂等；查看层中不存在确认、发动或选择回调。

- [ ] **Step 2：运行测试并确认接口／类型缺失失败。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: FAIL，缺少 `IUAReadOnlyCardInspector` 和 `UAReadOnlyCardInspector`。

- [ ] **Step 3：实现 contract 与只读包装层。**

`UAReadOnlyCardInspector` 必须是独立组件，不得把正在选择中的 Modal 临时切成 Viewer：

```csharp
public sealed class UAReadOnlyCardInspector : MonoBehaviour,
    IUAReadOnlyCardInspector
{
    [SerializeField] private UACardSelectionModalUI viewerModal;
    [SerializeField] private MonoBehaviour detailPresenterProvider;
    private IUACardDetailPresenter detailPresenter;

    public bool IsOpen => viewerModal != null && viewerModal.gameObject.activeSelf &&
        viewerModal.CurrentViewerKey != null;
    public string ViewerKey => viewerModal?.CurrentViewerKey;

    private void Awake() => detailPresenter =
        detailPresenterProvider as IUACardDetailPresenter;

    public void OpenDefinitions(string viewerKey, string title,
        IReadOnlyList<string> definitionIds) =>
        viewerModal?.OpenDefinitionViewer(viewerKey, title,
            definitionIds ?? Array.Empty<string>());

    public void OpenUnderCards(string viewerKey, string title,
        IReadOnlyList<UAUnderCardViewerItem> items) =>
        viewerModal?.OpenUnderCardViewer(viewerKey, title,
            items ?? Array.Empty<UAUnderCardViewerItem>());

    public void ShowDetail(string definitionId)
    {
        if (!string.IsNullOrWhiteSpace(definitionId))
            detailPresenter?.ShowDetail(definitionId);
    }

    public void Close() => viewerModal?.CloseAuthoritative();
    private void OnDisable() => Close();
}
```

为专用 Modal 增加防误用约束：Builder 不向它绑定 `UAAuthoritativeSelectionViewAdapter`，不向它添加 `UACollapsiblePanel`，而 `UAReadOnlyCardInspector` 不暴露任何确认／选择方法。

- [ ] **Step 4：运行测试并提交。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
git diff --check -- 'Assets/Script/Network/Presentation/UABattleUiContracts.cs' 'Assets/Script/Battle/UA/UAReadOnlyCardInspector.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git add -- 'Assets/Script/Network/Presentation/UABattleUiContracts.cs' 'Assets/Script/Battle/UA/UAReadOnlyCardInspector.cs' 'Assets/Script/Battle/UA/UAReadOnlyCardInspector.cs.meta' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m 'feat: add read-only card inspector'
```

Expected: 测试 PASS；只读层打开和关闭不会改变主选择 Modal 的 token、顺序或回调。

---

### Task 3：接入卡牌选择、选项选择与内嵌效果 Panel

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattleUiContracts.cs`
- Modify: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`
- Modify: `Assets/Script/Battle/UA/UAOptionSelectionModalUI.cs`
- Modify: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: Task 1 的 `UACollapsiblePanel`。
- Produces:
  - `UAEffectCardSelectionRequest.OperationId`
  - `UAEffectOptionSelectionRequest.OperationId`
  - `internal static string BuildOperationId(EffectSessionSnapshot session)`，格式为 `effect:{Id}:{Step}:{StepId}`。

- [ ] **Step 1：补上操作编号 contract 的失败测试。**

扩展两个请求类型，计划中的目标签名固定为：

```csharp
public UAEffectCardSelectionRequest(string sessionId, string title,
    int minimumSelections, int maximumSelections, bool allowCancel,
    bool showSelectionOrder, IEnumerable<UAEffectCardCandidate> candidates,
    string description = null, string confirmText = null,
    string cancelText = null, string operationId = null)

public UAEffectOptionSelectionRequest(string title,
    IEnumerable<UAEffectOptionSelectionItem> options, bool allowCancel,
    string operationId = null)
```

测试 `operationId == null` 时向后兼容地回退为 `SessionId` 或选项内容指纹；Presenter 创建请求时必须传入 `effect:{Id}:{Step}:{StepId}`。

- [ ] **Step 2：写选择状态保持测试。**

新增以下场景：

- 卡牌选择 2/3 后收缩，同操作 `Open`/状态更新不清空 token 和选择顺序，展开后仍为 2/3。
- 选项页签切到第 2 项后收缩，同操作刷新保持第 2 项；展开后确认仍提交同一 token。
- `SetInteractionEnabled(false)` 后收缩／展开，确认按钮仍不可点击。
- Inline 候选选择收缩后 `ApplySnapshot` 同一 `Id/Step/StepId` 不清空 `selectedTokens`。
- 操作编号变为下一 Step 时自动展开并清空旧选择。
- 返回卡组排列动画的捕获根和候选 Visual 在收缩前后仍为原对象，不改变“先顶后底”的动画次序。

- [ ] **Step 3：运行聚焦程序集，确认新增断言失败。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: FAIL，现有 Modal 没有收缩状态且同操作刷新会重置对应本地状态。

- [ ] **Step 4：为两个 Modal 接入组件。**

两个类都增加：

```csharp
[SerializeField] private UACollapsiblePanel collapsiblePanel;
```

打开权威请求时调用：

```csharp
string operationId = string.IsNullOrWhiteSpace(request.OperationId)
    ? BuildRequestFingerprint(request)
    : request.OperationId;
collapsiblePanel?.BeginOperation(operationId, request.Title,
    BuildSelectionProgress(selectedCount, request.MaximumSelections));
```

规则：

- 只有 operation ID 改变时才运行现有 `ResetModesAndOptions()`、`ClearTabs()` 与 `selectedIndex = 0`。
- operation ID 相同则更新标题、候选可见资料、进度和交互状态，但保留 `selectedOptions`、选择顺序、`selectedIndex`、确认／取消委托。
- 每次 Toggle、SelectTab 后调用 `UpdateStatus`。
- `Close` 必须先清除旧委托，再 `collapsiblePanel.EndOperation()`。
- 旧的普通 Viewer 方法不调用收缩组件；专用只读层不出现状态条。

- [ ] **Step 5：在 Effect Presenter 生成稳定 ID，并接入 inline Panel。**

使用同一个 helper：

```csharp
internal static string BuildOperationId(EffectSessionSnapshot session) =>
    session == null ? null : string.Join(":", "effect", session.Id,
        session.Step.ToString(), session.StepId ?? string.Empty);
```

所有 `UAEffectCardSelectionRequest`、`UAEffectOptionSelectionRequest`、Raid wizard 分步请求都传 `BuildOperationId(currentSession)`；Raid wizard 自己的 body/move 子步在末尾再附 `:raid-body`、`:raid-position`、`:raid-retire`，确保真正换步骤时展开。

为 `sessionRoot` 绑定一个 `UACollapsiblePanel inlineCollapsiblePanel`。`UsesInlineSelectionView()` 时调用 `BeginOperation`，进度为 `$"{selectedTokens.Count}/{currentSession.MaximumSelections}"`；同一操作快照不执行 `selectedTokens.Clear()`，新操作才清空。离开 inline view 或 `ResetForNewMatch()` 时 `EndOperation/ResetForLifecycle`。

- [ ] **Step 6：运行测试、检查动画次序回归并提交。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
git diff --check -- 'Assets/Script/Network/Presentation/UABattleUiContracts.cs' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Script/Battle/UA/UAOptionSelectionModalUI.cs' 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git add -- 'Assets/Script/Network/Presentation/UABattleUiContracts.cs' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Script/Battle/UA/UAOptionSelectionModalUI.cs' 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git commit -m 'feat: collapse effect selection panels'
```

Expected: 所有选择保持测试和既有返回卡组动画测试 PASS。

---

### Task 4：接入确认对话框、Mulligan 与阶段确认

**Files:**
- Modify: `Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`
- Modify: `Assets/Script/Battle/UA/UAPhaseSectionUI.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: `UACollapsiblePanel.Attach(...)`。
- Produces:

```csharp
public void Show(string operationId, string title, string description,
    string yesCaption, string noCaption, Action yes, Action no,
    string progressText = null)
```

保留原 `Show(title, description, ...)` overload，使未迁移的调用方仍可编译，但本需求范围内所有调用都必须使用带稳定 ID 的版本。

- [ ] **Step 1：写失败的确认 Panel 覆盖测试。**

测试阻挡、额外抽卡、攻击结束、阶段确认和 Mulligan：

```csharp
[UnityTest]
public IEnumerator CollapsedYesNoKeepsCallbacksAndDoesNotResolve()
{
    int yes = 0;
    UAYesNoConfirmationDialog dialog = CreateDialog();
    dialog.Show("decision:m1:extra-draw:0", "AP draw", "Draw?",
        "Yes", "No", () => yes++, null);
    dialog.CollapsiblePanel.Collapse();
    yield return WaitForTransition();
    Assert.That(yes, Is.Zero);
    dialog.CollapsiblePanel.Expand();
    yield return WaitForTransition();
    Click(dialog, "Yes Button");
    Assert.That(yes, Is.EqualTo(1));
}
```

另验证：同一 ID 重复 `Show` 保留收缩；新 ID 展开；`Hide` 清委托与操作编号；等待响应时 disabled Button 经收缩／展开仍 disabled；Mulligan 收缩不发送 `DecideMulliganCommand`。

- [ ] **Step 2：运行测试并确认失败。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: FAIL，现有 dialog 没有 `OperationId` 和 `CollapsiblePanel`。

- [ ] **Step 3：扩展通用确认对话框。**

`BuildVisuals()` 后执行：

```csharp
collapsiblePanel = UACollapsiblePanel.Attach(gameObject, panel,
    GetComponent<Image>());
```

`Show(operationId, ...)` 只更新文字和回调，并调用 `BeginOperation`；`Hide()` 的顺序固定为：禁用按钮、清空 `onYes/onNo`、`EndOperation()`、关闭 GameObject。`Resolve` 先复制 callback，再 `Hide()`，最后只调用一次 callback。

- [ ] **Step 4：为每个调用方提供稳定操作编号。**

- 阻挡：`block:{MatchId}:{AttackerInstanceId}:{DefendingPlayer.Value}`。
- 额外抽卡：`decision:{MatchId}:ExtraDraw:{localPlayerSeat}`。
- 攻击结束效果：`effect:{session.Id}:{session.Step}:{session.StepId}:attack-end`。
- Mulligan：`decision:{MatchId}:{localPlayerSeat}:Mulligan`；保留现有自定义两按钮布局，在创建时对其 Root/Panel 调用 `Attach`，隐藏时 `EndOperation`。
- 阶段确认：权威模式使用 `phase:{InputCommandAdapter.LocalPlayer.Value}:{phaseText.text}`；旧本地模式使用 `phase:local:{UARuleManager.Instance.CurrentPhase}`。每次正常取消/确认后 `Hide` 清状态。

`UABattlePresenter.ResetForNewMatch()`、`BeginRecovery()`、`OnDisable()` 和 `UAEffectSessionPresenter.ResetForNewMatch()` 必须对各自持有的组件调用 `ResetForLifecycle()`，再关闭对象。

- [ ] **Step 5：运行测试并提交。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
git diff --check -- 'Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Script/Battle/UA/UAPhaseSectionUI.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git add -- 'Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Script/Battle/UA/UAPhaseSectionUI.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m 'feat: collapse battle confirmation panels'
```

Expected: 五类确认 Panel 都可收缩；收缩动作本身不产生任何 MatchCommand。

---

### Task 5：实现 Presenter 只读输入路由与生命周期清理

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs`
- Modify: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs`
- Modify: `Assets/Script/Battle/UA/UAAuthoritativeZonePanelUI.cs`
- Modify: `Assets/Script/Battle/UA/UAReadOnlyCardInspector.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: `UACollapsiblePanel.GlobalCollapseStateChanged`、`GlobalExpandRequested`、`GlobalOperationBegan`、`IUAReadOnlyCardInspector`。
- Produces: `internal bool IsReadOnlyInspectionMode { get; }`，只供测试和 Presenter 路由判断。

- [ ] **Step 1：写命令安全与查看路由的失败测试。**

覆盖以下矩阵：

1. 收缩阻挡 Panel 后点击本可阻挡的角色，不发送 `DeclareBlockCommand`，但 `CardClicked` 到达 Presenter 并打开详情／叠放查看。
2. 收缩效果 Panel 后点击本可攻击／发动 Main 的卡，不发送 `DeclareAttackCommand` 或 `ActivateMainCommand`；Action Menu 仅显示 `View details` 与有叠放时的 `Inspect under cards`。
3. 收缩时拖放手牌、移动角色、结束阶段都不发送命令。
4. 玩家墓地中 `CanActivate == true` 的卡，在收缩时打开 `UAReadOnlyCardInspector`，不显示发动按钮且不发送 `ActivateMainCommand`。
5. 移除区和对手墓地只传递快照已公开的 definition ID。
6. 查看层打开时状态条仍可见；按 `Expand` 先关闭查看层再展开 Panel。
7. 新 operation、Recovery、重连快照、新 Match ID、`OnDisable` 都关闭 Inspector、Action Menu 和旧状态条。

关键命令断言使用真实 Adapter sink：

```csharp
var commands = new List<MatchCommand>();
adapter.Configure(commands.Add, 0);
adapter.ApplySnapshot(snapshot);
CollapseActivePanel();
adapter.ReportCardClick("instance:blocker-1");
adapter.ReportDropIntent("instance:hand-1", CardZone.FrontLine);
Assert.That(commands, Is.Empty);
Assert.That(readOnlyInspector.IsOpen, Is.True);
```

- [ ] **Step 2：运行测试并确认现有提前 return 与操作菜单行为导致失败。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: FAIL；阻挡选择中的 `ReportCardClick` 当前吞掉只读点击，Zone Panel 当前会复用主 Modal 并可能显示发动入口。

- [ ] **Step 3：让 Adapter 在命令被禁用时继续发只读点击通知。**

只修改 `ReportCardClick`，不修改 `Emit`、不新增命令旁路：

```csharp
if (instanceId != null && currentSnapshot != null &&
    localCards.TryGetValue(instanceId, out CardSnapshot card) &&
    currentSnapshot.AttackStep == AttackStep.SelectingBlocker)
{
    if (CanSelectBlocker(card))
        RequestBlock(instanceId);
    else
        CardClicked?.Invoke(presentationKey);
    return;
}
CardClicked?.Invoke(presentationKey);
```

收缩进入时 Presenter 调用 `inputAdapter.SetInputEnabled(false)`；展开时调用现有 `RefreshPresentation()` 根据权威快照恢复，不直接强制开启。这样拖放和所有 Request 方法继续由现有 `Emit` 安全拒绝。

- [ ] **Step 4：扩展场上操作菜单为明确的只读入口。**

`UAFieldCardActionMenu.Show` 改成明确参数：

```csharp
public void Show(RectTransform target, bool canViewDetails,
    bool canInspectUnderCards, bool canActivate, bool canAttack,
    Action viewDetails, Action inspectUnderCards,
    Action activate, Action attack)
```

增加 `View Details` 按钮。正常模式沿用既有 Activate/Attack；只读模式固定 `canActivate = canAttack = false`，详情调用 `readOnlyInspector.ShowDetail(card.DefinitionId)`，叠放调用 `OpenUnderCards`。若 Inspector 缺失，只允许 `cardDetailPresenter.ShowDetail`，仍不开放命令。

- [ ] **Step 5：在 Presenter 管理全局收缩状态。**

增加序列化 provider 和状态：

```csharp
[SerializeField] private MonoBehaviour readOnlyInspectorProvider;
private IUAReadOnlyCardInspector readOnlyInspector;
private UACollapsiblePanel collapsedPanel;
internal bool IsReadOnlyInspectionMode => collapsedPanel != null &&
    collapsedPanel.IsOpen && collapsedPanel.IsCollapsed;
```

`OnEnable` 订阅三个静态事件，`OnDisable/OnDestroy` 成对退订。事件处理器先验证 Panel 属于同一个 Canvas：

```csharp
private bool Owns(UACollapsiblePanel panel) => panel != null &&
    panel.GetComponentInParent<Canvas>() == GetComponentInParent<Canvas>();
```

- 收缩：记录 Panel，隐藏普通 Action Menu，禁用 Adapter 命令，刷新卡牌交互。
- 展开请求：先 `readOnlyInspector.Close()`，再允许 Panel 展开。
- 展开完成：清空 `collapsedPanel` 并 `RefreshPresentation()`；恢复值仍受 Recovery、动画等待和权威快照限制。
- 新 operation：关闭 Inspector；若旧收缩 Panel 与新 Panel 不同，对旧 Panel 调用 `ResetForLifecycle()`，保证 Presenter 仍维持现有串行 Panel 模型。
- 新 operation 事件、`BeginRecovery`、`ResetForNewMatch`、`OnDisable`：统一调用 `ClearReadOnlyInspection()`，关闭 Inspector 和菜单并清状态。

- [ ] **Step 6：区域按钮按模式路由。**

`UAAuthoritativeZonePanelUI` 增加：

```csharp
[SerializeField] private MonoBehaviour readOnlyInspectorProvider;
[SerializeField] private UABattlePresenter battlePresenter;
```

当 `battlePresenter.IsReadOnlyInspectionMode`：

- Graveyard 调用 `OpenDefinitions`，输入只取 `current.GraveyardCards.Select(card => card.DefinitionId)`。
- Removed 调用 `OpenDefinitions`，输入只取 `RemovedDefinitionIds`。
- 不读取 `InstanceId`，不检查 `CanActivate`，不调用 `RequestActivateMain`。

正常模式保持现有墓地发动逻辑；常驻数量、Outline 和 HUD 不改。

- [ ] **Step 7：运行测试、核对不改变动画顺序并提交。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
git diff --check -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UAInputCommandAdapter.cs' 'Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs' 'Assets/Script/Battle/UA/UAAuthoritativeZonePanelUI.cs' 'Assets/Script/Battle/UA/UAReadOnlyCardInspector.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UAInputCommandAdapter.cs' 'Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs' 'Assets/Script/Battle/UA/UAAuthoritativeZonePanelUI.cs' 'Assets/Script/Battle/UA/UAReadOnlyCardInspector.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m 'feat: route collapsed panels to read-only inspection'
```

Expected: 命令 sink 在只读矩阵中始终为空；完整 Networking PlayMode 程序集 PASS。

---

### Task 6：场景幂等接线、验证器与完整构建验证

**Files:**
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`
- Modify: `Assets/Scenes/UA/UA Battle Zone.unity`

**Interfaces:**
- Consumes: Tasks 1–5 的组件和序列化字段。
- Produces:
  - `EnsureBattlePassBlockButton()` 重复运行后仍只有一个独立 Inspector、每个目标 Panel 一个 `UACollapsiblePanel`、一个 Minimize 按钮和一个状态条。
  - `public static void EnsureBattlePanelsTwiceAndValidate()`：只对 Battle Scene 连续执行两次接线并验证幂等，不调用或重建 Network Bootstrap Scene。

- [ ] **Step 1：先扩展场景构建失败测试。**

在 `UANetworkSceneBuilderTests` 的两次构建测试中增加：

```csharp
Assert.That(roots.SelectMany(root =>
    root.GetComponentsInChildren<UAReadOnlyCardInspector>(true)),
    Has.Exactly(1).Items);
Assert.That(allTransforms.Count(item =>
    item.name == "Read Only Card Inspector"), Is.EqualTo(1));
Assert.That(allTransforms.Count(item =>
    item.name == "Collapsed Status Bar"),
    Is.EqualTo(3));
```

逐项断言卡牌选择 Modal、选项 Modal、Effect Session Root 均有组件；独立 Inspector 自己没有 `UACollapsiblePanel`；两套 Zone Panel 和 `UABattlePresenter.readOnlyInspectorProvider` 指向同一个 Inspector。

在 `UANetworkBuildVerifierTests` 新增缺组件、重复 Inspector、丢失 provider、把常驻 HUD 错接为收缩组件时的失败闭锁断言。

- [ ] **Step 2：运行 EditMode，确认 Builder/Verifier 测试失败。**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: 新增场景接线断言 FAIL；现有 MatchCore 规则测试不得因计划外代码改变而失败。

- [ ] **Step 3：实现幂等 Builder 接线。**

在 `EnsureBattlePassBlockButton()` 中调用新的私有 helper：

```csharp
EnsureCollapsibleBattlePanels(roots, presenter, selectionModal, optionModal);
```

Helper 必须：

1. 对 selection、option 和 Effect Session Root 使用 `GetOrAdd<UACollapsiblePanel>`，并通过 `SerializedObject` 绑定各自完整内容与 Backdrop。
2. 从现有 selection Modal 复制一套独立 GameObject，命名 `Read Only Card Inspector`；第二次运行按名字和组件复用，不再次复制。
3. 清空复制 Modal 的运行态对象；移除复制出的 `UACollapsiblePanel` 与 `UAAuthoritativeSelectionViewAdapter`；添加／复用 `UAReadOnlyCardInspector`，绑定专用 Modal 与 detail provider。
4. 把 Inspector 绑定给 Presenter 和两个 `UAAuthoritativeZonePanelUI`。
5. 只修改 `UA Battle Zone.unity`，保存后再次运行不得产生第三次 diff。

运行时创建的 Yes/No 与 Mulligan 由各自 `Create` 方法接入，不在场景中预建。

新增 `EnsureBattlePanelsTwiceAndValidate()`，其完整职责是依次调用两次 `EnsureBattlePassBlockButton()`，重新打开 Battle Scene，然后断言：一个 selection Modal、一个 option Modal、一个 Effect Session Root、三个 authored `UACollapsiblePanel`、一个 Inspector，最后运行 Battle Scene 的相同引用检查。不要复用现有 `BuildTwiceAndValidate()`，因为后者只负责 Network Bootstrap Scene。

- [ ] **Step 4：扩展 Build Verifier。**

在 Battle Scene 检查中要求：

- 目标 authored Panel 的 `UACollapsiblePanel` 数量和引用正确。
- 恰好一个 `UAReadOnlyCardInspector`，其专用 Modal 与主选择 Modal 不是同一实例。
- Presenter 与两个 Zone Panel 的 inspector provider 非空且相同。
- Inspector subtree 不含 `UAInputCommandAdapter`、`UAAuthoritativeSelectionViewAdapter` 或 `UACollapsiblePanel`。
- AP、能源、回合、牌库／墓地／移除区数量等常驻 HUD 不含收缩组件。

验证器不要求运行时确认 Dialog 预先存在。

- [ ] **Step 5：运行 Builder 两次、EditMode 和 Verifier。**

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePanelsTwiceAndValidate'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunNetworkVerifier.ps1'
git diff --check -- 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Scenes/UA/UA Battle Zone.unity'
```

Expected: Builder 两次成功、EditMode 0 failed、日志含 `UA_NETWORK_BUILD_VERIFY_OK`、diff check 无输出。

- [ ] **Step 6：运行完整 PlayMode 与 Windows Player 构建。**

先确保 Unity Editor 已关闭，再运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -quit -projectPath 'C:\Users\Inori\Unity\FYP' -buildWindows64Player 'C:\Users\Inori\Unity\FYP\Builds\Windows\FYP.exe' -logFile 'C:\Users\Inori\Unity\FYP\Logs\WindowsPlayer-CollapsiblePanels.log'
```

Expected: PlayMode 0 failed；Unity 退出码 0；`Builds/Windows/FYP.exe` 存在；构建日志无 compiler error。若许可证拒绝 batchmode，只报告许可证阻塞并保留所有已通过测试结果，不通过编辑许可证文件绕过。

- [ ] **Step 7：人工验收。**

在 1920×1080、1600×900 和窗口缩放状态分别验证：

- 阻挡、额外抽卡、攻击结束、阶段确认、Mulligan、Trigger/效果选项、卡牌选择／排序、内嵌效果均有右上角 `Minimize`。
- 收缩约 0.2 秒，状态条顶部居中且不超过画面约 70%。
- 收缩后可查看详情、叠放、墓地、移除区；不可攻击、阻挡、登场、移动、发动效果或结束阶段。
- 展开前先关闭只读查看层；原选择、顺序、页签和 disabled 状态保留。
- 新操作、Recovery、重连、新比赛、禁用 Presenter 后无残留状态条。
- 攻击／阻挡／伤害、Trigger、抽卡、登场、退场和返回卡组动画时序与实现前一致。

截屏验收不要使用 `Win + Shift + S`；先保留并持续提醒 D3D12 Player 可能因此退出的问题，可用手机拍摄或外部录屏完成本次观察。

- [ ] **Step 8：只提交场景、Builder、Verifier 和对应测试。**

```powershell
git add -- 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Scenes/UA/UA Battle Zone.unity'
git commit -m 'build: wire collapsible battle panels'
git status --short
```

Expected: 本功能文件已提交；`git status --short` 中仍可见的 Addressables、卡牌资料、缓存和其他既有改动保持原样、未被暂存或恢复。

---

## 规格覆盖自检表

- 展开／收缩视觉、顶部状态条、0.2 秒、70% 最大宽度：Task 1。
- 稳定操作编号、同操作刷新保持、新操作展开、正常关闭清理：Tasks 1、3、4。
- 选择、顺序、页签、回调、等待状态保持：Tasks 3、4。
- 独立只读详情／墓地／移除区／叠放查看层：Tasks 2、5。
- 收缩期间禁止攻击、阻挡、登场、移动、发动和结束阶段：Task 5。
- CardClicked 只读通知且不重开 Adapter 权限：Task 5。
- 阻挡、额外抽卡、攻击结束、阶段确认、Mulligan、Trigger/选项、卡牌选择／排序、内嵌效果覆盖：Tasks 3、4。
- Recovery、重连、新比赛、OnDisable 清理：Tasks 4、5。
- Scene Builder 幂等与 Build Verifier 精确检查：Task 6。
- EditMode、PlayMode、Verifier、Windows 构建和多分辨率人工检查：Task 6。
- 不改变既有战斗、Trigger 或动画顺序：全局约束及 Tasks 3、5、6 的回归测试。

