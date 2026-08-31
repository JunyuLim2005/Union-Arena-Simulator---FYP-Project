# Card Content Bootstrap Scene Cleanup Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 清除已经不存在的旧 Card Content Bootstrap Scene 残留引用，使现有 Download Bootstrap 成为唯一卡图启动 Scene，并保持 Player 仍只包含当前四个启用 Scene。

**Architecture:** `CardContentBuildSceneOrder` 继续作为 Editor 自动化的唯一 Scene 顺序来源；`EditorBuildSettings.asset` 与它保持完全一致。Scene Builder、Build Verifier 与测试只消费这份四场景契约，当前运维文档同步描述真实配置，历史 spec/plan 保持不变。

**Tech Stack:** Unity 6000.3.9f1、C#、NUnit、Unity Test Framework、Unity YAML、Markdown、PowerShell、Git

## Global Constraints

- 唯一卡图启动 Scene 是 `Assets/Scenes/UA/Card Content Download Bootstrap.unity`。
- 保持现有四个启用 Scene 及其顺序；不得新增、复制、移动或重建 Scene。
- 删除 Build Settings 中的旧禁用条目，不允许任何 disabled Scene 留在最终 Build Settings。
- 不修改 `docs/superpowers/specs` 和 `docs/superpowers/plans` 内的历史记录，当前这份实施计划和已批准设计文档除外。
- 不改 Zone Tile 位置、Battle UI、Legacy Zone Component 或任何 Scene YAML 内容。
- Unity 测试固定使用 `D:\Unity\6000.3.9f1\Editor\Unity.exe` 和 worktree `C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl`。
- Unity 6000.3.9f1 测试命令不加 `-quit`；XML 完成后只终止本次命令启动的精确进程。
- 测试前备份四个 Scene、四个 `.meta` 与 `EditorBuildSettings.asset`；测试后通过备份恢复测试副作用，禁止用 `git checkout` 或 `git reset` 覆盖用户内容。

---

## File Structure

- `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`：定义四个 Player Scene 的规范路径和顺序。
- `ProjectSettings/EditorBuildSettings.asset`：保存 Unity 实际 Build Settings；最终只有四个 enabled 条目。
- `Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs`：保护共享路径契约、真实 Build Settings 和 Card Content Scene Builder 输出。
- `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`：保护 Build Verifier 接收的四场景契约。
- `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`：保护 Network Scene Builder 写出的 Build Settings。
- `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`：保护 Player Bootstrap 运行时测试所看到的 Editor Build Settings。
- `Build.md`：描述当前真实 Build Settings，不再把不存在的 Scene 列为有效配置。
- `handoff.md`：移除“保留旧 Scene”的过期约束，记录唯一有效 Scene。
- `online_photo.md`：更新当前交接叙述，避免后续代理恢复旧 Scene。

---

### Task 1: 用测试锁定四个启用 Scene 的新契约

**Files:**
- Modify: `Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`

**Interfaces:**
- Consumes: `FYP.CardContent.Editor.CardContentBuildSceneOrder.Paths : IReadOnlyList<string>` 与 `UnityEditor.EditorBuildSettings.scenes : EditorBuildSettingsScene[]`。
- Produces: 四个测试程序集共同使用的精确顺序契约，index 0 为 Download Bootstrap，且真实 Build Settings 的四项全部 enabled。

- [ ] **Step 1: 在 Card Content EditMode 测试中写入新路径契约**

将 `SharedBuildSceneOrderMatchesIndependentExpectedContract` 和 `BuilderRunsTwiceWithoutChangingBattleSceneAndWritesExactOrder` 的期望数组统一改为：

```csharp
new[]
{
    "Assets/Scenes/UA/Card Content Download Bootstrap.unity",
    "Assets/Scenes/UA/UA Network Bootstrap.unity",
    "Assets/Scenes/UA/UA Battle Zone.unity",
    "Assets/Scenes/UA/UA Deck Builder Scene.unity"
}
```

在 `SharedBuildSceneOrderMatchesIndependentExpectedContract` 后新增一个不调用任何 Scene Builder 的测试：

