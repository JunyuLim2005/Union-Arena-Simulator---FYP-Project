### Task 4: 菜单生命周期与完整回归

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: Task 2 的 `UAFieldCardActionMenu.Hide()`。
- Produces: 快照、恢复、禁用和阻塞状态下不会遗留过期菜单。

- [ ] **Step 1: 写生命周期失败测试**

增加 `FieldActionMenuClosesWhenSelectionBecomesStaleOrInputBlocks`，依次显示菜单并验证以下操作都会关闭：新快照删除所选卡、`BeginRecovery()`、含 `PendingDecision` 的快照、Presenter `enabled = false`。

```csharp
Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.True);
fixture.Presenter.BeginRecovery();
Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
```

- [ ] **Step 2: 运行测试并确认失败**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.FieldActionMenuClosesWhenSelectionBecomesStaleOrInputBlocks'
```

Expected: FAIL；至少一个生命周期入口仍保留菜单。

- [ ] **Step 3: 在所有状态边界统一关闭菜单**

在 `BeginRecovery`、`ResetForNewMatch`、`OnDisable`、`OnDestroy` 调用 `fieldActionMenu?.Hide()`。每次接受快照后，如果 selected key 不再对应场上顶牌，或快照存在 pending decision/effect/trigger、对局结束、输入禁用，则关闭；否则重新计算当前按钮状态。

- [ ] **Step 4: 运行完整验证**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
git diff --check
git status --short
```

Expected: 两个测试程序集 0 failures；`git diff --check` 无输出；状态仅包含本计划预期的修改（若已逐任务提交则工作区干净）。

- [ ] **Step 5: 提交最终生命周期修正**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "test: cover raid action menu lifecycle"
```

