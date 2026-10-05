# 对局内抽卡动画实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 为所有对局内权威抽卡加入约 1.5 秒/张的牌库飞向手牌动画，本地牌中途翻面、对手牌保持卡背，并在动画结束后才显示最终手牌与相关 Panel。

**Architecture:** 新增纯快照比较器 `UADrawAnimationPlanner`，将“牌库减少且手牌新增”转换为 Draw cue；继续使用现有 `UACombatAnimationController` 的单一队列、代理、fallback 与取消生命周期。`UABattlePresenter` 在 reconcile 后准备 Draw 代理、暂时隐藏新增手牌，并用序列身份守卫延后 ExtraDraw 与 Effect Session Panel；领域层、网络层和 `DrawTop` 保持不变。

**Tech Stack:** Unity 6、C#、IEnumerator coroutine、Unity UI/TMP、Unity Test Framework、NUnit、PowerShell 构建脚本。

## Global Constraints

- 覆盖通常抽卡、AP 额外抽卡、Trigger 抽卡与卡牌效果抽卡。
- 不播放初始手牌、换手、首次快照或重连恢复的抽卡动画。
- 本地玩家抽卡中途翻面显示卡图；对手抽卡始终显示卡背。
- 多张抽卡逐张播放，每张总时长约 1.5 秒。
- 最终手牌与该快照带来的 ExtraDraw/Effect Session Panel 必须在动画之后出现。
- 缺少代理时必须显示 `DRAW!` fallback 并等待约 1.5 秒。
- 不修改 `MatchSetupEngine.DrawTop`、领域状态、网络命令、回合流程或结算规则。
- 所有设计、进度与完成报告使用中文。
- 不暂存 `.superpowers/sdd/`、`Assets/AddressableAssetsData/link.xml*` 或测试生成 XML。
- 部署必须保护 `D:\FYP\Cards` 与 `D:\FYP\FYP.zip`。

---

## 文件结构

- Create `Assets/Script/Network/Presentation/UADrawAnimationPlanner.cs`：只比较相邻快照并产生 Draw cue，不访问 Unity 场景对象。
- Modify `Assets/Script/Network/Presentation/UACombatAnimationController.cs`：加入 Draw cue 元数据、1.5 秒弧线/翻面演出、逐 cue 完成通知与 fallback。
- Modify `Assets/Script/Network/Presentation/UABattlePresenter.cs`：在 reconcile 后准备 Draw 动画、隐藏新增手牌、延后并恢复最新 Panel。
- Modify `Assets/Tests/PlayMode/UACombatAnimationTests.cs`：覆盖 Planner、Draw 控制器、fallback、翻面和逐张队列。
- Modify `Assets/Tests/PlayMode/UABattlePresenterTests.cs`：覆盖真实 Presenter 的手牌隐藏、Panel 时序、cancel/recovery 与最新快照语义。
- Unity 自动生成并提交 `Assets/Script/Network/Presentation/UADrawAnimationPlanner.cs.meta`。

### Task 1：以 TDD 建立纯快照 Draw Planner

**Files:**
- Create: `Assets/Script/Network/Presentation/UADrawAnimationPlanner.cs`
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs:11-45`
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`
- Test: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: `PlayerSnapshot`, `PlayerStateSnapshot.Deck.Count`, `PlayerStateSnapshot.Hand.Cards`, `CardSnapshot.InstanceId`, `CardSnapshot.BackToken`、`CardSnapshot.Slot`。
- Produces: `UADrawAnimationPlanner.Build(PlayerSnapshot previous, PlayerSnapshot current, PlayerId viewer) -> IReadOnlyList<UACombatAnimationCue>`。
- Produces: Draw cue 的 `DestinationKey` 与 `RevealDestinationFace`，供 Task 2 与 Task 3 使用。

- [ ] **Step 1：添加会失败的 Planner 测试**

在 `UACombatAnimationTests` 中加入以下四类测试，并在测试文件底部加入独立的 `DrawSnapshot`、`DrawPlayer`、`HandCard` helper，避免改动现有战斗 helper 的参数顺序：

