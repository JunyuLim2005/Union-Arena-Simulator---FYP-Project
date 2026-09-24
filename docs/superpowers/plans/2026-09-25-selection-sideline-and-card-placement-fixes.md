# Selection、Sideline 与卡牌位置修复实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 消除所有玩家可见的 `legacy` Selection 文案，修复 EVA-105 本地卡牌错位，为可发动的 Sideline 卡提供金框与确认式选择，并在 Selection panel 显示 Front/Energy 位置。

**Architecture:** 权威领域层继续负责可发动资格和候选卡真实区域；快照只向本地玩家公开已公开区域的 instance id。Presenter 把这些数据投影到现有 Selection modal、Sideline panel 和卡牌视觉，不在 UI 复制卡牌规则，也不新增网络协议字段。

**Tech Stack:** Unity 6000.3.9f1、C#、Unity UI、TextMesh Pro、NUnit、Unity Test Framework、现有 JSON DTO。

## Global Constraints

- 所有玩家可见 UI 都不得显示内部 `legacy`／`Legacy`。
- Selection 文案必须使用设计规格中的精确英文映射。
- EVA-105 位置修复必须先建立能捕获使用方错位、对手方正确这一差异的自动化反馈循环。
- EVA-075 的可发动条件只由 `EvaRedRuleRegistry.ActivateMain` 判断，UI 不复制费用或场地条件。
- Sideline viewer 显示全部卡，可发动卡稳定排在最前；选择后必须按 `Confirm` 才发动。
- 只向查看者公开其自己的可发动 instance id；不得扩大隐藏区域信息。
- 位置标签只显示 `Front line` 或 `Energy line`，并通过现有 `DisplayText` DTO 字段传输。
- 不修改或提交用户现有的 `Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset` 改动。

---

## 文件职责

- `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`：Selection 标题、说明、确认按钮和旧会话文案映射。
- `Assets/Script/Network/Presentation/UABattlePresenter.cs`：Battle 状态文案、卡牌视觉归一化、公开区域 view 投影。
- `Assets/Script/Network/Domain/Engine/UAMainActionAvailability.cs`：权威 Main Phase 可发动来源。
- `Assets/Script/Network/Domain/Snapshots/PlayerSnapshotBuilder.cs`：本地可发动 id 与候选区域标签投影。
- `Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs`：Sideline 可发动 id 和候选标签隐私验证。
- `Assets/Script/Network/Transport/NetworkDtoMapper.cs`：允许公开 Sideline 的可发动 id 通过 DTO 校验。
- `Assets/Script/Network/Presentation/UABattleUiContracts.cs`：Sideline viewer 的 instance id、definition id、可发动状态模型。
- `Assets/Script/Battle/UA/UAAuthoritativeZonePanelUI.cs`：Sideline 金框、排序、Selection panel 和确认发动。
- `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`：可选择／只读候选混排的 zone viewer。
- `Assets/Script/Battle/UA/UACardSelectionOptionUI.cs`：候选卡位置标签。
- `Assets/Script/Editor/UANetworkSceneBuilder.cs`：把本地 zone panel 连接到现有 input adapter。
- `Assets/Tests/EditMode/*.cs`、`Assets/Tests/PlayMode/*.cs`：领域、隐私、DTO、Presenter 和真实 modal 回归覆盖。

### Task 1: 清除所有玩家可见的 `legacy` 文案

**Files:**
- Modify: `Assets/Tests/EditMode/EffectSessionTests.cs:300-372`
- Modify: `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:2899-2948,4228-4260`
- Modify: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs:94-120,824-853`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs:650-670`

**Interfaces:**
- Produces: `BuildCardTitle(EffectSessionSnapshot) -> string`、`BuildCardDescription(EffectSessionSnapshot) -> string`、`BuildCardConfirmText(EffectSessionSnapshot) -> string`。
- Produces: `BuildPendingEffectStatus(EffectSessionSnapshot) -> string`，`LifeDamageSelection` 返回空字符串，让既有攻击步骤说明成为唯一状态文案。

- [ ] **Step 1: 增加旧式会话文案矩阵测试**

