# 返回卡组顶／底动画 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在不改变权威卡牌结算的前提下，为所有可见来源增加“先排列，再按卡组顶优先、卡组底随后”的返回动画。

**Architecture:** 权威端用不含卡牌身份的 ordinal 事件说明来源位置、目标顶／底与最终顺序；客户端 Planner 将事件与旧快照及仍打开的选择 Panel 对应为视觉代理，再交给现有 `UACombatAnimationController` 串行播放。`UABattlePresenter` 在动画结束前保留来源视觉、冻结布局并延后 Panel 与输入；Recovery 只显示最终状态。

**Tech Stack:** Unity 6、C#、UGUI、Unity Test Framework、现有 `FYP.UA.MatchCore` 与 `FYP.UA.Networking` 程序集。

## Global Constraints

- 所有设计与交付报告使用中文；现有英文游戏内 UI 文案保持既有风格。
- 不修改卡牌效果、目标合法性、顶／底结算顺序或任何战斗规则。
- 不引入第三方动画库、Timeline 资源或第二套动画队列。
- 对手不可见卡只能显示卡背；事件不得包含实例 ID、Definition ID 或候选 token。
- 多张卡先排列；混合目标必须完整播放顶部组，再播放底部组。
- 顶部组逆序入牌，底部组正序入牌。
- 动画期间冻结来源布局并延后依赖 Panel、输入和后续演出。
- Recovery、比赛切换与组件关闭不补播旧动画，并恢复隐藏视觉和输入。
- 保留 `.superpowers/sdd/**`、既有 `.superpowers/**` scratch、根测试 XML、`Assets/AddressableAssetsData/link.xml*`、`D:\FYP\Cards` 与 `D:\FYP\FYP.zip`。
- `Win + Shift + S` 导致 Windows Player D3D12 退出的问题不属于本计划；功能完成时必须提醒用户。

## 文件结构

- 新建 `Assets/Script/Network/Domain/Commands/UAReturnToDeckEvent.cs`：安全事件条目和严格 payload codec。
- 修改 `CommandResult.cs`、`MatchCommandProcessor.cs`、`UANetworkCoordinator.cs`：生成并传输返回事件。
- 修改 `UABattleUiContracts.cs`、`UACardSelectionModalUI.cs`、`UACardSelectionOptionUI.cs`、`UAEffectSessionPresenter.cs`：在 Panel 关闭前提供候选卡视觉。
- 新建 `UAReturnToDeckAnimationPlanner.cs`：把事件、旧快照和 Panel 视觉映射成动画 Cue。
- 修改 `UACombatAnimationController.cs`：播放排列、翻背、顶部弧线、底部插入和 fallback。
- 修改 `UABattlePresenter.cs`：准备序列、冻结来源、延后 Panel／输入并处理 Recovery。
- 扩充现有 MatchCore EditMode 与 Networking PlayMode 测试，不新建重复 fixture 系统。

---

### Task 1: 权威且不泄露身份的返回卡组事件

**Files:**
- Create: `Assets/Script/Network/Domain/Commands/UAReturnToDeckEvent.cs`
- Create: `Assets/Script/Network/Domain/Commands/UAReturnToDeckEvent.cs.meta`
- Modify: `Assets/Script/Network/Domain/Commands/CommandResult.cs`
- Modify: `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`
- Modify: `Assets/Script/Network/Transport/UANetworkCoordinator.cs`
- Test: `Assets/Tests/EditMode/MatchCommandProcessorTests.cs`
- Test: `Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs`
- Test: `Assets/Tests/PlayMode/UANetworkCoordinatorTests.cs`
- Test: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`

**Interfaces:**
- Produces: `MatchEventType.CardsReturnedToDeck`。
- Produces: `UAReturnToDeckEventCodec.TryDecode(string, out IReadOnlyList<UAReturnToDeckEventItem>)`。
- 每项只含 `OwnerSeat`、`SourceKind`、`SourceIndex`、`Destination`、`FinalOrder`。

- [ ] **Step 1: 写 codec 与命令事件失败测试**

```csharp
[Test]
public void OrderedTopDeckChoiceEmitsIdentityFreeReturnEvent()
{
    MatchState state = CreateReadyState();
    EffectSessionState order = OpenTopDeckOrder(state, "top", 3);
    CommandResult result = Process(state, "order-top",
        new OrderCardsCommand(order.Id,
            order.CandidateTokens.Reverse().ToArray()));

    MatchEvent animation = result.Events.Single(item =>
        item.EventType == MatchEventType.CardsReturnedToDeck);
    Assert.That(UAReturnToDeckEventCodec.TryDecode(animation.Payload,
        out IReadOnlyList<UAReturnToDeckEventItem> items), Is.True);
    Assert.That(items.Select(item => item.Destination),
        Is.All.EqualTo(UAReturnToDeckDestination.Top));
    Assert.That(items.Select(item => item.FinalOrder),
        Is.EqualTo(new[] { 0, 1, 2 }));
    Assert.That(order.CandidateTokens.All(token =>
        !animation.Payload.Contains(token, StringComparison.Ordinal)), Is.True);
}

