# UNION ARENA 五分钟新手教学设计

- 日期：2026-10-29
- 状态：设计已确认，等待书面规格审核
- 分支：`codex/public-network`
- 玩家可见语言：英文
- 设计企划与开发文档：中文

## 1. 目标

在 Main Menu 提供一个由玩家主动进入的离线 Tutorial，让第一次接触 UNION ARENA 的玩家在约五分钟内完成一场固定脚本教学，并大致理解：

- 胜利目标与主要场区；
- 官方回合阶段顺序；
- AP 与能源的区别；
- 角色登场、Movement 与 Attack；
- 一次简单 Draw Trigger；
- Block、BP 比较与退场结果。

教学使用现有真实 EVA 红色卡牌、真实 `MatchCore` 状态和合法 `MatchCommand`。教学层只约束操作、解释结果和驱动固定对手，不复制或伪造战斗规则。

## 2. 非目标

第一版不教授或实现以下内容：

- Mulligan、Extra Draw 的玩家选择；
- Raid、Impact、Damage 2、Step、Double Block；
- 多张 Life 的 Trigger 排序、Final、Raid Trigger；
- 满线替换、手牌上限与复杂卡牌效果；
- 通用电脑 AI、难度选择或可重复自由练习；
- 中途存档、跨设备进度或完成奖励；
- LAN、Online Lobby、Relay 或其他网络功能。

Tutorial 不负责让玩家掌握完整裁定。它只建立足以开始普通对局的基础心智模型。

## 3. 规则与术语基线

教学规则以日本／亚洲版官方规则和项目现有 EVA 卡牌为基线。阶段按官方顺序说明为：

`Start → Movement → Main → Attack → End`

项目当前 UI 中每回合的 `Draw` 包含官方 Start Phase 的准备、正常抽牌和 Extra Draw 决定；项目的 `Start` 只用于开局重抽。Tutorial 文案必须解释这个映射，不能把项目内部名称误称为额外的官方阶段。

基础规则口径：

- 能源是持续的登场门槛，不会因为登场而被消耗；AP 才会支付。
- 只有 Energy Line 中的卡产生能源，移动到 Front Line 后不再计算该能源。
- Active 的 Front Line 角色才能 Attack 或 Block；执行动作后会 Rest。
- 攻击方 BP 大于或等于防守方 BP 时，防守角色退场；BP 相等也是攻击方获胜。
- 攻击方 BP 较低时，双方不会仅因这次战斗而退场。
- 直接伤害时由攻击方指定 Life，受伤方处理公开后的 Trigger。

## 4. 玩家流程

```text
UA Main Menu
  → Tutorial
  → UA Tutorial Bootstrap
  → UA Battle Zone（离线 Tutorial 模式）
  → 自动双方 Keep／自动处理非教学决定
  → 玩家第一回合：场区、阶段、AP、能源、登场
  → 固定系统第一回合
  → 玩家第二回合：Movement、登场、Attack
  → 固定系统第二回合：直接攻击、Draw Trigger、Block
  → Tutorial Summary
```

Main Menu 新增唯一的 `Tutorial` 按钮。Tutorial 是主动入口，不在首次启动或进入 Play 时强制显示。

进入后直接使用现有 `UA Battle Zone`。不复制第二套战斗 UI，也不通过真实网络建立房间。退出返回 `UA Main Menu`。

## 5. 教学步骤

### Step 1：目标与桌面

教练卡说明把对方 Life 降至零是主要胜利方式，并依次聚光：

- `Front Line`
- `Energy Line`
- `Life`
- `Hand`
- `AP`

玩家只需点击 `Continue`。本步不提交战斗命令。

### Step 2：阶段顺序

聚光阶段栏并显示：

`Start → Movement → Main → Attack → End`

补充说明当前游戏把每回合 Start 的自动处理显示为 `Draw`。开局 Mulligan 与 Extra Draw 由 Tutorial 自动完成，不要求玩家学习。

### Step 3：AP 与第一张能源

玩家第一回合只有 1 AP。进入 Main 后，聚光手牌中的 `UA44BT/EVA-1-069C 綾波 レイ` 与 Energy Line，要求玩家把它登场到 Energy Line。

