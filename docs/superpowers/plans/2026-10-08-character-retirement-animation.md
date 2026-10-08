# 角色退场动画 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 为角色从 FrontLine／EnergyLine 正式进入 Sideline 增加约 1.2 秒退场演出，并保证 Raid 整叠、战斗败退衔接、场地冻结以及“退场 → 登场 → 抽卡 → 最新 Panel”的顺序正确。

**Architecture:** 新建纯快照差异规划器 `UARetirementAnimationPlanner`，只根据前后权威快照识别从场上进入 Outside 的 Character，并排除已由 Block cue 负责的败退。`UACombatAnimationController` 继续作为唯一动画队列，新增 Retirement 播放分支、Raid 整叠代理及 Block 败退至 Sideline 的结果阶段；`UABattlePresenter` 在重绘前捕获旧场地代理，在重绘后隐藏目标 Sideline 视觉、冻结场地槽位，并用 sequence ownership 防止旧回调释放新动画。领域规则、网络 DTO、场景和 Prefab 均不改动。

**Tech Stack:** Unity 6、C#、UGUI、NUnit/Unity Test Framework、`FYP.UA.Networking.Tests`、Windows Player 构建审计。

## Global Constraints

- 只处理 Character 从 FrontLine／EnergyLine 进入 Outside（Sideline）的正式退场；进入 Removed、Hand、Deck 或其他区域不播放。
- 普通退场总时长约 1.2 秒：抬起震动、退场闪光、缩小并沿弧线滑向所属玩家 Sideline。
- Raid 顶卡与 Body 保持原叠放关系并作为一个动画组；不得拆成多个 cue。
- 同一权威变化中的多组退场逐组播放：本地玩家先、对手后；前线先、能源线后；同区按旧槽位从左到右，最后按 instance ID 稳定排序。
- 战斗败退沿用 Block cue；碰撞后直接滑向 Sideline，不另播普通 Retirement cue。
- 同一轮演出顺序固定为退场／Block → Entry → Draw → 最新权威 Panel。
- 退场期间前线和能源线剩余角色保持旧槽位；全部退场结束后才按最新快照统一补位。
- Sideline 对应实体在所属 cue 完成前隐藏；每组完成后逐组释放，旧 sequence 回调不得释放新 sequence 持有的视觉。
- 初次快照、Recovery、断线重连、重复或旧 revision、新对局恢复均不补播。
- 缺失来源视觉时仍播放约定时长的 fallback 和目标闪光，不得阻塞后续动画或 Panel。
- 对手公开角色须等待真实正面卡图加载后再开始退场，不得以 placeholder 完成演出。
- Disable、销毁、取消、Recovery 和新对局必须销毁代理、恢复隐藏视觉并按最新快照恢复场地布局。
- 不修改退场、CardMoved、Trigger、Raid、BP、Double Block、效果或胜负判定；不修改网络 DTO。
- 不新增第三方依赖，不建立第二套动画队列，不修改场景或 Prefab。
- 保护现有 `.superpowers/sdd/**`、`.superpowers/brainstorm/**`、`.superpowers/character-entry-sdd/**`、根目录 TestResults XML 与 `Assets/AddressableAssetsData/link.xml*`；不得暂存这些既有内容。
- 部署不得移动、删除或覆盖 `D:\FYP\Cards` 与 `D:\FYP\FYP.zip`。
- Windows 截图崩溃／D3D11 窗口化为独立待办，本计划不得混入该修复。
- 所有设计、进度、审查和完成报告使用中文。

---

## 文件结构

- Create: `Assets/Script/Network/Presentation/UARetirementAnimationPlanner.cs`：识别合法退场、稳定排序并过滤 Block 已负责的败退。
- Create: `Assets/Script/Network/Presentation/UARetirementAnimationPlanner.cs.meta`：由 Unity 生成并随 Planner 一并提交。
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`：Retirement cue、Raid 整叠代理、1.2 秒播放与 Block→Sideline 结果阶段。
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`：旧视觉捕获、目标隐藏、场地冻结、队列顺序、Panel gate 与生命周期恢复。
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`：Planner、Controller、Raid、fallback 与 Block 目标测试。
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`：Presenter 顺序、逐组释放、场地冻结、Panel 与生命周期测试。

### Task 1：规划合法退场、稳定顺序与 Block 去重

**Files:**
- Create: `Assets/Script/Network/Presentation/UARetirementAnimationPlanner.cs`
- Create: `Assets/Script/Network/Presentation/UARetirementAnimationPlanner.cs.meta`
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: `PlayerSnapshot previous`、`PlayerSnapshot current`、`PlayerId viewer`、Block cues 的 `DefeatedKey` 集合。
- Produces: `UARetirementAnimationPlanner.Build(PlayerSnapshot, PlayerSnapshot, PlayerId, IReadOnlyCollection<string>)`；`UACombatAnimationCueType.Retirement`；cue 的 `RetirementSourceZone`、`RetirementSourceSlot` 与 `DestinationKey`。

- [ ] **Step 1：写入 Planner 失败测试**

在 `UACombatAnimationTests.cs` 复用现有 `EntrySnapshot`、`EntryPlayer`、`EntryCard`、`EntryLayer`、`EntryZone` helper，并加入：

