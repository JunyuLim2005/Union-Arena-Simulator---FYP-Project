# 可选阶段弹出栏实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把战斗界面的单步 `Next phase` 操作改为点击后展开的横向阶段栏，让玩家用一个权威命令选择本回合合法后续阶段。

**Architecture:** 新增 `SelectPhaseCommand(targetPhase)`，由权威处理器在现有深拷贝事务内重复调用 `UAPhaseEngine.Advance`，因此跳过阶段仍执行原规则且失败不会提交部分状态。`UAPhaseSectionUI` 运行时克隆现有按钮样式建立横向阶段栏，不修改当前已有未提交布局变更的场景文件；普通阶段直接提交，End 经确认后完成本回合。

**Tech Stack:** Unity 6000.3.9f1、C#、uGUI、TextMesh Pro、NUnit、Newtonsoft.Json、项目 PowerShell 测试脚本。

## Global Constraints

- 在用户指定的当前 branch 与当前工作区执行，不创建或切换 worktree。
- 不修改或提交 `.plastic/*`、`.vscode/settings.json`、`Assets/Scenes/UA/UA Battle Zone.unity`、字体资源、`FYP.slnx` 与现有测试结果文件的用户改动。
- 阶段栏默认隐藏，只在点击 `Select Phase` 后展开。
- 当前与过去阶段禁用；只允许选择本回合合法后续阶段。
- Draw 的额外抽牌决定、效果会话、攻击结算或其他强制选择未完成时不能跳阶段。
- `MOVE`、`MAIN`、`BATTLE` 直接提交；`END` 必须确认，并表示完成本回合而非仅停在 End。
- UI 的 `BATTLE` 映射到权威枚举 `FYP.UA.MatchCore.UAPhase.Attack`。
- 一次选择只发送一个联机命令；保留现有 `AdvancePhaseCommand` 与 `RequestAdvancePhase`。
- 不新增依赖，不新增场景序列化字段，不复制阶段副作用逻辑。
- 全程使用测试先行：每项生产行为先观察对应测试按预期失败，再写最小实现。

---

### Task 1: 添加原子的目标阶段领域命令

**Files:**
- Modify: `Assets/Tests/EditMode/PhaseProgressionTests.cs:57-175`
- Modify: `Assets/Tests/EditMode/MatchCommandProcessorTests.cs`
- Modify: `Assets/Script/Network/Domain/Commands/MatchCommand.cs:8-57`
- Modify: `Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs:43-118`
- Modify: `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs:181-192,501-523`

**Interfaces:**
- Consumes: `UAPhaseEngine.Advance(MatchState, PlayerId)`、`MatchCommandProcessor` 的深拷贝后提交事务。
- Produces: `SelectPhaseCommand(UAPhase targetPhase)`、`SelectPhaseCommand.TargetPhase`、`UAPhaseEngine.AdvanceTo(MatchState, PlayerId, UAPhase)`。

- [ ] **Step 1: 写阶段跳转失败测试**

在 `PhaseProgressionTests` 增加以下测试；用测试内已有 `MoveToLine` 帮助函数建立用于 End 结算的牌：

```csharp
[TestCase(UAPhase.Main)]
[TestCase(UAPhase.Attack)]
public void SelectPhaseAdvancesFromMoveToRequestedLaterPhase(
    UAPhase target)
{
    MatchState state = EvaRedFixture.CreateStartedMatch();
    Assert.That(UAPhaseEngine.DecideExtraDraw(
        state, state.ActivePlayer, false).Accepted, Is.True);

    PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
        state, state.ActivePlayer, target);

    Assert.That(result.Accepted, Is.True);
    Assert.That(state.Phase, Is.EqualTo(target));
}

[Test]
public void SelectAttackStillRunsMainExitCleanup()
{
    MatchState state = EvaRedFixture.CreateStartedMatch();
    UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
    UAPhaseEngine.Advance(state, state.ActivePlayer);
    CardState card = MoveToLine(state.Player(0), CardType.Character,
        state.Player(0).FrontLine);
    card.Modifiers.Add(new CardModifierState(
        "test:end-main", 100, EnergyRequirement.None,
        Array.Empty<Keyword>(), EffectExpiry.EndOfMain));

    PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
        state, state.ActivePlayer, UAPhase.Attack);

    Assert.That(result.Accepted, Is.True);
    Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
    Assert.That(card.Modifiers.Any(item =>
        item.Expiry == EffectExpiry.EndOfMain), Is.False);
}

[Test]
public void SelectEndCompletesTurnAndBeginsOpponentDraw()
{
    MatchState state = EvaRedFixture.CreateStartedMatch();
    UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);

    PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
        state, new PlayerId(0), UAPhase.End);

    Assert.That(result.Accepted, Is.True);
    Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(1)));
    Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
    Assert.That(state.PendingDecision.Kind,
        Is.EqualTo(DecisionKind.ExtraDraw));
}

[Test]
public void SelectEndStopsAtMandatoryHandLimitChoice()
{
    MatchState state = EvaRedFixture.CreateStartedMatch();
    UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
    PlayerMatchState player = state.Player(0);
    while (player.Hand.Count <= 8)
    {
        CardState card = player.Deck[player.Deck.Count - 1];
        player.Deck.RemoveAt(player.Deck.Count - 1);
        card.Zone = CardZone.Hand;
        player.Hand.Add(card);
    }

    PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
        state, state.ActivePlayer, UAPhase.End);

    Assert.That(result.Accepted, Is.True);
    Assert.That(state.Phase, Is.EqualTo(UAPhase.End));
    Assert.That(state.PendingEffectSession.Kind,
        Is.EqualTo(EffectSessionKind.HandLimit));
    Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(0)));
}

[TestCase(UAPhase.Move)]
[TestCase(UAPhase.Draw)]
[TestCase(UAPhase.Start)]
[TestCase((UAPhase)999)]
public void SelectPhaseRejectsCurrentPastAndNonTurnTargets(UAPhase target)
{
    MatchState state = EvaRedFixture.CreateStartedMatch();
    UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);

    string before = CanonicalStateWriter.Write(state);
    PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
        state, state.ActivePlayer, target);

    Assert.That(result.Accepted, Is.False);
    Assert.That(result.Reason, Is.EqualTo(RejectReason.InvalidState));
    Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
}

[Test]
public void SelectPhaseRejectsWhileExtraDrawDecisionIsPending()
{
    MatchState state = EvaRedFixture.CreateStartedMatch();

    PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
        state, state.ActivePlayer, UAPhase.Main);

    Assert.That(result.Accepted, Is.False);
    Assert.That(result.Reason, Is.EqualTo(RejectReason.PendingDecision));
    Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
}
```