[TestCase("owner=0;items=Hand:-1:Top:0")]
[TestCase("owner=0;items=Hand:0:Top:0,Hand:0:Bottom:0")]
public void ReturnEventCodecRejectsMalformedPayload(string payload)
{
    Assert.That(UAReturnToDeckEventCodec.TryDecode(payload, out _), Is.False);
}
```

- [ ] **Step 2: 运行 EditMode，确认因类型不存在而红灯**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

预期：新测试编译失败，错误指向 `CardsReturnedToDeck` 与 codec。

- [ ] **Step 3: 实现最小事件类型与 codec**

```csharp
public enum UAReturnToDeckSourceKind
{
    Hand, FrontLine, EnergyLine, Outside, Removed, EffectSelection
}
public enum UAReturnToDeckDestination { Top, Bottom }

public readonly struct UAReturnToDeckEventItem
{
    public UAReturnToDeckEventItem(int ownerSeat,
        UAReturnToDeckSourceKind sourceKind, int sourceIndex,
        UAReturnToDeckDestination destination, int finalOrder)
    {
        if (ownerSeat < 0 || sourceIndex < 0 || finalOrder < 0)
            throw new ArgumentOutOfRangeException();
        OwnerSeat = ownerSeat;
        SourceKind = sourceKind;
        SourceIndex = sourceIndex;
        Destination = destination;
        FinalOrder = finalOrder;
    }
    public int OwnerSeat { get; }
    public UAReturnToDeckSourceKind SourceKind { get; }
    public int SourceIndex { get; }
    public UAReturnToDeckDestination Destination { get; }
    public int FinalOrder { get; }
}
```

`Encode` 使用 `InvariantCulture` 和稳定排序；`TryDecode` 只接受固定 `owner/items` 语法、已定义 enum、非负整数、唯一来源与每个目标内唯一 `FinalOrder`。

- [ ] **Step 4: 从命令前后权威状态生成事件**

在 `CreateEvents` 末尾、`MatchEnded` 之前加入：

```csharp
IReadOnlyList<UAReturnToDeckEventItem> returned =
    BuildReturnToDeckItems(before, after, command);
if (returned.Count > 0)
    events.Add(new MatchEvent(after.Revision, events.Count,
        MatchEventType.CardsReturnedToDeck,
        UAReturnToDeckEventCodec.Encode(returned)));
```

`BuildReturnToDeckItems` 实现两条路径：

- `OrderCardsCommand`：从 `before.PendingEffectSession` 解析候选 ordinal；仅处理 step id `top`／`bottom`，命令顺序成为 `FinalOrder`。
- 可见区进入卡组：比较命令前的 Hand／FrontLine／EnergyLine／Outside／Removed 与命令后 Deck；只为牌堆连续前缀或连续后缀生成事件，内部插入忽略。

payload 只写 ordinal。混合目标按 `Top`、`Bottom`、`FinalOrder` 排序。

- [ ] **Step 5: 验证安全传输与 DTO round-trip**

`UANetworkCoordinator.SafePayload` 对 `CardsReturnedToDeck` 原样返回。新增断言：

```csharp
Assert.That(decoded.Payload,
    Is.EqualTo("owner=0;items=FrontLine:1:Top:0,Hand:0:Bottom:0"));