在 `EffectSessionTests` 增加：

```csharp
[TestCase(EffectSessionKind.HandLimit,
    "Discard to hand limit", "Choose 1 card(s) to move to the sideline",
    "Discard", "Discard to hand limit")]
[TestCase(EffectSessionKind.LifeDamageSelection,
    "Choose life cards", "Choose 1 card(s)", "Confirm", "")]
[TestCase(EffectSessionKind.LifeTriggerOrder,
    "Trigger Effect", "Choose 1 card(s)", "Confirm",
    "Choose trigger order")]
[TestCase(EffectSessionKind.ActiveTriggerTarget,
    "Choose an active trigger target", "Choose 1 card(s)", "Confirm",
    "Choose an active trigger target")]
[TestCase(EffectSessionKind.ColorTriggerTarget,
    "Choose a color trigger target", "Choose 1 card(s)", "Confirm",
    "Choose a color trigger target")]
[TestCase(EffectSessionKind.SpecialTriggerTarget,
    "Choose a special trigger target", "Choose 1 card(s)", "Confirm",
    "Choose a special trigger target")]
[TestCase(EffectSessionKind.RaidTriggerChoice,
    "Choose cards", "Choose 1 card(s)", "Confirm",
    "Choose a raid trigger effect")]
[TestCase(EffectSessionKind.Generic,
    "Choose cards", "Choose 1 card(s)", "Confirm", "Choose cards")]
public void LegacySelectionCopyUsesPlayerFacingKindText(
    EffectSessionKind kind, string title, string description,
    string confirm, string status)
{
    EffectSessionSnapshot session = CreatePresentationSnapshot(
        "legacy-" + kind, kind.ToString(), "legacy",
        EffectChoiceKind.Cards, 1, 1, false, new[] { "Candidate" });
    Type effect = Type.GetType(
        "UAEffectSessionPresenter, FYP.UA.Presentation", true);

    Assert.That(InvokeCopy(effect, "BuildCardTitle", session),
        Is.EqualTo(title));
    Assert.That(InvokeCopy(effect, "BuildCardDescription", session),
        Is.EqualTo(description));
    Assert.That(InvokeCopy(effect, "BuildCardConfirmText", session),
        Is.EqualTo(confirm));
    Assert.That(InvokeCopy(effect, "BuildPendingEffectStatus", session),
        Is.EqualTo(status));
}
```

使用现有 reflection pattern 实现测试私有 helper `InvokeCopy`。在 `UABattlePresenterTests` 增加一个 LifeDamage snapshot，断言状态包含 `Choose 2 life cards` 且不包含 `Legacy`；再增加 Special Trigger snapshot，断言状态包含 `Choose a special trigger target`。

- [ ] **Step 2: 运行 RED 测试**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 新矩阵中除 Life Trigger 标题外的旧式标题／状态失败，现值为 `Legacy` 或通用 `Confirm`。

- [ ] **Step 3: 集中实现文案映射**

在 `UAEffectSessionPresenter` 中加入并复用：

```csharp
private static bool IsLegacy(EffectSessionSnapshot session) =>
    string.Equals(session.StepId, "legacy", StringComparison.OrdinalIgnoreCase);

private static string BuildLegacyTitle(string ruleId) => ruleId switch
{
    nameof(EffectSessionKind.HandLimit) => "Discard to hand limit",
    nameof(EffectSessionKind.LifeDamageSelection) => "Choose life cards",
    nameof(EffectSessionKind.LifeTriggerOrder) => "Trigger Effect",
    nameof(EffectSessionKind.ActiveTriggerTarget) =>
        "Choose an active trigger target",
    nameof(EffectSessionKind.ColorTriggerTarget) =>
        "Choose a color trigger target",
    nameof(EffectSessionKind.SpecialTriggerTarget) =>
        "Choose a special trigger target",
    _ => "Choose cards"
};

internal static string BuildPendingEffectStatus(
    EffectSessionSnapshot session)
{
    if (session == null)
        return string.Empty;
    if (session.RuleId == nameof(EffectSessionKind.LifeDamageSelection))
        return string.Empty;
    if (session.RuleId == nameof(EffectSessionKind.LifeTriggerOrder))
        return "Choose trigger order";
    if (session.RuleId == nameof(EffectSessionKind.RaidTriggerChoice))
        return "Choose a raid trigger effect";
    return IsLegacy(session) ? BuildLegacyTitle(session.RuleId) :
        BuildCardTitle(session);
}
```