在 `MatchCommandProcessorTests` 增加一次 revision 与事件测试：

```csharp
[Test]
public void SelectPhaseCommandCommitsWholeJumpAsOneRevision()
{
    MatchState state = EvaRedFixture.CreateStartedMatch();
    UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
    long beforeRevision = state.Revision;

    CommandResult result = processor.Process(state, new PlayerId(0),
        new MatchCommandEnvelope(state.MatchId, "select-attack",
            state.Revision, new SelectPhaseCommand(UAPhase.Attack)));

    Assert.That(result.Accepted, Is.True);
    Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
    Assert.That(state.Revision, Is.EqualTo(beforeRevision + 1));
    Assert.That(result.Events.Single(item =>
        item.EventType == MatchEventType.PhaseAdvanced).Payload,
        Is.EqualTo("Move>Attack"));
}
```

- [ ] **Step 2: 运行 MatchCore EditMode 测试并确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: exit 非 0；编译失败明确指出 `SelectPhaseCommand` 与 `UAPhaseEngine.AdvanceTo` 尚不存在。

- [ ] **Step 3: 添加最小领域命令与推进协调器**

在 `MatchCommandType` 末尾追加 `SelectPhase`，保留所有既有枚举值；在 `AdvancePhaseCommand` 后加入：

```csharp
public sealed class SelectPhaseCommand : MatchCommand
{
    public SelectPhaseCommand(UAPhase targetPhase)
        : base(MatchCommandType.SelectPhase)
    {
        TargetPhase = targetPhase;
    }

    public UAPhase TargetPhase { get; }
}
```

先把 `Advance` 开头从 actor 到 pending attack-end 的共同验证提取为 `ValidateAdvanceRequest`，让单步与目标跳转的错误优先级一致：

```csharp
private static PhaseAdvanceResult ValidateAdvanceRequest(
    MatchState state,
    PlayerId actor)
{
    if (actor != state.ActivePlayer)
        return PhaseAdvanceResult.Reject(RejectReason.WrongPlayer);
    if (state.Outcome != MatchOutcome.InProgress)
        return PhaseAdvanceResult.Reject(RejectReason.InvalidState);
    if (state.PendingDecision != null)
        return PhaseAdvanceResult.Reject(RejectReason.PendingDecision);
    if (state.PendingEffectSession != null)
        return PhaseAdvanceResult.Reject(
            RejectReason.PendingEffectSession);
    if (state.PendingAttackEndQueue != null)
        return PhaseAdvanceResult.Reject(RejectReason.PendingDecision);
    return null;
}
```

`Advance` 与新方法都在 null 检查之后调用：

```csharp
PhaseAdvanceResult rejection = ValidateAdvanceRequest(state, actor);
if (rejection != null)
    return rejection;
```

然后在 `UAPhaseEngine` 中加入一个只协调现有 `Advance` 的方法，不复制 switch 内的阶段副作用：