```csharp
[Test]
public void LocalDeckDecreaseAndNewHandCardProducesFaceUpDrawCue()
{
    CardSnapshot existing = HandCard("old", null, 0, 0);
    CardSnapshot drawn = HandCard("drawn", null, 0, 1);
    PlayerSnapshot before = DrawSnapshot(1,
        DrawPlayer(0, 20, existing), DrawPlayer(1, 20));
    PlayerSnapshot after = DrawSnapshot(2,
        DrawPlayer(0, 19, existing, drawn), DrawPlayer(1, 20));

    UACombatAnimationCue cue = UADrawAnimationPlanner.Build(
        before, after, new PlayerId(0)).Single();

    Assert.That(cue.Type, Is.EqualTo(UACombatAnimationCueType.Draw));
    Assert.That(cue.SourceKeys,
        Is.EqualTo(new[] { "deck-back:0", "instance:drawn" }));
    Assert.That(cue.DestinationKey, Is.EqualTo("instance:drawn"));
    Assert.That(cue.RevealDestinationFace, Is.True);
}

[Test]
public void OpponentMultiDrawUsesBackTokensInSlotOrder()
{
    CardSnapshot second = HandCard(null, "new-b", 1, 2);
    CardSnapshot first = HandCard(null, "new-a", 1, 1);
    PlayerSnapshot before = DrawSnapshot(4,
        DrawPlayer(0, 20), DrawPlayer(1, 20));
    PlayerSnapshot after = DrawSnapshot(5,
        DrawPlayer(0, 20), DrawPlayer(1, 18, second, first));

    UACombatAnimationCue[] cues = UADrawAnimationPlanner.Build(
        before, after, new PlayerId(0)).ToArray();

    Assert.That(cues.Select(item => item.DestinationKey),
        Is.EqualTo(new[] { "back:new-a", "back:new-b" }));
    Assert.That(cues.All(item => !item.RevealDestinationFace), Is.True);
}

[Test]
public void MulliganAndOtherZoneReturnDoNotProduceDrawCues()
{
    CardSnapshot returned = HandCard("returned", null, 0, 0);
    PlayerSnapshot mulliganBefore = DrawSnapshot(1,
        DrawPlayer(0, 20), DrawPlayer(1, 20),
        new PendingDecisionSnapshot(DecisionKind.Mulligan, new PlayerId(0)));
    PlayerSnapshot mulliganAfter = DrawSnapshot(2,
        DrawPlayer(0, 13, returned), DrawPlayer(1, 20),
        new PendingDecisionSnapshot(DecisionKind.Mulligan, new PlayerId(1)));
    Assert.That(UADrawAnimationPlanner.Build(mulliganBefore,
        mulliganAfter, new PlayerId(0)), Is.Empty);

    PlayerStateSnapshot zoneBefore = DrawPlayer(0, 20,
        outside: new ZoneSnapshot(1, new[] { returned }));
    PlayerSnapshot returnBefore = DrawSnapshot(3, zoneBefore,
        DrawPlayer(1, 20));
    PlayerSnapshot returnAfter = DrawSnapshot(4,
        DrawPlayer(0, 19, returned), DrawPlayer(1, 20));
    Assert.That(UADrawAnimationPlanner.Build(returnBefore,
        returnAfter, new PlayerId(0)), Is.Empty);
}

[Test]
public void FirstRecoveryEquivalentOrInvalidSnapshotProducesNoDrawCue()
{
    PlayerSnapshot snapshot = DrawSnapshot(2,
        DrawPlayer(0, 19, HandCard("drawn", null, 0, 0)),
        DrawPlayer(1, 20));
    Assert.That(UADrawAnimationPlanner.Build(null, snapshot,
        new PlayerId(0)), Is.Empty);
    Assert.That(UADrawAnimationPlanner.Build(snapshot, snapshot,
        new PlayerId(0)), Is.Empty);
    Assert.That(UADrawAnimationPlanner.Build(snapshot,
        DrawSnapshot(3, DrawPlayer(0, 18), DrawPlayer(1, 20),
            matchId: "other-match"), new PlayerId(0)), Is.Empty);
}
```

- [ ] **Step 2：运行测试并确认 RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 因 `UADrawAnimationPlanner`、`Draw` cue 和新 cue 属性尚不存在而编译失败；失败范围只能来自本任务的新测试。

- [ ] **Step 3：扩展 cue 数据但保持既有调用兼容**

