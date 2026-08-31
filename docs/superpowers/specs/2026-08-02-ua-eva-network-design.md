# UA EVA Red 双人联机完整演示设计

- 日期：2026-08-02
- 状态：待用户书面审阅
- 目标分支：`network`
- Unity：`6000.3.9f1`
- 首发范围：Host 与 Client 均使用固定 `Assets/Decks/UA/Eva Red.json`，完成一局符合官方规则、可稳定演示的双人局域网对战

## 1. 目标与验收边界

本阶段不是“把现有单机画面同步出去”，而是先建立唯一、可测试的比赛规则状态，再让现有 Unity 场景显示该状态，最后由 NGO 在两台实例之间传输玩家意图和脱敏结果。

完成标准：

1. 两个 Unity 实例或两台电脑可通过局域网 Host/Join 建立房间。
2. 双方固定装载并验证同一份 50 张 `Eva Red` 主牌组与 3 张 AP 牌。
3. 支持先后攻、7 张起手、一次整手重抽、7 生命、AP 成长与完整五阶段。
4. 支持登场、Raid、移动、事件、场地、Activate: Main、攻击、阻挡、BP 战斗、玩家伤害、生命 Trigger 与胜负。
5. 完整实现该牌组 14 个唯一 CardId 的卡面能力及官方 EVA Q&A 交互。
6. Client 看不到对手手牌、牌库顺序、暗置生命或私有选择候选的真实身份。
7. 重复、越权、过期或非法命令不会改变比赛状态；Client 可通过 Snapshot 恢复一致状态。
8. 规则核心在无 Scene、无网络条件下有自动化测试；双实例 LAN 流程有可重复的验收步骤。

明确不纳入首发：自由组牌联机、全 UA 卡池、观战、匹配大厅、排行榜、Host Migration、跨公网 Relay。Relay 是 LAN 稳定后的第二阶段，不能改变上层比赛协议。

## 2. 官方规则基线与裁定优先级

比赛流程以 2024-08-30 的 UNION ARENA 官方规则手册为基线；EVA 卡牌以日本官方 `UA44BT`、`UA44ST`、`UAPR` 卡表及 2025-09/10 官方 Q&A 为准。实现裁定优先级为：

1. 最新且适用于该卡号的官方 Q&A；
2. 卡面印刷文本；
3. 官方规则手册；
4. 项目测试中记录的解释性样例。

若来源变化，只更新规则数据与测试裁定，不让 Presenter 或网络层内嵌规则。依据详见 [官方规则研究](../../research/2026-08-02-union-arena-official-rules.md)。

首发必须覆盖的基础规则包括：

- 主牌组恰好 50 张、同卡号最多 4 张，Special/Color/Final Trigger 各类型合计最多 4 张，另备 3 张 AP。
- 随机决定选择先后攻的一方；双方各抽 7，依次决定是否进行一次整手重抽，再各设置 7 生命。
- 开始、移动、主、攻击、结束五阶段；先攻首回合跳过正常抽牌，但仍可支付 1 AP 额外抽牌。
- Player One 前三回合 AP 数为 1/2/3，Player Two 为 2/2/3；AP 支付后休息，开始阶段激活。
- 前线与能源线各最多 4 个位置；能源是持续门槛，AP 才是支付资源。
- 攻击者 BP 大于或等于阻挡者即获胜并使阻挡者退场；攻击者 BP 较低时不会因战败退场。
- 多点伤害同时翻开生命，再由受伤方安排 Trigger 处理顺序；本次 Trigger Check 完成后才检查生命归零败北，允许 Final 补回生命。
- 开始阶段应正常抽牌却无牌可抽时败北；其他抽牌失败不自动败北。

## 3. 选定方案

采用“权威规则核心优先”方案，顺序固定为：

1. 纯 C# `MatchCore` 与 `UARuleEngine`；
2. 自动化规则测试与 EVA Red 全牌效果；
3. 现有 `UA Battle Zone` 的 Presenter/输入适配；
4. NGO + Unity Transport 的 Host/Client LAN；
5. 断线恢复、双实例验收与演示打磨；
6. LAN 稳定后再接 Relay。

未采用的方案：

- 直接给现有 Manager 加 RPC：改动看似少，但规则仍分散在 Transform、UI 和本地 List 中，容易出现双方状态分叉和隐藏信息泄漏。
- 每张卡一个 NetworkObject/NetworkTransform：卡牌对战是低频离散状态机，不需要持续同步画面坐标；该做法会把视觉位置误当规则状态，并增加重连成本。

## 4. 模块与依赖边界

### 4.1 MatchCore