```csharp
public static PhaseAdvanceResult AdvanceTo(
    MatchState state,
    PlayerId actor,
    UAPhase target)
{
    if (state == null)
        throw new ArgumentNullException(nameof(state));

    PhaseAdvanceResult rejection = ValidateAdvanceRequest(state, actor);
    if (rejection != null)
        return rejection;

    int currentOrder = ForwardOrder(state.Phase);
    int targetOrder = ForwardOrder(target);
    if (currentOrder < 0 || targetOrder <= currentOrder)
        return PhaseAdvanceResult.Reject(RejectReason.InvalidState);

    while (state.Phase != target)
    {
        PhaseAdvanceResult step = Advance(state, actor);
        if (!step.Accepted)
            return step;
        if (HasRequiredInput(state))
            return PhaseAdvanceResult.Accept();
    }

    return target == UAPhase.End
        ? Advance(state, actor)
        : PhaseAdvanceResult.Accept();
}

private static int ForwardOrder(UAPhase phase) => phase switch
{
    UAPhase.Move => 0,
    UAPhase.Main => 1,
    UAPhase.Attack => 2,
    UAPhase.End => 3,
    _ => -1
};

private static bool HasRequiredInput(MatchState state) =>
    state.PendingDecision != null ||
    state.PendingEffectSession != null ||
    state.PendingAttackEndQueue != null;
```

在 `MatchCommandProcessor.Dispatch` 紧接 `AdvancePhaseCommand` 分支后加入：

```csharp
if (command is SelectPhaseCommand selectPhase)
{
    PhaseAdvanceResult result = UAPhaseEngine.AdvanceTo(
        state, actor, selectPhase.TargetPhase);
    return DispatchResult.From(result.Accepted, result.Reason);
}
```

在 `CreateEvents` 的阶段事件分支中让两种阶段命令共用现有事件：

```csharp
if (command is AdvancePhaseCommand || command is SelectPhaseCommand)
{
    eventType = MatchEventType.PhaseAdvanced;
    payload = $"{before.Phase}>{after.Phase}";
}
```

- [ ] **Step 4: 运行 MatchCore EditMode 测试并确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: exit 0；新增目标阶段、End 交接、手牌上限、拒绝与单 revision 测试全部通过，既有单步推进测试保持通过。

- [ ] **Step 5: 检查并提交领域层**

Run:

```powershell
git diff --check -- 'Assets/Tests/EditMode/PhaseProgressionTests.cs' 'Assets/Tests/EditMode/MatchCommandProcessorTests.cs' 'Assets/Script/Network/Domain/Commands/MatchCommand.cs' 'Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs' 'Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs'
git add -- 'Assets/Tests/EditMode/PhaseProgressionTests.cs' 'Assets/Tests/EditMode/MatchCommandProcessorTests.cs' 'Assets/Script/Network/Domain/Commands/MatchCommand.cs' 'Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs' 'Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs'
git commit -m "feat: select a later match phase"
```

Expected: `git diff --check` 无输出；提交只包含上述五个文件。

---

### Task 2: 在线路协议与输入适配器中携带目标阶段

**Files:**
- Modify: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs:68-78,1293-1380`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:2510-2570`
- Modify: `Assets/Script/Network/Transport/NetworkDtos.cs:6-28,56-105`
- Modify: `Assets/Script/Network/Transport/NetworkDtoMapper.cs:143-250,272-344,360-419`
- Modify: `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs:31-45,145-156`

**Interfaces:**
- Consumes: Task 1 的 `SelectPhaseCommand` 与 `UAPhase`。
- Produces: append-only wire value `MatchCommandWireType.SelectPhase = 23`、payload 字段 `TargetPhase`、`UAInputCommandAdapter.CurrentSnapshot`、`RequestSelectPhase(UAPhase)`。

- [ ] **Step 1: 写 wire round-trip 与单命令输入测试**

在 `NetworkDtoRoundTripTests.BeginBlockSelectionUsesAppendOnlyWireValueAndRoundTrips` 后增加：

```csharp
[Test]
public void SelectPhaseUsesAppendOnlyWireValueAndPreservesTarget()
{
    Assert.That((int)MatchCommandWireType.BeginBlockSelection,
        Is.EqualTo(22));
    Assert.That((int)MatchCommandWireType.SelectPhase,
        Is.EqualTo(23));

    var original = new MatchCommandEnvelope(
        "match", "select-main", 7,
        new SelectPhaseCommand(UAPhase.Main));

    Assert.That(NetworkDtoMapper.TryDeserializeCommand(
        NetworkDtoMapper.SerializeCommand(original),
        out MatchCommandEnvelope decoded), Is.True);
    Assert.That(((SelectPhaseCommand)decoded.Command).TargetPhase,
        Is.EqualTo(UAPhase.Main));
}
```

把 `new SelectPhaseCommand(UAPhase.Attack)` 加入 `SupportedCommands()`，并在 `CommandFields` 加入：

```csharp
case SelectPhaseCommand item:
    return new[] { "targetPhase:" + item.TargetPhase };
```

在 `UABattlePresenterTests` 现有输入适配器测试旁增加：