权威状态确认后显示：

- AP 从 1 变为 0；
- Energy Line 产生 1 点红色能源；
- 卡以 Rest 状态登场；
- 能源是门槛，不是支付后消失的资源。

玩家推进至 End。系统行动时锁定输入。

### Step 4：固定系统第一回合

系统以合法命令依序：

1. 自动拒绝 Extra Draw；
2. 将 `UA44BT/EVA-1-074U 碇 シンジ` 登场到 Front Line；
3. 将 `UA44BT/EVA-1-069C 綾波 レイ` 登场到 Energy Line；
4. 结束回合。

系统的卡牌动画与 AP／能源变化正常播放，但不展开 `EVA-1-074U` 的空场能源减免例外，避免偏离基础课程。

### Step 5：Movement

玩家第二回合开始时，现有角色自动 Active。Tutorial 自动拒绝 Extra Draw，然后聚光 Energy Line 的 `EVA-1-069C` 与 Front Line，要求玩家在 Movement 将它移动到 Front Line。

移动后的说明明确指出：该角色已经不再为 Energy Line 产生能源。

### Step 6：Main 与 Attack

进入 Main 后，玩家把第二张 `EVA-1-069C` 登场到 Energy Line。只要求花费 1 AP；允许在仍有 1 AP 时主动结束 Main，让玩家知道不必用完所有 AP。

进入 Attack 后，玩家以已移动且 Active 的 `EVA-1-069C` 攻击：

1. 攻击者变为 Rest；
2. 系统选择不 Block；
3. 玩家作为攻击方按聚光提示指定对手预设的无 Trigger Life；
4. 该 Life 进入正确区域并完成这次攻击。

### Step 7：Draw Trigger

固定系统第二回合先将自己的 Energy Line `EVA-1-069C` 移到 Front Line，并用它直接攻击玩家。玩家按提示选择 `No Block`。

系统作为攻击方指定玩家预设的 `UA44BT/EVA-1-084C 葛城 ミサト` Life。公开后，Tutorial 自动选择发动其真实 Draw Trigger，玩家牌组顶卡进入手牌。教练卡说明：

`A Trigger can give you an effect when a Life card is revealed.`

第一版明确告诉玩家这次由 Tutorial 自动选择发动 Trigger；不把所有 Trigger 误教成强制发动，也不引入多选目标或 Trigger 顺序。

### Step 8：Block、BP 与总结

系统再以 `UA44BT/EVA-1-074U 碇 シンジ`（BP 2000）攻击。玩家必须以自己的 `EVA-1-069C 綾波 レイ`（BP 1000）Block。

真实战斗结算后，BP 1000 的防守角色退场。教练卡说明攻击方 BP 大于或等于防守方时获胜，并特别注明同 BP 也是攻击方胜。

教学在这次攻击完整结束且权威状态稳定后显示 Summary，不继续至整场胜负。

Summary 显示已学会的八项内容，并提供：

- `Play Again`
- `Return to Main Menu`

## 6. 真实 EVA 固定牌组与牌序

### 6.1 牌组原则

双方使用现有 `Assets/Decks/UA/Eva Red.json` 的同一套 50 张真实牌组与相同卡号数量，不建立 Tutorial 专用假卡，也不放宽 `DeckValidator`。

固定教学设置不依赖随机 seed 推算洗牌结果。Bootstrap 应提供明确的 ordered setup seam：

1. 先加载并验证完整 50 张牌组；
2. 依据 Tutorial setup specification 安排起手、Life 和牌组顶顺序；
3. 未被指定的剩余实例按原始 `Eva Red.json` 顺序稳定追加；
4. 对局开始后只允许规则引擎通过命令改变状态。

这样即使随机算法或牌组资源的内部实例编号改变，教学关键牌序仍有可读、可测试的契约。Restart 使用同一 setup specification，必须完全复现。

### 6.2 玩家关键牌序