让 `BuildCardTitle` 在 step 映射之前处理 `IsLegacy`；让 HandLimit 的说明和确认分别返回弃牌说明与 `Discard`。把 fallback summary 的 `currentSession.StepId` 改为 `BuildPendingEffectStatus(currentSession)`。在 `UABattlePresenter.UpdateStatus` 中，仅当 helper 返回非空字符串时加入状态 parts。

- [ ] **Step 4: 加入生产 UI 审计并验证 GREEN**

在 `UAEnglishUiAuditTests` 读取两个 Presenter 源文件，断言不存在以下玩家可见生成方式：

```csharp
Assert.That(source, Does.Not.Contain(
    "HumanizeStatusToken(snapshot.PendingEffectSession.StepId)"));
Assert.That(source, Does.Not.Contain(
    "$\"{currentSession.StepId} \""));
```

重跑 Step 2 两条命令，Expected: exit code `0`。

- [ ] **Step 5: 提交 Task 1**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/EditMode/EffectSessionTests.cs' 'Assets/Tests/EditMode/UAEnglishUiAuditTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "fix: replace legacy selection labels"
```

### Task 2: 建立 EVA-105 错位反馈循环并修复共享视觉复用

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:977-1110`
- Modify only after RED: `Assets/Script/Network/Presentation/UABattlePresenter.cs:415-467,1377-1427`

**Interfaces:**
- Consumes: `ReconcileCard(CardSnapshot, Transform, ISet<string>, bool, bool)`。
- Produces: reused preview 与 cold-created field visual 具有相同 parent-relative `RectTransform` 和 rested rotation。

- [ ] **Step 1: 写使用方复用／对手方冷创建的差分测试**

增加 `Eva105OutsideDeploymentMatchesColdOpponentPresentation`。在 PlayMode 测试中按 `EvaRulesStarterAndPromoTests.Eva105WhenSidelinedDrawsTwoThenMayDiscardAndPlayLowCostRedReiRested` 的既有状态构造建立真实 `MatchState`：RAID 状态 EVA-105、两张牌库顶牌、Outside 的合格 EVA-069，以及可令 EVA-105 退场的攻击。调用 `UAAttackEngine.Sideline` 打开 EVA-105 的弃牌步骤，再依次经 `MatchCommandProcessor.Process` 发送 `ChooseCardsCommand` 完成弃牌、选择 Outside 角色和 `ChooseOptionCommand` 选择 `front`／`energy`；不得直接伪造最终 CardSnapshot 来代替规则链。

每个权威步骤后分别用 `PlayerSnapshotBuilder.Build(state, owner)` 与 `Build(state, opponent)` 生成双方 snapshot 并喂给两个 Presenter fixture。两个 fixture 使用同一个真实尺寸 `RectTransform` card prefab；使用方会先把候选卡呈现为 Sideline preview，再复用为横置场上卡，对手方在最终公开 snapshot 才冷创建场上 visual。对 Front 与 Energy 两个目标区域、候选原本位于 Sideline 顶牌与非顶牌两种顺序循环，并比较：

```csharp
Assert.That(reused.parent.name, Is.EqualTo(cold.parent.name));
Assert.That(reused.anchorMin, Is.EqualTo(cold.anchorMin));
Assert.That(reused.anchorMax, Is.EqualTo(cold.anchorMax));
Assert.That(reused.pivot, Is.EqualTo(cold.pivot));
Assert.That(reused.anchoredPosition, Is.EqualTo(cold.anchoredPosition));
Assert.That(reused.sizeDelta, Is.EqualTo(cold.sizeDelta));
Assert.That(reused.localScale, Is.EqualTo(cold.localScale));
Assert.That(reused.localEulerAngles.z,
    Is.EqualTo(cold.localEulerAngles.z).Within(0.01f));
Assert.That(reused.localEulerAngles.z,
    Is.EqualTo(90f).Within(0.01f));
```

