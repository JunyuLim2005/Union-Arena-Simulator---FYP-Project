# Settings Scene 设计规格

**日期：** 2026-10-27
**目标分支：** `codex/public-network`

## 目标

新增独立的 `UA Settings` Scene，让玩家可以：

- 即时调整并保存 BGM 音量。
- 即时调整并保存 SFX 音量。
- 试听现有 Battle BGM 与 SFX。
- 在 Windowed／Borderless 之间切换。
- 选择 1280×720、1600×900 或 1920×1080。
- 在显示设定生效后进行 10 秒确认，未确认时自动恢复。

UI 延续现有深色 Bootstrap 风格，所有玩家可见文案使用英文 sentence case。

## 范围

### 包含

- `UA Settings` Scene 与权威 Scene Builder。
- Main Menu 的 Settings 按钮导航。
- BGM／SFX 音量持久化与运行时同步。
- Battle Audio 使用玩家设定。
- Windows Player 显示模式与分辨率持久化。
- Apply／Keep／Revert／超时恢复流程。
- Build Settings、英文 UI 审计、Builder 幂等性与自动测试。

### 不包含

- 通用 Localization Service。
- AudioMixer 资产或音效分类扩充。
- Master Volume、Mute、画质、VSync、帧率与按键设定。
- 16:10、4:3、自订尺寸或显示器支持分辨率自动枚举。
- 非 Windows 平台专用显示设定。

## 已确认的产品决定

- 使用单页 Settings card，不使用 tabs 或 sidebar。
- 音量 Slider 拖动时立即生效并保存。
- Settings Scene 自动循环播放现有 Battle BGM。
- `Test SFX` 使用现有 `draw.wav`。
- Display mode 提供 `Windowed` 与 `Borderless`。
- Resolution 提供 `1280 × 720`、`1600 × 900`、`1920 × 1080`。
- 显示设定点击 Apply 后临时套用，并显示 10 秒确认 Modal。
- 只有 `Keep changes` 会持久化显示设定。
- `Revert`、超时或 Scene 离开会恢复先前已确认的显示设定。

## 架构

### `UASettings`

一个轻量静态设定服务，负责读取、验证、保存和广播设定，不建立持久化 GameObject，也不引入第三方依赖。

固定默认值：

- BGM：`0.25`
- SFX：`0.80`
- Display mode：`Borderless`
- Resolution：`1920 × 1080`

PlayerPrefs keys：

- `ua.settings.bgmVolume`
- `ua.settings.sfxVolume`
- `ua.settings.displayMode`
- `ua.settings.resolutionWidth`
- `ua.settings.resolutionHeight`

行为：

- 音量读取后 clamp 至 `0–1`。
- 非法显示模式或未列入白名单的宽高组合回退至默认值。
- 音量 setter 立即保存并广播变化事件。
- 显示设定只有确认后才写入 PlayerPrefs。
- 测试可清除或替换储存资料，不依赖真实玩家设定。

### `UASettingsUI`

Settings Scene 的单一画面控制器，负责：

- 读取设定并初始化 UI。
- 更新百分比文字。
- 驱动 BGM Preview 与 Test SFX。
- 维护尚未 Apply 的显示选择。
- 临时套用显示设定。
- 管理 10 秒确认 Modal。
- 在 Keep／Revert／Timeout／OnDisable 时正确提交或恢复。
- 返回 `UA Main Menu`。

显示切换通过一个可注入的内部 delegate 封装 `Screen.SetResolution`，避免为单一实现建立 interface，同时让测试不会真的改变测试机显示状态。

### `WindowsPlayerResolution`

保留 `BeforeSceneLoad` 启动入口，但从 `UASettings` 读取已确认的显示设定。没有有效资料时保持当前产品默认值：Borderless 1920×1080。

### `UABattleAudioController`

- 保留现有两个 AudioSource 与三个 AudioClip 绑定。
- 启用时从 `UASettings` 读取 BGM／SFX 音量。
- 订阅音量变化事件，并立即更新对应 AudioSource。
- 停用或销毁时解除订阅，避免静态事件持有失效对象。
- 现有默认序列化音量只作为旧 Scene／测试相容资料，不覆盖玩家设定。

### `UASettingsSceneBuilder`

权威生成 `Assets/Scenes/UA/UA Settings.unity`，并负责：

- 建立 Canvas、EventSystem、Settings card、Audio／Display controls 与确认 Modal。
- 绑定 SimHei／TMP 字体。
- 绑定 `Slow Stride Loop.ogg` 与 `draw.wav`。
- 绑定 `UASettingsUI` 的所有 serialized references。
- 默认隐藏确认 Modal。
- 重复执行产生 byte-identical Scene。
- 更新统一 Build Settings 顺序。

## Scene 与导航

