# Tutorial 分步说明同步设计

## 背景

当前 Tutorial 以 8 个 Lesson 组织教学，但每个 Lesson 只配置一段固定正文。同一 Lesson 内实际可能依次要求玩家切换阶段、打出卡牌、选择攻击目标或结束回合。高亮目标与允许操作会随子步骤改变，正文却保持不变，因此出现“解释内容与实际演示不一致”。

此外，`UATutorialOverlayUI` 会在输入锁定或演出尚未结束时，把正文统一替换为 `Opponent is taking a turn…`。这会错误覆盖 Draw Trigger 自动结算、攻击演出与最终战斗结算等并非“对手回合”的状态。

## 目标

- 保留现有 8 个 Lesson、标题、进度与固定牌序。
- 每个可操作子步骤显示与当前唯一合法操作一致的英文指令。
- 自动演示显示正在发生的真实动作，不再统一描述为对手回合。
- 高亮目标、指令文字和命令门控由同一个 Tutorial 状态决定。
- 不改变普通 LAN、Online Battle 或 MatchCore 的通用规则。

## 方案

采用“Lesson 标题固定、正文按子步骤动态生成”的方案。

`UATutorialDirector` 继续作为 Tutorial 状态的唯一权威来源，并根据 `CurrentStep`、当前 Phase、攻击步骤和待处理选择生成正文。`UATutorialOverlayUI` 负责显示 Director 提供的正文，仅保留暂停状态的本地覆盖，不再因为输入锁定就假定是对手回合。

### 分步文案

正式第 1 课前增加五步 `Read a Card` 介绍，进度显示 `Card basics 1 / 5` 至 `Card basics 5 / 5`。使用真实 EVA-1-084C 卡图，依次框出所需 Energy、AP、卡名、常规效果和 Trigger。每步由玩家点击 Continue 推进，对局状态保持开局快照。

1. Win the Battle
   - 首次介绍同时框出己方 Front Line 与 Energy Line，两个区域各自使用独立金框。
   - 后续每次 Continue 显示当前高亮区域的说明。
2. Turn Phases
   - 保留阶段顺序说明。
3. AP and Energy
   - Movement Phase：提示进入 Main Phase。
   - Main Phase：提示把高亮卡放到 Energy Line，并解释 AP 与 Energy。
   - 卡牌打出后：提示进入 End Phase 结束回合。
4. Opponent Turn
   - 显示对手正在完成其回合。
5. Movement
   - 自动处理额外抽牌时说明 Tutorial 正在跳过该可选抽牌。
   - 随后提示把高亮 Energy Line 角色移动到 Front Line。
6. Main and Attack
   - Movement Phase：提示进入 Main Phase。
   - Main Phase：提示打出高亮 Energy Line 角色。
   - 打出后：提示进入 Attack Phase。
   - Attack Phase：提示选择高亮 Active Front Line 角色并执行 Attack。
   - Life 选择明确指定面板中最左边第一张，用独立小金框标记该候选，随后点击 Confirm。说明固定候选用于教学演示，正常对战允许攻击方选择任意对手 Life。
   - 攻击结算后：提示进入 End Phase。
7. Trigger
   - 对手准备攻击时说明正在准备直接攻击。
   - Block 确认时提示选择 No Block。
   - 玩家在 Choose a life card 面板看清公开的葛城美里（Misato Katsuragi，UA44BT/EVA-1-084C），选择该牌并点击 Confirm。
   - 效果面板保留同一张来源卡图、卡名、卡号与 `[Draw] Draw 1 card.`，玩家选择 Activate trigger 并点击 Confirm 发动。
   - 抽牌演出区分来源卡 084 与抽到的结果卡 074。
   - 结算完成后保留来源与结果展示，玩家点击 Continue 后进入第 8 课。
8. Block and BP
   - 对手准备第二次攻击时说明正在准备攻击。
   - Block 确认时提示选择 Yes。
   - 选择 Blocker 时提示选择高亮角色。
   - 战斗结算时说明攻击方 BP 大于等于 Blocker，因此 Blocker 退场。

