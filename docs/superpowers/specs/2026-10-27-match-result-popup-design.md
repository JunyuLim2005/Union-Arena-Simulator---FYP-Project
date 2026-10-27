# Match Result Popup 设计规格

**日期：** 2026-10-27

**目标分支：** `codex/public-network`

## 目标

在 `UA Battle Zone` 的权威比赛 Snapshot 进入终局后，显示一个英文、Bootstrap 风格的阻塞式结果 Modal，让玩家明确知道自己胜利或失败，并能：

- 返回本次对局来源的大厅。
- 最小化结果 Modal，以只读方式查看最终战场。
- 从折叠状态栏重新展开结果 Modal。

本功能不建立新的 Unity Scene；Popup 属于 `UA Battle Zone` 的 Presentation 层。

## 已确认的产品决定

- 采用预览图 A：中央白色 Bootstrap card、深色半透明遮罩、清楚的状态色与双按钮布局。
- 正常规则终局只有 `VICTORY` 与 `DEFEAT`，不显示当前规则不会产生的 `DRAW`。
- 保留 `View Battlefield`。
- `View Battlefield` 复用现有 `UACollapsiblePanel` 的 collapse／expand 生命周期。
- 最小化后只允许查看战场，不恢复出牌、选择、确认或效果操作。
- Online 对局返回 `UA Online Lobby`；LAN 对局返回 `UA Network Bootstrap`。
- 所有玩家可见文案使用英文。

## 范围

### 包含

- 正常规则终局的 Victory／Defeat Modal。
- 终局动画完成后才显示 Modal。
- 全屏遮罩与输入阻塞。
- `Return to Lobby` 的 Online／LAN 清理与场景路由。
- `View Battlefield` 的 minimize／expand 行为。
- Battle Scene Builder、Verifier、英文 UI audit 与自动测试。

### 不包含

- 平局规则或 `DRAW` UI。
- rematch、观战、结算统计、排名、奖励或经验值。
- 独立 Result Scene。
- 主机迁移。
- 把断线、重连失败或无效 Snapshot 包装成 Victory／Defeat；这些情况继续使用既有安全结束与错误流程。
- 新图片、第三方套件、Localization framework 或额外字体依赖。

## 视觉与文案

### 展开状态

- 根节点覆盖整个 1920×1080 reference canvas，并保持在 Battle UI 最上层。
- 遮罩使用约 55%–65% 不透明黑色，开启 raycast blocking。
- 中央 card 约 620×390，白色或极浅灰背景、轻微圆角观感、细边框与克制阴影。
- card 顶部使用 6–8 px 状态色：Victory 为 success green，Defeat 为 danger red。
- 标题使用大号粗体全大写。
- 不提供右上角关闭按钮，也不响应 Escape 绕过结果流程。

Victory 文案：

```text
VICTORY
You won the match.
```

Defeat 文案：

```text
DEFEAT
Your opponent won the match.
```

底部按钮：

- Primary：`Return to Lobby`
- Secondary outline：`View Battlefield`

不显示未经权威状态证明的结束原因，例如固定写死 `Opponent's life reached 0`。如果未来 Snapshot 提供结构化原因，再另行加入。

### 折叠状态

`View Battlefield` 是此 Modal 的 collapse action，不是销毁或结束 Popup。折叠后：

- Modal card 与遮罩淡出。
- 顶部显示现有样式的 `Collapsed Status Bar`。
- Victory 状态文字为 `Match result · Victory`。
- Defeat 状态文字为 `Match result · Defeat`。
- 状态栏提供既有 `Expand` 按钮。
- 战场、卡牌详情与公开区域可以查看，但所有会产生 Command 的入口保持禁用。

为保持预览图的 footer 布局，`UACollapsiblePanel` 应以向后兼容方式支持 authored collapse button：当 `Collapse Button` 已由 Builder 建立时，组件复用其 caption、位置与尺寸，不再强制改成右上角 `Minimize`；动态创建的旧调用方继续得到当前默认 `Minimize` 按钮。

## 架构

### `UAMatchResultDialog`

新增独立 Presentation component，拥有并控制：

- 根节点与遮罩。
- Modal card。
- 状态 accent、标题与说明文字。
- `Return to Lobby` 与 `View Battlefield` 按钮。
- `UACollapsiblePanel`。

公开面保持小而明确：

```text
Show(matchId, result, Func<Task> returnAction)
HideForLifecycle()
IsShowing
CollapsiblePanel
```

`result` 只表达相对本地玩家的 `Victory` 或 `Defeat`。Dialog 不读取网络单例、不判断座位、不执行场景切换；这些决定由拥有权威上下文的调用方注入。

同一个 `matchId + outcome` 重复到达时必须幂等，不重绑按钮、不重启动已最小化的操作，也不重置玩家选择的折叠状态。

### `UABattlePresenter`

Presenter 继续接收 `PlayerSnapshot`，并负责：

1. 识别 `Outcome != InProgress`。
2. 依据 `WinnerPlayer` 与 `localPlayerSeat` 映射 Victory／Defeat。
3. 立即进入 terminal interaction lock。
4. 等本次 Snapshot 关联的攻击、伤害、Trigger、退场、抽牌与回牌动画全部完成。
5. 调用 `UAMatchResultDialog.Show(...)`。

如果 recovery 直接取得 terminal Snapshot，且没有待播放动画，则在 Snapshot 完整呈现后显示结果。若终局 Snapshot 重复发布，不得重复打开或把已折叠结果强制展开。

