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

