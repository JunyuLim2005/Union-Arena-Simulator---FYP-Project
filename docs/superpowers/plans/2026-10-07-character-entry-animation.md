# 角色卡登场动画 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 为角色卡从手牌、Sideline 或 Removed 进入前线、能源线或 Raid 叠层增加约 1.2 秒“滑入定格”演出，并保证 Entry → Draw → Panel 的视觉顺序。

**Architecture:** 新建纯快照差异规划器 `UAEntryAnimationPlanner`，把角色来源与目标编码为现有 `UACombatAnimationCue`；新 Raid 顶层直接作为目标，不增加未使用的 Raid 标记。`UACombatAnimationController` 继续作为唯一动画队列；Presenter 在权威快照重绘后建立目标代理、只隐藏目标顶层正面，并把 Entry 与 Draw 合并为同一顺序序列。规则层、网络 DTO 和命令处理器不改动。

**Tech Stack:** Unity 6、C#、UGUI、NUnit/Unity Test Framework、`FYP.UA.Networking.Tests`、Windows Player 构建审计。

## Global Constraints

- 只为 `Character` 生成动画；Field 与 Event 不播放。
- 来源只包括 Hand、Outside（Sideline）与 Removed；目标只包括 FrontLine、EnergyLine 与 Raid 顶层。
- 本地从下方来源区滑入，对手从上方来源区滑入；对手角色从动画开始即显示正面。
- 单张总时长约 1.2 秒，落地峰值缩放约 108%，并产生一次短暂闪光。
- 同 revision 多张角色逐张播放；顺序必须是 Entry → Draw → 最新 Panel。
- Raid 只移动最上方 Raid 卡，Body 全程留在目标槽。
- 前线/能源线互移、槽位补位、重复快照、旧 revision、新对局和恢复快照不得误播。
- 不修改登场、Raid、费用、效果、Trigger、Panel 内容、攻击或其他领域规则；不修改网络 DTO。
- 重连不补播历史动画；完成、取消、Disable、新对局和恢复不得残留代理、隐藏卡或旧 Panel。
- 不新增第三方依赖，不建立第二套动画队列。
- 保护 `.superpowers/sdd/**`、两份根目录 TestResults XML 与 `Assets/AddressableAssetsData/link.xml*`。
- 部署不得移动、删除或覆盖 `D:\FYP\Cards` 与 `D:\FYP\FYP.zip`。
- 所有设计、进度、审查和完成报告使用中文。

---

## 文件结构

- Create: `Assets/Script/Network/Presentation/UAEntryAnimationPlanner.cs`：识别 Character 来源、目标、Raid 与稳定顺序。
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`：Entry cue、来源锚点与 1.2 秒播放逻辑。
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`：事件 revision、Entry/Draw 队列、顶层正面隐藏和 Panel 延后。
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`：Planner 与 Controller 测试。
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`：Presenter、Raid Body、Panel 与生命周期测试。

### Task 1：规划角色来源、目标与 Raid 顶层

**Files:**
- Create: `Assets/Script/Network/Presentation/UAEntryAnimationPlanner.cs`
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: 前后 `PlayerSnapshot`、viewer、同 revision 的 CardPlayed/Raid revision。
- Produces: `UAEntryAnimationPlanner.Build(...)`、`UACombatAnimationCue.EntrySourceZone` 与 `DestinationKey`。

- [ ] **Step 1：写入 Planner 失败测试**

新增真实 snapshot 测试；Character 用 `PrintedBP=4000`，Field/Event 用 `PrintedBP=null`：

