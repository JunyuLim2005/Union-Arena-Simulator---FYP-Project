# Task 5 — 主菜单与教程引导

状态：DONE。提交为 `a1c517db5776ca215df67f6f6879d3bac6eadebc`（`feat: add tutorial menu and bootstrap flow`）。最终 Networking 为 982/982 GREEN，owner 定向测试为 11/11 GREEN，Editor 定向测试 XML 为 7/7。完整 EditMode 中的场景生成与几何差异限制详见下文。

## 范围与实现

- 在 `codex/public-network` 原地工作，基线为 `731409c7659b5343b548533636a6ce3c44387953`；未切换分支或工作树，未使用 `dotnet build`。
- 完整阅读 Task 5 任务说明，保留并审查接手时已有的未提交实现，通过先写失败测试的方式进行最小修复，没有重写已有实现。
- 主菜单现在提供 `TutorialSceneName == "UA Tutorial Bootstrap"`，要求并绑定第六个按钮，沿用现有样式，将六个按钮放在指定位置 `230, 150, 70, -10, -90, -170`。
- 共享构建顺序在 Settings 之后、网络场景之前加入 `Assets/Scenes/UA/UA Tutorial Bootstrap.unity`。已更新所有受影响的独立顺序预期断言。原先的七场景断言现在先显式执行构建，再验证八个已启用场景的完整路径，不再依赖其他测试的执行先后顺序。
- 引导 UI 提供准备、失败和返回 API，精确文案为 `Preparing Tutorial`、`Loading the fixed EVA lesson…`、`Tutorial could not be prepared.` 和 `Back`。
- 运行时加载限制策略和牌组，使用 `DeckValidator` 验证，排列双方 EVA 牌组，调用 `MatchSetupEngine.CreateOrdered`，再通过 `MatchCommandProcessor` 依次提交座位 0 的 Keep、座位 1 的 Keep，以及座位 0 的 `DecideExtraDraw(false)`。有序初始化从 revision 0 开始，在三条命令获准后达到 revision 3。没有通过直接修改 MatchState、Hand 或 Life 来替代处理器命令。
- 加载 Battle 时，将真实的 presenter、input 和 effect 组件绑定到 Task 4 Host，并禁用场景中的原有权威控制组件。Restart 释放旧 Host，以同样的固定开局创建新的 MatchState 和对局标识。Exit 退订事件、释放资源、销毁 owner 并加载主菜单；该操作具有幂等性，且会阻止延迟执行的 Start 或 Restart 再次加载 Battle。
- 准备阶段清除旧状态；Battle 绑定不完整时，先清除已释放的 Host 引用并禁用内存权威控制，再返回失败。
- 已修复审查发现的生产生命周期问题：引导场景中的 `UACardDatabase` MonoBehaviour 可能在场景卸载时被销毁。Restart 现在复用已经验证的纯牌组和限制策略数据，只在三条初始化命令全部成功后缓存这些数据，并且每次仍重新验证、创建有序状态。注入的工厂始终优先于缓存，即使工厂返回 null 也不会回退到缓存。
- owner 测试通过 `Type.GetType("UATutorialBootstrapRuntimeOwner, Assembly-CSharp", true)` 定位预定义程序集中的类型，并通过反射调用测试配置。没有新增 asmdef 循环引用。
- 未创建 Tutorial 场景占位文件或层级。Overlay 事件绑定属于 Task 6；场景生成和构建设置持久化属于 Task 7。Task 5 提供公开的 Restart、Exit 方法，以及引导 UI 的 Back 绑定。

## 测试运行器及实际 RED/GREEN 证据

所有 Unity 测试均使用原生 Windows PowerShell 和 Unity 6000.3.9f1。`tmp/task5-bounded-tests.ps1` 启动现有的 `Tools/RunUnityTests.ps1`，执行明确的超时限制，将新生成的 XML 保存到 `tmp`，并在 `finally` 中恢复受保护文件。定向测试使用同一运行器的临时 UTF-8 副本，仅增加 `-testFilter` 参数及传参；未修改受版本控制的运行器。临时脚本、XML 和日志均未暂存。

