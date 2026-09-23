# Battle Scene 沿用 main UI 并英文化设计

日期：2026-09-23

## 背景

`ui-link-branch` 的 `Assets/Scenes/UA/UA Battle Zone.unity` 当前与
`main` 分支对应场景使用同一个 Git blob。换言之，现有 Battle Scene
已经采用 `main` 的 UI 设计；场景内仍有 Unicode 转义的中文默认文字和
`New Text` 等占位文字，需要在不改变视觉设计的前提下完成英文化。

本文将用户所说的“字体全部更换去英文”定义为：把玩家可见的文字内容
全部改为英文。字体资源、字号和字体样式继续完全沿用 `main`，不另行换肤。

## 目标

- Battle Scene 的 UI 层级、布局和视觉样式全部以 `main` 为唯一蓝图。
- 所有玩家可见的静态与运行时文字使用英文 sentence case。
- 所有 Selection panel 的标题、说明、选项、按钮、空状态和错误使用英文。
- 只允许 Big image section 的 Effect 正文显示官方日文效果内容。
- 保留当前联网、卡牌选择、区域查看和效果结算功能。

## 非目标

- 不重新设计 Battle UI。
- 不移动、缩放或重新排列任何 UI 元素。
- 不更改颜色、图片、字体资源、字号、锚点、Pivot 或滚动区域。
- 不重新生成整个 Battle Scene，不制造无关 File ID 变动。
- 不翻译官方卡名、Card ID、解析器 token 或卡图中的文字。
- 不更改卡牌规则、网络协议、禁限卡规则或卡表 JSON。

## 视觉来源与允许差异

本地 `main:Assets/Scenes/UA/UA Battle Zone.unity` 是 Battle UI 的唯一视觉来源。
不得使用 `origin/main`、其他远端分支、远端场景文件或网络下载版本作为蓝图。

相对于 `main`，Battle Scene 只允许以下差异：

1. `Text`、`TMP_Text`、输入提示和下拉选项的可见文字内容。
2. 为保持现有功能所必需、且不改变视觉结果的脚本逻辑。

以下内容必须与 `main` 相同：

- GameObject 层级与启用状态。
- 所有 `RectTransform` 的 Anchor、Pivot、Position 和 Size。
- 字体资源、字号、颜色、材质、Sprite 和对齐方式。
- Button、Scroll View、Selection panel、区域面板与 Big image section 的结构。
- Canvas、Camera、EventSystem 和排序关系。

## 英文文案规则

- 每个句子的第一个英文单词首字母大写。
- 普通文字不使用 Title Case 或无必要的 ALL CAPS。
- `IP`、`LAN`、`AP`、`BP`、`UA` 和 `TCG` 保持既定大写。
- 中文默认文字必须改为准确的英文功能描述，例如：
  - `AP 抽卡` → `Draw with AP`
  - `跳过阻挡` → `Skip blocking`
  - `对手 AP 0/0` → `Opponent AP 0/0`
- 现有不合规默认文字必须修正，例如：
  - `Current Phase` → `Current phase`
  - `Choose 1 Effect` → `Choose an effect`
  - `New Text` → 对应控件的准确英文默认文字；若只作运行时容器，则使用空白安全值。
- `Remove`、`Graveyard`、`Deck`、`Cancel` 等单词标签可保持首字母大写。
- Big image section 的标题必须是 `Effect`；只有其正文绑定可显示官方日文
  `fullEffect`。

## 运行时行为

- Scene 中的默认文字和运行时 Presenter 写入的文字必须使用同一套英文术语。
- Selection panel 不得直接显示日文规则 `DisplayText`；显示层负责英文映射，
  选择回调仍使用原始 rule ID 和规则对象。
- 状态枚举和步骤 token 必须先转换为可读英文，不得把内部 token 直接显示给玩家。
- 找不到专用翻译时，显示安全的英文 fallback，不回退到日文 UI 提示。

## 验证策略

### 场景设计一致性

- 比较本地 `main` 与当前分支的 Battle Scene；所有 Git 比较命令必须明确使用
  本地 `main`，不得 fetch 或引用 `origin/main`。
- 除获准的文字字段外，不允许出现层级、组件、RectTransform、字体、颜色、
  Sprite 或材质差异。
- 不允许使用 scene builder 重排 Battle UI。

### 自动化

- 英文 UI audit 必须覆盖场景静态文字、运行时状态与 Selection panel 文案。
- 审计必须识别 Unicode 转义的中文文字、日文假名、普通 ALL CAPS、Title Case
  和小写开头句子。
- 精确验证 Big image Effect 正文是唯一日文 UI 例外。
- 运行 Networking PlayMode、完整 EditMode 和等待完成的 scene builder 验证。

### 人工验收

- 在 1920 × 1080 和 1280 × 720 各检查一次 Battle Scene。
- 与 `main` 进行并排视觉比较；布局、颜色、字体和图片必须一致。
- 检查 Mulligan、Raid、Trigger、目标选择、弃牌、排序、Yes/No、重连和
  场上卡牌操作面板。
- 确认只有 Big image 的 Effect 正文可见日文。

## 完成标准

- Battle Scene 除文字字段外与 `main` 的 UI 设计一致。
- 所有玩家可见文案符合英文 sentence case。
- 没有 `New Text`、中文默认标签或日文 Selection/status 文案。
- 联网和 Selection 功能测试无回归。
- 两个目标分辨率的人工视觉验收通过。
