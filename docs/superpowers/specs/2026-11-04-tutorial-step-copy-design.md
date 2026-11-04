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

1. Win the Battle
   - 保留现有场地区域介绍；每次 Continue 显示当前高亮区域的说明。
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
   - Life 选择：提示选择一个对手 Life 并确认。
   - 攻击结算后：提示进入 End Phase。
7. Trigger
   - 对手准备攻击时说明正在准备直接攻击。
   - Block 确认时提示选择 No Block。
   - Trigger 结算时说明 Draw Trigger 正在自动发动。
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

## 测试

- EditMode：为 Director 增加分步正文测试，覆盖阶段切换、打出能源、攻击目标、No Block、Yes Block、Blocker 与 Trigger 自动结算。
- PlayMode：扩充真实 Tutorial 全流程测试，在每次实际点击或拖放前断言面板正文与下一动作一致。
- Overlay 测试：确认输入锁定不会再把所有正文替换为 `Opponent is taking a turn…`。
- 回归：运行 Networking PlayMode 全程序集，并保留现有 Builder 稳定性验证。

## 非目标

- 不增加 Lesson 数量。
- 不改变固定手牌、牌库顺序或对手 AI 的既定动作。
- 不重新设计 Coach Panel 布局。
- 不修改普通对战的命令验证、攻击或 Trigger 规则。