```csharp
[Test]
public void EntryPlannerFindsHandOutsideRemovedAndRaidCharacters()
{
    PlayerSnapshot before = EntrySnapshot(1,
        EntryPlayer(0,
            hand: EntryZone(EntryCard("hand", 0, CardZone.Hand, 0),
                EntryCard("raid", 0, CardZone.Hand, 1)),
            outside: EntryZone(EntryCard("outside", 0,
                CardZone.Outside, 0)),
            removed: EntryZone(EntryCard("removed", 0,
                CardZone.Removed, 0)),
            front: EntryZone(EntryCard("body", 0,
                CardZone.FrontLine, 2))), EntryPlayer(1));
    PlayerSnapshot after = EntrySnapshot(2,
        EntryPlayer(0,
            front: EntryZone(
                EntryCard("hand", 0, CardZone.FrontLine, 0),
                EntryCard("raid", 0, CardZone.FrontLine, 2,
                    new[] { EntryLayer("body", 0), EntryLayer("raid", 0) })),
            energy: EntryZone(
                EntryCard("outside", 0, CardZone.EnergyLine, 0),
                EntryCard("removed", 0, CardZone.EnergyLine, 1))),
        EntryPlayer(1));

    UACombatAnimationCue[] cues = UAEntryAnimationPlanner.Build(
        before, after, new PlayerId(0), 2, 2).ToArray();

    Assert.That(cues.Select(c => c.DestinationKey), Is.EqualTo(new[]
    {
        "instance:hand", "instance:raid",
        "instance:outside", "instance:removed"
    }));
    Assert.That(cues.Select(c => c.EntrySourceZone), Is.EqualTo(new[]
    {
        CardZone.Hand, CardZone.Hand,
        CardZone.Outside, CardZone.Removed
    }));
    Assert.That(cues.Single(c => c.DestinationKey == "instance:raid")
        .SourceKeys, Is.EqualTo(new[] { "instance:raid" }));
}

[Test]
public void EntryPlannerUsesOpponentHiddenHandCount()
{
    PlayerSnapshot before = EntrySnapshot(4, EntryPlayer(0),
        EntryPlayer(1, hand: new ZoneSnapshot(2, new[]
        {
            HiddenEntryCard("back-a", 1, 0),
            HiddenEntryCard("back-b", 1, 1)
        })));
    PlayerSnapshot after = EntrySnapshot(5, EntryPlayer(0),
        EntryPlayer(1,
            hand: new ZoneSnapshot(1,
                new[] { HiddenEntryCard("back-b", 1, 0) }),
            front: EntryZone(EntryCard("public", 1,
                CardZone.FrontLine, 0))));

    UACombatAnimationCue cue = UAEntryAnimationPlanner.Build(
        before, after, new PlayerId(0), 5).Single();
    Assert.That(cue.EntrySourceZone, Is.EqualTo(CardZone.Hand));
    Assert.That(cue.AttackingPlayer, Is.EqualTo(new PlayerId(1)));
}
```

另加：Field/Event 不产生 cue；FrontLine→EnergyLine 不产生 cue；同 revision 多卡按玩家、Front/Energy、slot、instance ID 稳定排序；重复/旧 revision 与不同 MatchId 返回空。

- [ ] **Step 2：运行完整 Networking 并确认 RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode `
  -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected：明确缺少 Planner、Entry cue 与元数据；没有 XML 的 Licensing 尝试不算 RED。

- [ ] **Step 3：实现 cue 元数据与纯 Planner**

在 cue enum 加入 `Entry`。在 `UACombatAnimationCue` 构造器加入：

```csharp
CardZone? entrySourceZone = null
```

并保存 `EntrySourceZone` 只读属性；`DestinationKey` 继续复用现有字段。

创建 Planner，使用以下入口和核心规则：

```csharp
internal static IReadOnlyList<UACombatAnimationCue> Build(
    PlayerSnapshot previous, PlayerSnapshot current, PlayerId viewer,
    long characterPlayedRevision = -1,
    long raidPerformedRevision = -1)
```

```csharp
CardSnapshot[] candidates = next.FrontLine.Cards
    .Concat(next.EnergyLine.Cards)
    .Where(card => card.PrintedBP.HasValue &&
        !string.IsNullOrWhiteSpace(card.InstanceId) &&
        !oldBoard.Contains(card.InstanceId))
    .OrderBy(card => card.Zone == CardZone.FrontLine ? 0 : 1)
    .ThenBy(card => card.Slot)
    .ThenBy(card => card.InstanceId, StringComparer.Ordinal)
    .ToArray();
```

对每个 candidate 依次在旧 Hand、Outside、Removed 查同 instance。对手隐藏手牌无法匹配 instance 时，只有 `old.Hand.Count - next.Hand.Count > 0` 且同 revision 有 CardPlayed/Raid 信号，或隐藏手牌减少数恰好等于所有未解析 candidate 数时，才把来源判为 Hand。每个 cue 必须是：

```csharp
string key = "instance:" + card.InstanceId;
new UACombatAnimationCue(
    UACombatAnimationCueType.Entry,
    next.Id, next.Id, new[] { key },
    destinationKey: key,
    entrySourceZone: source);
