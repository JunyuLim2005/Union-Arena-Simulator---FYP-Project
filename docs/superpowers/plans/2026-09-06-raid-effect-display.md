# RAID Effect Display Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 修正双方视角的 RAID 卡下叠放显示，并将场上卡牌点击改为带隐私保护的“查看卡下／发动效果／攻击”黄色按钮菜单。

**Architecture:** 保持 MatchCore、快照协议和服务端权威规则不变。`UABattlePresenter` 负责从 viewer 专属快照布局卡下层、选择场上卡牌及生成操作请求；新的 `UAFieldCardActionMenu` 只负责运行时按钮 UI；`UAInputCommandAdapter` 继续负责命令发送，但普通场上点击不再直接发送命令。

**Tech Stack:** Unity 6000.3.9f1、C#、uGUI、TextMeshPro、NUnit PlayMode tests。

## Global Constraints

- 蓝本为 `card-effect-visualization` 提交 `320cb094`，功能分支为 `raid-effect-display`。
- 不新增网络 DTO、MatchState 字段、卡牌规则或第三方依赖。
- RAID 正面底牌双方可见；己方盖卡身份可见；对手未展示盖卡身份不可见。
- 点击场上卡牌本身不得直接发动 `[启动·主要]` 或发起攻击。
- 阻挡选择保留现有直接点击行为。
- 复用 `UACardSelectionModalUI.OpenDefinitionViewer`，不修改场景或 Prefab。
- 以最小改动完成，不进行无关重构。

---

## File Map

- Create: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs` — 运行时黄色操作菜单，只管理三个按钮、定位和关闭。
- Create: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs.meta` — Unity 脚本资源 metadata。
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs` — 卡下层布局、点击选择、按钮可用性、查看列表和菜单生命周期。
- Modify: `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs` — 普通点击只广播选择事件，暴露显式启动命令和可攻击查询；阻挡点击保持原状。
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs` — 覆盖叠放朝向、菜单命令、生命周期和卡下隐私。

---

### Task 1: 修正 RAID 与盖卡叠放几何

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`

**Interfaces:**
- Consumes: `CardSnapshot.RaidLayers`、`CardSnapshot.FaceDownAttachments`、`CardSnapshot.Orientation`。
- Produces: `private int ReconcileLayers(GameObject visual, string groupName, IReadOnlyList<CardLayerSnapshot> layers, ISet<string> desired, int depth)`，返回下一层深度。

- [ ] **Step 1: 写失败的双方视角叠放测试**

在 `UABattlePresenterTests` 增加 `RaidBodyStaysUprightAndBehindRestedTopForBothViews`。为本地和对手前线各创建一张 `Rested` RAID host，`RaidLayers` 为 base、top；应用快照后验证：

```csharp
Assert.That(localHost.localRotation.eulerAngles.z,
    Is.EqualTo(90f).Within(0.1f));
Transform localBase = localHost.Find("RaidLayers/local-base");
Assert.That(localBase.rotation.eulerAngles.z,
    Is.EqualTo(0f).Within(0.1f));
Assert.That(localBase.localPosition.y, Is.LessThan(0f));
Assert.That(localBase.parent.GetSiblingIndex(),
    Is.LessThan(localHost.Find("Image").GetSiblingIndex()));

Transform opponentBase = opponentHost.Find("RaidLayers/opponent-base");
Assert.That(opponentBase.rotation.eulerAngles.z,
    Is.EqualTo(0f).Within(0.1f));
Assert.That(opponentBase.localPosition.y, Is.LessThan(0f));
```

同一测试加入一个盖卡并断言其纵向偏移量比 RAID base 更深，避免两组层完全重合。

- [ ] **Step 2: 运行测试并确认失败**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.RaidBodyStaysUprightAndBehindRestedTopForBothViews'
```

Expected: FAIL；当前 base 继承 90° 旋转，且没有负向 Y 偏移。

- [ ] **Step 3: 实现最小层布局**

在 `ReconcileCard` 中连续传递深度：