纯 C# 权威领域层，不引用 `UnityEngine`、MonoBehaviour、GameObject、TMP 或 NGO。

职责：

- 保存比赛、玩家、区域、卡牌实例、Raid 堆叠、阶段、AP、持续效果和待决选择。
- 接收命令，验证身份/时点/费用/目标，原子地更新状态并产生有序事件。
- 管理随机种子、洗牌、抽牌、生命和胜负检查。
- 按 viewer 构建脱敏 Snapshot。

### 4.2 UARuleEngine

规则解释层，依赖 MatchCore 的稳定接口，不依赖 Unity 表现。

职责：

- 五阶段与攻击子步骤状态机。
- 登场、Raid、移动、攻击、阻挡、伤害、Trigger Check 等通用规则。
- 费用、条件、目标、持续时间、Once Per Turn 与离场后新实例语义。
- EVA Red 14 个 CardId 的数据化效果与官方 Q&A 裁定。

### 4.3 UABattlePresenter

现有 Scene 的兼容表现层。

职责：

- 从 `PlayerSnapshot` 和公开事件创建、移动、翻转、激活/休息卡牌 GameObject。
- 把按钮、拖放、卡牌点击翻译为命令，不直接修改 AP、手牌、区域或生命。
- 显示当前玩家、阶段、合法操作、待决选择、拒绝原因、连接与比赛结果。

现有 Manager 暂时作为兼容外观，逐项移除其权威写入；不进行与联机无关的全场景重构。

### 4.4 UANetworkAdapter

使用 Netcode for GameObjects 与 Unity Transport。

职责：

- 建立 Host/Client、绑定连接与玩家席位、传输命令/结果/Snapshot。
- 只序列化明确 DTO，不序列化 GameObject 或通用 `Dictionary<string, object>`。
- Host 运行唯一 MatchCore；Client 没有可提交为权威结果的本地规则状态。

依赖方向固定为：

```text
Unity UI/Scene -> Presenter -> Command DTO -> Network Adapter
                                           -> Host MatchCore -> Rule Engine
Host MatchCore -> viewer-filtered Snapshot/Event -> Network Adapter -> Presenter
```

## 5. 权威状态模型

每张实体卡都有不可复用的 `instanceId`，不能只用 CardId 标识。最小状态包括：

- `MatchState`：matchId、revision、随机种子、当前玩家、回合、阶段、攻击步骤、胜负状态。
- `PlayerState`：牌库顺序、手牌、生命、前线、能源线、退场区、移除区、AP 区与回合计数。
- `CardInstance`：instanceId、definitionId、owner、controller、zone、slot、朝向、修正、临时标记、Raid 上下层。
- `EffectSession`：sessionId、规则来源、所有者、当前步骤、合法候选 token、数量/排序约束和超时策略。
- `TriggerCheck`：同时翻开的生命、待结算 Trigger、受伤方所选顺序与完成标记。

所有区域移动只能经过领域操作；卡从场上离开再登场时按新对象处理，Once Per Turn 不能错误沿用。Raid 整体离场时按官方规则分别处理顶牌和底牌去向。

## 6. 命令、事件与一致性

Client 只提交意图：

```text
MatchCommandEnvelope
  matchId
  actionId
  expectedRevision
  commandType
  payload
```

首发命令覆盖 Ready、重抽决定、阶段推进、额外抽牌、登场、Raid、移动、发动能力、事件、攻击、阻挡/不阻挡、效果选择、Trigger 顺序、请求 Snapshot 与离开比赛。

Host 从 NGO 连接 ID 推导玩家身份，忽略 payload 中任何自报 playerId。处理顺序：

1. 验证 match、连接身份、actionId 与 expectedRevision。
2. 验证当前时点、所有权、区域、位置、AP、能源、费用、目标和 EffectSession。
3. 在一份工作状态上完成全部规则结算。
4. 成功后原子提交，revision 增加一次，并产生带 `eventIndex` 的有序事件。
5. 分别为 Host/Client 构建脱敏结果；失败时状态和 revision 均不变。

同一 actionId 重发时不得再次结算。旧 revision 返回 `StaleRevision` 并要求刷新；未来 revision 视为客户端异常并强制 Snapshot。客户端按 `(revision, eventIndex)` 应用，丢弃旧事件。

## 7. 隐藏信息

Host 持有完整牌库、手牌、生命与私有候选；每个接收者只得到自己的视图。