1. 第一次完整 RED 尝试：

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task5-bounded-tests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase red
   ```

   最初的包装脚本设置了 360 秒上限。达到上限时，已有的 Battle 动画测试仍在执行；脚本终止了本任务启动的 Unity 和运行器，并恢复文件。精确错误为 `Task 5 PlayMode runner exceeded 360 seconds.`。此次未生成 XML，不计为行为测试的 RED 证据。日志为 `Logs/UnityTests-PlayMode-20261029T103510598Z.log`。

2. 生命周期行为测试的 RED：

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task5-bounded-tests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase focused-red-final -TestFilter UATutorialBootstrapRuntimeOwnerTests -TimeoutSeconds 240
   ```

   XML 为 `tmp/task5-focused-red-final-PlayMode.xml`；共 10 项，通过 7 项，失败 3 项；原生运行器退出码为 2。失败项目精确如下：
   - `StartAfterExitDoesNotPrepareOrLoadBattle`：意外额外加载了 `UA Battle Zone`。
   - `RestartFailureClearsPreviousSetupAndHost`：旧 MatchState 仍被保留。
   - `MissingBattlePresentersDisableAuthorityAndClearDisposedHost`：已释放的 Host 仍被引用。

   最小修复后达到 10/10 GREEN（`tmp/task5-focused-green-PlayMode.xml`，原生运行器退出码为 0）。接手时的合成牌组夹具还缺少第二张 EVA105，而玩家 1 的固定前缀需要两张；此前 XML 中的两项初始化失败来自无效的夹具数据，并非生产牌组排序缺陷。

3. 使用真实生产资源验证数据库生命周期问题的 RED：

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task5-bounded-tests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase database-red -TestFilter RestartUsesValidatedProductionDeckAfterBootstrapDatabaseIsDestroyed -TimeoutSeconds 240
   ```

   XML 为 `tmp/task5-database-red-PlayMode.xml`；共 1 项，通过 0 项，失败 1 项；原生运行器退出码为 2。使用真实 EVA JSON、Resources 中的真实限制策略和真实数据库进行首次准备成功。销毁数据库后重启，未发生第二次 Battle 加载；输出为 `Tutorial could not be prepared: Value cannot be null. Parameter name: database`。

4. 缓存修复后，引导与 owner 测试的最终 GREEN：

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task5-bounded-tests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase final-focused-green -TestFilter UATutorialBootstrapRuntimeOwnerTests -TimeoutSeconds 240
   ```

   XML 为 `tmp/task5-final-focused-green-PlayMode.xml`；11/11 通过，无失败或跳过，原生运行器退出码为 0。日志为 `Logs/UnityTests-PlayMode-20261029T105413823Z.log`。覆盖精确 UI 文案及 Back 绑定、有序开局、无效或缺失资源、真实 Battle 权威控制接管、重启和退出时的释放，以及生产数据库销毁后的重启（新对象、新对局标识、revision 3、相同的初始 Hand 和 Life、牌堆顶为 EVA085）。

