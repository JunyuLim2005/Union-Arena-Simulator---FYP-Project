# 逐张生命卡结算实现计划

> **供代理执行：** 必须使用 `superpowers:subagent-driven-development`（推荐）或 `superpowers:executing-plans`，逐项执行本计划。步骤使用复选框（`- [ ]`）跟踪。

**目标：** 生命伤害动画结束后，让防守方从公开生命区自由选择并逐张处理生命卡；无 Trigger 卡须 Confirm 后进入 Sideline，Trigger 卡可 Confirm 发动或 Cancel 仅跳过当前卡。

**架构：** 保留 `TriggerCheckState` 作为整批生命伤害的权威状态，复用声明式 `EffectSession` 表达三个系统步骤：选择下一张卡、确认无 Trigger 卡进入 Sideline、确认是否发动 Trigger。当前卡由确认 session 的 `SourceInstanceId` 和现有 `CurrentTriggerInstanceId` 保存；每处理一张便重新从 `RevealedLife` 生成选择 session，公开生命区为空时才执行胜负检查并结束攻击。现有命令、DTO、快照字段和具体 Trigger 解析器继续复用，不新增平行协议。

**技术栈：** Unity 6、C#、UGUI、TextMesh Pro、Unity Test Framework、现有 MatchCore/Networking/Presentation assemblies。

## 全局约束

- 不改变“攻击选择 → 防守方决定阻挡 → 伤害 → Attack 动画 → LifeDamage 动画”的既有逻辑顺序。
- 首个生命卡选择 Panel 必须等约 3 秒攻击与生命伤害动画完成后才显示；后续逐张处理不重播攻击动画。
- 初始选择必须包含公开生命区内全部尚未处理的卡，一次必须且只能选择一张，不提供整批 Cancel。
- 无 Trigger 卡确认 session 只有 Confirm；确认前卡仍留在公开生命区，确认后只移动当前卡到 Sideline。
- Trigger 卡确认 session 提供 Confirm 与 Cancel；Cancel 只放弃当前卡的 Trigger 并将当前卡送入 Sideline。
- Trigger Confirm 后继续复用现有 Get、Draw、Final、Active、Color、Special、Raid 与 EVA 专属 Trigger 解析器。
- 全部公开生命卡处理完后才进行生命归零胜负检查并结束攻击。
- 非防守方、过期 session、重复命令和已离开公开生命区的卡必须被拒绝，拒绝时不得移动任何卡。
- 断线重连必须恢复当前权威 session、当前卡与剩余公开生命卡，不得自动送入 Sideline。
- 不新增网络命令或 DTO 字段；复用 `ChooseCardsCommand`、`ChooseOptionCommand`、`CancelOptionalChoiceCommand` 与既有 session 序列化。
- 不暂存或覆盖 `.superpowers/sdd/progress.md`、`Assets/AddressableAssetsData/link.xml`、`Assets/AddressableAssetsData/link.xml.meta`。

## 文件结构与责任

- `Assets/Script/Network/Domain/Engine/UATriggerEngine.cs`：定义三个系统规则 ID，创建逐张选择/确认 session，处理完成或取消结果，并在每张处理后继续剩余卡。
- `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`：为三个新规则提供玩家可读标题、说明、按钮文案与状态文字；继续通过既有卡牌/选项 Panel 发命令。
- `Assets/Script/Network/Presentation/UABattlePresenter.cs`：把新的首个生命卡选择 session 识别为需要等待伤害动画的 Panel。
- `Assets/Tests/EditMode/AttackResolutionTests.cs`：覆盖权威逐张状态机、混合顺序、确认/取消、错误命令与胜负时点。
- `Assets/Tests/EditMode/EffectSessionTests.cs`：覆盖新规则的 Panel 文案与 optional 行为。
- `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`：覆盖选择/确认 session 的 DTO 往返和当前卡恢复。
- `Assets/Tests/PlayMode/UAReconnectTests.cs`：覆盖断线后仍停留在同一张卡及同一确认步骤。
- `Assets/Tests/PlayMode/UACombatAnimationTests.cs`：覆盖新选择规则仍在动画后才公开卡牌和 Panel。

---

### Task 1（任务 1）：将全部公开生命卡纳入权威单卡选择

**文件：**
- 修改：`Assets/Script/Network/Domain/Engine/UATriggerEngine.cs:8-104`
- 测试：`Assets/Tests/EditMode/AttackResolutionTests.cs:1200-1740`

**接口：**
- 产生：`internal const string LifeCardChoiceRuleId = "system.life-card.choose"`。
- 产生：`internal const string LifeCardSidelineRuleId = "system.life-card.confirm-sideline"`。
- 产生：`internal const string LifeTriggerActivationRuleId = "system.life-trigger.confirm-activation"`。
- 修改：`BeginTriggerCheck(MatchState state)`；只要 `RevealedLife` 非空就打开强制单选声明式 session。
- 复用：`EffectChoiceStepDefinition.ChooseCards("card", 1, 1, false, EffectCandidateQuery.OwnerZone(CardZone.RevealedLife))`。