Assert.That(decoded.Payload, Does.Not.Contain("instance:"));
```

运行 EditMode 与 `FYP.UA.Networking.Tests`，预期全部通过。

- [ ] **Step 6: 提交**

```powershell
git add -- 'Assets/Script/Network/Domain/Commands/UAReturnToDeckEvent.cs' 'Assets/Script/Network/Domain/Commands/UAReturnToDeckEvent.cs.meta' 'Assets/Script/Network/Domain/Commands/CommandResult.cs' 'Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs' 'Assets/Script/Network/Transport/UANetworkCoordinator.cs' 'Assets/Tests/EditMode/MatchCommandProcessorTests.cs' 'Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs' 'Assets/Tests/PlayMode/UANetworkCoordinatorTests.cs' 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs'
git commit -m "feat: describe return-to-deck presentation events"
```

---

### Task 2: 在选择 Panel 关闭前捕获排列卡牌视觉

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattleUiContracts.cs`
- Modify: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`
- Modify: `Assets/Script/Battle/UA/UACardSelectionOptionUI.cs`
- Modify: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Produces: 可选接口 `IUAEffectCardSelectionAnimationSource.TryGetCandidateVisual(...)`。
- Produces: `UAEffectSessionPresenter.CaptureReturnToDeckSelectionVisuals()`。
- Consumes: Task 1 的 `EffectSelection` ordinal。

- [ ] **Step 1: 写确认后、下一快照前仍能捕获视觉的失败测试**

```csharp
[UnityTest]
public IEnumerator OrderedSelectionKeepsVisualsUntilNextSnapshot()
{
    PresenterFixture f = CreatePresenterFixture();
    f.EffectPresenter.ApplySnapshot(f.BottomOrderSession(), new PlayerId(0));
    f.CardSelection.ConfirmTokens("token-b", "token-a");
    IReadOnlyList<UAReturnToDeckSelectionVisual> captured =
        f.EffectPresenter.CaptureReturnToDeckSelectionVisuals();
    Assert.That(captured.Select(item => item.CandidateIndex),
        Is.EqualTo(new[] { 0, 1 }));
    Assert.That(captured.All(item => item.Visual != null), Is.True);
    yield return null;
}
```

- [ ] **Step 2: 运行 PlayMode 并确认新接口不存在**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

- [ ] **Step 3: 实现最小只读 seam**

```csharp
public interface IUAEffectCardSelectionAnimationSource
{
    bool TryGetCandidateVisual(string token, out GameObject visual);
    Transform AnimationRoot { get; }
}

internal readonly struct UAReturnToDeckSelectionVisual
{
    internal int CandidateIndex { get; }
    internal string PresentationKey { get; }
    internal GameObject Visual { get; }
}
```

`UACardSelectionModalUI` 以 authoritative token 查找 `optionUIs`，并把 `cardGridContent` 作为 `AnimationRoot`；`UACardSelectionOptionUI` 只读暴露自身 GameObject。`UAEffectSessionPresenter` 按 `currentSession.Candidates` ordinal 返回 `return-selection:{sessionId}:{index}` 键。确认只禁用交互，仍由新快照关闭 Panel。

- [ ] **Step 4: 运行选择、Cancel、Raid wizard 回归并提交**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattleUiContracts.cs' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Script/Battle/UA/UACardSelectionOptionUI.cs' 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "feat: expose ordered selection animation sources"
```

---

### Task 3: Planner 与顶／底顺序模型

**Files:**
- Create: `Assets/Script/Network/Presentation/UAReturnToDeckAnimationPlanner.cs`
- Create: `Assets/Script/Network/Presentation/UAReturnToDeckAnimationPlanner.cs.meta`
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- Test: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: Tasks 1–2 的事件与 Panel 视觉。
- Produces: `UAReturnToDeckAnimationPlanner.Build(...)`。
- Produces: 单一 `ReturnToDeck` Cue 及 `ReturnToDeckItems`。

- [ ] **Step 1: 写 Planner 红灯测试**