5. 通过有时限包装脚本运行要求的完整 EditMode 命令：

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task5-bounded-tests.ps1 -Platform EditMode -Phase green -TimeoutSeconds 900
   # Inner command:
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode
   ```

   XML 为 `tmp/task5-green-EditMode.xml`；共 1116 项，通过 1110 项，失败 6 项；原生运行器退出码为 2。日志为 `Logs/UnityTests-EditMode-20261029T104621812Z.log`。
   - 既有受保护 Battle 几何差异基线：`BattleSceneMatchesLocalMainExceptUiText`、`BattleWiringPassPreservesAuthoredLocalMainUi`（预期为 `y: -70`，受保护场景实际为 `y: -55`）。
   - 依赖 Task 7 的项目，精确错误为 `Required scene asset is missing: Assets/Scenes/UA/UA Tutorial Bootstrap.unity` 或 `Scene file not found`：`CurrentProjectPassesEveryCollectedInvariant`、`AllRuntimeSceneUiCopyIsEnglishExceptCardEffectBodies`、`EveryActualSceneOwnedUiStringUsesSentenceCase`。
   - `CurrentBuildSettingsContainOnlySevenEnabledScenes` 是遗漏更新的旧断言（预期 7，实际 8）。随后已改为先显式构建，再验证精确的八场景顺序；见下方最终定向结果。此项仅修改测试后，没有再次运行完整 EditMode，因此不推断或宣称得到 1111/1116。

6. 最终菜单与构建顺序定向验证：

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task5-bounded-tests.ps1 -Platform EditMode -Phase final-focused-green -TestFilter 'UAMainMenuSceneBuilderTests;BuiltBootstrapUsesOnlyEightEnabledScenes' -TimeoutSeconds 300
   ```

   XML 为 `tmp/task5-final-focused-green-EditMode.xml`；7/7 通过，无失败或跳过。日志为 `Logs/UnityTests-EditMode-20261029T105518828Z.log`。Unity 记录正常关闭并退出，但现有运行器的内部 PowerShell 仍与其 conhost 一起等待，此时已无 Unity 进程。保存新生成的 XML 并确认精确的任务进程命令行后，仅停止本任务拥有的运行器 PID 32924 和 conhost 35948。包装脚本观测到退出码 -1。这是 XML 测试通过、运行器关闭阶段受限的结果，不宣称运行器正常退出。

7. 生产实现修复后的第一次完整 Networking 验证：

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task5-bounded-tests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase final-green -TimeoutSeconds 900
   # Inner command:
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
   ```

   XML 为 `tmp/task5-final-green-PlayMode.xml`；共 982 项，通过 978 项，失败 4 项；原生运行器退出码为 2。日志为 `Logs/UnityTests-PlayMode-20261029T110006685Z.log`。
   - 既有的 `UACombatAnimationTests.RetirementWithoutOutsideAnchorUsesTimedEdgeFlight` 在第 63 行的定时 `RETIRE!` 可见性断言失败。未修改动画源码或测试。
   - 两个新增绑定测试与此前测试遗留、仍加载着的真实 `UA Battle Zone` 冲突（`Scene with name "UA Battle Zone" already exists`）。真实资源用例也遇到该场景残留的数据库单例，导致新创建的数据库未初始化，首次牌组验证失败。这些属于夹具隔离缺陷；同样的 11 项测试此前定向运行已经通过。
   - 增加 `[UnitySetUp]`：创建唯一命名的空内存场景，将其设为活动场景，等待卸载此前的 `UA Battle Zone` 以及本夹具先前创建的场景。这样在每项测试前清除遗留 Battle 和数据库。没有生成场景资源或层级占位文件，生产代码未变。
   - 第一次隔离尝试卸载了全部场景，其中包括 Unity 测试运行器所在的 InitTestScene，导致停滞且没有结果。停止本任务拥有的 Unity 进程后，将清理收窄到上述两个明确的场景名称范围；该次中止不计为通过。审查者也独立发现了相同的运行器生命周期问题。日志为 `Logs/UnityTests-PlayMode-20261029T110906849Z.log`。
   - 收窄清理范围后的定向验证：

     ```powershell
     powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task5-bounded-tests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase isolated-final-focused-green -TestFilter 'UATutorialBootstrapRuntimeOwnerTests;RetirementWithoutOutsideAnchorUsesTimedEdgeFlight' -TimeoutSeconds 240
     ```

     XML 为 `tmp/task5-isolated-final-focused-green-PlayMode.xml`；共 12 项，通过 11 项，失败 1 项；原生运行器退出码为 2。收窄初始化范围后，11 项 Tutorial Bootstrap 测试全部通过。未修改的 Retirement 测试独立运行时，在另一个时间点断言失败（`Expected: less than 32.1297417f; But was: 57.7578087f`）。Tutorial owner 测试在此后才执行；该退场动画场景未涉及 Tutorial owner。未修改动画生产代码或测试。最终完整结果见第 9 步。

8. 隔离修复后的完整重跑：

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task5-bounded-tests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase isolated-final-full -TimeoutSeconds 900
   ```

   XML 为 `tmp/task5-isolated-final-full-PlayMode.xml`；共 982 项，通过 981 项，失败 1 项；原生运行器退出码为 2。本轮 Retirement 通过。唯一失败为 `MissingDeckDoesNotLoadBattle` 的 SetUp（`Scene to unload is invalid`）：此前模拟 Battle 的卸载只等待了一帧，尚未完成；场景快照中的句柄在等待过程中失效。没有将此问题视为可忽略基线。已修复夹具：清理前重新检查 `IsValid()/isLoaded`，并保存、等待每个模拟 Battle 卸载的 AsyncOperation，不再仅等待一帧。生产代码未变。

   定向验证：

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task5-bounded-tests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase await-unload-focused-green -TestFilter UATutorialBootstrapRuntimeOwnerTests -TimeoutSeconds 240
   ```

   XML 为 `tmp/task5-await-unload-focused-green-PlayMode.xml`；11/11 通过，原生运行器退出码为 0。最终完整结果见第 9 步。

9. 针对精确暂存源码的最终完整 Networking GREEN：

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tmp\task5-bounded-tests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests -Phase verified-final-full -TimeoutSeconds 900
   # Inner command:
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
   ```

   XML 为 `tmp/task5-verified-final-full-PlayMode.xml`；共 982 项，通过 982 项，失败 0 项，跳过 0 项。原生运行器退出码为 0，输出 `Unity PlayMode tests passed: 982`。日志为 `Logs/UnityTests-PlayMode-20261029T112626428Z.log`。所有 Tutorial owner、Host 测试及此前间歇失败的 Retirement 断言，均在本次完整程序集运行中通过。