使用 `UnityTest` 在每次 snapshot 后 `yield return null`，每种组合重复 20 次，提升间歇问题重现率。每轮使用新的 match id 和 fixture，避免上一轮对象污染被误当作重现条件。

- [ ] **Step 2: 运行唯一反馈命令并确认 RED-capable**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: `Eva105OutsideDeploymentMatchesColdOpponentPresentation` 至少在一个序列的 parent-relative geometry 上失败。若仍为 GREEN，不得修改生产代码；依次加入 snapshot 中 Outside 顶牌变化、候选 Selection modal 的 open/close，以及一帧空窗状态，仍由同一个权威状态链产生 snapshot 并保留 20 次循环，直到测试捕获使用方与冷创建对手方的错位差异。若所有真实序列仍不能 RED，停止 Task 2 并报告无法自动重现，不猜测修改生产代码。

- [ ] **Step 3: 记录并验证 3 个有明确预测的假设**

按失败属性排序验证：

1. preview 几何在目标 transform 赋值之后才恢复；预测：只改变恢复顺序即可使 reused 等于 cold；
2. hidden preview 保留在 `previewVisuals` 导致下一次错误恢复；预测：retire 时移除集合即可消除仅经过 hidden 状态的失败；
3. hover／CanvasGroup 状态跨 zone 保留；预测：明确 reset interaction 后 geometry 不变但输入状态恢复。

每次只改一个变量并重跑 Step 2 命令；临时日志必须带 `[DEBUG-eva105-position]`，确认后全部删除。

- [ ] **Step 4: 应用最小共享修复**

若假设 1 被证实，把普通 zone 分支调整为先恢复 preview，再应用目标 transform：

```csharp
if (previewVisuals.Remove(visual))
    RestoreNormalRectTransformGeometry(visual);
Transform parent = ResolveParent(root, card.Slot,
    card.Zone == CardZone.FrontLine || card.Zone == CardZone.EnergyLine);
visual.transform.SetParent(parent, false);
if (parent.GetComponent<LayoutGroup>() == null)
    visual.transform.localPosition = Vector3.zero;
visual.transform.localScale = Vector3.one;
visual.transform.localRotation = card.Zone == CardZone.Life ||
    card.Zone == CardZone.RevealedLife
        ? Quaternion.Euler(0f, 0f, -90f)
        : card.Orientation == CardOrientation.Rested
            ? Quaternion.Euler(0f, 0f, 90f)
            : Quaternion.identity;
```

若测试证明假设 2，另在停用 undesired visual 时执行 `previewVisuals.Remove(pair.Value)` 并恢复 geometry。不得加入 EVA-105 卡号判断。

- [ ] **Step 5: 验证原始与最小重现均 GREEN**

重跑 PlayMode assembly，随后执行：

```powershell
rg -n "DEBUG-eva105-position" Assets
```

Expected: tests exit `0`，`rg` 无输出。

- [ ] **Step 6: 提交 Task 2**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "fix: normalize reused sideline card geometry"
```

### Task 3: 让权威可发动列表支持本地 Sideline

**Files:**
- Modify: `Assets/Tests/EditMode/MainActionAvailabilityTests.cs`
- Modify: `Assets/Tests/EditMode/PlayerSnapshotPrivacyTests.cs`
- Modify: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`
- Modify: `Assets/Script/Network/Domain/Engine/UAMainActionAvailability.cs:44-67`
- Modify: `Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs:176-200`
- Modify: `Assets/Script/Network/Transport/NetworkDtoMapper.cs:875-901`

**Interfaces:**
- Produces: `ActivatableMainInstanceIds` 可包含查看者自己的公开 Front、Energy 或 Outside 卡。

- [ ] **Step 1: 增加 EVA-075 条件矩阵测试**

用 `PlayRuleFixture.CreateMainPhaseState(1)` 和真实 EVA catalog 建立位于 Outside 的 EVA-075。分别验证满足全部条件时包含其 id，以及下列任一条件失败时不包含：手牌少于 2、AP 为 0、能量不足、两条线均满、错误阶段、对手 viewer。

