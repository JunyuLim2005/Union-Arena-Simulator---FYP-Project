# UA FYP 联机架构决策记录（ADR）

状态：已接受；用户于 2026-08-02 授权在 `network` 分支内自主修改 Unity 内容、添加代码、Asset 与 GameObject，并持续实施至需求完成
日期：2026-08-02
决策范围：双人、房主权威、优先局域网的 FYP 稳定展示版本

## 1. 决策

采用以下方案：

```text
网络拓扑：Client-Host（房主权威）
局域网传输：Netcode for GameObjects + Unity Transport
公网扩展：局域网稳定后，通过同一连接适配器加入 Multiplayer Services/Relay
比赛同步：权威 MatchState + MatchCommand + DomainEvent + 按玩家脱敏 Snapshot
Unity 表现：现有 Scene 作为 Presenter，不以 Transform/GameObject 作为权威状态
卡牌同步：不为每张卡直接同步 NetworkTransform；以稳定 instanceId 和领域事件驱动显示
```

## 2. 决策背景

项目使用 Unity `6000.3.9f1` 与 GameObject/MonoBehaviour UI。现有游戏没有网络实现，战斗状态直接存在于本地 Manager、List 和 Scene Transform 中。

Unity 官方将 Netcode for GameObjects 定义为适用于 GameObject/MonoBehaviour 工作流的高级网络 SDK；Unity Transport 是其默认底层传输。Unity 官方的 NGO 与 Mirror 对比也说明，多数需要 NetworkVariable、Scene 管理、RPC 和消息能力的项目优先采用 NGO。Unity 6 的 Relay 官方接入路径使用统一 `com.unity.services.multiplayer` 包与 NGO。

参考：

- Unity 多人游戏概述：<https://docs.unity3d.com/cn/current/Manual/multiplayer.html>
- Netcode for GameObjects：<https://docs.unity3d.com/current/Manual/com.unity.netcode.gameobjects.html>
- NGO 与 Mirror 的 Relay 比较：<https://docs.unity.com/en-us/relay/ngo-vs-mirror-for-relay>
- Relay 与 NGO：<https://docs.unity.com/en-us/relay/relay-and-ngo>
- Multiplayer Services Session：<https://docs.unity.com/en-us/mps-sdk/build-sessions-landing>

## 3. 候选方案比较

| 方案 | Unity 6/GameObject 适配 | 房主权威能力 | 私有消息/会话 | 本机测试 | Relay 路径 | 实施风险 | 决策 |
|---|---|---|---|---|---|---|---|
| NGO + Unity Transport | 高，Unity 第一方 | RPC、消息、连接身份与 Scene 支持 | 可按 Client 发送 Snapshot/事件 | 可配 Multiplayer Play Mode | Unity 官方直接支持 | 中 | 采用 |
| Mirror | 高，成熟 GameObject API | 完整 Client/Server API | 可实现 | 支持多实例 | Unity Relay 有集成说明 | 中，引入第三方框架与不同维护路径 | 备用，不首选 |
| 原生 Unity Transport | 低层、自由度高 | 全部协议需自行实现 | 全部自行实现 | 工具链较底层 | 可接 Relay | 高，FYP 工期不划算 | 不采用 |
| 双方平权纯 P2P | 表面简单 | 无唯一权威 | 隐藏信息和冲突困难 | 易产生状态分叉 | 与连接方式无关 | 严重 | 禁止 |

不选择 Netcode for Entities：项目不是 DOTS/ECS 架构，卡牌对战也不需要大规模高频实体预测。

## 4. 权威边界

### 4.1 Host 独占职责

- 验证牌组、生成实体 `instanceId`。
- 生成并记录随机种子，洗牌和确定牌库顺序。
- 决定起手、生命、抽牌和所有隐藏卡牌身份。
- 验证连接身份、当前玩家、阶段、Revision 与 actionId。
- 验证 AP、能源、颜色、所有权、Slot、目标和费用。
- 执行 Raid、移动、攻击、阻挡、BP、伤害、生命触发和胜负。
- 创建、验证、超时和完成效果会话。
- 生成每位玩家不同的 Snapshot。
- 决定比赛结束与断线处置。

### 4.2 Client 允许职责

- 收集本地 UI 输入。
- 提交意图，不提交权威结果。
- 渲染自己的 `PlayerSnapshot` 与公开 Domain Event。
- 对房主拒绝或 Revision 不一致做回滚/重同步显示。
- 显示连接、等待、超时和比赛结束状态。

### 4.3 Client 禁止职责

- 自行洗牌或决定抽牌结果。
- 直接扣 AP、修改能源、移动权威区域或改变 BP。
- 自报 playerId 并要求 Host 信任。
- 提交“我已经支付费用”“目标合法”“伤害为 N”等结算结果。
- 接收对手完整手牌、牌库或私有效果候选，再只在 UI 上遮住。

## 5. 模块边界

后续实施计划应采用以下责任划分；确切命名可在实现计划中保持一致：

