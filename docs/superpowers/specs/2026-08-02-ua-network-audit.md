# UA 联机系统只读审计报告

审计日期：2026-08-02
审计范围：当前 `network` 分支的 Unity 项目、UA 战斗 Scene、运行时代码、效果规则与测试基础
审计性质：只读代码与资源检查；没有安装包，没有修改 `Assets/`、`Packages/`、`ProjectSettings/`、Scene、Prefab 或现有脚本

## 1. 结论摘要

当前项目是一个可运行单侧 UA 战斗与局部效果的 Unity 原型，还不是可联机的双玩家比赛核心。

最关键的事实如下：

1. 项目只有 Multiplayer Center，没有 NGO、Unity Transport、Multiplayer Services、Lobby 或 Relay 运行时实现。
2. 实战状态由 `UABattleManager`、`UARuleManager`、`UABattleCardUI` 和 `UAFieldSlot` 直接通过 List、GameObject 和 Transform 修改。
3. Scene 有玩家和对手的视觉区域，但只有一套实际牌库、手牌、生命、AP、能源、阶段和回合逻辑；对手区域目前主要是可扫描的 Transform。
4. 攻击、阻挡、伤害、生命触发与胜负只存在部分枚举或修饰器，没有完整实战流程。
5. `GameState`、`PlayerState`、`CardInstance` 与 `Zone` 是未接入实战的通用原型，概念可复用，但结构不适合作为网络 DTO。
6. 070 与 093C 的牌顶事务是目前最有价值的确定性逻辑基础，但仍依赖本地回调、对象引用和 Modal，必须提升为权威 `EffectSessionState`。
7. 仓库没有 NUnit/UnityTest 声明、没有测试 asmdef；`TCGTestRunner` 是手动 Debug 脚本，`UABattleTest.cs` 为空。
8. Build Settings 当前启用了不存在的 `Assets/Scenes/SampleScene.unity`，而实际 UA Scene 没有加入构建列表。
9. `Assets/Script` 中 60 个 C# 文件有 20 个不是 UTF-8，而是当前系统默认代码页可正确读取。实施时若整文件按 UTF-8 重写，会造成中文、日文和颜色字符损坏。

因此，不建议直接在现有 Manager 上添加 RPC。正确顺序是：

```text
纯 C# 权威比赛状态与验证
    -> 本地 Snapshot/事件表现层
    -> NGO + Unity Transport 的 Host/Client 适配
    -> 战斗与效果会话
    -> 重同步、断线和双机稳定性
```

## 2. 安全基线

### 2.1 Git 状态

审计开始时：

```text
分支：network
HEAD：699e6450 093c
上游基线：origin/main、main 同样指向 699e6450
用户已有修改：handoff.md
本轮新增：docs/superpowers/plans/2026-08-02-ua-fyp-network-audit.md
```

`handoff.md` 的现有差异为 217 行新增、157 行删除。本次审计没有编辑或格式化该文件。

### 2.2 Unity 与包

```text
Unity Editor：6000.3.9f1
Input System：1.18.0
Multiplayer Center：1.0.1
Unity Test Framework：1.6.0
```

未发现：

- `com.unity.netcode.gameobjects`
- `com.unity.transport`
- `com.unity.services.multiplayer`
- Lobby/Relay 独立运行时包
- `NetworkManager`
- `NetworkBehaviour`
- RPC 或自定义网络消息

### 2.3 Scene 与构建

实际项目 Scene：

- `Assets/Scenes/UA/UA Battle Zone.unity`
- `Assets/Scenes/UA/UA Deck Builder Scene.unity`

`UA Battle Zone.unity` 已绑定：

| `UABattleManager` 字段 | Scene 对象 |
|---|---|
| `playerHandArea` | `Player_Hand_Area` |
| `playerLifeArea` | `Player Life Area` |
| `playerFieldArea` | `Player_Field_Area` |
| `opponentFieldArea` | `Enemy_Field_Area` |
| `playerFrontLineArea` | 玩家 `FrontLine Panel` |
| `playerEnergyLineArea` | 玩家 `EnergyLine Panel` |
| `opponentFrontLineArea` | 对手 `FrontLine Panel` |
| `opponentEnergyLineArea` | 对手 `EnergyLine Panel` |