```csharp
[Test]
public void InputAdapterSendsOneSelectPhaseCommandWithTarget()
{
    UAInputCommandAdapter adapter = Track(
        new GameObject("select-phase-adapter"))
        .AddComponent<UAInputCommandAdapter>();
    var commands = new List<MatchCommand>();
    adapter.Configure(commands.Add, 0);

    adapter.RequestSelectPhase(UAPhase.Attack);

    Assert.That(commands, Has.Count.EqualTo(1));
    Assert.That(commands[0], Is.TypeOf<SelectPhaseCommand>());
    Assert.That(((SelectPhaseCommand)commands[0]).TargetPhase,
        Is.EqualTo(UAPhase.Attack));
}
```

- [ ] **Step 2: 运行 Networking PlayMode 测试并确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: exit 非 0；失败指出 wire 枚举、payload 映射与 `RequestSelectPhase` 尚不存在。

- [ ] **Step 3: 追加 wire 类型、字段与严格校验**

在 `MatchCommandWireType` 末尾追加：

```csharp
SelectPhase = 23
```

在 `MatchCommandPayloadDto` 末尾追加，不改变既有 JSON order：

```csharp
[JsonProperty("targetPhase", Order = 16,
    NullValueHandling = NullValueHandling.Ignore)]
public int? TargetPhase;
```

在 `NetworkDtoMapper` 的三个 command switch 中分别加入：

```csharp
case SelectPhaseCommand command:
    type = MatchCommandWireType.SelectPhase;
    payload.TargetPhase = (int)command.TargetPhase;
    break;
```

```csharp
case MatchCommandWireType.SelectPhase:
    return new SelectPhaseCommand((UAPhase)payload.TargetPhase.Value);
```

```csharp
case MatchCommandWireType.SelectPhase:
    return ValidEnum<UAPhase>(payload.TargetPhase) &&
        payload.TargetPhase.Value != (int)UAPhase.Start &&
        payload.TargetPhase.Value != (int)UAPhase.Draw;
```

- [ ] **Step 4: 暴露只读快照并添加目标阶段输入方法**

在 `UAInputCommandAdapter` 添加：

```csharp
public PlayerSnapshot CurrentSnapshot => currentSnapshot;

public void RequestSelectPhase(UAPhase targetPhase) =>
    Emit(new SelectPhaseCommand(targetPhase));
```

保留现有 `RequestAdvancePhase()`，不迁移 `UAInMemoryMatchHost` 等旧调用方。

- [ ] **Step 5: 运行 Networking PlayMode 测试并确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: exit 0；新命令逐字段 round-trip、append-only wire 值与单命令输入测试通过。

- [ ] **Step 6: 检查并提交线路与输入层**

Run:

```powershell
git diff --check -- 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Network/Transport/NetworkDtos.cs' 'Assets/Script/Network/Transport/NetworkDtoMapper.cs' 'Assets/Script/Network/Presentation/UAInputCommandAdapter.cs'
git add -- 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Network/Transport/NetworkDtos.cs' 'Assets/Script/Network/Transport/NetworkDtoMapper.cs' 'Assets/Script/Network/Presentation/UAInputCommandAdapter.cs'
git commit -m "feat: transport selected match phase"
```

Expected: `git diff --check` 无输出；提交只包含上述五个文件。

---

