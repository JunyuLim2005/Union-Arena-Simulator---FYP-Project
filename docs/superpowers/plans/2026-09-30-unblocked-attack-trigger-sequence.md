# 不阻挡攻击与 Trigger Panel 时序实现计划

> **供代理执行：** 必须使用 `superpowers:subagent-driven-development`（推荐）或 `superpowers:executing-plans`，逐项执行本计划。步骤使用复选框（`- [ ]`）跟踪。

**目标：** 在不改变 MatchCore、命令、快照或网络时序的前提下，仅在表现层实现“防守方不阻挡 → 攻击与生命伤害动画 → 动画结束 → 显示 Trigger Panel”。

**架构：** `UACombatAnimationPlanner` 不再在攻击声明时产生 `Attack`，而是在权威快照确认未阻挡且 Life 减少时产生有序的 `Attack`、`LifeDamage` cue。`UABattlePresenter` 仍立即接受并协调权威快照；若快照带有 Life Trigger 会话且对应动画正在开始或播放，则先向 `UAEffectSessionPresenter` 呈现空 session，Controller 完成回调再呈现当时最新快照中仍有效的 Trigger Panel。

**技术栈：** Unity 6、C#、UGUI、TextMesh Pro、Unity Test Framework。

## 全局约束

- 不修改 MatchCore 战斗规则、命令处理、快照生成或网络 DTO。
- 不延迟、不重排任何权威状态；只延迟 Trigger Panel 的可见呈现。
- 阻挡流程保持原样，不附加“不阻挡攻击”cue。
- 动画期间收到后续 revision 时，同一个 Life Trigger Panel 仍保持隐藏；完成时只读取最新已接受快照。
- Recovery、Disable、新对局必须取消旧完成回调，不能弹出过期 Panel。
- 不引入第三方 Tween 套件或 Animator Controller。
- 保留用户现有的 `.plastic/plastic.changes` 与 `.plastic/plastic.wktree` 改动，不暂存或提交它们。

---

### Task 1（任务 1）：将 Attack cue 移到未阻挡伤害时点

**文件：**
- 修改：`Assets/Script/Network/Presentation/UACombatAnimationController.cs:47-125`
- 测试：`Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**接口：**
- 输入：`UACombatAnimationPlanner.Build(PlayerSnapshot previous, PlayerSnapshot current)`。
- 输出：攻击声明返回空 cue；未阻挡 Life 伤害返回 `[Attack, LifeDamage]`；阻挡后的 Impact 伤害不添加 `Attack`。

- [ ] **步骤 1：先写失败的 planner 测试**

将 `NewPendingAttackProducesAttackCue` 替换为以下测试：

```csharp
[Test]
public void AttackDeclarationWaitsForBlockDecision()
{
    CardSnapshot active = Card("attacker", 0, CardZone.FrontLine, 0);
    CardSnapshot rested = Card("attacker", 0, CardZone.FrontLine, 0,
        CardOrientation.Rested);
    PlayerSnapshot previous = Snapshot(1,
        Player(0, front: Zone(active)), Player(1));
    PlayerSnapshot current = Snapshot(2,
        Player(0, front: Zone(rested)), Player(1),
        new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1),
            "attacker", null, 1), AttackStep.SelectingInitialLife);

    Assert.That(UACombatAnimationPlanner.Build(previous, current), Is.Empty);
}
```

新增以下两个测试：

```csharp
[Test]
public void UnblockedLifeDamageQueuesAttackBeforeLifeDamage()
{
    CardSnapshot attacker = Card("attacker", 0, CardZone.FrontLine, 0,
        CardOrientation.Rested);
    CardSnapshot damaged = HiddenLife("life-back", 1, 0);
    CardSnapshot revealed = Card("life-card", 1, CardZone.RevealedLife, 0);
    var attack = new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1),
        "attacker", null, 1, new[] { "life-back" }, 1);
    PlayerSnapshot previous = Snapshot(1,
        Player(0, front: Zone(attacker)), Player(1, life: Zone(damaged)),
        attack, AttackStep.AwaitingBlockDecision);
    PlayerSnapshot current = Snapshot(2,
        Player(0, front: Zone(attacker)),
        Player(1, revealed: Zone(revealed)), attack,
        AttackStep.TriggerCheck);

    Assert.That(UACombatAnimationPlanner.Build(previous, current)
        .Select(cue => cue.Type), Is.EqualTo(new[]
        {
            UACombatAnimationCueType.Attack,
            UACombatAnimationCueType.LifeDamage
        }));
}