```csharp
[Test]
public void CurrentBuildSettingsContainOnlyFourEnabledScenes()
{
    EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

    Assert.That(scenes, Has.Length.EqualTo(4));
    Assert.That(scenes.All(scene => scene.enabled), Is.True);
    CollectionAssert.AreEqual(new[]
    {
        "Assets/Scenes/UA/Card Content Download Bootstrap.unity",
        "Assets/Scenes/UA/UA Network Bootstrap.unity",
        "Assets/Scenes/UA/UA Battle Zone.unity",
        "Assets/Scenes/UA/UA Deck Builder Scene.unity"
    }, scenes.Select(scene => scene.path));
}
```

- [ ] **Step 2: 更新 Network Editor 与 PlayMode 测试的独立期望数组**

在以下三个位置只把数组第一项替换为 Download Bootstrap，保留其余顺序不变：

```csharp
"Assets/Scenes/UA/Card Content Download Bootstrap.unity",
```

目标位置：

- `UANetworkBuildVerifierTests.ExpectedScenes()`
- `UANetworkSceneBuilderTests.BuilderRunsTwiceWithoutDuplicatesAndWritesExactSettings()`
- `UANetworkBootstrapTests` 内 `#if UNITY_EDITOR` 的 Build Settings 断言

- [ ] **Step 3: 运行无 Scene 写入的聚焦 EditMode 测试并确认 RED**

从 PowerShell 启动：

```powershell
$project = 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl'
$result = Join-Path $project 'TestResults-SceneCleanup-Red.xml'
$log = Join-Path $project 'Logs\scene-cleanup-red.log'
$filter = 'FYP.CardContent.Tests.EditMode.CardContentBootstrapSceneBuilderTests.SharedBuildSceneOrderMatchesIndependentExpectedContract;FYP.CardContent.Tests.EditMode.CardContentBootstrapSceneBuilderTests.CurrentBuildSettingsContainOnlyFourEnabledScenes;FYP.UA.EditorTests.UANetworkBuildVerifierTests.WrongBuildSceneOrderFailsClosed'
$process = Start-Process 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList @('-batchmode','-nographics','-projectPath',$project,'-runTests','-testPlatform','EditMode','-testFilter',$filter,'-testResults',$result,'-logFile',$log) -PassThru
while (-not (Test-Path $result) -and -not $process.HasExited) { Start-Sleep -Seconds 2; $process.Refresh() }
if (-not $process.HasExited) { Stop-Process -Id $process.Id }
Select-String -Path $result -Pattern 'test-run|test-suite'
```

Expected: 测试为 RED；共享顺序仍从生产常量得到旧路径，真实 Build Settings 仍含第五个 disabled 条目。不得以编译错误作为预期失败。

- [ ] **Step 4: 检查测试改动范围并提交 RED 测试**

```powershell
git diff --check -- Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs Assets/Tests/PlayMode/UANetworkBootstrapTests.cs
git add -- Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs Assets/Tests/PlayMode/UANetworkBootstrapTests.cs
git commit -m "test: require download bootstrap build scene"
```

Expected: 只提交四个测试文件；没有 Scene、`.meta` 或 Build Settings 改动。

---

### Task 2: 迁移规范路径并清理 Build Settings

**Files:**
- Modify: `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`
- Modify: `ProjectSettings/EditorBuildSettings.asset`

**Interfaces:**
- Consumes: Task 1 的四场景独立测试契约。
- Produces: `CardContentBuildSceneOrder.CardContentBootstrapScenePath == "Assets/Scenes/UA/Card Content Download Bootstrap.unity"`，以及只有四个 enabled Scene 的 Unity Build Settings。

- [ ] **Step 1: 更新唯一 Card Content Scene 路径常量**

将常量改成：

```csharp
public const string CardContentBootstrapScenePath =
    "Assets/Scenes/UA/Card Content Download Bootstrap.unity";
```

不要修改 `NetworkBootstrapScenePath`、`BattleScenePath`、`DeckBuilderScenePath` 或 `ScenePaths` 的顺序。

- [ ] **Step 2: 从 Unity Build Settings 删除旧禁用 YAML 条目**

删除整个旧条目：

```yaml
  - enabled: 0
    path: Assets/Scenes/UA/Card Content Bootstrap.unity
    guid: 482aac73337dea24a87123ffe29601e1
```