- [ ] **步骤 1：写下无 Trigger 与混合卡的失败测试**

在 `AttackResolutionTests` 新增两个测试。第一个测试在生命伤害后断言卡仍公开，第二个测试断言候选同时包含 Trigger 与无 Trigger 卡：

```csharp
[Test]
public void NoTriggerLifeWaitsForDefenderCardChoice()
{
    MatchState state = CreateAttackMatch();
    CardState attacker = AddFrontCharacter(
        state, 0, "per-card-attacker", 3000, directDamage: 2);
    ReplaceLifeWithNoTriggers(state, 1, 2);
    Process(state, new PlayerId(0), "declare",
        new DeclareAttackCommand(attacker.TopInstanceId));
    EffectSessionState damage = state.PendingEffectSession;

    CommandResult result = Process(state, new PlayerId(0), "reveal",
        new SelectLifeCardsCommand(damage.Id,
            damage.CandidateTokens.Take(2).ToArray()));

    Assert.That(result.Accepted, Is.True);
    Assert.That(state.AttackStep, Is.EqualTo(AttackStep.TriggerCheck));
    Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(2));
    Assert.That(state.PendingEffectSession.RuleId,
        Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
    Assert.That(state.PendingEffectSession.MinimumSelections, Is.EqualTo(1));
    Assert.That(state.PendingEffectSession.MaximumSelections, Is.EqualTo(1));
    Assert.That(state.PendingEffectSession.IsOptional, Is.False);
    Assert.That(state.PendingEffectSession.CandidateInstanceIds,
        Is.EquivalentTo(state.Player(1).RevealedLife.Select(card =>
            card.TopInstanceId)));
}

[Test]
public void MixedLifeChoiceIncludesTriggerAndNoTriggerCards()
{
    MatchState state = CreateAttackMatch();
    CardState attacker = AddFrontCharacter(
        state, 0, "mixed-attacker", 3000, directDamage: 2);
    ReplaceLifeWithTriggers(state, 1, 2, TriggerKind.Draw);
    state.Player(1).Life[1] = new CardState("plain-life",
        new CardDefinition("PLAIN", CardType.Event, 0, 0,
            EnergyRequirement.None, EnergyRequirement.None, "-", "-",
            TriggerKind.None, string.Empty),
        new PlayerId(1), CardZone.Life) { Slot = 1 };
    Process(state, new PlayerId(0), "declare-mixed",
        new DeclareAttackCommand(attacker.TopInstanceId));
    EffectSessionState damage = state.PendingEffectSession;
    Process(state, new PlayerId(0), "reveal-mixed",
        new SelectLifeCardsCommand(damage.Id,
            damage.CandidateTokens.Take(2).ToArray()));

    Assert.That(state.PendingEffectSession.CandidateInstanceIds,
        Is.EquivalentTo(state.Player(1).RevealedLife.Select(card =>
            card.TopInstanceId)));
    Assert.That(state.Player(1).RevealedLife.Select(card =>
            card.TopDefinition.Trigger),
        Is.EquivalentTo(new[] { TriggerKind.Draw, TriggerKind.None }));
}
```

- [ ] **步骤 2：运行 MatchCore EditMode assembly 并确认 RED**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

预期：无 Trigger 卡仍被整批送入 Sideline，且混合候选只包含 Trigger 卡，因此新增测试失败。

- [ ] **步骤 3：以声明式 session 替换旧的 Trigger-only 入口**

在 `UATriggerEngine` 顶部加入三个规则 ID，并用以下完整方法替换 `BeginTriggerCheck`：

```csharp
internal const string LifeCardChoiceRuleId = "system.life-card.choose";
internal const string LifeCardSidelineRuleId =
    "system.life-card.confirm-sideline";
internal const string LifeTriggerActivationRuleId =
    "system.life-trigger.confirm-activation";

public static void BeginTriggerCheck(MatchState state)
{
    TriggerCheckState check = state?.PendingTriggerCheck ??
        throw new InvalidOperationException(
            "A Trigger Check must exist before it begins.");
    PlayerMatchState defender = state.Player(check.DamagedPlayer);
    if (defender.RevealedLife.Count == 0)
    {
        CompleteTriggerCheck(state);
        return;
    }

    RuleResult opened = EvaRuleCards.OpenChoice(state,
        new EffectChoiceRequest(
            LifeCardChoiceRuleId,
            defender.RevealedLife[0].TopInstanceId,
            check.DamagedPlayer,
            EffectChoiceStepDefinition.ChooseCards(
                "card", 1, 1, false,
                EffectCandidateQuery.OwnerZone(CardZone.RevealedLife))));
    if (!opened.Accepted)
    {
        throw new InvalidOperationException(
            "The next life card choice could not be opened.");
    }
}
```