[Test]
public void BlockedLifeDamageDoesNotAddUnblockedAttackCue()
{
    CardSnapshot attacker = Card("attacker", 0, CardZone.FrontLine, 0,
        CardOrientation.Rested);
    CardSnapshot damaged = HiddenLife("life-back", 1, 0);
    CardSnapshot revealed = Card("life-card", 1, CardZone.RevealedLife, 0);
    var attack = new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1),
        "attacker", "blocker", 1, new[] { "life-back" }, 1);
    PlayerSnapshot previous = Snapshot(1,
        Player(0, front: Zone(attacker)), Player(1, life: Zone(damaged)),
        attack, AttackStep.AttackEnd);
    PlayerSnapshot current = Snapshot(2,
        Player(0, front: Zone(attacker)),
        Player(1, revealed: Zone(revealed)), attack,
        AttackStep.TriggerCheck);

    IReadOnlyList<UACombatAnimationCue> cues =
        UACombatAnimationPlanner.Build(previous, current);

    Assert.That(cues.Select(cue => cue.Type),
        Does.Not.Contain(UACombatAnimationCueType.Attack));
    Assert.That(cues.Select(cue => cue.Type),
        Does.Contain(UACombatAnimationCueType.LifeDamage));
}
```

- [ ] **步骤 2：运行测试并确认 RED**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

预期：攻击声明测试仍得到 `Attack`；未阻挡伤害测试只得到 `LifeDamage`，因此失败。

- [ ] **步骤 3：实现最小 planner 改动**

删除“新建 `PendingAttack` 立即产生 `Attack`”的分支。在计算 `removedLife` 后，用以下代码替换原来的 Life cue 分支：

```csharp
bool blocked = blockerId != null ||
    !string.IsNullOrWhiteSpace(attack.BlockerInstanceId) ||
    !string.IsNullOrWhiteSpace(currentAttack?.BlockerInstanceId);
if (removedLife.Length > 0 && !blocked)
{
    cues.Add(new UACombatAnimationCue(
        UACombatAnimationCueType.Attack,
        attack.AttackingPlayer,
        attack.DefendingPlayer,
        new[] { InstanceKey(attack.AttackerInstanceId) }));
}
if (removedLife.Length > 0)
{
    cues.Add(new UACombatAnimationCue(
        UACombatAnimationCueType.LifeDamage,
        attack.AttackingPlayer,
        attack.DefendingPlayer,
        removedLife));
}
```

- [ ] **步骤 4：重新运行测试并确认 GREEN**

运行同一 PlayMode assembly。预期 planner 新旧测试全部通过。

- [ ] **步骤 5：提交 planner 时序改动**

```powershell
git add -- 'Assets/Script/Network/Presentation/UACombatAnimationController.cs' 'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git commit -m "fix: animate only resolved unblocked attacks"
```

### Task 2（任务 2）：动画完成后才显示 Life Trigger Panel

**文件：**
- 修改：`Assets/Script/Network/Presentation/UACombatAnimationController.cs:200-380`
- 修改：`Assets/Script/Network/Presentation/UABattlePresenter.cs:217-292`
- 测试：`Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**接口：**
- 修改：`UACombatAnimationController.Enqueue(UACombatPreparedSequence sequence, Action onCompleted = null)`。
- 新增：`UACombatPreparedSequence.Contains(UACombatAnimationCueType type)`。
- 新增：`UABattlePresenter.IsLifeTriggerSession(PlayerSnapshot snapshot)` 与 `PresentDeferredTriggerPanel(string matchId)`；两者只控制 UI 呈现。

- [ ] **步骤 1：先写 controller 完成与取消回调测试**

在 `UACombatAnimationTests` 新增：