在 `UACombatAnimationController.cs` 中完整替换 enum 和 cue 构造器定义；新增参数放在末尾，既有 Attack/Block/LifeDamage 调用无需修改：

```csharp
internal enum UACombatAnimationCueType
{
    Attack,
    Block,
    LifeDamage,
    Draw
}

internal sealed class UACombatAnimationCue
{
    internal UACombatAnimationCue(
        UACombatAnimationCueType type,
        PlayerId attackingPlayer,
        PlayerId defendingPlayer,
        IEnumerable<string> sourceKeys,
        string defeatedKey = null,
        string destinationKey = null,
        bool revealDestinationFace = false)
    {
        Type = type;
        AttackingPlayer = attackingPlayer;
        DefendingPlayer = defendingPlayer;
        SourceKeys = new ReadOnlyCollection<string>((sourceKeys ??
            Enumerable.Empty<string>()).Where(key =>
                !string.IsNullOrWhiteSpace(key)).Distinct(
                StringComparer.Ordinal).ToArray());
        DefeatedKey = defeatedKey;
        DestinationKey = destinationKey;
        RevealDestinationFace = revealDestinationFace;
    }

    internal UACombatAnimationCueType Type { get; }
    internal PlayerId AttackingPlayer { get; }
    internal PlayerId DefendingPlayer { get; }
    internal IReadOnlyList<string> SourceKeys { get; }
    internal string DefeatedKey { get; }
    internal string DestinationKey { get; }
    internal bool RevealDestinationFace { get; }
}
```

- [ ] **Step 4：实现纯快照 Planner**

创建 `UADrawAnimationPlanner.cs`。实现必须排除前一快照已存在于 Hand、Life、RevealedLife、FrontLine、EnergyLine、Outside 或 Removed 的卡，只让真正从隐藏牌库进入手牌的新增键参与计数：

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;

internal static class UADrawAnimationPlanner
{
    internal static IReadOnlyList<UACombatAnimationCue> Build(
        PlayerSnapshot previous,
        PlayerSnapshot current,
        PlayerId viewer)
    {
        var cues = new List<UACombatAnimationCue>();
        if (previous == null || current == null ||
            !string.Equals(previous.MatchId, current.MatchId,
                StringComparison.Ordinal) ||
            current.Revision <= previous.Revision ||
            IsMulligan(previous) || IsMulligan(current))
        {
            return cues;
        }

        foreach (PlayerStateSnapshot next in current.Players
                     .OrderBy(player => player.Id.Value))
        {
            PlayerStateSnapshot old = previous.Players.FirstOrDefault(
                player => player.Id.Value == next.Id.Value);
            if (old == null)
                continue;
            int drawCount = old.Deck.Count - next.Deck.Count;
            if (drawCount <= 0)
                continue;

            var knownHand = new HashSet<string>(old.Hand.Cards
                .Select(CardKey).Where(key => key != null),
                StringComparer.Ordinal);
            var knownOtherZones = new HashSet<string>(OtherZoneCards(old)
                .Select(CardKey).Where(key => key != null),
                StringComparer.Ordinal);
            CardSnapshot[] drawn = next.Hand.Cards
                .Where(card => CardKey(card) is string key &&
                    !knownHand.Contains(key) && !knownOtherZones.Contains(key))
                .OrderBy(card => card.Slot)
                .Take(drawCount)
                .ToArray();

            foreach (CardSnapshot card in drawn)
            {
                string destinationKey = CardKey(card);
                string deckKey = "deck-back:" + next.Id.Value;
                cues.Add(new UACombatAnimationCue(
                    UACombatAnimationCueType.Draw,
                    next.Id,
                    next.Id,
                    new[] { deckKey, destinationKey },
                    destinationKey: destinationKey,
                    revealDestinationFace: next.Id.Value == viewer.Value));
            }
        }
        return cues;
    }

    private static bool IsMulligan(PlayerSnapshot snapshot) =>
        snapshot.PendingDecision?.Kind == DecisionKind.Mulligan;

    private static IEnumerable<CardSnapshot> OtherZoneCards(
        PlayerStateSnapshot player) =>
        player.Life.Cards.Concat(player.RevealedLife.Cards)
            .Concat(player.FrontLine.Cards).Concat(player.EnergyLine.Cards)
            .Concat(player.Outside.Cards).Concat(player.Removed.Cards);