```csharp
[Test]
public void RetirementPlannerOrdersLocalThenOpponentFrontThenEnergyByOldSlot()
{
    PlayerSnapshot before = EntrySnapshot(10,
        EntryPlayer(0,
            front: EntryZone(
                EntryCard("remote-front-2", 0, CardZone.FrontLine, 2),
                EntryCard("remote-front-0", 0, CardZone.FrontLine, 0))),
        EntryPlayer(1,
            front: EntryZone(
                EntryCard("local-front-3", 1, CardZone.FrontLine, 3),
                EntryCard("local-front-1", 1, CardZone.FrontLine, 1)),
            energy: EntryZone(
                EntryCard("local-energy-0", 1, CardZone.EnergyLine, 0))));
    PlayerSnapshot after = EntrySnapshot(11,
        EntryPlayer(0, outside: EntryZone(
            EntryCard("remote-front-0", 0, CardZone.Outside, 0),
            EntryCard("remote-front-2", 0, CardZone.Outside, 1))),
        EntryPlayer(1, outside: EntryZone(
            EntryCard("local-front-1", 1, CardZone.Outside, 0),
            EntryCard("local-front-3", 1, CardZone.Outside, 1),
            EntryCard("local-energy-0", 1, CardZone.Outside, 2))));

    UACombatAnimationCue[] cues = UARetirementAnimationPlanner.Build(
        before, after, new PlayerId(1)).ToArray();

    Assert.That(cues.Select(cue => cue.DestinationKey), Is.EqualTo(new[]
    {
        "instance:local-front-1", "instance:local-front-3",
        "instance:local-energy-0",
        "instance:remote-front-0", "instance:remote-front-2"
    }));
    Assert.That(cues.Select(cue => cue.RetirementSourceZone), Is.EqualTo(new[]
    {
        CardZone.FrontLine, CardZone.FrontLine, CardZone.EnergyLine,
        CardZone.FrontLine, CardZone.FrontLine
    }));
    Assert.That(cues.Select(cue => cue.RetirementSourceSlot),
        Is.EqualTo(new[] { 1, 3, 0, 0, 2 }));
    Assert.That(cues.All(cue =>
        cue.Type == UACombatAnimationCueType.Retirement), Is.True);
}

[Test]
public void RetirementPlannerTreatsRaidStackAsOneCueAndFiltersBlockDefeat()
{
    CardSnapshot raid = EntryCard("raid", 0, CardZone.FrontLine, 0,
        new[] { EntryLayer("body", 0), EntryLayer("raid", 0) });
    CardSnapshot blocker = EntryCard("blocker", 1, CardZone.FrontLine, 1);
    PlayerSnapshot before = EntrySnapshot(20,
        EntryPlayer(0, front: EntryZone(raid)),
        EntryPlayer(1, front: EntryZone(blocker)));
    PlayerSnapshot after = EntrySnapshot(21,
        EntryPlayer(0, outside: EntryZone(
            EntryCard("raid", 0, CardZone.Outside, 0))),
        EntryPlayer(1, outside: EntryZone(
            EntryCard("blocker", 1, CardZone.Outside, 0))));

    UACombatAnimationCue cue = UARetirementAnimationPlanner.Build(
        before, after, new PlayerId(0),
        new[] { "instance:blocker" }).Single();

    Assert.That(cue.SourceKeys, Is.EqualTo(new[] { "instance:raid" }));
    Assert.That(cue.DestinationKey, Is.EqualTo("instance:raid"));
}
```

再加入一个参数化测试覆盖：Front/Energy→Removed、Front→Hand、Front→Deck/不存在、场内换槽、`PrintedBP=null`、null snapshot、不同 MatchId、相同／旧 revision 均返回空；当前 Outside 中原本已有的卡不得产生 cue。

- [ ] **Step 2：运行完整 Networking 并确认 RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode `
  -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected：测试发现缺少 `UARetirementAnimationPlanner`、`Retirement` enum 与退场元数据并失败；若 Unity Licensing 在测试发现前终止，则记录为环境阻塞，不得当作 RED 证据。

- [ ] **Step 3：扩展 cue 的最小退场元数据**

在 `UACombatAnimationCueType` 末尾加入 `Retirement`。在现有构造器末尾追加默认参数并保存只读属性，保持所有旧调用兼容：

```csharp
internal UACombatAnimationCue(
    UACombatAnimationCueType type,
    PlayerId attackingPlayer,
    PlayerId defendingPlayer,
    IEnumerable<string> sourceKeys,
    string defeatedKey = null,
    string destinationKey = null,
    bool revealDestinationFace = false,
    CardZone? entrySourceZone = null,
    CardZone? retirementSourceZone = null,
    int retirementSourceSlot = -1)
{
    // 保留现有赋值。
    RetirementSourceZone = retirementSourceZone;
    RetirementSourceSlot = retirementSourceSlot;
}