保留 `OrderLifeTriggers` 及旧 `LifeTriggerOrder` 入口供旧命令兼容，但新伤害流程不再创建该 legacy session。

- [ ] **步骤 4：重新运行 MatchCore EditMode assembly 并确认 GREEN**

运行步骤 2 的同一命令。预期新增候选测试通过；旧断言“无 Trigger 立即完成攻击”的测试会失败，列出这些旧测试供 Task 2 按新规则更新。

- [ ] **步骤 5：提交选择入口**

```powershell
git add -- 'Assets/Script/Network/Domain/Engine/UATriggerEngine.cs' 'Assets/Tests/EditMode/AttackResolutionTests.cs'
git commit -m "feat: choose revealed life cards one at a time"
```

### Task 2（任务 2）：实现单卡 Confirm、Trigger Cancel 与剩余卡循环

**文件：**
- 修改：`Assets/Script/Network/Domain/Engine/UATriggerEngine.cs:390-470,595-740,900-945`
- 修改测试：`Assets/Tests/EditMode/AttackResolutionTests.cs`

**接口：**
- 修改：`TryResolveCompletedSession(MatchState state, out RuleResult result)`；优先识别三个生命卡系统规则，再处理既有 Color Trigger 规则。
- 新增：`OpenLifeCardConfirmation(MatchState state, CardState card)`。
- 新增：`ResolveLifeCardSession(MatchState state, EffectSessionResolutionState resolution)`。
- 修改：`CompleteTriggerCheck(MatchState state)`；不再兜底批量移动仍公开的卡。
- 保持：`ResolveUntilInput`、`FinishCurrentTriggerCard` 及所有具体 Trigger 解析逻辑不变，只在单卡确认后进入它们。

- [ ] **步骤 1：写下逐张确认、Trigger Cancel 和胜负时点测试**

在 `AttackResolutionTests` 新增以下行为测试，并把旧的“无 Trigger 立即完成”断言更新为新流程：

```csharp
[Test]
public void MixedLifeMayResolvePlainCardBeforeTriggerCard()
{
    MatchState state = CreateResolvedTwoLifeDamage(
        TriggerKind.Draw, TriggerKind.None);
    EffectSessionState choose = state.PendingEffectSession;
    int selectedIndex = choose.CandidateInstanceIds.ToList().FindIndex(id =>
        state.Player(1).RevealedLife.Single(card =>
            card.TopInstanceId == id).TopDefinition.Trigger == TriggerKind.None);
    string selectedId = choose.CandidateInstanceIds[selectedIndex];
    string remainingId = choose.CandidateInstanceIds[1 - selectedIndex];

    Assert.That(Process(state, new PlayerId(1), "choose-plain",
        new ChooseCardsCommand(choose.Id,
            new[] { choose.CandidateTokens[selectedIndex] })).Accepted, Is.True);
    EffectSessionState confirm = state.PendingEffectSession;
    Assert.That(confirm.RuleId,
        Is.EqualTo(UATriggerEngine.LifeCardSidelineRuleId));
    Assert.That(confirm.SourceInstanceId, Is.EqualTo(selectedId));
    Assert.That(confirm.IsOptional, Is.False);
    Assert.That(state.Player(1).RevealedLife.Select(card =>
        card.TopInstanceId), Does.Contain(selectedId));

    Assert.That(Process(state, new PlayerId(1), "confirm-plain",
        new ChooseOptionCommand(confirm.Id,
            confirm.CandidateTokens.Single())).Accepted, Is.True);

    Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
        Does.Contain(selectedId));
    Assert.That(state.Player(1).RevealedLife.Select(card =>
        card.TopInstanceId), Is.EqualTo(new[] { remainingId }));
    Assert.That(state.PendingEffectSession.RuleId,
        Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
}

[Test]
public void ConfirmingTriggerRunsExistingEffectThenOffersRemainingCard()
{
    MatchState state = CreateResolvedTwoLifeDamage(
        TriggerKind.Draw, TriggerKind.None);
    EffectSessionState choose = state.PendingEffectSession;
    int triggerIndex = choose.CandidateInstanceIds.ToList().FindIndex(id =>
        state.Player(1).RevealedLife.Single(card =>
            card.TopInstanceId == id).TopDefinition.Trigger == TriggerKind.Draw);
    string triggerId = choose.CandidateInstanceIds[triggerIndex];
    int handBefore = state.Player(1).Hand.Count;

    Process(state, new PlayerId(1), "choose-draw",
        new ChooseCardsCommand(choose.Id,
            new[] { choose.CandidateTokens[triggerIndex] }));
    EffectSessionState activation = state.PendingEffectSession;
    Assert.That(Process(state, new PlayerId(1), "activate-draw",
        new ChooseOptionCommand(activation.Id,
            activation.CandidateTokens.Single())).Accepted, Is.True);

    Assert.That(state.Player(1).Hand, Has.Count.EqualTo(handBefore + 1));
    Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
        Does.Contain(triggerId));
    Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(1));
    Assert.That(state.PendingEffectSession.RuleId,
        Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
}

[Test]
public void CancellingTriggerSkipsOnlyCurrentCard()
{
    MatchState state = CreateResolvedTwoLifeDamage(
        TriggerKind.Draw, TriggerKind.None);
    EffectSessionState choose = state.PendingEffectSession;
    int triggerIndex = choose.CandidateInstanceIds.ToList().FindIndex(id =>
        state.Player(1).RevealedLife.Single(card =>
            card.TopInstanceId == id).TopDefinition.Trigger == TriggerKind.Draw);
    string triggerId = choose.CandidateInstanceIds[triggerIndex];
    int handBefore = state.Player(1).Hand.Count;

    Process(state, new PlayerId(1), "choose-trigger",
        new ChooseCardsCommand(choose.Id,
            new[] { choose.CandidateTokens[triggerIndex] }));
    EffectSessionState activation = state.PendingEffectSession;
    Assert.That(activation.RuleId,
        Is.EqualTo(UATriggerEngine.LifeTriggerActivationRuleId));
    Assert.That(activation.IsOptional, Is.True);

    Assert.That(Process(state, new PlayerId(1), "cancel-trigger",
        new CancelOptionalChoiceCommand(activation.Id)).Accepted, Is.True);

    Assert.That(state.Player(1).Hand, Has.Count.EqualTo(handBefore));
    Assert.That(state.Player(1).Outside.Select(card => card.TopInstanceId),
        Does.Contain(triggerId));
    Assert.That(state.Player(1).RevealedLife, Has.Count.EqualTo(1));
    Assert.That(state.PendingEffectSession.RuleId,
        Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
}

[Test]
public void EmptyLifeDoesNotDeclareWinnerUntilEveryRevealedCardIsConfirmed()
{
    MatchState state = CreateResolvedTwoLifeDamage(
        TriggerKind.None, TriggerKind.None);

    Assert.That(state.Player(1).Life, Is.Empty);
    Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
    ConfirmEveryPlainRevealedLife(state, new PlayerId(1));

    Assert.That(state.Player(1).RevealedLife, Is.Empty);
    Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.PlayerZeroWon));
    Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
}
```

