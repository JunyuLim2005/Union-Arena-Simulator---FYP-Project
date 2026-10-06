# Double Block 阻挡动画与前线锁位实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 让 Double Block 第一次阻挡可靠播放横置格挡动画，并把阻挡导致的前线补位延迟到动画结束。

**Architecture:** 复用现有 `BlockDeclared` 命令事件携带权威阻挡卡 ID，Presenter 按 revision 将其交给动画规划器，保留现有快照差异推断作为 fallback。Controller 只负责阻挡代理的横置与最终权威方向；Presenter 在 Block sequence 存续期间保留仍在前线角色的旧父槽位，并在正常完成或取消时按最新快照一次性重新对齐。

**Tech Stack:** Unity 6、C#、IEnumerator coroutine、Unity Test Framework、NUnit、现有 MatchCore 命令事件与网络 DTO。

## Global Constraints

- 不修改阻挡合法性、BP 比较、Double Block 可用次数、Sideline、Trigger、攻击结束或判胜规则。
- 保留现有约 3 秒 Block 动画时长和战斗逻辑顺序。
- 不改变领域层前线槽位压缩，只延后其视觉呈现。
- 同时支持本地、远端和内存对局；重连不补播历史动画。
- 保护现有 `.superpowers/sdd/**`、`TestResults-PlayMode.xml`、`Assets/AddressableAssetsData/link.xml*`、`D:\FYP\Cards` 与 `D:\FYP\FYP.zip`。
- 所有设计、进度和完成报告使用中文。

---

## 文件结构

- 修改 `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`：让现有 `BlockDeclared` 事件携带实际阻挡卡 ID。
- 修改 `Assets/Script/Network/Presentation/UACombatAnimationController.cs`：接受权威阻挡 ID，并在 Block 动画中控制横置和最终方向。
- 修改 `Assets/Script/Network/Presentation/UABattlePresenter.cs`：按 revision 缓存阻挡事件并在动画期间锁定前线父槽位。
- 修改 `Assets/Tests/EditMode/AttackResolutionTests.cs`：约束 `BlockDeclared` payload。
- 修改 `Assets/Tests/PlayMode/UACombatAnimationTests.cs`：约束 Double Block cue 与旋转阶段。
- 修改 `Assets/Tests/PlayMode/UABattlePresenterTests.cs`：约束事件消费、前线锁位、完成补位和取消恢复。

### Task 1：让 Double Block 首次阻挡产生权威 Block cue

**Files:**
- Modify: `Assets/Tests/EditMode/AttackResolutionTests.cs`
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Modify: `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`

**Interfaces:**
- Consumes: `DeclareBlockCommand.BlockerInstanceId`、`MatchEventType.BlockDeclared`、`UABattlePresenter.ApplyEvents` 在 `ApplySnapshot` 前调用的现有顺序。
- Produces: `UACombatAnimationPlanner.Build(PlayerSnapshot previous, PlayerSnapshot current, string declaredBlockerId = null)`；Presenter 内部保存同 revision 的待消费阻挡事件。

- [ ] **Step 1：写入事件 payload 的失败测试**

在 `AttackResolutionTests` 添加测试，建立已进入 `SelectingBlocker` 的攻击，选择已知阻挡卡并断言：

```csharp
[Test]
public void BlockDeclaredEventCarriesBlockerInstanceId()
{
    MatchState state = CreateAwaitingBlockDecision("block-event-id");
    CardState blocker = state.Player(1).FrontLine.Single();
    Assert.That(Process(state, new PlayerId(1), "block-event-yes",
        new BeginBlockSelectionCommand()).Accepted, Is.True);

    CommandResult result = Process(state, new PlayerId(1),
        "block-event-card", new DeclareBlockCommand(blocker.TopInstanceId));

    MatchEvent declared = result.Events.Single(item =>
        item.EventType == MatchEventType.BlockDeclared);
    Assert.That(declared.Payload, Is.EqualTo(blocker.TopInstanceId));
}
```

- [ ] **Step 2：写入 Double Block cue 的失败测试**

把 `UACombatAnimationTests.SurvivingFirstDoubleBlockHasIndistinguishablePublicSnapshots` 保留为“快照自身仍不可区分”的证据，并在末尾增加显式事件身份断言：

