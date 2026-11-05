# Task 2 实施报告：Tutorial Step Model and Player Command Gate

状态：完成。基线 `02bce9c1`；在现有 `codex/public-network` 原地实施，没有创建或切换分支／worktree。

提交：`4dbf8d448afb5cdb35434a7c3b0410a5f93e8002` — `feat: add tutorial lesson director`。

## 变更文件

仅以下六个文件进入提交：

1. `Assets/Script/Network/Domain/Tutorial/UATutorialStep.cs`
2. `Assets/Script/Network/Domain/Tutorial/UATutorialStep.cs.meta`
3. `Assets/Script/Network/Domain/Tutorial/UATutorialDirector.cs`
4. `Assets/Script/Network/Domain/Tutorial/UATutorialDirector.cs.meta`
5. `Assets/Tests/EditMode/UATutorialDirectorTests.cs`
6. `Assets/Tests/EditMode/UATutorialDirectorTests.cs.meta`

全部为新增文件，共 727 行。Unity 自动生成三个相邻 `.cs.meta`，均已提交。未修改共享 test runner、规则引擎、牌组资源、场景或其他生产文件。

## 实现与契约

- 添加 brief 中完整且同序的 `UATutorialStep`、`UATutorialTargetKind` 枚举。
- 添加只读、构造赋值的 `UATutorialViewState` 和 `UATutorialCommandDecision`。
- 按父控制器明确确认的修订，view 构造函数保留原有 12 参数调用方式，并在最后添加可选参数 `string feedback = ""`；增加只读 `Feedback`，解决 brief 的示例测试使用 `View.Feedback` 而原构造签名未包含该属性的矛盾。
- Director 默认从 `BoardOverview` 开始，提供内部 initial-step 构造函数及全部指定公共方法／属性。
- 所有标题、正文、默认错误反馈、hint 使用 brief 的英文原文，内部步骤准确映射至八节课；Complete 显示 `Tutorial Complete`。
- Gate 仅匹配课程要求的命令形态、实例、区域、phase 和选择会话；不重新计算 AP 支付、能源门槛、BP、Attack、Block 或 Trigger 合法性。
- `PlayFirstEnergy` / `PlaySecondEnergy` 允许 Move→Main 的 Advance／明确 Main 选择；`PlayerAttack` 允许 Main→Attack 的 Advance／明确 Attack 选择。两个结束回合入口只接受 `SelectPhaseCommand(UAPhase.End)`，不允许以 generic Advance 绕行额外阶段。
- 第二回合 Movement 允许自动拒绝 local Extra Draw，然后仅允许指定第一张 069 从 Energy 移到 Front，禁止多卡移动与 replacement。
- 本地攻击使用指定 Front 069；Life 选择要求当前 session、恰好一个候选，并严格匹配第一个 opaque candidate token。Director 不查询隐藏对手 Life 的 definition id。
- OpponentDirectAttack 只允许 No Block；OpponentBlockAttack 先允许 BeginBlockSelection，再允许指定本地 069 DeclareBlock。
- `ObserveAcceptedSnapshot` 才能推进课程。包括首张能源 Main/AP=0，第二张能源 Main/AP=1，实际回合交接、移区、Life=6、两张 074 在手、Trigger/session/Attack End 稳定及指定 blocker 已在 Outside。
- `NotifyRejected` 不推进；第三次连续拒绝显示 recovery。Retry 清除计数／反馈，不回滚 MatchState。接受的 snapshot 也会中断拒绝连续计数。
- 仅缓存 snapshot 和课程目标 instance；不写 MatchState，不提交战斗命令。

## 已确认的规格澄清与实际规则流程

实施前向父控制器询问并确认全部主要转换条件。进一步发现并确认两处原计划示例与真实规则不符：

1. `UAAttackEngine` 在 DeclareAttack 后立即打开 `SelectingInitialLife`。真实顺序必须是 DeclareAttack → 攻击方 SelectLifeCards → 防守方 PassBlock／BeginBlockSelection。原 Task 3 片段先 PassBlock 后 SelectLife 不合法。测试遵循真实顺序，父控制器已确认并负责传递给后续任务。
2. 对手第一回合 EVA-074 的真实 OnPlayed 会打开 optional `eva.074.on-play.top`。必须通过 `CancelOptionalChoiceCommand(session.Id)` 合法取消后再打 069；不能直接清理 session。此取消只添加于 Task 2 fixture，已告知父控制器，后续 Task 3 对手脚本必须包含同样命令。