在测试类的 helper 区加入以下完整准备与确认方法；它们只组合既有攻击命令，不绕过命令处理器：

```csharp
private static MatchState CreateResolvedTwoLifeDamage(
    params TriggerKind[] triggers)
{
    MatchState state = CreateAttackMatch();
    PlayerMatchState defender = state.Player(1);
    defender.Life.Clear();
    for (int index = 0; index < triggers.Length; index++)
    {
        TriggerKind trigger = triggers[index];
        var definition = new CardDefinition(
            "TEST/PER-CARD/" + index,
            CardType.Event,
            0,
            0,
            EnergyRequirement.None,
            EnergyRequirement.None,
            string.Empty,
            string.Empty,
            trigger,
            trigger.ToString());
        defender.Life.Add(new CardState(
            "per-card-life-" + index,
            definition,
            defender.Id,
            CardZone.Life));
    }

    CardState attacker = AddFrontCharacter(state, 0,
        "per-card-attacker", 3000, directDamage: triggers.Length);
    Assert.That(Process(state, new PlayerId(0), "per-card-declare",
        new DeclareAttackCommand(attacker.TopInstanceId)).Accepted, Is.True);
    EffectSessionState damage = state.PendingEffectSession;
    Assert.That(Process(state, new PlayerId(0), "per-card-select-life",
        new SelectLifeCardsCommand(damage.Id,
            damage.CandidateTokens.Take(triggers.Length).ToArray())).Accepted,
        Is.True);
    if (state.AttackStep == AttackStep.AwaitingBlockDecision)
    {
        Assert.That(Process(state, new PlayerId(1), "per-card-pass-block",
            new PassBlockCommand()).Accepted, Is.True);
    }

    Assert.That(state.AttackStep, Is.EqualTo(AttackStep.TriggerCheck));
    return state;
}

private static void ConfirmEveryPlainRevealedLife(
    MatchState state, PlayerId defender)
{
    int action = 0;
    while (state.Player(defender).RevealedLife.Count > 0)
    {
        EffectSessionState choose = state.PendingEffectSession;
        Assert.That(Process(state, defender, "choose-plain-" + action,
            new ChooseCardsCommand(choose.Id,
                new[] { choose.CandidateTokens[0] })).Accepted, Is.True);
        EffectSessionState confirm = state.PendingEffectSession;
        Assert.That(Process(state, defender, "confirm-plain-" + action,
            new ChooseOptionCommand(confirm.Id,
                confirm.CandidateTokens.Single())).Accepted, Is.True);
        action++;
    }
}
```