- 自己的手牌可见 CardId 和 instanceId；对手手牌只有数量与稳定背面 token。
- 牌库只公开数量，不公开顺序。
- 暗置生命不公开身份；翻开时只在规则允许的时间与范围公开。
- 查看牌库顶 N 张、从中选择、排序等候选只发给选择者。
- 公开 Reveal 结束且牌返回隐藏区后，后续 Snapshot 删除其可见身份，Presenter 清理缓存。
- 日志不记录对手私有 CardId、牌库顺序或未公开候选。

## 8. 完整对局流程

### 8.1 房间与开局

新增 `UA Network Bootstrap` 场景，提供 Host、Join、IP、端口、连接状态和 Ready。两席固定为 0/1；双方提交 Eva Red 牌组摘要与版本 hash，Host 独立加载并验证项目内权威牌表。双方 Ready 后才进入开局。

Host 生成种子、洗牌和实体 ID；客户端不能提交洗牌结果。先后攻选择、重抽先后次序和隐藏信息均由领域状态机管理。

### 8.2 五阶段

- 开始阶段自动执行到需要玩家决定额外抽牌或可继续的稳定点。
- 移动阶段一次提交完整移动方案，以满足“选择完成后同时移动”和满线处理。
- 主阶段允许按任意顺序重复合法行动；UI 仅展示 Host 根据 Snapshot/合法动作摘要允许的操作。
- 攻击阶段每次攻击是可暂停流程：宣言 → When Attacking → 阻挡窗口 → When Blocking → BP/玩家伤害 → Trigger Check → 攻击结束。
- 结束阶段处理开始时能力、激活角色/场地、手牌上限 8、持续效果到期，再交给对手。

### 8.3 EffectSession

任何需要跨帧或等待玩家选择的效果都使用可序列化 EffectSession，不使用跨网络 callback。070、093C 的查看、选择、置于牌库顶/底、顺序决定，以及多生命 Trigger 排序均使用该机制。Host 在收到每次选择时重新验证 sessionId、发送者、候选、数量和顺序。

## 9. EVA Red 牌组覆盖

必须实现 14 个唯一 CardId，不允许以“无规则脚本则当白板牌”通过验收：

| CardId | 必须覆盖的能力 |
|---|---|
| `UA44BT/EVA-1-069C` | Activate: Main、休息自身、Once Per Turn、红色能源生成、主阶段结束退场 |
| `UA44BT/EVA-1-071R` | Nullify Impact |
| `UA44BT/EVA-1-074U` | 空场时手牌能源需求减免；Active Trigger |
| `UA44BT/EVA-1-075R` | 从 Outside 发动、弃 2/付 1 AP/休息登场；Color Trigger |
| `UA44BT/EVA-1-080SR★` | 指定名称 Raid、激活并移至前线；Raid Trigger |
| `UA44BT/EVA-1-084C` | When Played 抽 1 弃 1；Draw Trigger |
| `UA44BT/EVA-1-085R` | When Played 二选一；Draw Trigger |
| `UA44BT/EVA-1-093C` | When Played 查看顶 5、选择合资格 Unit-00/Unit-01、其余按序置底；Get Trigger |
| `UA44BT/EVA-1-094C` | 场上 Shinji 或 Unit-01 条件；Special Trigger 退场对手前线角色 |
| `UA44BT/EVA-1-100U` | 激活最多 2 张 AP；Final Trigger 在无生命时牌库顶补生命 |
| `UA44ST/EVA-1-102R` | When Played 查看顶 2、任意张按序置顶、其余 Outside；Active Trigger |
| `UA44ST/EVA-1-105SR` | Raid Rei；Raid Trigger；Double Block 相关交互 |
| `UAPR/EVA-1-070U` | When Played 查看顶 3、最多 1 张 Outside、其余按序置顶；Draw Trigger |
| `UAPR/EVA-1-079UR` | Raid Shinji；Raid Trigger；条件性 Impact (3) 与卡下暗置牌交互 |

Trigger 由“类别 + 该卡印刷效果”表示，尤其 Color、Special、Final 不硬编码成全游戏统一行为。

## 10. 错误、断线与恢复

命令拒绝返回稳定 reasonCode，例如 `WrongPlayer`、`WrongPhase`、`StaleRevision`、`DuplicateAction`、`InvalidZone`、`InsufficientAP`、`InsufficientEnergy`、`InvalidTarget`、`EffectSessionMismatch`。UI 显示中文提示；只有 Host 的拒绝结果可触发回滚/重同步。

LAN 首发断线策略：

- Client 短时断线：Host 暂停需要该玩家输入的流程并保留状态；同一席位在倒计时内重连后收到专属完整 Snapshot。
- Client 超时：比赛安全结束并显示连接原因；不擅自替玩家选择卡牌或目标。
- Host 断线：Client 显示“房主已断线，本局结束”并返回 Bootstrap；不实现 Host Migration。
- Snapshot 恢复时 Presenter 先按 instanceId 对账，再补建、移动或移除对象，动画不能阻塞权威状态应用。