此外，对手 Life 身份按 snapshot 隐私规则不可见；固定 ordered setup 将所需 069 放在首位，因此 gate 使用首个 opaque token。只有 host-side 对手脚本可以通过 MatchState 查询隐藏 Life 并映射 token。

## TDD 与验证环境

阅读并执行 `C:/Users/Inori/.codex/skills/test-driven-development/SKILL.md`；先创建测试，再运行缺失类型 RED，确认后才添加生产实现。失败调查遵循 systematic-debugging，完成前遵循 verification-before-completion；实现保持简单，没有新依赖或通用规则抽象。

所有 Unity 调用使用原生 Windows PowerShell：

```text
C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe
```

通过 sandbox escalation 运行以使用既有 Unity licensing 环境。没有更改共享 `Tools/RunUnityTests.ps1`。

### 全程序集 RED／最终 GREEN 的准确调用

本地临时 wrapper `Logs/Task2-Run.ps1` 内容：

```powershell
$ErrorActionPreference = 'Stop'
$PSDefaultParameterValues['Get-Content:Encoding'] = 'UTF8'
$taskResultPath = Join-Path (Get-Location) 'TestResults-EditMode.xml'
$taskResultBytes = [System.IO.File]::ReadAllBytes($taskResultPath)
try {
    & '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
    if (Test-Path -LiteralPath $taskResultPath) {
        [xml]$taskResults = Get-Content -Raw $taskResultPath
        Write-Output ('RESULT: total={0}, passed={1}, failed={2}' -f $taskResults.'test-run'.total,$taskResults.'test-run'.passed,$taskResults.'test-run'.failed)
        $taskResults.SelectNodes('//test-case[contains(@fullname,"UATutorialDirectorTests")]') | ForEach-Object {
            Write-Output ('{0}: {1}' -f $_.name,$_.result)
            if ($_.result -eq 'Failed') { Write-Output $_.failure.message }
        }
    }
} finally {
    [System.IO.File]::WriteAllBytes($taskResultPath, $taskResultBytes)
    Write-Output ('XML restored byte-identically: ' + [System.Linq.Enumerable]::SequenceEqual([byte[]]$taskResultBytes,[byte[]][System.IO.File]::ReadAllBytes($taskResultPath)))
}
```

在上述原生 PowerShell host 中执行：

```powershell
& '.\Logs\Task2-Run.ps1'
```

首次 RED：`Logs/UnityTests-EditMode-20261029T051452063Z.log`。

- CS0246：找不到 `UATutorialStep`／`UATutorialDirector`。
- CS0103：`UATutorialStep` 不存在。
- `Scripts have compiler errors.`
- `Application will terminate with return code 1`。
- 这是 brief 明确要求的 missing-type 编译 RED，并非测试拼写错误。没有在观察这些错误之前写生产实现。
- 此次终端 wrapper 没有及时返回；在确认 Unity 已记录编译失败后中断该 exec session（退出 1），手工从先前 bytes 备份恢复结果 XML，并验证原始 SHA256。没有杀掉无关 Unity 进程。

第一轮实现验证：`Logs/UnityTests-EditMode-20261029T051706348Z.log`。

- 598 total，597 passed，1 failed。
- 整段真实命令测试因尚未处理 EVA074 optional on-play session 而失败；后来添加上下文诊断定位为 action 10、seat 1、PlayCharacter，pending `eva.074.on-play.top`，`EffectSessionMismatch`。
- 保持生产规则不变；fixture 用 processor 提交合法 CancelOptionalChoice。

### 聚焦测试的准确命令

`Logs/Task2-Focused.ps1` 同样在原生 Windows PowerShell 中执行：

```powershell
& '.\Logs\Task2-Focused.ps1'
```

其 Unity 启动调用为：

```powershell
$taskArgs = '-batchmode -nographics -projectPath "C:\Users\Inori\Unity\FYP" -runTests -testPlatform EditMode -assemblyNames FYP.UA.MatchCore.Tests -testFilter FYP.UA.MatchCore.Tests.UATutorialDirectorTests -testResults "C:\Users\Inori\Unity\FYP\TestResults-EditMode.xml" -logFile "C:\Users\Inori\Unity\FYP\Logs\Task2-Focused.log"'
$taskProcess = Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList $taskArgs -Wait -PassThru -WindowStyle Hidden
```

wrapper 设置 scoped UTF8、保存 XML bytes、解析并输出失败 InnerText、将运行 XML 复制为 `Logs/Task2-Focused-Last.xml`，最后在 finally 中恢复原始 XML 并验证 bytes。聚焦 log 会覆盖，重要中间 XML 已复制为以下 ignored 本地证据：

