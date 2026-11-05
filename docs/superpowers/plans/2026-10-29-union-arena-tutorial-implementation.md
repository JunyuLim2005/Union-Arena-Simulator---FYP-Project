# UNION ARENA Tutorial Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在 Main Menu 加入约五分钟的离线固定脚本 Tutorial，让玩家使用真实 EVA 牌组完成能源、移动、攻击、Draw Trigger 与 Block 教学。

**Architecture:** MatchCore 新增不洗牌的 ordered setup seam、固定 EVA 牌序、教学状态机与固定对手命令生成器；Unity 层用一个持久化 Bootstrap owner 建立离线权威 Match，并在现有 `UA Battle Zone` 上绑定 Tutorial Host。Overlay 只负责聚光、英文教练文案、Hint、暂停与总结，所有状态变化仍由 `MatchCommandProcessor` 接受后产生。

**Tech Stack:** Unity 6、C#、uGUI、TextMeshPro、现有 `FYP.UA.MatchCore`／`FYP.UA.Presentation` assemblies、NUnit EditMode／PlayMode、现有 Scene Builder／Build Verifier。

## Global Constraints

- 在当前 `codex/public-network` branch 工作；不得切换 branch 或 worktree。
- 双方使用 `Assets/Decks/UA/Eva Red.json` 的合法 50 张真实牌组，不建立假卡或放宽 `DeckValidator`。
- 起手、七张 Life、后续抽牌、对手行动和 Restart 必须完全固定。
- Tutorial 离线运行，不创建 LAN／Online／Relay 会话。
- 所有战局变化必须通过真实 `MatchCommandEnvelope` 和 `MatchCommandProcessor`。
- 玩家可见新增 UI 必须为英文；设计、计划与测试报告使用中文。
- 复用 `UA Battle Zone`；不得复制第二套战斗规则或 Battle scene。
- 错误点击不提交命令；系统行动和动画期间锁定玩家输入。
- 约 6 秒无有效操作显示 Hint；不得自动替玩家操作。
- `Esc` 提供 `Resume`、`Restart Tutorial`、`Exit to Main Menu`。
- 不保存中途进度；Restart 重建整个固定对局。
- 不改变现有 LAN、Online Lobby、Relay、普通 Battle 与 in-memory smoke 行为。
- 工作区已有无关 dirty 文件；每个 commit 只能 stage 该任务列出的文件，Scene Builder 运行前后都要检查 `git diff --name-only`。

---

## File Structure

### MatchCore

- `Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs`：增加显式不洗牌的 ordered setup 入口；原 `Create` 行为不变。
- `Assets/Script/Network/Domain/Tutorial/UATutorialDeckOrder.cs`：保存双方固定卡序并从合法牌组稳定抽取实例。
- `Assets/Script/Network/Domain/Tutorial/UATutorialStep.cs`：教学 step、目标与只读 view state。
- `Assets/Script/Network/Domain/Tutorial/UATutorialDirector.cs`：课程命令 gate、权威 Snapshot 推进和失败计数。
- `Assets/Script/Network/Domain/Tutorial/UATutorialOpponent.cs`：根据权威 MatchState 产生下一条固定合法系统命令。

### Runtime／Presentation

- `Assets/Script/Network/Presentation/Tutorial/UATutorialMatchHost.cs`：离线权威 host、玩家／系统命令提交、Snapshot 发布和输入锁。
- `Assets/Script/Network/Presentation/Tutorial/UATutorialSpotlight.cs`：四片遮罩形成可点击的聚光孔，并显示目标边框。
- `Assets/Script/Network/Presentation/Tutorial/UATutorialTargetResolver.cs`：把领域层目标种类／instance id 映射为现有 Battle UI Rect。
- `Assets/Script/Network/Presentation/Tutorial/UATutorialOverlayUI.cs`：教练卡、Hint、Pause、恢复错误和 Summary。
- `Assets/Script/Network/Presentation/UABattlePresenter.cs`：只增加按 presentation key 查询卡牌 `RectTransform` 的小接口。
- `Assets/Script/UATutorialBootstrapRuntimeOwner.cs`：加载真实资源、验证牌组、跨 scene 持有 Tutorial runtime。
- `Assets/Script/Network/Presentation/Tutorial/UATutorialBootstrapUI.cs`：准备状态、失败状态与 Back。

### Scene／Navigation

- `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`：加入 `UA Tutorial Bootstrap`。
- `Assets/Script/UI/UAMainMenuUI.cs`：新增 Tutorial 导航。
- `Assets/Script/Editor/UAMainMenuSceneBuilder.cs`：生成第六个主菜单按钮。
- `Assets/Script/Editor/UATutorialSceneBuilder.cs`：生成 Bootstrap scene，并幂等接线 Battle overlay。
- `Assets/Script/Editor/UANetworkBuildVerifier.cs`：验证 Tutorial Bootstrap、Battle overlay 与 Build Settings。
- `Assets/Scenes/UA/UA Tutorial Bootstrap.unity`：新的轻量准备 scene。
- `Assets/Scenes/UA/UA Main Menu.unity`、`Assets/Scenes/UA/UA Battle Zone.unity`：只由 builder 产生已验证变更。

### Tests

- `Assets/Tests/EditMode/UATutorialDeckOrderTests.cs`
- `Assets/Tests/EditMode/UATutorialDirectorTests.cs`
- `Assets/Tests/EditMode/UATutorialScenarioTests.cs`
- `Assets/Tests/PlayMode/UATutorialMatchHostTests.cs`
- `Assets/Tests/PlayMode/UATutorialOverlayUITests.cs`
- `Assets/Tests/PlayMode/UATutorialFullFlowTests.cs`
- `Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs`
- `Assets/Script/Editor/Tests/UATutorialSceneBuilderTests.cs`
- `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`

---

### Task 1: Ordered Match Setup and Fixed EVA Deck Order

**Files:**
- Modify: `Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs`
- Create: `Assets/Script/Network/Domain/Tutorial/UATutorialDeckOrder.cs`
- Create: `Assets/Tests/EditMode/UATutorialDeckOrderTests.cs`

**Interfaces:**
- Produces: `MatchSetupEngine.CreateOrdered(string, EvaRedDeckDefinition, EvaRedDeckDefinition, int)`
- Produces: `UATutorialDeckOrder.CreatePlayerZero(EvaRedDeckDefinition)` and `CreatePlayerOne(EvaRedDeckDefinition)`
- Preserves: existing `MatchSetupEngine.Create(string, EvaRedDeckDefinition, EvaRedDeckDefinition, int)` shuffle behavior and public signature.

- [ ] **Step 1: Write failing ordered-setup tests**

Add tests that build `EvaRedFixture.CreateDeck()`, call both order factories, then assert:

```csharp
[Test]
public void OrderedSetupDealsExactTutorialZones()
{
    EvaRedDeckDefinition source = EvaRedFixture.CreateDeck();
    MatchState state = MatchSetupEngine.CreateOrdered(
        "tutorial-order",
        UATutorialDeckOrder.CreatePlayerZero(source),
        UATutorialDeckOrder.CreatePlayerOne(source),
        12012);

    Assert.That(state.Player(0).Hand.Select(CardId), Is.EqualTo(new[]
    {
        "UA44BT/EVA-1-069C", "UA44BT/EVA-1-069C",
        "UA44BT/EVA-1-071R", "UA44BT/EVA-1-074U",
        "UA44BT/EVA-1-080SR★", "UA44BT/EVA-1-094C",
        "UA44BT/EVA-1-100U"
    }));

    Assert.That(MatchSetupEngine.DecideMulligan(
        state, new PlayerId(0), false).Accepted, Is.True);
    Assert.That(MatchSetupEngine.DecideMulligan(
        state, new PlayerId(1), false).Accepted, Is.True);

    Assert.That(state.Player(0).Life.Select(CardId), Is.EqualTo(new[]
    {
        "UA44BT/EVA-1-084C", "UA44BT/EVA-1-075R",
        "UA44BT/EVA-1-071R", "UA44BT/EVA-1-080SR★",
        "UA44BT/EVA-1-094C", "UA44ST/EVA-1-105SR",
        "UAPR/EVA-1-070U"
    }));
    Assert.That(state.Player(0).Deck.Take(2).Select(CardId),
        Is.EqualTo(new[]
        {
            "UA44BT/EVA-1-085R", "UA44BT/EVA-1-074U"
        }));
}

[Test]
public void TutorialOrderPreservesExactSourceMultiset()
{
    EvaRedDeckDefinition source = EvaRedFixture.CreateDeck();
    foreach (EvaRedDeckDefinition arranged in new[]
    {
        UATutorialDeckOrder.CreatePlayerZero(source),
        UATutorialDeckOrder.CreatePlayerOne(source)
    })
    {
        Assert.That(arranged.CardIds.Count, Is.EqualTo(50));
        Assert.That(arranged.CardIds.GroupBy(CardNumber.Normalize)
            .ToDictionary(group => group.Key, group => group.Count()),
            Is.EqualTo(source.CardIds.GroupBy(CardNumber.Normalize)
                .ToDictionary(group => group.Key, group => group.Count())));
    }
}

private static string CardId(CardState card) => card.Definition.CardId;
```

- [ ] **Step 2: Run the focused tests and verify RED**

Run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests
```

Expected: exit non-zero; compiler reports `CreateOrdered` and `UATutorialDeckOrder` do not exist.

- [ ] **Step 3: Add the minimal ordered setup seam**

Refactor `MatchSetupEngine.Create` so the existing method calls this private method with `shuffle: true`:

```csharp
private static MatchState CreateCore(
    string matchId,
    EvaRedDeckDefinition playerZeroDeck,
    EvaRedDeckDefinition playerOneDeck,
    int seed,
    bool shuffle)
```

Then add:

```csharp
public static MatchState CreateOrdered(
    string matchId,
    EvaRedDeckDefinition playerZeroDeck,
    EvaRedDeckDefinition playerOneDeck,
    int seed)
{
    return CreateCore(matchId, playerZeroDeck, playerOneDeck, seed,
        shuffle: false);
}
```

Inside `CreateCore`, keep every existing validation and deal call unchanged; wrap only the two existing `Shuffle` calls:

```csharp
if (shuffle)
{
    Shuffle(state, playerZero.Deck);
    Shuffle(state, playerOne.Deck);
}
```

- [ ] **Step 4: Implement exact fixed order extraction**

Create `UATutorialDeckOrder` with the exact arrays from the design. `Arrange` must remove one matching occurrence from a mutable copy for every fixed id and throw if the source lacks it; append untouched source occurrences in original order and canonicalize the result:

```csharp
private static EvaRedDeckDefinition Arrange(
    EvaRedDeckDefinition source,
    IEnumerable<string> fixedPrefix)
{
    if (source == null)
        throw new ArgumentNullException(nameof(source));

    var remaining = new List<string>(source.CardIds);
    var ordered = new List<string>(source.CardIds.Count);
    foreach (string cardId in fixedPrefix)
    {
        int index = remaining.FindIndex(candidate =>
            string.Equals(candidate, cardId, StringComparison.Ordinal));
        if (index < 0)
            throw new ArgumentException(
                $"Tutorial card '{cardId}' is missing from the deck.",
                nameof(source));
        ordered.Add(remaining[index]);
        remaining.RemoveAt(index);
    }
    ordered.AddRange(remaining);
    if (ordered.Count != 50)
        throw new ArgumentException(
            "Tutorial requires a 50-card deck.", nameof(source));
    return EvaRedDeckCanonicalizer.Create(ordered, source.Catalog);
}
```

Expose these ids for the Director and opponent, then use the exact prefixes below. The first 7 are opening hand, next 7 are Life, and final 2 are the relevant top-deck draws:

```csharp
public const string Eva069 = "UA44BT/EVA-1-069C";
public const string Eva071 = "UA44BT/EVA-1-071R";
public const string Eva074 = "UA44BT/EVA-1-074U";
public const string Eva075 = "UA44BT/EVA-1-075R";
public const string Eva080 = "UA44BT/EVA-1-080SR★";
public const string Eva084 = "UA44BT/EVA-1-084C";
public const string Eva085 = "UA44BT/EVA-1-085R";
public const string Eva094 = "UA44BT/EVA-1-094C";
public const string Eva100 = "UA44BT/EVA-1-100U";
public const string Eva105 = "UA44ST/EVA-1-105SR";
public const string Eva070Promo = "UAPR/EVA-1-070U";

private static readonly string[] PlayerZeroPrefix =
{
    Eva069, Eva069, Eva071, Eva074, Eva080, Eva094, Eva100,
    Eva084, Eva075, Eva071, Eva080, Eva094, Eva105, Eva070Promo,
    Eva085, Eva074
};

