# UA EVA Red Network Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在 Unity 6000.3.9f1 中交付 Host 与 Client 固定使用 Eva Red 的完整官方规则双人 LAN 对战，并保证规则权威、隐藏信息脱敏和可恢复同步。

**Architecture:** 先建立不依赖 UnityEngine 的 `FYP.UA.MatchCore`，由 Host 独占执行 `MatchCommand -> MatchResult`，再以 viewer-filtered Snapshot 驱动现有 `UA Battle Zone`。NGO/Unity Transport 只传输命令、结果和 Snapshot DTO，不为每张卡同步 NetworkTransform；现有 Manager 逐步收敛为 Presenter 兼容外观。

**Tech Stack:** Unity 6000.3.9f1、C#、NUnit/Unity Test Framework 1.6.0、Netcode for GameObjects 2.7.0、Unity Transport 2.6.0、Multiplayer Play Mode 1.3.3、Multiplayer Tools 2.2.6、Newtonsoft Json 3.2.2、UGUI/TMP。

## Global Constraints

- 工作分支固定为 `network`；保留用户现有 `handoff.md` 修改，不暂存、不覆盖。
- Host 保存唯一完整 MatchState；Client 只能提交意图，不能提交洗牌、伤害、费用或胜负结果。
- Host 和 Client 都使用 `Assets/Decks/UA/Eva Red.json`；必须验证 50 张与 14 个唯一 CardId，另生成 3 张 AP 牌。
- 首发必须完成官方开局、重抽、AP 成长、五阶段、Raid、攻击、阻挡、Impact、生命 Trigger 与胜负。
- 必须完整实现设计规格列出的 14 个 Eva Red CardId，不允许缺少规则时按白板牌运行。
- `FYP.UA.MatchCore` 不得引用 UnityEngine、MonoBehaviour、GameObject、Transform、TMP 或 NGO。
- 隐藏身份必须在 Host 构造 DTO 时删除；不能把真实 CardId 发到 Client 后仅靠 UI 遮挡。
- 所有外部命令带 `actionId + expectedRevision`；成功命令原子提交且 revision 仅增加一次。
- LAN 验收通过前不加入 Relay、Lobby、UGS 账号、观战、自由组牌或 Host Migration。
- 所有新文本文件使用 UTF-8；编辑现有非 UTF-8 C# 前先检测编码并保持可编译字符不受损。
- 设计依据：`docs/superpowers/specs/2026-08-02-ua-eva-network-design.md`；规则依据：`docs/research/2026-08-02-union-arena-official-rules.md`。

---

## Planned File Map

### Pure domain

- `Assets/Script/Network/Domain/FYP.UA.MatchCore.asmdef`：纯 C# 领域程序集。
- `Assets/Script/Network/Domain/MatchCoreAssemblyMarker.cs`：程序集边界测试锚点。
- `Assets/Script/Network/Domain/Model/UATypes.cs`：Player、Phase、Zone、Orientation、Trigger、Keyword、RejectReason 枚举和值对象。
- `Assets/Script/Network/Domain/Model/CardDefinition.cs`：不可变卡牌定义、能源需求、印刷效果标识。
- `Assets/Script/Network/Domain/Decks/EvaRedDeckDefinition.cs`：固定牌组 CardId、Catalog 与摘要。
- `Assets/Script/Network/Domain/Model/CardState.cs`：稳定 instanceId、区域、slot、Raid 堆叠与回合修正。
- `Assets/Script/Network/Domain/Model/PlayerMatchState.cs`：牌库、手牌、生命、两条线、退场/移除/AP。
- `Assets/Script/Network/Domain/Model/MatchState.cs`：回合、阶段、revision、攻击流程、待决会话与胜负。
- `Assets/Script/Network/Domain/Commands/MatchCommand.cs`：命令联合及 envelope。
- `Assets/Script/Network/Domain/Commands/CommandResult.cs`：接受/拒绝结果与事件序列。
- `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`：幂等、revision、原子 Validate/Apply。
- `Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs`：洗牌、起手、重抽、生命和 AP 曲线。
- `Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs`：五阶段与合法动作窗口。
- `Assets/Script/Network/Domain/Engine/UAPlayEngine.cs`：费用、能源、登场、Raid、移动、满线处理。
- `Assets/Script/Network/Domain/Engine/UAAttackEngine.cs`：攻击子步骤、阻挡、BP、伤害和胜负。
- `Assets/Script/Network/Domain/Engine/UATriggerEngine.cs`：同时翻生命、Trigger 排序和延迟败北。
- `Assets/Script/Network/Domain/Effects/EffectSessionState.cs`：跨输入选择会话。
- `Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs`：14 个 CardId 的 typed rule handler 注册。
- `Assets/Script/Network/Domain/Snapshots/PlayerSnapshot.cs`：客户端可见 DTO。
- `Assets/Script/Network/Domain/Snapshots/PlayerSnapshotBuilder.cs`：按 viewer 脱敏。

### Unity adapters and presentation

- `Assets/Script/Network/Adapters/UACardCatalogAdapter.cs`：把现有 `UACardTemplate` 转成领域 CardDefinition。
- `Assets/Script/Network/Adapters/EvaRedDeckLoader.cs`：读取固定牌组并计算稳定 SHA-256 摘要。
- `Assets/Script/Network/Presentation/UABattlePresenter.cs`：Snapshot/Event 到现有 Scene。
- `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs`：现有 UI 输入到 MatchCommand。
- `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`：选择 modal 到 EffectSession 命令。
- `Assets/Script/Network/Transport/FYP.UA.Networking.asmdef`：NGO/Transport 适配程序集。
- `Assets/Script/Network/Transport/NetworkDtos.cs`：可序列化 wire DTO。
- `Assets/Script/Network/Transport/NetworkDtoMapper.cs`：领域对象与 wire DTO 映射。
- `Assets/Script/Network/Transport/UANetworkCoordinator.cs`：连接、席位、消息和 Host MatchCore。
- `Assets/Script/Network/Transport/UALanConnectionService.cs`：IP/port Host/Join。
- `Assets/Script/Network/Transport/UAReconnectService.cs`：重连 token、倒计时和 Snapshot 恢复。
- `Assets/Script/Network/Presentation/UANetworkBootstrapUI.cs`：Host/Join/Ready 状态 UI。
- `Assets/Scenes/UA/UA Network Bootstrap.unity`：启动房间 Scene。
- `Assets/Script/Editor/UANetworkSceneBuilder.cs`：幂等生成 Bootstrap GameObject/UI 并更新 Build Settings。