```csharp
Assert.That(UACombatAnimationPlanner.Build(before, after), Is.Empty);
UACombatAnimationCue cue = UACombatAnimationPlanner
    .Build(before, after, "blocker-0").Single();
Assert.That(cue.Type, Is.EqualTo(UACombatAnimationCueType.Block));
Assert.That(cue.SourceKeys, Is.EqualTo(new[]
{
    "instance:attacker", "instance:blocker-0"
}));
Assert.That(cue.DefeatedKey, Is.Null);
```

- [ ] **Step 3：写入 Presenter revision 消费的失败测试**

在 `UABattlePresenterTests` 使用现有 fixture，先应用 revision 2 的 `BlockDeclared` 事件，再应用 revision 2 的 Double Block 等价快照；从 Presenter 的 `combatAnimation` 读取 prepared/queued sequence，断言 Block cue 的第二个 source key 是事件中的阻挡卡。再添加一条旧 revision 事件测试，断言 revision 1 的事件不会驱动 revision 2 的快照。

```csharp
[Test]
public void MatchingBlockEventDrivesOtherwiseInvisibleBlockCue()
{
    PresenterFixture fixture = CreatePresenterFixture();
    UseGraphicCardPrefab(fixture.Presenter);
    CardSnapshot attacker = Card("attacker", "DEF/A", null, 0,
        CardZone.FrontLine, 0, CardOrientation.Rested);
    CardSnapshot blocker = Card("blocker", "DEF/B", null, 1,
        CardZone.FrontLine, 0, CardOrientation.Active);
    var attack = new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1),
        "attacker", null, 1);
    PlayerSnapshot before = Snapshot(1, Player(0, front: Zone(attacker)),
        Player(1, front: Zone(blocker)), UAPhase.Attack,
        pendingAttack: attack, attackStep: AttackStep.SelectingBlocker);
    PlayerSnapshot after = Snapshot(2, Player(0, front: Zone(attacker)),
        Player(1, front: Zone(blocker)), UAPhase.Attack);
    fixture.Presenter.ApplySnapshot(before);
    fixture.Presenter.ApplyEvents(new[]
    {
        new MatchEvent(2, 1, MatchEventType.BlockDeclared, "blocker")
    });
    fixture.Presenter.ApplySnapshot(after);

    UACombatAnimationController controller = fixture.Presenter
        .GetComponent<UACombatAnimationController>();
    UACombatPreparedSequence sequence = GetField<UACombatPreparedSequence>(
        controller, "current");
    Assert.That(sequence.Cues.Single().Cue.SourceKeys,
        Is.EqualTo(new[] { "instance:attacker", "instance:blocker" }));
    controller.CancelAll();
}

[Test]
public void StaleBlockEventDoesNotDriveNewerSnapshot()
{
    PresenterFixture fixture = CreatePresenterFixture();
    CardSnapshot attacker = Card("attacker", "DEF/A", null, 0,
        CardZone.FrontLine, 0, CardOrientation.Rested);
    CardSnapshot blocker = Card("blocker", "DEF/B", null, 1,
        CardZone.FrontLine, 0);
    var attack = new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1),
        "attacker", null, 1);
    fixture.Presenter.ApplySnapshot(Snapshot(1,
        Player(0, front: Zone(attacker)), Player(1, front: Zone(blocker)),
        UAPhase.Attack, pendingAttack: attack,
        attackStep: AttackStep.SelectingBlocker));
    fixture.Presenter.ApplyEvents(new[]
    {
        new MatchEvent(1, 1, MatchEventType.BlockDeclared, "blocker")
    });
    fixture.Presenter.ApplySnapshot(Snapshot(2,
        Player(0, front: Zone(attacker)), Player(1, front: Zone(blocker)),
        UAPhase.Attack));

    Assert.That(fixture.Presenter
        .GetComponent<UACombatAnimationController>().IsPlaying, Is.False);
}
```

匹配测试中的序列由 `StartCoroutine` 在 `Enqueue` 内同步推进到第一次 `yield`，因此 `current` 在断言时已经赋值；测试结束必须调用 `CancelAll()` 清理代理。

- [ ] **Step 4：运行聚焦测试并确认 RED**