```csharp
[UnityTest]
public IEnumerator CompletionRunsOnlyAfterSequenceFinishes()
{
    GameObject canvas = new GameObject("canvas", typeof(RectTransform),
        typeof(Canvas));
    GameObject owner = new GameObject("controller", typeof(RectTransform));
    GameObject card = new GameObject("attacker", typeof(RectTransform),
        typeof(CanvasRenderer), typeof(Image));
    try
    {
        owner.transform.SetParent(canvas.transform, false);
        card.transform.SetParent(canvas.transform, false);
        UACombatAnimationController controller =
            owner.AddComponent<UACombatAnimationController>();
        var cue = new UACombatAnimationCue(UACombatAnimationCueType.Attack,
            new PlayerId(0), new PlayerId(1),
            new[] { "instance:attacker" });
        bool completed = false;

        controller.Enqueue(controller.Prepare(new[] { cue }, _ => card),
            () => completed = true);

        Assert.That(completed, Is.False);
        while (controller.IsPlaying)
            yield return null;
        Assert.That(completed, Is.True);
    }
    finally
    {
        UnityEngine.Object.DestroyImmediate(card);
        UnityEngine.Object.DestroyImmediate(owner);
        UnityEngine.Object.DestroyImmediate(canvas);
    }
}

[UnityTest]
public IEnumerator CancellationDropsCompletionCallback()
{
    GameObject canvas = new GameObject("canvas", typeof(RectTransform),
        typeof(Canvas));
    GameObject owner = new GameObject("controller", typeof(RectTransform));
    GameObject card = new GameObject("attacker", typeof(RectTransform),
        typeof(CanvasRenderer), typeof(Image));
    try
    {
        owner.transform.SetParent(canvas.transform, false);
        card.transform.SetParent(canvas.transform, false);
        UACombatAnimationController controller =
            owner.AddComponent<UACombatAnimationController>();
        var cue = new UACombatAnimationCue(UACombatAnimationCueType.Attack,
            new PlayerId(0), new PlayerId(1),
            new[] { "instance:attacker" });
        bool completed = false;

        controller.Enqueue(controller.Prepare(new[] { cue }, _ => card),
            () => completed = true);
        controller.CancelAll();
        yield return null;

        Assert.That(completed, Is.False);
    }
    finally
    {
        UnityEngine.Object.DestroyImmediate(card);
        UnityEngine.Object.DestroyImmediate(owner);
        UnityEngine.Object.DestroyImmediate(canvas);
    }
}
```

- [ ] **步骤 2：先写 Presenter Trigger Panel 时序测试**

将 `Snapshot` helper 增加两个可选参数，并原样传给 `PlayerSnapshot`：

```csharp
private static PlayerSnapshot Snapshot(long revision,
    PlayerStateSnapshot zero, PlayerStateSnapshot one,
    PendingAttackSnapshot pending = null,
    AttackStep step = AttackStep.None,
    TriggerCheckSnapshot trigger = null,
    EffectSessionSnapshot effect = null)
{
    return new PlayerSnapshot("combat-animation-test", revision, 1,
        new PlayerId(0), UAPhase.Attack, step,
        MatchOutcome.InProgress, null, new[] { zero, one }, null,
        pending, trigger, effect, Array.Empty<TimedEffectSnapshot>(), null,
        null);
}
```

加入测试用 view：

```csharp
private sealed class RecordingEffectCardView : IUAEffectCardSelectionView
{
    public UAEffectCardSelectionRequest Request { get; private set; }
    public bool IsOpen { get; private set; }

    public void Open(UAEffectCardSelectionRequest request,
        Action<IReadOnlyList<string>> confirm, Action cancel)
    {
        Request = request;
        IsOpen = true;
    }

    public void SetInteractionEnabled(bool enabled) { }

    public void Close() => IsOpen = false;
}
```

新增以下测试。revision 3 模拟动画期间到达的新权威快照，确保它不会让 Panel 提前出现：