### Tests and verification

- `Assets/Tests/EditMode/FYP.UA.MatchCore.Tests.asmdef`：领域 EditMode 测试。
- `Assets/Tests/EditMode/Fixtures/EvaRedFixture.cs`：固定牌组、卡牌定义、种子与状态工厂。
- `Assets/Tests/EditMode/*.cs`：各领域规则回归测试。
- `Assets/Tests/PlayMode/FYP.UA.Networking.Tests.asmdef`：Presenter/NGO PlayMode 测试。
- `Assets/Tests/PlayMode/*.cs`：Snapshot 渲染、双端消息与重连测试。
- `Assets/Script/Editor/UANetworkBuildVerifier.cs`：无 UI 的 Scene/包/牌组/隐藏字段检查。
- `Tools/RunUnityTests.ps1`：自动发现 Unity 6000.3.9f1 并运行测试。
- `Tools/RunUnityEditor.ps1`：自动发现同一 Editor 并执行无界面 Editor method。
- `docs/testing/ua-eva-lan-demo-checklist.md`：两台电脑演示与故障恢复步骤。

---

### Task 1: Establish deterministic test and assembly boundaries

**Files:**
- Create: `Assets/Script/Network/Domain/FYP.UA.MatchCore.asmdef`
- Create: `Assets/Script/Network/Domain/MatchCoreAssemblyMarker.cs`
- Create: `Assets/Tests/EditMode/FYP.UA.MatchCore.Tests.asmdef`
- Create: `Assets/Tests/EditMode/DomainAssemblyBoundaryTests.cs`
- Create: `Tools/RunUnityTests.ps1`
- Create: `Tools/RunUnityEditor.ps1`

**Interfaces:**
- Produces: Unity Test Framework 可发现的 `FYP.UA.MatchCore.Tests`；后续所有领域测试使用同一命令。

- [ ] **Step 1: Add the runtime and test asmdefs**

```json
// Assets/Script/Network/Domain/FYP.UA.MatchCore.asmdef
{
  "name": "FYP.UA.MatchCore",
  "rootNamespace": "FYP.UA.MatchCore",
  "references": [],
  "autoReferenced": true,
  "noEngineReferences": true
}
```

```json
// Assets/Tests/EditMode/FYP.UA.MatchCore.Tests.asmdef
{
  "name": "FYP.UA.MatchCore.Tests",
  "rootNamespace": "FYP.UA.MatchCore.Tests",
  "references": ["FYP.UA.MatchCore"],
  "optionalUnityReferences": ["TestAssemblies"],
  "includePlatforms": ["Editor"],
  "autoReferenced": false
}
```

- [ ] **Step 2: Write the boundary test and runner**

```csharp
using System.Linq;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class DomainAssemblyBoundaryTests
    {
        [Test]
        public void MatchCoreDoesNotReferenceUnityOrNetcode()
        {
            var names = typeof(MatchCoreAssemblyMarker).Assembly
                .GetReferencedAssemblies().Select(x => x.Name).ToArray();
            Assert.That(names, Has.None.EqualTo("UnityEngine"));
            Assert.That(names, Has.None.EqualTo("Unity.Netcode.Runtime"));
        }
    }
}
```

```csharp
namespace FYP.UA.MatchCore
{
    public static class MatchCoreAssemblyMarker
    {
    }
}
```

`Tools/RunUnityTests.ps1` 必须搜索运行中的 Unity 进程和常见 Hub 安装目录，筛选路径含 `6000.3.9f1` 的 `Unity.exe`，然后执行：

```powershell
param([ValidateSet('EditMode','PlayMode')][string]$Platform = 'EditMode', [string]$AssemblyNames = '')
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$resultPath = Join-Path $projectPath "TestResults-$Platform.xml"
$editor = Get-Process Unity -ErrorAction SilentlyContinue |
  Where-Object { $_.Path -like '*6000.3.9f1*' } |
  Select-Object -First 1 -ExpandProperty Path
if (-not $editor) {
  $roots = @("$env:ProgramFiles\Unity\Hub\Editor", 'C:\Unity\Hub\Editor', 'D:\Unity', 'D:\Unity\Hub\Editor')
  $editor = Get-ChildItem $roots -Filter Unity.exe -Recurse -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -like '*6000.3.9f1*' } |
    Select-Object -First 1 -ExpandProperty FullName
}
if (-not $editor) { throw 'Unity 6000.3.9f1 Unity.exe was not found. Open this project in that Editor once and rerun.' }
$arguments = @('-batchmode','-nographics','-projectPath',$projectPath,'-runTests','-testPlatform',$Platform,'-testResults',$resultPath,'-quit')
if ($AssemblyNames) { $arguments += @('-assemblyNames', $AssemblyNames) }
& $editor @arguments
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
[xml]$results = Get-Content -Raw $resultPath
if ([int]$results.'test-run'.failed -ne 0) { throw "Unity tests failed: $($results.'test-run'.failed)" }
Write-Output "Unity $Platform tests passed: $($results.'test-run'.passed)"
```

`Tools/RunUnityEditor.ps1` 复用相同的 Editor 搜索规则并执行一个静态方法：

```powershell
param([Parameter(Mandatory = $true)][string]$ExecuteMethod)
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$editor = Get-Process Unity -ErrorAction SilentlyContinue |
  Where-Object { $_.Path -like '*6000.3.9f1*' } |
  Select-Object -First 1 -ExpandProperty Path
if (-not $editor) {
  $roots = @("$env:ProgramFiles\Unity\Hub\Editor", 'C:\Unity\Hub\Editor', 'D:\Unity', 'D:\Unity\Hub\Editor')
  $editor = Get-ChildItem $roots -Filter Unity.exe -Recurse -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -like '*6000.3.9f1*' } |
    Select-Object -First 1 -ExpandProperty FullName
}
if (-not $editor) { throw 'Unity 6000.3.9f1 Unity.exe was not found. Open this project in that Editor once and rerun.' }
& $editor -batchmode -nographics -projectPath $projectPath -executeMethod $ExecuteMethod -quit -logFile '-'
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
```

