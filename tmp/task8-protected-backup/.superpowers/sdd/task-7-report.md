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

最终完整 EditMode：`tmp/task7-final-full-EditMode.xml`、`Logs/UnityTests-EditMode-20261029T165452568Z.log`，**1143 total / 1141 passed / 2 failed / 0 skipped**。所有 Task 7 新增用例、CurrentProject、实际场景英文/CJK/句式审计均通过，之前三项 Tutorial scene missing 相关失败全部消除。没有称完整套件全绿。

仅剩两项与最初 RED 完全相同的基线失败：

```text
FYP.UA.EditorTests.UANetworkSceneBuilderTests.BattleSceneMatchesLocalMainExceptUiText
Original Battle UI geometry must match local main.
Expected string length 51374 but was 51368. Strings differ at index 4047.
Expected: "..._AnchoredPosition: {x: 7, y: -70}|  m_SizeDelta: {x: 100, ..."
But was:  "..._AnchoredPosition: {x: 7, y: -55}|  m_SizeDelta: {x: 100, ..."

FYP.UA.EditorTests.UANetworkSceneBuilderTests.BattleWiringPassPreservesAuthoredLocalMainUi
Expected string length 51374 but was 51368. Strings differ at index 4047.
Expected: "..._AnchoredPosition: {x: 7, y: -70}|  m_SizeDelta: {x: 100, ..."
But was:  "..._AnchoredPosition: {x: 7, y: -55}|  m_SizeDelta: {x: 100, ..."
```

没有修改上述测试或既有 Battle 几何去掩盖失败。对原始/生成 Battle YAML 按对象 fileID 逐项比较：`REMOVED_DOCS=`（空），唯一改变的既有对象为 `418874358`（Canvas RectTransform），只新增 Overlay child ref；所有其余既有对象内容不变。Git 大段 diff 来自新对象按 fileID 穿插排布，不代表删除旧 Battle UI。

最终必要 Networking focused：`tmp/task7-final-networking-PlayMode.xml`、`Logs/UnityTests-PlayMode-20261029T170547363Z.log`，**180 total / 180 passed / 0 failed / 0 skipped**。其中 UANetworkBootstrapTests 152、Tutorial owner 11、Tutorial UI 15、实际 Battle scene wiring 1、production network binding 禁用 in-memory host 1。覆盖修正的实际八场景断言、LAN/Online cleanup、普通 Battle/in-memory 装配。没有运行 dotnet build。最终 focused/full/PlayMode 后没有修改源码或测试。