Scene 中还存在 `Enemy_Hand_Area`、`Enemy Life Area`、阶段按钮、选择 Modal、效果选项 Modal、区域查看 UI 与 AP/Energy 文本。

但 `ProjectSettings/EditorBuildSettings.asset` 只启用了：

```text
Assets/Scenes/SampleScene.unity
```

该文件不存在。没有发现 `SceneManager.LoadScene` 或其他 Scene 导航代码。即使完成网络功能，当前构建配置也无法形成可靠的 FYP 启动流程。

### 2.4 测试状态

- 没有 `[Test]`、`[UnityTest]`、`NUnit` 或 `UnityEngine.TestTools` 声明。
- 没有项目自有 `.asmdef`。
- `Assets/Script/TestScript/TCGTestRunner.cs` 在 `Start()` 中手动构造 `GameState` 并输出 Debug 日志，不提供自动断言。
- `Assets/Script/TestScript/UABattleTest.cs` 为空。
- handoff 记录的 31/31 回归结果来自临时验证材料，不是当前仓库可直接重复运行的测试套件。

### 2.5 文件编码

严格 UTF-8 检查结果：

```text
有效 UTF-8 C# 文件：40
非 UTF-8 C# 文件：20
```

`UARuleManager.cs` 等文件以系统默认代码页读取时，`赤青緑紫黄無白黒` 正常；强制按 UTF-8 读取时会乱码。实施阶段必须先记录原编码，小步修改，不能对这些文件做无差别整文件 UTF-8 重写。

## 3. 当前实战状态与操作流

### 3.1 当前状态所有权

`UABattleManager` 当前维护：

- 一套 `runtimeDeck : List<string>`。
- 一套玩家手牌 Transform。
- 一套玩家生命 Transform。
- 一套 `graveyardCards`。
- 一套 `removeAreaCards`。
- 玩家与对手的场地区域 Transform。
- 一套 `UATopDeckTransaction`。

`UARuleManager` 当前维护：

- 单个 `currentAP`。
- 单个 `currentEnergy`/`UAEnergyPool`。
- 单个 `currentPhase`。
- 没有 `activePlayerId`、回合玩家切换、回合数增长或双方独立资源。

### 3.2 状态修改表