    private static string CardKey(CardSnapshot card)
    {
        if (card == null)
            return null;
        if (!string.IsNullOrWhiteSpace(card.InstanceId))
            return "instance:" + card.InstanceId;
        return string.IsNullOrWhiteSpace(card.BackToken)
            ? null
            : "back:" + card.BackToken;
    }
}
```

- [ ] **Step 5：运行测试并确认 GREEN，随后提交 Task 1**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
git diff --check
git add -- Assets/Script/Network/Presentation/UADrawAnimationPlanner.cs Assets/Script/Network/Presentation/UADrawAnimationPlanner.cs.meta Assets/Script/Network/Presentation/UACombatAnimationController.cs Assets/Tests/PlayMode/UACombatAnimationTests.cs
git commit -m "feat: plan authoritative draw animation cues"
```

Expected: 完整 Networking PlayMode 测试 0 failed；提交不包含测试 XML 或无关文件。

### Task 2：以 TDD 扩展统一动画控制器

**Files:**
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`
- Test: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: Task 1 的 Draw cue、`DestinationKey`、`RevealDestinationFace`。
- Produces: `Enqueue(..., Action<UACombatAnimationCue> onCueCompleted = null)`，每张 Draw 完成后通知 Presenter。
- Produces: `PlayDraw` 的 0.35 秒升起、0.60 秒弧线/翻面、0.55 秒缩入演出；总计 1.50 秒。

- [ ] **Step 1：添加完整路径、对手卡背、多张顺序与 fallback 的失败测试**

测试必须分别约束：完整代理路径在 1 秒前不完成、1.35–2.2 秒内完成；本地 cue 在飞行中段将移动代理 sprite 换为目标卡图；对手 cue 始终保留牌库卡背；两张 cue 的逐 cue 回调顺序与 destination key 一致；缺少任一代理时存在文字为 `DRAW!` 的 TMP 标签且同样等待约 1.5 秒。

核心断言如下：

```csharp
Assert.That(controller.IsPlaying, Is.True);
yield return new WaitForSecondsRealtime(0.8f);
Image moving = canvas.GetComponentsInChildren<Image>(true)
    .Single(image => image.name == "Combat Proxy deck-back:0");
Assert.That(moving.sprite, Is.SameAs(faceSprite));
Assert.That(completed, Is.False);

while (controller.IsPlaying && Time.realtimeSinceStartup < timeout)
    yield return null;
Assert.That(Time.realtimeSinceStartup - startedAt,
    Is.InRange(1.35f, 2.2f));
Assert.That(completedKeys, Is.EqualTo(new[] { "instance:drawn" }));
Assert.That(controller.LiveProxyCount, Is.Zero);
```

- [ ] **Step 2：运行测试并确认 RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: Draw cue 未进入 prepared sequence、没有 `PlayDraw` 与逐 cue 回调，新增测试失败。

- [ ] **Step 3：加入 Draw 时长、逐 cue 回调与队列分支**

在 Controller 中加入：

```csharp
private const float DrawLiftDuration = 0.35f;
private const float DrawFlightDuration = 0.60f;
private const float DrawSettleDuration = 0.55f;
private const float DrawTotalDuration = DrawLiftDuration +
    DrawFlightDuration + DrawSettleDuration;
```

`UACombatPreparedSequence` 新增 `Action<UACombatAnimationCue> CueCompletion`；`Enqueue` 在现有两个回调之后新增可选参数，并在每个 cue coroutine 返回后调用一次：

```csharp
internal void Enqueue(UACombatPreparedSequence sequence,
    Action onCompleted = null,
    Action onCancelled = null,
    Action<UACombatAnimationCue> onCueCompleted = null)
{
    // 保留现有空序列、inactive、入队与 runner 逻辑。
    sequence.Completion = onCompleted;
    sequence.Cancellation = onCancelled;
    sequence.CueCompletion = onCueCompleted;
    queue.Enqueue(sequence);
    if (runner == null)
        runner = StartCoroutine(PlayQueue());
}
```

在 `Prepare` 的保留条件加入 `Draw`，在 `PlayQueue` switch 加入：

```csharp
case UACombatAnimationCueType.Draw:
    yield return PlayDraw(cue);
    break;
