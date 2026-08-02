# UA FYP 联机系统只读审计计划

> **供代理执行者使用：** 必须使用子技能 `superpowers:executing-plans`，按任务逐项执行本计划。所有步骤使用复选框（`- [ ]`）跟踪。

**目标：** 在审计期间不修改游戏代码，为可稳定展示的双人、房主权威 UNION ARENA FYP 原型产出基于证据的架构决策和文件级实施计划。

**架构：** 房主是洗牌顺序、回合、费用、区域、战斗、效果与比赛结果的唯一权威。先把权威比赛状态和指令验证从 Unity UI/GameObject 中分离，再仅将 Netcode for GameObjects 用作传输与会话适配层；每个客户端只渲染经过玩家权限过滤的权威状态视图。

**技术栈：** Unity `6000.3.9f1`、C#、现有 GameObject/MonoBehaviour UI；局域网阶段建议使用 Netcode for GameObjects + Unity Transport；局域网稳定后可选接入 Unity Multiplayer Services/Relay；使用 Unity Test Framework、Multiplayer Play Mode 和 Multiplayer Tools 进行双客户端与网络条件测试。

## 全局约束

- 本计划首次执行仅限只读：不得修改 `Assets/`、`Packages/`、`ProjectSettings/`、Scene、Prefab、TMP 资源或现有游戏脚本。
- 保留 `handoff.md` 当前未提交修改，以及工作区中所有属于用户的改动。
- 在审计报告和架构决策获批之前，不安装任何网络包。
- 必须采用房主权威：客户端只提交操作意图，不得提交权威费用、随机结果、区域结果、伤害结果或效果结算结果。
- 每张实体卡必须使用稳定且唯一的 `instanceId`；`CardId`、GameObject 引用、Transform 顺序和 List 下标都不能作为网络身份。
- 必须分离公开状态与私有状态视图。对手只能收到手牌/牌库数量和规则允许公开的信息，不能收到完整隐藏卡牌身份。
- 指令和事件必须包含 `matchId`、`playerId`、`actionId` 和 `expectedRevision`，用于鉴权、幂等与过期消息拒绝。
- `EVA-1-070U` 兼容性，以及 `EVA-1-093C` 的选择和牌底排序语义，均属于必须保留的回归要求。
- 首个交付目标是局域网 Host/Client。Relay 是第二阶段可选连接适配器，不是局域网里程碑的前置条件。
- 不承诺 Host Migration；在 FYP 范围内，房主断线时允许以明确提示安全结束比赛。

---

## 已核实的起始状态

- `Packages/manifest.json` 包含 `com.unity.multiplayer.center`，但没有 Netcode for GameObjects、Unity Transport、Multiplayer Services、Lobby 或 Relay 包。
- `Assets/` 下没有 `NetworkManager`、`NetworkBehaviour`、RPC、Lobby、Relay 或 Transport 实现。
- `UABattleManager`、`UARuleManager`、`UAFieldSlot` 和 `UAPhaseSectionUI` 会直接修改本地 GameObject、List、AP、能源和阶段状态。
- `UABattleManager.ShuffleDeck` 使用本地 `UnityEngine.Random.Range`。
- `GameState`、`PlayerState`、`Zone` 和 `CardInstance` 构成了一套尚未接入实际 UA 战斗的纯数据原型。
- `CardInstance` 已包含 `InstanceId`、`CardId`、所有者和控制者字段，但实战中的手牌和场上卡仍携带 `UACardTemplate`，没有稳定的运行时实体身份。
- 仓库中没有受版本控制的自动化测试覆盖：`TCGTestRunner` 是运行时调试脚本，`UABattleTest.cs` 为空。
- 在已检查的实战路径中，攻击宣言、阻挡者选择、伤害/生命结算、胜负判断、第二位玩家的完整状态以及权威回合切换均未实现。

## 计划产出的审计文档

- 审计期间创建：`docs/superpowers/specs/2026-08-02-ua-network-audit.md`
- 审计期间创建：`docs/superpowers/specs/2026-08-02-ua-network-architecture.md`
- 架构批准后创建：`docs/superpowers/plans/2026-08-02-ua-network-implementation.md`