private static readonly string[] PlayerOnePrefix =
{
    Eva074, Eva069, Eva071, Eva080, Eva094, Eva100, Eva105,
    Eva069, Eva075, Eva071, Eva080, Eva094, Eva105, Eva070Promo,
    Eva084, Eva085
};
```

- [ ] **Step 5: Run MatchCore tests and verify GREEN**

Run the Task 1 command again.

Expected: `FYP.UA.MatchCore.Tests` passes with the two new tests; existing shuffle tests remain green.

- [ ] **Step 6: Commit Task 1**

```powershell
git add -- 'Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs' 'Assets/Script/Network/Domain/Tutorial/UATutorialDeckOrder.cs' 'Assets/Tests/EditMode/UATutorialDeckOrderTests.cs'
git commit -m "feat: add deterministic EVA tutorial setup"
```

---

### Task 2: Tutorial Step Model and Player Command Gate

**Files:**
- Create: `Assets/Script/Network/Domain/Tutorial/UATutorialStep.cs`
- Create: `Assets/Script/Network/Domain/Tutorial/UATutorialDirector.cs`
- Create: `Assets/Tests/EditMode/UATutorialDirectorTests.cs`

**Interfaces:**
- Consumes: `PlayerSnapshot`, `MatchCommand`, fixed definition ids from `UATutorialDeckOrder`.
- Produces: `UATutorialDirector.View`, `TryContinue`, `EvaluatePlayerCommand`, `ObserveAcceptedSnapshot`, `NotifyRejected`, `RetryStep`.
- Produces: immutable `UATutorialViewState` used by Host and Overlay.

- [ ] **Step 1: Write failing gate and progression tests**

Cover these exact behaviors:

```csharp
[Test]
public void FirstEnergyAllowsOnlyFirst069IntoEnergyLine()
{
    TutorialFixture fixture = TutorialFixture.AtFirstMain();
    UATutorialDirector director = fixture.DirectorAt(
        UATutorialStep.PlayFirstEnergy);
    string target = fixture.Local.Hand.Cards.First(card =>
        card.DefinitionId == UATutorialDeckOrder.Eva069).InstanceId;

    Assert.That(director.EvaluatePlayerCommand(
        new PlayCharacterCommand(target, CardZone.EnergyLine),
        fixture.Snapshot).Allowed, Is.True);
    Assert.That(director.EvaluatePlayerCommand(
        new PlayCharacterCommand(target, CardZone.FrontLine),
        fixture.Snapshot).Allowed, Is.False);
    Assert.That(director.EvaluatePlayerCommand(
        new AdvancePhaseCommand(), fixture.Snapshot).Allowed, Is.False);
}

[Test]
public void RejectedCommandNeverAdvancesAndThirdRejectShowsRecovery()
{
    TutorialFixture fixture = TutorialFixture.AtFirstMain();
    UATutorialDirector director = fixture.DirectorAt(
        UATutorialStep.PlayFirstEnergy);

    director.NotifyRejected();
    director.NotifyRejected();
    director.NotifyRejected();

    Assert.That(director.CurrentStep,
        Is.EqualTo(UATutorialStep.PlayFirstEnergy));
    Assert.That(director.View.ShowRecovery, Is.True);
    Assert.That(director.View.Feedback,
        Is.EqualTo("Follow the highlighted step."));
}
```

Also test all player-controlled transitions: two Continue steps, first energy, end first turn, second-turn move, second energy, attack, opponent first Pass Block, opponent Life selection, `No Block`, second `BeginBlockSelection`, and final `DeclareBlock`.

- [ ] **Step 2: Run MatchCore tests and verify RED**

Use the Task 1 EditMode command.

Expected: compilation fails because tutorial step and director types are absent.

- [ ] **Step 3: Add the immutable tutorial view contract**

Define these exact enums and properties:

```csharp
public enum UATutorialStep
{
    BoardOverview,
    PhaseOrder,
    PlayFirstEnergy,
    EndFirstTurn,
    OpponentFirstTurn,
    MoveToFront,
    PlaySecondEnergy,
    PlayerAttack,
    OpponentDirectAttack,
    ObserveDrawTrigger,
    OpponentBlockAttack,
    Complete,
    Failed
}

public enum UATutorialTargetKind
{
    None,
    ContinueButton,
    PhaseBar,
    HandCard,
    EnergyLine,
    FrontLine,
    NextPhaseButton,
    OpponentLife,
    PassBlockButton,
    LocalFrontCard
}
```

`UATutorialViewState` must expose `LessonNumber`, `LessonCount` (always 8), `Title`, `Body`, `Hint`, `TargetKind`, `TargetInstanceId`, `InputBlocked`, `ShowContinue`, `ShowRecovery`, `ShowPause`, and `ShowSummary` through constructor-only properties.

Use this constructor signature so Tasks 4 and 6 consume one stable contract:

```csharp
public UATutorialViewState(
    int lessonNumber,
    int lessonCount,
    string title,
    string body,
    string hint,
    UATutorialTargetKind targetKind,
    string targetInstanceId,
    bool inputBlocked,
    bool showContinue,
    bool showRecovery,
    bool showPause,
    bool showSummary)
```

Map internal steps to the eight displayed lessons exactly:

| Internal step | Display lesson |
|---|---:|
| `BoardOverview` | 1 |
| `PhaseOrder` | 2 |
| `PlayFirstEnergy`, `EndFirstTurn` | 3 |
| `OpponentFirstTurn` | 4 |
| `MoveToFront` | 5 |
| `PlaySecondEnergy`, `PlayerAttack` | 6 |
| `OpponentDirectAttack`, `ObserveDrawTrigger` | 7 |
| `OpponentBlockAttack`, `Complete` | 8 |

Use these English view strings as the Director's source of truth:

| Lesson | Title | Primary body |
|---:|---|---|
| 1 | `Win the Battle` | `Reduce your opponent's Life to zero. Your Front Line attacks and blocks; your Energy Line provides energy.` |
| 2 | `Turn Phases` | `A turn follows Start, Movement, Main, Attack, then End. This game displays the automatic Start processing as Draw.` |
| 3 | `AP and Energy` | `Play the highlighted character to your Energy Line. AP is spent; energy remains as a requirement.` |
| 4 | `Opponent Turn` | `Opponent is taking a turn…` |
| 5 | `Movement` | `Move the highlighted character to your Front Line. It will stop providing Energy Line energy.` |
| 6 | `Main and Attack` | `Play one Energy Line character, then attack with the highlighted Active Front Line character.` |
| 7 | `Trigger` | `Choose No Block to see a Trigger. This tutorial will activate the Draw Trigger for you.` |
| 8 | `Block and BP` | `Block with the highlighted character. An attacker wins when its BP is greater than or equal to the blocker's BP.` |

The default wrong-action feedback is `Follow the highlighted step.` and the inactivity hint is `Need a hint? Look for the highlighted card.`. `Complete` uses title `Tutorial Complete`.

Define the decision result used by Host:

```csharp
public sealed class UATutorialCommandDecision
{
    private UATutorialCommandDecision(bool allowed, string feedback)
    {
        Allowed = allowed;
        Feedback = feedback ?? string.Empty;
    }

    public bool Allowed { get; }
    public string Feedback { get; }

    public static UATutorialCommandDecision Allow() =>
        new UATutorialCommandDecision(true, string.Empty);

    public static UATutorialCommandDecision Deny(string feedback) =>
        new UATutorialCommandDecision(false, feedback);
}
```

`UATutorialDirector()` starts at `BoardOverview`. Add an internal test constructor `UATutorialDirector(UATutorialStep initialStep)` and expose `CurrentStep`, `View`, `TryContinue(PlayerSnapshot)`, `EvaluatePlayerCommand(MatchCommand, PlayerSnapshot)`, `ObserveAcceptedSnapshot(PlayerSnapshot)`, `NotifyRejected()` and `RetryStep()`.