同时增加命令边界测试：攻击方对选择 session 发送 `ChooseCardsCommand` 返回 `WrongPlayer`；对无 Trigger 确认 session 发送 `CancelOptionalChoiceCommand` 返回 `InvalidSelection`；用已完成 session id 重复提交返回 `EffectSessionMismatch`；每次拒绝前后用 `CanonicalStateWriter.Write(state)` 比较状态完全相同。

- [ ] **步骤 2：运行 MatchCore EditMode assembly 并确认 RED**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

预期：选卡完成后没有相应系统规则解析器，测试在确认 session 或单卡移动断言处失败。

- [ ] **步骤 3：加入三个规则的完成解析与单卡循环**

在 `TryResolveCompletedSession` 开头读取 `CompletedEffectSession` 后，先处理生命卡规则：

```csharp
if (resolution != null &&
    (resolution.RuleId == LifeCardChoiceRuleId ||
     resolution.RuleId == LifeCardSidelineRuleId ||
     resolution.RuleId == LifeTriggerActivationRuleId))
{
    result = ResolveLifeCardSession(state, resolution);
    return true;
}
```

新增以下两个完整 helper；`EvaRuleCards.Selection` 继续读取声明式步骤结果：

```csharp
private static RuleResult ResolveLifeCardSession(MatchState state,
    EffectSessionResolutionState resolution)
{
    TriggerCheckState check = state.PendingTriggerCheck;
    if (check == null || resolution.Owner != check.DamagedPlayer)
        return RuleResult.Reject(RejectReason.InvalidState);

    if (resolution.RuleId == LifeCardChoiceRuleId)
    {
        IReadOnlyList<string> selected =
            EvaRuleCards.Selection(resolution, "card");
        CardState card = selected.Count == 1
            ? state.Player(check.DamagedPlayer).RevealedLife
                .FirstOrDefault(candidate => candidate.TopInstanceId ==
                    selected[0])
            : null;
        if (card == null || resolution.Cancelled)
            return RuleResult.Reject(RejectReason.InvalidSelection);
        state.CompletedEffectSession = null;
        check.SetOrder(new[] { card.TopInstanceId });
        check.CurrentTriggerInstanceId = card.TopInstanceId;
        return OpenLifeCardConfirmation(state, card);
    }

    CardState current = CurrentTriggerCard(state);
    if (current == null || resolution.SourceInstanceId !=
        current.TopInstanceId)
        return RuleResult.Reject(RejectReason.InvalidState);

    if (resolution.RuleId == LifeCardSidelineRuleId)
    {
        if (resolution.Cancelled ||
            current.TopDefinition.Trigger != TriggerKind.None)
            return RuleResult.Reject(RejectReason.InvalidSelection);
        state.CompletedEffectSession = null;
        FinishCurrentTriggerCard(state);
        BeginTriggerCheck(state);
        return RuleResult.Accept();
    }

    if (current.TopDefinition.Trigger == TriggerKind.None)
        return RuleResult.Reject(RejectReason.InvalidSelection);

    state.CompletedEffectSession = null;
    if (resolution.Cancelled)
    {
        FinishCurrentTriggerCard(state);
        BeginTriggerCheck(state);
        return RuleResult.Accept();
    }

    ResolveUntilInput(state);
    return RuleResult.Accept();
}

private static RuleResult OpenLifeCardConfirmation(MatchState state,
    CardState card)
{
    bool hasTrigger = card.TopDefinition.Trigger != TriggerKind.None;
    string ruleId = hasTrigger
        ? LifeTriggerActivationRuleId
        : LifeCardSidelineRuleId;
    return EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
        ruleId,
        card.TopInstanceId,
        state.PendingTriggerCheck.DamagedPlayer,
        EffectChoiceStepDefinition.ChooseOption(
            "confirm", hasTrigger,
            new[] { hasTrigger ? "activate" : "confirm" })));
}
```

用以下完整方法替换 `CompleteTriggerCheck`，确保任何路径都不能批量跳过未确认卡：

```csharp
private static void CompleteTriggerCheck(MatchState state)
{
    TriggerCheckState check = state.PendingTriggerCheck;
    PlayerMatchState player = state.Player(check.DamagedPlayer);
    if (player.RevealedLife.Count > 0)
    {
        BeginTriggerCheck(state);
        return;
    }

    if (player.Life.Count == 0)
        UAAttackEngine.SetWinner(state, check.DamageSourcePlayer);
    UAAttackEngine.FinishAttack(state);
}
```

- [ ] **步骤 4：更新旧测试并跑完整 MatchCore EditMode assembly**

把旧测试中以下过时期望改为逐张完成命令后再断言：

- `RevealedLife` 立即为空；
- 无 Trigger 伤害后 `AttackStep` 立即为 `None`；
- 直接发送 `OrderLifeTriggersCommand` 作为首个 Trigger 操作。