`UAMainMenuUI` 新增 Settings Scene 名称常数。Settings 按钮不再显示 `Settings are coming soon`，改为加载 `UA Settings`。

Build Settings 精确顺序：

1. `Card Content Download Bootstrap UI Link`
2. `UA Main Menu`
3. `UA Settings`
4. `UA Network Bootstrap`
5. `UA Online Lobby`
6. `UA Battle Zone`
7. `UA Deck Builder Scene`

现有运行时 Scene 导航均使用名称；Card Content Bootstrap 继续维持 index 0。

## UI 规格

### 主画面

标题：`Settings`

Audio 区域：

- `BGM volume`
- BGM Slider，范围 `0–1`，右侧显示整数百分比。
- `SFX volume`
- SFX Slider，范围 `0–1`，右侧显示整数百分比。
- `Test SFX`

Display 区域：

- `Display mode`
- Dropdown：`Windowed`、`Borderless`
- `Resolution`
- Dropdown：`1280 × 720`、`1600 × 900`、`1920 × 1080`

底部按钮：

- `Back`
- `Apply`

Apply 只有在目前选择与已确认显示设定不同时可用。

### 显示确认 Modal

Modal 为顶层、全屏 raycast blocker，倒数期间禁止操作后方 UI 与 Back。

- 标题：`Keep display changes?`
- 说明：`Reverting in {seconds} seconds.`
- 按钮：`Keep changes`、`Revert`

倒数使用 unscaled time。秒数向上取整显示，范围为 10 至 1。

### 错误状态

若显示套用 delegate 抛出异常：

- 立即尝试恢复先前已确认设定。
- 关闭确认 Modal。
- 恢复主画面操作。
- 显示：`Unable to apply display settings. Previous settings were restored.`
- 不向玩家显示异常细节。

## 互动流程

### 音量

1. 进入 Scene 后开始循环播放 Battle BGM Preview。
2. Slider 变化时立即更新 Preview AudioSource。
3. 同时写入 PlayerPrefs，并广播给任何订阅的运行时 AudioSource。
4. `Test SFX` 使用当前 SFX 音量播放一次 `draw.wav`。

### Apply 与 Keep

1. 玩家改变 Dropdown。
2. 点击 Apply。
3. 记录目前已确认的显示设定作为 rollback target。
4. 临时调用 `Screen.SetResolution`。
5. 开启 10 秒确认 Modal。
6. 玩家点击 Keep 后保存新设定并关闭 Modal。

### Revert／Timeout／离开 Scene

- 点击 Revert 或倒数结束时，套用 rollback target 并关闭 Modal。
- Modal 开启期间若组件停用或 Scene 被卸载，必须先套用 rollback target。
- 未点击 Apply 的 Dropdown 变化不会改变实际显示或已保存设定；Back 直接丢弃这些暂存选择。

## 测试策略

### EditMode

- 默认值与 PlayerPrefs keys。
- 音量 clamp 与即时持久化。
- 显示模式／分辨率白名单与非法资料回退。
- `WindowsPlayerResolution` 使用保存值并保持既有默认值。
- Build Settings 七个 Scene 的精确顺序。
- Settings Scene serialized references、英文 copy、Modal 层级与初始 inactive 状态。
- Builder 连续执行 byte-identical。
- 全项目英文 UI 审计包含 Settings Scene。

### PlayMode

- Slider 初始化、百分比更新与即时保存。
- BGM Preview loop、音量同步与 Test SFX。
- Battle Audio 初始化与运行时音量同步。
- Display Dropdown dirty state 与 Apply enablement。
- Apply 打开阻塞 Modal。
- Keep 保存。
- Revert 恢复。
- 10 秒 unscaled timeout 恢复。
- Apply exception 的安全恢复与稳定英文错误。
- Modal 开启期间 Back／主画面 controls 不可操作。
- OnDisable 恢复未确认显示设定。
- Main Menu Settings 按钮加载 `UA Settings`。

### 人工 Windows Player 验收

- Windowed 三组尺寸实际改变窗口大小。
- Borderless 三组渲染分辨率可正确显示并维持 UI 比例。
- Keep、Revert 与不操作 10 秒的恢复结果。
- 重启 Player 后显示设定保留。
- Settings Preview 与 Battle 中的 BGM／SFX 音量一致。
- 1280×720、1600×900、1920×1080 下无裁切或无法操作的控件。

## 成功条件

- Main Menu Settings 按钮进入真实 Settings Scene。
- 音量拖动立即试听、保存，并影响 Battle Audio。
- 显示设定只有确认后保存，所有未确认路径均可恢复。
- Scene Builder 幂等、Build Settings 精确、英文审计通过。
- 自动测试不会改变测试机的真实显示设定。
- 未执行人工 Windows Player 验收时，不宣称显示切换已在真实 Player 完全通过。