最终英文句子应保持简短、使用现有 UI 术语，并与按钮文字一致。

## 状态与显示规则

- `UATutorialViewState.Body` 始终描述当前状态或当前唯一合法操作。
- `InputBlocked` 只控制交互，不决定正文内容。
- `presentationReady == false` 且 Director 已进入下一项玩家操作时，显示中性的 `Resolving the current action…`，直到演出结束才显示下一项指令。
- 自动系统步骤仍显示 Director 提供的具体说明；最终 Summary 尚未就绪时显示 `Resolving the final battle result…`。
- Summary 仍须等待最终演出完成后才显示，避免提前覆盖 Block／retirement 说明。
- `TargetKind` 与当前正文指令必须指向同一操作对象；没有可高亮按钮时，正文必须明确写出按钮选择。
- 同时介绍 Front Line 与 Energy Line 时，遮罩为两条线分别留孔。卡牌结构与 Life 选牌使用大区域展示及内部目标小金框，保留 Continue、Confirm、Minimize 和 Expand 的正常交互。
- Energy Line 区域线框和教程文本中的对应术语统一使用绿色 `#58D68D`，Front Line 统一使用红色 `#FF7373`。配色应用于正文、Hint、Feedback 和复习文案中的术语，并保留原词的大小写。其他目标沿用原有金色高亮。
- 主菜单按钮采用用户指定的 `LAN Battle` 和 `Online Battle` 原名。英文大小写审计对这两个标签使用限定场景、层级与原文的例外，并验证原名及例外范围。

### 2026-11-05 调整 7.6 的玩家参与流程

- 7.6.1 展示公开生命卡 084 的正面卡图、英文名、完整卡号和 Draw Trigger 文本。玩家选择该候选并点击 Confirm，提交当前会话的 `ChooseCardsCommand`。
- 7.6.2 在效果面板持续展示来源卡，玩家阅读 Activate trigger 选项并点击 Confirm，提交 `ChooseOptionCommand`。场景按钮文案为 Confirm，其代码字段为 `okButton`。
- 上述两步开放对应玩家面板操作。教学 Host 的 `LocalAutomation` 应将这两个会话交还给玩家，Director 按当前会话 ID、拥有者和候选 token 校验命令。
- 本课引导发动 Draw Trigger，教学面板限制 Cancel 并显示当前学习目标。普通对战的可选发动流程继续由规则与现有面板处理。
- 7.6.3 在玩家确认后播放抽牌与 Trigger 收尾演出，来源 084 进入 Sideline，抽到的 074 进入手牌。展示缓存仅保存已经公开的来源信息，跨越会话切换持续显示至本段结束。
- 7.6.4 在规则结算和演出都完成后展示来源卡与结果卡。玩家点击 Continue 后进入 `OpponentBlockAttack`，对手第二次攻击在这一确认后开始。
- 选择候选、确认候选、确认发动、效果结算与 Continue 分别验证。点击尚未被规则接受或演出未结束时保持当前步骤。

## 测试

- EditMode：为 Director 增加分步正文测试，覆盖阶段切换、打出能源、攻击目标、No Block、Yes Block、Blocker 与玩家 Trigger 选择及发动。
- PlayMode：扩充真实 Tutorial 全流程测试，在每次实际点击或拖放前断言面板正文与下一动作一致。
- Overlay 测试：确认输入锁定不会再把所有正文替换为 `Opponent is taking a turn…`。
- Trigger 测试验证等待玩家时 Host 保持当前会话，面板显示来源 084 与效果文本，候选 Confirm 和发动 Confirm 各提交一次有效命令，抽牌结果展示 074，玩家 Continue 前保持本课。
- 回归：运行 Networking PlayMode 全程序集，并保留现有 Builder 稳定性验证。

## 非目标

- 不增加 Lesson 数量。
- 不改变固定手牌、牌库顺序或对手 AI 的既定动作。
- 不重新设计 Coach Panel 布局。
- 不修改普通对战的命令验证、攻击或 Trigger 规则。