- [ ] **Step 3: Run the boundary test**

Run: `powershell -ExecutionPolicy Bypass -File Tools/RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests`

Expected: Unity imports the asmdefs and reports `Unity EditMode tests passed: 1`.

- [ ] **Step 4: Commit**

```powershell
git add Assets/Script/Network/Domain Assets/Tests/EditMode Tools/RunUnityTests.ps1 Tools/RunUnityEditor.ps1
git commit -m "test: establish UA match core boundary"
```

### Task 2: Define card catalog and validate the fixed Eva Red deck

**Files:**
- Create: `Assets/Script/Network/Domain/Model/UATypes.cs`
- Create: `Assets/Script/Network/Domain/Model/CardDefinition.cs`
- Create: `Assets/Script/Network/Domain/Decks/EvaRedDeckDefinition.cs`
- Create: `Assets/Script/Network/Domain/Decks/DeckValidator.cs`
- Create: `Assets/Script/Network/Adapters/UACardCatalogAdapter.cs`
- Create: `Assets/Script/Network/Adapters/EvaRedDeckLoader.cs`
- Test: `Assets/Tests/EditMode/EvaRedDeckValidationTests.cs`
- Test: `Assets/Tests/EditMode/Fixtures/EvaRedFixture.cs`

**Interfaces:**
- Produces: `DeckValidationResult DeckValidator.Validate(IReadOnlyList<string> cardIds, IReadOnlyDictionary<string, CardDefinition> catalog)`.
- Produces: `EvaRedDeckDefinition EvaRedDeckLoader.Load(TextAsset deckJson, UACardDatabase database)` with `CardIds`, `Catalog`, `Sha256`.

- [ ] **Step 1: Write failing deck tests**

```csharp
[Test]
public void EvaRedContainsExactlyFiftyCardsAndFourteenDefinitions()
{
    var deck = EvaRedFixture.CreateDeck();
    Assert.That(deck.CardIds, Has.Count.EqualTo(50));
    Assert.That(deck.CardIds.Distinct(), Has.Count.EqualTo(14));
    Assert.That(DeckValidator.Validate(deck.CardIds, deck.Catalog).IsValid, Is.True);
}

[Test]
public void FifthCopyAndFifthSpecialAreRejected()
{
    var fixture = EvaRedFixture.CreateDeck();
    var cards = fixture.CardIds.ToList();
    cards[0] = cards[1] = cards[2] = cards[3] = cards[4] = "UA44BT/EVA-1-094C";
    var result = DeckValidator.Validate(cards, fixture.Catalog);
    Assert.That(result.Errors, Does.Contain(DeckValidationError.TooManyCopies));
    Assert.That(result.Errors, Does.Contain(DeckValidationError.TooManySpecialTriggers));
}
```

- [ ] **Step 2: Run tests to verify RED**

Run: `powershell -ExecutionPolicy Bypass -File Tools/RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests`

Expected: compile failure naming `DeckValidator` and `EvaRedFixture`.

- [ ] **Step 3: Implement typed definitions and validation**

Define `CardType`, `UAColor`, `TriggerKind`, `Keyword`, `EnergyRequirement`, `CardDefinition`, `DeckValidationError`, and validate exact count, known CardId, max four copies, EVA work code, and Special/Color/Final type caps. `GetBaseCardId()` normalization may remove rarity stars for definition lookup, but deck copy counting must use official card number rather than image variant.

```csharp
public static DeckValidationResult Validate(IReadOnlyList<string> ids, IReadOnlyDictionary<string, CardDefinition> catalog)
{
    var errors = new HashSet<DeckValidationError>();
    if (ids.Count != 50) errors.Add(DeckValidationError.NotFiftyCards);
    if (ids.Any(id => !catalog.ContainsKey(id))) errors.Add(DeckValidationError.UnknownCard);
    if (ids.GroupBy(CardNumber.Normalize).Any(group => group.Count() > 4)) errors.Add(DeckValidationError.TooManyCopies);
    AddTriggerCapError(ids, catalog, TriggerKind.Special, DeckValidationError.TooManySpecialTriggers, errors);
    AddTriggerCapError(ids, catalog, TriggerKind.Color, DeckValidationError.TooManyColorTriggers, errors);
    AddTriggerCapError(ids, catalog, TriggerKind.Final, DeckValidationError.TooManyFinalTriggers, errors);
    return new DeckValidationResult(errors.OrderBy(x => x).ToArray());
}
```

- [ ] **Step 4: Adapt existing JSON data without changing UACardTemplate**

`UACardCatalogAdapter` converts CardId, CardType, BP, APConsumption, EnergyReq, GeneratedEnergy, Traits, Body and TriggerEffect. `EvaRedDeckLoader` receives a `TextAsset` so builds do not use `Application.dataPath`; compute SHA-256 from canonical newline-joined CardIds.

- [ ] **Step 5: Run tests and commit**

Run: `powershell -ExecutionPolicy Bypass -File Tools/RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests`

Expected: all deck validation tests PASS.

```powershell
git add Assets/Script/Network/Domain Assets/Script/Network/Adapters Assets/Tests/EditMode
git commit -m "feat: validate fixed Eva Red deck"
```

### Task 3: Build deterministic setup, mulligan, AP growth, and five phases

**Files:**
- Create: `Assets/Script/Network/Domain/Model/CardState.cs`
- Create: `Assets/Script/Network/Domain/Model/PlayerMatchState.cs`
- Create: `Assets/Script/Network/Domain/Model/MatchState.cs`
- Create: `Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs`
- Create: `Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs`
- Test: `Assets/Tests/EditMode/MatchSetupTests.cs`
- Test: `Assets/Tests/EditMode/PhaseProgressionTests.cs`

