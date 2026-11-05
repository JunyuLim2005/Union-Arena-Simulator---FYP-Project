# Task 7：Tutorial Scene Builder 与 Build Verifier

## 范围与基线

在 `codex/public-network` 原地实施，起始 HEAD `7555578f8bd66197c6b565c77ee3ad1c807e77de`，未切分支或 worktree。完整阅读 `.superpowers/sdd/task-7-brief.md` 和 Task 6 报告的 Task 7 对接段，采用 test-driven-development、ponytail 与 verification-before-completion。没有修改 Tutorial/LAN/Online/普通 Battle/in-memory runtime 规则，没有新依赖。

初始 `git status --short` 保存在 `tmp/task7-initial-status.txt`；三目标 `git diff` 为空，保存在 `tmp/task7-initial-protected.diff`。原始 SHA256：

| 文件 | 初始 SHA256 |
|---|---|
| UA Main Menu.unity | 8E396C283A41F8C11DB3D69B06B431E7EE63F6C2EE07329CAFDE68C31AF77832 |
| UA Battle Zone.unity | 161604B0FC401E5F4E9954616468F605B93C0B9EC03F2BF5278306C3D55F3D59 |
| EditorBuildSettings.asset | 3F45ED9BD186E68D7DEA290A4138D56408E29160D7A0C105B697BC0137B872CF |

初始 workflow/report 和既有 `tmp/task5-*`、`tmp/task6-*` 证据原样保留。没有覆盖或提交这些既有用户状态。

## 实现与 authoring contract

新增 `UATutorialSceneBuilder`，菜单 `FYP/UA/Build Tutorial Scene`，入口 `FYP.UA.Editor.UATutorialSceneBuilder.BuildTwiceAndValidate`。Bootstrap 使用既有深色 Bootstrap 配色、1920×1080 缩放 Canvas、中心 panel、TMP 字体和 Back。只在缺少 Tutorial 绑定时复用 `UAMainMenuSceneBuilder.Build` 生成六按钮菜单；Battle 打开原场景，只追加/幂等更新 Tutorial Overlay，不复制 Battle 规则。

Bootstrap 恰好一个 owner、UI、database、Canvas、EventSystem。owner 的 `evaRedDeckJson/restrictionSnapshot/cardDatabase/bootstrapUI` 均通过 SerializedObject 绑定，资源为 `Assets/Decks/UA/Eva Red.json` 与 `Assets/Resources/UA-Rules/card_usage_restrictions_jp.json`。UI 的 `titleText/messageText/backButton/backLabel` 全部有引用，初始精确文案为 `Preparing Tutorial`、`Loading the fixed EVA lesson…`、`Back`。

Battle root `Tutorial Overlay` 初始 inactive，位于唯一 Canvas 的最终 sibling。其六个直接子节点为四个 Left/Right/Top/Bottom blocker、Focus border、Coach card。四 blocker 均为 raycast Image + Button；border、四条装饰边、coach 背景和所有文本不拦截 raycast。Spotlight `blockers[4]/border`、Overlay `spotlight/coach/progress/title/body/hint/feedback/continueButton/resume/retry/restart/exit/playAgain`、Resolver 七个 refs 全部非 null。Resolver 使用既有 presenter 的 Energy/Front/Life/No Block 引用及原场景 Phase Section/Switch Phase Button。

Pause modal、Recovery controls、Summary modal、Modal actions 是 coach 下各一套无 Graphic、active 的语义容器；它们没有常驻背景或 raycast 拦截。现有 runtime 只切换对应按钮，因此不隐藏父容器，也不添加新 runtime refs/状态。Continue 初始可见；Resume/Retry/Restart/Exit/Play Again 初始隐藏，hint 隐藏。六个精确 caption：`Continue`、`Resume`、`Retry Step`、`Restart Tutorial`、`Exit to Main Menu`、`Play Again`。初始 coach 内容复用 `new UATutorialDirector().View`，没有复制规则文案表。