```csharp
int depth = ReconcileLayers(visual, "RaidLayers", card.RaidLayers,
    desired, 0);
ReconcileLayers(visual, "Attachments", card.FaceDownAttachments,
    desired, depth);
```

在 `ReconcileLayers` 中让 group 抵消 host 的旋转、位于卡面之前，并重置每个复用层的几何：

```csharp
private const float UnderCardOffset = 20f;

private int ReconcileLayers(GameObject visual, string groupName,
    IReadOnlyList<CardLayerSnapshot> layers, ISet<string> desired, int depth)
{
    Transform group = EnsureMarker(visual.transform, groupName);
    group.SetAsFirstSibling();
    group.localPosition = Vector3.zero;
    group.localRotation = Quaternion.Inverse(visual.transform.localRotation);
    group.localScale = Vector3.one;
    foreach (CardLayerSnapshot layer in layers)
    {
        string safeKey = SafeKey(layer.InstanceId, layer.BackToken);
        string name = DisplayKey(layer.InstanceId, layer.BackToken);
        if (safeKey == null || name == null || !desired.Add(safeKey))
            continue;
        GameObject layerVisual = GetOrCreateVisual(safeKey);
        layerVisual.name = name;
        layerVisual.transform.SetParent(group, false);
        layerVisual.transform.localPosition =
            new Vector3(0f, -UnderCardOffset * ++depth, 0f);
        layerVisual.transform.localRotation = Quaternion.identity;
        layerVisual.transform.localScale = Vector3.one;
        SetCardInteraction(layerVisual, false);
        ApplyLayerIdentity(layerVisual, layer);
    }
    return depth;
}
```

`ApplyLayerIdentity` 使用 `DefinitionId`，或在 `BackToken` 已经存在于 `identityCache` 时使用被权威展示过的身份；详情 hover 绑定同一个最终可见定义 ID。

- [ ] **Step 4: 运行目标测试及现有层复用测试**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests'
```

Expected: PASS；`RealPrefabNamesAndLayerCardsAreReconciled` 继续复用相同视觉实例。

- [ ] **Step 5: 提交**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "fix: present raid undercards upright"
```

---

### Task 2: 将场上点击改为黄色操作菜单

**Files:**
- Create: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs`
- Create: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs.meta`
- Modify: `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Produces: `UAFieldCardActionMenu.Create(Transform parent)`；`Show(RectTransform target, bool canInspect, bool canActivate, bool canAttack, Action inspect, Action activate, Action attack)`；`Hide()`。
- Produces: `UAInputCommandAdapter.RequestActivateMain(string instanceId)`；`UAInputCommandAdapter.CanRequestAttack(CardSnapshot card)`。
- Consumes: `PlayerSnapshot.ActivatableMainInstanceIds` 和现有 `RequestAttack`。

- [ ] **Step 1: 写点击不直接发命令与按钮可用性的失败测试**

增加 `FieldClickShowsApplicableActionsWithoutSendingCommand`：主要阶段快照包含一张位于 `ActivatableMainInstanceIds` 的本地 RAID 前线卡。执行 pointer click 后验证命令列表为空、“查看卡下”和“发动效果”按钮可见、“攻击”不可见；调用“发动效果”按钮后只出现一个 `ActivateMainCommand`。

增加 `AttackButtonSendsOneDeclareAttackCommand`：攻击阶段、本地 active 前线 Character，点击后命令为空；“攻击”按钮可见，调用后只出现一个 `DeclareAttackCommand`。

```csharp
ExecuteEvents.Execute(host.gameObject, new PointerEventData(null),
    ExecuteEvents.pointerClickHandler);
Assert.That(commands, Is.Empty);
Assert.That(ActionButton(fixture.Presenter, "Inspect Under Cards").activeSelf,
    Is.True);
Assert.That(ActionButton(fixture.Presenter, "Activate Main").activeSelf,
    Is.True);
ActionButton(fixture.Presenter, "Activate Main")
    .GetComponent<Button>().onClick.Invoke();
Assert.That(commands.Single(), Is.TypeOf<ActivateMainCommand>());
```

- [ ] **Step 2: 运行两个测试并确认失败**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldClickShowsApplicableActionsWithoutSendingCommand'
```