核心断言：

```csharp
MainActionAvailability availability =
    UAMainActionAvailability.Evaluate(state, player.Id);
Assert.That(availability.ActivatableMainInstanceIds,
    Does.Contain(eva075.TopInstanceId));
```

- [ ] **Step 2: 增加快照、隐私和 DTO RED 测试**

断言 owner snapshot 保留该 Outside id，opponent snapshot 为空，`SnapshotPrivacyScanner.Scan` 无违规；把 opponent 或 Hand id 伪造进列表时产生违规。DTO round trip 必须保留合法 Outside id，反序列化包含非查看者 Outside id 的 payload 必须失败。

- [ ] **Step 3: 运行 RED 测试**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: availability 不包含 EVA-075，隐私／DTO 校验拒绝合法 Outside id。

- [ ] **Step 4: 扩展领域扫描与校验**

把 `UAMainActionAvailability` 的来源改为：

```csharp
foreach (CardState source in player.FrontLine
             .Concat(player.EnergyLine)
             .Concat(player.Outside).ToArray())
```

把 privacy scanner 的查找与合法 zone 改为相同三域；DTO mapper 的 `visibleMain` 集合加入 `viewer.Outside.Cards`。仍要求 controller/owner 是 viewer、instance 与 definition 均公开。

- [ ] **Step 5: 重跑 Step 3 并提交**

Expected: 两个 assemblies exit `0`。

```powershell
git add -- 'Assets/Script/Network/Domain/Engine/UAMainActionAvailability.cs' 'Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs' 'Assets/Script/Network/Transport/NetworkDtoMapper.cs' 'Assets/Tests/EditMode/MainActionAvailabilityTests.cs' 'Assets/Tests/EditMode/PlayerSnapshotPrivacyTests.cs' 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs'
git commit -m "feat: expose activatable sideline cards"
```

### Task 4: Sideline 金框、优先排序与 Confirm 发动

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattleUiContracts.cs:116-143`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs:698-712`
- Modify: `Assets/Script/Battle/UA/UAAuthoritativeZonePanelUI.cs`
- Modify: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs:425-490`
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs:418-486`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:4097-4130`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`

**Interfaces:**
- Produces: `UAPublicZoneCardView(string instanceId, string definitionId, bool canActivate)`。
- Produces: `UAPublicZonePanelView.GraveyardCards -> IReadOnlyList<UAPublicZoneCardView>`；原有 `GraveyardDefinitionIds` 继续作为兼容投影。
- Produces: `OpenDefinitionSelectionViewer(viewerKey, title, items, onConfirm)`。

- [ ] **Step 1: 增加 view 投影与真实 modal RED 测试**

新增测试断言本地 `GraveyardCards` 保留 instance/definition/canActivate，对手卡全部 `CanActivate == false`。构造真实 `UAAuthoritativeZonePanelUI`、Button、Modal 与 input adapter，验证：

- Apply 后 graveyard button 金色 outline enabled；
- 点击后可发动项排第一；
- 非可发动项 Button disabled；
- 选择第一项但未 Confirm 时 commands 为空；
- Confirm 后恰有一个 `ActivateMainCommand`；
- 新快照移除资格后 outline disabled 且已打开 viewer 刷新。

- [ ] **Step 2: 运行 PlayMode RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 新 contract、金框和可选择 viewer 尚不存在导致编译或断言失败。

- [ ] **Step 3: 扩展公开区域 view model**

在 `UABattleUiContracts.cs` 增加：

```csharp
public readonly struct UAPublicZoneCardView
{
    public UAPublicZoneCardView(string instanceId, string definitionId,
        bool canActivate)
    {
        InstanceId = instanceId;
        DefinitionId = definitionId;
        CanActivate = canActivate;
    }
    public string InstanceId { get; }
    public string DefinitionId { get; }
    public bool CanActivate { get; }
}
```

把 `UAPublicZonePanelView` 的主构造器改为以下签名，并让原有 string constructor 委托给它，以免破坏测试和只读调用方：