internal CardZone? RetirementSourceZone { get; }
internal int RetirementSourceSlot { get; }
```

- [ ] **Step 4：实现纯快照差异 Planner**

创建 `UARetirementAnimationPlanner.cs`，入口固定为：

```csharp
internal static IReadOnlyList<UACombatAnimationCue> Build(
    PlayerSnapshot previous,
    PlayerSnapshot current,
    PlayerId viewer,
    IReadOnlyCollection<string> combatDefeatedKeys = null)
```

实现规则：

```csharp
var excluded = new HashSet<string>(combatDefeatedKeys ??
    Array.Empty<string>(), StringComparer.Ordinal);

foreach (PlayerStateSnapshot oldPlayer in previous.Players
             .OrderBy(player => player.Id == viewer ? 0 : 1)
             .ThenBy(player => player.Id.Value))
{
    PlayerStateSnapshot nextPlayer = current.Players.FirstOrDefault(
        player => player.Id == oldPlayer.Id);
    if (nextPlayer == null)
        continue;

    var nextOutside = new HashSet<string>(nextPlayer.Outside.Cards
        .Where(card => !string.IsNullOrWhiteSpace(card.InstanceId))
        .Select(card => card.InstanceId), StringComparer.Ordinal);

    foreach (CardSnapshot card in oldPlayer.FrontLine.Cards
                 .Concat(oldPlayer.EnergyLine.Cards)
                 .Where(card => card.PrintedBP.HasValue &&
                     !string.IsNullOrWhiteSpace(card.InstanceId) &&
                     nextOutside.Contains(card.InstanceId))
                 .OrderBy(card => card.Zone == CardZone.FrontLine ? 0 : 1)
                 .ThenBy(card => card.Slot)
                 .ThenBy(card => card.InstanceId, StringComparer.Ordinal))
    {
        string key = "instance:" + card.InstanceId;
        if (excluded.Contains(key))
            continue;
        cues.Add(new UACombatAnimationCue(
            UACombatAnimationCueType.Retirement,
            oldPlayer.Id, oldPlayer.Id, new[] { key },
            destinationKey: key,
            retirementSourceZone: card.Zone,
            retirementSourceSlot: card.Slot));
    }
}
```

方法开头须拒绝 null、MatchId 不同与 `current.Revision <= previous.Revision`。Raid 仅以旧快照主卡 instance 建立一个 cue；`RaidLayers` 不单独遍历。

- [ ] **Step 5：生成 meta、运行 GREEN 并提交 Task 1**

先让 Unity 导入新脚本并生成 `UARetirementAnimationPlanner.cs.meta`；如果用文本补充 meta，只能生成新的唯一 GUID，不能复制现有 meta。随后重跑 Step 2 命令。

Expected：Planner 新测试与完整 Networking 0 failed；记录总测试数、日志和结果 XML。然后只暂存四个授权文件：

```powershell
git add -- `
  'Assets/Script/Network/Presentation/UARetirementAnimationPlanner.cs' `
  'Assets/Script/Network/Presentation/UARetirementAnimationPlanner.cs.meta' `
  'Assets/Script/Network/Presentation/UACombatAnimationController.cs' `
  'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git diff --cached --check
git commit -m "feat: plan character retirement animations"
```

### Task 2：播放普通退场并让 Block 败者飞向 Sideline

**Files:**
- Modify: `Assets/Script/Network/Presentation/UACombatAnimationController.cs`
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`

**Interfaces:**
- Consumes: Task 1 的 Retirement cue、现有 `ConfigureEntryAnchors(...)` 中的 `playerOutside`／`opponentOutside`、Block cue 的 `DefeatedKey`。
- Produces: `PlayRetirement(UACombatPreparedCue)`、`OutsidePosition(PlayerId)`、包含 Raid 子树的整叠代理；`Prepare(...)` 与 `Enqueue(...)` 对外签名不变。

- [ ] **Step 1：写入 Controller 失败测试**

扩展现有 `EntryControllerFixture` 或建立同等真实 Canvas fixture，加入：

```csharp
[UnityTest]
public IEnumerator RetirementLiftsFlashesAndReachesOwnersOutsideInAboutOnePointTwoSeconds()
{
    EntryControllerFixture f = new EntryControllerFixture(localSeat: 0);
    try
    {
        f.Target.anchoredPosition = new Vector2(-140f, -40f);
        var cue = new UACombatAnimationCue(
            UACombatAnimationCueType.Retirement,
            new PlayerId(0), new PlayerId(0),
            new[] { "instance:retiring" },
            destinationKey: "instance:retiring",
            retirementSourceZone: CardZone.FrontLine,
            retirementSourceSlot: 1);
        UACombatPreparedSequence sequence = f.Controller.Prepare(
            new[] { cue }, _ => f.Target.gameObject);
        UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single();
        Vector2 start = proxy.Rect.anchoredPosition;
        Vector2 outside = proxy.Rect.parent.InverseTransformPoint(
            f.Anchors[2].TransformPoint(f.Anchors[2].rect.center));
        float began = Time.realtimeSinceStartup;

        f.Controller.Enqueue(sequence);
        yield return new WaitForSecondsRealtime(0.3f);
        Assert.That(Vector2.Distance(proxy.Rect.anchoredPosition, start),
            Is.GreaterThan(2f));
        Assert.That(proxy.Rect.gameObject.activeSelf, Is.True);
        Assert.That(proxy.Rect.localScale.x, Is.GreaterThan(1f));
        yield return new WaitForSecondsRealtime(0.75f);
        Assert.That(Vector2.Distance(proxy.Rect.anchoredPosition, outside),
            Is.LessThan(Vector2.Distance(start, outside) * 0.5f));
        Assert.That(proxy.Rect.localScale.x, Is.LessThan(1f));
        while (f.Controller.IsPlaying)
            yield return null;

        Assert.That(Time.realtimeSinceStartup - began, Is.InRange(1.1f, 1.55f));
        Assert.That(f.Controller.LiveProxyCount, Is.Zero);
    }
    finally { f.Dispose(); }
}
```