## 审查与范围核对

- 按任务说明自审菜单常量、绑定、数量、位置、共享构建顺序、失败文案、真实有序初始化、真实处理器命令、程序集边界及 owner 的所有生命周期路径。
- 独立只读审查发现数据库生命周期风险；先新增使用真实资源的失败回归测试，再修复。复审检查了最终源码和 11/11 XML，未发现剩余可操作问题。审查者未修改文件，也未并行运行 Unity。
- 提交白名单精确包含 13 个源码、测试和 meta 路径，记录于 `tmp/task5-source-scope.txt`。场景、Build Settings、TestResults XML、临时证据及 `.superpowers` 工作流文件均不属于此次提交范围。
- 范围内及暂存区空白检查均通过。最终暂存区精确包含白名单中的 13 个源码、测试和 meta 路径，不包含禁止提交的场景、设置、XML、tmp 或工作流路径；暂存源码与测试过的工作树一致。等待异步清理完成的修正也通过独立复审，未发现剩余可操作问题。

## 保护文件与清理证据

运行测试前，验证了 `tmp/task5-protected-backup/manifest.json` 中的五个耐久备份，按精确字节恢复并核对 SHA-256。另将全部 52 个受版本控制的 `.unity` 文件记录到 `tmp/task5-salvage-scenes/manifest.json`；有时限包装脚本在每次运行结束后恢复这些场景和五个耐久备份项。

耐久备份的预期哈希：

| 受保护路径 | SHA-256 |
| --- | --- |
| `Assets/Scenes/UA/UA Main Menu.unity` | `8E396C283A41F8C11DB3D69B06B431E7EE63F6C2EE07329CAFDE68C31AF77832` |
| `Assets/Scenes/UA/UA Battle Zone.unity` | `161604B0FC401E5F4E9954616468F605B93C0B9EC03F2BF5278306C3D55F3D59` |
| `ProjectSettings/EditorBuildSettings.asset` | `3F45ED9BD186E68D7DEA290A4138D56408E29160D7A0C105B697BC0137B872CF` |
| `TestResults-EditMode.xml` | `519B74F6B5138EEE72D1403555D0E1BD1237D5884DD08B82F48AA58CEA64F86D` |
| `TestResults-PlayMode.xml` | `9B3A97B8284D1F1C9FE81414DD09B7C2FF3D6D749B2A891EE0F601603738636F` |