### Task 3: 用点击展开的横向阶段栏替换单步按钮交互

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:1204-1260,9818-10082,10296-10314`
- Modify: `Assets/Script/Battle/UA/UARuleManager.cs:241-265`
- Modify: `Assets/Script/Battle/UA/UAPhaseSectionUI.cs:1-122`

**Interfaces:**
- Consumes: Task 2 的 `UAInputCommandAdapter.CurrentSnapshot` 与 `RequestSelectPhase(UAPhase)`；现有 `UAYesNoConfirmationDialog`。
- Produces: `UARuleManager.CanSelectPhase(global::UAPhase)`；`UAPhaseSectionUI` 的运行时横向菜单、普通目标直接提交与 End 确认行为。

- [ ] **Step 1: 把旧确认测试改成阶段菜单失败测试**

在 `UABattlePresenterTests` 中移除或改写只验证“每次 Next phase 都确认”的旧断言，保留生命周期安全测试。增加一个测试帮助函数，用现有私有 `SetField` 与 `Snapshot`：

```csharp
private Component CreatePhaseSection(
    UAInputCommandAdapter adapter,
    out Button selectButton)
{
    Type phaseType = Type.GetType(
        "UAPhaseSectionUI, Assembly-CSharp", true);
    GameObject root = Track(new GameObject(
        "phase-section", typeof(RectTransform)));
    selectButton = Track(new GameObject("Select Phase Button",
        typeof(RectTransform), typeof(CanvasRenderer),
        typeof(Image), typeof(Button))).GetComponent<Button>();
    selectButton.transform.SetParent(root.transform, false);
    Track(new GameObject("Label", typeof(RectTransform),
        typeof(CanvasRenderer), typeof(TextMeshProUGUI)))
        .transform.SetParent(selectButton.transform, false);
    Component section = root.AddComponent(phaseType);
    SetField(section, "nextPhaseButton", selectButton);
    phaseType.GetMethod("Start",
        BindingFlags.Instance | BindingFlags.NonPublic)
        .Invoke(section, null);
    return section;
}
```

增加核心交互测试：

```csharp
[Test]
public void PhaseButtonOpensMenuAndMainSendsWithoutConfirmation()
{
    UAInputCommandAdapter adapter = Track(new GameObject("phase-adapter"))
        .AddComponent<UAInputCommandAdapter>();
    var commands = new List<MatchCommand>();
    adapter.Configure(commands.Add, 0);
    adapter.ApplySnapshot(Snapshot(1, Player(0), Player(1), UAPhase.Move));
    Component manager = Track(new GameObject("battle-manager"))
        .AddComponent(Type.GetType("UABattleManager, Assembly-CSharp", true));
    SetField(manager, "inputCommandAdapter", adapter);
    Component section = CreatePhaseSection(adapter, out Button selectButton);

    selectButton.onClick.Invoke();
    GameObject menu = GetField<GameObject>(section, "phaseMenu");
    Assert.That(menu.activeSelf, Is.True);
    Assert.That(selectButton.GetComponentInChildren<TMP_Text>().text,
        Is.EqualTo("Select Phase"));

    Button main = menu.GetComponentsInChildren<Button>(true)
        .Single(button => button.name == "MAIN Phase Button");
    main.onClick.Invoke();

    Assert.That(commands, Has.Count.EqualTo(1));
    Assert.That(((SelectPhaseCommand)commands[0]).TargetPhase,
        Is.EqualTo(UAPhase.Main));
    Assert.That(menu.activeSelf, Is.False);
    Assert.That(GetField<UAYesNoConfirmationDialog>(section,
        "phaseConfirmationDialog"), Is.Null);
}

[Test]
public void EndRequiresConfirmationAndSendsOnlyAfterYes()
{
    UAInputCommandAdapter adapter = Track(new GameObject("end-adapter"))
        .AddComponent<UAInputCommandAdapter>();
    var commands = new List<MatchCommand>();
    adapter.Configure(commands.Add, 0);
    adapter.ApplySnapshot(Snapshot(1, Player(0), Player(1), UAPhase.Main));
    Component manager = Track(new GameObject("end-manager"))
        .AddComponent(Type.GetType("UABattleManager, Assembly-CSharp", true));
    SetField(manager, "inputCommandAdapter", adapter);
    Component section = CreatePhaseSection(adapter, out Button selectButton);

    selectButton.onClick.Invoke();
    GameObject menu = GetField<GameObject>(section, "phaseMenu");
    menu.GetComponentsInChildren<Button>(true)
        .Single(button => button.name == "END Phase Button")
        .onClick.Invoke();

    Assert.That(commands, Is.Empty);
    UAYesNoConfirmationDialog dialog =
        GetField<UAYesNoConfirmationDialog>(section,
            "phaseConfirmationDialog");
    Assert.That(dialog.gameObject.activeSelf, Is.True);
    GetField<Button>(dialog, "yesButton").onClick.Invoke();
    Assert.That(((SelectPhaseCommand)commands.Single()).TargetPhase,
        Is.EqualTo(UAPhase.End));
}

[Test]
public void PendingExtraDrawDisablesEveryLaterPhase()
{
    UAInputCommandAdapter adapter = Track(new GameObject("draw-adapter"))
        .AddComponent<UAInputCommandAdapter>();
    adapter.Configure(_ => { }, 0);
    adapter.ApplySnapshot(Snapshot(1, Player(0), Player(1), UAPhase.Draw,
        decision: new PendingDecisionSnapshot(
            DecisionKind.ExtraDraw, new PlayerId(0))));
    Component manager = Track(new GameObject("draw-manager"))
        .AddComponent(Type.GetType("UABattleManager, Assembly-CSharp", true));
    SetField(manager, "inputCommandAdapter", adapter);
    Component section = CreatePhaseSection(adapter, out Button selectButton);

    selectButton.onClick.Invoke();
    Button[] later = GetField<GameObject>(section, "phaseMenu")
        .GetComponentsInChildren<Button>(true)
        .Where(button => button.name.EndsWith("Phase Button",
            StringComparison.Ordinal)).ToArray();

    Assert.That(later.All(button => !button.interactable), Is.True);
}
```

更新现有生命周期测试：打开阶段菜单后禁用／销毁组件时，断言菜单隐藏且旧按钮不能提交；End 确认框继续验证 `ResetForLifecycle`、恢复和旧 Yes 回调失效。把场景验证中的期望文字从 `Next phase` 改为运行时 `Select Phase`。

- [ ] **Step 2: 运行 Networking PlayMode 测试并确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: exit 非 0；新增测试因没有 `phaseMenu`、按钮仍直接打开确认框且普通目标无法提交而失败。

- [ ] **Step 3: 添加本地阶段向前校验**

在 `UARuleManager` 添加最小校验入口；全局旧枚举的声明顺序已经是 Draw、Move、Main、Battle、End：

```csharp
public bool CanSelectPhase(UAPhase target) =>
    target > currentPhase && target <= UAPhase.End;