将上面不稳定的视觉观察改为可断言状态：在 0.3 秒时代理仍 active、位置已抬升且 scale 大于起始值；0.55 秒后已开始向 Outside 移动并缩小。另加：

- local seat 0 使用 `playerOutside`，owner 1 使用 `opponentOutside`；
- 缺少 visual 或 Outside anchor 时仍持续约 1.2 秒，显示 `RETIRE!` fallback 并完成 callback；
- 两个 Retirement cue 逐张执行，第一次 cue callback 先于第二次；
- `CancelAll()` 后 `LiveProxyCount == 0` 且 cancellation 只调用一次；
- Raid 视觉根含 `RaidLayers/body` 时，准备结果仍只有一个逻辑 proxy，代理根下同时存在 Body 和顶卡图像；
- Block cue 有 `DefeatedKey` 时，碰撞结果阶段的败者终点接近对应玩家 Outside；无败退时双方仍按原逻辑返回。

- [ ] **Step 2：运行完整 Networking 并确认 RED**

Run：Task 1 Step 2 命令。

Expected：Retirement 尚无播放分支、Raid 子树未复制、Block 仍向固定偏移飞出，新增测试按这些差异失败。

- [ ] **Step 3：建立普通退场的 1.2 秒播放分支**

新增常量：

```csharp
private const float RetirementLiftDuration = 0.25f;
private const float RetirementFlashDuration = 0.25f;
private const float RetirementFlightDuration = 0.70f;
private const float RetirementTotalDuration = RetirementLiftDuration +
    RetirementFlashDuration + RetirementFlightDuration;
```

`Prepare` 对 `Retirement` 即使零代理也保留 prepared cue；`PlayQueue` 新增分支：

```csharp
case UACombatAnimationCueType.Retirement:
    yield return PlayRetirement(cue);
    break;
```

`PlayRetirement` 的最小行为固定为：

1. 取得 cue 唯一代理及 `OutsidePosition(cue.AttackingPlayer)`。
2. 若 `SourceImage` 上有 `CardArtBinder`，等待 `IsLoading == false`，再同步最终 Sprite。
3. 0.25 秒向画面中心方向抬起 24 px，并以衰减正弦左右震动；scale 从 1.00 到 1.08。
4. 在抬起位置启动既有 `Flash` 与 `Popup("RETIRE!", ...)`；0.25 秒保持闪光并收回震动。
5. 0.70 秒使用二次曲线 `linear + Vector2.up * Mathf.Sin(t * Mathf.PI) * arc` 滑向 Sideline；scale 从 1.08 到 0.42，alpha 在后 45% 降至 0。
6. 结束时隐藏代理。零代理时在目标位置播放同色 Flash／Popup，并 `Animate(RetirementTotalDuration, _ => { })`。

目标 helper 复用既有锚点：

```csharp
private Vector2 OutsidePosition(PlayerId owner)
{
    bool local = owner.Value == localPlayerSeat;
    Transform anchor = local ? playerOutside : opponentOutside;
    if (anchor is RectTransform rect)
        return overlay.InverseTransformPoint(
            rect.TransformPoint(rect.rect.center));
    if (anchor != null)
        return overlay.InverseTransformPoint(anchor.position);
    return new Vector2(overlay.rect.xMin * 0.72f,
        local ? overlay.rect.yMin * 0.72f : overlay.rect.yMax * 0.72f);
}
```

- [ ] **Step 4：为 Retirement 复制 Raid 整叠视觉**

保持 Attack、Block、LifeDamage、Draw、Entry 的单图代理路径不变。仅在 `Prepare` 处理 Retirement 时调用 `CreateStackProxy(key, visual)`：

- 新建一个 Overlay wrapper `RectTransform + CanvasGroup`，以真实角色视觉根的 world position、rotation、size、lossyScale 初始化；
- `Instantiate(visual, wrapper, false)` 复制完整可见树，命名为 `Retirement Stack`，将 clone 的 RectTransform 拉回 wrapper 原点；
- 禁用 clone 中所有 `MonoBehaviour`，关闭所有 `Graphic.raycastTarget`，关闭所有 CanvasGroup 的 blocksRaycasts/interactable；
- 删除或禁用 clone 中的 `UAActionableCardOutline`、hover／intent relay 与详情交互；
- 顶层 `Image` 继续由 `ResolveSourceGraphic(clone)` 返回给 `UACombatVisualProxy.Image`，源图仍指向真实顶层 `SourceImage`；
- wrapper 是 `UACombatVisualProxy.Rect`，因此移动／缩放／淡出会同时作用于主卡和 `RaidLayers`；
- clone 归入现有 `liveProxies` 生命周期，由 `DestroySequence` 一次销毁。