| 区域／时点 | 固定卡牌 | 用途 |
|---|---|---|
| 起手 | `EVA-1-069C` ×2 | 第一回合能源、第二回合补能源 |
| 起手 | `EVA-1-071R` | 显示较高能源门槛，但本课不要求使用 |
| 起手 | `EVA-1-074U` | 保留真实牌组构成，不触发效果 |
| 起手 | `EVA-1-080SR★` | 保留真实牌组构成，不教授 Raid |
| 起手 | `EVA-1-094C` | 保留真实牌组构成，不使用 |
| 起手 | `EVA-1-100U` | 保留真实牌组构成，不使用 |
| Life 目标 | `EVA-1-084C` | 系统第一次攻击时演示 Draw Trigger |
| 第二回合正常抽牌 | `EVA-1-085R` | 固定 Draw 结果，不使用其登场效果 |
| Draw Trigger 抽牌 | `EVA-1-074U` | 证明 Trigger 确实从牌组抽牌 |

其余六张 Life 固定为 `EVA-1-075R`、`EVA-1-071R`、`EVA-1-080SR★`、`EVA-1-094C`、`EVA-1-105SR`、`EVA-1-070U`，并按此顺序放置。本课不会指定或公开它们。

### 6.3 系统关键牌序

| 区域／时点 | 固定卡牌 | 用途 |
|---|---|---|
| 起手 | `EVA-1-074U` | 第一回合 Front Line；第二回合 BP 2000 攻击者 |
| 起手 | `EVA-1-069C` | 第一回合 Energy Line；第二回合移动并直接攻击 |
| 起手其余五张 | `EVA-1-071R`、`EVA-1-080SR★`、`EVA-1-094C`、`EVA-1-100U`、`EVA-1-105SR` | 保持真实牌组，不使用复杂效果 |
| 被玩家指定的 Life | `EVA-1-069C` | 无 Trigger，保持首次攻击简单 |
| 第一回合正常抽牌 | `EVA-1-084C` | 固定但不使用 |
| 第二回合正常抽牌 | `EVA-1-085R` | 固定但不使用 |

系统其余六张 Life 固定为 `EVA-1-075R`、`EVA-1-071R`、`EVA-1-080SR★`、`EVA-1-094C`、`EVA-1-105SR`、`EVA-1-070U`，并按此顺序放置。未列出的牌依原牌组顺序稳定追加。

### 6.4 固定行动合法性

- 玩家 0 第一回合 AP 为 1，只登场一张 `EVA-1-069C`。
- 玩家 1 第一回合 AP 为 2；先在空场使用 `EVA-1-074U` 的真实减免合法登场，再登场 `EVA-1-069C`。
- 玩家 0 第二回合 AP 为 2；Movement 不消耗 AP，Main 只花 1 AP 补能源。
- 正常登场的角色为 Rest；只有经历下一次回合开始并 Active 后才参与此脚本的 Attack 或 Block。
- 所有攻击、Block、Life 指定与 Trigger 均由真实规则引擎结算。

## 7. 架构与职责

### `UATutorialBootstrap`

职责：

- 加载并验证真实 EVA 牌组和卡牌目录；
- 建立 ordered setup；
- 创建离线权威 Match；
- 自动完成双方 Keep 和不在课程范围内的固定决定；
- 建立 Tutorial runtime 后进入 `UA Battle Zone`。

它不处理教学文案，也不直接操纵战斗 UI。

### `UATutorialMatchHost`

复用 `UAInMemoryMatchHost` 的单进程权威命令接缝，但不复用其 synthetic smoke deck 或 `RunAutomatedSmoke()`。Tutorial Host 将玩家和系统命令统一封装成 `MatchCommandEnvelope`，交给现有 `MatchCommandProcessor`，并发布真实 `PlayerSnapshot` 与 `MatchEvent`。

Host 是唯一可提交系统脚本命令的组件。Director 不直接写 `MatchState`。

### `UATutorialDirector`

职责：

- 持有明确的 Tutorial step 状态机；
- 根据当前 step 给出允许的命令类型、目标 instance 与区域；
- 监听已接受命令之后的权威 Snapshot；
- 只有 Snapshot 满足完成条件时才推进；
- 安排固定系统行动、Hint 计时、暂停、重启和结束。