完整 EditMode 在执行 Addressables 发布器测试期间，也修改了 `Assets/AddressableAssetsData/AddressableAssetSettings.asset`（最后写入时间为 18:51:00）。Task 5 开始时及救援接手时的状态记录都表明该精确文件原先没有修改；父代理确认存在耐久基线证据。已非破坏性保存完整文件和 diff，分别为 `tmp/task5-editor-addressable-drift.asset` 和 `.patch`。保存副本的 SHA-256 为 `ADFADBC748863955DDE7ACBAEB0ECFBF14F21D23501F192FB1AC7E5683F66C3F`；`m_GroupAssets` 之外的所有文本均与 HEAD 相同。最初恢复命令因证据不足被自动审批拒绝。收集起点证据、核对当前文件与备份哈希并检查差异边界后，该精确恢复操作获准并成功执行：

```powershell
git restore --source=HEAD --worktree -- Assets/AddressableAssetsData/AddressableAssetSettings.asset
git diff --exit-code -- Assets/AddressableAssetsData/AddressableAssetSettings.asset
```

没有重置其他源码；该文件状态干净。最初被拒绝的命令未执行。

最终独立核对时间为 2026-10-29 19:32:54 +08:00：五个耐久备份目标的 SHA-256 均与预期一致，且通过 `StructuralEqualityComparer` 与备份进行字节比较，全部相等；52 个受版本控制场景的哈希均与运行前快照一致。证据为 `tmp/task5-protection-final.json`。新生成的验证 XML 保留在 `tmp`；根目录 TestResults 文件按要求保留原始字节。未创建或暂存场景占位文件。

只删除了两次被终止的本任务 Unity 运行所生成的四个未跟踪文件：`InitTestScenefd4392f7-394b-445d-a613-19ff77f4d7ba` 和 `InitTestScenefe862df5-9fd2-4c62-bc88-d73927e2278a` 各自的 `.unity`、`.unity.meta` 文件。初始状态中不存在这些文件，任务日志记录了它们的生成过程；未删除任何受版本控制的场景。

恢复后的 Addressables 工作文件，其规范化 Git blob 为 `e97c91665400608bf9f20f61b3452c873b252535`，与 `HEAD:Assets/AddressableAssetsData/AddressableAssetSettings.asset` 完全一致。随后只刷新了 stat 元数据；该文件未暂存，也未保留任何手工编写的设置变化。

## 提交

`a1c517db5776ca215df67f6f6879d3bac6eadebc` — `feat: add tutorial menu and bootstrap flow`

精确提交 13 个源码、测试和 meta 文件，新增 708 行、删除 13 行。未提交场景、ProjectSettings、TestResults XML、tmp 或 `.superpowers` 文件。未执行分支切换、场景占位文件生成、`dotnet build`、合并、推送或 PR 操作。

提交后于 19:36:46 +08:00 核对：提交路径与 13 个源码白名单精确一致；暂存区为空；所有 Task 5 源码路径干净；已提交变更的空白检查通过；五个耐久备份目标哈希仍全部吻合；Addressables、ProjectSettings 和 TestResults 状态干净；没有遗留未跟踪的 InitTestScene 文件。

## 后续集成边界

Task 6 的 Overlay 控件，以及 Task 7 的真实 Tutorial 场景和序列化层级，不属于本次提交。在 Task 7 创建真实场景前，整个项目的场景验证器无法全部通过；未生成占位文件来掩盖这一点。Windows Player 中的教程实机验收留待后续功能验收任务完成。

Task 7 真正生成新场景和构建顺序时，还应将 `UANetworkBootstrapTests.BuiltSceneHasOneOwnerAndExactSettings` 对实际持久化 Build Settings 的断言，从七条路径更新为八条。在 Task 5 期间，该断言有意继续匹配受保护的七场景产物。