最终命令：

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task7-bounded-tests.ps1' -Platform EditMode -Phase final-focused-green -TestFilter 'FYP.UA.Tests.EditMode.UAEnglishUiAuditTests|FYP.UA.EditorTests.UATutorialSceneBuilderTests|FYP.UA.EditorTests.UANetworkBuildVerifierTests' -TimeoutSeconds 600
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task7-bounded-tests.ps1' -Platform EditMode -Phase final-full -TimeoutSeconds 900
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task7-bounded-tests.ps1' -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase final-networking -TestFilter 'FYP.UA.Networking.Tests.UATutorialBootstrapRuntimeOwnerTests|FYP.UA.Networking.Tests.UATutorialOverlayUITests|FYP.UA.Networking.Tests.UANetworkBootstrapTests|SceneHasAuthoritativePresentationWiringAndNoMissingScripts|ProductionBattleBindingUsesCoordinatorAndDisablesInMemoryHost' -TimeoutSeconds 600
```

原始耐久保护备份 `tmp/task7-protected/manifest.json` 初始 2903 项，包括所有 scene/meta、ProjectSettings、Addressables、workflow 与根 XML。测试期间发现 initially-clean 的 NotoSansJP TMP 动态字体被 Unity 写入，只将此 unrelated font 精确恢复 HEAD checkout 内容并补入保护，最终原始清单 2904 项。生成后的保护清单 `tmp/task7-generated-protected/manifest.json` 为 2906 项，保留授权生成结果后供测试 finally 恢复。既有 tmp 证据未改，所有本任务 runner/log/backup 使用 `task7-*` 独立名称。

最终 runner 已全部退出，finally 均 `PROTECTED_RESTORE=SHA256_MATCH`。正式报告写入前的 `tmp/task7-final-audit.txt`：

```text
ORIGINAL_MANIFEST_COUNT=2904
ORIGINAL_UNRELATED_DIFFERENCES=0
GENERATED_MANIFEST_COUNT=2906
GENERATED_DIFFERENCES=0
NEW_PROTECTED_FILES=2
C:\Users\Inori\Unity\FYP\Assets\Scenes\UA\UA Tutorial Bootstrap.unity
C:\Users\Inori\Unity\FYP\Assets\Scenes\UA\UA Tutorial Bootstrap.unity.meta
```

根 XML 恢复为原始 SHA256：EditMode `519B74F6B5138EEE72D1403555D0E1BD1237D5884DD08B82F48AA58CEA64F86D`；PlayMode `9B3A97B8284D1F1C9FE81414DD09B7C2FF3D6D749B2A891EE0F601603738636F`。最终生成文件 hash 与两次 builder 日志相同。没有其他场景、Addressables、ProjectSettings 或字体漂移。

自审逐项检查了 refs、精确 caption、默认 preparing/inactive/按钮隐藏、四 blocker 唯一、focus/decorative raycast、shared coach/semantic modals、resolver 绑定、实际 GUID/八场景顺序、双构建字节幂等、无动态 runtime hierarchy/规则复制，以及普通模式隔离。新增 UI 全英文，英文/CJK 审计通过。

全局 `git diff --check` 的既有 workflow 空行问题位于 `.superpowers/sdd/task-4-brief.md:116`、`task-5-report.md:177`、`task-7-brief.md:89`；这些原始 dirty 文件按哈希保留。对全部授权文件的 scoped `git diff --check` 返回 0，`git diff --cached --check` 通过。`tmp/task7-staged-scope.txt` 与 `tmp/task7-commit-allowlist.txt` 逐一匹配，输出 `ALLOWLIST_MATCH=TRUE FILE_COUNT=13`。提交范围为 builder/verifier source/tests/metas、Tutorial/Main Menu/Battle scenes、Tutorial scene meta、EditorBuildSettings，以及已授权的旧 Bootstrap 八场景断言与英文审计精确例外。没有 stage report/brief/progress/tmp/XML/Addressables/font/其他 scene。

剩余 concern 仅为上述两项既有 Battle 几何基线失败；Task 7 没有新的已知未完成 authoring/verifier 缺陷。

## Commit 与提交后审计

Commit：`a6572265ef782af83caf96d34db487b580aae908`，`feat: build and verify tutorial scenes`。13 files / 6794 insertions / 1476 deletions。提交后的 diff-tree 与 allowlist 再次逐项匹配，index 为空，Assets/ProjectSettings/根 XML 工作区相对提交 clean。正式报告自身为明确授权的唯一 workflow 更新；排除本报告后原始 unrelated differences=0、generated differences=0，详见 `tmp/task7-postcommit-audit.txt`。未在最终测试后修改源码或测试，未提交 report/tmp/XML/其他 scene。

## 独立 review Important 修复：目标身份与 raycast gate

独立 review 提出两项 Important。使用 receiving-code-review 核对既有 verifier 与真实 Battle hierarchy 后确认成立：原 `phaseBar/nextPhaseButton` 只验证名称及位于 Overlay 外，能接受同 Canvas 假目标；blocker 未检查 `Image.enabled`，普通 coach 子 Graphic 和 Overlay root Graphic 也能漏过 raycast gate。

此次仅修改 `Assets/Script/Editor/UANetworkBuildVerifier.cs` 与 `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`，不修改 builder、scene、runtime、BuildSettings 或其他测试。开始前重新记录 `tmp/task7-review-initial-status.txt` 与四文件 hash，并建立 **2907 项**新保护快照 `tmp/task7-review-protected-backup/manifest.json`，保留当前正式报告和全部已有状态。使用独立 `task7-review-*` wrapper/日志/备份，不复用旧报告状态的恢复清单。

先添加九项行为测试并运行真实 RED：四项为同 Canvas 同名假目标替换引用/仅重复名称（fake 置为首 sibling，保留 Overlay-last，确保暴露身份漏洞）；三项为 disabled blocker Image、coach 下额外 `raycastTarget=true` Image、Overlay root 额外 `raycastTarget=true` Image；两项证明合法 button root/child targetGraphic 应被接受。

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task7-review-bounded-tests.ps1' -Platform EditMode -Phase red -TestFilter 'TutorialTargetsRejectSameCanvasImpostorsAndDuplicateNames|TutorialRaycastGate' -TimeoutSeconds 600
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\tmp\task7-review-bounded-tests.ps1' -Platform EditMode -Phase green -TestFilter 'FYP.UA.EditorTests.UANetworkBuildVerifierTests|FYP.UA.EditorTests.UATutorialSceneBuilderTests' -TimeoutSeconds 900
```