In `UATutorialDirectorTests.cs`, define the fixture used above in the same file:

```csharp
private sealed class TutorialFixture
{
    private readonly MatchCommandProcessor processor = new();
    private int action;

    private TutorialFixture(MatchState state)
    {
        State = state;
    }

    public MatchState State { get; }
    public PlayerSnapshot Snapshot => PlayerSnapshotBuilder.Build(
        State, new PlayerId(0));
    public PlayerStateSnapshot Local => Snapshot.Players.Single(player =>
        player.Id == new PlayerId(0));

    public static TutorialFixture AtFirstMain()
    {
        EvaRedDeckDefinition source = EvaRedFixture.CreateDeck();
        var fixture = new TutorialFixture(MatchSetupEngine.CreateOrdered(
            "tutorial-director",
            UATutorialDeckOrder.CreatePlayerZero(source),
            UATutorialDeckOrder.CreatePlayerOne(source), 12012));
        fixture.Submit(0, new DecideMulliganCommand(false));
        fixture.Submit(1, new DecideMulliganCommand(false));
        fixture.Submit(0, new DecideExtraDrawCommand(false));
        fixture.Submit(0, new AdvancePhaseCommand());
        return fixture;
    }

    public UATutorialDirector DirectorAt(UATutorialStep step) =>
        new UATutorialDirector(step);

    private void Submit(int seat, MatchCommand command)
    {
        CommandResult result = processor.Process(State, new PlayerId(seat),
            new MatchCommandEnvelope(State.MatchId,
                $"fixture-{++action}", State.Revision, command));
        Assert.That(result.Accepted, Is.True, result.Reason.ToString());
    }
}
```

- [ ] **Step 4: Implement state-specific command matching**

`EvaluatePlayerCommand` returns `UATutorialCommandDecision.Allow()` only for the exact command shape required by the current step. Use type checks plus instance id, target zone and target phase checks; do not reimplement costs.

For example:

```csharp
private UATutorialCommandDecision EvaluatePlayFirstEnergy(
    MatchCommand command, PlayerSnapshot snapshot)
{
    string target = FirstLocalCard(snapshot, CardZone.Hand,
        UATutorialDeckOrder.Eva069);
    return command is PlayCharacterCommand play &&
           play.HandInstanceId == target &&
           play.TargetZone == CardZone.EnergyLine
        ? UATutorialCommandDecision.Allow()
        : UATutorialCommandDecision.Deny(
            "Follow the highlighted step.");
}
```

`ObserveAcceptedSnapshot` advances only when its authoritative predicate is true. For example, `PlayFirstEnergy` requires local Energy Line to contain `EVA-1-069C`, AP to be 0, and phase to remain Main. Never advance based on an attempted command alone.

- [ ] **Step 5: Run tests and verify GREEN**

Run the Task 1 EditMode command.

Expected: director tests pass; the full MatchCore assembly remains green.

- [ ] **Step 6: Commit Task 2**

```powershell
git add -- 'Assets/Script/Network/Domain/Tutorial/UATutorialStep.cs' 'Assets/Script/Network/Domain/Tutorial/UATutorialDirector.cs' 'Assets/Tests/EditMode/UATutorialDirectorTests.cs'
git commit -m "feat: add tutorial lesson director"
```

---

### Task 3: Fixed Opponent and Complete MatchCore Tutorial Script

**Files:**
- Create: `Assets/Script/Network/Domain/Tutorial/UATutorialOpponent.cs`
- Create: `Assets/Tests/EditMode/UATutorialScenarioTests.cs`

**Interfaces:**
- Consumes: authoritative `MatchState` and `UATutorialStep`.
- Produces: `MatchCommand NextCommand(MatchState state, UATutorialStep step)`; returns `null` only when waiting for the player or when complete.

- [ ] **Step 1: Write one end-to-end core acceptance test**

The test must use `MatchCommandProcessor`, never call engine helpers after setup, and submit unique action ids with the current revision. It must run this exact sequence:

```csharp
Submit(0, new DecideMulliganCommand(false));
Submit(1, new DecideMulliganCommand(false));
Submit(0, new DecideExtraDrawCommand(false));
Submit(0, new AdvancePhaseCommand());
Submit(0, new PlayCharacterCommand(PlayerHand(
    UATutorialDeckOrder.Eva069),
    CardZone.EnergyLine));
Submit(0, new SelectPhaseCommand(UAPhase.End));

RunOpponentUntilPlayerInput();

Submit(0, new DecideExtraDrawCommand(false));
Submit(0, new MoveCardsCommand(new[]
{
    new MoveSelection(PlayerEnergy(UATutorialDeckOrder.Eva069),
        CardZone.FrontLine)
}));
Submit(0, new AdvancePhaseCommand());
Submit(0, new PlayCharacterCommand(PlayerHand(
    UATutorialDeckOrder.Eva069),
    CardZone.EnergyLine));
Submit(0, new AdvancePhaseCommand());
Submit(0, new DeclareAttackCommand(PlayerFront(
    UATutorialDeckOrder.Eva069)));
Submit(1, new PassBlockCommand());
Submit(0, SelectOpponentLife(UATutorialDeckOrder.Eva069));
Submit(0, new SelectPhaseCommand(UAPhase.End));

RunOpponentUntilPlayerInput();
Submit(0, new PassBlockCommand());
RunOpponentUntilPlayerInput();
Submit(0, new BeginBlockSelectionCommand());
Submit(0, new DeclareBlockCommand(PlayerFront(
    UATutorialDeckOrder.Eva069)));
```

Final assertions:

```csharp
Assert.That(state.Player(0).Outside.Any(card =>
    card.Definition.CardId == UATutorialDeckOrder.Eva069), Is.True);
Assert.That(state.Player(0).Hand.Any(card =>
    card.Definition.CardId == UATutorialDeckOrder.Eva074), Is.True,
    "The fixed Draw Trigger draw must enter the player's hand.");
Assert.That(director.CurrentStep, Is.EqualTo(UATutorialStep.Complete));
Assert.That(allResults.All(result => result.Accepted), Is.True);
```

Define the test helpers in `UATutorialScenarioTests.cs`; each helper reads the current authoritative state so it cannot accidentally reuse a stale instance id:

```csharp
private readonly MatchCommandProcessor processor = new();
private readonly List<CommandResult> allResults = new();
private MatchState state;
private UATutorialDirector director;
private UATutorialOpponent opponent;
private int action;

private void Submit(int seat, MatchCommand command)
{
    CommandResult result = processor.Process(state, new PlayerId(seat),
        new MatchCommandEnvelope(state.MatchId, $"tutorial-{++action}",
            state.Revision, command));
    allResults.Add(result);
    Assert.That(result.Accepted, Is.True, result.Reason.ToString());
    director.ObserveAcceptedSnapshot(PlayerSnapshotBuilder.Build(
        state, new PlayerId(0)));
}

private string PlayerHand(string cardId) => state.Player(0).Hand
    .First(card => card.Definition.CardId == cardId).TopInstanceId;

private string PlayerEnergy(string cardId) => state.Player(0).EnergyLine
    .First(card => card.Definition.CardId == cardId).TopInstanceId;

private string PlayerFront(string cardId) => state.Player(0).FrontLine
    .First(card => card.Definition.CardId == cardId).TopInstanceId;

private MatchCommand SelectOpponentLife(string cardId)
{
    EffectSessionState session = state.PendingEffectSession;
    string instanceId = state.Player(1).Life.First(card =>
        card.Definition.CardId == cardId).TopInstanceId;
    int index = session.CandidateInstanceIds.ToList().IndexOf(instanceId);
    Assert.That(index, Is.GreaterThanOrEqualTo(0));
    return new SelectLifeCardsCommand(session.Id,
        new[] { session.CandidateTokens[index] });
}

private void RunOpponentUntilPlayerInput()
{
    MatchCommand command;
    while ((command = opponent.NextCommand(state,
               director.CurrentStep)) != null)
        Submit(1, command);
}
```

- [ ] **Step 2: Run MatchCore tests and verify RED**

Use the Task 1 EditMode command.

Expected: compiler failure for missing `UATutorialOpponent`.

- [ ] **Step 3: Implement the deterministic opponent command table**

Use current turn, phase, pending decision, pending attack and board zones to return one command at a time. Required commands are:

```csharp
private static MatchCommand FirstTurn(MatchState state)
{
    PlayerMatchState opponent = state.Player(1);
    if (state.PendingDecision?.Kind == DecisionKind.ExtraDraw)
        return new DecideExtraDrawCommand(false);
    if (state.Phase == UAPhase.Move)
        return new AdvancePhaseCommand();
    if (state.Phase == UAPhase.Main &&
        !Has(opponent.FrontLine, UATutorialDeckOrder.Eva074))
        return new PlayCharacterCommand(
            Hand(opponent, UATutorialDeckOrder.Eva074),
            CardZone.FrontLine);
    if (state.Phase == UAPhase.Main &&
        !Has(opponent.EnergyLine, UATutorialDeckOrder.Eva069))
        return new PlayCharacterCommand(
            Hand(opponent, UATutorialDeckOrder.Eva069),
            CardZone.EnergyLine);
    return new AdvancePhaseCommand();
}
```

The second-turn table must: decline Extra Draw, move 069 to Front, advance to Attack, attack first with 069, select the player's `EVA-1-084C` Life using the host-only `CandidateInstanceIds`／`CandidateTokens` mapping, then attack with 074. It returns `null` while awaiting the player's Pass Block or Declare Block.

- [ ] **Step 4: Run the full MatchCore suite and verify GREEN**

Use the Task 1 command.

Expected: the full scripted test finishes at `Complete`; all submitted commands are accepted.

- [ ] **Step 5: Commit Task 3**

```powershell
git add -- 'Assets/Script/Network/Domain/Tutorial/UATutorialOpponent.cs' 'Assets/Tests/EditMode/UATutorialScenarioTests.cs'
git commit -m "feat: add fixed tutorial opponent script"
```

---

### Task 4: Tutorial Match Host and Authoritative Unity Binding

**Files:**
- Create: `Assets/Script/Network/Presentation/Tutorial/UATutorialMatchHost.cs`
- Create: `Assets/Tests/PlayMode/UATutorialMatchHostTests.cs`

**Interfaces:**
- Consumes: ordered `MatchState`, `UATutorialDirector`, `UATutorialOpponent`, `UABattlePresenter`, `UAInputCommandAdapter`, `UAEffectSessionPresenter`.
- Produces: `SubmitPlayer(MatchCommand)`, `ContinueLesson()`, `RetryCurrentStep()`, `SetPaused(bool)`, `Tick(bool presentationReady)`, `ViewChanged`, `FeedbackRequested`, `LastSnapshot`.

Use these constructors so the production owner and test fake share the same host logic:

```csharp
public UATutorialMatchHost(
    MatchState state,
    UABattlePresenter presenter,
    UAInputCommandAdapter inputAdapter,
    UAEffectSessionPresenter effectPresenter,
    UAInMemoryMatchHost inMemoryHost)

internal UATutorialMatchHost(
    MatchState state,
    UATutorialDirector director,
    UATutorialOpponent opponent,
    IUATutorialBattleView view,
    Action<Action<MatchCommand>> configureCommandSink)
```

Events are `Action<UATutorialViewState> ViewChanged`, `Action<string> FeedbackRequested`, and `Action<RejectReason> CommandRejected`.

- [ ] **Step 1: Write failing host tests**

Tests must prove:

1. construction disables the scene `UAInMemoryMatchHost` and configures local seat 0;
2. denied player command does not increment revision and raises feedback;
3. accepted command publishes events then the new Snapshot;
4. opponent submits at most one command per `Tick`;
5. `presentationReady == false` prevents opponent commands;
6. third rejection requests recovery UI;
7. system rejection sets `Failed` and stops further commands.
8. `SetPaused(true)` disables both player and opponent actions until resumed.

Use a small `IUATutorialBattleView` fake instead of instantiating the entire Battle scene. Define the interface in the host file:

```csharp
public interface IUATutorialBattleView
{
    bool AllowsInteraction { get; }
    void ConfigureLocalPlayer(PlayerId player);
    void ApplyEvents(IReadOnlyList<MatchEvent> events);
    void ApplySnapshot(PlayerSnapshot snapshot, bool recovery);
    void SetInteractionEnabled(bool enabled);
}
```

- [ ] **Step 2: Run Networking PlayMode tests and verify RED**