不得为 `RaidLayers` 的每个 layer 创建额外 cue，也不得移动真实 UI 视觉到 Overlay。

- [ ] **Step 5：把 Block 败退结果接到 Sideline**

在 `PlayBlock` 的 `defeated != null` 分支中，把固定 `±220, +70` exit 改为：

```csharp
PlayerId defeatedOwner = defeated == attacker
    ? prepared.Cue.AttackingPlayer
    : prepared.Cue.DefendingPlayer;
Vector2 exit = OutsidePosition(defeatedOwner);
StartCoroutine(Flash(defeatedStart,
    new Color(0.82f, 0.38f, 1f, 1f)));
```

在现有 `BlockResultDuration` 内沿弧线移动到 exit、缩至 42%、淡出；不追加第二个 1.2 秒 Retirement。`defeated == null` 分支及 Double Block 的横置／恢复逻辑保持不变。

- [ ] **Step 6：运行 GREEN 并提交 Task 2**

重跑 Task 1 Step 2 命令。

Expected：普通退场约 1.2 秒、双方锚点、Raid 整叠、fallback、取消和 Block→Sideline 测试全部通过；完整 Networking 0 failed。然后：

```powershell
git add -- `
  'Assets/Script/Network/Presentation/UACombatAnimationController.cs' `
  'Assets/Tests/PlayMode/UACombatAnimationTests.cs'
git diff --cached --check
git commit -m "feat: play character retirement animations"
```

### Task 3：整合权威快照、冻结布局、逐组公开与 Panel 队列

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: Task 1 Planner、Task 2 Controller、现有 Combat／Entry／Draw planners 与 Presenter 的 `visuals` 字典。
- Produces: `deferredRetirementSequence`、`retirementVisualOwners`、`HideRetirementDestinations(...)`、`CompleteRetirementCue(...)`、`CompleteDeferredRetirement(...)`、`ReconcileDeferredBoardLines()`。

- [ ] **Step 1：写入 Presenter 失败测试**

在 `UABattlePresenterTests.cs` 复用现有 `CreateEntryPresenterFixture()`、`Card(...)`、`Layer(...)`、`Player(...)`、`Snapshot(...)`、`FindPresented(...)` 与记录型 Effect view，先加入核心顺序测试：

```csharp
[UnityTest]
public IEnumerator RetirementCompletesBeforeEntryDrawAndLatestPanel()
{
    PresenterFixture fixture = CreateEntryPresenterFixture();
    RecordingEffectCardView panel = BindDrawEffectView(fixture);
    CardSnapshot retiring = EntryCard("retiring", CardZone.FrontLine, 0);
    CardSnapshot entering = EntryCard("entering", CardZone.Hand, 0);
    fixture.Presenter.ApplySnapshot(Snapshot(1,
        Player(0, hand: Zone(entering), front: Zone(retiring),
            deck: new ZoneSnapshot(20, Array.Empty<CardSnapshot>())),
        Player(1)));

    fixture.Presenter.ApplyEvents(new[]
    {
        new MatchEvent(2, 1, MatchEventType.CardPlayed, "character")
    });
    fixture.Presenter.ApplySnapshot(Snapshot(2,
        Player(0,
            hand: Zone(Card("drawn", "DEF/drawn", null, 0,
                CardZone.Hand, 0)),
            front: Zone(EntryCard("entering", CardZone.FrontLine, 0)),
            outside: Zone(EntryCard("retiring", CardZone.Outside, 0)),
            deck: new ZoneSnapshot(19, Array.Empty<CardSnapshot>())),
        Player(1), effectSession: DrawEffect("latest")));

    UACombatAnimationController controller = fixture.Presenter
        .GetComponent<UACombatAnimationController>();
    UACombatPreparedSequence current = GetField<UACombatPreparedSequence>(
        controller, "current");
    Queue<UACombatPreparedSequence> queued =
        GetField<Queue<UACombatPreparedSequence>>(controller, "queue");
    Assert.That(current.Cues.Select(item => item.Cue.Type),
        Is.EqualTo(new[] { UACombatAnimationCueType.Retirement }));
    Assert.That(queued.Single().Cues.Select(item => item.Cue.Type),
        Is.EqualTo(new[]
        {
            UACombatAnimationCueType.Entry,
            UACombatAnimationCueType.Draw
        }));
    Assert.That(panel.IsOpen, Is.False);

    float deadline = Time.realtimeSinceStartup + 6f;
    while (controller.IsPlaying && Time.realtimeSinceStartup < deadline)
        yield return null;
    Assert.That(controller.IsPlaying, Is.False);
    Assert.That(panel.Request.SessionId, Is.EqualTo("latest"));
    Assert.That(panel.OpenCount, Is.EqualTo(1));
}
```

再加入以下真实 PlayMode 测试：