```csharp
[UnityTest]
public IEnumerator PresenterShowsLatestLifeTriggerOnlyAfterAnimation()
{
    GameObject canvas = new GameObject("presenter-canvas",
        typeof(RectTransform), typeof(Canvas));
    GameObject owner = new GameObject("presenter", typeof(RectTransform));
    GameObject front = new GameObject("front", typeof(RectTransform));
    GameObject life = new GameObject("life", typeof(RectTransform));
    GameObject revealed = new GameObject("revealed", typeof(RectTransform));
    GameObject prefab = new GameObject("card-prefab",
        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
    try
    {
        owner.transform.SetParent(canvas.transform, false);
        front.transform.SetParent(canvas.transform, false);
        life.transform.SetParent(canvas.transform, false);
        revealed.transform.SetParent(canvas.transform, false);
        for (int index = 0; index < 4; index++)
        {
            new GameObject("slot-" + index, typeof(RectTransform))
                .transform.SetParent(front.transform, false);
        }

        UABattlePresenter presenter = owner.AddComponent<UABattlePresenter>();
        UAEffectSessionPresenter effectPresenter =
            owner.AddComponent<UAEffectSessionPresenter>();
        var cardView = new RecordingEffectCardView();
        SetField(presenter, "cardPrefab", prefab);
        SetField(presenter, "playerFrontLine", front.transform);
        SetField(presenter, "opponentFrontLine", front.transform);
        SetField(presenter, "playerLife", life.transform);
        SetField(presenter, "playerRevealedLife", revealed.transform);
        SetField(presenter, "opponentRevealedLife", revealed.transform);
        SetField(presenter, "effectSessionPresenter", effectPresenter);
        SetField(effectPresenter, "cardSelectionView", cardView);
        presenter.ConfigureLocalPlayer(new PlayerId(1));

        CardSnapshot attacker = Card("attacker", 0, CardZone.FrontLine, 0,
            CardOrientation.Rested);
        CardSnapshot damaged = HiddenLife("life-back", 1, 0);
        CardSnapshot revealedCard = Card("life-card", 1,
            CardZone.RevealedLife, 0);
        var attack = new PendingAttackSnapshot(new PlayerId(0),
            new PlayerId(1), "attacker", null, 1,
            new[] { "life-back" }, 1);
        var trigger = new TriggerCheckSnapshot(new PlayerId(0),
            new PlayerId(1), new[] { "life-card" }, Array.Empty<string>(),
            0, null);
        var candidate = new EffectSessionCandidateSnapshot("life-card",
            "DEF/life-card", "Trigger");
        var session = new EffectSessionSnapshot("trigger-order",
            nameof(EffectSessionKind.LifeTriggerOrder), null,
            new PlayerId(1), 0, "legacy", EffectChoiceKind.Cards,
            1, 1, true, null, new[] { candidate });

        presenter.ApplySnapshot(Snapshot(1,
            Player(0, front: Zone(attacker)),
            Player(1, life: Zone(damaged)), attack,
            AttackStep.AwaitingBlockDecision));
        PlayerSnapshot damage = Snapshot(2,
            Player(0, front: Zone(attacker)),
            Player(1, revealed: Zone(revealedCard)), attack,
            AttackStep.TriggerCheck, trigger, session);
        presenter.ApplySnapshot(damage);

        UACombatAnimationController controller =
            owner.GetComponent<UACombatAnimationController>();
        Assert.That(controller.IsPlaying, Is.True);
        Assert.That(cardView.IsOpen, Is.False);
        Assert.That(damage.PendingEffectSession, Is.SameAs(session));

        presenter.ApplySnapshot(Snapshot(3,
            Player(0, front: Zone(attacker)),
            Player(1, revealed: Zone(revealedCard)), attack,
            AttackStep.TriggerCheck, trigger, session));
        Assert.That(cardView.IsOpen, Is.False,
            "A newer revision must not reveal the panel during animation.");

        while (controller.IsPlaying)
            yield return null;

        Assert.That(cardView.IsOpen, Is.True);
        Assert.That(cardView.Request.Title, Is.EqualTo("Trigger Effect"));
    }
    finally
    {
        UnityEngine.Object.DestroyImmediate(prefab);
        UnityEngine.Object.DestroyImmediate(front);
        UnityEngine.Object.DestroyImmediate(life);
        UnityEngine.Object.DestroyImmediate(revealed);
        UnityEngine.Object.DestroyImmediate(owner);
        UnityEngine.Object.DestroyImmediate(canvas);
    }
}
```