Run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
```

Expected: compiler failure for missing Tutorial Host and view interface.

- [ ] **Step 3: Implement atomic player submission**

The host must gate before constructing the envelope and process only once:

```csharp
public void SubmitPlayer(MatchCommand command)
{
    UATutorialCommandDecision gate = director.EvaluatePlayerCommand(
        command, LastSnapshot);
    if (!gate.Allowed)
    {
        FeedbackRequested?.Invoke(gate.Feedback);
        return;
    }

    CommandResult result = Submit(new PlayerId(0), command, "player");
    if (!result.Accepted)
    {
        director.NotifyRejected();
        CommandRejected?.Invoke(result.Reason);
        Publish(Array.Empty<MatchEvent>(), recovery: true);
        return;
    }
    director.ObserveAcceptedSnapshot(LastSnapshot);
}
```

`Submit` must use `state.Revision` immediately before processing, unique monotonic action ids, publish events before Snapshot, and never retry an accepted command.

- [ ] **Step 4: Implement one-command opponent ticking and adapters**

`Tick` exits when disposed, Tutorial complete/failed, presentation is not ready, or the Director is waiting for player input. Otherwise obtain exactly one opponent command and submit it. Add private adapters for real `UABattlePresenter`／`UAEffectSessionPresenter`／`UAInputCommandAdapter` without changing their normal network binding.

`ContinueLesson` calls `director.TryContinue(LastSnapshot)` and republishes `ViewChanged`. `RetryCurrentStep` calls `director.RetryStep()`, republishes a recovery Snapshot and view, but never rewinds MatchState. `SetPaused` updates both adapter and effect-presenter interaction availability and prevents `Tick` from submitting system commands.

- [ ] **Step 5: Run Networking PlayMode tests and verify GREEN**

Use the Task 4 command.

Expected: Host tests pass and existing Networking PlayMode tests remain green.

- [ ] **Step 6: Commit Task 4**

```powershell
git add -- 'Assets/Script/Network/Presentation/Tutorial/UATutorialMatchHost.cs' 'Assets/Tests/PlayMode/UATutorialMatchHostTests.cs'
git commit -m "feat: bind tutorial to authoritative battle flow"
```

---

### Task 5: Main Menu Entry and Tutorial Bootstrap Runtime

**Files:**
- Modify: `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`
- Modify: `Assets/Script/UI/UAMainMenuUI.cs`
- Modify: `Assets/Script/Editor/UAMainMenuSceneBuilder.cs`
- Create: `Assets/Script/Network/Presentation/Tutorial/UATutorialBootstrapUI.cs`
- Create: `Assets/Script/UATutorialBootstrapRuntimeOwner.cs`
- Modify: `Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs`
- Create: `Assets/Tests/PlayMode/UATutorialBootstrapRuntimeOwnerTests.cs`

**Interfaces:**
- Produces: `UAMainMenuUI.TutorialSceneName == "UA Tutorial Bootstrap"`.
- Produces: runtime owner that validates resources, creates ordered MatchState, loads `UA Battle Zone`, binds Task 4 Host, restarts, and exits.

- [ ] **Step 1: Add failing menu and bootstrap tests**

Extend menu navigation test:

```csharp
tutorialButton.onClick.Invoke();
Assert.That(loaded, Is.EqualTo("UA Tutorial Bootstrap"));
```

Add bootstrap tests with injected delegates to verify:

- valid production-like deck calls `MatchSetupEngine.CreateOrdered` and loads `UA Battle Zone`;
- invalid or missing resources show `Tutorial could not be prepared.` and do not load Battle;
- `RestartTutorial()` rebuilds a fresh revision-zero setup and reloads Battle;
- `ExitToMainMenu()` disposes Host/owner and loads `UA Main Menu`.

Because the owner belongs to predefined `Assembly-CSharp` while PlayMode tests use an asmdef, locate it with `Type.GetType("UATutorialBootstrapRuntimeOwner, Assembly-CSharp", true)` and invoke its internal test configuration through reflection, following the existing `UANetworkBootstrapTests` owner-test pattern. Do not add an assembly reference cycle.

- [ ] **Step 2: Run Editor and PlayMode tests and verify RED**

Run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
```

Expected: missing Tutorial scene constant, button field and bootstrap runtime types.

- [ ] **Step 3: Add the sixth Main Menu action**

In `UAMainMenuUI`, add:

```csharp
public const string TutorialSceneName = "UA Tutorial Bootstrap";
[SerializeField] private Button tutorialButton;
```

Require it in `WireControls` and bind `tutorialButton.onClick` to `loadScene(TutorialSceneName)`. In the builder use the existing Bootstrap-like button style and positions `230, 150, 70, -10, -90, -170` for Play, Tutorial, Online battle, Deck builder, Settings, Exit. Update exact button count from 5 to 6.

- [ ] **Step 4: Add Tutorial scene path to build order**

Add:

```csharp
public const string TutorialBootstrapScenePath =
    "Assets/Scenes/UA/UA Tutorial Bootstrap.unity";
```

Place it after `SettingsScenePath` and before network scenes in `Paths`.

- [ ] **Step 5: Implement Bootstrap UI and owner**

`UATutorialBootstrapUI` exposes `ShowPreparing()`, `ShowFailure(string)`, and `BindBack(Action)`. Exact default strings:

- title: `Preparing Tutorial`
- preparing: `Loading the fixed EVA lesson…`
- failure: `Tutorial could not be prepared.`
- button: `Back`

`UATutorialBootstrapRuntimeOwner.Start` must load restrictions, load the deck, call `DeckValidator.Validate`, arrange both player decks, create the ordered MatchState, submit both Keep commands and player 0 `DecideExtraDraw(false)`, subscribe to `SceneManager.sceneLoaded`, call `DontDestroyOnLoad`, then load `UA Battle Zone`. On Battle load, find the three existing battle presentation components, disable `UAInMemoryMatchHost`, create Task 4 Host, and bind restart/exit delegates.

- [ ] **Step 6: Run focused tests and verify GREEN**

Run both Task 5 commands.

Expected: menu and bootstrap tests pass; existing build order tests are updated to include the Tutorial scene.

- [ ] **Step 7: Commit Task 5**

```powershell
git add -- 'Assets/CardContent/Editor/CardContentBuildSceneOrder.cs' 'Assets/Script/UI/UAMainMenuUI.cs' 'Assets/Script/Editor/UAMainMenuSceneBuilder.cs' 'Assets/Script/Network/Presentation/Tutorial/UATutorialBootstrapUI.cs' 'Assets/Script/UATutorialBootstrapRuntimeOwner.cs' 'Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs' 'Assets/Tests/PlayMode/UATutorialBootstrapRuntimeOwnerTests.cs'
git commit -m "feat: add tutorial menu and bootstrap flow"
```

---

### Task 6: Spotlight, Coach Card, Hint, Pause, Recovery, and Summary

**Files:**
- Create: `Assets/Script/Network/Presentation/Tutorial/UATutorialSpotlight.cs`
- Create: `Assets/Script/Network/Presentation/Tutorial/UATutorialTargetResolver.cs`
- Create: `Assets/Script/Network/Presentation/Tutorial/UATutorialOverlayUI.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Script/UATutorialBootstrapRuntimeOwner.cs`
- Create: `Assets/Tests/PlayMode/UATutorialOverlayUITests.cs`

**Interfaces:**
- Produces: `UABattlePresenter.TryGetCardRect(string presentationKey, out RectTransform)`.
- Produces: `UATutorialTargetResolver.Resolve(UATutorialViewState, UABattlePresenter)`.
- Produces: `UATutorialOverlayUI.Render(UATutorialViewState, RectTransform target)`.
- Produces: events `ContinueRequested`, `ResumeRequested`, `RetryRequested`, `RestartRequested`, `ExitRequested`, `PlayAgainRequested`.

- [ ] **Step 1: Write failing UI behavior tests**

Test exact requirements:

```csharp
[UnityTest]
public IEnumerator HintAppearsAfterSixSecondsWithoutValidAction()
{
    overlay.ConfigureClock(() => now);
    overlay.Render(new UATutorialViewState(
        lessonNumber: 3,
        lessonCount: 8,
        title: "AP and Energy",
        body: "Play this card to your Energy Line.",
        hint: "Need a hint? Look for the highlighted card.",
        targetKind: UATutorialTargetKind.HandCard,
        targetInstanceId: "p0-c0",
        inputBlocked: false,
        showContinue: false,
        showRecovery: false,
        showPause: false,
        showSummary: false), target);
    now = 5.9f;
    overlay.Tick();
    Assert.That(hint.gameObject.activeSelf, Is.False);
    now = 6.0f;
    overlay.Tick();
    Assert.That(hint.text,
        Is.EqualTo("Need a hint? Look for the highlighted card."));
    yield return null;
}
```

Also test:

- four blockers surround but do not overlap the target rect;
- click on any shaded blocker emits `Follow the highlighted step.` and no battle command;
- `NotifyValidAction` resets the six-second timer;
- system view blocks all battle input and shows `Opponent is taking a turn…`;
- Escape opens exactly Resume／Restart／Exit;
- recovery and fatal system error show the approved buttons;
- Summary shows `Tutorial Complete`, `Play Again`, `Return to Main Menu`;
- 1920×1080、1600×900 and 1280×720 keep coach card inside safe bounds.

- [ ] **Step 2: Run Networking PlayMode tests and verify RED**

Use the Task 4 PlayMode command.

Expected: missing overlay and spotlight types.

- [ ] **Step 3: Expose a read-only card Rect lookup**

Add to `UABattlePresenter` only:

```csharp
public bool TryGetCardRect(string presentationKey, out RectTransform rect)
{
    rect = null;
    if (string.IsNullOrWhiteSpace(presentationKey) ||
        !visuals.TryGetValue(presentationKey, out GameObject visual) ||
        visual == null)
        return false;
    rect = visual.transform as RectTransform;
    return rect != null;
}
```

This method must not expose hidden identity or alter visual ownership.

- [ ] **Step 4: Implement the four-panel spotlight**

Convert the target world corners into the overlay root's local space. Position Left, Right, Top and Bottom blocker Images around the hole, expand the focus border by 8 px, and clamp the coach card to a 24 px safe margin. When target is null, stretch one blocker over the full screen and hide the border.

- [ ] **Step 5: Implement target resolution without scene searches per frame**

`UATutorialTargetResolver` receives serialized references for Continue, phase bar, Energy Line, Front Line, Next phase, opponent Life and Pass Block. For `HandCard`／`LocalFrontCard`, build `"instance:" + view.TargetInstanceId` and call `presenter.TryGetCardRect`. Return null only for `None` or while a just-rebuilt card visual is unavailable; Host retries rendering on the next accepted Snapshot or frame.

- [ ] **Step 6: Implement Overlay state rendering and runtime binding**

`Render` must set exact English title/body/hint from `UATutorialViewState`, set `Tutorial {LessonNumber} / 8`, show only controls valid for the state, and call `NotifyValidAction` whenever the Director advances. `Tick` uses an injected clock in tests and `Time.unscaledTime` in production. Escape is ignored while fatal/summary is visible; otherwise it toggles Pause.

Extend `UATutorialBootstrapRuntimeOwner.HandleSceneLoaded` to require one Overlay and one Target Resolver, render every Host `ViewChanged`, route Continue／Retry／Restart／Exit／Play Again back to Director or owner, and use `host.Tick(presenter.AllowsInteraction && !overlay.IsBlockingModalVisible)` from `Update`.

The view callback must resolve and render in one place:

```csharp
host.ViewChanged += view => overlay.Render(
    view, targetResolver.Resolve(view, presenter));
host.FeedbackRequested += overlay.ShowFeedback;
```

- [ ] **Step 7: Run UI tests and verify GREEN**

Use the Task 4 PlayMode command.

Expected: all new UI tests and existing presenter tests pass.

- [ ] **Step 8: Commit Task 6**

```powershell
git add -- 'Assets/Script/Network/Presentation/Tutorial/UATutorialSpotlight.cs' 'Assets/Script/Network/Presentation/Tutorial/UATutorialTargetResolver.cs' 'Assets/Script/Network/Presentation/Tutorial/UATutorialOverlayUI.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/UATutorialBootstrapRuntimeOwner.cs' 'Assets/Tests/PlayMode/UATutorialOverlayUITests.cs'
git commit -m "feat: add tutorial spotlight and coach overlay"
```

---

### Task 7: Tutorial Scene Builder and Build Verifier

**Files:**
- Create: `Assets/Script/Editor/UATutorialSceneBuilder.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Create: `Assets/Script/Editor/Tests/UATutorialSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`
- Generate: `Assets/Scenes/UA/UA Tutorial Bootstrap.unity`
- Regenerate: `Assets/Scenes/UA/UA Main Menu.unity`
- Regenerate: `Assets/Scenes/UA/UA Battle Zone.unity`
- Modify: `ProjectSettings/EditorBuildSettings.asset`

**Interfaces:**
- Produces: menu command `FYP/UA/Build Tutorial Scene`.
- Produces: `BuildTwiceAndValidate()` with byte-identical second build.
- Produces: verifier methods for Tutorial Bootstrap and Battle overlay.

- [ ] **Step 1: Record existing dirty scene diffs before generation**

Run:

```powershell
git status --short
git diff -- 'Assets/Scenes/UA/UA Main Menu.unity' 'Assets/Scenes/UA/UA Battle Zone.unity' 'ProjectSettings/EditorBuildSettings.asset'
```

Save the output in the task notes. Do not discard any existing user change; if generated output overlaps a manual change, stop and reconcile it explicitly.

- [ ] **Step 2: Write failing builder/verifier tests**

Tests must require:

- exactly one `UATutorialBootstrapRuntimeOwner`, `UATutorialBootstrapUI`, `UACardDatabase`, Canvas and EventSystem in Bootstrap;
- exactly one Tutorial overlay, four blocker Images, one coach card, one Pause modal and one Summary modal in Battle;
- all serialized references non-null;
- exact English default strings;
- Bootstrap overlay initially preparing; Battle Tutorial overlay initially inactive;
- complete exact build order with Tutorial scene;
- two builds produce byte-identical YAML.

- [ ] **Step 3: Run Editor tests and verify RED**

Run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode
```

Expected: builder/verifier tests fail because the Tutorial scene and hierarchy do not exist.

- [ ] **Step 4: Implement idempotent Bootstrap scene generation**

Create a new empty scene, Bootstrap-style dark background and centered panel, exact strings from Task 5, Back button, database object and owner. Bind `Eva Red.json`, restriction snapshot and database using `SerializedObject`. Save to `CardContentBuildSceneOrder.TutorialBootstrapScenePath`.

- [ ] **Step 5: Implement idempotent Battle overlay wiring**