- 普通 FrontLine 退场时，Outside 顶卡 `CanvasGroup.alpha == 0`，cue 完成后变为 1；
- 两张同时退场时只公开当前完成的一张，第二张保持隐藏，Panel 最后只打开一次；
- FrontLine 1 号位退场期间，原 2、3 号位视觉仍留在原槽；全部退场结束后才按新 snapshot 补位；EnergyLine 同样覆盖；
- Raid 退场代理包含 Body，真实 Outside 视觉结束前隐藏，整组只占一个 cue；
- Block 败退只存在一个 Block cue，不存在 Retirement cue，且目标 Outside 视觉在 Block 完成前隐藏；
- 对手退场代理等待 `CardArtBinder` 完成后使用真实公开 Sprite；
- 相同 revision、Recovery snapshot 与初次 snapshot 不生成 Retirement；
- 缺失来源视觉仍延后 Panel 约 1.2 秒后继续；
- `CancelAll`、Presenter Disable、Controller Disable、`BeginRecovery`、Recovery snapshot、新 MatchId、Destroy：恢复 alpha／交互、清空 owner 和 deferred 字段、代理数 0；旧 callback 重放不能释放较新 sequence 的视觉，也不能打开旧 Panel。

- [ ] **Step 2：运行完整 Networking 并确认 RED**

Run：Task 1 Step 2 命令。

Expected：Presenter 尚未创建 Retirement sequence、Outside 视觉提前公开、场地提前补位或 Panel 提前出现，新增测试因此失败。

- [ ] **Step 3：在重绘前捕获 Combat 与 Retirement 代理**

新增字段：

```csharp
private UACombatPreparedSequence deferredRetirementSequence;
private readonly Dictionary<CanvasGroup, UACombatPreparedSequence>
    retirementVisualOwners = new();
```

在 `ApplySnapshot` 的旧快照仍有效、`ReconcilePlayer` 尚未运行时：

```csharp
IReadOnlyList<UACombatAnimationCue> combatCues =
    UACombatAnimationPlanner.Build(latestAcceptedSnapshot, snapshot,
        snapshot.Revision == declaredBlockEventRevision
            ? declaredBlockerInstanceId : null);
string[] combatDefeatedKeys = combatCues
    .Where(cue => cue.Type == UACombatAnimationCueType.Block &&
        !string.IsNullOrWhiteSpace(cue.DefeatedKey))
    .Select(cue => cue.DefeatedKey)
    .ToArray();
IReadOnlyList<UACombatAnimationCue> retirementCues =
    isActiveAndEnabled && !recoveryInProgress
        ? UARetirementAnimationPlanner.Build(latestAcceptedSnapshot, snapshot,
            new PlayerId(localPlayerSeat), combatDefeatedKeys)
        : Array.Empty<UACombatAnimationCue>();

UACombatPreparedSequence preparedAnimation = combatAnimation?.Prepare(
    combatCues, ResolveCombatVisual);
UACombatPreparedSequence preparedRetirement = combatAnimation?.Prepare(
    retirementCues, ResolveCombatVisual);
```

若 prepared sequence 含 Block 或 Retirement，在 `ReconcilePlayer` 前分别赋给 `deferredBlockSequence`／`deferredRetirementSequence`，使本轮重绘已进入冻结状态。不得把 Recovery 路径送入 Planner。

- [ ] **Step 4：冻结前线和能源线并在结束后统一恢复**

把 `ReconcileZone(..., preserveExistingFrontLineSlot)` 重命名为 `preserveExistingBoardSlot`，并将内部仅限 FrontLine 的判断扩展为 FrontLine／EnergyLine。`ReconcilePlayer` 使用：

```csharp
bool preserveBoardSlots = deferredBlockSequence != null ||
    deferredRetirementSequence != null;
ReconcileZone(player.FrontLine,
    local ? playerFrontLine : opponentFrontLine, desired, false,
    preserveBoardSlots);
ReconcileZone(player.EnergyLine,
    local ? playerEnergyLine : opponentEnergyLine, desired, false,
    preserveBoardSlots);
```

将 `ReconcileDeferredFrontLines()` 扩展并重命名为 `ReconcileDeferredBoardLines()`：清除四个 board root 的 BP badge，随后只按 `latestAcceptedSnapshot` 重绘 FrontLine 与 EnergyLine，且 `preserveExistingBoardSlot=false`。仅在负责的 Block／Retirement sequence 完成或取消后调用；处理中间 cue 时不得补位。

- [ ] **Step 5：隐藏并逐 cue 释放 Sideline 目标**

权威 `ReconcilePlayer` 与无用视觉停用完成后，对 prepared Block／Retirement sequence 调用：

```csharp
private IReadOnlyDictionary<string, CanvasGroup>
    HideRetirementDestinations(UACombatPreparedSequence sequence)
{
    var hidden = new Dictionary<string, CanvasGroup>(StringComparer.Ordinal);
    foreach (UACombatPreparedCue item in sequence?.Cues ??
             Array.Empty<UACombatPreparedCue>())
    {
        string key = item.Cue.Type == UACombatAnimationCueType.Retirement
            ? item.Cue.DestinationKey
            : item.Cue.Type == UACombatAnimationCueType.Block
                ? item.Cue.DefeatedKey : null;
        if (key == null || !visuals.TryGetValue(key, out GameObject visual) ||
            visual == null)
            continue;
        CanvasGroup group = visual.GetComponent<CanvasGroup>() ??
            visual.AddComponent<CanvasGroup>();
        retirementVisualOwners[group] = sequence;
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        hidden[key] = group;
    }
    return hidden;
}
```