最终 `m_Scenes` 必须精确为：

```yaml
  m_Scenes:
  - enabled: 1
    path: Assets/Scenes/UA/Card Content Download Bootstrap.unity
    guid: 18c33b967b0f5404593b5cfdd35ad2f4
  - enabled: 1
    path: Assets/Scenes/UA/UA Network Bootstrap.unity
    guid: 31f39c21312bde74caca859915fc3778
  - enabled: 1
    path: Assets/Scenes/UA/UA Battle Zone.unity
    guid: 40dca1ec9b8d124479ba583c50c2ddc4
  - enabled: 1
    path: Assets/Scenes/UA/UA Deck Builder Scene.unity
    guid: d1d0540bc15276144baecf83c079ecbe
```

- [ ] **Step 3: 重跑聚焦 EditMode 测试并确认 GREEN**

重复 Task 1 Step 3 的 PowerShell 命令，把结果文件改为 `TestResults-SceneCleanup-Green.xml`，日志改为 `Logs\scene-cleanup-green.log`。

Expected: 3 tests passed，0 failed；`CurrentBuildSettingsContainOnlyFourEnabledScenes` 证明没有 disabled 条目。

- [ ] **Step 4: 静态验证旧路径已从当前代码、测试和 Build Settings 消失**

```powershell
$targets = @(
  'Assets/CardContent/Editor',
  'Assets/CardContent/Tests',
  'Assets/Script/Editor',
  'Assets/Tests/PlayMode/UANetworkBootstrapTests.cs',
  'ProjectSettings/EditorBuildSettings.asset'
)
rg -n 'Assets/Scenes/UA/Card Content Bootstrap\.unity' $targets
```

Expected: `rg` exit code 1 且没有匹配；Download Bootstrap 路径在常量、四个测试文件与 Build Settings 中存在。

- [ ] **Step 5: 提交生产配置迁移**

```powershell
git diff --check -- Assets/CardContent/Editor/CardContentBuildSceneOrder.cs ProjectSettings/EditorBuildSettings.asset
git add -- Assets/CardContent/Editor/CardContentBuildSceneOrder.cs ProjectSettings/EditorBuildSettings.asset
git commit -m "fix: remove obsolete bootstrap build scene"
```

Expected: 提交只包含路径常量和 Build Settings；不包含任何 `.unity` 或 `.meta` 文件。

---

### Task 3: 更新当前架构与交接文档

**Files:**
- Modify: `Build.md`
- Modify: `handoff.md`
- Modify: `online_photo.md`

**Interfaces:**
- Consumes: Task 2 已生效的四场景 Build Settings。
- Produces: 当前文档只指向 Download Bootstrap；历史 specs/plans 不变。

- [ ] **Step 1: 重写 `Build.md` 的 2.1 与 2.2**

在 `### 2.1 当前真实 Build Settings` 中删除 disabled 行，保留以下四行：

```markdown
| Build 状态 | 实际顺序 | Scene | 主要职责 |
|---|---:|---|---|
| Enabled | 0 | `Assets/Scenes/UA/Card Content Download Bootstrap.unity` | 唯一卡图启动 Scene；检查、下载、验证和激活卡图 |
| Enabled | 1 | `Assets/Scenes/UA/UA Network Bootstrap.unity` | LAN Host/Client、IP/Port、Ready、网络运行时对象 |
| Enabled | 2 | `Assets/Scenes/UA/UA Battle Zone.unity` | 网络 Battle UI、卡牌区域、效果选择、Snapshot 表现 |
| Enabled | 3 | `Assets/Scenes/UA/UA Deck Builder Scene.unity` | 牌组浏览、筛选、编辑与保存 |
```

把 `### 2.2 必须注意的 Scene 顺序不一致` 改为 `### 2.2 Scene 顺序的唯一来源`，正文写明：

```markdown
`Assets/CardContent/Editor/CardContentBuildSceneOrder.cs` 是 Editor 自动化、Scene Builder 和 Build Verifier 的唯一顺序来源，并与 `EditorBuildSettings.asset` 保持一致。当前不存在 disabled Scene，也不得恢复已废弃的旧卡图 Bootstrap 条目。Card Content Scene 不得再次移动；后续调整必须同时更新规范常量、Build Settings 和独立测试期望。
```