```

- [ ] **Step 4：运行完整 Networking 并确认 GREEN**

Run：与 Step 2 相同。Expected：新增 Planner 测试和完整程序集 0 failed；记录总数、日志和 XML。

- [ ] **Step 5：提交 Task 1**

```powershell
git add -- `
  'Assets/Script/Network/Presentation/UAEntryAnimationPlanner.cs' `
  'Assets/Script/Network/Presentation/UACombatAnimationController.cs' `
  'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git diff --cached --check
git commit -m "feat: plan character entry animations"
```

### Task 2：播放约 1.2 秒滑入定格

**Files:**
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: Task 1 的 Entry cue。
- Produces: `ConfigureEntryAnchors(...)` 与 `PlayEntry(...)`；现有 Prepare/Enqueue 不变。

- [ ] **Step 1：写入 Controller 失败测试**

创建真实 Canvas、六个来源锚点和两个带正面 Sprite 的目标视觉，验证：

```csharp
[UnityTest]
public IEnumerator EntrySlidesFromAnchorAndSettlesInAboutOnePointTwoSeconds()
{
    EntryControllerFixture f = CreateEntryControllerFixture();
    try
    {
        f.PlayerHand.anchoredPosition = new Vector2(0f, -260f);
        f.Target.anchoredPosition = new Vector2(120f, 40f);
        UACombatPreparedSequence sequence = f.Controller.Prepare(
            new[] { EntryCue("instance:entry", 0, CardZone.Hand) },
            _ => f.Target.gameObject);
        float started = Time.realtimeSinceStartup;
        f.Controller.Enqueue(sequence);
        yield return null;
        UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single();
        Assert.That(proxy.Rect.anchoredPosition.y, Is.LessThan(-180f));
        while (Time.realtimeSinceStartup - started < 0.82f)
            yield return null;
        Assert.That(Vector2.Distance(proxy.Rect.anchoredPosition,
            f.Target.anchoredPosition), Is.LessThan(30f));
        Assert.That(proxy.Rect.localScale.x,
            Is.GreaterThan(f.Target.localScale.x * 1.02f));
        while (f.Controller.IsPlaying)
            yield return null;
        Assert.That(Time.realtimeSinceStartup - started,
            Is.InRange(1.1f, 1.5f));
    }
    finally { f.Dispose(); }
}
```

另加：两个 cue 在 0.7 秒时只有第一个 active、1.5 秒时第二个 active；对手 Hand 从上方开始；Outside/Removed 使用各自锚点；代理 Sprite 等于目标正面；CancelAll 后代理为 0。

- [ ] **Step 2：运行完整 Networking 并确认 RED**

Run：Task 1 Step 2 命令。Expected：Entry 无播放分支/锚点，新增测试失败。

- [ ] **Step 3：实现最小播放逻辑**

新增常量：

```csharp
private const float EntryFlightDuration = 0.72f;
private const float EntrySettleDuration = 0.33f;
private const float EntryHoldDuration = 0.15f;
private const float EntryTotalDuration = 1.20f;
```

新增六个 Transform 字段和：

```csharp
internal void ConfigureEntryAnchors(
    Transform localHand, Transform remoteHand,
    Transform localOutside, Transform remoteOutside,
    Transform localRemoved, Transform remoteRemoved)
```

`Prepare` 即使没有代理也保留 Entry cue；`PlayQueue` 增加 Entry 分支。`PlayEntry` 必须：

1. 从 `EntrySourceZone` 与玩家座位取得区域中心；无锚点时退到 Overlay 上/下边缘。
2. 目标代理初始 `alpha=0`、scale 84%。
3. 0.72 秒滑到目标并放大到 108%。
4. 触发既有 `Flash`，0.33 秒回到 100%。
5. 保持 0.15 秒后隐藏代理。
6. 无目标 proxy 时在来源位置播放 1.2 秒 `PLAY!` fallback，完成 callback 仍须执行。

- [ ] **Step 4：运行完整 Networking 并确认 GREEN**

Run：Task 1 Step 2 命令。Expected：来源、时长、正面、逐张队列与取消测试通过；完整程序集 0 failed。

- [ ] **Step 5：提交 Task 2**