完成某 cue 时以 Retirement `DestinationKey` 或 Block `DefeatedKey` 查找 group；只有 `retirementVisualOwners[group] == sequence` 才恢复 alpha、blocksRaycasts、interactable 并移除 ownership。Sequence 完成／取消须先无条件尝试恢复本 sequence 仍持有的全部 group，再核对 `deferredRetirementSequence == sequence` 或 `deferredBlockSequence == sequence`，清空字段、统一重绘 board，最后调用 `PresentLatestPanelsAfterAnimations()`。旧 callback 对 ownership 不匹配时必须立即返回。

- [ ] **Step 6：接入“退场／Block → Entry → Draw → Panel”队列**

保持 Entry 与 Draw 的现有合并 sequence。入队顺序固定为：

```csharp
EnqueueCombat(preparedAnimation);       // Block 败退在这里连续完成。
EnqueueRetirement(preparedRetirement);  // 仅非战斗正式退场。
EnqueuePresentation(preparedPresentation); // Entry 后 Draw。
```

`deferAnyPanel` 与 `PresentLatestPanelsAfterAnimations()` 均加入 `deferredRetirementSequence != null`。Combat 与 Retirement 的 `onCueCompleted` 都调用带 sequence ownership 的 `CompleteRetirementCue(...)`；其原有 Trigger／Life／Block completion 逻辑必须保留。最新 snapshot 在动画中到达时，只更新 `latestAcceptedSnapshot` 与最新 Panel 数据，不允许较旧 sequence completion 打开过期 Panel。

若 `combatAnimation == null` 或 Enqueue 立即取消，调用相同 cleanup 方法恢复目标、布局和最新 Panel，不另写旁路状态机。

- [ ] **Step 7：补齐 Disable、销毁、Recovery 与新对局清理**

在 `OnDisable`、`OnDestroy`、`BeginRecovery`、recovery snapshot 分支、`ResetForNewMatch` 中统一执行：

1. 若 Block／Retirement 正在冻结 board，先按 `latestAcceptedSnapshot` 调用 `ReconcileDeferredBoardLines()`；
2. `deferredRetirementSequence = null`；
3. 恢复 `retirementVisualOwners` 中所有非 null group 的 alpha／交互并清空字典；
4. 再执行现有 Entry face 恢复与 `combatAnimation.CancelAll()`；
5. inactive cancellation 只设置 `restoreAnimationPanelsOnEnable`，重新启用后仅展示最新 snapshot Panel；Recovery 和新 Match 不重开旧 Panel。

`restoreAnimationPanelsOnEnable` 的判定须包括 `deferredRetirementSequence != null`。新对局销毁视觉之前先恢复 owner，避免取消 callback 访问已销毁对象。

- [ ] **Step 8：运行 GREEN 并提交 Task 3**

重跑 Task 1 Step 2 命令。

Expected：普通／Raid／Block 退场、场地冻结、逐组公开、队列、Panel、缺失视觉、对手卡图和全部生命周期测试通过；现有 Attack、Block、LifeDamage、Draw、Entry 测试继续 0 failed。然后：

```powershell
git add -- `
  'Assets/Script/Network/Presentation/UABattlePresenter.cs' `
  'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git diff --cached --check
git commit -m "feat: sequence character retirement presentation"
```

### Task 4：完整验证、审查、Windows 构建与保护部署

