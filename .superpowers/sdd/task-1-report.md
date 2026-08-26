# Task 1 Report: Card Content application-lifetime owner

## 实现

- 新增非 UI `CardContentRuntimeOwner`，其 host 使用 `DontDestroyOnLoad` 跨场景存活。
- `GetOrCreate` 只发布已成功初始化的 singleton；销毁时释放其拥有的 backend 并清除 singleton。
- 默认依赖由现有 paths、storage initializer、Addressables backend 与 coordinator 构成。
- `FakeCardContentBackend` 现可记录 `Dispose()` 调用次数。

## TDD RED

先添加 `CardContentRuntimeOwnerTests`，再运行 brief 指定命令：

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -quit `
  -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' `
  -runTests -testPlatform PlayMode `
  -testFilter 'FYP.CardContent.Tests.PlayMode.CardContentRuntimeOwnerTests' `
  -testResults 'TestResults-CatalogOwner-Red.xml' `
  -logFile 'Logs/catalog-owner-red.log'
```

Unity 以预期的编译错误失败：`CardContentRuntimeOwnerTests.cs` 报 `CS0246` / `CS0103`，因为 `CardContentRuntimeOwner` 尚不存在。日志：`Logs/catalog-owner-red.log`。

## TDD GREEN

brief 的 `-quit` 在本机 Unity 6000.3.9f1 中会于初始导入后先退出，未启动 Test Runner 或生成 XML。为获得实际测试结果，使用同一 project、平台与 filter，以 `-nographics`、绝对输出路径且不传 `-quit` 执行：

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics `
  -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' `
  -runTests -testPlatform PlayMode `
  -testFilter 'FYP.CardContent.Tests.PlayMode.CardContentRuntimeOwnerTests' `
  -testResults 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\TestResults-CatalogOwner-Green.xml' `
  -logFile 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\catalog-owner-green.log'
```

结果 XML：`result="Passed" total="2" passed="2" failed="0" skipped="0"`。两项 owner 生命周期测试均通过；日志显示 `Test run completed. Exiting with code 0 (Ok). Run completed.`

## 提交与自审

- Commit：`5f4180c2 feat: retain card content catalog across scenes`
- 提交严格包含 brief 指定的 5 个文件。
- `git diff --cached --check` 与 `git show --check HEAD` 均无错误。
- 未修改 UI components、presenters、`.unity` / ProjectSettings / Addressables groups 或 `D:\FYP\Cards`。

## Concerns

- focused brief 命令的 `-quit` 会阻止本机 Unity Test Runner 启动；实际 GREEN 已使用等价的无 `-quit` 调用并保存 XML 证据。
- 工作树原有的大量 Addressables、场景、ProjectSettings、文档和测试输出脏改动均未进入本提交。