```powershell
git add -- `
  'Assets/Script/Network/Presentation/UACombatAnimationController.cs' `
  'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git diff --cached --check
git commit -m "feat: play character entry animations"
```

### Task 3：整合权威快照、Raid Body、Draw 与 Panel 生命周期

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: Task 1 Planner 与 Task 2 Controller。
- Produces: `deferredEntrySequence`、Entry/Draw 合并序列、顶层正面隐藏/恢复及生命周期清理。

- [ ] **Step 1：写入 Presenter 失败测试**

使用真实 Presenter、Controller、Graphic prefab、槽位和记录型 Effect view：

```csharp
[UnityTest]
public IEnumerator CharacterEntryFinishesBeforeLatestEffectPanel()
{
    PresenterFixture fixture = CreatePresenterFixture();
    UseGraphicCardPrefab(fixture.Presenter);
    RecordingEffectCardView view = BindDrawEffectView(fixture);
    CardSnapshot hand = Card("entry", "DEF/ENTRY", null, 0,
        CardZone.Hand, 0);
    CardSnapshot front = Card("entry", "DEF/ENTRY", null, 0,
        CardZone.FrontLine, 0, printedBP: 4000, currentBP: 4000);
    EffectSessionSnapshot effect = CreateCardSession(
        "entry-effect", EffectSessionKind.Generic,
        new EffectSessionCandidateSnapshot(
            "entry-choice", "DEF/ENTRY", "Entry"));
    fixture.Presenter.ApplySnapshot(Snapshot(1,
        Player(0, hand: Zone(hand)), Player(1)));
    fixture.Presenter.ApplyEvents(new[]
    {
        new MatchEvent(2, 1, MatchEventType.CardPlayed, "character")
    });
    fixture.Presenter.ApplySnapshot(Snapshot(2,
        Player(0, front: Zone(front)), Player(1),
        effectSession: effect));

    UACombatAnimationController controller = fixture.Presenter
        .GetComponent<UACombatAnimationController>();
    Image face = FindPresented(fixture.PlayerFront, "entry")
        .Find("Front").GetComponent<Image>();
    Assert.That(controller.IsPlaying, Is.True);
    Assert.That(face.enabled, Is.False);
    Assert.That(view.IsOpen, Is.False);
    while (controller.IsPlaying)
        yield return null;
    Assert.That(face.enabled, Is.True);
    Assert.That(view.IsOpen, Is.True);
}
```

增加下列测试并使用 5 秒 deadline，避免无界等待：

- Raid：动画中主 Front Image disabled，但 `RaidLayers/body/Front` active；结束后顶层恢复。
- Entry+Draw：约 1.3 秒时 Entry 已完成而 Draw destination 仍隐藏；完整队列结束后 Draw 与 Panel 才显示。
- Outside/Removed：代理起点接近正确来源 Transform。
- 对手 Hand：起点在 opponentHand，代理 Sprite 为公开目标正面。
- 多张 Entry：逐张显示，Panel 在最后一张后打开一次。
- CancelAll、Disable、BeginRecovery、新 MatchId：下一帧面图恢复、代理数 0、旧 Panel 不打开、事件 revision 清空。

- [ ] **Step 2：运行完整 Networking 并确认 RED**

Run：Task 1 Step 2 命令。Expected：Entry 不播放、Panel 提前出现、Raid 顶层未隐藏；新增测试按这些行为失败。

- [ ] **Step 3：缓存事件并配置来源锚点**

新增：

```csharp
private long characterPlayedEventRevision = -1;
private long raidPerformedEventRevision = -1;
private UACombatPreparedSequence deferredEntrySequence;
```

`ApplyEvents` 记录：

```csharp
if (item.EventType == MatchEventType.CardPlayed &&
    string.Equals(item.Payload, "character", StringComparison.Ordinal))
    characterPlayedEventRevision = item.Revision;
else if (item.EventType == MatchEventType.RaidPerformed)
    raidPerformedEventRevision = item.Revision;
```

`ConfigureCombatAnimation` 追加六个来源锚点。接受 snapshot revision 后清除不再可消费的 event revision；recovery、新对局、Destroy 清为 `-1`。

- [ ] **Step 4：规划并准备 Entry→Draw 合并序列**

在旧/新快照比较阶段调用：