```csharp
public UAPublicZonePanelView(int deckCount, int graveyardCount,
    int removedCount, IEnumerable<UAPublicZoneCardView> graveyardCards,
    IEnumerable<string> removedDefinitionIds)
{
    DeckCount = deckCount;
    GraveyardCount = graveyardCount;
    RemovedCount = removedCount;
    GraveyardCards = new ReadOnlyCollection<UAPublicZoneCardView>(
        (graveyardCards ?? Array.Empty<UAPublicZoneCardView>()).ToArray());
    GraveyardDefinitionIds = Copy(GraveyardCards
        .Select(card => card.DefinitionId));
    RemovedDefinitionIds = Copy(removedDefinitionIds);
}

public UAPublicZonePanelView(int deckCount, int graveyardCount,
    int removedCount, IEnumerable<string> graveyardDefinitionIds,
    IEnumerable<string> removedDefinitionIds)
    : this(deckCount, graveyardCount, removedCount,
        (graveyardDefinitionIds ?? Array.Empty<string>()).Select(
            definitionId => new UAPublicZoneCardView(
                string.Empty, definitionId, false)),
        removedDefinitionIds)
{
}
```

`UABattlePresenter.ToZonePanelView` 改为同时接收允许发动的 id 集合，用 `player.Outside.Cards` 建立 view item。只有本地 panel 传入 snapshot 的 `ActivatableMainInstanceIds`，对手 panel 始终传空集合。传入本地集合前还必须通过与 `UpdateActionableOutlines` 相同的当前可交互门槛：Main Phase、本地回合、对局进行中、无 pending decision/attack/effect/trigger、非 recovery 且 input adapter enabled；否则传空集合。

- [ ] **Step 4: 增加 zone selection viewer**

在 `UACardSelectionModalUI` 增加 `OpenDefinitionSelectionViewer`，把 items 转为：

```csharp
new UAEffectCardSelectionRequest(viewerKey, title, 1, 1, true, false,
    items.Select(item => new UAEffectCardCandidate(
        item.CanActivate ? item.InstanceId : string.Empty,
        item.DefinitionId, string.Empty)),
    "Choose a card to activate", "Confirm", "Cancel")
```

调用 `OpenAuthoritative` 后设置 `CurrentViewerKey = viewerKey`。confirm callback 只在单一非空 token 时调用 `onConfirm(token)`；普通只读 graveyard 继续走 `OpenDefinitionViewer`。

完整 wrapper 签名与回调约束为：

```csharp
public void OpenDefinitionSelectionViewer(string viewerKey, string title,
    IReadOnlyList<UAPublicZoneCardView> items,
    Action<string> onConfirm)
{
    if (authoritativeRequest != null && CurrentViewerKey == null)
        return;
    var request = new UAEffectCardSelectionRequest(viewerKey, title,
        1, 1, true, false,
        (items ?? Array.Empty<UAPublicZoneCardView>()).Select(item =>
            new UAEffectCardCandidate(
                item.CanActivate ? item.InstanceId : string.Empty,
                item.DefinitionId, string.Empty)),
        "Choose a card to activate", "Confirm", "Cancel");
    OpenAuthoritative(request, tokens =>
    {
        if (tokens != null && tokens.Count == 1 &&
            !string.IsNullOrWhiteSpace(tokens[0]))
            onConfirm?.Invoke(tokens[0]);
    }, Close);
    CurrentViewerKey = viewerKey;
    SetAuthoritativeInteractionEnabled(true);
}
```

最后一行不可省略：现有 `OpenAuthoritative.RefreshState` 只更新 Confirm 状态，不会自行禁用 token 为空的只读卡。

`UAAuthoritativeZonePanelUI.OpenGraveyard` 在打开 viewer 前先检查 `modalUI.CurrentViewerKey == panelKey + ":graveyard"`；若是在刷新已经打开的同一 viewer，先调用 `CloseAuthoritative()` 再按最新资格重开。这样 selection viewer 失去资格时能切回只读 viewer，而不会被 `OpenDefinitionViewer` 的“已有 authoritative request”保护提前返回。新 wrapper 开头的 guard 则保证普通 effect selection 打开时，点击 Sideline 不能覆盖规则选择。