| 用户意图/流程 | 当前入口与修改 | 随机或隐藏数据 | 建议房主指令 | 建议权威事件/客户端渲染 |
|---|---|---|---|---|
| 初始化比赛 | `UABattleManager.Update` 的 Enter 键调用 `InitializeMatch`；读取一副本地牌组并清空/重建 UI | 完整牌组内容 | `StartMatchCommand`，仅房主内部接受 | `MatchStartedEvent` + 每位玩家私有 Snapshot |
| 洗牌 | `ShuffleDeck` 使用 `UnityEngine.Random.Range` 原地修改 `runtimeDeck` | 完整顺序、随机数 | 不开放客户端指令；房主使用种子 | 对手只收牌库数量；拥有者也不必收完整顺序 |
| 起手 | `GenerateStartingHand` 连续调用 7 次 `DrawSingleCard` | 抽到的卡 | `InitializePlayerZonesCommand`，房主内部 | 自己收到 7 张身份；对手只收数量 7 |
| 生命区生成 | 从牌顶移除 7 张，创建背面且隐藏的 GameObject | 生命卡身份 | 同上 | 双方只看允许的背面/数量；触发公开时再发身份 |
| 抽牌 | Space 键、阶段按钮或 `DrawCard` Action 直接调用 `DrawSingleCard` | 牌顶身份 | `DrawCardCommand` 仅供规则/阶段内部产生，普通客户端不提交结果 | `CardMovedEvent` 私发拥有者；公开手牌数量变化 |
| 阶段推进 | `UAPhaseSectionUI` 直接 `NextPhase`，进入 Draw 后抽牌，进入 End 后刷新 | 无 | `AdvancePhaseCommand(expectedRevision)` | `PhaseChangedEvent`、`TurnChangedEvent`、资源刷新事件 |
| 登场 | `UAFieldSlot.OnDrop` 检查 Main/AP/Energy，先扣 AP，再移动 GameObject 并触发 OnPlay | 手牌身份变公开 | `PlayCardCommand(instanceId, slot)` | `CardPlayedEvent`、`ResourceChangedEvent`、效果会话事件 |
| Raid | 向已有卡的 Slot 放置；只复用普通费用检查，随后叠卡并触发 OnRaid | 手牌身份变公开、底卡关系 | `RaidCardCommand(raidInstanceId, baseInstanceId)` | `CardRaidedEvent`，包含权威底卡列表和朝向 |
| 手动移动 | Move Phase 拖放后 `TryManualMoveCardToSlot` 直接调整 Transform | 无 | `MoveCardCommand(instanceId, targetSlot)` | `CardMovedEvent`、`EnergyChangedEvent` |
| 效果移动 | `MoveCard` Action 调用 `TryMoveCardToOtherLine`，本地寻找首个空 Slot | 无 | 由效果会话内部产生，不接受客户端提交结果 | `CardMovedEvent`，Slot 必须由房主明确给出 |
| 退场 | `MoveFieldCardToGraveyard` 保存模板数据、销毁对象 | 公开 | `RetireCardCommand` 仅由战斗/效果内部产生 | `CardMovedEvent(Field -> Graveyard)` |
| 返回手牌 | 将对象直接挂到 `playerHandArea` | 公开卡重新隐藏 | 由权威效果产生 | 拥有者收到身份；对手只收区域与数量变化 |
| 移出游戏 | 保存模板数据到 `removeAreaCards` 并销毁对象 | 通常公开 | 由权威效果产生 | `CardMovedEvent(... -> RemoveArea)` |
| 070 查看牌顶 | `BeginTopDeckLook` 创建本地 Session；Modal 选择场外卡和牌顶顺序；回调提交 | 完整私有牌顶 | `ChooseEffectCardsCommand(sessionId, tokens, order)` | 私有 `EffectChoiceRequestedEvent`；完成后按可见性发区域变化 |
| 093C 搜索牌顶 | 本地 Session、资格过滤、0/1 张手牌选择、牌底排序、提交与回滚 | 完整私有牌顶与候选资格 | 同上 | 私有选择请求；公开选中卡仅在规则要求 Reveal 时发送 |
| 效果二选一 | `UAOptionSelectionModalUI` 保存本地 `Action<UAEffectRule>` 回调 | 选项通常公开 | `ChooseEffectOptionCommand(sessionId, optionId)` | `EffectOptionChosenEvent` |
| 结束阶段刷新 | `RefreshAllFieldCardsAtEndPhase` 激活己方场上全部卡、删除回合修饰器和移动标记 | 无 | `AdvancePhaseCommand` 的房主结算步骤 | 一组有序状态事件或新 Revision Snapshot |
| 攻击宣言 | 实战路径尚未实现；只有 `OnAttack`、`CanAttack()` 名称 | 攻击目标 | `DeclareAttackCommand(attackerInstanceId, targetPlayerId)` | `AttackDeclaredEvent` |
| 阻挡选择 | 实战路径尚未实现；只有 `CanBlock` 修饰器判断与 `OnBlock` 枚举 | 防守方选择 | `DeclareBlockCommand(blockerInstanceId)` / `PassBlockCommand` | `BlockDeclaredEvent` |
| BP/伤害结算 | BP 修饰器存在；`DealDamage` 枚举存在但执行器没有 case | 结算结果 | 不接受客户端结果；房主内部结算 | `BattleResolvedEvent`、`DamageResolvedEvent` |
| 生命触发 | `LifeTrigger` 枚举和 JSON 规则存在，但没有生命受伤入口 | 翻开的生命卡 | `ResolveLifeDamageCommand` 房主内部 | 私有/公开 Reveal 后创建效果会话 |
| 胜负判断 | 实战路径尚未实现 | 比赛结果 | 房主内部 `CheckWinCondition` | `MatchEndedEvent` |
| 返回房间/菜单 | 没有 Scene 导航代码 | 无 | `LeaveMatchCommand` | `MatchClosedEvent` 后导航 |

### 3.3 当前规则漏洞与网络影响