```csharp
[Test]
public void ReturnPlannerGroupsTopBeforeBottomWithoutLeakingHiddenHand()
{
    PlayerSnapshot before = ReturnSnapshot(10,
        hand: ReturnZone(HiddenCard("back-a", 0)),
        front: ReturnZone(Card("front-b", CardZone.FrontLine, 0)));
    PlayerSnapshot after = ReturnSnapshot(11, deckCount: 52);
    UACombatAnimationCue cue = UAReturnToDeckAnimationPlanner.Build(
        before, after, new PlayerId(1), MixedHints(),
        Array.Empty<UAReturnToDeckSelectionVisual>()).Single();
    Assert.That(cue.ReturnToDeckItems.Select(item => item.Destination),
        Is.EqualTo(new[]
        {
            UAReturnToDeckDestination.Top,
            UAReturnToDeckDestination.Bottom
        }));
    Assert.That(cue.ReturnToDeckItems.Last().SourceKey,
        Is.EqualTo("back:back-a"));
}
```

另测所有来源、EffectSelection、Raid 键、旧 revision、Recovery、越界 ordinal、重复来源和重复目标顺序。

- [ ] **Step 2: 运行 PlayMode 并确认 Planner／Cue 字段不存在**

- [ ] **Step 3: 定义单一 Cue 条目**

```csharp
internal sealed class UAReturnToDeckAnimationItem
{
    internal string SourceKey { get; }
    internal UAReturnToDeckSourceKind SourceKind { get; }
    internal UAReturnToDeckDestination Destination { get; }
    internal int FinalOrder { get; }
}
```

向 `UACombatAnimationCueType` 末尾追加 `ReturnToDeck`。一个结算只产生一个 Cue，`SourceKeys` 包含全部卡键与 `deck-back:{ownerSeat}`。

- [ ] **Step 4: 实现 Planner**

```csharp
internal static IReadOnlyList<UACombatAnimationCue> Build(
    PlayerSnapshot previous,
    PlayerSnapshot current,
    PlayerId viewer,
    IReadOnlyList<UAReturnToDeckEventItem> hints,
    IReadOnlyList<UAReturnToDeckSelectionVisual> selectionVisuals)
```

按旧快照 ordinal 解析五个区域；EffectSelection 按候选 ordinal 解析 Task 2 的键。任一越界、重复、match 不同或 revision 不递增时拒绝整组。Cue 中先存 Top 后存 Bottom，各组按 `FinalOrder` 升序；控制器负责实际顶部逆序入牌。

- [ ] **Step 5: 运行 Planner 测试并提交**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAReturnToDeckAnimationPlanner.cs' 'Assets/Script/Network/Presentation/UAReturnToDeckAnimationPlanner.cs.meta' 'Assets/Script/Network/Presentation/UACombatAnimationController.cs' 'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git commit -m "feat: plan ordered return-to-deck animations"
```

---

### Task 4: 排列、翻背及顶／底飞行动画

**Files:**
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- Test: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: Task 3 的单一 `ReturnToDeck` Cue。
- Produces: `ConfigureReturnToDeckAnchors(...)` 与 `PlayReturnToDeck(...)`。
- Preserves: 现有 `Prepare`、`Enqueue`、`CancelAll` 生命周期。

- [ ] **Step 1: 写控制器红灯测试**

```csharp
[UnityTest]
public IEnumerator MixedReturnArrangesAllThenCompletesTopBeforeBottom()
{
    var f = new ReturnControllerFixture();
    UACombatPreparedSequence sequence = f.Controller.Prepare(
        new[] { f.MixedCue() }, f.ResolveVisual);
    f.Controller.Enqueue(sequence);
    yield return new WaitForSecondsRealtime(0.72f);
    Assert.That(sequence.Cues.Single().Proxies.Where(f.IsCardProxy).All(
        proxy => f.IsInsideArrangementBand(proxy.Rect.anchoredPosition)), Is.True);
    yield return f.WaitUntilTopCardsComplete();
    Assert.That(f.BottomProxy.Rect.gameObject.activeSelf, Is.True);
    yield return f.WaitUntilComplete();
    Assert.That(f.Controller.LiveProxyCount, Is.Zero);
}
```

另测顶部逆序、底部正序、底部牌堆抬起、飞行前翻背、Raid 整叠、异步卡图、缺源卡背 fallback、重复取消与代理清理。

- [ ] **Step 2: 运行 PlayMode，确认播放 switch 尚未处理 ReturnToDeck**

- [ ] **Step 3: 配置区域与卡组锚点**

```csharp
internal void ConfigureReturnToDeckAnchors(
    Transform localDeck, Transform remoteDeck,
    Transform localHand, Transform remoteHand,
    Transform localFront, Transform remoteFront,
    Transform localEnergy, Transform remoteEnergy,
    Transform localOutside, Transform remoteOutside,
    Transform localRemoved, Transform remoteRemoved,
    Transform effectSelectionRoot)