**Interfaces:**
- Produces: `MatchState MatchSetupEngine.Create(string matchId, EvaRedDeckDefinition p0, EvaRedDeckDefinition p1, int seed)`.
- Produces: `SetupResult DecideMulligan(MatchState state, PlayerId player, bool redraw)`.
- Produces: `PhaseAdvanceResult UAPhaseEngine.Advance(MatchState state, PlayerId actor)`.

- [ ] **Step 1: Write setup and phase tests**

```csharp
[Test]
public void SetupDealsLifeOnlyAfterOrderedMulligans()
{
    var state = EvaRedFixture.CreateUnstartedMatch(seed: 4401);
    Assert.That(state.Player(0).Hand, Has.Count.EqualTo(7));
    Assert.That(state.Player(0).Life, Is.Empty);
    Assert.That(state.PendingDecision.Player, Is.EqualTo(new PlayerId(0)));
    Assert.That(MatchSetupEngine.DecideMulligan(state, new PlayerId(1), false).Reason, Is.EqualTo(RejectReason.WrongPlayer));
    Assert.That(MatchSetupEngine.DecideMulligan(state, new PlayerId(0), false).Accepted, Is.True);
    Assert.That(MatchSetupEngine.DecideMulligan(state, new PlayerId(1), false).Accepted, Is.True);
    Assert.That(state.Player(0).Life, Has.Count.EqualTo(7));
    Assert.That(state.Player(1).Life, Has.Count.EqualTo(7));
}

[TestCase(0, 1, 1)]
[TestCase(0, 2, 2)]
[TestCase(1, 1, 2)]
[TestCase(1, 2, 2)]
[TestCase(1, 3, 3)]
public void StartPhaseGrowsApByOfficialCurve(int player, int turn, int expected)
{
    Assert.That(MatchSetupEngine.RequiredAp(new PlayerId(player), turn), Is.EqualTo(expected));
}
```

- [ ] **Step 2: Run RED, then implement deterministic state**

Run the EditMode command. Expected: missing MatchState/MatchSetupEngine types.

Use a deterministic Fisher-Yates implementation over `System.Random(seed)`; allocate stable IDs as `p{player}-c{ordinal}` before shuffle. Represent phases exactly as `Start`, `Move`, `Main`, `Attack`, `End`; represent attack substeps separately, not as extra phases.

- [ ] **Step 3: Implement official automatic phase work**

Start phase: expire “until next turn start”, activate own characters/fields/AP, grow AP, perform normal draw except Player One turn one, then open once-per-turn extra-draw decision if deck is nonempty. End phase: start-of-end effects, activate characters/fields only, reduce hand to eight through an EffectSession, expire turn effects, pass turn.

- [ ] **Step 4: Run GREEN and commit**

Expected: setup and phase tests PASS with identical deck order for repeated seed 4401.

```powershell
git add Assets/Script/Network/Domain Assets/Tests/EditMode
git commit -m "feat: add deterministic UA match setup and phases"
```

### Task 4: Add atomic commands, action idempotency, and revision checks

**Files:**
- Create: `Assets/Script/Network/Domain/Commands/MatchCommand.cs`
- Create: `Assets/Script/Network/Domain/Commands/CommandResult.cs`
- Create: `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`
- Test: `Assets/Tests/EditMode/MatchCommandProcessorTests.cs`

**Interfaces:**
- Produces: `CommandResult MatchCommandProcessor.Process(MatchState state, PlayerId authenticatedPlayer, MatchCommandEnvelope command)`.
- Produces: `MatchCommandEnvelope(string matchId, string actionId, long expectedRevision, MatchCommand command)`.

- [ ] **Step 1: Write atomicity and idempotency tests**

```csharp
[Test]
public void AcceptedCommandCommitsOnceAndDuplicateDoesNotApplyAgain()
{
    var state = EvaRedFixture.CreateMainPhaseMatch();
    var command = EvaRedFixture.AdvancePhase("a-1", state.Revision);
    var first = EvaRedFixture.Processor.Process(state, state.ActivePlayer, command);
    var second = EvaRedFixture.Processor.Process(state, state.ActivePlayer, command);
    Assert.That(first.Accepted, Is.True);
    Assert.That(state.Revision, Is.EqualTo(1));
    Assert.That(second.Reason, Is.EqualTo(RejectReason.DuplicateAction));
    Assert.That(state.Revision, Is.EqualTo(1));
}

[Test]
public void IllegalCommandLeavesCanonicalStateByteEquivalent()
{
    var state = EvaRedFixture.CreateMainPhaseMatch();
    var before = CanonicalStateWriter.Write(state);
    var result = EvaRedFixture.Processor.Process(state, state.OpponentOf(state.ActivePlayer), EvaRedFixture.AdvancePhase("a-2", 0));
    Assert.That(result.Reason, Is.EqualTo(RejectReason.WrongPlayer));
    Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
}
```

- [ ] **Step 2: Run RED and implement validate-on-clone/commit**

Validate matchId, processed actionId, exact revision, authenticated player and pending session before dispatch. Clone state, apply to clone, assert invariants, then replace authoritative fields and increment revision once. Emit `MatchEvent(revision, eventIndex, eventType, payload)` in deterministic order.

- [ ] **Step 3: Run GREEN and commit**

Expected: duplicates, stale/future revisions, wrong player and thrown rule errors all leave canonical state unchanged.

```powershell
git add Assets/Script/Network/Domain Assets/Tests/EditMode
git commit -m "feat: process authoritative UA commands atomically"
```

### Task 5: Implement play, energy, AP, movement, line capacity, and Raid

**Files:**
- Create: `Assets/Script/Network/Domain/Engine/UAPlayEngine.cs`
- Create: `Assets/Script/Network/Domain/Engine/UAEnergyCalculator.cs`
- Test: `Assets/Tests/EditMode/PlayAndMovementTests.cs`
- Test: `Assets/Tests/EditMode/RaidTests.cs`

**Interfaces:**
- Produces: `RuleResult TryPlayCharacter`, `TryPlayField`, `TryPlayEvent`, `TryRaid`, `TryMove` consumed by `MatchCommandProcessor`.