```

并在 switch 后加入：

```csharp
current.CueCompletion?.Invoke(cue.Cue);
```

`TakeCompletion` 与 `TakeCancellation` 都必须清除 `CueCompletion`，防止取消后的 stale 回调。

- [ ] **Step 4：实现 1.5 秒 Draw coroutine 与 fallback**

`PlayDraw` 必须按 key 查找代理，不能依赖代理数量或顺序；若牌库或目标代理缺失，显示 `DRAW!` 并等待总时长：

```csharp
private IEnumerator PlayDraw(UACombatPreparedCue prepared)
{
    UACombatVisualProxy deck = prepared.Proxies.FirstOrDefault(proxy =>
        proxy.Key == "deck-back:" + prepared.Cue.AttackingPlayer.Value);
    UACombatVisualProxy target = prepared.Proxies.FirstOrDefault(proxy =>
        string.Equals(proxy.Key, prepared.Cue.DestinationKey,
            StringComparison.Ordinal));
    var color = new Color(0.35f, 0.86f, 1f, 1f);
    if (deck?.Rect == null || target?.Rect == null)
    {
        StartCoroutine(Flash(Vector2.zero, color));
        StartCoroutine(Popup("DRAW!", Vector2.zero, color,
            DrawTotalDuration));
        yield return Animate(DrawTotalDuration, _ => { });
        yield break;
    }

    deck.Rect.gameObject.SetActive(true);
    target.Rect.gameObject.SetActive(false);
    Vector2 start = deck.Rect.anchoredPosition;
    Vector2 destination = target.Rect.anchoredPosition;
    Vector3 startScale = deck.Rect.localScale;
    Vector3 destinationScale = target.Rect.localScale;
    Sprite back = deck.Image.sprite;
    Sprite face = target.Image.sprite;
    float direction = prepared.Cue.AttackingPlayer.Value == localPlayerSeat
        ? 1f : -1f;
    Vector2 lifted = start + Vector2.up * (55f * direction);

    yield return Animate(DrawLiftDuration, t =>
    {
        deck.Rect.anchoredPosition = Vector2.LerpUnclamped(
            start, lifted, EaseOut(t));
        deck.Rect.localScale = Vector3.LerpUnclamped(
            startScale, startScale * 1.12f, EaseOut(t));
    });

    bool faceApplied = false;
    yield return Animate(DrawFlightDuration, t =>
    {
        Vector2 linear = Vector2.LerpUnclamped(lifted, destination,
            EaseOut(t));
        deck.Rect.anchoredPosition = linear + Vector2.up *
            (direction * Mathf.Sin(t * Mathf.PI) * 105f);
        if (prepared.Cue.RevealDestinationFace)
        {
            if (!faceApplied && t >= 0.5f)
            {
                deck.Image.sprite = face;
                faceApplied = true;
            }
            float width = Mathf.Max(0.05f, Mathf.Abs(1f - 2f * t));
            deck.Rect.localScale = new Vector3(
                startScale.x * 1.12f * width,
                startScale.y * 1.12f,
                startScale.z);
        }
        else
        {
            deck.Image.sprite = back;
        }
    });

    yield return Animate(DrawSettleDuration, t =>
    {
        deck.Rect.anchoredPosition = Vector2.LerpUnclamped(
            deck.Rect.anchoredPosition, destination, EaseOut(t));
        deck.Rect.localScale = Vector3.LerpUnclamped(
            startScale * 1.06f, destinationScale, EaseOut(t));
        deck.Group.alpha = 1f - Mathf.Max(0f, (t - 0.72f) / 0.28f);
    });
    deck.Rect.gameObject.SetActive(false);
}
```

- [ ] **Step 5：运行测试、检查无战斗动画回归并提交 Task 2**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
git diff --check
git add -- Assets/Script/Network/Presentation/UACombatAnimationController.cs Assets/Tests/PlayMode/UACombatAnimationTests.cs
git commit -m "feat: animate draw cues through combat queue"
```

Expected: 新增 Draw 测试与既有 Attack/Block/LifeDamage 测试全部通过，0 failed。