### 任务 1：记录可复现的安全基线

**文件：**
- 读取：`handoff.md`
- 读取：`readme.md`
- 读取：`ProjectSettings/ProjectVersion.txt`
- 读取：`Packages/manifest.json`
- 读取：`Packages/packages-lock.json`
- 审计期间创建：`docs/superpowers/specs/2026-08-02-ua-network-audit.md`

**接口：**
- 输入：当前 Git 工作区与 Unity 项目元数据。
- 输出：包含分支、提交、脏文件、Unity 版本、已安装多人游戏包、Scene 和构建目标的精确基线章节。

- [ ] **步骤 1：在不修改工作区的情况下记录 Git 状态**

运行：

```powershell
git status --short --branch
git log -5 --oneline --decorate
git diff -- handoff.md
```

预期：分支为 `network`，位于提交 `699e6450`；当前仅报告 `handoff.md` 被修改。如果状态不同，则记录新状态并保留所有已有修改。

- [ ] **步骤 2：记录 Unity 与包状态**

运行：

```powershell
Get-Content -Raw ProjectSettings/ProjectVersion.txt
Get-Content -Raw Packages/manifest.json
rg -n -i "netcode|transport|multiplayer|relay|lobby" Packages/packages-lock.json
```

预期：Unity 为 `6000.3.9f1`；已安装 Multiplayer Center；没有运行时网络包。

- [ ] **步骤 3：盘点相关 Scene、Prefab、脚本与测试**

运行：

```powershell
rg --files Assets Packages Tests -g "*.unity" -g "*.prefab" -g "*.cs" -g "*.asmdef" | Sort-Object
```

预期：实战 UA Scene 包括 `Assets/Scenes/UA/UA Battle Zone.unity` 和 `Assets/Scenes/UA/UA Deck Builder Scene.unity`；除非仓库发生变化，否则只能找到调试型测试脚本。

- [ ] **步骤 4：创建审计报告的基线章节**

只写入前述命令取得的证据。加入“已保留的用户改动”小节并列出脏文件，同时注明本次审计没有安装包，也没有修改游戏资源。

### 任务 2：绘制所有实战状态修改与 UI 操作意图

**文件：**
- 读取：`Assets/Script/Battle/Base/BaseBattleManager.cs`
- 读取：`Assets/Script/Battle/UA/UABattleManager.cs`
- 读取：`Assets/Script/Battle/UA/UARuleManager.cs`
- 读取：`Assets/Script/Battle/UA/UABattleCardUI.cs`
- 读取：`Assets/Script/Battle/UA/UAFieldSlot.cs`
- 读取：`Assets/Script/Battle/UA/UAPhaseSectionUI.cs`
- 读取：`Assets/Script/Battle/UA/UAActionExecutor.cs`
- 读取：`Assets/Scenes/UA/UA Battle Zone.unity`
- 审计期间修改：`docs/superpowers/specs/2026-08-02-ua-network-audit.md`

**接口：**
- 输入：当前本地游戏代码与 Scene 序列化绑定。
- 输出：状态修改表，列为“用户意图”“当前入口”“修改的状态”“随机/隐藏数据”“所需房主指令”“客户端渲染事件”。

- [ ] **步骤 1：定位所有输入入口**

运行：

```powershell
rg -n "Input\.|OnClick|onClick|OnDrop|OnBeginDrag|OnEndDrag|IPointer|IDropHandler|Button" Assets/Script/Battle Assets/Script/CardTemplate\&Database -g "*.cs"
```

预期：找出键盘开局/抽牌快捷键、阶段按钮、拖放登场和移动输入，以及 Modal 选择回调。

- [ ] **步骤 2：定位所有权威状态候选项**

运行：

```powershell
rg -n "Random\.|runtimeDeck|currentAP|currentEnergy|currentPhase|IsRest|graveyardCards|removeAreaCards|playerHandArea|playerLifeArea|FrontLine|EnergyLine|Destroy\(|Instantiate\(" Assets/Script/Battle/UA -g "*.cs"
```