- [ ] **Step 1: Write legality tests**

Cover rested normal entry, fields only in energy line, persistent colored energy threshold, AP resting as payment, four-slot replacement to removal area, simultaneous movement selection, Step return movement, Raid name/trait requirement, AP/energy payment, active/front-line Raid result and normal-play loss of Raid-box abilities.

```csharp
[Test]
public void RaidStacksOnEligibleNonRaidCharacterAndMovesActiveToFront()
{
    var state = EvaRedFixture.CreateRaidReadyMatch("UA44BT/EVA-1-080SR★");
    var result = EvaRedFixture.PlayEngine.TryRaid(state, new PlayerId(0), state.Player(0).Hand.Single(), state.Player(0).EnergyLine[0].TopInstanceId);
    Assert.That(result.Accepted, Is.True);
    Assert.That(state.Player(0).FrontLine.Single().RaidStack, Has.Count.EqualTo(2));
    Assert.That(state.Player(0).FrontLine.Single().Orientation, Is.EqualTo(CardOrientation.Active));
}
```

- [ ] **Step 2: Run RED, implement shared validators, then run GREEN**

Do not duplicate payment checks across card types: one `CanMeetEnergy`, one `TryRestAp`, one line-capacity operation. A failed multi-cost action restores discarded cards, AP, zones and modifiers through Task 4 atomic state.

- [ ] **Step 3: Commit**

```powershell
git add Assets/Script/Network/Domain Assets/Tests/EditMode
git commit -m "feat: implement UA play movement and raid rules"
```

### Task 6: Implement attack, blocking, damage, Trigger Check, and victory

**Files:**
- Create: `Assets/Script/Network/Domain/Engine/UAAttackEngine.cs`
- Create: `Assets/Script/Network/Domain/Engine/UATriggerEngine.cs`
- Test: `Assets/Tests/EditMode/AttackResolutionTests.cs`
- Test: `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`

**Interfaces:**
- Produces: `DeclareAttack`, `DeclareBlock`, `PassBlock`, `OrderLifeTriggers` command handlers.

- [ ] **Step 1: Write attack pipeline tests**

```csharp
[Test]
public void EqualBpSendsBlockerOutsideAndNeverSendsAttackerOutside()
{
    var state = EvaRedFixture.CreateBlockedAttack(attackerBp: 3000, blockerBp: 3000);
    EvaRedFixture.AttackEngine.ResolveBattle(state);
    Assert.That(state.Player(1).Outside, Has.Count.EqualTo(1));
    Assert.That(state.Player(0).FrontLine, Has.Count.EqualTo(1));
}

[Test]
public void FinalTriggerCanRestoreLifeBeforeLossCheck()
{
    var state = EvaRedFixture.CreateLethalDamageWithFinalTrigger();
    EvaRedFixture.TriggerEngine.ResolveChosenTrigger(state, state.PendingTriggerIds.Single());
    Assert.That(state.Player(1).Life, Has.Count.EqualTo(1));
    Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
}
```

- [ ] **Step 2: Implement pausable attack substeps**

Use `AttackStep.Declared`, `WhenAttacking`, `AwaitingBlock`, `WhenBlocking`, `ResolveBattleOrDamage`, `TriggerCheck`, `AttackEnd`. Impact applies only when the attacker wins a character battle; Damage(n) replaces direct player damage; Nullify Impact suppresses it for that battle; Double Block reactivates after its first block of the turn.

- [ ] **Step 3: Implement simultaneous life reveal and win timing**

Attacker chooses life cards for each damage point, reveal all together, defender orders triggers, resolve each card then send it outside. Check zero life only after the full Trigger Check; check mandatory start-phase draw failure separately.

- [ ] **Step 4: Run GREEN and commit**

```powershell
git add Assets/Script/Network/Domain Assets/Tests/EditMode
git commit -m "feat: resolve UA combat triggers and victory"
```

### Task 7: Add serializable EffectSession choices

**Files:**
- Create: `Assets/Script/Network/Domain/Effects/EffectSessionState.cs`
- Create: `Assets/Script/Network/Domain/Effects/EffectSessionEngine.cs`
- Test: `Assets/Tests/EditMode/EffectSessionTests.cs`

**Interfaces:**
- Produces: `OpenChoice`, `ChooseOption`, `ChooseCards`, `OrderCards`, `CancelOptionalChoice` with stable opaque candidate tokens.

- [ ] **Step 1: Write ownership, stale-session, cardinality, and ordering tests**

```csharp
[Test]
public void OnlySessionOwnerCanSubmitCompleteCandidatePartition()
{
    var state = EvaRedFixture.CreateTopDeckChoice(lookCount: 5, min: 0, max: 1);
    var session = state.PendingEffectSession;
    Assert.That(EvaRedFixture.SessionEngine.ChooseCards(state, new PlayerId(1), session.Id, Array.Empty<string>()).Reason, Is.EqualTo(RejectReason.WrongPlayer));
    Assert.That(EvaRedFixture.SessionEngine.OrderCards(state, new PlayerId(0), session.Id, session.CandidateTokens.Take(4).ToArray()).Reason, Is.EqualTo(RejectReason.IncompleteOrdering));
}
```

- [ ] **Step 2: Implement session state and revalidation**

Store sessionId, ruleId, sourceInstanceId, owner, step, min/max, candidate token to instance mapping and optionality in Host state. Snapshot exposes only tokens and display-safe definition data to the owner. Every submission recomputes eligibility from current authoritative state before applying.

- [ ] **Step 3: Run GREEN and commit**

```powershell
git add Assets/Script/Network/Domain Assets/Tests/EditMode
git commit -m "feat: add authoritative UA effect sessions"
```

### Task 8: Implement Eva Red cards 069C through 085R

**Files:**
- Create: `Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs`
- Create: `Assets/Script/Network/Domain/Effects/EvaRules069To085.cs`
- Test: `Assets/Tests/EditMode/EvaRules069To085Tests.cs`

**Interfaces:**
- Produces: `EvaRedRuleRegistry.Create()` mapping exact CardId to typed event/activated/trigger handlers.