运行：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected：事件测试因 payload 仍为 `block` 失败；Planner 测试因三参数 overload 不存在而先编译失败。补齐测试调用所需签名但仍返回旧行为后，必须看到 Double Block cue 断言因结果为空而失败，才进入 GREEN。

- [ ] **Step 5：最小实现权威阻挡身份**

在 `MatchCommandProcessor.CreateEvents` 使用命令中已有的公开阻挡卡 ID：

```csharp
else if (command is DeclareBlockCommand block)
{
    eventType = MatchEventType.BlockDeclared;
    payload = block.BlockerInstanceId;
}
```

扩展 Planner，不改变原有两参数调用语义：

```csharp
internal static IReadOnlyList<UACombatAnimationCue> Build(
    PlayerSnapshot previous,
    PlayerSnapshot current,
    string declaredBlockerId = null)
```

将 `declaredBlockerId` 传给 `ResolveNewBlocker`，并在通过原有 AttackStep 门槛后优先返回非空显式 ID；显式 ID 必须存在于前一快照防守方前线，避免构造不存在的视觉 key。若验证失败则继续原有 `PendingAttack.BlockerInstanceId` 与方向/离场差异推断。

Presenter 增加：

```csharp
private long declaredBlockEventRevision = -1;
private string declaredBlockerInstanceId;
```

`ApplyEvents` 接受新事件时记录 revision 与 payload；`ApplySnapshot` 仅在 revision 相等时传入 Planner。快照 revision 已达到或超过缓存 revision 后清空缓存；`ApplyRecoverySnapshot`、`ResetForNewMatch` 也清空缓存。不得从 `acceptedEventLines` 反向解析。

- [ ] **Step 6：运行聚焦测试并确认 GREEN**

运行同 Step 4 的两个命令。

Expected：新增事件、Planner 与 Presenter 测试通过；现有测试不回归。

- [ ] **Step 7：检查并提交 Task 1**

```powershell
git diff --check
git diff -- Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs Assets/Script/Network/Presentation/UACombatAnimationController.cs Assets/Script/Network/Presentation/UABattlePresenter.cs Assets/Tests/EditMode/AttackResolutionTests.cs Assets/Tests/PlayMode/UACombatAnimationTests.cs Assets/Tests/PlayMode/UABattlePresenterTests.cs
git add -- Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs Assets/Script/Network/Presentation/UACombatAnimationController.cs Assets/Script/Network/Presentation/UABattlePresenter.cs Assets/Tests/EditMode/AttackResolutionTests.cs Assets/Tests/PlayMode/UACombatAnimationTests.cs Assets/Tests/PlayMode/UABattlePresenterTests.cs
git commit -m "fix: identify double block animations"
```

Expected：提交仅包含以上实现与测试文件。

### Task 2：横置阻挡代理并把前线补位延后到动画结束

**Files:**
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`

**Interfaces:**
- Consumes: Task 1 产生的可靠 Block cue、`UACombatVisualProxy.SourceRect`、Presenter 的 `deferredBlockSequence` 与最新已接受快照。
- Produces: Block 代理的横置/返回旋转；Block sequence 生命周期内的前线父槽位锁定与结束后重新对齐。

- [ ] **Step 1：写入阻挡代理旋转的失败测试**

在现有 `FullBlockAnimationLastsAboutThreeSecondsAndDefersCompletion` 附近新增两条独立 UnityTest：

```csharp
[UnityTest]
public IEnumerator BlockerIsRestedDuringInterceptAndImpact() =>
    CheckBlockerRotation(0f, 1.55f, 90f);

[UnityTest]
public IEnumerator ReactivatedDoubleBlockerReturnsUprightBeforeCompletion() =>
    CheckBlockerRotation(0f, 2.95f, 0f);

[UnityTest]
public IEnumerator OrdinarySurvivingBlockerRemainsRestedBeforeCompletion() =>
    CheckBlockerRotation(90f, 2.95f, 90f);