Expected: FAIL；当前点击立即发送 `ActivateMainCommand`，且菜单不存在。

- [ ] **Step 3: 修改命令适配器的点击边界**

保留阻挡选择直接执行；其他点击只广播 `CardClicked`：

```csharp
public void ReportCardClick(string presentationKey)
{
    string instanceId = InstanceIdFromKey(presentationKey);
    if (instanceId != null && currentSnapshot != null &&
        localCards.TryGetValue(instanceId, out CardSnapshot card) &&
        currentSnapshot.AttackStep == AttackStep.SelectingBlocker)
    {
        if (CanSelectBlocker(card))
            RequestBlock(instanceId);
        return;
    }
    CardClicked?.Invoke(presentationKey);
}

public void RequestActivateMain(string instanceId) =>
    Emit(new ActivateMainCommand(instanceId));
```

`CanRequestAttack` 必须检查：输入启用、没有 pending attack intent、进行中的对局、本地为 active player、Attack 阶段、没有 pending decision/effect/attack-end、没有未完成攻击（或处于 `AttackEnd`）、卡由本地控制、位于 FrontLine、Active 且定义类型为 Character。

- [ ] **Step 4: 创建专用运行时菜单组件**

`UAFieldCardActionMenu` 使用一个带 `HorizontalLayoutGroup` 的 `RectTransform` 和三个黄色 `Button`。按钮固定命名及中文文字：

```csharp
("Inspect Under Cards", "查看卡下")
("Activate Main", "发动效果")
("Attack", "攻击")
```

`Show` 替换 listener、设置 active 状态、把菜单定位在 target 上方；`Hide` 关闭根对象。`Update` 在鼠标点击落在菜单和所选卡之外时关闭。按钮颜色使用现有金色轮廓对应的 `new Color(1f, 0.74f, 0.12f, 1f)`。

- [ ] **Step 5: Presenter 接管卡牌选择**

`WireInputAdapter` 订阅和取消订阅 `CardClicked`。`HandleCardClicked` 从最近快照的 FrontLine/EnergyLine 中按安全 presentation key 查找顶层卡，拒绝隐藏层和非场上卡，然后计算：

```csharp
bool canActivate = snapshot.ActivatableMainInstanceIds.Contains(
    card.InstanceId);
bool canAttack = inputAdapter != null &&
    inputAdapter.CanRequestAttack(card);
IReadOnlyList<string> visibleUnderCards =
    VisibleUnderCardDefinitionIds(card);
bool canInspect = visibleUnderCards.Count > 0;
```

三个回调分别调用 `OpenUnderCards(card)`、`RequestActivateMain(card.InstanceId)` 和 `RequestAttack(card.InstanceId)`；如果三个动作均不可用则保持菜单关闭。

- [ ] **Step 6: 运行目标测试**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldClickShowsApplicableActionsWithoutSendingCommand'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.AttackButtonSendsOneDeclareAttackCommand'
```

Expected: 两个测试均 PASS。

- [ ] **Step 7: 提交**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs' 'Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs.meta' 'Assets/Script/Network/Presentation/UAInputCommandAdapter.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "feat: choose field card actions from menu"
```

---

### Task 3: 复用只读面板并落实卡下隐私

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: `UACardSelectionModalUI.OpenDefinitionViewer(string viewerKey, string title, IReadOnlyList<string> definitionIds)`。
- Produces: `private IReadOnlyList<string> VisibleUnderCardDefinitionIds(CardSnapshot card)` 和 `private void OpenUnderCards(CardSnapshot card)`。

- [ ] **Step 1: 写 viewer 隐私失败测试**

增加 `UnderCardViewerShowsPublicRaidAndOnlyAuthorizedAttachments`。建立同一 owner 卡的两份 viewer 快照表达：

- 本地 viewer：base RAID 定义、top RAID 定义、己方 attachment 定义；
- 对手 viewer：base RAID 定义、top RAID 定义、attachment 只有 back token。