预期：洗牌、抽牌、支付 AP、阶段切换、Rest/Active 状态、区域转移与 GameObject 生命周期修改全部进入状态修改表。

- [ ] **步骤 3：从 UI 追踪每个操作直到最终状态修改**

必须完整覆盖这些操作：比赛初始化、洗牌、起手、生命区生成、抽牌、阶段推进、登场、Raid、手动移动、退场、返回手牌、移出游戏、查看/搜索/提交/取消牌顶事务、效果选项/卡牌选择、结束阶段刷新、攻击、阻挡、伤害、生命触发和胜负判断。

若路径缺失，写明“实战路径尚未实现”，并引用已检查的文件或搜索证据。不能仅依据枚举名称推断功能已经实现。

- [ ] **步骤 4：分离指令与表现层**

为每个已实现操作分配一个建议指令名，例如 `PlayCardCommand`、`MoveCardCommand`、`AdvancePhaseCommand` 或 `ChooseEffectCardsCommand`。把直接 GameObject/Transform 修改标记为表现层工作：它应由权威状态事件驱动，不能充当比赛状态本身。

### 任务 3：确定权威领域状态边界

**文件：**
- 读取：`Assets/Script/GameState.cs`
- 读取：`Assets/Script/PlayerState.cs`
- 读取：`Assets/Script/Zone.cs`
- 读取：`Assets/Script/CardTemplate&Database/Base/CardInstance.cs`
- 读取：`Assets/Script/EffectSystem.cs`
- 读取：`Assets/Script/EffectResolver.cs`
- 读取：`Assets/Script/TriggerSystem.cs`
- 读取：`Assets/Script/Battle/UA/UAEffectRule.cs`
- 读取：`Assets/Script/Battle/UA/UAEffectExecutionContext.cs`
- 审计期间修改：`docs/superpowers/specs/2026-08-02-ua-network-audit.md`

**接口：**
- 输入：尚未接入实战的通用状态原型和实际 UA 战斗模型。
- 输出：每个现有状态类的“保留/调整/替换”决策，以及明确的聚合边界建议。

- [ ] **步骤 1：证明当前使用边界**

运行：

```powershell
rg -n "\b(GameState|PlayerState|CardInstance|Zone|EffectSystem|EffectResolver|TriggerSystem)\b" Assets/Script -g "*.cs"
```

预期：通用状态类只被原型效果和测试代码引用，实战 `UABattleManager` 流程未使用它们。

- [ ] **步骤 2：定义最小权威聚合**

审计报告必须为以下结构提出明确字段：

```text
MatchState：matchId、revision、turnNumber、activePlayerId、phase、winnerPlayerId
PlayerMatchState：playerId、seat、ap、ready、hasLost、deck 区、hand 区、life 区、front line、energy line、graveyard、remove area
CardState：instanceId、cardId、ownerPlayerId、controllerPlayerId、zone、slot、face、orientation、underneathInstanceIds、modifiers
EffectSessionState：sessionId、sourceInstanceId、ruleId、ownerPlayerId、status、最少/最多选择数、eligibleInstanceIds、selectedInstanceIds、orderedInstanceIds、deadline
```

记录现有通用类能否调整复用，并确保网络 DTO 不再依赖 `Dictionary<string, object>`。为保证 FYP 稳定性，应优先使用显式、可序列化字段。

- [ ] **步骤 3：定义确定性的 Reducer 边界**

在架构报告中规定以下纯接口；本阶段暂不实现代码：

```csharp
CommandResult Apply(MatchState state, MatchCommand command);
CommandValidation Validate(MatchState state, MatchCommand command);
PlayerSnapshot BuildSnapshot(MatchState state, string viewerPlayerId);
```

要求每个被接受的指令恰好将 `revision` 增加一次，并产生有序领域事件。被拒绝的指令不得改变状态或 `revision`。

### 任务 4：设计隐藏信息视图与效果会话