private static IEnumerator CheckBlockerRotation(float finalSourceAngle,
    float sampleTime, float expectedAngle)
{
    GameObject canvas = new GameObject("rotation-canvas",
        typeof(RectTransform), typeof(Canvas));
    GameObject owner = new GameObject("rotation-controller",
        typeof(RectTransform));
    GameObject attacker = new GameObject("attacker", typeof(RectTransform),
        typeof(CanvasRenderer), typeof(Image));
    GameObject blocker = new GameObject("blocker", typeof(RectTransform),
        typeof(CanvasRenderer), typeof(Image));
    try
    {
        owner.transform.SetParent(canvas.transform, false);
        attacker.transform.SetParent(canvas.transform, false);
        blocker.transform.SetParent(canvas.transform, false);
        ((RectTransform)attacker.transform).anchoredPosition =
            new Vector2(-180f, -120f);
        ((RectTransform)blocker.transform).anchoredPosition =
            new Vector2(180f, 120f);
        var controller = owner.AddComponent<UACombatAnimationController>();
        controller.Configure(0, null, null);
        var cue = new UACombatAnimationCue(UACombatAnimationCueType.Block,
            new PlayerId(0), new PlayerId(1),
            new[] { "instance:attacker", "instance:blocker" });
        UACombatPreparedSequence prepared = controller.Prepare(new[] { cue },
            key => key == "instance:attacker" ? attacker : blocker);
        UACombatVisualProxy blockerProxy = prepared.Cues.Single().Proxies
            .Single(proxy => proxy.Key == "instance:blocker");
        blocker.transform.rotation = Quaternion.Euler(0f, 0f,
            finalSourceAngle);

        float startedAt = Time.realtimeSinceStartup;
        controller.Enqueue(prepared);
        while (Time.realtimeSinceStartup - startedAt < sampleTime)
            yield return null;

        Assert.That(Quaternion.Angle(blockerProxy.Rect.rotation,
            Quaternion.Euler(0f, 0f, expectedAngle)), Is.LessThan(8f));
        controller.CancelAll();
        yield return null;
        Assert.That(controller.LiveProxyCount, Is.Zero);
    }
    finally
    {
        UnityEngine.Object.DestroyImmediate(blocker);
        UnityEngine.Object.DestroyImmediate(attacker);
        UnityEngine.Object.DestroyImmediate(owner);
        UnityEngine.Object.DestroyImmediate(canvas);
    }
}
```

以上测试直接读取现有 `UACombatVisualProxy.Rect`，不新增测试专用生产 API。

- [ ] **Step 2：写入前线锁位与完成补位的失败测试**

在 `UABattlePresenterTests` 建立含固定 4 个槽位 Transform 的前线：上一快照的角色 A/B/C 位于 slot 0/1/2；当前快照把 A 移至 Outside，并把 B/C 权威 slot 改为 0/1。应用带 A 的 `BlockDeclared` 事件和当前快照后立即断言：

```csharp
[UnityTest]
public IEnumerator BlockedFrontLineReflowsOnlyAfterAnimation() =>
    CheckBlockedFrontLineReflow(false);

[UnityTest]
public IEnumerator CancelledBlockImmediatelyReconcilesFrontLine() =>
    CheckBlockedFrontLineReflow(true);