- `DrawSingleCard` 自身不检查当前回合玩家或 Draw Phase；Space 键和效果均可直接调用。
- `NextPhase` 只循环枚举，不增加回合数、不切换玩家、不重置 AP。
- Raid 只检查普通登场费用，没有在 `UAFieldSlot` 中验证基底名称、Raid 条件或所属玩家。
- `UATargetResolver` 只真正处理场上/前排/能源线候选，但对 `FrontLine` 与 `EnergyLine` 没有按实际父节点进一步区分。
- `UATargetRule` 声明的 Trait、Name、Keyword、Energy、Active/Rest、SameLine 等过滤条件尚未在 Resolver 中完整裁决。
- `UAEffectRule` 的 `Conditions`、`Costs`、`OncePerTurn`、`Optional`、`Priority` 没有统一裁决器。
- JSON 当前只有 7 个卡号、14 条顶层规则、2 个 Choice Option；规则 Action 仅使用 `Active`、`DrawCard`、`LookTopDeck`、`ModifyBP`、`MoveCard`、`SearchFromTopDeck`、`SendToOutside`。
- `PlayCard`、`PlayCardRested`、`DiscardAndSpecialSummon`、`AddToHand`、`PutBottomDeck`、`DealDamage`、`AttachFaceDownUnderTarget`、`RevealCard`、`ShuffleDeck` 等枚举没有通用执行实现。

这些不是单纯的同步问题。房主权威核心必须先定义“可否执行、支付什么、结果是什么”，网络层才能可靠传输。

## 4. 领域模型评估

### 4.1 现有通用原型的处理建议

| 类型 | 决策 | 原因 |
|---|---|---|
| `GameState` | 替换为 UA 专用 `MatchState`，可借鉴实体/区域集合概念 | 当前使用 `string CurrentPhase`、对象字典、Queue/Stack，且未接入实战 |
| `PlayerState` | 替换为显式 `PlayerMatchState` | `Resources`、`Tags`、`RuntimeData` 无法稳定序列化与验证 |
| `Zone` | 调整为显式 `ZoneState` | `CardIds` 在原型中有时存 CardId、有时按实体 ID 使用，语义不稳定 |
| `CardInstance` | 保留概念，重建为显式 `CardState` | 已有 `InstanceId`/所有者/控制者，但 `RuntimeData`、Trigger 对象不适合网络 DTO |
| `EffectContext`/`EventContext` | 替换为可判别联合或明确 DTO | `Dictionary<string, object>` 会产生类型、版本与序列化风险 |
| `EffectSystem`/`EffectResolver` | 不直接复用实现，保留“权威效果队列”思想 | 当前仅有 draw/damage/destroy 原型，且与 UAActionExecutor 分裂 |
| `UATopDeckTransaction` | 保留算法与完整分区验证，改用稳定 Session/Token DTO | 当前引用相等验证不能跨网络，但 token、快照一致性与回滚思路有效 |

### 4.2 最小权威聚合

```text
MatchState
  matchId
  revision
  status
  turnNumber
  activePlayerId
  phase
  priorityPlayerId
  winnerPlayerId
  playersById
  cardsByInstanceId
  activeEffectSession
  processedActionIds
  randomState/seedAudit

PlayerMatchState
  playerId
  seat
  ready
  ap
  hasLost
  deckInstanceIds
  handInstanceIds
  lifeInstanceIds
  frontLineSlotInstanceIds
  energyLineSlotInstanceIds
  graveyardInstanceIds
  removeAreaInstanceIds

CardState
  instanceId
  cardDefinitionId
  cardId
  ownerPlayerId
  controllerPlayerId
  zone
  slotIndex
  face
  orientation
  underneathInstanceIds
  modifiers
  perTurnFlags

EffectSessionState
  sessionId
  sourceInstanceId
  ruleId
  ownerPlayerId
  status
  step
  minChoices
  maxChoices
  eligibleTokens
  selectedTokens
  orderedTokens
  deadline
```

`cardDefinitionId` 用于区分模板/美术变体，`instanceId` 用于区分牌局中的实体卡。不能假设 `CardId` 在数据库中唯一。

### 4.3 纯领域接口

