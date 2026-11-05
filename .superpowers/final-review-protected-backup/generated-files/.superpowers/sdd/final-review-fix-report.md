# Tutorial 最终 Review 修复报告

2026-11-04，分支 `codex/public-network`，起点 `788d15916dd504c16880044010980f27c00aa819`。

本轮五项反馈统一修复完成，提交为 `9864f273ae0fbabb4e0b7f55d8eb4644729fd2a6`，标题 `fix: finish tutorial guidance and presentation timing`，仅包含 19 个 findings 相关文件。测试、场景生成和文件保护证据位于 `tmp/final-review-evidence/`。本报告留在工作区。

## Finding 核实与处理

| Finding | 核实结果 | 本轮处理 |
| --- | --- | --- |
| Important 1 Summary timing | 最后 Block 的稳定 Snapshot 会在动画队列结束前令 Director Complete，原 Overlay 随即显示完成页。 | Overlay 以 `ShowSummary && presentationReady` 控制完成页。等待时保持 `Block and BP`、`Opponent is taking a turn…` 与全屏锁，隐藏完成控件。Owner 在同步 ViewChanged 渲染回调刷新 presenter readiness，覆盖最后命令当帧。 |
| Important 2 Board overview tour | 设计要求 Front Line、Energy Line、Life、Hand、AP 顺序导览，原实现一次 Continue 就离开 Lesson 1。 | Director 增加只读 `BoardOverviewIndex`。五个目标均保持 `Tutorial 1 / 8`，每次 Continue 推进一个目标，第五次才进入 PhaseOrder。新增 LocalLife、HandArea、ActionPoints 目标和序列化引用，Builder 实际接线，Verifier 拒绝 missing/wrong refs。 |
| Important 3 Summary recap | 原完成正文仍是第八课的阻挡操作说明。 | 八课 Title、Body、Recap 集中于同一 Lesson 定义，从中生成编号八项回顾。教练卡为 500×620，正文为 440×360、18pt。领域测试逐字断言全文，真实流程验证八行、TMP preferred height 容纳及按钮 raycast 可达。 |
| Minor 1 Hint timer | Resume 和动画恢复沿用原空闲起点，长暂停后可立即显示 Hint。 | 进入暂停、Resume、presentationReady 变化均隐藏 Hint 并重新计时。相同 readiness 和重复 Render 保留计时。暂停与动画恢复均有 5.9/6.0 秒边界断言。 |
| Minor 2 Fatal diagnostics | 原 Host 两处 Fail 缺少结构化诊断。 | Fail 前记录一次 `TutorialFatal step=… revision=… commandType=… reason=…`。规划失败记录异常，尚无命令时为 None。默认 Debug.LogError，内部构造器支持注入日志 sink。普通 gate 错误、三次玩家拒绝的恢复流程均无 Fatal 日志。 |

设计明确给出五个目标的英文名称与第一段胜利说明，其余逐目标说明和八项回顾没有逐字句式。本轮依据设计规则与既有八课标题补齐英文，集中在 Director，并同步中文人工清单。没有另外建立一套 lesson truth。

导览仅改变教学索引。生产战局变化仍经真实 MatchCommandProcessor，诊断位于 Unity Host。普通 LAN、Online、Battle 与 in-memory 入口相关生产代码保持原基线。

## RED/GREEN 证据

| 阶段 | total | passed | failed | skipped | 结果 |
| --- | ---: | ---: | ---: | ---: | --- |
| core-red | 27 | 25 | 2 | 0 | 目标实际为 ContinueButton，Summary 实际只有第八课一段正文。 |
| overlay-red | 18 | 15 | 3 | 0 | 完成标题提前显示，暂停与动画恢复后 Hint 立即出现。 |
| host-red | 2 | 0 | 2 | 0 | 两种系统失败的诊断数量实际为 0。 |
| editor-red | 16 | 8 | 8 | 0 | 三个目标引用缺失，missing/wrong refs 与 recap 布局断言失败。 |
| flow-red | 1 | 0 | 1 | 0 | 真实 Bootstrap 进入后缺少 Front Line 初始导览。 |
| core-green | 27 | 27 | 0 | 0 | Director/Scenario。 |
| host-overlay-green | 46 | 46 | 0 | 0 | Host/Overlay/Owner。 |
| editor-green | 36 | 36 | 0 | 0 | Builder/Verifier focused。 |
| acceptance-final-green | 20 | 20 | 0 | 0 | Host 与三条真实 FullFlow。 |
| core-full | 610 | 610 | 0 | 0 | 完整 MatchCore EditMode。 |
| networking-full | 1005 | 1005 | 0 | 0 | 完整 Networking PlayMode。 |
| editmode-full | 1161 | 1159 | 2 | 0 | 完整 EditMode，仅保留已知 geometry 两项。 |