```csharp
IReadOnlyList<UACombatAnimationCue> entryCues = !recovery &&
    latestAcceptedSnapshot != null && isActiveAndEnabled &&
    !recoveryInProgress
        ? UAEntryAnimationPlanner.Build(
            latestAcceptedSnapshot, snapshot,
            new PlayerId(localPlayerSeat),
            characterPlayedEventRevision,
            raidPerformedEventRevision)
        : Array.Empty<UACombatAnimationCue>();
```

权威 `ReconcilePlayer` 完成后，只 Prepare 一次：

```csharp
UACombatAnimationCue[] presentationCues = entryCues
    .Concat(drawCues).ToArray();
UACombatPreparedSequence preparedPresentation =
    presentationCues.Length == 0 ? null :
    combatAnimation?.Prepare(presentationCues, ResolveCombatVisual);
```

删除旧的单独 `preparedDraw` Prepare/Enqueue；Draw-only 快照仍走同一路径。

- [ ] **Step 5：只隐藏顶层正面并逐 cue 恢复**

不得隐藏 Card root。使用 Entry prepared proxy 的 `SourceImage`：

```csharp
private static IReadOnlyDictionary<string, Image> HideEntryFaces(
    UACombatPreparedSequence sequence)
{
    var hidden = new Dictionary<string, Image>(StringComparer.Ordinal);
    foreach (UACombatPreparedCue item in sequence?.Cues ??
             Array.Empty<UACombatPreparedCue>())
    {
        if (item.Cue.Type != UACombatAnimationCueType.Entry)
            continue;
        UACombatVisualProxy proxy = item.Proxies.FirstOrDefault(candidate =>
            candidate.Key == item.Cue.DestinationKey);
        if (proxy?.SourceImage == null)
            continue;
        proxy.SourceImage.enabled = false;
        hidden[item.Cue.DestinationKey] = proxy.SourceImage;
    }
    return hidden;
}
```

Cue completion：Entry 恢复对应 Image，Draw 调用现有 `CompleteDrawCue`。Sequence completion/cancellation 必须先无条件恢复全部 Entry Image 与 Draw CanvasGroup，再核对 sequence 身份并清除 `deferredEntrySequence`/`deferredDrawSequence`，最后调用 `PresentLatestPanelsAfterAnimations()`。

- [ ] **Step 6：接入 Panel gate 与生命周期清理**

当合并 sequence 含 Entry/Draw 时，相应 deferred 字段都指向同一 sequence。`deferAnyPanel` 与 `PresentLatestPanelsAfterAnimations` 加入 `deferredEntrySequence != null`。

只 Enqueue 一次：

```csharp
combatAnimation.Enqueue(preparedPresentation,
    () => CompleteDeferredPresentation(preparedPresentation,
        hiddenEntries, hiddenDrawCards),
    () => CancelDeferredPresentation(preparedPresentation,
        hiddenEntries, hiddenDrawCards),
    cue => CompletePresentationCue(cue,
        hiddenEntries, hiddenDrawCards));
```

OnDestroy、OnDisable、BeginRecovery、recovery snapshot、ResetForNewMatch 全部清空 Entry 状态。取消 callback 即使 sequence 字段已清空，也必须恢复所有 Image；inactive 时延用现有 `restoreAnimationPanelsOnEnable`，不得重开旧 Panel。

- [ ] **Step 7：运行完整 Networking 并确认 GREEN**

Run：Task 1 Step 2 命令。Expected：普通登场、Raid Body、Entry→Draw→Panel、来源与生命周期测试全部通过；完整程序集 0 failed。

- [ ] **Step 8：提交 Task 3**

```powershell
git add -- `
  'Assets/Script/Network/Presentation/UABattlePresenter.cs' `
  'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git diff --cached --check
git commit -m "feat: sequence character entry presentation"
```

### Task 4：完整验证、最终审查、Windows 构建与保护部署