如果 terminal Snapshot 异常地缺少 `WinnerPlayer`，不得猜测平局或输赢。Presenter 仍保持 terminal interaction lock，记录安全错误并沿用既有连接状态呈现；不显示错误的 Victory／Defeat Modal。

Presenter 的可交互判断必须显式包含 `latestAcceptedSnapshot.Outcome == InProgress`。Terminal lock 同时关闭：

- `UAInputCommandAdapter`
- `UAEffectSessionPresenter`
- field action menu
- block／draw／mulligan 等确认 UI
- actionable outlines 与其他会产生 Command 的入口

折叠或展开结果 Modal 都不能解除 terminal lock。

### 返回大厅的窄接口

Dialog 不直接依赖 Online 或 LAN owner。Battle binding／runtime owner 向 Presenter 提供一个 `returnAction`：

- `UAOnlineBootstrapRuntimeOwner`：离开 UGS session、释放 room/binding/owner，再加载 `UA Online Lobby`。
- `UANetworkBootstrapRuntimeOwner`：结束并释放 LAN room、关闭 NetworkManager，再加载 `UA Network Bootstrap`。

按钮点击后立即禁用两个 footer 按钮，并显示离开中的状态，避免重复清理：

```text
Leaving the match…
```

Online leave 继续使用既有 async timeout／retry 语义。若清理失败，Modal 保持打开，恢复 `Return to Lobby` 按钮，并显示安全、无敏感路径的英文错误：

```text
Unable to leave the match. Please try again.
```

LAN 同步清理异常应被记录并仍保证不会发出第二次场景切换。

### `UACollapsiblePanel` 兼容扩展

共享组件仍拥有 collapse／expand 动画、状态栏和全局事件。只增加 result Modal 所需的 authored-button 能力，不复制第二套折叠系统：

- 已存在的 authored `Collapse Button` 保留 Builder 设置的 layout 与 caption。
- 没有 authored button 的现有调用方维持当前自动创建、右上角定位和 `Minimize` 文案。
- `BeginOperation` operation id 使用 `match-result:{matchId}:{outcome}`。
- `EndOperation`／`ResetForLifecycle` 保持既有恢复语义。

## 数据流

```text
Authoritative MatchState reaches terminal outcome
→ privacy-safe PlayerSnapshot contains Outcome + WinnerPlayer
→ UABattlePresenter accepts terminal snapshot
→ terminal interaction lock activates immediately
→ final visual animations finish
→ UAMatchResultDialog shows Victory or Defeat
→ View Battlefield collapses via UACollapsiblePanel
→ Expand restores the same result
→ Return to Lobby invokes the owner-provided cleanup route
```

## 生命周期与优先级

- Result Modal 只响应正常规则终局；连接安全结束不伪装成输赢。
- Result operation 的优先级高于所有尚未结束的选择／确认 panel。进入 terminal state 时先结束这些旧 operation，再开始唯一的 result operation。
- Scene disable／destroy 时取消 transition、移除 listeners，并清除回调引用。
- Modal root 必须是 Canvas 最后 sibling，避免被 selection／confirmation UI 覆盖。
- Builder 重复运行必须产生单一 result root、单一 `UAMatchResultDialog`、单一 `UACollapsiblePanel` 与单一 collapsed status bar。

## 测试策略

### EditMode

- Outcome 与本地座位映射为正确 Victory／Defeat。
- `DRAW` 不属于当前可显示结果。
- terminal interaction predicate 在终局为 false。
- Online／LAN return routing contract 选择正确目的 Scene。
- 英文 UI audit 包含所有新增文案且无玩家可见中文。

### PlayMode

- InProgress Snapshot 不显示结果 Modal。
- Victory／Defeat Snapshot 显示正确标题、说明与颜色。
- 终局动画完成前不显示，完成后显示一次。
- terminal Snapshot 重放保持幂等。
- `View Battlefield` 折叠 Modal 与遮罩，显示状态栏。
- `Expand` 恢复相同结果。
- 折叠与展开都不恢复 Command 输入。
- 旧 confirmation／selection panel 在结果显示前关闭。
- `Return to Lobby` 防重复点击，并调用一次注入的 return action。
- async leave 失败会恢复 retry 状态并显示安全错误。
- disable／destroy 不残留 listener 或 transition。

### Builder／Scene

- Builder 连续执行两次保持 byte-identical。
- Scene hierarchy、serialized references、active state 与 sibling 顺序正确。
- `Collapse Button` 使用 footer 的 `View Battlefield` caption 和 authored layout。
- Build Settings 顺序不改变。
- 完整 EditMode 与 Networking PlayMode 回归按现有基线执行并记录。

### 人工 Windows Player 验收

- Victory 与 Defeat 两端各检查一次。
- 最终攻击／伤害动画不被 Popup 提前遮挡。
- 1280×720、1600×900、1920×1080 无裁切。
- Windowed／Borderless 下遮罩均阻塞背景。
- View／Expand 的淡出淡入、状态栏位置与输入锁定正确。
- Online 与 LAN 都能返回正确大厅且没有重复 NetworkManager／owner。

## 完成标准

- 玩家在正常对局结束后始终看到明确的本地视角结果。
- Modal 的展开、折叠与恢复符合现有 minimize 交互。
- 终局后任何 UI 状态都不能再提交比赛 Command。
- Online／LAN 清理与返回路径各自正确、幂等。
- 新增 UI 全英文，并延续当前 Bootstrap 视觉语言。
- 自动测试、Builder 验证与人工 Player 验收证据均被记录；人工检查前不宣称真实 Player 视觉与音频完全通过。