扩展 verifier：Bootstrap/component/reference/copy 校验、Battle 完整层级与十 Button/四 blocker 检查、decorative raycast、唯一容器和按钮归属、resolver 精确目标、inactive/root-last 和默认文案。Main Menu 旧五按钮 invariant 同步为六按钮及唯一 Tutorial/ref。原 Match Result 仍要求最终 sibling；唯一例外是其后恰好一套 inactive 且经完整 Tutorial verifier 验证的 Overlay，且 Overlay 必须最终 sibling。任意其他尾随 sibling、active/incomplete/duplicate Tutorial 都拒绝。

Build Settings 精确八场景、全部 enabled；新 Tutorial GUID `6a23693f83356a24a8442bc38974ca74`。发现 Unity 内存 GUID 已可解析而磁盘仍保留旧零 GUID；先补真实 RED，再在新场景保存后同步 ImportAsset，并重写完整 scene 列表确保磁盘 GUID 正确。

## RED / GREEN 证据

所有有效测试使用原生 Windows PowerShell 和 task-local 有界 wrapper，wrapper 调用 unchanged `Tools/RunUnityTests.ps1`，focused 参数只写在 tmp 复制 runner。native entry exit 可能为 0；结果以完整 XML 计数及 `VERIFIED_EXIT_CODE` 判断。

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task7-bounded-tests.ps1' -Platform EditMode -Phase red-valid -TimeoutSeconds 600
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task7-bounded-tests.ps1' -Platform EditMode -Phase audit-red -TestFilter 'FYP.UA.Tests.EditMode.UAEnglishUiAuditTests|FYP.UA.EditorTests.UATutorialSceneBuilderTests|FYP.UA.EditorTests.UANetworkBuildVerifierTests.TutorialVerifier' -TimeoutSeconds 600
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task7-bounded-tests.ps1' -Platform EditMode -Phase duplicate-red -TestFilter 'TutorialVerifierRejectsBrokenAuthoredContracts' -TimeoutSeconds 300
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task7-bounded-tests.ps1' -Platform EditMode -Phase guid-red -TestFilter 'BuildSettingsPersistRealSceneGuids' -TimeoutSeconds 300
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task7-bounded-tests.ps1' -Platform EditMode -Phase modal-red -TestFilter 'MatchResultAllowsOnlyOneCompleteInactiveTutorialAfterIt' -TimeoutSeconds 300
```

- `tmp/task7-red-valid-EditMode.xml`：1128 total / 1111 passed / 17 failed。新增 12 cases 因 builder/verifier 缺失真实失败：`Tutorial scene builder is required. Expected: not null But was: null`、`ValidateTutorialBootstrapRoots` / `ValidateTutorialBattleRoots` 缺失。另有三项旧 `Tutorial scene missing` 相关失败和两项既有 Battle 几何失败。日志 `Logs/UnityTests-EditMode-20261029T162019645Z.log`。观察此 RED 后才写生产代码。
- 初版 builder 用 C# `??` 处理 Unity component fake-null，真实 executeMethod 报 `MissingComponentException: There is no 'Canvas' attached to the "Canvas" game object, but a script is trying to access it.`。改为 Unity `component != null` 判断后通过。证据 `tmp/task7-builder-native.log`。
- `tmp/task7-audit-red-EditMode.xml`：69 total / 60 passed / 9 failed。实际 sentence-case audit 精确列出八条需求文案；新增八个授权例外测试因 helper 缺失失败。之后才添加精确三元 allowlist。初版 focused GREEN 69/69。
- `tmp/task7-duplicate-red-EditMode.xml`：8 total / 7 passed / 1 failed。`duplicate coach`：`Expected: <System.Reflection.TargetInvocationException> But was: null`。之后才加六个直接子节点的严格约束。
- `tmp/task7-full-green-EditMode.xml`（中间轮，文件名不是全绿声明）：1137 total / 1133 passed / 4 failed。除两项几何基线外，旧 Main Menu 五按钮和 Match Result 最终 sibling 约束分别真实失败，之后才同步 verifier。
- `tmp/task7-guid-red-EditMode.xml`：1 total / 0 passed / 1 failed。`Expected: String containing "guid: 6a23693f83356a24a8442bc38974ca74"`，磁盘实际 `guid: 00000000000000000000000000000000`。
- `tmp/task7-modal-red-EditMode.xml`：5 total / 4 passed / 1 failed。唯一正例 `valid tutorial` 原始错误：`System.InvalidOperationException: Battle match result dialog wiring is invalid.`。观察后才增加唯一且完整验证的 inactive Tutorial 例外；其余四负例不放宽。
- 最终 focused：`tmp/task7-final-focused-green-EditMode.xml`，159 total / 159 passed / 0 failed；日志 `Logs/UnityTests-EditMode-20261029T164829834Z.log`。包括整个 build-verifier 类、四个 builder tests、全部英文/CJK与句式审计和八个精确文案例外反例。`VERIFIED_EXIT_CODE=0`、`PROTECTED_RESTORE=SHA256_MATCH`。

最初 sandbox runner 卡在 licensing，未计为 RED。原生检查确认 task-owned Unity PID 35300 与对应 wrappers 后停止该卡住进程，等 finally 恢复后重跑。此前一次原生启动因项目仍被旧进程占用没有产生结果，亦不计为测试。没有并发运行两套有效 Unity 测试。

## 英文审计的必要兼容

获父代理明确授权，把 `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs` 纳入 commit allowlist。这超出 brief 原文件列表，但不修改生产文案、不豁免整个场景/类型。只对 Bootstrap/Overlay 的精确 scene path + hierarchy path + 完整文案建立八项 allowlist；`Preparing Tutorial`、`Loading the fixed EVA lesson…` 来自 Task 5；`Win the Battle` 与初始正文来自共享 director；`Retry Step`、`Restart Tutorial`、`Exit to Main Menu`、`Play Again` 来自 Task 6 的固定 caption。每项证明 copy 加 ` Now`、路径加 `/Injected`、换 Main Menu scene 均不豁免。独立英文/CJK检查始终保留。

另按明确授权，只在旧 `UANetworkBootstrapTests` 的实际 EditorBuildSettings 断言增加 Tutorial path，不修改其余 runtime fixture。

## 两次生成 SHA256

brief 命令入口已执行；`Tools/RunUnityEditor.ps1` 在本环境原生子脚本返回但未产生 executeMethod 日志，因此采用 native `Start-Process -Wait` 等价调用同一 Unity/executeMethod，并保留完整文件日志。最终命令参数：

```text
D:\Unity\6000.3.9f1\Editor\Unity.exe -batchmode -nographics -projectPath C:\Users\Inori\Unity\FYP -executeMethod FYP.UA.Editor.UATutorialSceneBuilder.BuildTwiceAndValidate -quit -logFile C:\Users\Inori\Unity\FYP\tmp\task7-builder-final.log
```

最终 `UNITY_EXIT_CODE=0`；`tmp/task7-builder-final.log` 明确包含 `UA Tutorial repeated build and validation passed.`。第一轮/第二轮如下，每项字节完全相等：

| 文件 | 第一轮 SHA256 | 第二轮 SHA256 |
|---|---|---|
| Tutorial Bootstrap | 88E8E942B6F2D770E3A078CA86E1D274EFFE5BF85C5B46D747A8764AD03C27B3 | 88E8E942B6F2D770E3A078CA86E1D274EFFE5BF85C5B46D747A8764AD03C27B3 |
| Main Menu | B57021181AB95407615CBB6DB89B0301199A86E55D78BCABC489640CB8C1FE88 | B57021181AB95407615CBB6DB89B0301199A86E55D78BCABC489640CB8C1FE88 |
| Battle Zone | 61A6F3EF56B7B2AC7C56F29CB909D39077D86CC251E8CFE934604325A47050E2 | 61A6F3EF56B7B2AC7C56F29CB909D39077D86CC251E8CFE934604325A47050E2 |
| EditorBuildSettings | C14F3D1FDE982706CAACA3401F604D4A43D0B8C3EE60F1DF5E8F943DF80B725A | C14F3D1FDE982706CAACA3401F604D4A43D0B8C3EE60F1DF5E8F943DF80B725A |

## 最终完整验证、保护、自审与提交

此节将在最终 runner 完成后填入实际结果、恢复审计与 commit；当前文件为 tmp draft，不会提交。