```

只复用场景现有 Transform。普通卡用 `CreateProxy`，Raid 用 `CreateStackProxy`；EffectSelection 缺源时使用 `effectSelectionRoot`，其余缺失来源使用对应区域锚点，并以 deck-back Sprite 生成非交互 fallback。排列前逐个调用现有 `WaitAndSyncPublicArt`，等待结束仍无公开卡图时保留卡背。

- [ ] **Step 4: 实现固定播放顺序**

```csharp
yield return ArrangeReturnCards(prepared);
foreach (UAReturnToDeckAnimationItem item in prepared.Cue.ReturnToDeckItems
    .Where(item => item.Destination == UAReturnToDeckDestination.Top)
    .OrderByDescending(item => item.FinalOrder))
    yield return FlipAndReturn(item, top: true);
foreach (UAReturnToDeckAnimationItem item in prepared.Cue.ReturnToDeckItems
    .Where(item => item.Destination == UAReturnToDeckDestination.Bottom)
    .OrderBy(item => item.FinalOrder))
    yield return FlipAndReturn(item, top: false);
```

排列使用中央等距槽位；卡多时压缩间距但不改顺序。顶部沿上弧线；底部整组开始时抬起牌堆、逐张从下方插入、结束后落回。使用现有 realtime 动画 helper。

- [ ] **Step 5: 跑完整动画测试并提交**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
git add -- 'Assets/Script/Network/Presentation/UACombatAnimationController.cs' 'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git commit -m "feat: animate ordered cards returning to deck"
```

---

### Task 5: Presenter 串行协调、Recovery 与最终验证

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Test: `Assets/Tests/EditMode/PlayerSnapshotPrivacyTests.cs`
- Create: `Logs/ReturnToDeckAnimationFinal/final-current-head-report.md`（不提交）

**Interfaces:**
- Consumes: Tasks 1–4 的事件、视觉、Planner 和控制器。
- Produces: `deferredReturnToDeckSequence` 完成／取消／Recovery 生命周期。

- [ ] **Step 1: 写布局冻结与 Panel 延后的红灯测试**

```csharp
[UnityTest]
public IEnumerator ReturnAnimationFreezesSourcesAndDefersNextPanel()
{
    PresenterFixture f = CreatePresenterFixture();
    f.Presenter.ApplyRecoverySnapshot(f.BeforeReturnSnapshot());
    Vector3 untouched = f.UnmovedFrontCard.transform.position;
    f.Presenter.ApplyEvents(new[] { f.MixedReturnEvent() });
    f.Presenter.ApplySnapshot(f.AfterReturnWithPendingEffect());
    Assert.That(f.EffectRoot.activeSelf, Is.False);
    yield return new WaitForSecondsRealtime(0.8f);
    Assert.That(f.UnmovedFrontCard.transform.position, Is.EqualTo(untouched));
    yield return f.WaitForAnimation();
    Assert.That(f.EffectRoot.activeSelf, Is.True);
}
```

另测 Panel 视觉先 clone 后关闭、每张卡结束不提前开 Panel、新 revision、OnDisable、新比赛、Recovery、缺失 controller 和完成后补位。

- [ ] **Step 2: 在 ApplyEvents 缓存严格 revision 提示**

```csharp
private readonly Dictionary<long, IReadOnlyList<UAReturnToDeckEventItem>>
    returnToDeckEvents = new();
private UACombatPreparedSequence deferredReturnToDeckSequence;
```

codec 失败只 warning 并忽略；`ResetForNewMatch`、`BeginRecovery` 和消费完成后清除缓存。

- [ ] **Step 3: 在 Panel 关闭和来源回收前 Prepare**