分别点击并调用“查看卡下”，验证 modal 生成的定义 ID：本地为 base 与 attachment，对手只有 base；top 不重复。另加 `OpponentHiddenAttachmentAloneDoesNotOfferViewer`，验证只有不透明 back token 时不显示查看按钮。

```csharp
Assert.That(ViewerDefinitionIds(modal),
    Is.EqualTo(new[] { "DEF/BASE", "DEF/PRIVATE" }));
Assert.That(ViewerDefinitionIds(opponentModal),
    Is.EqualTo(new[] { "DEF/BASE" }));
```

- [ ] **Step 2: 运行测试并确认失败**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.UnderCardViewerShowsPublicRaidAndOnlyAuthorizedAttachments'
```

Expected: FAIL；Presenter 尚未构造卡下 viewer。

- [ ] **Step 3: 实现可见定义列表与 modal 查找**

列表必须排除顶层实例，并且仅接受快照直接公开或已通过 `identityCache` 权威展示的定义：

```csharp
private IReadOnlyList<string> VisibleUnderCardDefinitionIds(CardSnapshot card)
{
    return card.RaidLayers.Concat(card.FaceDownAttachments)
        .Where(layer => !string.Equals(layer.InstanceId, card.InstanceId,
            StringComparison.Ordinal))
        .Select(VisibleLayerDefinitionId)
        .Where(id => !string.IsNullOrWhiteSpace(id))
        .ToArray();
}
```

`VisibleLayerDefinitionId` 优先返回 `DefinitionId`；只有 `identityCache` 已包含该 `BackToken` 时才返回缓存身份。`OpenUnderCards` 从 Presenter 所属 Canvas 中惰性查找 `UACardSelectionModalUI`，然后调用：

```csharp
modal.OpenDefinitionViewer(
    "under-card:" + card.InstanceId,
    "卡下列表",
    VisibleUnderCardDefinitionIds(card));
```

- [ ] **Step 4: 运行隐私与面板测试**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.UnderCardViewerShowsPublicRaidAndOnlyAuthorizedAttachments'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.OpponentHiddenAttachmentAloneDoesNotOfferViewer'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests' -TestFilter 'FYP.UA.MatchCore.Tests.PlayerSnapshotPrivacyTests.RaidLayersStayPublicWhileAttachmentsAreOwnerPrivate'
```

Expected: 全部 PASS；现有快照隐私不变。

- [ ] **Step 5: 提交**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "feat: inspect authorized undercards"
```

---

### Task 4: 菜单生命周期与完整回归

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: Task 2 的 `UAFieldCardActionMenu.Hide()`。
- Produces: 快照、恢复、禁用和阻塞状态下不会遗留过期菜单。

- [ ] **Step 1: 写生命周期失败测试**

增加 `FieldActionMenuClosesWhenSelectionBecomesStaleOrInputBlocks`，依次显示菜单并验证以下操作都会关闭：新快照删除所选卡、`BeginRecovery()`、含 `PendingDecision` 的快照、Presenter `enabled = false`。

```csharp
Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.True);
fixture.Presenter.BeginRecovery();
Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
```

- [ ] **Step 2: 运行测试并确认失败**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldActionMenuClosesWhenSelectionBecomesStaleOrInputBlocks'
```

Expected: FAIL；至少一个生命周期入口仍保留菜单。

- [ ] **Step 3: 在所有状态边界统一关闭菜单**

在 `BeginRecovery`、`ResetForNewMatch`、`OnDisable`、`OnDestroy` 调用 `fieldActionMenu?.Hide()`。每次接受快照后，如果 selected key 不再对应场上顶牌，或快照存在 pending decision/effect/trigger、对局结束、输入禁用，则关闭；否则重新计算当前按钮状态。

- [ ] **Step 4: 运行完整验证**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
git diff --check
git status --short
```

Expected: 两个测试程序集 0 failures；`git diff --check` 无输出；状态仅包含本计划预期的修改（若已逐任务提交则工作区干净）。

- [ ] **Step 5: 提交最终生命周期修正**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "test: cover raid action menu lifecycle"
```