Director 只描述课程预期，不重新判断 AP、能源、攻击或 Trigger 的规则合法性。合法性始终由 MatchCore 决定。

### `UATutorialOpponent`

职责：

- 在 Director 指定的系统 step 中提交下一条固定、合法命令；
- 每次只提交一条命令，等待新的权威 Snapshot 后再继续；
- 动画或选择会话未结束时不抢跑；
- 不搜索最佳行动，不承担通用 AI 职责。

### `UATutorialOverlayUI`

职责：

- 显示聚光遮罩、教练卡、步骤计数与 Hint；
- 将目标 UI 或场上卡牌的屏幕 Rect 传给聚光层；
- 在系统行动时显示 `Opponent is taking a turn…` 并阻塞输入；
- 显示 Pause、恢复错误和 Summary。

Overlay 不查询或修改 MatchState，不自行决定某个动作是否合法。

## 8. UI 与英文文案

### 8.1 视觉形式

采用已确认的方案 A：聚光目标＋浮动教练卡。

- 全屏半透明深色遮罩压暗非目标区域。
- 当前目标用清晰挖空、高亮描边和轻微脉冲强调。
- 教练卡靠近目标但不得遮挡卡牌、阶段按钮或选择面板。
- 小窗口时教练卡固定到画面下方安全区，聚光仍追踪目标。
- 系统行动期间使用同一教练卡，不新增第二套阻塞 Popup。

### 8.2 基本文案

玩家可见文案全部为英文。主要状态包括：

- `Tutorial 3 / 8`
- `Play this card to your Energy Line.`
- `Move this character to the Front Line.`
- `Attack with the highlighted character.`
- `Choose No Block to see a Trigger.`
- `Block with the highlighted character.`
- `Follow the highlighted step.`
- `Need a hint? Look for the highlighted card.`
- `Opponent is taking a turn…`
- `Tutorial Complete`

以上关键句子作为验收文案。实现可以补充与当前步骤相关的英文说明，但不得改变规则含义、替换这些关键提示或混入中文玩家文案。

### 8.3 Hint

玩家约 6 秒没有产生有效操作时显示 Hint。Hint 只把目标说得更明确，不自动点击、不自动提交命令，也不跳过步骤。有效操作、步骤切换、暂停和系统行动都会重置计时器。

## 9. 输入约束与状态推进

每个 step 都定义一个允许操作集合。输入进入 `UAInputCommandAdapter` 前，Director 的 tutorial gate 只做课程约束：

- 允许的命令正常提交给权威 Host；
- 非目标点击不提交命令，显示 `Follow the highlighted step.`；
- 阶段按钮、手牌、场上卡牌和选择面板中与本步无关的操作暂时不可用；
- Hover、查看大图和不改变状态的阅读操作可保留；
- 系统行动、战斗动画、Draw 动画和待发布 Snapshot 期间完全锁定玩家输入。

完成条件必须使用权威状态，例如：指定实例已经位于 Energy Line、AP 已减少、攻击者已 Rest、Trigger Check 已结束。不能以按钮 `onClick`、拖放结束或动画播放完毕作为步骤成功依据。

## 10. 错误与中断恢复

### 玩家错误

- 点击非目标：不执行，只显示短提示。
- 权威命令被拒绝：保持当前 step，刷新当前 Snapshot，并允许重新提交。
- 同一步连续拒绝三次：显示恢复窗口，提供 `Retry Step`、`Restart Tutorial`、`Exit to Main Menu`。
- `Retry Step` 重新绑定当前权威 Snapshot、目标和提示；它不伪造回滚，也不直接改 MatchState。

### 系统脚本错误

系统每条命令都必须等待接受结果。若命令被拒绝或 Snapshot 不符合脚本不变量，停止自动行动并显示：

`Tutorial cannot continue.`

此时只允许 `Restart Tutorial` 或 `Exit to Main Menu`，并记录 step id、revision、command type 与 reject reason，避免在部分执行状态下重复提交系统命令。

### 暂停与生命周期

`Esc` 打开：

- `Resume`
- `Restart Tutorial`
- `Exit to Main Menu`

