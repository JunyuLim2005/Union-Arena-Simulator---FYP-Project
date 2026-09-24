# Selection Panel 文案与按钮布局设计规格

## 目标

统一 Battle Scene 中所有 Selection panel 的英文文案和底部操作按钮布局，并永久隐藏旧 Battle UI 事件日志。修改不得改变 Selection panel 或其他 Battle UI 的既有位置。

## Trigger Selection Panel

当 Life Trigger 触发卡牌选择时，Selection panel 标题固定显示：

```text
Trigger Effect
```

不再根据内部 `StepId = "legacy"` 显示 `Legacy`。该修改只影响玩家可见标题，不改变 Life Trigger 的权威状态、候选卡牌、提交命令或联网流程。

## Selection Panel 英文化规则

所有 Selection panel 的提示词必须为英文，并使用 sentence case：首个单词的第一个字母大写，其余大小写服从英文专有名词和既有规则。

所有文本内容精确等于以下字符串的确认按钮：

```text
Confirm selection
```

统一改为：

```text
Confirm
```

具有明确操作语义的下列按钮文案保持不变：

```text
Discard
Confirm order
Confirm bottom order
```

不得通过包含匹配或模糊替换改写这些保留文案。

Big image section 中卡牌 Effect 正文是唯一允许保留日文的 Selection panel 文本；标题、提示词、按钮和其他玩家可见文案必须使用英文。

## 操作按钮布局

Selection panel Footer 继续使用现有 `HorizontalLayoutGroup`，并保留当前 `spacing = 12`。不得移动 Footer、Confirm 或 Cancel 的锚点和位置。

Confirm 与 Cancel 按钮按各自 Label 的首选宽度自动调整：

```text
按钮宽度 = max(160, Label 首选宽度 + 水平内边距)
```

两个按钮使用相同的水平内边距规则，因此按钮之间的视觉留白保持一致。短文案按钮不小于当前 160 像素基准；较长的保留文案可以扩宽按钮。

所有操作按钮 Label 必须禁用自动换行，确保 `Confirm order` 和 `Confirm bottom order` 始终显示为单行，不出现类似以下断行：

```text
Confirm
selection
```

## Battle UI 事件日志

Battle UI 底部旧事件日志永久隐藏，不再向玩家显示以下格式或类似内容：

```text
1:0
1:1
2:0
```

Presenter 仍接收事件并维持既有 revision、事件索引和去重状态，避免影响联网同步和重复事件保护。只清空并隐藏玩家可见的 `eventLogText`；不得删除内部事件处理或改变权威游戏逻辑。

## 实现边界

预计只修改负责文案生成、Selection panel 操作按钮布局和事件日志呈现的现有代码及测试：

- `UAEffectSessionPresenter`：Life Trigger 标题与确认按钮 fallback 文案；
- `UAActionExecutor`：精确的 `Confirm selection` 生产文案；
- `UACardSelectionModalUI`：按钮单行显示和最小自适应宽度；
- `UABattlePresenter`：保留事件接收与去重，但永久隐藏可见日志；
- 相关 EditMode 与 PlayMode 测试。

不新增 Selection panel、不重构联网协议、不改变 Battle Scene UI 坐标，也不修改 `Discard`、排序确认或底部排序确认的行为。

## 验收与测试

自动化验证必须覆盖：

1. Life Trigger Selection panel 标题为 `Trigger Effect`；
2. 所有精确的 `Confirm selection` 已替换为 `Confirm`；
3. `Discard`、`Confirm order`、`Confirm bottom order` 保持不变；
4. Confirm 与 Cancel Label 均不换行，按钮宽度不小于 160，并能容纳完整单行文案；
5. Footer spacing 仍为 12，Selection panel 的位置和锚点不变；
6. `eventLogText` 始终为空且不可见，但重复或旧事件仍按原规则去重；
7. 所有 Selection panel 提示词通过英文 UI 审计，Big image Effect 正文的日文例外继续生效。