**Files:**
- Verify: `FYP.UA.MatchCore.csproj`
- Verify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs`
- Verify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Generate: `Build/CardContentVerification/Windows/`
- Deploy: `D:\FYP`，只替换八项 Player 白名单并保护 Cards／zip。

**Interfaces:**
- Consumes: Tasks 1–3 的已批准提交。
- Produces: 自动测试、整分支审查、Windows 构建审计、可恢复部署与供用户人工验收的 Player。

- [ ] **Step 1：记录并备份保护基线**

在 `Logs/CharacterRetirementFinal-<UTC>/` 写入基线 manifest，并把可能被 Unity 改写的工作区文件复制到该证据目录。记录：

- 当前 branch、HEAD、index 与 `git status --short`；
- `.superpowers/sdd/**`、`.superpowers/brainstorm/**`、`.superpowers/character-entry-sdd/**` 的相对路径、大小、SHA-256；
- `TestResults-EditMode.xml`、`TestResults-PlayMode.xml` 与 `Assets/AddressableAssetsData/link.xml*` 的存在状态、大小、SHA-256；
- `D:\FYP\Cards` 的文件数、总字节数、`active-version.json` SHA-256；
- `D:\FYP\FYP.zip` 的存在状态、大小、SHA-256；不存在时明确记录“不存在”，不得创建空文件。

- [ ] **Step 2：验证 MatchCore 与完整 Networking**

```powershell
dotnet restore '.\FYP.UA.MatchCore.csproj' --ignore-failed-sources
dotnet build '.\FYP.UA.MatchCore.csproj' --no-restore
& '.\Tools\RunUnityTests.ps1' -Platform EditMode `
  -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode `
  -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected：MatchCore 0 errors；本功能相关测试 0 failed；完整 Networking 0 failed。若 Unity Licensing 在发现测试前失败，保存日志并重试至多三次；仍失败则如实报告“未取得新测试结论”，不得沿用旧 XML 宣称本轮通过。

每次测试后先把新 XML 复制到证据目录，再恢复根目录 XML 的基线字节；只清理本轮新生成且基线不存在的 link 文件。复核所有受保护 dirty 文件 SHA-256 不变。

- [ ] **Step 3：对实现分支做最终审查**

以设计提交 `07d82540` 为固定 base、实现 HEAD 为 head，保存 `git log --oneline 07d82540..HEAD`、`git diff --stat 07d82540..HEAD` 与 `git diff -U10 07d82540..HEAD`。逐项审查：

- Planner 只识别 Character 场上→Outside，稳定排序且过滤 Block `DefeatedKey`；
- Raid 整叠只生成一个 cue，代理不带交互行为；
- Block 败退只有一次连续演出并到达正确玩家 Sideline；
- FrontLine／EnergyLine 在整段退场前不补位；
- Sideline 视觉按 cue 释放，stale callback 不越权；
- Retirement／Block → Entry → Draw → 最新 Panel 顺序无提前或重复；
- Recovery、初次快照、重复 revision、新对局不补播；
- 完成、取消、Disable、销毁无代理、隐藏视觉、owner 或 deferred 状态残留；
- Attack、Double Block、LifeDamage、Draw、Entry 与 Trigger Panel 规则未回归。

Critical／Important 必须修复、重跑受影响测试并重新审查；Minor 要记录是否修复及理由。

- [ ] **Step 4：构建并审计 Windows Player**

精确解析输出目录为项目内 `Build\CardContentVerification\Windows`，只清理该目录，然后运行：

```powershell
& '.\Tools\RunUnityEditor.ps1' `
  -ExecuteMethod 'FYP.CardContent.Editor.CardContentPlayerBuildVerifier.BuildAndVerifyWindows'
```

Expected：Unity exit 0；新 audit 显示 `BuildResult=Succeeded`、`TotalErrors=0`、`ForbiddenEntries=[]`。保存构建日志、audit、文件数量和 staging 全文件 SHA-256 manifest。

- [ ] **Step 5：备份并只替换八项 Player 白名单**

部署前再次记录 Cards／zip 指纹。若存在运行中的 FYP 进程，只允许在其解析后的完整路径严格等于 `D:\FYP\FYP.exe` 时停止；其他路径立即终止部署并报告。

创建新的 `D:\FYP-PlayerBackup-CharacterRetirement-<UTC>`，只备份并替换：

1. `D3D12`
2. `FYP_BurstDebugInformation_DoNotShip`
3. `FYP_Data`
4. `MonoBleedingEdge`
5. `FYP.exe`
6. `UnityCrashHandler64.exe`
7. `UnityPlayer.dll`
8. `WinPixEventRuntime.dll`

staging 的 `CardContentVerification.exe`／`CardContentVerification_Data` 分别映射为部署的 `FYP.exe`／`FYP_Data`。所有目标先解析并验证位于 `D:\FYP` 且不是 reparse point；不得递归删除 `D:\FYP` 根。原部署→backup 与 staging→deployed 均逐文件计算 SHA-256，要求文件数相等且 mismatch=0。

- [ ] **Step 6：启动 Player、复核哈希并交给用户验收**

```powershell
$retirementPlayer = Start-Process -FilePath 'D:\FYP\FYP.exe' `
  -WorkingDirectory 'D:\FYP' -WindowStyle Normal -PassThru
```

记录 PID、解析后的 Path、HasExited、Responding；进程存在只证明启动，不代表窗口可见或动画验收。启动后再次逐文件比较 staging→deployed，要求 mismatch=0；Cards 文件数／总字节／active-version SHA-256 和 FYP.zip 状态／哈希必须与基线一致。

人工验收清单：

1. 单张效果退场：约 1.2 秒抬起震动、闪光、缩小弧线进入正确 Sideline。
2. 战斗败退：碰撞后直接飞向 Sideline，只演一次。
3. 能源线退场：从能源线原槽开始，目标与玩家归属正确。
4. Raid 整叠：顶卡与 Body 一组移动，不拆分、不丢层。
5. 多张同时退场：本地→对手、前线→能源线、旧槽位从左到右逐组播放。
6. 退场期间其余场上角色不补位；全部退场后才统一恢复布局。
7. 同 revision 含登场／抽卡／Panel 时，顺序为退场→登场→抽卡→最新 Panel。
8. Recovery／重连不补播，取消后无隐藏卡或残留代理。

Expected：自动验证、审查、audit、部署哈希与数据保护满足要求；八项视觉行为由用户实际操作确认，不得用进程存活或自动测试替代。