在 `ApplySnapshot` 中依次：读取同 revision 事件；捕获选择视觉；调用 Planner；配置锚点并 Prepare；登记来源 ownership；把返回序列纳入 `deferAnyPanel`；按既有统一队列顺序 Enqueue。不得改变攻击、阻挡、伤害、抽卡、登场和退场的相对顺序。

- [ ] **Step 4: 实现幂等完成与取消**

```csharp
private void CompleteDeferredReturnToDeck(UACombatPreparedSequence sequence)
{
    if (sequence == null || deferredReturnToDeckSequence != sequence)
        return;
    deferredReturnToDeckSequence = null;
    foreach (CanvasGroup group in returnToDeckVisualOwners.Where(pair =>
                 pair.Value == sequence).Select(pair => pair.Key).ToArray())
        ReleaseReturnToDeckVisual(sequence, group);
    RefreshPresentation();
    PresentLatestPanelsAfterAnimations();
}
private void CancelDeferredReturnToDeck(UACombatPreparedSequence sequence)
{
    if (sequence != null && deferredReturnToDeckSequence == sequence &&
        !isActiveAndEnabled)
        restoreAnimationPanelsOnEnable = true;
    CompleteDeferredReturnToDeck(sequence);
}
private void ClearDeferredReturnToDeck()
{
    UACombatPreparedSequence sequence = deferredReturnToDeckSequence;
    deferredReturnToDeckSequence = null;
    foreach (KeyValuePair<CanvasGroup, UACombatPreparedSequence> pair in
             returnToDeckVisualOwners.ToArray())
        ReleaseReturnToDeckVisual(pair.Value, pair.Key);
    returnToDeckEvents.Clear();
    if (sequence != null)
        RefreshPresentation();
}
```

只有所有 deferred animation 字段均为空时才能恢复 Panel 和输入。

- [ ] **Step 5: 增加隐私回归并提交 Presenter**

隐私测试必须断言远端 payload 不包含隐藏实例、Definition ID 或 token，并能解码为 Hand ordinal。随后提交：

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Tests/EditMode/PlayerSnapshotPrivacyTests.cs'
git commit -m "feat: sequence return-to-deck presentation"
```

- [ ] **Step 6: 运行最终自动验证**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
```

预期：全部 0 failed；场景第二次构建无漂移；无非预期 `Missing visual for ReturnToDeck` warning。

- [ ] **Step 7: Windows 构建与最终报告**

使用 Unity 6000.3.9f1 输出到独立 staging，不覆盖 `D:\FYP`：

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -quit -projectPath 'C:\Users\Inori\Unity\FYP' -buildWindows64Player 'C:\Users\Inori\Unity\FYP\BuildStaging\ReturnToDeck\FYP.exe' -logFile 'C:\Users\Inori\Unity\FYP\Logs\ReturnToDeckAnimationFinal\WindowsBuild.log'
```

预期：进程退出码 0，日志包含成功构建且无 error。报告记录 HEAD、测试通过数量、构建结果、手动观感待验证项，以及持续提醒：`Win + Shift + S` 的 D3D12 Player 退出问题仍待处理，后续预定为 D3D11、1600×900 窗口化并允许缩放。

- [ ] **Step 8: 审查 diff 与工作区保护**

```powershell
git diff --check HEAD~4..HEAD
git status --short
git diff --stat HEAD~4..HEAD
```

确认只包含本计划源码、测试和 `.meta`；不得暂存、恢复或删除 Global Constraints 指定的用户文件。若验证发现问题，先增加最小失败测试，再以独立修复提交处理；无修复时不创建空提交。

## 完成定义

- 同一结算可表达不同卡分别回顶／底，payload 不含身份资料。
- 所有卡先排列；顶部组完整执行后才开始底部组。
- 顶部逆序、底部正序，最终视觉顺序与权威状态一致。
- 所有指定来源、选择 Panel、Raid 整叠与缺源 fallback 均可演出。
- 动画期间其他卡不移位，Panel 和输入不提前出现。
- 取消、Recovery、新比赛与新 revision 不留代理、不锁输入、不重播历史动画。
- EditMode、Networking PlayMode、场景双构建和 Windows Player 构建全部通过。