- [ ] **Step 5: 实现金框、排序和输入连接**

`UAAuthoritativeZonePanelUI` 增加 serialized `UAInputCommandAdapter inputAdapter` 和私有 `Outline graveyardOutline`。`Apply` 使用稳定排序：

```csharp
ordered = current.GraveyardCards
    .Select((card, index) => (card, index))
    .OrderByDescending(item => item.card.CanActivate)
    .ThenBy(item => item.index)
    .Select(item => item.card).ToArray();
```

复用 `UAActionableCardOutline` 的金色值 `new Color32(255, 196, 64, 255)`，只在 `graveyardButton.targetGraphic` 上确保一个 `Outline`，设置 `effectColor` 和 `effectDistance = new Vector2(5f, -5f)`。只有 `panelKey == "Player"` 且排序后存在 `CanActivate` 卡时启用。存在资格时调用 `OpenDefinitionSelectionViewer`；没有资格时继续调用原有 `OpenDefinitionViewer`。Confirm callback 调用 `inputAdapter.RequestActivateMain(instanceId)`。

`UABattlePresenter.BeginRecovery` 在禁用 input adapter 后用 `latestAcceptedSnapshot` 重新投影 zone panels，使上述可交互门槛立即把 Sideline `CanActivate` 清空；恢复 snapshot 路径在把 `recoveryInProgress` 设回 false、重新启用 input 后再次投影，避免恢复完成后金框停留在关闭状态。

更新 scene builder 的 `BindZonePanel` 参数并只给 Player panel 绑定现有 input adapter；Opponent panel 绑定 null。EditMode builder test 验证引用正确，且重复 build 不产生重复 `Outline`、listeners 或其他 components。