- [ ] **Step 1: Write one success and one boundary test per CardId**

Cover 069C rest-self Once Per Turn/red energy/end-Main retirement; 071R Nullify Impact; 074U empty-field energy reduction and Active Trigger; 075R Outside activation/discard two/AP one/rested play and Color Trigger; 080SR★ named Raid/active/front/Raid Trigger; 084C draw-one-discard-one and Draw Trigger; 085R both OnPlay choices and Draw Trigger.

```csharp
[Test]
public void Eva069RetiresAtEndOfMainAfterGeneratingRedEnergyOnce()
{
    var state = EvaRedFixture.CreateWithActiveFrontCharacter("UA44BT/EVA-1-069C");
    var source = state.Player(0).FrontLine.Single().TopInstanceId;
    Assert.That(EvaRedFixture.ActivateMain(state, source).Accepted, Is.True);
    Assert.That(EvaRedFixture.ActivateMain(state, source).Reason, Is.EqualTo(RejectReason.OncePerTurnUsed));
    EvaRedFixture.AdvanceToAttack(state);
    Assert.That(state.Player(0).Outside.Select(x => x.DefinitionId), Does.Contain("UA44BT/EVA-1-069C"));
}
```

- [ ] **Step 2: Run RED, register all seven definitions, run GREEN**

All temporary BP/energy modifiers carry an explicit expiry; Color uses the 075R printed target predicate rather than a global Color action.

- [ ] **Step 3: Commit**

```powershell
git add Assets/Script/Network/Domain/Effects Assets/Tests/EditMode
git commit -m "feat: implement Eva Red rules 069 through 085"
```

### Task 9: Implement Eva Red cards 093C through 100U

**Files:**
- Create: `Assets/Script/Network/Domain/Effects/EvaRules093To100.cs`
- Test: `Assets/Tests/EditMode/EvaRules093To100Tests.cs`

**Interfaces:**
- Extends: `EvaRedRuleRegistry.Create()` with four exact CardIds.

- [ ] **Step 1: Write official interaction tests**

Cover 093C look-top-five/eligible Unit-00 or Unit-01/optional add/rest ordered to bottom/Get; 094C Shinji or Unit-01 field condition/Special retirement; 100U activate up to two AP/Final only at zero life. Include zero-candidate, choose-none, ordering, full target line and multiple simultaneous Final cases.

- [ ] **Step 2: Run RED and implement through EffectSession**

093C may reveal identities only to its controller until chosen/public movement requires otherwise. 100U Final checks zero life at resolution, so a second simultaneous Final becomes ineligible after the first restores life.

- [ ] **Step 3: Run GREEN and commit**

```powershell
git add Assets/Script/Network/Domain/Effects Assets/Tests/EditMode
git commit -m "feat: implement Eva Red rules 093 through 100"
```

### Task 10: Implement Eva starter and promo cards 102R, 105SR, 070U, and 079UR

**Files:**
- Create: `Assets/Script/Network/Domain/Effects/EvaRulesStarterAndPromo.cs`
- Test: `Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs`

**Interfaces:**
- Completes: `EvaRedRuleRegistry.Create()` so all 14 deck definitions have handlers.

- [ ] **Step 1: Write full card tests**

Cover 102R look-top-two/any ordered top/rest Outside and Active Trigger; 105SR Raid Rei/Raid Trigger/Double Block; UAPR 070U look-top-three/up-to-one Outside/rest ordered top and Draw Trigger; UAPR 079UR Raid Shinji/Raid Trigger/face-down under-card state/conditional Impact (3)/attack-end timing.

```csharp
[Test]
public void RegistryRejectsStartupWhenAnyEvaDeckCardHasNoRuleCoverage()
{
    var deck = EvaRedFixture.CreateDeck();
    var registry = EvaRedRuleRegistry.Create();
    Assert.That(deck.CardIds.Distinct().Where(id => !registry.HasCoverage(id)), Is.Empty);
}
```

- [ ] **Step 2: Run RED, implement and run all EditMode tests**

Run: `powershell -ExecutionPolicy Bypass -File Tools/RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests`

Expected: every distinct Eva Red CardId reports coverage and all card interaction tests PASS.

- [ ] **Step 3: Commit**

```powershell
git add Assets/Script/Network/Domain/Effects Assets/Tests/EditMode
git commit -m "feat: complete Eva Red card rule coverage"
```

### Task 11: Build viewer-filtered Snapshots and privacy regression tests

**Files:**
- Create: `Assets/Script/Network/Domain/Snapshots/PlayerSnapshot.cs`
- Create: `Assets/Script/Network/Domain/Snapshots/PlayerSnapshotBuilder.cs`
- Create: `Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs`
- Test: `Assets/Tests/EditMode/PlayerSnapshotPrivacyTests.cs`

**Interfaces:**
- Produces: `PlayerSnapshot Build(MatchState state, PlayerId viewer)`.
- Produces: `IReadOnlyList<PrivacyViolation> SnapshotPrivacyScanner.Scan(PlayerSnapshot snapshot, MatchState state, PlayerId viewer)`.

- [ ] **Step 1: Write hidden-zone tests**

```csharp
[Test]
public void OpponentHiddenZonesContainCountsAndTokensButNoDefinitionIds()
{
    var state = EvaRedFixture.CreateMainPhaseMatch();
    var snapshot = PlayerSnapshotBuilder.Build(state, new PlayerId(0));
    Assert.That(snapshot.Players[1].Hand.Cards.All(card => card.DefinitionId == null), Is.True);
    Assert.That(snapshot.Players[1].Deck.Cards, Is.Empty);
    Assert.That(snapshot.Players[1].Deck.Count, Is.EqualTo(state.Player(1).Deck.Count));
    Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state, new PlayerId(0)), Is.Empty);
}
```

- [ ] **Step 2: Implement stable backs, scoped reveals, and cache revocation**

Opponent hand/life backs use Host-created opaque tokens that remain stable only while the instance stays in that hidden zone. Public reveal events have explicit audience and lifetime; after returning hidden, later Snapshot omits the identity and emits `ForgetRevealedIdentity` for Presenter cache cleanup.