### Task 3：以 TDD 接入 Presenter、隐藏手牌并延后 Panel

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: Task 1 的 Planner 与 Task 2 的 `Enqueue` 逐 cue 回调。
- Produces: reconcile 后的 Draw sequence、`HideDrawnHandsUntilAnimation`、`CompleteDrawCue`、`CompleteDeferredDrawPresentation`、`CancelDeferredDrawPresentation`。
- Produces: `deferredDrawSequence` 身份守卫，确保只能恢复最新快照的 Panel。

- [ ] **Step 1：添加 Presenter 时序失败测试**

新增三条 `UnityTest`：

1. `DrawAnimationHidesNewLocalCardAndExtraDrawUntilCompletion`：revision 1 为 deck 20 + 旧手牌，revision 2 为 deck 19 + 新手牌 + 本地 ExtraDraw；立即断言新卡 `CanvasGroup.alpha == 0`、ExtraDraw dialog 不可见、Controller 正在播放；约 1.7 秒后断言卡可见、dialog 可见。
2. `NewerEffectSnapshotStaysHiddenUntilQueuedDrawCompletes`：动画期间再应用无新增抽卡但带 Effect Session 的 revision 3，断言旧动画完成前 Panel 不出现，完成后只显示 revision 3 的 session。
3. `RecoveryCancelsDrawRestoresCardAndLatestPanelExactlyOnce`：动画中应用 recovery snapshot，断言 Controller 停止、隐藏卡恢复、recovery Panel 立即出现，等待 1.7 秒后不会被旧回调重复打开。

关键断言：

```csharp
CanvasGroup drawnGroup = FindPresented(fixture.PlayerHand, "drawn")
    .GetComponent<CanvasGroup>();
UACombatAnimationController controller = fixture.Presenter
    .GetComponent<UACombatAnimationController>();
Assert.That(controller.IsPlaying, Is.True);
Assert.That(drawnGroup.alpha, Is.Zero);
Assert.That(dialog.gameObject.activeSelf, Is.False);

yield return new WaitForSecondsRealtime(1.7f);

Assert.That(controller.IsPlaying, Is.False);
Assert.That(drawnGroup.alpha, Is.EqualTo(1f));
Assert.That(dialog.gameObject.activeSelf, Is.True);
```

- [ ] **Step 2：运行测试并确认 RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 当前 Presenter 会立即显示新手牌与 Panel，三条时序测试失败。

- [ ] **Step 3：在 reconcile 前规划、reconcile 后准备 Draw 序列**

在 `ApplySnapshot` 中保留现有 combat cue 的 prepare 位置，以免新快照移除旧战斗视觉后丢失代理；另行在前后快照有效时先 Build Draw cue，但必须等 `ReconcilePlayer` 完成后再调用 `combatAnimation.Prepare(drawCues, ResolveCombatVisual)`，使新手牌目标视觉已经存在。

```csharp
IReadOnlyList<UACombatAnimationCue> drawCues = Array.Empty<UACombatAnimationCue>();
if (!recovery && latestAcceptedSnapshot != null)
{
    drawCues = UADrawAnimationPlanner.Build(latestAcceptedSnapshot,
        snapshot, new PlayerId(localPlayerSeat));
}

// ReconcilePlayer 与停用旧 visuals 完成后：
UACombatPreparedSequence preparedDraw = drawCues.Count == 0
    ? null
    : combatAnimation?.Prepare(drawCues, ResolveCombatVisual);
IReadOnlyDictionary<string, CanvasGroup> hiddenDrawCards =
    HideDrawnHandsUntilAnimation(drawCues);
bool startsDrawAnimation = preparedDraw?.Contains(
    UACombatAnimationCueType.Draw) == true;
```

`HideDrawnHandsUntilAnimation` 只处理 `DestinationKey`，记录到本序列自己的字典，并隐藏真实手牌：

```csharp
private IReadOnlyDictionary<string, CanvasGroup>
    HideDrawnHandsUntilAnimation(
        IEnumerable<UACombatAnimationCue> cues)
{
    var hidden = new Dictionary<string, CanvasGroup>(
        StringComparer.Ordinal);
    foreach (UACombatAnimationCue cue in cues.Where(item =>
                 item?.Type == UACombatAnimationCueType.Draw &&
                 !string.IsNullOrWhiteSpace(item.DestinationKey)))
    {
        if (!visuals.TryGetValue(cue.DestinationKey,
                out GameObject visual) || visual == null)
            continue;
        CanvasGroup group = visual.GetComponent<CanvasGroup>() ??
            visual.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        hidden[cue.DestinationKey] = group;
    }
    return hidden;
}

private static void RevealDrawGroup(CanvasGroup group)
{
    if (group == null)
        return;
    group.alpha = 1f;
    group.blocksRaycasts = true;
    group.interactable = true;
}

private static void RevealDrawGroups(IEnumerable<CanvasGroup> groups)
{
    foreach (CanvasGroup group in groups.Where(item => item != null))
        RevealDrawGroup(group);
}
```