**Files:**
- Verify: `FYP.UA.MatchCore.csproj`
- Verify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`
- Verify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Generate: `Build/CardContentVerification/Windows/`
- Deploy: `D:\FYP`，保护 `D:\FYP\Cards` 与 `D:\FYP\FYP.zip`

**Interfaces:**
- Consumes: Tasks 1–3 的已批准提交。
- Produces: 自动验证、最终审查与可供人工验收的 Windows Player。

- [ ] **Step 1：记录保护基线**

把下列对象的存在状态、文件数、总字节与 SHA-256 记录并备份到 `Logs/CharacterEntryFinal-<UTC>/`，不得用 Git 覆盖用户文件：

- `.superpowers/sdd/**`
- `TestResults-EditMode.xml`、`TestResults-PlayMode.xml`
- `Assets/AddressableAssetsData/link.xml*`
- `D:\FYP\Cards` 文件数、总字节、`active-version.json` SHA-256
- `D:\FYP\FYP.zip` 存在状态与 SHA-256

- [ ] **Step 2：验证 MatchCore 与 Networking**

```powershell
dotnet restore '.\FYP.UA.MatchCore.csproj' --ignore-failed-sources
dotnet build '.\FYP.UA.MatchCore.csproj' --no-restore
& '.\Tools\RunUnityTests.ps1' -Platform EditMode `
  -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode `
  -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected：MatchCore 0 errors；本任务相关测试 0 failed；完整 Networking 0 failed。完整 EditMode 若仍只有既有 `UAEnglishUiAuditTests` 两项场景文案失败，明确报告且确认相关场景/测试相对 `609c8ebf` 未修改，不得声称全绿。

运行后恢复根目录 XML 原哈希；只删除本轮生成且基线不存在的 link 文件。

- [ ] **Step 3：最终整分支审查**

以 `609c8ebf` 为 base、当前实现 HEAD 为 head 生成 commit list、stat 与 `git diff -U10` review package。审查：

- Hand/Outside/Removed 与 Raid 不误判场上移动。
- 对手隐藏手牌不泄露未公开身份。
- Raid Body 动画期间不隐藏。
- Entry/Draw 共用 sequence 不提前或重复恢复 Panel。
- 完成、取消、Disable、新对局、恢复不残留 Image 或 event revision。
- Draw、Attack、Block、LifeDamage 不回归。

Critical/Important 必须修复、验证并重新审查。

- [ ] **Step 4：构建并审计 Windows Player**

精确确认输出目录是项目内 `Build\CardContentVerification\Windows`，只清理该目录，然后运行：

```powershell
$entryProject = (Resolve-Path '.').Path
$entryLog = Join-Path $entryProject (
  'Logs\WindowsBuild-CharacterEntry-' +
  [DateTime]::UtcNow.ToString('yyyyMMddTHHmmssfffZ') + '.log')
$entryArguments = @(
  '-batchmode', '-nographics', '-projectPath', $entryProject,
  '-executeMethod',
  'FYP.CardContent.Editor.CardContentPlayerBuildVerifier.BuildAndVerifyWindows',
  '-quit', '-logFile', $entryLog)
$entryProcess = Start-Process `
  -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' `
  -ArgumentList $entryArguments -Wait -PassThru -WindowStyle Hidden
exit $entryProcess.ExitCode
```

Expected：Unity exit 0；新 audit 为 `BuildResult=Succeeded`、`TotalErrors=0`、`ForbiddenEntries=[]`。

- [ ] **Step 5：备份并保护部署**

确认当前 `D:\FYP\FYP.exe` 进程路径后只停止该进程。创建时间戳 Player 备份，只替换 Player 白名单程序文件；不得删除 D:\FYP 根目录，不得操作 Cards 或 zip。

核对原部署→backup、staging→deployed、staging→启动后均为 0 hash mismatch；Cards 文件数/总字节/active-version SHA-256 不变；FYP.zip 状态与哈希不变。

- [ ] **Step 6：启动 Player 并交给用户验收**

```powershell
Start-Process -FilePath 'D:\FYP\FYP.exe' `
  -WorkingDirectory 'D:\FYP' -PassThru
```

记录 PID、Path、HasExited、Responding。人工验收：

1. 本地手牌角色从下方滑入前线与能源线，约 1.2 秒且有 108% 回弹闪光。
2. 对手手牌角色从上方滑入，开始即显示正面。
3. Sideline 与 Removed 分别从对应区域滑入。
4. Raid 只移动顶层 Raid 卡，Body 全程留在目标槽。
5. 多张角色逐张演出。
6. 同 revision 顺序为 Entry → Draw → Panel。
7. 场上移动、补位与恢复不误播。

Expected：自动验证、audit、部署哈希与数据保护满足要求；七项人工视觉验收留给用户，不得用自动测试代替。
