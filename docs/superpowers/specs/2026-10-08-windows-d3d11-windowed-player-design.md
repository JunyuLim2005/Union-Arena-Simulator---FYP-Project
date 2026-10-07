# Windows D3D11 窗口化 Player 设计

## 目标

让 Windows Player 稳定显示并可使用 `Win+Shift+S` 截图，避免现有
D3D12 全屏路径中的原生图形崩溃，同时保持全部战斗与动画逻辑不变。

## 证据与背景

- Windows WER 留有多次 `FYP.exe` 崩溃记录，故障模块为
  `D3D12Core.dll`，异常代码为 `c0000005`。
- 后续记录还显示 `UnityPlayer.dll` 的 `80000003` 异常。
- 旧方案已从独占全屏改成无边框全屏并保留 D3D12，但用户仍遇到
  `Win+Shift+S` 后 Player 直接退出。
- 当前 `WindowsPlayerResolution` 会在场景加载前强制设置
  1920×1080 无边框全屏，覆盖窗口化启动参数；这也使自动启动的测试
  Player 在启动画面后失去可见窗口。

WER 不记录具体按键，因此无法从历史报告单独证明截图快捷键就是触发源；
但故障模块、图形 API 与用户描述一致，足以把 D3D12 全屏路径列为本次
需要移除的风险路径。

## 选定方案

Windows Player 固定使用 Direct3D 11，并默认以 1600×900 窗口模式启动。
窗口允许缩放，继续保持 16:9，避免对现有 Canvas 缩放与动画坐标产生额外
设计变化。

只修改 Windows Player 的图形 API 与窗口策略：

- `WindowsPlayerResolution` 改为 1600×900、`FullScreenMode.Windowed`；
- Windows Player Settings 改为相同默认分辨率与窗口模式；
- Windows Standalone 的自动图形 API 关闭，只保留 Direct3D 11；
- `resizableWindow` 开启；
- Editor、Android、网络状态、战斗顺序、卡牌规则、场景布局和动画实现
  均不修改。

不增加自定义 Win32 窗口代码、截图快捷键监听、设备丢失恢复层或新的运行时
配置系统。Unity 原生 Player Settings 已能完成所需行为。

## 启动与数据流

构建阶段由 Player Settings 生成只使用 D3D11 的 Windows Player。启动时，
Unity 创建 1600×900 可缩放窗口；Windows 专用运行时初始化器在首个场景前
重申相同分辨率与模式，防止旧 PlayerPrefs 把窗口恢复为全屏。随后游戏继续
原有场景、网络与动画流程，不增加中间层。

## 错误处理与兼容性

- 非 Windows Player 不执行运行时分辨率覆盖。
- 若系统无法提供精确尺寸，由 Unity/Windows 使用可用窗口尺寸；游戏不自行
  拉伸或重排战斗逻辑。
- D3D12 不作为自动回退项，避免再次进入已有崩溃记录的路径。
- 现有动画继续由 Canvas 缩放系统适配 16:9 窗口。

## 验证

1. 先更新现有 Editor 测试，使其要求 1600×900、Windowed、可缩放和
   Windows D3D11-only；确认测试在生产代码修改前失败。
2. 实施最小设置修改后重新运行相关 Editor 测试并确认通过。
3. 运行 Networking PlayMode 回归，确认战斗与动画逻辑未受影响。
4. 重新构建 Windows Player，并核验构建成功且没有禁入卡图资源。
5. 备份后部署到 `D:\FYP`，启动并确认存在稳定的 `FYP` 可见窗口。
6. 人工在运行中连续打开并取消 `Win+Shift+S` 三次，再执行一次 `Alt+Tab`；
   成功标准是 Player 不退出、不冻结，日志没有新的 D3D12、device-lost、
   swapchain 或未处理异常。
7. 在同一 Player 中人工验证角色登场动画及此前约定的攻击、阻挡、抽卡动画。

## 范围边界

本变更只处理 Windows 图形后端和窗口模式。不会借此调整动画时长、战斗规则、
Trigger 顺序、卡牌位置或其他既有测试基线。