private IEnumerator CheckBlockedFrontLineReflow(bool cancel)
{
    PresenterFixture fixture = CreatePresenterFixture();
    UseGraphicCardPrefab(fixture.Presenter);
    CardSnapshot attacker = Card("attacker", "DEF/ATTACKER", null, 0,
        CardZone.FrontLine, 0, CardOrientation.Rested);
    CardSnapshot a = Card("A", "DEF/A", null, 1,
        CardZone.FrontLine, 0);
    CardSnapshot bOld = Card("B", "DEF/B", null, 1,
        CardZone.FrontLine, 1);
    CardSnapshot cOld = Card("C", "DEF/C", null, 1,
        CardZone.FrontLine, 2);
    CardSnapshot aOutside = Card("A", "DEF/A", null, 1,
        CardZone.Outside, 0, CardOrientation.Rested);
    CardSnapshot bNew = Card("B", "DEF/B", null, 1,
        CardZone.FrontLine, 0);
    CardSnapshot cNew = Card("C", "DEF/C", null, 1,
        CardZone.FrontLine, 1);
    var attack = new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1),
        "attacker", null, 1);
    fixture.Presenter.ApplySnapshot(Snapshot(1,
        Player(0, front: Zone(attacker)),
        Player(1, front: Zone(a, bOld, cOld)), UAPhase.Attack,
        pendingAttack: attack, attackStep: AttackStep.SelectingBlocker));
    fixture.Presenter.ApplyEvents(new[]
    {
        new MatchEvent(2, 1, MatchEventType.BlockDeclared, "A")
    });
    fixture.Presenter.ApplySnapshot(Snapshot(2,
        Player(0, front: Zone(attacker)),
        Player(1, front: Zone(bNew, cNew), outside: Zone(aOutside)),
        UAPhase.Attack));

    Transform b = FindPresented(fixture.OpponentFront, "B");
    Transform c = FindPresented(fixture.OpponentFront, "C");
    Assert.That(b.parent, Is.SameAs(fixture.OpponentFront.GetChild(1)));
    Assert.That(c.parent, Is.SameAs(fixture.OpponentFront.GetChild(2)));
    UACombatAnimationController controller = fixture.Presenter
        .GetComponent<UACombatAnimationController>();
    if (cancel)
    {
        controller.CancelAll();
        yield return null;
    }
    else
    {
        float deadline = Time.realtimeSinceStartup + 5f;
        while (controller.IsPlaying && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(controller.IsPlaying, Is.False);
    }

    Assert.That(b.parent, Is.SameAs(fixture.OpponentFront.GetChild(0)));
    Assert.That(c.parent, Is.SameAs(fixture.OpponentFront.GetChild(1)));
}
```

取消测试在 `CancelAll()` 后等待一帧并复用相同的最终槽位断言；正常完成测试以 5 秒 deadline 等待现有约 3 秒 Block sequence。

- [ ] **Step 3：运行聚焦 PlayMode 测试并确认 RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected：旋转测试因代理保持竖直失败；锁位测试因 B/C 在 ApplySnapshot 中立即移动到 0/1 失败。

- [ ] **Step 4：最小实现 Block 旋转**

在 `PlayBlock` 捕获：

```csharp
Quaternion blockerStartRotation = blocker.Rect.rotation;
Quaternion blockerRestedRotation = blockerStartRotation *
    Quaternion.Euler(0f, 0f, 90f);
```

在 `BlockInterceptDuration` 中使用 `Quaternion.SlerpUnclamped` 从起始方向转到横置方向；碰撞与结果阶段保持 `blockerRestedRotation`。进入返回阶段时读取 `blocker.SourceRect.rotation` 作为权威最终方向；仅当 blocker 未战败时，在 `BlockReturnDuration` 中从横置插值到该方向。普通存活阻挡卡的 SourceRect 已由最新快照设为横置，因此保持横置；Double Block 首次阻挡的 SourceRect 为竖直，因此恢复竖直。

- [ ] **Step 5：最小实现前线父槽位锁定**

给 `ReconcileZone`/`ReconcileCard` 增加内部布尔参数 `preserveExistingFrontLineSlot`。仅在以下条件全部满足时保留现有 parent：

```csharp
preserveExistingFrontLineSlot &&
card.Zone == CardZone.FrontLine &&
visual.transform.IsChildOf(root) &&
visual.transform.parent != root
```

否则继续调用现有 `ResolveParent`。`ApplySnapshot` 在 `deferredBlockSequence != null` 时为双方 FrontLine 传入 true；Hand、Life、RevealedLife、EnergyLine、Outside、Removed 不锁位。

新增私有 `ReconcileDeferredFrontLines()`：

- 从 `latestAcceptedSnapshot` 读取双方 FrontLine。
- 清空双方前线 4 个槽位的 BP badge。
- 以新的 `desired` 集合调用 FrontLine 的正常 `ReconcileZone`，不再保留旧 parent。
- 不重新渲染手牌、生命区、场外区或任何 Panel。

在 `CompleteDeferredDamagePresentation` 与 `CancelDeferredDamagePresentation` 中，若 `deferredBlockSequence == sequence`，先调用 `ReconcileDeferredFrontLines()`，再执行现有 Trigger/Block Panel 恢复。`ResetForNewMatch` 和 recovery 继续通过现有全量快照路径清理锁位状态，不增加第二套状态模型。

- [ ] **Step 6：运行聚焦 PlayMode 测试并确认 GREEN**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected：新增旋转、锁位、完成补位与取消恢复测试全部通过；完整 Networking PlayMode 0 failed。

- [ ] **Step 7：检查并提交 Task 2**

```powershell
git diff --check
git diff -- Assets/Script/Network/Presentation/UACombatAnimationController.cs Assets/Script/Network/Presentation/UABattlePresenter.cs Assets/Tests/PlayMode/UACombatAnimationTests.cs Assets/Tests/PlayMode/UABattlePresenterTests.cs
git add -- Assets/Script/Network/Presentation/UACombatAnimationController.cs Assets/Script/Network/Presentation/UABattlePresenter.cs Assets/Tests/PlayMode/UACombatAnimationTests.cs Assets/Tests/PlayMode/UABattlePresenterTests.cs
git commit -m "fix: preserve block animation staging"
```

Expected：提交不包含 `.superpowers/sdd`、测试结果 XML 或 Addressables linker 文件。

### Task 3：完整验证、构建、保护部署与人工验收

**Files:**
- Verify: `FYP.UA.MatchCore.csproj`
- Verify: `Assets/Tests/EditMode/AttackResolutionTests.cs`
- Verify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`
- Verify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Generate: `Build/CardContentVerification/Windows/`
- Deploy: `D:\FYP`，保护 `D:\FYP\Cards` 与 `D:\FYP\FYP.zip`