## 11. Unity 场景与包

Build Settings 目标顺序：

```text
0  Assets/Scenes/Card Content Bootstrap.unity
1  Assets/Scenes/UA/UA Network Bootstrap.unity
2  Assets/Scenes/UA/UA Battle Zone.unity
3  Assets/Scenes/UA/UA Deck Builder Scene.unity
```

移除当前不存在的 `Assets/Scenes/SampleScene.unity` 引用。Card Content Bootstrap 完成卡图准备后加载 UA Network Bootstrap；后者持有唯一 NetworkManager、UnityTransport 和网络协调器。Battle Zone 保留现有视觉资产，并由 Presenter 驱动。

第一阶段通过 Unity 6000.3.9f1 Package Manager 选择兼容 Released 版本并锁定：

- `com.unity.netcode.gameobjects`
- `com.unity.transport`（若未由 NGO 依赖锁定）
- `com.unity.multiplayer.playmode`
- `com.unity.multiplayer.tools`

第二阶段才加入统一 `com.unity.services.multiplayer` 完成 Relay/Join Code。LAN 与 Relay 共用命令、规则和 Snapshot 协议。

## 12. 测试设计

### 12.1 EditMode 规则测试

纯 C# 测试固定随机种子，不加载 Scene。至少覆盖：

- 牌组合法/非法边界、开局、重抽顺序、AP 成长、先攻首回合抽牌。
- 五阶段合法动作矩阵、满线移动/登场、AP/能源/颜色费用。
- 攻击步骤、阻挡、BP 相等、Impact、Nullify Impact、Double Block、玩家多点伤害。
- 七类 EVA Red 生命 Trigger、Trigger 排序、Final 救回生命和延迟败北。
- Raid 堆叠、离场、卡下暗置牌、Once Per Turn、持续效果到期。
- 14 个 CardId 每个至少一个成功路径和一个非法/边界路径；复杂卡按官方 Q&A 增加回归样例。
- actionId 幂等、revision 过期、非法目标原子失败、Snapshot 脱敏。

### 12.2 PlayMode 与网络测试

- Presenter 根据 Snapshot 正确创建/回收卡牌并显示区域、朝向、生命、AP、阶段。
- Host 与 Client 双实例完成 Ready、开局、重抽、出牌、攻击、阻挡、Trigger 和终局。
- 注入重复命令、延迟、乱序展示和短暂断线，验证不重复扣费、不泄漏隐藏信息并能恢复。
- 自动扫描 Client DTO/日志，确保不存在对手隐藏 CardId 与牌库顺序。

### 12.3 人工演示验收

使用两台电脑或 Multiplayer Play Mode：Host 创建房间，Client 输入 LAN IP 加入；双方完整打一局，刻意展示一次 Raid、一次阻挡、一次 Impact/Nullify、一次生命 Trigger、一次复杂查看/排序效果和一个胜负条件。保留一份可重复的演示脚本与故障恢复步骤。

## 13. 实施里程碑与停止线

1. 建立测试程序集、Card Definition 适配与纯 C# 状态模型。
2. 完成官方基础规则和确定性开局/阶段状态机。
3. 完成战斗、伤害、Trigger、胜负与 EffectSession。
4. 完成 EVA Red 14 个 CardId 及 Q&A 回归测试。
5. 接入现有 Battle Zone Presenter，单进程由同一 MatchCore 完整打一局。
6. 加入 NGO/Transport、Bootstrap、双席位与脱敏同步。
7. 完成重同步、Client 短时重连、双实例验收与演示说明。
8. LAN 验收通过后，另行评估 Relay；Relay 失败不得影响 LAN 演示。

每个里程碑都以测试与可运行垂直切片为停止线。若发现现有卡表缺少某一张 Eva Red 的权威字段，先补权威数据与测试，不在 Presenter 中写临时特判。

## 14. 已接受的关键决策

- Host 权威，Client 只提交意图。
- NGO + Unity Transport，LAN 优先，Relay 后置。
- 纯 C# 规则核心先于 UI 和网络接入。
- 双方固定使用 Eva Red，完整支持其 14 个 CardId 与一局所需官方基础规则。
- 隐藏信息在 Host 发送前脱敏，而不是仅在 Client UI 遮挡。
- `actionId + expectedRevision` 保证幂等和过期检测。
- Client 支持短时重连 Snapshot；Host 断线结束比赛，不做 Host Migration。