```

本地模式仍通过循环调用现有 `NextPhase()` 进入每个中间阶段；UI 在每一步调用既有 Draw／End 副作用，不在规则管理器复制它们。

- [ ] **Step 4: 在 UAPhaseSectionUI 运行时建立并控制横向菜单**

给文件添加权威枚举别名和集合命名空间：

```csharp
using System;
using System.Collections.Generic;
using MatchPhase = FYP.UA.MatchCore.UAPhase;
using MatchOutcome = FYP.UA.MatchCore.MatchOutcome;
using PlayerSnapshot = FYP.UA.MatchCore.PlayerSnapshot;
```

添加状态字段：

```csharp
private static readonly MatchPhase[] DisplayPhases =
{
    MatchPhase.Draw, MatchPhase.Move, MatchPhase.Main,
    MatchPhase.Attack, MatchPhase.End
};

private readonly Dictionary<MatchPhase, Button> phaseButtons = new();
private readonly Dictionary<MatchPhase, Color> phaseButtonColors = new();
private GameObject phaseMenu;
private MatchPhase? pendingTarget;
```

把 `Start` 的监听目标从旧确认动作改为菜单切换，并在同处更新按钮文案：

```csharp
TMP_Text label = nextPhaseButton.GetComponentInChildren<TMP_Text>(true);
if (label != null)
    label.text = "Select Phase";
nextPhaseButton.onClick.AddListener(TogglePhaseMenu);
```

`CreatePhaseMenu` 必须建立在 Canvas（无 Canvas 时使用当前 transform）下，配置 `HorizontalLayoutGroup`，再逐个克隆现有按钮以继承项目样式。克隆后清空监听器，避免复制 `TogglePhaseMenu`：

```csharp
private void CreatePhaseMenu()
{
    if (phaseMenu != null || nextPhaseButton == null)
        return;

    Canvas canvas = GetComponentInParent<Canvas>() ??
        FindFirstObjectByType<Canvas>();
    Transform host = canvas != null ? canvas.transform : transform;
    phaseMenu = new GameObject("Phase Selection Menu",
        typeof(RectTransform), typeof(HorizontalLayoutGroup));
    RectTransform menuRect = (RectTransform)phaseMenu.transform;
    menuRect.SetParent(host, false);
    var layout = phaseMenu.GetComponent<HorizontalLayoutGroup>();
    layout.spacing = 4f;
    layout.childControlWidth = false;
    layout.childControlHeight = false;

    foreach (MatchPhase phase in DisplayPhases)
    {
        Button button = Instantiate(nextPhaseButton, menuRect);
        button.name = DisplayName(phase) + " Phase Button";
        button.onClick = new Button.ButtonClickedEvent();
        MatchPhase captured = phase;
        button.onClick.AddListener(() => SelectPhase(captured));
        TMP_Text text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
            text.text = DisplayName(phase);
        phaseButtons.Add(phase, button);
        phaseButtonColors.Add(phase, button.image.color);
    }
    phaseMenu.SetActive(false);
}

private static string DisplayName(MatchPhase phase) => phase switch
{
    MatchPhase.Draw => "DRAW",
    MatchPhase.Move => "MOVE",
    MatchPhase.Main => "MAIN",
    MatchPhase.Attack => "BATTLE",
    MatchPhase.End => "END",
    _ => phase.ToString().ToUpperInvariant()
};
```

显示、定位、可用性和高亮使用以下实现。`CanSelect` 从 `UAInputCommandAdapter.CurrentSnapshot` 检查本地玩家、比赛状态、输入开关与所有 pending 状态；本地旧模式则映射到 `UARuleManager`：

```csharp
private void TogglePhaseMenu()
{
    if (!isActiveAndEnabled)
        return;
    CreatePhaseMenu();
    if (phaseMenu == null)
        return;
    if (phaseMenu.activeSelf)
    {
        HidePhaseMenu();
        return;
    }

    RefreshMenu();
    RectTransform source = (RectTransform)nextPhaseButton.transform;
    RectTransform menu = (RectTransform)phaseMenu.transform;
    menu.pivot = new Vector2(1f, 0.5f);
    menu.position = source.TransformPoint(new Vector3(
        source.rect.xMin - 8f, source.rect.center.y, 0f));
    phaseMenu.SetActive(true);
    phaseMenu.transform.SetAsLastSibling();
}

private void RefreshMenu()
{
    MatchPhase? current = CurrentMatchPhase();
    foreach (KeyValuePair<MatchPhase, Button> item in phaseButtons)
    {
        item.Value.interactable = CanSelect(item.Key);
        if (item.Value.image != null)
            item.Value.image.color = current == item.Key
                ? new Color(0.1f, 0.75f, 1f, 1f)
                : phaseButtonColors[item.Key];
    }
}

