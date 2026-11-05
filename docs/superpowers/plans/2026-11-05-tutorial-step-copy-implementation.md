# Tutorial 分步文案与玩家 Trigger 实施计划

> 按任务顺序在当前会话执行，结合失败回归与完整测试验证。

## 目标与约束

落实 `2026-11-04-tutorial-step-copy-design.md` 及 2026-11-05 的 7.6 调整。当前分支为 `codex/public-network`，文档用中文，玩家界面用英文。既有未提交修改保留。

## 任务一 统一当前步骤文案与命令门控

涉及 `Assets/Script/Network/Domain/Tutorial/UATutorialDirector.cs`、`UATutorialStep.cs`，以及 `Assets/Tests/EditMode/UATutorialDirectorTests.cs`。

- [x] 补回归，确认 Main、Energy、End、Life 选择与 Trigger 玩家选择各自显示对应说明。
- [x] 在 Director 按快照生成 Body 与 Hint，新增 Trigger 结果等待 Continue 的状态。
- [x] Trigger 的玩家命令验证会话 ID、拥有者、来源卡与候选 token。禁止教学 Skip，结算后 Continue 才推进。

## 任务二 接上真实面板与来源卡展示

涉及 `Assets/Script/Network/Presentation/Tutorial/UATutorialMatchHost.cs`、`UATutorialOverlayUI.cs`、`UATutorialTargetResolver.cs`、`Assets/Script/UATutorialBootstrapRuntimeOwner.cs`、`Assets/Script/Editor/UATutorialSceneBuilder.cs`。

- [x] Host 仅自动跳过教学额外抽牌，公开 Life 与 Trigger 发动由玩家面板提交。
- [x] Resolver 对 Life 选择、效果确认与 Block Confirmation 定位真实面板，移动指向第一张 069 实例。
- [x] Overlay 显示 Director 正文，演出等待使用对应结算提示。Continue 必须等待 Presenter 就绪。
- [x] 教学来源展示保持公开的 084 正面卡图、名称、完整卡号与 Draw Trigger，结算后展示抽到的 074。复用现有卡图绑定入口，结束本段时清理展示。
- [x] Builder 生成所需展示节点与绑定，连续生成两次检查稳定性。

## 任务三 真实输入回归与交付

涉及 `Assets/Tests/PlayMode/UATutorialFullFlowTests.cs`、`UATutorialMatchHostTests.cs`、`UATutorialOverlayUITests.cs`、`Assets/Tests/EditMode/UATutorialScenarioTests.cs`。

- [x] 测试通过真实卡牌面板 Confirm 与效果面板 Confirm 提交，验证每次命令最多接受一次。
- [x] 等待玩家期间重复 Tick 保持相同 revision，错误 token、Cancel 与提前 Continue 保持当前步骤。
- [x] 抽牌结果满足 084 在 Outside、074 手牌数量为 2、玩家 Life 为 6，Continue 前没有第二次攻击。
- [x] 执行 MatchCore EditMode 与 Networking PlayMode，单独核对 Tutorial 流程结果。
- [x] 检查 Editor 聚焦测试与 Builder 稳定性，记录已有 main 几何快照差异。
- [x] 保留日志证据，检查 diff 及工作区测试副作用。

## 7.6 调整的验证记录

2026-11-05 完成真实 Unity 验证。

- `Assembly-CSharp-Editor`、`FYP.UA.Networking.Tests`、`FYP.UA.MatchCore.Tests` 均编译成功。
- 早期纯托管 Tutorial 检查为 36 通过、0 失败。项目锁释放后继续执行下面的真实 Unity 测试。
- Networking PlayMode 全程序集 1007/1007 通过，包含真实 Tutorial 全流程、两个 Trigger 面板的 Minimize／Expand、实际 Confirm 与 Continue。
- MatchCore EditMode 全程序集 615/615 通过。
- Tutorial 场景 Editor 聚焦测试 8/8 通过，覆盖来源与结果卡图 Binder、真实选择面板绑定、字体和重复生成稳定性。
- `BuildTwiceAndValidate` 成功，Battle、Tutorial Bootstrap、Main Menu、EditorBuildSettings 的连续生成哈希一致。
- 本次早期 MatchCore 运行发现卡名和卡号被句式审计识别为普通句子，已补充限定场景、限定层级、限定原文的两项例外与反向测试，最终全程序集通过。
- 此前完整 Editor 程序集存在的两项 main 几何快照差异属于分支基线。本次 Editor 运行范围为 Tutorial 场景生成器的 8 项测试。
- 本次验证备份位于 `tmp/tutorial-step-final-verification-20261105`。其他场景、配置、字体资产和根目录测试结果文件与运行前哈希一致，Battle 原有滚动条位置保留。