**文件：**
- 读取：`Assets/Script/Battle/UA/UAActionExecutor.cs`
- 读取：`Assets/Script/Battle/UA/UATopDeckTransaction.cs`
- 读取：`Assets/Script/Battle/UA/UATopDeckSearchCommitWorkflow.cs`
- 读取：`Assets/Script/Battle/UA/UACardSelectionRequest.cs`
- 读取：`Assets/Script/Battle/UA/UATopDeckSelectionRequest.cs`
- 读取：`Assets/Script/Battle/UA/UACardSelectionModalUI.cs`
- 读取：`Assets/Script/Battle/UA/UAOptionSelectionModalUI.cs`
- 读取：`Assets/Resources/UA/ua_effect_rules.json`
- 审计期间修改：`docs/superpowers/specs/2026-08-02-ua-network-audit.md`

**接口：**
- 输入：现有同步和异步效果流程，包括 070 与 093C。
- 输出：可应对延迟、重复提交、取消、超时和断线重连 Snapshot 的可见性规则及效果会话状态机。

- [ ] **步骤 1：盘点异步边界**

运行：

```powershell
rg -n "callback|Action<|onComplete|Complete|Cancel|BeginTopDeck|CommitTopDeck|Selection|Choice|Order|RuleId|EVA-1-070U|EVA-1-093C" Assets/Script/Battle/UA Assets/Resources -g "*.cs" -g "*.json"
```

预期：审计报告列出所有会暂停规则执行的回调，以及每个 Modal 的完成路径。

- [ ] **步骤 2：定义效果会话状态转换**

除非证据表明只需更小子集，否则使用以下状态：

```text
Pending -> AwaitingOwnerChoice -> Resolving -> Completed
Pending/AwaitingOwnerChoice -> Cancelled
AwaitingOwnerChoice -> TimedOut -> Cancelled 或 HostDefaultResolved
```

对每个转换记录：获授权的操作方、可接受指令、产生的事件、可见范围与重复指令行为。

- [ ] **步骤 3：定义按所有者过滤的 Snapshot**

所有者视图可以包含自己的手牌身份、当前规则允许查看的牌顶，以及可选择的私有候选项。对手视图只能包含公开区域、公开展示、手牌/牌库数量和通用的“对手正在选择”会话状态。房主保留完整状态。

- [ ] **步骤 4：锁定 070/093C 回归语义**

记录以下不变量：070 保留兼容入口；093C 可选择零或一张合资格角色；剩余卡牌由所属玩家排序后放到牌库底部；序号 `1` 位于这些牌中最靠近牌库顶部的位置，也会最先被抽到；强制 Panel 不允许取消；选择零张加入手牌时不依赖 Hand Prefab。

### 任务 5：产出并批准网络架构决策记录（ADR）

**文件：**
- 读取：`Packages/manifest.json`
- 审计期间创建：`docs/superpowers/specs/2026-08-02-ua-network-architecture.md`

**接口：**
- 输入：任务 1～4 的审计证据与 Unity 官方文档。
- 输出：确定运行时网络栈、权威模型、LAN/Relay 边界、序列化模型与 Scene 启动策略的决策记录。

- [ ] **步骤 1：比较适合本仓库的可行网络栈**

比较 Netcode for GameObjects + Unity Transport、Mirror 和原生 Unity Transport，评价维度必须包括：Unity 6 兼容性、GameObject 适配性、房主权威 RPC/消息、按所有者发送的消息、本机双玩家测试、Relay 接入路径、实施时间和 FYP 运行风险。

使用以下第一方文档：

- Unity 多人游戏概述：<https://docs.unity3d.com/cn/current/Manual/multiplayer.html>
- Netcode for GameObjects 包手册：<https://docs.unity3d.com/current/Manual/com.unity.netcode.gameobjects.html>
- Relay 与 NGO：<https://docs.unity.com/en-us/relay/relay-and-ngo>

- [ ] **步骤 2：记录推荐决策**