RED：`tmp/task7-review-red-EditMode.xml`、`Logs/UnityTests-EditMode-20261029T171918553Z.log`，**9 total / 1 passed / 8 failed**。四项假目标/重复名和三项 raycast 破坏测试原始错误均为：

```text
Expected: <System.Reflection.TargetInvocationException>
But was:  null
```

原始合法 root targetGraphic 正例通过；合法 child targetGraphic 正例被原检查误拒，原始错误：

```text
System.InvalidOperationException: Tutorial control requires exact English copy, hierarchy and initial visibility: continueButton
```

观察 RED 后才修改生产 verifier。规范目标必须从传入 roots 的唯一 Canvas 解析 `Root_Horizontal_Layout/Right_Battle_Field/Phase Section` 与其 `Switch Phase Button`；要求 RectTransform、有效且相同 scene、roots 中对应名称恰好一个、canonical 与 resolver ref identity 相等。重复同名也拒绝。

四 blocker Image 必须 `enabled && raycastTarget`。构建允许 raycast 的 Graphic 集合，只包含四 blocker Image 与六 control Button 的 `targetGraphic`。control targetGraphic 必须 enabled、raycastTarget=true，且最近的 Button 祖先必须是该 Button 本身，因此 root/child targetGraphic 均合法，其他装饰 Graphic 不会借用 Button 豁免。遍历整个 Overlay（含 inactive children）所有 Graphic，其他任何 `raycastTarget=true` 均拒绝。没有更改运行时 Spotlight 或按钮行为。

GREEN：`tmp/task7-review-green-EditMode.xml`、`Logs/UnityTests-EditMode-20261029T172058907Z.log`，**111 total / 111 passed / 0 failed / 0 skipped**，覆盖整个 `UANetworkBuildVerifierTests` 与 `UATutorialSceneBuilderTests`，包含 `CurrentProjectPassesEveryCollectedInvariant` 实际文件验证、所有旧失败关闭用例和九个新增反例/正例。`VERIFIED_EXIT_CODE=0`、`PROTECTED_RESTORE=SHA256_MATCH`。此次不改 scene/runtime，按父代理指示不重跑 Networking；上节 Networking 180/180 的结果保留，不冒充本轮新运行。

GREEN 后通过 native Unity 再执行 unchanged `FYP.UA.Editor.UATutorialSceneBuilder.BuildTwiceAndValidate`，日志 `tmp/task7-review-builder.log`，**UNITY_EXIT_CODE=0**，包含 `UA Tutorial repeated build and validation passed.`。四文件两轮 SHA256 均相等，且与上节最终表的四个完整 hash 完全一致；Tutorial `88E8E942...27B3`、Main Menu `B5702118...FE88`、Battle `61A6F3EF...50E2`、BuildSettings `C14F3D1F...725A`。没有 scene/runtime 持久化变化。

本轮自审确认：同 Canvas 假目标不能靠名字通过，重复 canonical 名也拒绝；所有实际 refs 保留；disabled blocker 与任意额外 coach/Overlay Graphic 拦截均失败；两个合法 button Graphic 正例都通过。`tmp/task7-review-final-audit.txt`：`PROTECTED_COUNT=2907`、`RESTORED_AFTER_BUILDER=0`、`DIFFERENCES=0`、`DOUBLE_HASH_UNCHANGED=TRUE`；scene/runtime/settings/XML diff exit=0。源码与测试在 GREEN 后未再改动。

只 stage 上述两个文件，allowlist 逐项匹配，`git diff --cached --check` 通过后提交：**`34ad9f979ec7ea693f215580fda2884cbd9ad49f`**，`fix: harden tutorial build verification`，2 files / 84 insertions / 4 deletions。提交后 index 为空，Assets/ProjectSettings/根 XML clean。最后才追加本报告；report/tmp/XML/scene/runtime/其他文件均未提交。原完整 EditMode 的两项既有几何基线 concern 不变，本轮没有修改其断言或几何。