运行步骤 2 的命令。预期 `FYP.UA.MatchCore.Tests` 零失败，且新边界测试证明错误命令不会改变状态。

- [ ] **步骤 5：提交权威逐张状态机**

```powershell
git add -- 'Assets/Script/Network/Domain/Engine/UATriggerEngine.cs' 'Assets/Tests/EditMode/AttackResolutionTests.cs'
git commit -m "feat: resolve revealed life one card at a time"
```

### Task 3（任务 3）：呈现选择、Confirm 与 Trigger Cancel 文案

**文件：**
- 修改：`Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs:827-910,997-1045`
- 测试：`Assets/Tests/EditMode/EffectSessionTests.cs:300-490`
- 测试：`Assets/Tests/PlayMode/UABattlePresenterTests.cs:3200-3320`

**接口：**
- 修改：`BuildCardTitle`、`BuildCardDescription`、`BuildPendingEffectStatus`。
- 修改：`BuildOptionTitle`、`BuildOptionDisplayText`。
- 行为：`system.life-card.choose` 使用卡牌选择 Panel 且无 Cancel；`system.life-card.confirm-sideline` 使用单选项 Panel 且无 Cancel；`system.life-trigger.confirm-activation` 使用单选项 Panel 且允许 Cancel。
- 命令：选择卡继续调用 `ChooseCards`，Confirm 继续调用 `ChooseOption`，Trigger Cancel 继续调用 `CancelOptional`。

- [ ] **步骤 1：先写文案与按钮行为的失败测试**

在 `EffectSessionTests` 使用现有 `CreatePresentationSnapshot` 与 `InvokeCopy` 新增：

```csharp
[TestCase(UATriggerEngine.LifeCardChoiceRuleId,
    EffectChoiceKind.Cards, false, "Choose a life card",
    "Choose 1 card to resolve")]
[TestCase(UATriggerEngine.LifeCardSidelineRuleId,
    EffectChoiceKind.Option, false, "Resolve life card", "Confirm")]
[TestCase(UATriggerEngine.LifeTriggerActivationRuleId,
    EffectChoiceKind.Option, true, "Trigger effect", "Activate trigger")]
public void PerCardLifeRulesUsePlayerFacingCopy(string ruleId,
    EffectChoiceKind kind, bool optional, string expectedTitle,
    string expectedAction)
{
    EffectSessionSnapshot session = CreatePresentationSnapshot(
        "life-copy", ruleId,
        kind == EffectChoiceKind.Cards ? "card" : "confirm",
        kind, kind == EffectChoiceKind.Cards ? 1 : 0, 1, optional,
        new[] { kind == EffectChoiceKind.Cards ? "Life card" : "confirm" });
    Type presenter = Type.GetType(
        "UAEffectSessionPresenter, FYP.UA.Presentation", true);

    string title = kind == EffectChoiceKind.Cards
        ? InvokeCopy(presenter, "BuildCardTitle", session)
        : InvokeCopy(presenter, "BuildOptionTitle", session);
    string action = kind == EffectChoiceKind.Cards
        ? InvokeCopy(presenter, "BuildCardDescription", session)
        : InvokeOptionCopy(presenter, session);

    Assert.That(title, Is.EqualTo(expectedTitle));
    Assert.That(action, Is.EqualTo(expectedAction));
    Assert.That(session.IsOptional, Is.EqualTo(optional));
}

private static string InvokeOptionCopy(Type presenter,
    EffectSessionSnapshot session)
{
    return (string)presenter.GetMethod("BuildOptionDisplayText",
            BindingFlags.Static | BindingFlags.NonPublic)
        .Invoke(null, new object[] { session, session.Candidates[0], 0 });
}
```

在 `UABattlePresenterTests` 的现有 recording card/option view fixture 中加入三段 session 快照，断言：选择 Panel 的 `AllowCancel == false`；无 Trigger 确认 Panel 的 `AllowCancel == false`；Trigger 确认 Panel 的 `AllowCancel == true`。点击各自回调后分别捕获 `ChooseCardsCommand`、`ChooseOptionCommand`、`CancelOptionalChoiceCommand`，不得捕获 `OrderLifeTriggersCommand`。

- [ ] **步骤 2：运行 EditMode 与 Networking PlayMode assemblies 并确认 RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

预期：新规则仍显示通用 `Choose cards` / `Choose an effect` / `Option 1`，因此文案测试失败。

- [ ] **步骤 3：为三个规则加入最小文案分支**

在 Presenter 中加入规则常量比较，保持其他规则原样：

```csharp
private static string BuildOptionTitle(EffectSessionSnapshot session) =>
    session.RuleId == UATriggerEngine.LifeCardSidelineRuleId
        ? "Resolve life card" :
    session.RuleId == UATriggerEngine.LifeTriggerActivationRuleId
        ? "Trigger effect" :
    session.RuleId == Eva085OptionRule
        ? "Choose EVA-1-085 effect"
        : "Choose an effect";
```