- [ ] **Step 2: 修正 `handoff.md` 的过期 Scene 约束**

将“不移动或重建旧场景”的旧句替换为：

```markdown
- Card Content 启动 Scene 固定为 `Assets/Scenes/UA/Card Content Download Bootstrap.unity`；不要移动、复制或重建已废弃的旧 Bootstrap Scene，也不要新增第五个 Build Scene。
```

- [ ] **Step 3: 修正 `online_photo.md` 的当前交接叙述**

把 Windows 便携式 Cards 存储检查点内仍指定旧 Scene 的句子改为：

```markdown
让 Windows Player 把全部新卡图下载内容放到 EXE 同级 `Cards`，用户删除整个游戏文件夹时 EXE 与卡图一起移除；Android 和 Editor 继续使用 `Application.persistentDataPath/CardContent`。Card Content 启动 Scene 固定为 `Assets/Scenes/UA/Card Content Download Bootstrap.unity`。
```

在最新进度末尾追加：

```markdown
## 2026-08-27 Card Content Bootstrap Scene 清理

- 已确认旧 Bootstrap Scene 文件及 `.meta` 均不存在，不进行恢复或重建。
- Build Settings 已收口为现有四个 enabled Scene，index 0 为 `Assets/Scenes/UA/Card Content Download Bootstrap.unity`。
- `CardContentBuildSceneOrder`、Scene Builder、Build Verifier 与相关测试共享同一四场景顺序。
- 本次未新增、移动或修改任何 Scene，也未处理 Zone Tile 或 Legacy Zone Component。
```

- [ ] **Step 4: 验证当前文档无旧路径并提交**

```powershell
rg -n 'Assets/Scenes/UA/Card Content Bootstrap\.unity' Build.md handoff.md online_photo.md
git diff --check -- Build.md handoff.md online_photo.md
```

Expected: `rg` exit code 1 且没有匹配；`git diff --check` exit code 0。

```powershell
git add -- Build.md handoff.md online_photo.md
git commit -m "docs: align bootstrap scene references"
```

---

### Task 4: 运行带副作用保护的最终验证

**Files:**
- Verify only: `Assets/Scenes/UA/*.unity`
- Verify only: `Assets/Scenes/UA/*.unity.meta`
- Verify only: `ProjectSettings/EditorBuildSettings.asset`
- Verify only: all files modified by Tasks 1–3

**Interfaces:**
- Consumes: Tasks 1–3 的代码、配置、测试和文档。
- Produces: Scene 内容未变化、四场景 Build Settings 正确、相关 EditMode/PlayMode 测试结果以及干净的最终 diff 证据。

- [ ] **Step 1: 创建精确测试副作用备份并记录 SHA-256**

```powershell
$project = 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl'
$backup = Join-Path ([System.IO.Path]::GetTempPath()) ('FYP-SceneCleanup-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $backup | Out-Null
$protected = @(
  'ProjectSettings/EditorBuildSettings.asset',
  'Assets/Scenes/UA/Card Content Download Bootstrap.unity',
  'Assets/Scenes/UA/Card Content Download Bootstrap.unity.meta',
  'Assets/Scenes/UA/UA Network Bootstrap.unity',
  'Assets/Scenes/UA/UA Network Bootstrap.unity.meta',
  'Assets/Scenes/UA/UA Battle Zone.unity',
  'Assets/Scenes/UA/UA Battle Zone.unity.meta',
  'Assets/Scenes/UA/UA Deck Builder Scene.unity',
  'Assets/Scenes/UA/UA Deck Builder Scene.unity.meta'
)
foreach ($relative in $protected) {
  $source = Join-Path $project $relative
  $target = Join-Path $backup $relative
  New-Item -ItemType Directory -Path (Split-Path $target) -Force | Out-Null
  Copy-Item -LiteralPath $source -Destination $target
}
$before = $protected | ForEach-Object {
  [pscustomobject]@{ Path = $_; Hash = (Get-FileHash -LiteralPath (Join-Path $project $_) -Algorithm SHA256).Hash }
}
$before | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $backup 'before.json') -Encoding UTF8
```