```csharp
CommandValidation Validate(MatchState state, MatchCommand command);
CommandResult Apply(MatchState state, MatchCommand command);
PlayerSnapshot BuildSnapshot(MatchState state, string viewerPlayerId);
```

要求：

- 先 `Validate`，后 `Apply`。
- 被拒绝的指令不改变状态或 Revision。
- 被接受的指令恰好增加一次 Revision。
- 一个指令可以产生多个有序 Domain Event，但它们共享同一 Revision。
- `actionId` 在牌局内幂等；重复提交返回既有结果或明确 Duplicate，不重复执行。
- `expectedRevision` 不匹配时拒绝并要求 Snapshot 重同步。
- Host 从连接身份解析 `playerId`，不相信客户端自报身份。

## 5. 隐藏信息模型

### 5.1 房主完整视图

Host 保存双方：

- 牌库完整顺序。
- 手牌身份。
- 生命区身份与顺序。
- 牌顶查看候选。
- 效果会话合法候选和选择结果。

### 5.2 玩家私有视图

玩家可以收到：

- 自己的手牌身份。
- 当前规则允许自己查看的牌顶身份。
- 自己效果会话中的合法候选 token。
- 已按规则 Reveal 的卡牌身份。
- 所有公开区域、状态、BP 与修饰器。

### 5.3 对手视图

对手只能收到：

- 手牌数量与牌库数量。
- 背面生命卡数量。
- 公开场上、墓地、移出区与规则要求公开的卡牌。
- `OpponentChoosing` 等不含候选详情的效果会话状态。

禁止先广播完整 Snapshot 再在 UI 层隐藏。脱敏必须在 Host 的 `BuildSnapshot(viewerPlayerId)` 中完成。

## 6. 效果会话审计

### 6.1 当前异步边界

- `UAOptionSelectionModalUI.Open` 保存本地 `Action<UAEffectRule>`。
- `UACardSelectionModalUI.Open` 保存本地 `Action<List<...>>`。
- `UAActionExecutor.ExecuteActions` 通过 `continueWithNext` 暂停并恢复 Action 链。
- 070 使用两阶段选择：可选场外卡 -> 强制牌顶排序 -> Commit。
- 093C 使用两阶段选择：0/1 张合资格卡 -> 强制牌底排序 -> Commit。
- `UATopDeckTransaction` 用 `Guid sessionId + int token + 引用相等` 验证完整分区。
- 093C 工作流会在手牌对象创建失败时恢复牌库并清理已创建对象。

### 6.2 建议状态机

```text
Pending
  -> AwaitingOwnerChoice
  -> Resolving
  -> Completed

Pending/AwaitingOwnerChoice
  -> Cancelled

AwaitingOwnerChoice
  -> TimedOut
  -> Cancelled 或 HostDefaultResolved
```

| 状态转换 | 授权方 | 指令/动作 | 可见性 | 重复行为 |
|---|---|---|---|---|
| `Pending -> AwaitingOwnerChoice` | Host | 规则执行器创建 Session | 所有者看候选；对手只看等待状态 | 同一 rule execution ID 只创建一次 |
| `AwaitingOwnerChoice -> Resolving` | Session 所有者 | `ChooseEffectCardsCommand` / `ChooseEffectOptionCommand` | 选择内容按规则公开 | 相同 `actionId` 返回既有结果 |
| `Resolving -> Completed` | Host | 验证、支付、区域提交、继续效果链 | 广播脱敏事件 | 不可再次 Resolve |
| `AwaitingOwnerChoice -> TimedOut` | Host 时钟 | 到达 deadline | 公开超时状态 | 单次转换 |
| `TimedOut -> Cancelled` | Host | 可选效果或安全结束策略 | 公开结果 | 终态 |
| `TimedOut -> HostDefaultResolved` | Host | 强制效果使用预先定义的确定性默认顺序 | 按正常结果脱敏 | 终态后继续链 |

FYP 第一版建议：强制选择超时采用确定性默认值，或明确判负/安全结束；不能让房主和客户端分别自行选择默认值。

### 6.3 070/093C 不变量