**Interfaces:**
- Consumes: Task 1 与 Task 2 的提交。
- Produces: 通过自动测试与审计、可供用户执行三项人工验收的 Windows Player。

- [ ] **Step 1：验证 MatchCore 编译与相关 EditMode 测试**

```powershell
dotnet restore '.\FYP.UA.MatchCore.csproj' --ignore-failed-sources
dotnet build '.\FYP.UA.MatchCore.csproj' --no-restore
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected：编译 0 errors；相关 EditMode 测试 0 failed。

- [ ] **Step 2：重新运行完整 Networking PlayMode**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected：0 failed；记录总测试数。运行后恢复受保护的 `TestResults-PlayMode.xml`，并清理由本轮 Unity 产生且基线不存在的 `link.xml` 与 `.meta`。

- [ ] **Step 3：做最终代码审查与差异保护检查**

确认从 `c1198eb5` 到当前 HEAD 只包含本计划所列代码、测试和计划文档；检查 index clean，且现有 `.superpowers/sdd` 文件内容没有被覆盖或暂存。

- [ ] **Step 4：生成并审计干净 Windows Player**

关闭测试 Unity Editor 后，精确清理 `Build\CardContentVerification\Windows` 生成目录，并运行现有：

```powershell
$project = (Resolve-Path '.').Path
$log = Join-Path $project ('Logs\WindowsBuild-BlockFix-' +
    [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ') + '.log')
$arguments = @('-batchmode','-nographics','-projectPath',$project,
    '-executeMethod',
    'FYP.CardContent.Editor.CardContentPlayerBuildVerifier.BuildAndVerifyWindows',
    '-quit','-logFile',$log)
$process = Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
```

Expected：Unity exit 0；新审计 `BuildResult=Succeeded`、`TotalErrors=0`、`ForbiddenEntries=[]`。

- [ ] **Step 5：保护数据并部署**

记录 `D:\FYP\Cards` 文件数、总字节与 `active-version.json` SHA-256，并确认 `D:\FYP\FYP.zip` 状态。创建时间戳 Player 备份，只替换 Player 程序文件；逐文件核对 staging、deployed 和启动后 SHA-256。不得移动、删除或覆盖 Cards 与 zip。

Expected：Player 文件 0 hash mismatch；Cards 三项指纹前后一致；zip 状态不变。

- [ ] **Step 6：启动 Player 并交给用户人工验收**

```powershell
Start-Process -FilePath 'D:\FYP\FYP.exe' -WorkingDirectory 'D:\FYP'
```

人工验收：

1. Double Block 第一次阻挡：完整约 3 秒动画，拦截时横置，结束后竖直留在前线。
2. 普通存活阻挡：拦截时横置，结束后仍横置。
3. 1 号位阻挡战败：2、3 号位在动画期间保持原位，动画结束后才补到 1、2 号位。

Expected：三项通过，Trigger 与 Panel 顺序和现有规则结果不变。