- [ ] **Step 4：延后 Panel 并用序列身份防止旧回调**

新增字段：

```csharp
private UACombatPreparedSequence deferredDrawSequence;
```

当 `startsDrawAnimation` 为真时将其设为 `preparedDraw`。当 `deferredDrawSequence != null` 时，后续无新增 Draw 的普通快照也不得立即显示 ExtraDraw 或 Effect Session；必须先 `extraDrawDialog?.Hide()`，并对 Effect Presenter 应用 `null`。完成函数只在 sequence 仍等于字段值时清字段并从 `latestAcceptedSnapshot` 恢复最新 Panel：

```csharp
if (startsDrawAnimation)
    deferredDrawSequence = preparedDraw;
bool deferAnyPanel = !recovery &&
    (deferTriggerPanel || deferredDrawSequence != null);
if (deferAnyPanel)
    extraDrawDialog?.Hide();
else
    UpdateExtraDrawDialog(snapshot);
effectSessionPresenter?.ApplySnapshot(
    deferAnyPanel ? null : snapshot.PendingEffectSession,
    new PlayerId(localPlayerSeat), snapshot);
```

```csharp
private void CompleteDrawCue(UACombatAnimationCue cue,
    IReadOnlyDictionary<string, CanvasGroup> hidden)
{
    if (cue?.Type != UACombatAnimationCueType.Draw ||
        cue.DestinationKey == null ||
        !hidden.TryGetValue(cue.DestinationKey, out CanvasGroup group))
        return;
    RevealDrawGroup(group);
}

private void CompleteDeferredDrawPresentation(
    UACombatPreparedSequence sequence,
    IReadOnlyDictionary<string, CanvasGroup> hidden)
{
    RevealDrawGroups(hidden.Values);
    if (deferredDrawSequence != sequence)
        return;
    deferredDrawSequence = null;
    PresentLatestPanelsAfterAnimations();
}

private void CancelDeferredDrawPresentation(
    UACombatPreparedSequence sequence,
    IReadOnlyDictionary<string, CanvasGroup> hidden)
{
    RevealDrawGroups(hidden.Values);
    if (deferredDrawSequence != sequence)
        return;
    deferredDrawSequence = null;
    PresentLatestPanelsAfterAnimations();
}
```

`ApplySnapshot` 在 `deferredDrawSequence != null` 或现有 life-trigger 延后仍有效时隐藏 ExtraDraw 与 Effect Panel。共同恢复函数必须只读取 `latestAcceptedSnapshot`：

```csharp
private void PresentLatestPanelsAfterAnimations()
{
    if (recoveryInProgress || !isActiveAndEnabled ||
        latestAcceptedSnapshot == null ||
        deferredDrawSequence != null || deferredTriggerSequence != null)
        return;

    UpdateExtraDrawDialog(latestAcceptedSnapshot);
    effectSessionPresenter?.ApplySnapshot(
        latestAcceptedSnapshot.PendingEffectSession,
        new PlayerId(localPlayerSeat), latestAcceptedSnapshot);
}
```

现有 `PresentDeferredTriggerPanel` 在通过 sequence 身份检查并清除 `deferredTriggerSequence` 后，改为调用 `PresentLatestPanelsAfterAnimations()`，不得直接打开 Effect Panel。这样 combat 与 draw 同时排队时，前一个序列结束不会提前打开 Panel。

入队顺序必须是现有 combat sequence 在前、draw sequence 在后：

```csharp
if (preparedAnimation != null)
    combatAnimation.Enqueue(preparedAnimation,
        combatCompleted, combatCancelled);
if (preparedDraw != null)
{
    combatAnimation.Enqueue(preparedDraw,
        () => CompleteDeferredDrawPresentation(
            preparedDraw, hiddenDrawCards),
        () => CancelDeferredDrawPresentation(
            preparedDraw, hiddenDrawCards),
        cue => CompleteDrawCue(cue, hiddenDrawCards));
}
```