private MatchPhase? CurrentMatchPhase()
{
    UABattleManager manager = FindFirstObjectByType<UABattleManager>();
    if (manager != null && manager.IsAuthoritativePresentation)
        return manager.InputCommandAdapter.CurrentSnapshot?.Phase;
    return UARuleManager.Instance == null
        ? null
        : ToMatchPhase(UARuleManager.Instance.CurrentPhase);
}

private bool CanSelect(MatchPhase target)
{
    UABattleManager manager = FindFirstObjectByType<UABattleManager>();
    if (manager != null && manager.IsAuthoritativePresentation)
    {
        UAInputCommandAdapter adapter = manager.InputCommandAdapter;
        PlayerSnapshot snapshot = adapter.CurrentSnapshot;
        return adapter.InputEnabled && snapshot != null &&
            snapshot.Outcome == MatchOutcome.InProgress &&
            snapshot.ActivePlayer == adapter.LocalPlayer &&
            snapshot.PendingDecision == null &&
            snapshot.PendingEffectSession == null &&
            snapshot.PendingAttackEnd == null &&
            (snapshot.PendingAttack == null ||
             snapshot.AttackStep == FYP.UA.MatchCore.AttackStep.AttackEnd) &&
            ForwardOrder(snapshot.Phase) >= 0 &&
            ForwardOrder(target) > ForwardOrder(snapshot.Phase);
    }

    UARuleManager rules = UARuleManager.Instance;
    return rules != null && rules.CanSelectPhase(ToLegacyPhase(target));
}

private static int ForwardOrder(MatchPhase phase) => phase switch
{
    MatchPhase.Move => 0,
    MatchPhase.Main => 1,
    MatchPhase.Attack => 2,
    MatchPhase.End => 3,
    _ => -1
};

private static global::UAPhase ToLegacyPhase(MatchPhase phase) =>
    phase switch
    {
        MatchPhase.Draw => global::UAPhase.Draw,
        MatchPhase.Move => global::UAPhase.Move,
        MatchPhase.Main => global::UAPhase.Main,
        MatchPhase.Attack => global::UAPhase.Battle,
        MatchPhase.End => global::UAPhase.End,
        _ => throw new ArgumentOutOfRangeException(nameof(phase))
    };

private static MatchPhase ToMatchPhase(global::UAPhase phase) =>
    phase switch
    {
        global::UAPhase.Draw => MatchPhase.Draw,
        global::UAPhase.Move => MatchPhase.Move,
        global::UAPhase.Main => MatchPhase.Main,
        global::UAPhase.Battle => MatchPhase.Attack,
        global::UAPhase.End => MatchPhase.End,
        _ => throw new ArgumentOutOfRangeException(nameof(phase))
    };

private void HidePhaseMenu()
{
    if (phaseMenu != null)
        phaseMenu.SetActive(false);
}
```

核心选择与 End 确认使用以下结构：

```csharp
private void SelectPhase(MatchPhase target)
{
    if (!isActiveAndEnabled || !CanSelect(target))
        return;
    HidePhaseMenu();
    if (target == MatchPhase.End)
    {
        pendingTarget = target;
        ShowEndConfirmation();
        return;
    }
    SubmitPhase(target);
}

private void SubmitPhase(MatchPhase target)
{
    UABattleManager battleManager =
        FindFirstObjectByType<UABattleManager>();
    if (battleManager != null &&
        battleManager.IsAuthoritativePresentation)
    {
        battleManager.InputCommandAdapter.RequestSelectPhase(target);
        return;
    }
    SelectLocalPhase(ToLegacyPhase(target), battleManager);
}

private void EndConfirmed()
{
    MatchPhase? target = pendingTarget;
    pendingTarget = null;
    if (target.HasValue && isActiveAndEnabled)
        SubmitPhase(target.Value);
}
```

`ShowEndConfirmation` 复用现有 `UAYesNoConfirmationDialog`，标题使用 `Phase confirmation`，说明使用 `End the current turn?`；No 回调只清除 `pendingTarget`。operation id 使用 match id、revision、local seat 与 target，避免旧确认跨快照复用：

```csharp
string operationId = snapshot == null
    ? $"phase:local:{UARuleManager.Instance?.CurrentPhase}:End"
    : $"phase:{snapshot.MatchId}:{snapshot.Revision}:" +
      $"{adapter.LocalPlayer.Value}:End";