- [ ] **Step 6: 重跑 PlayMode 与 Editor builder 测试并提交**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: exit `0`。

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattleUiContracts.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Battle/UA/UAAuthoritativeZonePanelUI.cs' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs'
git commit -m "feat: activate sideline cards from selection panel"
```

### Task 5: 在候选卡下显示 Front/Energy 位置

**Files:**
- Modify: `Assets/Script/Network/Domain/Snapshots/PlayerSnapshotBuilder.cs:289-313`
- Modify: `Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs:622-670`
- Modify: `Assets/Script/Network/Presentation/UABattleUiContracts.cs:23-36`
- Modify: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs:380-425`
- Modify: `Assets/Script/Battle/UA/UACardSelectionOptionUI.cs:10-220`
- Modify: `Assets/Tests/EditMode/PlayerSnapshotPrivacyTests.cs:365-385`
- Modify: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:3800-3925`

**Interfaces:**
- `EffectSessionCandidateSnapshot.DisplayText` 对场上线角色为 `Front line`／`Energy line`，其他卡牌候选为空，Option 候选保留既有文字。
- `UAEffectCardCandidate.DisplayText` 直接传给 option UI。
- Produces: `PlayerSnapshotBuilder.BuildCandidateDisplayText(MatchState, EffectSessionState, EffectSessionCandidateView, int) -> string`，供 builder 与 privacy scanner 共用同一预期值。

- [ ] **Step 1: 增加 instance 精确位置 RED 测试**

在同一玩家 Front 与 Energy 各放一张相同 definition id 的角色，并创建 fixed-instance 卡牌选择会话。断言 owner snapshot 两个 candidate 分别为 `Front line`、`Energy line`；Hand/Outside candidate 的 DisplayText 为空；Option candidate 的原有 DisplayText 不变；DTO round trip 保留值。

- [ ] **Step 2: 增加真实 modal 标签 RED 测试**

打开含两个 `UAEffectCardCandidate` 的 authoritative modal，断言每个 option 存在名为 `ZoneLabel` 的 TMP text，分别显示精确文案，单行、raycast disabled；空文案时 label inactive。

- [ ] **Step 3: 运行 RED 测试**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

- [ ] **Step 4: 在 snapshot builder 投影区域标签**

在 `PlayerSnapshotBuilder` 增加下列 helper，并由 `BuildEffectCandidates` 与 `SnapshotPrivacyScanner` 共用；privacy scanner 比较这个 helper 的结果，不得通过“接受任意 Front/Energy 字符串”来放宽验证：

```csharp
internal static string BuildCandidateDisplayText(MatchState state,
    EffectSessionState session, EffectSessionCandidateView candidate,
    int index)
{
    if (session.ChoiceKind == EffectChoiceKind.Option ||
        session.Kind == EffectSessionKind.RaidTriggerChoice)
        return candidate.DisplayText;
    if (index < 0 || index >= session.DisplayInstanceIds.Count)
        return string.Empty;

    string instanceId = session.DisplayInstanceIds[index];
    CardState card = state.Players.SelectMany(player =>
            player.Hand.Concat(player.Deck).Concat(player.Life)
                .Concat(player.FrontLine).Concat(player.EnergyLine)
                .Concat(player.Outside).Concat(player.Removed))
        .FirstOrDefault(item => item.TopInstanceId == instanceId);
    if (card?.TopDefinition.CardType != CardType.Character)
        return string.Empty;
    return card.Zone == CardZone.FrontLine ? "Front line" :
        card.Zone == CardZone.EnergyLine ? "Energy line" : string.Empty;
}
```

对 display 未授权的候选，builder 仍输出 `null`，不能调用 helper 后泄露位置。

- [ ] **Step 5: 在 option UI 创建非遮挡标签**

把 `UACardSelectionOptionUI.InitAuthoritative` 的签名扩展为 `(UACardTemplate cardData, string definitionId, string token, string displayText, UACardSelectionModalUI manager, bool showCardBack)`。创建或复用 `ZoneLabel`：

```csharp
RectTransform rect = zoneLabel.rectTransform;
rect.anchorMin = new Vector2(0f, 0f);
rect.anchorMax = new Vector2(1f, 0f);
rect.pivot = new Vector2(0.5f, 1f);
rect.anchoredPosition = new Vector2(0f, -4f);
rect.sizeDelta = new Vector2(0f, 24f);
zoneLabel.alignment = TextAlignmentOptions.Center;
zoneLabel.enableWordWrapping = false;
zoneLabel.raycastTarget = false;
zoneLabel.text = displayText ?? string.Empty;
zoneLabel.gameObject.SetActive(!string.IsNullOrWhiteSpace(displayText));
```

`UACardSelectionModalUI.OpenAuthoritative` 传入 `candidate.DisplayText`；`OpenDefinitionViewer`、`OpenDefinitionSelectionViewer` 和 `OpenUnderCardViewer` 传空字符串。

- [ ] **Step 6: 重跑测试并提交**

Expected: 两个 assemblies exit `0`。

```powershell
git add -- 'Assets/Script/Network/Domain/Snapshots/PlayerSnapshotBuilder.cs' 'Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs' 'Assets/Script/Network/Presentation/UABattleUiContracts.cs' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Script/Battle/UA/UACardSelectionOptionUI.cs' 'Assets/Tests/EditMode/PlayerSnapshotPrivacyTests.cs' 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "feat: label selection candidates by field line"
```

### Task 6: 全量验证与清理

**Files:**
- Verify only: all modified files

- [ ] **Step 1: 运行完整相关 assemblies**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: zero failures。

- [ ] **Step 2: 运行静态审计**

```powershell
rg -n "DEBUG-eva105-position|Legacy|legacy" Assets/Script/Network/Presentation Assets/Script/Battle/UA
git diff --check
git status --short
```

Expected: 没有 debug 标记；剩余 `legacy` 只允许出现在明确的内部兼容判断／方法名，不能成为 UI 文案；`git diff --check` 无错误；字体资源仍是唯一无关改动。

- [ ] **Step 3: 运行场景构建幂等验证**

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
```

Expected: exit `0`，第二次 build 不产生额外差异或重复 listeners/components。

- [ ] **Step 4: 检查提交边界**

```powershell
git log -6 --oneline
git status --short
```

Expected: 每个功能提交只包含计划列出的文件；用户字体资源未 staged、未提交。