- 070 的两个 CardId 使用等价效果，并保留旧事务兼容入口。
- 070 最多选择 1 张放入场外，其余按玩家指定顺序回到牌库顶。
- 093C 查看最多 5 张，全部只向所属玩家展示。
- 093C 只有 `Character`/`キャラクター` 且名称包含 `零号機` 或 `初号機` 的卡可以选。
- 093C 可选择 0 或 1 张加入手牌。
- 093C 剩余卡全部进入牌库底，完整分区不可缺卡、重卡或混入其他 Session token。
- 牌底序号 `1` 表示这些牌中最靠近牌库顶部、最先被抽到的卡。
- 两个 Panel 都是强制流程，不提供 Cancel。
- 选 0 张加入手牌时，不验证 Hand Prefab/HandArea。
- 手里对象创建失败时恢复权威牌库，并撤销该 Revision 内尚未发布的表现层对象。
- 网络实现不能传输 `UABattleCardUI` 引用；应传 `sessionId + cardToken`。

## 7. 测试矩阵

### 7.1 EditMode：纯领域测试

| 测试组 | 必测内容 |
|---|---|
| 指令信封 | match/player/action/revision 校验，越权、过期、重复 actionId |
| 随机与开局 | 固定种子可复现、双方实例 ID 唯一、起手/生命/牌库完整分区 |
| 回合 | 起始玩家、阶段顺序、AP 重置、回合切换、错误玩家/阶段拒绝 |
| 费用 | 0 费、单色数量、彩色通配、AP 扣除、失败不扣费 |
| 登场/Raid/移动 | Slot、所有权、能源、基底条件、Rest/Active、移动限制、SlipStep |
| 战斗 | 攻击资格、阻挡资格、BP 比较、伤害、生命触发、牌库/生命耗尽与胜负 |
| 区域 | 手牌/场外/墓地/移出区不混用，底卡关系，返回手牌后的隐藏状态 |
| 效果 | Conditions、Costs、OncePerTurn、Optional、Priority 与 Action 顺序 |
| 070/093C | 候选过滤、0/1 选择、完整分区、排序、重复提交、超时、回滚 |
| Snapshot | 自己可见、对手脱敏、Reveal、效果候选不泄漏 |

### 7.2 PlayMode：表现层绑定

- Snapshot 创建/更新/移除正确 GameObject。
- 同一 Revision 重放不会重复创建卡牌。
- 手牌、生命和牌顶在不同 viewer 身份下正确显示背面/正面。
- 拖放只提交 Command；在房主接受前不永久修改领域状态。
- 被拒绝的拖放回到权威位置并显示原因。
- Modal 从 `EffectSessionState` 打开，完成/超时/重同步时可靠关闭。
- 070/093C 的顺序编号和强制选择语义保持不变。

### 7.3 双实例/网络测试

- Host 创建、Client 通过 IP/端口加入、双方准备、Host 开局。
- 两端只看到各自私有信息。
- Draw/Move/Main/Battle/End 与回合玩家一致。
- 重复点击只结算一次。
- 延迟、丢包与乱序不会产生不同 Revision。
- Client 伪造 playerId、费用、目标、卡牌身份或旧 Revision 均被拒绝。
- Client 请求 Snapshot 后收敛到 Host 状态。
- 070/093C 多步骤选择在延迟下完成并保持相同牌库顺序。
- Client 断线时提示等待/结束；Host 断线时安全结束比赛。
- 完成整局后双方返回房间或主界面。

### 7.4 FYP 验证

- 同一电脑双实例至少连续完成 10 局指定脚本场景。
- 两台电脑 LAN 至少连续完成 5 局完整比赛。
- 模拟常见延迟与少量丢包完成 3 局。
- 双方 Console 无持续影响比赛的 Exception。
- 使用构建版而不只是 Editor 完成最终演示彩排。
- 准备离线单机演示和预录视频作为现场网络故障备用方案。

## 8. 实施切片与修订工期

以下估算以一名开发者、保留现有 UI、美术和牌组构筑器、只保证当前 EVA 演示牌组及已列核心规则为前提。完整 10,000+ 卡牌规则覆盖不在本范围。