RED 为行为断言失败，没有编译错误。RED 的原生 Unity 退出码为 2，GREEN 和 Builder 为 0。完整 EditMode 原生退出码为 2。

真实流程在最终 DeclareBlock 后立即确认 presentation 尚未 ready、权威已经 Complete，但完成页与按钮仍隐藏。等待演出、Owner readiness 刷新和 Canvas graphic 注册后，核对完成页内容，再用实际 UI raycast 执行 Play Again 和退出。

流程测试同步适配了两项新行为。Hand tour 高亮整个 Hand，因此非目标遮罩采样扩展到阶段控件。完成控件延后激活后，测试等待其 Canvas graphic 注册。既有 raycast、错误反馈和 revision 断言均保留。系统规划失败测试使用被真实 processor 接受的偏离脚本登场来构造缺失目标。

## 精确保留的两项基线失败

与 `tmp/task9-evidence/FullEditMode.xml` 比较，以下两项的完整测试名和 failure message 逐字一致。

- `FYP.UA.EditorTests.UANetworkSceneBuilderTests.BattleSceneMatchesLocalMainExceptUiText`
- `FYP.UA.EditorTests.UANetworkSceneBuilderTests.BattleWiringPassPreservesAuthoredLocalMainUi`

两项均为既有 Battle geometry 差异，期望/实际字符串长度为 51374/51368，首差异在 index 4047，anchored y 为 `-70`/`-55`。没有新增 Tutorial 失败。

## Scene Builder 与哈希

`builder-first` 与 `builder-second` 分别启动独立 Unity，各执行一次 `UATutorialSceneBuilder.BuildTwiceAndValidate`。两次均原生退出 0，日志均包含 `UA Tutorial repeated build and validation passed.`。每次内部两次生成及两次独立调用之间，下列四个 SHA256 完全一致。

| 路径 | SHA256 |
| --- | --- |
| UA Tutorial Bootstrap.unity | `88E8E942B6F2D770E3A078CA86E1D274EFFE5BF85C5B46D747A8764AD03C27B3` |
| UA Main Menu.unity | `B57021181AB95407615CBB6DB89B0301199A86E55D78BCABC489640CB8C1FE88` |
| UA Battle Zone.unity | `C155C3C4EFD78893EEEE1FF3D3184F3A7B07D9DCEDDE081A937D6514B3C08C6F` |
| ProjectSettings/EditorBuildSettings.asset | `C14F3D1FDE982706CAACA3401F604D4A43D0B8C3EE60F1DF5E8F943DF80B725A` |

相对起点，只有 Battle scene 有预期内容差异，涉及 Tutorial coach 布局与三个新增 resolver refs。Main Menu、Bootstrap、BuildSettings 保持起点字节。提交没有包含 settings 或 meta。

## 保护与提交范围

本轮首先在当前 HEAD 建立 `.superpowers/final-review-protected-backup/`，记录 initial status、HEAD 和 3032 个文件的 SHA256，覆盖 scene/scene meta、ProjectSettings、Addressables、字体、根 XML 和已有 workflow。原始备份一直保留。

所有 Unity 验证通过 native require_escalated PowerShell 串行运行，一次一个 Unity，有界等待实际进程退出并读取 ExitCode，finally 按 SHA256 恢复。正式 Builder 只保留四个授权输出，随后保存 generated manifest 与对应字节，后续验证以此保护。

Editor focused 的一次 Battle 生成差异被恢复。完整 Networking 期间本报告 draft 被 workflow 保护恢复，旧同名 Card Content 报告保留在原始备份中。完整 EditMode 产生的 AddressableAssetSettings、Main Menu、Network Bootstrap 三个漂移均按字节恢复。

提交前审计结果为 `FINAL_PROTECTED_COUNT=3032 MISMATCHES=0`，受保护文件中仅 Battle scene 为有意生产变更。旧报告在所有测试完成后按指定交付路径替换为本轮中文报告，其原字节仍在原始备份。该报告列为第二个有意保护输出，并另存当前哈希。其余 workflow，包括已有大规模行尾差异，保持原保护字节。

提交通过显式 allowlist 核对 19 个文件，staged whitespace 检查通过。内容仅含 findings 相关生产代码、测试、Battle scene 和 `docs/testing/ua-tutorial-acceptance-checklist.md`。本报告、progress、workflow、tmp、XML、日志、备份均未提交。新增玩家可见字符串为英文，源码语言扫描没有 CJK 命中。

## Remaining manual boundary / concerns

Windows Player 的 1920×1080、1600×900、1280×720 完整视觉矩阵仍待人工执行。自动测试覆盖安全边界、八项回顾的 TMP 全文容纳、真实 UI raycast 和完整流程。Player 下的字体阅读感、完整演出观感及实际拖放体验按更新后的中文清单验收。

未决生产修复项为零。完整 EditMode 的两项已知 geometry 失败如上保留。