```text
Assets/Script/Network/Domain/
  MatchState.cs                 权威聚合
  PlayerMatchState.cs           单个玩家状态
  CardState.cs                  实体卡状态
  EffectSessionState.cs         异步效果会话
  MatchCommand.cs               指令判别联合与信封
  MatchEvent.cs                 领域事件
  MatchReducer.cs               Validate + Apply
  PlayerSnapshotBuilder.cs      按 viewer 脱敏

Assets/Script/Network/Transport/
  UANetworkCoordinator.cs       NGO Host/Client 消息入口
  UAConnectionService.cs        LAN 连接适配器
  UARelayConnectionService.cs   第二阶段 Relay 适配器
  NetworkDtoMapper.cs           领域对象与网络 DTO 映射

Assets/Script/Network/Presentation/
  UABattlePresenter.cs          Snapshot/Event -> 现有 Scene
  UAInputCommandAdapter.cs       UI 意图 -> MatchCommand
  UAEffectSessionPresenter.cs   效果会话 -> Modal

Assets/Tests/EditMode/Network/
  纯领域、验证、Snapshot 与效果会话测试

Assets/Tests/PlayMode/Network/
  Presenter、Host/Client 与 Scene 集成测试
```

核心约束：`Domain` 不引用 `UnityEngine`、GameObject、Transform、MonoBehaviour、TMP 或 NGO 类型。Transport 与 Presentation 可以引用 Domain，Domain 不反向引用它们。

## 6. Scene 与启动策略

建议新增：

```text
Assets/Scenes/UA/UA Network Bootstrap.unity
```

职责：

- 显示 Host/Join、IP、端口、准备和连接状态。
- 持有 `NetworkManager`、`UnityTransport` 与 `UANetworkCoordinator`。
- Host/Client 都准备后，由 Host 建立比赛状态并加载/显示 `UA Battle Zone.unity`。
- 一局结束后返回 Bootstrap 房间状态。

`UA Battle Zone.unity` 保留现有视觉层，逐步把输入和状态修改改为 Presenter/Command Adapter。不要一次性替换整个 Scene 或 Manager。

Build Settings 最终顺序：

```text
0  Assets/Scenes/Card Content Bootstrap.unity
1  Assets/Scenes/UA/UA Network Bootstrap.unity
2  Assets/Scenes/UA/UA Battle Zone.unity
3  Assets/Scenes/UA/UA Deck Builder Scene.unity
```

Card Content Bootstrap 在卡图内容 Ready 后进入 UA Network Bootstrap；当前不存在的 `Assets/Scenes/SampleScene.unity` 必须从 Build Settings 移除。

## 7. 协议模型

### 7.1 指令信封

```text
MatchCommandEnvelope
  matchId
  actionId
  expectedRevision
  commandType
  payload
```

`playerId` 不接受客户端 payload 的自报值；Host 从 NGO 连接 ID 映射玩家身份后注入验证上下文。

### 7.2 第一批指令

```text
SubmitDeckCommand(deckDefinition)
SetReadyCommand(isReady)
StartMatchCommand
AdvancePhaseCommand
PlayCardCommand(instanceId, slotIndex)
RaidCardCommand(raidInstanceId, baseInstanceId)
MoveCardCommand(instanceId, targetLine, targetSlotIndex)
DeclareAttackCommand(attackerInstanceId, targetPlayerId)
DeclareBlockCommand(blockerInstanceId)
PassBlockCommand
ChooseEffectOptionCommand(sessionId, optionId)
ChooseEffectCardsCommand(sessionId, selectedTokens, orderedTokens)
RequestSnapshotCommand(lastKnownRevision)
LeaveMatchCommand
```

抽牌、伤害、生命翻开、效果 Action 和胜负检查通常由房主规则流程内部产生，不允许客户端直接请求指定结果。

### 7.3 结果

```text
CommandAccepted
  actionId
  revision
  orderedEvents

CommandRejected
  actionId
  currentRevision
  reasonCode
  shouldRequestSnapshot
```

拒绝理由使用稳定枚举，例如：

```text
WrongPlayer
WrongPhase
StaleRevision
DuplicateAction
UnknownInstance
NotOwner
InvalidZone
InvalidSlot
InsufficientAP
InsufficientEnergy
InvalidTarget
EffectSessionMismatch
```

### 7.4 Revision 与幂等

- Match 初始 Revision 为 0。
- 每个接受的外部指令只增加一次 Revision。
- 同一 `actionId` 的重发不再次结算。
- `expectedRevision < currentRevision`：拒绝为过期；必要时发送 Snapshot。
- `expectedRevision > currentRevision`：拒绝为客户端状态异常并要求重同步。
- Domain Event 在同一 Revision 内具有 `eventIndex`，客户端严格按 `(revision, eventIndex)` 应用。
- Snapshot 覆盖到明确 Revision；收到旧 Event 时丢弃。

## 8. 同步策略

### 8.1 不采用“每张卡一个 NetworkTransform”作为核心

卡牌对战是低频、离散、规则驱动的状态机。直接同步卡牌 Transform 会：