- [ ] **Step 2: 运行完整 Card Content EditMode 与聚焦 Network Verifier**

使用 Task 1 Step 3 的启动/等待方式分别运行：

```text
EditMode filter: FYP.CardContent.Tests.EditMode
Result: TestResults-SceneCleanup-CardContent-EditMode.xml
Log: Logs/scene-cleanup-cardcontent-editmode.log

EditMode filter: FYP.UA.EditorTests.UANetworkBuildVerifierTests
Result: TestResults-SceneCleanup-NetworkVerifier.xml
Log: Logs/scene-cleanup-network-verifier.log
```

Expected: 两个 XML 均为 0 failed。若完整 Card Content Builder 测试改写 Scene 或 Build Settings，先记录差异，Step 4 必须从本次临时备份恢复，不能提交生成结果。

- [ ] **Step 3: 运行相关 Bootstrap PlayMode 测试**

使用同一启动/等待方式，参数改为：

```text
testPlatform: PlayMode
testFilter: FYP.UA.Networking.Tests.UANetworkBootstrapTests
Result: TestResults-SceneCleanup-Bootstrap-PlayMode.xml
Log: Logs/scene-cleanup-bootstrap-playmode.log
```

Expected: 0 failed；Editor 条件下的 Build Settings 断言看到四个正确 Scene。

- [ ] **Step 4: 恢复测试生成副作用并验证 Scene 字节未改变**

```powershell
$baseline = Get-Content -Raw -LiteralPath (Join-Path $backup 'before.json') | ConvertFrom-Json
foreach ($entry in $baseline) {
  $currentPath = Join-Path $project $entry.Path
  $currentHash = (Get-FileHash -LiteralPath $currentPath -Algorithm SHA256).Hash
  if ($currentHash -ne $entry.Hash) {
    Copy-Item -LiteralPath (Join-Path $backup $entry.Path) -Destination $currentPath -Force
  }
}
$after = $protected | ForEach-Object {
  [pscustomobject]@{ Path = $_; Hash = (Get-FileHash -LiteralPath (Join-Path $project $_) -Algorithm SHA256).Hash }
}
Compare-Object $before $after -Property Path,Hash
```

Expected: `Compare-Object` 没有输出。恢复后的 `EditorBuildSettings.asset` 是 Task 2 已清理的四场景版本；四个 Scene 与 `.meta` 保持测试前字节一致。

- [ ] **Step 5: 执行最终仓库检查**

```powershell
Test-Path 'Assets/Scenes/UA/Card Content Bootstrap.unity'
Test-Path 'Assets/Scenes/UA/Card Content Bootstrap.unity.meta'
rg -n 'Assets/Scenes/UA/Card Content Bootstrap\.unity' Assets ProjectSettings Build.md handoff.md online_photo.md
git diff --check HEAD~3..HEAD
git status --short
```

Expected:

- 两个 `Test-Path` 都输出 `False`。
- `rg` 无匹配；历史 `docs/superpowers/specs` 与 `docs/superpowers/plans` 不在此次零匹配范围。
- `git diff --check` exit code 0。
- `git status --short` 为空；测试 XML 与 Logs 不得加入提交。
- 最近三个实施提交依次为测试契约、生产配置迁移、当前文档同步，且没有 `.unity`/`.meta` 文件。

- [ ] **Step 6: 删除本次精确临时备份**

确认 `$backup` 以系统临时目录下的 `FYP-SceneCleanup-` 开头，并且 `Compare-Object` 已无输出后执行：

```powershell
$tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath())
$resolvedBackup = [System.IO.Path]::GetFullPath($backup)
if (-not $resolvedBackup.StartsWith($tempRoot, [System.StringComparison]::OrdinalIgnoreCase) -or
    -not (Split-Path $resolvedBackup -Leaf).StartsWith('FYP-SceneCleanup-', [System.StringComparison]::Ordinal)) {
  throw "Refusing to remove unexpected backup path: $resolvedBackup"
}
Remove-Item -LiteralPath $resolvedBackup -Recurse -Force
```

Expected: 只删除本次临时备份目录；项目文件和其他临时目录不受影响。