- [ ] **Step 3: Run GREEN and commit**

```powershell
git add Assets/Script/Network/Domain/Snapshots Assets/Tests/EditMode
git commit -m "feat: redact UA player snapshots"
```

### Task 12: Drive the existing Battle Zone from authoritative snapshots

**Files:**
- Create: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Create: `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs`
- Create: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`
- Modify: `Assets/Script/Battle/UA/UABattleManager.cs`
- Modify: `Assets/Script/Battle/UA/UABattleCardUI.cs`
- Modify: `Assets/Script/Battle/UA/UAFieldSlot.cs`
- Modify: `Assets/Scenes/UA/UA Battle Zone.unity`
- Create: `Assets/Tests/PlayMode/FYP.UA.Networking.Tests.asmdef`
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: `PlayerSnapshot`, ordered `MatchEvent`, `Action<MatchCommand>`.
- Produces: `void ApplySnapshot(PlayerSnapshot snapshot)` and `void ApplyEvents(IReadOnlyList<MatchEvent> events)`.

- [ ] **Step 1: Write PlayMode reconciliation tests**

Instantiate a minimal presenter fixture with hand/life/front/energy/outside/remove transforms. Apply revision 1 then revision 2; assert GameObjects keyed by instanceId are reused, moved and removed correctly; applying revision 1 again is ignored. Assert opponent hidden cards use backs and no definition lookup.

- [ ] **Step 2: Run PlayMode RED**

Run: `powershell -ExecutionPolicy Bypass -File Tools/RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests`

Expected: compile failure naming `UABattlePresenter`.

- [ ] **Step 3: Implement Presenter and replace direct mutations at UI boundaries**

`UABattleManager` keeps serialized Scene references but delegates initialization, draw, play, move and phase actions to `UAInputCommandAdapter`. `UABattleCardUI` exposes selection/drag intent; `UAFieldSlot` reports target slot. Only `UABattlePresenter` may instantiate/move visual card objects from Snapshot.

- [ ] **Step 4: Run PlayMode GREEN and manual single-process smoke test**

Open `UA Battle Zone.unity`, attach Presenter/Adapter, use an in-memory Host MatchCore provider, and complete setup → Main → attack → Trigger without network. Expected: visual state always matches latest Snapshot and legacy keyboard shortcuts cannot mutate canonical state directly.

- [ ] **Step 5: Commit**

```powershell
git add Assets/Script/Network/Presentation Assets/Script/Battle/UA Assets/Scenes/UA/UA\ Battle\ Zone.unity Assets/Tests/PlayMode
git commit -m "feat: present authoritative UA match state"
```

### Task 13: Install NGO packages and implement command/snapshot transport

**Files:**
- Modify: `Packages/manifest.json`
- Modify: `Packages/packages-lock.json`
- Create: `Assets/Script/Network/Transport/FYP.UA.Networking.asmdef`
- Create: `Assets/Script/Network/Transport/NetworkDtos.cs`
- Create: `Assets/Script/Network/Transport/NetworkDtoMapper.cs`
- Create: `Assets/Script/Network/Transport/UANetworkCoordinator.cs`
- Create: `Assets/Script/Network/Transport/UALanConnectionService.cs`
- Test: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`
- Test: `Assets/Tests/PlayMode/UANetworkCoordinatorTests.cs`

**Interfaces:**
- Produces: `StartHost(ushort port)`, `StartClient(string address, ushort port)`, `Submit(MatchCommandEnvelope command)`, `SnapshotReceived`, `CommandRejected`.

- [ ] **Step 1: Pin released Unity 6-compatible packages**

Add exact manifest entries:

```json
"com.unity.multiplayer.playmode": "1.3.3",
"com.unity.multiplayer.tools": "2.2.6",
"com.unity.netcode.gameobjects": "2.7.0",
"com.unity.transport": "2.6.0"
```

Open the project in Unity 6000.3.9f1, wait for Package Manager resolution, then inspect `packages-lock.json`. Expected: all four packages resolve without preview suffix and the Console has zero compiler errors.

- [ ] **Step 2: Write DTO round-trip and authentication tests**

Test every command discriminator, snapshot hidden-card representation, event ordering, UTF-8 CardId with `★`, invalid payload rejection, and that a spoofed playerId field is neither defined nor accepted. Test connection 0 maps to seat 0 and connection 1 to seat 1; a third connection is rejected.

- [ ] **Step 3: Implement wire DTOs and coordinator**

Use NGO named messages or RPC DTOs with explicit enums and fields. Host receives the sender clientId from NGO, maps it to PlayerId, calls `MatchCommandProcessor.Process`, then sends a separately built Snapshot to each connected client. Do not serialize MatchState or `Dictionary<string, object>`.

- [ ] **Step 4: Run PlayMode tests and commit**

```powershell
git add Packages Assets/Script/Network/Transport Assets/Tests/PlayMode
git commit -m "feat: transport UA commands with NGO"
```

### Task 14: Build the LAN Bootstrap scene and correct Build Settings

**Files:**
- Create: `Assets/Script/Network/Presentation/UANetworkBootstrapUI.cs`
- Create: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Create: `Assets/Scenes/UA/UA Network Bootstrap.unity`
- Modify: `ProjectSettings/EditorBuildSettings.asset`
- Test: `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`

**Interfaces:**
- Consumes: `UALanConnectionService`, `UANetworkCoordinator`.
- Produces: Host/Join/IP/port/Ready flow and authoritative transition to Battle Zone.

- [ ] **Step 1: Write Bootstrap UI tests**

Test default port `7777`, invalid/blank IP validation, Host button starting host, Join button starting client, Ready disabled before connection, match start only after both deck hashes validate and both players ready, and visible Chinese connection errors.

- [ ] **Step 2: Implement an idempotent Editor scene builder**

Add menu/CLI method `UANetworkSceneBuilder.Build()` that creates one NetworkManager with UnityTransport and UANetworkCoordinator, one Canvas with Host/Join/IP/port/Ready/status controls, EventSystem, and Bootstrap UI bindings. Re-running it must update the same named objects rather than duplicate them.