| 切片 | 交付物 | 估算工作日 |
|---|---|---:|
| 1 | 纯权威状态、Command/Validation/Reducer、Snapshot、EditMode 测试 | 3～5 |
| 2 | 现有 UA UI 的本地 Presenter 绑定与 Build Scene 修复 | 2～3 |
| 3 | NGO/Transport LAN 房间、席位、准备、开局、私有 Snapshot | 2～3 |
| 4 | 双玩家回合、AP、能源、抽牌、登场、Raid、移动 | 3～5 |
| 5 | 攻击、阻挡、伤害、生命触发、胜负 | 3～5 |
| 6 | Effect Session、条件/费用基础裁决、070/093C 联机回归 | 3～5 |
| 7 | Revision 重同步、幂等、断线、网络模拟和 LAN 稳定性 | 3～5 |
| 8 | 可选 Relay、构建、演示 Runbook 与备用方案 | 2～4 |

可并行或复用部分工作后的里程碑估算：

```text
LAN 可游玩的受控垂直切片：10～15 个工作日
FYP 稳定展示版：15～23 个工作日
加入 Relay 并完成公网验证：额外 2～4 个工作日
完整卡库、商业级重连/匹配/防作弊：不在当前估算内
```

handoff 原先的 3～5 天 LAN、7～12 天 FYP 估算偏乐观，原因是当时尚未确认：运行时网络包完全缺失、第二玩家状态缺失、战斗结算缺失、Build Settings 无效、自动化测试缺失。

## 9. 风险、负责人和缓解措施

| 风险 | 等级 | 负责人 | 缓解措施 |
|---|---|---|---|
| 状态和 GameObject 强耦合导致双方分叉 | 高 | 实施开发者 | 先做纯领域 Reducer，再接 Presenter 和网络 |
| 隐藏信息通过完整 Snapshot 泄漏 | 严重 | 网络/领域实现者 | Host 按 viewer 构建 DTO；禁止客户端自行遮罩完整状态 |
| 攻击/阻挡/伤害规则尚未实现 | 高 | 用户确认规则；实施开发者落地 | 实施前冻结 FYP 所需规则清单和测试场景 |
| Conditions/Costs/OncePerTurn 未裁决 | 高 | 规则实现者 | 在 Effect Session 前增加统一 Rule Gate |
| CardId 重复、实体身份缺失 | 高 | 领域实现者 | `cardDefinitionId` 与唯一 `instanceId` 分离 |
| 070/093C 本地回调无法跨延迟恢复 | 高 | 效果实现者 | 权威 EffectSession + token + Snapshot 恢复 |
| 没有自动化测试 | 高 | 实施开发者 | 切片 1 先建立 EditMode asmdef 与确定性测试 |
| Build Settings 指向不存在 Scene | 高 | Unity 集成实现者 | 切片 2 建立启动 Scene 并验证 Windows Build |
| 混合源文件编码被整文件改写破坏 | 高 | 所有修改者 | 修改前检测编码；小范围 Patch；另立编码迁移任务 |
| Client 伪造费用/目标/结果 | 严重 | Host 验证实现者 | 连接身份绑定 playerId；Host 重算所有规则 |
| 重复/旧消息重复结算 | 高 | 协议实现者 | actionId 幂等缓存 + expectedRevision |
| 房主断线 | 中 | 产品范围由用户批准；网络实现者提示 | FYP 版安全结束，不实现 Host Migration |
| Relay/UGS 账号或校园网络风险 | 中 | 用户提供项目配置；实施开发者集成 | LAN 先行，Relay 后置，保留离线备用 |
| 当前规则 JSON 只覆盖少量卡 | 中/高 | 用户确定演示牌组；数据/规则实现者补齐 | 冻结 FYP 演示卡池，不承诺全卡库 |

## 10. 审计完成情况

- 已记录 Git、Unity、包、Scene、Build Settings、脚本与测试基线。
- 已将当前操作映射为建议权威 Command/Event，缺失流程已明确标注。
- 已给出现有通用模型的保留/替换决策和最小权威聚合。
- 已定义公开、私有与对手 Snapshot 边界。
- 已定义 Effect Session 状态机和 070/093C 不变量。
- 已给出 EditMode、PlayMode、网络与 FYP 测试矩阵。
- 已修订实施切片和工期。
- 已列出风险、负责人和缓解措施。

下一步是批准配套 ADR。批准前不安装网络包、不开始游戏代码实施。