Restart 重新建立整个离线 Match，不尝试逆转当前状态。Tutorial 不保存中途进度；退出、重新进入或 Restart 均从相同固定开局开始。

失去窗口焦点不会自动推进。恢复焦点后从当前权威 step 继续。

## 11. 场景与现有系统整合

- `UAMainMenuUI` 增加 Tutorial scene 常量、按钮引用与导航动作。
- `UAMainMenuSceneBuilder` 生成并绑定唯一 `Tutorial` 按钮；重复构建保持幂等。
- Build Settings 加入 `UA Tutorial Bootstrap`，同时保留现有 Main Menu、LAN、Online、Deck Builder、Settings 和 Battle scene 顺序契约。
- `UA Battle Zone` 增加可选 Tutorial runtime 绑定；普通 LAN、Online 和既有 in-memory smoke 路径没有该 runtime 时保持原行为。
- Tutorial Summary 与 Pause Exit 都返回 `UA Main Menu`，不得经过 Network Bootstrap 或 Online Lobby。

## 12. 测试策略

### EditMode／领域测试

1. ordered setup 使用完整合法的 50 张 `Eva Red` 多重集合。
2. 双方起手、Life、关键牌组顶顺序与规格完全一致。
3. Restart 重建出的定义 id、zone 顺序与关键实例角色一致。
4. 每个 Tutorial step 的允许命令、目标与 Snapshot 完成条件均有覆盖。
5. 错误点击不产生 MatchCommand；被拒绝命令不推进 step。
6. `UATutorialOpponent` 的每条命令在预期 Snapshot 上被 MatchCore 接受。
7. Draw Trigger、BP 2000 对 BP 1000 Block 与退场结果使用真实规则验证。
8. 非 Tutorial Match 不启用 gate 或 fixed opponent。

### PlayMode 流程测试

1. Main Menu 只有一个 `Tutorial` 入口，点击后进入 Bootstrap。
2. 从 Bootstrap 到 Battle Zone 后使用真实 EVA 卡图和既有战斗 UI。
3. 自动 Keep／Extra Draw 不向玩家弹出课程外决定窗口。
4. 完整执行八步直到 Summary，期间所有关键命令被接受。
5. 非目标点击显示反馈且状态不变；6 秒 Hint 可出现并正确重置。
6. 系统行动与动画期间输入被阻塞。
7. `Esc` 的 Resume、Restart、Exit 均符合生命周期设计。
8. 模拟玩家命令拒绝与系统命令拒绝，验证两类恢复 UI。

### Editor Builder／Verifier

- Main Menu 的 Tutorial 按钮、引用、英文文案和导航唯一且完整。
- Tutorial Bootstrap scene 与 Battle Zone 依赖完整。
- Overlay、聚光、教练卡、Pause、Summary 只有一套有效 hierarchy。
- Scene Builder 连续执行两次不产生重复对象或序列化漂移。

### 视觉与回归

- 检查 `1920×1080`、`1600×900` 与较小窗口模式；目标不得被教练卡遮挡。
- 运行现有 MatchCore EditMode、Networking PlayMode、Editor scene builder／verifier 与相关 Card Content 回归。
- 已知基线失败应独立记录，不得将其误归因于 Tutorial；本功能不得新增失败。

## 13. 验收标准

- 玩家可从 Main Menu 主动进入并在约五分钟内完成 Tutorial。
- 全流程离线运行，不创建 LAN／Online 房间。
- 双方使用真实、合法的 50 张 EVA 红色牌组。
- 起手、Life、后续抽牌、系统行动和 Restart 结果完全固定。
- 所有战局变化来自真实 MatchCommand 和 MatchCore 权威结算。
- 玩家能完成登场、Movement、Attack、No Block、Draw Trigger 观察与 Block。
- Tutorial 清楚解释阶段、AP、能源、Front／Energy Line、Trigger 与 BP。
- 错误点击不污染战局；系统失败不会继续执行错误脚本。
- 所有新增玩家可见 UI 为英文，设计与测试报告保持中文。
- LAN、Online Lobby、Relay、普通 Battle UI 与既有场景导航不回归。