建议局域网里程碑使用 Netcode for GameObjects + Unity Transport，因为本项目采用 GameObject/MonoBehaviour，而 Unity 将 NGO 定义为其 GameObject 高级网络 SDK。Relay 置于同一连接适配器之后；只有直接 LAN 稳定后才加入 `com.unity.services.multiplayer`，因为 Unity 将统一 Multiplayer Services 包作为 Unity 6 的 Relay 接入路径。

- [ ] **步骤 3：定义 Scene 启动边界**

指定新建启动 Scene 或 Additive Bootstrap Prefab，不把连接初始化分散嵌入 `UA Battle Zone.unity`。未来实施计划必须在完成 Scene 序列化绑定审计后，给出确切 Scene/Prefab 名称。

- [ ] **步骤 4：暂停并等待用户批准架构**

提交审计报告、ADR、未解决风险、待增加的包和修订工期。在用户批准网络架构和范围前，不安装包、不编辑游戏代码。

### 任务 6：定义测试矩阵与实施切片

**文件：**
- 读取：`Assets/Script/TestScript/TCGTestRunner.cs`
- 读取：`Assets/Script/TestScript/UABattleTest.cs`
- 审计期间修改：`docs/superpowers/specs/2026-08-02-ua-network-audit.md`
- 批准后创建：`docs/superpowers/plans/2026-08-02-ua-network-implementation.md`

**接口：**
- 输入：已批准的聚合模型、指令、可见性规则与网络适配器决策。
- 输出：按风险排序的测试矩阵，以及每个切片都能形成可游玩、可独立验证里程碑的实施计划。

- [ ] **步骤 1：评估当前可测试性**

除非仓库证据显示它已接入 Unity Test Framework，否则将 `TCGTestRunner` 记录为手动运行时调试工具。若 `UABattleTest.cs` 仍为空，也应如实记录。区分目前必须依赖 Scene/Transform 才能测试的逻辑，以及已经可以作为普通 C# 运行的逻辑。

- [ ] **步骤 2：定义必需的 EditMode 测试**

必须包含以下确定性测试：指令鉴权、`expectedRevision`、重复 `actionId`、洗牌种子可复现性、抽牌、AP/能源费用、登场、Raid、移动限制、战斗伤害、生命减少、胜负条件、私有 Snapshot 脱敏，以及 070/093C 效果会话状态转换。

- [ ] **步骤 3：定义必需的 PlayMode/网络测试**

必须包含以下 Host/Client 测试：创建/加入房间、准备、起始 Snapshot、己方/对手隐藏信息、回合所有权、阶段限制、重复点击、延迟或乱序指令、断线 UI、重新获取 Snapshot、完成整局比赛以及返回房间/主菜单。

- [ ] **步骤 4：按批准门槛拆分实施阶段**

后续实施计划必须采用以下可独立演示的切片：

1. 纯权威状态 + 指令 Reducer，并配套 EditMode 测试。
2. 将现有 UA UI 绑定到 Snapshot/事件的本地表现层。
3. NGO/Transport 房间、席位、准备和初始私有 Snapshot。
4. Draw/Move/Main/End 回合循环、AP、能源、登场、Raid 与移动。
5. 攻击宣言、阻挡、伤害、生命触发和胜负判断。
6. 效果会话，以及 070/093C 联机回归测试。
7. Revision 重同步、重复请求防护、断线处理和 LAN 长时间稳定性测试。
8. 可选 Relay 适配器与 FYP 演示操作手册。

- [ ] **步骤 5：根据实际缺口修订工期**

完成审计后，按切片给出工期估算。明确区分“LAN 可游玩”“FYP 稳定展示”和“已启用 Relay”；不能直接沿用 handoff 的估算，必须结合以下已发现事实重新评估：当前没有运行时网络包、没有战斗结算、没有第二玩家完整状态、没有自动化测试。

## 审计完成门槛

只有满足以下所有条件，只读审计才算完成：两份审计文档均已创建；每个状态修改都已归入权威指令/事件或标记为缺失；隐藏信息视图明确；070/093C 不变量已记录；待加入的包已列出；风险具有对应负责人和缓解措施；用户已获得足够信息批准或拒绝架构。在用户批准前，不开始游戏功能实施。