- [ ] **步骤 3：运行测试并确认 RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

预期：`Enqueue` 尚无完成回调参数，测试先编译失败；加入签名后，Presenter 测试会因 Panel 立即打开而失败。

- [ ] **步骤 4：实现 controller 完成回调**

在 `UACombatPreparedSequence` 加入：

```csharp
internal Action Completion { get; set; }

internal bool Contains(UACombatAnimationCueType type) =>
    Cues.Any(item => item.Cue.Type == type);

internal Action TakeCompletion()
{
    Action completion = Completion;
    Completion = null;
    return completion;
}
```

将 `Enqueue` 改为：

```csharp
internal void Enqueue(UACombatPreparedSequence sequence,
    Action onCompleted = null)
{
    if (runner != null)
        overlay?.SetAsLastSibling();
    if (sequence == null || sequence.Cues.Count == 0)
    {
        onCompleted?.Invoke();
        return;
    }
    if (!isActiveAndEnabled)
    {
        DestroySequence(sequence);
        return;
    }
    sequence.Completion = onCompleted;
    overlay?.SetAsLastSibling();
    queue.Enqueue(sequence);
    if (runner == null)
        runner = StartCoroutine(PlayQueue());
}
```

在 `PlayQueue` 完成每个 sequence 后依次取出回调、销毁代理并调用：

```csharp
Action completion = current.TakeCompletion();
DestroySequence(current);
current = null;
completion?.Invoke();
```

`CancelAll` 保持只销毁 current 与 queue，不调用 `TakeCompletion()`，因此取消时回调自然丢弃。

- [ ] **步骤 5：实现 Presenter 的表现层延迟**

在准备动画后计算：

```csharp
bool startsLifeDamageAnimation =
    preparedAnimation?.Contains(UACombatAnimationCueType.Attack) == true ||
    preparedAnimation?.Contains(UACombatAnimationCueType.LifeDamage) == true;
bool deferTriggerPanel = !recovery && IsLifeTriggerSession(snapshot) &&
    (startsLifeDamageAnimation || combatAnimation?.IsPlaying == true);
```

将 effect session 呈现改为：

```csharp
effectSessionPresenter?.ApplySnapshot(
    deferTriggerPanel ? null : snapshot.PendingEffectSession,
    new PlayerId(localPlayerSeat), snapshot);
```

在所有权威 reconciliation、`latestAcceptedSnapshot = snapshot` 与 `RefreshPresentation()` 完成后排队：

```csharp
if (!recovery)
{
    combatAnimation?.Enqueue(preparedAnimation,
        startsLifeDamageAnimation
            ? () => PresentDeferredTriggerPanel(snapshot.MatchId)
            : null);
}
```

新增以下两个 helper；完成回调不锁死旧 revision，而是读取最新快照，既不会恢复旧 session，也能覆盖动画期间到达的新 revision：

```csharp
private static bool IsLifeTriggerSession(PlayerSnapshot snapshot) =>
    snapshot?.PendingTriggerCheck != null &&
    snapshot.PendingEffectSession?.RuleId ==
        nameof(EffectSessionKind.LifeTriggerOrder);

private void PresentDeferredTriggerPanel(string matchId)
{
    if (recoveryInProgress || latestAcceptedSnapshot == null ||
        !string.Equals(currentMatchId, matchId, StringComparison.Ordinal) ||
        !IsLifeTriggerSession(latestAcceptedSnapshot))
    {
        return;
    }

    effectSessionPresenter?.ApplySnapshot(
        latestAcceptedSnapshot.PendingEffectSession,
        new PlayerId(localPlayerSeat), latestAcceptedSnapshot);
}
```

- [ ] **步骤 6：运行完整验证并确认 GREEN**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

预期：两个 assembly 均为零失败；MatchCore 源码、命令、快照和网络 DTO 均无改动。

- [ ] **步骤 7：提交表现层时序改动**

```powershell
git add -- 'Assets/Script/Network/Presentation/UACombatAnimationController.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git commit -m "fix: reveal trigger panel after combat animation"
```