在 `BuildCardTitle` 与 `BuildCardDescription` 最前面的非 legacy 分支分别映射：

```csharp
session.RuleId == UATriggerEngine.LifeCardChoiceRuleId
    ? "Choose a life card"
```

```csharp
session.RuleId == UATriggerEngine.LifeCardChoiceRuleId
    ? "Choose 1 card to resolve"
```

在 `BuildOptionDisplayText` 的第一组分支映射：

```csharp
if (session.RuleId == UATriggerEngine.LifeCardSidelineRuleId)
    return "Confirm";
if (session.RuleId == UATriggerEngine.LifeTriggerActivationRuleId)
    return "Activate trigger";
```

在 `BuildPendingEffectStatus` 映射 `LifeCardChoiceRuleId` 为 `Choose a life card`，两个确认规则映射为 `Resolve life card`。不新增按钮或 Modal 类型；`IsOptional` 已决定是否显示 Cancel。

- [ ] **步骤 4：重新运行两个 assemblies 并确认 GREEN**

运行步骤 2 的两个命令。预期文案、AllowCancel 与命令类型测试全部通过。

- [ ] **步骤 5：提交 UI 行为**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Tests/EditMode/EffectSessionTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "feat: present per-card life resolution controls"
```

### Task 4（任务 4）：验证 DTO 往返与断线重连恢复当前卡

**文件：**
- 测试：`Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs:130-260`
- 测试：`Assets/Tests/PlayMode/UAReconnectTests.cs`
- 仅在测试证明缺口时修改：`Assets/Script/Network/Transport/NetworkDtoMapper.cs`
- 仅在测试证明缺口时修改：`Assets/Script/Network/Transport/NetworkDtos.cs`

**接口：**
- 复用：`EffectSessionSnapshot.RuleId`、`SourceInstanceId`、`StepId`、`IsOptional`、候选 token。
- 复用：`TriggerCheckSnapshot.RevealedInstanceIds`、`OrderedTriggerInstanceIds`、`NextTriggerIndex`、`CurrentTriggerInstanceId`。
- 不产生新 DTO 字段；现有映射已覆盖逐张恢复所需状态。

- [ ] **步骤 1：写下选择步骤与确认步骤的 DTO 往返测试**

在 `NetworkDtoRoundTripTests` 构造两张公开生命卡，进入 `LifeCardChoiceRuleId` session 后序列化/反序列化防守方快照，断言：

```csharp
Assert.That(restored.PendingEffectSession.RuleId,
    Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
Assert.That(restored.PendingEffectSession.Candidates, Has.Count.EqualTo(2));
Assert.That(restored.PendingEffectSession.IsOptional, Is.False);
Assert.That(restored.Players[1].RevealedLife.Cards, Has.Count.EqualTo(2));
```

再选择其中一张进入 Trigger 确认 session，第二次往返后断言：

```csharp
Assert.That(restored.PendingEffectSession.RuleId,
    Is.EqualTo(UATriggerEngine.LifeTriggerActivationRuleId));
Assert.That(restored.PendingEffectSession.SourceInstanceId,
    Is.EqualTo(selectedTriggerId));
Assert.That(restored.PendingEffectSession.IsOptional, Is.True);
Assert.That(restored.PendingTriggerCheck.CurrentTriggerInstanceId,
    Is.EqualTo(selectedTriggerId));
Assert.That(restored.Players[1].RevealedLife.Cards.Select(card =>
    card.InstanceId), Does.Contain(remainingId));
```

- [ ] **步骤 2：写下重连停留在同一确认步骤的测试**

在 `UAReconnectTests` 复用现有 host、disconnect、reconnect fixture：防守方选择一张 Trigger 卡但尚未 Confirm/Cancel 时断线；恢复后比较断线前后完整 viewer payload，并额外断言 `RuleId`、`SourceInstanceId`、`CurrentTriggerInstanceId`、剩余公开卡集合和候选 token 完全一致。重连本身不得增加 revision，不得移动任何卡。

- [ ] **步骤 3：运行 Networking PlayMode assembly**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

预期：新增 DTO 与重连测试直接通过，因为现有通用 EffectSession DTO 已包含全部字段。若失败，只修正遗漏的现有字段映射；不得新增只服务此流程的 DTO 类型或命令。

- [ ] **步骤 4：提交传输恢复测试**

```powershell
git add -- 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs' 'Assets/Tests/PlayMode/UAReconnectTests.cs'
git diff --cached --check
git commit -m "test: preserve per-card life resolution on reconnect"
```

若步骤 3 证明 mapper 存在真实遗漏，把实际修正过的 `NetworkDtoMapper.cs` 或 `NetworkDtos.cs` 明确加入同一提交；没有失败证据时不改生产 DTO。

### Task 5（任务 5）：保持动画结束后才显示新的生命卡选择 Panel

**文件：**
- 修改：`Assets/Script/Network/Presentation/UABattlePresenter.cs:350-365`
- 修改测试：`Assets/Tests/PlayMode/UACombatAnimationTests.cs:875-1160`

**接口：**
- 修改：`IsLifeTriggerSession(PlayerSnapshot snapshot)`；接受 legacy `LifeTriggerOrder` 或新的 `LifeCardChoiceRuleId`。
- 保持：`HideRevealedLifeUntilAnimation`、`CompleteDeferredDamagePresentation`、`CancelDeferredDamagePresentation` 和恢复路径不变。
- 行为：仅首次 `LifeCardChoiceRuleId` 随伤害动画延迟；后续 `LifeCardSidelineRuleId`、`LifeTriggerActivationRuleId` 以及目标选择 session 立即显示，不重播动画。

- [ ] **步骤 1：把现有动画延迟 fixture 改为新规则并确认失败**

在 `UACombatAnimationTests.CheckDeferredLifeTrigger` 中，将构造的 session 从 legacy `LifeTriggerOrder` 改为声明式选择规则：

```csharp
var session = new EffectSessionSnapshot("life-card-choice",
    UATriggerEngine.LifeCardChoiceRuleId, "life-card",
    new PlayerId(1), 0, "card", EffectChoiceKind.Cards,
    1, 1, false, null, new[] { candidate });
```

保留并明确以下时间断言：

```csharp
Assert.That(cardView.IsOpen, Is.False,
    "Life card Panel must stay hidden during Attack/LifeDamage animation.");
Assert.That(revealed.transform.GetChild(0)
    .GetComponent<CanvasGroup>().alpha, Is.EqualTo(0f));
```

动画完成后断言公开卡 `alpha == 1f` 且 `cardView.IsOpen == true`。另加一个快照测试：从选择 session 切换到确认 session 时不生成新 combat cue，确认 Panel 立即呈现。

- [ ] **步骤 2：运行 Networking PlayMode assembly 并确认 RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

预期：`IsLifeTriggerSession` 只识别 legacy 规则，因此新选择 Panel 在动画前出现。

- [ ] **步骤 3：扩展首个生命卡 session 识别**

用以下方法替换 Presenter 内现有判断：

```csharp
private static bool IsLifeTriggerSession(PlayerSnapshot snapshot)
{
    if (snapshot?.PendingTriggerCheck == null)
        return false;
    string ruleId = snapshot.PendingEffectSession?.RuleId;
    return ruleId == nameof(EffectSessionKind.LifeTriggerOrder) ||
        ruleId == UATriggerEngine.LifeCardChoiceRuleId;
}
```

不要把两个确认规则加入这个方法；它们发生在玩家已经看到并选择卡之后，不属于首次伤害动画门控。

- [ ] **步骤 4：运行完整 EditMode 与 PlayMode 验证**

先确认 Unity Editor 未占用本项目，再运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
dotnet build '.\FYP.sln' --no-restore
```

预期：两个 Unity test assemblies 零失败，solution build 零 error；动画测试继续证明 Attack 与 LifeDamage 总演出约 3 秒，首个生命卡 Panel 只在完成回调之后出现。

若 Unity Editor 正占用项目，记录占用 PID，不启动第二个批处理 Editor；先完成 `dotnet build`，关闭占用后再补跑两个 Unity assemblies，未取得结果前不得宣称 Unity 测试通过。

- [ ] **步骤 5：提交动画门控并检查任务 diff**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git diff --cached --check
git commit -m "fix: defer life card choice until damage animation ends"
git status --short
git log --oneline -5
```

预期：最终 `git status --short` 只保留用户/环境原有的三项未提交改动；任务代码和测试均已分段提交。

## 完成后的人工验收与部署

1. 从 `animation-branch` 构建并部署到现有测试目录 `D:\FYP`，不要覆盖项目工作区。
2. 启动应用并执行一次两点生命伤害，牌组刻意放置一张 Trigger 卡与一张无 Trigger 卡。
3. 肉眼确认顺序：防守方不阻挡 → Attack 动画 → LifeDamage 动画 → 所有受伤卡同时显示在公开生命区 → 选择下一张生命卡 Panel。
4. 先选无 Trigger 卡：确认只有 Confirm；点击后仅该卡进入 Sideline，另一张继续公开。
5. 再选 Trigger 卡：确认有 Confirm 与 Cancel；本轮点击 Cancel，确认只处理当前卡且不会回收或跳过其他公开卡。
6. 重复一局并对 Trigger 点击 Confirm，确认现有效果/目标选择照常运行。
7. 最后一张处理前确认胜负未提前出现；最后一张完成后才结束攻击或判定胜负。