- `Logs/Task2-PhaseGate-Red.xml`：23 total / 22 passed / 1 failed，严格 End generic-Advance 断言 expected false、actual true；随后限制 production gate。
- `Logs/Task2-OptionalSession-Red.xml`：23 / 22 / 1，带 action/seat/phase/session 的上述 EVA074 会话诊断；随后通过真实取消命令修正 fixture。
- `Logs/Task2-Initial-Green.xml`：23 / 23 / 0，真实八节课流程首次完整通过，Unity exit 0。
- `Logs/Task2-TargetBinding-Red.xml`：23 / 22 / 1，晚期 initial-step director 错把第二张 Energy 069 当攻击目标，expected true、actual false。
- `Logs/Task2-RecoveryAndBinding-Red.xml`：24 / 22 / 2，除目标绑定外，`AcceptedActionWithinStepBreaksTheRejectionStreak` 证明成功动作后错误计数尚未重置，expected false、actual true。

只在上述行为 RED 被观察后，才修正两个 self-review 问题：目标初始化先查 Front 再查 Energy；接受的 snapshot 调用 Retry 清除拒绝连续计数和反馈。

### 最终全程序集 GREEN

再次执行相同 `Logs/Task2-Run.ps1`，无生产／测试变更发生于该次成功之后。

最终 log：`Logs/UnityTests-EditMode-20261029T052325584Z.log`。

```text
Unity EditMode tests passed: 599
RESULT: total=599, passed=599, failed=0
XML restored byte-identically: True
```

命令退出 0。Unity log 第 1091 行：

```text
Test run completed. Exiting with code 0 (Ok). Run completed.
```

24 个新增 Director test cases 全部通过；其余 575 个既有 MatchCore cases 全部通过。

## XML 与提交范围保护

执行前另外复制 byte 备份至 ignored `Logs/Task2-Original-TestResults.xml`。执行前／最终执行后 `TestResults-EditMode.xml` SHA256 均为：

```text
519B74F6B5138EEE72D1403555D0E1BD1237D5884DD08B82F48AA58CEA64F86D
```

最后完整测试后以及提交后 `git diff --quiet -- TestResults-EditMode.xml` 均退出 0。XML 从未 staged。所有临时脚本、logs 和中间测试 XML 都在 ignored Logs 下，没有进入提交。

`git diff --cached --check` 通过；提交前检查 cached name-only，严格为上列六个 Task 2 文件。没有 stage、commit、覆盖或 revert 任何既有 `.superpowers/sdd/*.md`。只新写本报告。

## 自审

- 对照 brief 检查枚举、方法名、构造契约、全部英文标题／正文、八节映射、complete 文案。
- 审查 PlayerSnapshot 访问：隐藏 Life 没有 definition-id lookup；精确匹配首 token/session/count。
- 实际 processor 流程涵盖两次 Continue、第一能源、首回合交接、对手第一回合、拒绝 Extra Draw、Move、第二能源、Main→Attack、攻击和首次 Life 选择、系统 PassBlock、真实 Life confirmation、玩家结束回合、No Block、真实 Draw Trigger、第二次 BeginBlockSelection、DeclareBlock、稳定退场与 Complete。
- 额外验证错误区域、第二张 069、错误 phase target、错误 Life candidate、错误 blocker、不允许过早 DeclareBlock、系统／terminal input block、AP/phase 完成条件、未改变 snapshot 不推进、拒绝三次恢复、Retry 不推进、view 不可变、接受动作打断拒绝连续计数。
- Self-review 发现的 later-step 目标绑定和拒绝连续计数问题均经过独立行为 RED 后修复，最终全 suite 通过。
- 没有复制费用、能源或 BP 规则；读取 AP/zone/Life/稳定状态仅用于确认课程结果。

## 后续任务注意点／限制

- Task 3 必须使用真实先 Life reservation 再 Block 的顺序，并合法取消 `eva.074.on-play.top`；父控制器已确认收到。
- `Failed` 枚举及其 blocked view 已存在，但 brief 未要求公共 fatal-transition 方法；Task 4 Host 如需因系统拒绝切换 Failed，需要在其 owning boundary 增加明确调用接缝。
- Pause UI、inactivity 计时、对手提交、presentation readiness 均属于后续层；本任务只提供纯 MatchCore 状态／view 契约。`ShowPause` 当前为 false，留待负责暂停状态的后续层驱动。
- scoped UTF8 仍是原生 PowerShell 5 运行含日文 XML 名称的必要条件；共享 runner 保持原样。
- 提交后仅既有四个 workflow 文件及本报告修改；所有代码与必需 Unity metadata 已提交。