### 卡图测试边界

真实场景流程测试直接载入 Tutorial，跳过了 Download Bootstrap，因此测试环境没有激活完整卡图目录。测试为 084 与 074 注入两张不同的受控卡图，通过实际 `CardArtBinder`／`CardSpriteProvider` 检查加载地址与来源／结果身份。游戏继续使用现有卡图目录与下载流程。

### 最终证据

- `tmp/tutorial-step-networking-final.xml` 与 `Logs/tutorial-step-networking-final.log`
- `tmp/tutorial-step-matchcore-final.xml` 与 `Logs/tutorial-step-matchcore-final.log`
- `tmp/tutorial-step-editor-final.xml` 与 `Logs/tutorial-step-editor-final.log`
- `tmp/tutorial-step-full-flow.xml` 与 `Logs/tutorial-step-full-flow.log`
- `Logs/tutorial-step-builder-final.log`

```powershell
& .\Tools\RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests
& .\Tools\RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
& .\Tools\RunUnityEditor.ps1 -ExecuteMethod FYP.UA.Editor.UATutorialSceneBuilder.BuildTwiceAndValidate
```

## 2026-11-05 后续反馈修复与验收

- [x] 第一课首次说明同时突出己方 Front Line 与 Energy Line，两条线分别使用金框，遮罩为两者分别留孔。
- [x] 第 6 课 Life 选牌明确要求选择最左边第一张，使用独立小金框定位候选，并说明普通对战可以选择任意对手 Life。玩家完成选择及 Confirm，面板保留 Minimize／Expand。
- [x] 正式第 1 课之前新增五步 `Read a Card`。使用真实 EVA-1-084C 的卡图布局，依次介绍所需 Energy、AP、卡名、常规效果与 Trigger，由 Continue 推进。
- [x] 主菜单采用用户指定的 `LAN Battle` 和 `Online Battle` 原名。英文审计增加限定场景、路径与原文的例外，两项回归同时检查原名及例外范围。
- [x] 更新网页版的五步卡牌介绍、双区域高亮与 Life 选牌说明。页面包含 52 个说明节点，章节筛选、全部展开与收起检查通过。

本轮最终验证在 `codex/public-network` 执行。

- EditMode 聚焦检查 103/103 通过，包括 Tutorial 场景生成器 9 项、Director／固定牌序／完整规则场景 33 项、英文 UI 审计 61 项。
- Tutorial PlayMode 53/53 通过，覆盖卡牌介绍、两个聚光目标、真实拖放、Life 选牌与 Confirm、面板 Minimize／Expand、Trigger 与结算后的 Continue。
- 场景生成器重复生成及校验通过。主菜单、Tutorial Bootstrap、构建配置与项目配置按运行前哈希核对，字体资产恢复测试产生的缓存写入，保留 Battle 原有滚动条位置。
- 本轮卡图回归继续通过现有受控 fixture 验证实际 Binder／Provider 的绑定与卡牌身份，游戏卡图沿用 Download Bootstrap 加载的目录。

最终测试证据位于 `tmp/tutorial-feedback-complete-EditMode.xml`、`tmp/tutorial-feedback-complete-PlayMode.xml` 及对应的 `Logs/tutorial-feedback-complete-*.log`。验证前保护副本位于 `tmp/tutorial-feedback-final-protected`。

## 2026-11-05 区域与术语配色

- [x] Energy Line 的区域线框和教程术语使用绿色 `#58D68D`，Front Line 使用红色 `#FF7373`。
- [x] 同时展示两条线和分别介绍单一区域时使用相同配色。切换至其他目标时恢复金色高亮。
- [x] 复用 TextMesh Pro 富文本，对正文、Hint、Feedback 和复习文案中的术语着色，保留原词的大小写。
- [x] 三项回归首先复现原有金色边框与目标配色不符。实施后 Tutorial PlayMode 56/56 通过，检查真实字符颜色、区域边线颜色、文本内容和完整交互流程。

本轮验证证据位于 `tmp/tutorial-line-colors-red.xml`、`tmp/tutorial-line-colors-playmode.xml` 及对应的 `Logs/tutorial-line-colors-*.log`。验证前保护副本位于 `tmp/tutorial-line-colors-protected`。