Open the existing Battle scene; find its single Canvas and presenter. Find-or-create one `Tutorial Overlay` root, four blockers, focus border, coach card, progress/title/body/hint, Continue, Pause, Recovery and Summary controls. Attach exactly one `UATutorialSpotlight` and `UATutorialOverlayUI`, bind all references, put the root last, and leave it inactive.

- [ ] **Step 6: Extend verifier and generate scenes twice**

Run the builder through Unity:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityEditor.ps1 -ExecuteMethod FYP.UA.Editor.UATutorialSceneBuilder.BuildTwiceAndValidate
```

Expected: exit 0 and log contains `UA Tutorial repeated build and validation passed.`

- [ ] **Step 7: Run Editor tests and inspect generated diffs**

Run the Task 7 EditMode command, then:

```powershell
git diff --check
git diff --stat
git diff -- 'Assets/Scenes/UA/UA Tutorial Bootstrap.unity' 'Assets/Scenes/UA/UA Main Menu.unity' 'Assets/Scenes/UA/UA Battle Zone.unity' 'ProjectSettings/EditorBuildSettings.asset'
```

Expected: tests pass; no duplicate hierarchy, missing reference, Chinese player text or unrelated scene drift.

- [ ] **Step 8: Commit Task 7**

```powershell
git add -- 'Assets/Script/Editor/UATutorialSceneBuilder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UATutorialSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Scenes/UA/UA Tutorial Bootstrap.unity' 'Assets/Scenes/UA/UA Tutorial Bootstrap.unity.meta' 'Assets/Scenes/UA/UA Main Menu.unity' 'Assets/Scenes/UA/UA Battle Zone.unity' 'ProjectSettings/EditorBuildSettings.asset'
git commit -m "feat: build and verify tutorial scenes"
```

---

### Task 8: Full Tutorial PlayMode Acceptance and Recovery Paths

**Files:**
- Create: `Assets/Tests/PlayMode/UATutorialFullFlowTests.cs`
- Modify only when an acceptance assertion identifies a defect: the single Task 1–7 runtime file that owns the failed behavior.

**Interfaces:**
- Consumes all prior task interfaces.
- Produces one automated acceptance path from Bootstrap to Summary plus restart/exit coverage.

- [ ] **Step 1: Write the full failing PlayMode flow**

Load `UA Tutorial Bootstrap`, wait for Battle, then drive the same UI actions a player uses. Assert after every action:

1. correct English coach text and `Tutorial n / 8`;
2. only the intended target remains interactable;
3. Snapshot revision increases only after a legal command;
4. system turn locks input and eventually returns control;
5. player normal draw is 085, Trigger draw is 074;
6. Draw Trigger Life is 084;
7. the BP 1000 blocker enters Outside after blocking BP 2000;
8. Summary appears without a Match Result popup;
9. Restart returns to the same starting hand/Life/draw order;
10. Exit loads `UA Main Menu` and destroys the persistent Tutorial owner.

- [ ] **Step 2: Add explicit wrong-input and fatal-system cases**

Before every legal player action, send one different command through the configured adapter. Assert revision unchanged and feedback equals `Follow the highlighted step.`. Inject three processor rejections to verify Recovery, then inject an opponent rejection to verify `Tutorial cannot continue.` exposes only Restart and Exit.

- [ ] **Step 3: Run Networking PlayMode tests and verify the new tests fail for a real missing behavior**

Use the Task 4 command.

Expected: the test should pass using the contracts delivered by Tasks 1–7. Any failure blocks this task and must identify a specific wiring, state or timing defect; do not weaken assertions to make it green.

- [ ] **Step 4: Fix only the responsible boundary and rerun**

Allowed minimal corrections are limited to the owning boundary: wait for `presenter.AllowsInteraction` before opponent command, refresh target rect after card visual rebuild, or publish Director view after recovery Snapshot. Do not add sleeps, direct MatchState writes or test-only production branches.

- [ ] **Step 5: Run PlayMode acceptance to GREEN**

Use the Task 4 command.

Expected: complete Tutorial acceptance, restart, exit and recovery tests pass.

- [ ] **Step 6: Commit Task 8**

```powershell
git add -- 'Assets/Tests/PlayMode/UATutorialFullFlowTests.cs'
git add -- 'Assets/Script/Network/Domain/Tutorial' 'Assets/Script/Network/Presentation/Tutorial' 'Assets/Script/UATutorialBootstrapRuntimeOwner.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs'
git commit -m "test: cover complete EVA tutorial flow"
```

Before committing, run `git diff --cached --name-only` and unstage any unchanged or unrelated path; the second `git add` is only for a production correction actually made in Step 4.

---

### Task 9: Regression Verification and Delivery Evidence

**Files:**
- Create: `docs/testing/ua-tutorial-acceptance-checklist.md`
- Modify: `.superpowers/sdd/progress.md` only if this repository's active workflow requires it.

**Interfaces:**
- Produces reproducible manual checklist and final test evidence.

- [ ] **Step 1: Create the manual acceptance checklist**

Document exact navigation and expected English copy for all eight lessons, the fixed cards (`069`, `074`, `084`, `085`), wrong clicks, six-second Hint, Esc menu, Restart reproducibility, Summary, 1920×1080／1600×900／1280×720, and exit to Main Menu.

- [ ] **Step 2: Run focused MatchCore EditMode regression**

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests
```

Expected: exit 0; no new failures.

- [ ] **Step 3: Run Networking PlayMode regression**

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
```

Expected: exit 0; all Tutorial, LAN, Online binding and Battle presentation tests pass.

- [ ] **Step 4: Run Editor builder/verifier regression**

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityEditor.ps1 -ExecuteMethod FYP.UA.Editor.UATutorialSceneBuilder.BuildTwiceAndValidate
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityEditor.ps1 -ExecuteMethod FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate
```

Expected: both commands exit 0 and Build Settings remain in exact required order.

- [ ] **Step 5: Run broader EditMode regression and classify only pre-existing failures**

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode
```

Expected: no Tutorial-caused failure. Any known Card Content fixture or scene assertion baseline failure must be compared with the recorded pre-implementation baseline and reported separately.

- [ ] **Step 6: Inspect scope and player-visible language**

```powershell
git diff --check
git status --short
rg -n "[\p{Han}]" Assets/Script/Network/Presentation/Tutorial Assets/Script/UATutorialBootstrapRuntimeOwner.cs Assets/Script/Editor/UATutorialSceneBuilder.cs
```

Expected: no whitespace errors; no Chinese player-facing Tutorial string; unrelated dirty files remain unstaged.

- [ ] **Step 7: Commit delivery evidence**

```powershell
git add -- 'docs/testing/ua-tutorial-acceptance-checklist.md'
git commit -m "docs: add EVA tutorial acceptance checklist"
```

Do not commit generated test result XML files or the uncommitted research note unless the user separately approves them.