- [ ] **Step 3: Generate Scene and Build Settings**

Run: `powershell -ExecutionPolicy Bypass -File Tools/RunUnityEditor.ps1 -ExecuteMethod FYP.UA.Editor.UANetworkSceneBuilder.Build`

Expected: batchmode exits 0. Assert exact build order:

```text
0 Assets/Scenes/Card Content Bootstrap.unity
1 Assets/Scenes/UA/UA Network Bootstrap.unity
2 Assets/Scenes/UA/UA Battle Zone.unity
3 Assets/Scenes/UA/UA Deck Builder Scene.unity
```

`Assets/Scenes/SampleScene.unity` must not remain in `EditorBuildSettings.asset`; the card-content scene loads UA Network Bootstrap after it is ready.

- [ ] **Step 4: Run tests and commit**

```powershell
git add Assets/Script/Network/Presentation/UANetworkBootstrapUI.cs Assets/Script/Editor Assets/Scenes/UA/UA\ Network\ Bootstrap.unity ProjectSettings/EditorBuildSettings.asset Assets/Tests/PlayMode
git commit -m "feat: add UA LAN bootstrap flow"
```

### Task 15: Add Client reconnect and Snapshot recovery

**Files:**
- Create: `Assets/Script/Network/Transport/UAReconnectService.cs`
- Modify: `Assets/Script/Network/Transport/UANetworkCoordinator.cs`
- Modify: `Assets/Script/Network/Presentation/UANetworkBootstrapUI.cs`
- Test: `Assets/Tests/PlayMode/UAReconnectTests.cs`

**Interfaces:**
- Produces: `ReconnectGrant Issue(PlayerId player, TimeSpan ttl)`, `ReconnectResult TryRebind(string token, ulong clientId)`, `RequestSnapshot(long lastKnownRevision)`.

- [ ] **Step 1: Write reconnect tests**

Use a fake clock. Disconnect Client during an EffectSession, reconnect within 30 seconds using an unguessable token, bind the same seat and receive a viewer-specific current-revision Snapshot. Assert expired/wrong tokens are rejected, Host disconnect ends the Client match, and no Host Migration starts.

- [ ] **Step 2: Implement pause and recovery behavior**

On Client disconnect, Host marks the seat disconnected and refuses commands that would advance through that player's required decision. Token is generated with 128 bits from `RandomNumberGenerator.Fill`, stored only on Host and the owning Client, and invalidated after successful rebind. Presenter performs instanceId reconciliation before resuming input.

- [ ] **Step 3: Run PlayMode tests and commit**

```powershell
git add Assets/Script/Network/Transport Assets/Script/Network/Presentation/UANetworkBootstrapUI.cs Assets/Tests/PlayMode
git commit -m "feat: recover disconnected UA clients"
```

### Task 16: Run complete verification and write the demo checklist

**Files:**
- Create: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Create: `docs/testing/ua-eva-lan-demo-checklist.md`
- Modify only if verification exposes a defect: files owned by Tasks 1–15

**Interfaces:**
- Produces: `UANetworkBuildVerifier.Verify()` returning nonzero batchmode exit on package, Scene, deck, rule coverage, hidden DTO or build-setting failure.

- [ ] **Step 1: Add build-time invariant checks**

Verifier must assert Unity version starts with `6000.3.9f1`, required package versions match the manifest, the three scenes exist in exact order, Eva Red has 50 cards/14 definitions, every definition has rule coverage, Bootstrap has one NetworkManager, and network DTO reflection finds no `MatchState`, deck order, opponent hidden CardId, `object`, or `Dictionary<string, object>` fields.

- [ ] **Step 2: Run the full automated suite**

```powershell
powershell -ExecutionPolicy Bypass -File Tools/RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests
powershell -ExecutionPolicy Bypass -File Tools/RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
```

Expected: both commands exit 0 with zero failed tests. Then run `powershell -ExecutionPolicy Bypass -File Tools/RunUnityEditor.ps1 -ExecuteMethod FYP.UA.Editor.UANetworkBuildVerifier.Verify`; expected exit 0 and `UA_NETWORK_BUILD_VERIFY_OK` in Editor log.

- [ ] **Step 3: Execute two-instance and two-PC acceptance**

Run Multiplayer Play Mode first, then two machines on the same LAN. Verify Host → IP Join → Ready → setup/mulligan → legal play/Raid → attack/block → Impact/Nullify → multi-life Trigger/Final → win. During the match inject a duplicate actionId, stale revision, 500 ms simulated delay and one Client reconnect; confirm no double AP payment, no state fork and no hidden CardId in Client logs.

- [ ] **Step 4: Write the Chinese demo checklist**

Document exact clicks, default port 7777, Windows firewall private-network permission, finding Host IPv4 with `ipconfig`, expected status messages, a prepared sequence demonstrating required mechanics, Client reconnect steps, and Host-disconnect fallback. State that Relay is not required for the FYP LAN demonstration.

- [ ] **Step 5: Inspect repository scope and commit**

```powershell
git diff --check
git status --short
git diff --name-only HEAD~15..HEAD
```

Expected: no merge markers or whitespace errors; `handoff.md` remains unstaged unless the user separately requests it; no unrelated scene/assets changed.

```powershell
git add Assets/Script/Editor/UANetworkBuildVerifier.cs docs/testing/ua-eva-lan-demo-checklist.md
git commit -m "test: verify UA Eva LAN demonstration"
```

---

## Final Acceptance Evidence

Implementation is complete only when all evidence exists in the same revision:

1. EditMode and PlayMode XML results show zero failures.
2. `UANetworkBuildVerifier.Verify` exits 0.
3. Eva Red coverage test reports 14/14 unique CardIds.
4. Snapshot privacy scanner reports zero violations for both viewers.
5. Two Unity instances finish one complete match without revision divergence.
6. Two LAN computers connect using Host IPv4 and port 7777.
7. Client reconnect restores current revision; Host disconnect exits safely.
8. `git diff --check` exits 0 and the only remaining pre-existing dirty file is the user's `handoff.md` when still present.