- 把画面位置误当成规则位置。
- 难以验证 Slot、所有权和费用。
- 增加隐藏手牌与牌库泄漏风险。
- 让重连和 Snapshot 恢复依赖大量场景对象。

因此，卡牌以 `instanceId + zone + slotIndex + orientation` 同步。客户端 Presenter 根据权威状态创建或移动 GameObject。

### 8.2 NGO 使用范围

- 一个持久 `NetworkManager`/Coordinator。
- 必要的连接/席位 NetworkObject。
- RPC 或 Custom Messaging 传输 Command、Result 与 Snapshot DTO。
- 不在第一版为每张牌生成 NetworkObject。
- 不依赖 RPC 到达顺序保证规则顺序；Domain Revision 才是顺序依据。

## 9. 隐藏信息与 Snapshot

Host 必须分别调用：

```csharp
PlayerSnapshot BuildSnapshot(MatchState state, string viewerPlayerId);
```

Snapshot DTO 中，对手隐藏卡只能表现为：

```text
zone
count
faceDownToken（如 UI 需要稳定背面对象）
```

不得包含真实 `cardId`、`cardDefinitionId` 或效果候选身份。

公开 Reveal 通过有范围的 Domain Event 发送。Reveal 结束后，若卡返回隐藏区域，后续 Snapshot 不再包含其身份；客户端应清除缓存中的当前可见身份，避免 UI 或日志继续泄漏。

## 10. 效果会话

每个会暂停规则执行的选择都变为 `EffectSessionState`，不把 C# callback 当作跨网络状态。

```text
sessionId
ruleId
sourceInstanceId
ownerPlayerId
status
step
eligibleTokens
min/max
deadline
```

Host 收到选择后重新验证：

- Session 仍处于 `AwaitingOwnerChoice`。
- 发送者是 Session 所有者。
- token 属于当前 Session。
- 没有重复、缺失或越界选择。
- 选择满足卡型、名称、BP、区域等条件。
- 排序形成完整分区。

070/093C 的具体不变量以审计报告第 6.3 节为准。

## 11. 连接策略

### 11.1 第一阶段：LAN

- Host 输入监听端口并启动 Host。
- Client 输入局域网 IP 与端口加入。
- 两个席位固定为 0/1。
- 双方提交牌组摘要与 Ready。
- Host 验证后创建 MatchState。

此阶段不依赖 UGS 账号、Lobby 或 Relay，降低现场外部服务风险。

### 11.2 第二阶段：Relay

局域网稳定后增加 `UARelayConnectionService`：

- 使用统一 `com.unity.services.multiplayer`。
- 匿名认证。
- Host 创建 Relay allocation/session 并显示 Join Code。
- Client 使用 Join Code 加入。
- 上层 MatchCommand/Result/Snapshot 协议保持不变。

不采用已弃用的独立 Relay SDK 路径。

## 12. 包策略

批准后第一阶段拟新增：

```text
com.unity.netcode.gameobjects
com.unity.transport（若未由已选 NGO 版本传递并锁定）
com.unity.multiplayer.playmode
com.unity.multiplayer.tools
```

第二阶段拟新增：

```text
com.unity.services.multiplayer
```

不在 ADR 中硬编码未经本项目 Package Manager 解析验证的版本。实施时通过 Unity `6000.3.9f1` 的 Package Manager 选择 Released/compatible 版本，并把最终解析版本记录在 `packages-lock.json` 与实施报告中。

## 13. 断线与恢复

FYP 最低策略：

- Client 断线：Host 暂停其需要输入的效果/回合，显示倒计时。
- 短时间重新连接：连接重新绑定同一 playerId，发送该玩家私有 Snapshot。
- 超时：安全结束比赛或按已批准规则判定结果。
- Host 断线：Client 显示“房主已断线，比赛结束”，返回房间/主菜单。
- 不实现 Host Migration。

## 14. 影响与代价

正面影响：

- 规则状态可独立测试，不再依赖 Scene 才能验证。
- Host 可统一防止越权、重复和过期操作。
- 隐藏信息在发送前脱敏。
- LAN 与 Relay 共享同一比赛协议。
- Snapshot 能支持重同步和有限重连。

代价：

- 必须先抽取领域状态，短期内不能只靠几个 RPC 快速展示。
- 现有 UI 输入需要逐步改为 Command Adapter。
- 现有规则系统的 Conditions/Costs/OncePerTurn 需要补齐。
- 需要建立测试程序集和构建启动流程。

## 15. 批准范围

请用户批准或修改以下四项：

1. **网络栈：** NGO + Unity Transport，Relay 后置。
2. **权威模型：** Host 保存完整状态，Client 只提交意图并接收脱敏视图。
3. **FYP 卡池：** 优先保证指定 EVA 演示牌组、现有 070/093C 与完成一局所需规则；不承诺全卡库效果覆盖。
4. **断线范围：** Client 支持短时间重连/Snapshot；Host 断线安全结束，不做 Host Migration。

批准后才创建详细实施计划、安装网络包和修改游戏代码。