```

本地模式按进入顺序调用原入口与原副作用，End 再推进一次到 Draw：

```csharp
private static void SelectLocalPhase(
    global::UAPhase target,
    UABattleManager battleManager)
{
    UARuleManager rules = UARuleManager.Instance;
    if (rules == null || !rules.CanSelectPhase(target))
        return;
    do
    {
        rules.NextPhase();
        if (rules.CurrentPhase == global::UAPhase.End)
            battleManager?.RefreshAllFieldCardsAtEndPhase();
        if (rules.CurrentPhase == global::UAPhase.Draw)
            battleManager?.DrawSingleCard();
    }
    while (rules.CurrentPhase != target);

    if (target == global::UAPhase.End)
    {
        rules.NextPhase();
        battleManager?.DrawSingleCard();
    }
}
```

用以下代码关闭外部点击并清理生命周期；把既有 `OnDisable`／`OnDestroy` 的确认框逻辑保留在相应方法中：

```csharp
private void Update()
{
    if (phaseMenu == null || !phaseMenu.activeSelf ||
        !Input.GetMouseButtonDown(0))
        return;
    if (!RectTransformUtility.RectangleContainsScreenPoint(
            (RectTransform)phaseMenu.transform, Input.mousePosition) &&
        !RectTransformUtility.RectangleContainsScreenPoint(
            (RectTransform)nextPhaseButton.transform, Input.mousePosition))
        HidePhaseMenu();
}

private void OnDisable()
{
    HidePhaseMenu();
    pendingTarget = null;
    if (phaseConfirmationDialog != null)
        phaseConfirmationDialog.CollapsiblePanel?.ResetForLifecycle();
    phaseConfirmationDialog?.Hide();
}

private void DestroyPhaseMenu()
{
    if (phaseMenu == null)
        return;
    GameObject ownedMenu = phaseMenu;
    phaseMenu = null;
    phaseButtons.Clear();
    phaseButtonColors.Clear();
    if (Application.isPlaying)
        Destroy(ownedMenu);
    else
        DestroyImmediate(ownedMenu);
}
```

`OnDestroy` 从 `nextPhaseButton` 移除 `TogglePhaseMenu`，然后调用 `DestroyPhaseMenu()` 与既有 `DestroyPhaseConfirmationDialog()`。收到 `Refresh` 或权威快照变化后不缓存合法性；下次展开总是重新读取 adapter 快照。

- [ ] **Step 5: 运行 Networking PlayMode 测试并确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: exit 0；横向菜单展开、Main 直接提交、End 确认、Draw pending 禁用、生命周期清理与场景按钮文案测试全部通过。

- [ ] **Step 6: 运行场景重复构建验证**

Run:

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
```

Expected: exit 0；场景可连续构建两次，运行时阶段栏不要求新增序列化引用，也不覆盖用户现有 `UA Battle Zone.unity` 布局改动。

- [ ] **Step 7: 检查并提交 UI**

Run:

```powershell
git diff --check -- 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Battle/UA/UARuleManager.cs' 'Assets/Script/Battle/UA/UAPhaseSectionUI.cs'
git add -- 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Script/Battle/UA/UARuleManager.cs' 'Assets/Script/Battle/UA/UAPhaseSectionUI.cs'
git commit -m "feat: choose battle phase from popup menu"
```

Expected: `git diff --check` 无输出；提交只包含上述三个文件，场景文件仍保持用户原有未暂存状态。

---

### Task 4: 完整回归与交付检查

**Files:**
- Verify only: all files changed in Tasks 1-3

**Interfaces:**
- Consumes: Tasks 1-3 的完整目标阶段路径。
- Produces: 可重复的验证证据；本任务不新增生产接口。

- [ ] **Step 1: 运行完整 EditMode 回归**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: exit 0，0 项失败；既有单步阶段、卡牌效果、回合交接与 invariant 测试全部通过。

- [ ] **Step 2: 运行完整 Networking PlayMode 回归**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: exit 0，0 项失败；wire、协调器、展示层与生命周期测试全部通过。

- [ ] **Step 3: 验证提交范围与工作区保护**

Run:

```powershell
git diff --check HEAD~3..HEAD
git show --stat --oneline HEAD~3..HEAD
git status --short
```

Expected: 三个功能提交只包含计划列出的代码与测试；`Assets/Scenes/UA/UA Battle Zone.unity` 等用户原有修改仍在工作区、未被提交或覆盖；无新增未跟踪运行时资产。

- [ ] **Step 4: 手动验收交互**

在 Unity 中打开现有 UA Battle Zone 并验证：

1. 默认只显示 `Select Phase`，横向栏不常驻。
2. 点击后显示 `DRAW / MOVE / MAIN / BATTLE / END`。
3. 完成额外抽牌选择后，从 Move 状态点 `MAIN`，只点击一次即进入 Main。
4. 从 Main 点 `BATTLE` 直接进入 Attack，不出现确认框。
5. 点 `END` 时出现确认；No 不提交，Yes 完成本回合或停在必要的手牌上限选择。
6. 对手回合、待处理决定、效果与攻击结算期间不能选择后续阶段。
7. 点击菜单外、禁用界面、恢复连接或开始新比赛后，旧菜单与旧确认回调均失效。

Expected: 七项全部符合规格，控制台无异常或缺失引用。