- [ ] **Step 5：完成 lifecycle 清理**

在 `BeginRecovery`、recovery `ApplySnapshot`、`ResetForNewMatch`、`OnDisable` 与 `OnDestroy` 的取消路径中，先清除或使 `deferredDrawSequence` 失效，再取消动画；取消回调仍须恢复它持有的隐藏卡，但不得重开旧 Panel。recovery snapshot 正常 reconcile 完成后沿用现有流程立即显示 recovery 的最新 Panel，不创建 Draw cue。

- [ ] **Step 6：运行测试并提交 Task 3**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
git diff --check
git add -- Assets/Script/Network/Presentation/UABattlePresenter.cs Assets/Tests/PlayMode/UABattlePresenterTests.cs
git commit -m "feat: defer draw cards and panels until animation"
```

Expected: 完整 Networking PlayMode 测试 0 failed；新增测试证明正常完成、更新快照、取消与 recovery 均不会留下隐藏卡或 stale Panel。

### Task 4：完整回归、构建、部署与人工验收

**Files:**
- Verify: `FYP.UA.MatchCore.csproj`
- Verify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`
- Verify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Generate: `Build/CardContentVerification/Windows/`
- Deploy: `D:\FYP`（保护 `D:\FYP\Cards` 与 `D:\FYP\FYP.zip`）

**Interfaces:**
- Consumes: Task 1–3 的三个实现提交。
- Produces: 通过 PlayMode、MatchCore、Windows 审计与逐文件 SHA-256 校验的 Player，并启动供用户实际测试。

- [ ] **Step 1：验证 MatchCore 编译**

```powershell
dotnet restore '.\FYP.UA.MatchCore.csproj' --ignore-failed-sources
dotnet build '.\FYP.UA.MatchCore.csproj' --no-restore
```

Expected: 0 warnings、0 errors。

- [ ] **Step 2：运行完整 Networking PlayMode 测试**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 0 failed；记录通过数量，并在验证后恢复或删除本轮测试 XML，不能提交。

- [ ] **Step 3：生成并审计干净 Windows Player**

安全清理已解析且确认位于仓库 `Build\CardContentVerification\Windows` 下的旧生成目录，再以等待式 Unity 6000.3.9f1 执行：

```powershell
$project = (Resolve-Path '.').Path
$log = Join-Path $project ('Logs\WindowsBuild-' +
    [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ') + '.log')
$arguments = @('-batchmode','-nographics','-projectPath',$project,
    '-executeMethod',
    'FYP.CardContent.Editor.CardContentPlayerBuildVerifier.BuildAndVerifyWindows',
    '-quit','-logFile',$log)
$process = Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
```

Expected: Unity exit code 0；新 EXE 与审计报告属于本轮；`BuildResult` 为 `Succeeded`、0 errors、`ForbiddenEntries=[]`。

- [ ] **Step 4：保护卡图资料并部署**

确认 `D:\FYP\FYP.exe` 未运行；记录 `D:\FYP\Cards` 的文件数、总字节数与 `active-version.json` SHA-256。创建新的时间戳备份目录，只替换 Player 程序项；部署后逐文件比较 staging 与 `D:\FYP` 的 SHA-256，并再次验证三项 Cards 指标及 `D:\FYP\FYP.zip` 完全未变。

Expected: Player 全部文件哈希一致，旧版可从时间戳备份恢复，Cards 与 zip 零改动。

- [ ] **Step 5：启动 Player 并交给用户人工验收**

```powershell
Start-Process -FilePath 'D:\FYP\FYP.exe' -WorkingDirectory 'D:\FYP'
```

人工验收顺序：进入对局并触发通常抽卡 → 观察卡背从牌库升起 → 沿弧线飞向手牌 → 本地牌中途翻面 → 缩入最终位置 → 动画结束后才出现 ExtraDraw 或相关 Effect Panel；随后验证对手抽卡只显示卡背、多张效果抽卡逐张播放、recovery 不补播动画。

Expected: 每张约 1.5 秒且肉眼清晰，最终手牌和 Panel 不提前，既有攻击/格挡/伤害动画与游戏逻辑保持原样。
