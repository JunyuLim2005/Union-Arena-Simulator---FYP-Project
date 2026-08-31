# Windows 便携式卡图存储实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Windows Player 将临时下载、Catalog、版本记录和 Unity AssetBundle Cache 全部写到 EXE 同级的 `Cards`；Android/Editor 保持应用私有目录；Build Settings 跟随用户已移动到 `Assets/Scenes/UA` 的 Card Content Scene。

**Architecture:** 用不可变 `CardContentPaths` 集中决定全部存储路径；用 `CardContentStorageInitializer` 在 Windows Player 下载前注册并选择便携式 Unity Cache；Bootstrapper 将同一组路径注入 backend、active stores 和磁盘空间检查。场景路径只更新常量、Build Settings 与测试引用，不移动或重建场景。

**Tech Stack:** Unity 6000.3.9f1、C#、Addressables 2.7.6、Unity `Caching` API、NUnit、Unity Test Framework、Windows/Android Player。

## Global Constraints

- Worktree：`C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl`；branch：`codex/remote-card-art`。
- Windows Player 唯一的新内容根目录是 `<EXE目录>/Cards`；失败时不得静默回退 AppData。
- Android、Windows Editor 和其他非 Windows Player 环境继续使用 `Application.persistentDataPath/CardContent`。
- 仅删除 EXE 时保留 `Cards` 并可复用；删除整个游戏文件夹时新下载内容随之删除。
- 不自动递归删除旧测试版 AppData Cache。
- Card Content Scene 固定为 `Assets/Scenes/UA/Card Content Bootstrap.unity`；不得移动、重建或覆盖内容。
- 保护现有 Addressables、字体、场景、测试结果和 `.superpowers` 脏状态；每次提交只暂存任务列出的文件。
- 生产行为修改必须遵循 RED → GREEN → REFACTOR。
- Spec：`docs/superpowers/specs/2026-08-26-portable-card-content-storage-design.md`。

## File Map

- Create `Assets/CardContent/Runtime/Storage/CardContentPaths.cs`：纯路径值对象。
- Create `Assets/CardContent/Runtime/Storage/CardContentStorageInitializer.cs`：创建目录并选择 Windows Unity Cache。
- Create `Assets/CardContent/Tests/EditMode/CardContentPathsTests.cs`。
- Create `Assets/CardContent/Tests/EditMode/CardContentStorageInitializerTests.cs`。
- Create `Assets/CardContent/Tests/PlayMode/PortableCardContentCacheTests.cs`。
- Modify `Assets/CardContent/Runtime/Bootstrap/CardContentBootstrapper.cs`：统一组合依赖。
- Modify `Assets/CardContent/Runtime/Bootstrap/UnityRuntimeEnvironment.cs`：检查实际存储卷。
- Modify `Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs`：移除生产默认路径拼接。
- Modify `Assets/CardContent/Tests/EditMode/CardContentCoordinatorTests.cs`：初始化失败可见性。
- Modify scene-order constant/tests、`ProjectSettings/EditorBuildSettings.asset`，并跟踪用户已移动的 scene/meta。

---

### Task 1: 集中解析跨平台存储路径

**Files:**
- Create: `Assets/CardContent/Runtime/Storage/CardContentPaths.cs`
- Create: `Assets/CardContent/Tests/EditMode/CardContentPathsTests.cs`
- Add: Unity 生成的两个对应 `.meta`

**Interfaces:**
- Consumes: `RuntimePlatform`、`Application.dataPath`、`Application.persistentDataPath`。
- Produces: `CardContentPaths.Resolve(RuntimePlatform, string, string)`；`RootPath`、`StagingPath`、`CatalogsPath`、`CachePath`、`ActiveVersionPath`、`ActiveManifestPath`、`UsesPortableWindowsCache`。

- [ ] **Step 1: 写 Windows Player RED 测试**

```csharp
[Test]
public void WindowsPlayerUsesCardsBesideExecutable()
{
    CardContentPaths paths = CardContentPaths.Resolve(
        RuntimePlatform.WindowsPlayer, @"D:\Games\FYP\FYP_Data",
        @"C:\Users\Player\AppData\LocalLow\DefaultCompany\FYP");
    Assert.That(paths.RootPath,
        Is.EqualTo(Path.GetFullPath(@"D:\Games\FYP\Cards")));
    Assert.That(paths.StagingPath, Is.EqualTo(Path.Combine(paths.RootPath, "staging")));
    Assert.That(paths.CatalogsPath, Is.EqualTo(Path.Combine(paths.RootPath, "catalogs")));
    Assert.That(paths.CachePath, Is.EqualTo(Path.Combine(paths.RootPath, "cache")));
    Assert.That(paths.ActiveVersionPath, Is.EqualTo(Path.Combine(paths.RootPath, "active-version.json")));
    Assert.That(paths.ActiveManifestPath, Is.EqualTo(Path.Combine(paths.RootPath, "active-manifest.json")));
    Assert.That(paths.UsesPortableWindowsCache, Is.True);
}
```

- [ ] **Step 2: 写 Editor/Android RED 测试**

```csharp
[TestCase(RuntimePlatform.WindowsEditor)]
[TestCase(RuntimePlatform.Android)]
public void NonWindowsPlayerUsesPersistentCardContent(RuntimePlatform platform)
{
    string persistent = Path.GetFullPath(Path.Combine("Temp", "PlayerData"));
    CardContentPaths paths = CardContentPaths.Resolve(
        platform, Path.GetFullPath("Assets"), persistent);
    Assert.That(paths.RootPath,
        Is.EqualTo(Path.Combine(persistent, "CardContent")));
    Assert.That(paths.UsesPortableWindowsCache, Is.False);
}
```

- [ ] **Step 3: 运行测试并观察 RED**

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform EditMode -testFilter 'FYP.CardContent.Tests.EditMode.CardContentPathsTests' -testResults 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\TestResults-PortablePaths-Red.xml' -logFile 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\portable-paths-red.log'
```

Expected: `CardContentPaths` 不存在导致编译/测试失败；不提交 XML/Logs。

- [ ] **Step 4: 实现最小路径对象**

```csharp
internal sealed class CardContentPaths
{
    private CardContentPaths(string rootPath, bool portable)
    {
        RootPath = Path.GetFullPath(rootPath);
        UsesPortableWindowsCache = portable;
        StagingPath = Path.Combine(RootPath, "staging");
        CatalogsPath = Path.Combine(RootPath, "catalogs");
        CachePath = Path.Combine(RootPath, "cache");
        ActiveVersionPath = Path.Combine(RootPath, "active-version.json");
        ActiveManifestPath = Path.Combine(RootPath, "active-manifest.json");
    }

    internal string RootPath { get; }
    internal string StagingPath { get; }
    internal string CatalogsPath { get; }
    internal string CachePath { get; }
    internal string ActiveVersionPath { get; }
    internal string ActiveManifestPath { get; }
    internal bool UsesPortableWindowsCache { get; }

    internal static CardContentPaths Resolve(RuntimePlatform platform,
        string dataPath, string persistentDataPath)
    {
        if (string.IsNullOrWhiteSpace(persistentDataPath))
            throw new ArgumentException("A persistent data path is required.", nameof(persistentDataPath));
        if (platform != RuntimePlatform.WindowsPlayer)
            return new CardContentPaths(Path.Combine(persistentDataPath, "CardContent"), false);
        if (string.IsNullOrWhiteSpace(dataPath))
            throw new ArgumentException("A Windows Player data path is required.", nameof(dataPath));
        DirectoryInfo executableDirectory = Directory.GetParent(Path.GetFullPath(dataPath));
        if (executableDirectory == null)
            throw new ArgumentException("The Windows Player data path has no executable directory.", nameof(dataPath));
        return new CardContentPaths(Path.Combine(executableDirectory.FullName, "Cards"), true);
    }
}
```

- [ ] **Step 5: 重跑并确认 GREEN**

输出改为 `TestResults-PortablePaths-Green.xml`。Expected: `3 passed / 0 failed`。

- [ ] **Step 6: 提交 Task 1**

```powershell
git diff --check -- Assets/CardContent/Runtime/Storage/CardContentPaths.cs Assets/CardContent/Tests/EditMode/CardContentPathsTests.cs
git add -- Assets/CardContent/Runtime/Storage/CardContentPaths.cs Assets/CardContent/Runtime/Storage/CardContentPaths.cs.meta Assets/CardContent/Tests/EditMode/CardContentPathsTests.cs Assets/CardContent/Tests/EditMode/CardContentPathsTests.cs.meta
git diff --cached --check
git commit -m "feat: resolve portable card content paths"
```

---

### Task 2: 注册 Windows Cards Cache 并统一运行时组合

**Files:**
- Create: `Assets/CardContent/Runtime/Storage/CardContentStorageInitializer.cs`
- Create: `Assets/CardContent/Tests/EditMode/CardContentStorageInitializerTests.cs`
- Create: `Assets/CardContent/Tests/PlayMode/PortableCardContentCacheTests.cs`
- Modify: `Assets/CardContent/Runtime/Bootstrap/CardContentBootstrapper.cs`
- Modify: `Assets/CardContent/Runtime/Bootstrap/UnityRuntimeEnvironment.cs`
- Modify: `Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentCoordinatorTests.cs`
- Add: Unity 生成的新文件 `.meta`

**Interfaces:**
- Consumes: Task 1 的 `CardContentPaths`。
- Produces: `CardContentStorageInitializer.Initialize(CardContentPaths)`、`UnityRuntimeEnvironment(string storageRootPath)`、统一路径的 runtime composition。

- [ ] **Step 1: 写初始化与禁止回退 RED 测试**

```csharp
[Test]
public void WindowsStorageCreatesAndSelectsExactCache()
{
    CardContentPaths paths = WindowsPaths();
    var selector = new RecordingCacheSelector();
    var initializer = new CardContentStorageInitializer(selector);
    initializer.Initialize(paths);
    initializer.Initialize(paths);
    Assert.That(Directory.Exists(paths.CachePath), Is.True);
    Assert.That(selector.SelectedPaths,
        Is.EqualTo(new[] { paths.CachePath, paths.CachePath }));
}

[Test]
public void CacheFailureNamesPortablePathWithoutFallback()
{
    CardContentPaths paths = WindowsPaths();
    var selector = new ThrowingCacheSelector(new IOException("denied"));
    InvalidOperationException error = Assert.Throws<InvalidOperationException>(
        () => new CardContentStorageInitializer(selector).Initialize(paths));
    Assert.That(error.Message, Does.Contain(paths.RootPath));
    Assert.That(error.Message, Does.Contain("denied"));
    Assert.That(selector.Attempts, Is.EqualTo(1));
}
```

另加 Android/Editor 测试：创建 `RootPath`，但 selector 调用次数为 0。

- [ ] **Step 2: 写 Bootstrapper 错误可见性 RED 测试**

```csharp
[Test]
public async Task StorageInitializationFailureIsReported()
{
    var host = new GameObject("storage-failure");
    try
    {
        CardContentBootstrapper bootstrapper = host.AddComponent<CardContentBootstrapper>();
        bootstrapper.ConfigureFactoryForTests(() =>
            throw new InvalidOperationException("Card content storage initialization failed: denied"));
        CardContentResult result = null;
        bootstrapper.Completed.AddListener(value => result = value);
        bootstrapper.Retry();
        await bootstrapper.CurrentOperation;
        Assert.That(result.State, Is.EqualTo(CardContentState.RetryableFailure));
        Assert.That(result.ErrorMessage, Does.Contain("storage initialization failed"));
    }
    finally { UnityEngine.Object.DestroyImmediate(host); }
}
```

- [ ] **Step 3: 运行聚焦 EditMode 并观察 RED**

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform EditMode -testFilter 'FYP.CardContent.Tests.EditMode.CardContentStorageInitializerTests;FYP.CardContent.Tests.EditMode.CardContentBootstrapperTests.StorageInitializationFailureIsReported' -testResults 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\TestResults-PortableStorage-Red.xml' -logFile 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\portable-storage-red.log'
```

Expected: initializer/selector/factory seam 尚不存在导致 RED。

- [ ] **Step 4: 实现目录初始化和 Cache selector**

```csharp
internal interface ICardContentCacheSelector
{
    void SelectForWriting(string cachePath);
}

internal sealed class UnityCardContentCacheSelector : ICardContentCacheSelector
{
    public void SelectForWriting(string cachePath)
    {
        string fullPath = Path.GetFullPath(cachePath);
        Cache cache = Caching.GetCacheByPath(fullPath);
        if (!cache.valid) cache = Caching.AddCache(fullPath);
        if (!cache.valid)
            throw new InvalidOperationException("Unity rejected the card content cache.");
        if (!string.Equals(Caching.currentCacheForWriting.path,
                cache.path, StringComparison.OrdinalIgnoreCase))
            Caching.currentCacheForWriting = cache;
    }
}

internal sealed class CardContentStorageInitializer
{
    private readonly ICardContentCacheSelector selector;
    internal CardContentStorageInitializer(ICardContentCacheSelector selector = null)
    {
        this.selector = selector ?? new UnityCardContentCacheSelector();
    }

    internal void Initialize(CardContentPaths paths)
    {
        try
        {
            Directory.CreateDirectory(paths.RootPath);
            Directory.CreateDirectory(paths.StagingPath);
            Directory.CreateDirectory(paths.CatalogsPath);
            if (!paths.UsesPortableWindowsCache) return;
            Directory.CreateDirectory(paths.CachePath);
            selector.SelectForWriting(paths.CachePath);
        }
        catch (Exception exception) when (exception is IOException ||
            exception is UnauthorizedAccessException ||
            exception is ArgumentException || exception is InvalidOperationException)
        {
            throw new InvalidOperationException(
                "Card content storage initialization failed at '" +
                paths.RootPath + "': " + exception.Message, exception);
        }
    }
}
```

若 Unity 6000.3.9f1 实测要求 Cache 叶目录不存在，最小调整为只创建父目录并由 `Caching.AddCache` 创建叶目录；最终路径仍必须精确为 `Cards/cache`。

- [ ] **Step 5: 统一 Bootstrapper composition**

```csharp
private Func<CardContentCoordinator> coordinatorFactory;

private CardContentCoordinator GetCoordinator()
{
    if (coordinator == null)
        coordinator = (coordinatorFactory ?? CreateRuntimeCoordinator)();
    return coordinator;
}

private CardContentCoordinator CreateRuntimeCoordinator()
{
    CardContentPaths paths = CardContentPaths.Resolve(
        Application.platform, Application.dataPath, Application.persistentDataPath);
    new CardContentStorageInitializer().Initialize(paths);
    backend = new AddressablesCardContentBackend(
        paths.StagingPath,
        UnityRuntimeEnvironment.NormalizePlatform(Application.platform),
        new AddressablesCatalogLoader(), null,
        new ActiveCatalogArtifactStore(paths.CatalogsPath),
        new UnityCatalogBytesDownloader());
    return new CardContentCoordinator(backend,
        new ActiveContentStore(paths.ActiveVersionPath),
        new ActiveManifestStore(paths.ActiveManifestPath),
        new UnityRuntimeEnvironment(paths.RootPath));
}

internal void ConfigureFactoryForTests(Func<CardContentCoordinator> factory)
{
    coordinatorFactory = factory ?? throw new ArgumentNullException(nameof(factory));
}
```

保留现有 `ConfigureForTests`；replacement coordinator 不得触发生产 factory。

- [ ] **Step 6: 让空间检查使用实际根目录**

给 `UnityRuntimeEnvironment` 增加构造器并保存绝对 `storageRootPath`。Windows 用 `Path.GetPathRoot(storageRootPath)` 创建 `DriveInfo`；Android `StatFs` 使用 `storageRootPath`。测试通过 internal `StorageRootPath` 断言注入的 `Cards` 未被替换为 persistentDataPath。

- [ ] **Step 7: 删除后端生产默认路径拼接**

删除无参 `AddressablesCardContentBackend()` 生产构造；测试 internal 构造可以保留。检查：

```powershell
rg -n "new AddressablesCardContentBackend\(\)" Assets -g '*.cs'
rg -n "persistentDataPath.*CardContent" Assets/CardContent/Runtime -g '*.cs'
```

Expected: 无无参 backend；backend/store 不再自行决定生产路径。

- [ ] **Step 8: 重跑聚焦 EditMode 并确认 GREEN**

重复 Step 3，输出改为 `TestResults-PortableStorage-Green.xml`。Expected: 0 failed。

- [ ] **Step 9: 用真实 Unity Cache 写 PlayMode 测试**

```csharp
[UnityTest]
public IEnumerator SelectForWritingRegistersExactPathAndIsIdempotent()
{
    string cachePath = Path.Combine(temporaryRoot, "Cards", "cache");
    Directory.CreateDirectory(cachePath);
    var selector = new UnityCardContentCacheSelector();
    selector.SelectForWriting(cachePath);
    Cache first = Caching.currentCacheForWriting;
    selector.SelectForWriting(cachePath);
    Cache second = Caching.currentCacheForWriting;
    Assert.That(first.valid, Is.True);
    Assert.That(Path.GetFullPath(first.path), Is.EqualTo(Path.GetFullPath(cachePath)));
    Assert.That(Path.GetFullPath(second.path),
        Is.EqualTo(Path.GetFullPath(first.path)));
    Assert.That(Caching.GetCacheByPath(cachePath).valid, Is.True);
    yield return null;
}
```

Teardown 必须先恢复原 `currentCacheForWriting`，再 `Caching.RemoveCache(testCache)`，最后删除测试临时目录；不得调用 `Caching.ClearCache()`。

- [ ] **Step 10: 跑真实 Cache PlayMode 与现有 CardContent 回归**

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform PlayMode -testFilter 'FYP.CardContent.Tests.PlayMode.PortableCardContentCacheTests' -testResults 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\TestResults-PortableCache.xml' -logFile 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\portable-cache.log'
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform EditMode -testFilter 'FYP.CardContent.Tests.EditMode' -testResults 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\TestResults-PortableStorage-EditMode.xml' -logFile 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\portable-storage-editmode.log'
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform PlayMode -testFilter 'FYP.CardContent.Tests.PlayMode' -testResults 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\TestResults-PortableStorage-PlayMode.xml' -logFile 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\portable-storage-playmode.log'
```

Expected: 全部 0 failed；XML/Logs 不提交。

- [ ] **Step 11: 提交 Task 2**

只暂存本 Task 的 runtime/tests 和新 `.meta`，运行 `git diff --cached --check` 与 `git diff --cached --name-only`，确认无场景、Addressables group、字体、Build Settings、XML/Logs 后提交：

```powershell
git commit -m "feat: store Windows card content beside player"
```

---

### Task 3: 跟随用户已移动的 Card Content Scene

**Files:**
- Modify: `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`
- Modify: `ProjectSettings/EditorBuildSettings.asset`
- Add without content edits: `Assets/Scenes/UA/Card Content Bootstrap.unity`
- Add without content edits: `Assets/Scenes/UA/Card Content Bootstrap.unity.meta`

**Interfaces:**
- Consumes/Produces: build index 0 和 `CardContentBuildSceneOrder.Paths[0]` 精确为 `Assets/Scenes/UA/Card Content Bootstrap.unity`。

- [ ] **Step 1: 保存场景 SHA-256 基线并先改测试期望**

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Assets\Scenes\UA\Card Content Bootstrap.unity'
```

只把三个测试文件里的期望旧路径改为 `Assets/Scenes/UA/Card Content Bootstrap.unity`；不得调用 Scene Builder。

- [ ] **Step 2: 跑场景顺序契约并观察 RED**

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform EditMode -testFilter 'FYP.CardContent.Tests.EditMode.CardContentBootstrapSceneBuilderTests.SharedBuildSceneOrderMatchesIndependentExpectedContract;FYP.UA.EditorTests.UANetworkBuildVerifierTests.WrongBuildSceneOrderFailsClosed' -testResults 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\TestResults-ScenePath-Red.xml' -logFile 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\scene-path-red.log'
```

Expected: 生产常量仍返回旧路径导致失败。

- [ ] **Step 3: 改唯一生产常量和 Build Settings**

```csharp
public const string CardContentBootstrapScenePath =
    "Assets/Scenes/UA/Card Content Bootstrap.unity";
```

`ProjectSettings/EditorBuildSettings.asset` 只把 index 0 改为新路径，保留其余顺序及用户修改。

- [ ] **Step 4: 证明旧引用消失且场景内容未变化**

```powershell
rg -n -F 'Assets/Scenes/Card Content Bootstrap.unity' Assets ProjectSettings -g '*.cs' -g '*.asset'
Get-FileHash -Algorithm SHA256 -LiteralPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Assets\Scenes\UA\Card Content Bootstrap.unity'
```

Expected: 旧路径零匹配；SHA-256 与 Step 1 相同。

- [ ] **Step 5: 跑 GREEN 与实际 BuildVerifier**

重复 Step 2，输出改为 `TestResults-ScenePath-Green.xml`；再运行 `FYP.UA.EditorTests.UANetworkBuildVerifierTests.CurrentProjectPassesEveryCollectedInvariant`。Expected: 0 failed，验证器能打开新场景。

- [ ] **Step 6: 精确提交 Task 3**

暂存上面列出的 7 个路径，运行 `git diff --cached --check`、`git diff --cached --name-status`、场景 staged SHA 检查，确认场景未被重写后提交：

```powershell
git commit -m "fix: follow relocated card content scene"
```

---

### Task 4: 全面回归和 Windows Player 便携式验收

**Files:**
- Local only: `.superpowers/sdd/progress.md`、`online_photo.md`
- Test only: `TestResults-PortableCardContent-*.xml`、`Logs/portable-card-content-*.log`
- Build only: `C:\Users\Inori\AppData\Local\Temp\FYP-PortableCardContent-Build`

**Interfaces:**
- Consumes: Tasks 1–3。
- Produces: 自动化测试、Player build、真实 `Cards` 目录证据。

- [ ] **Step 1: 跑 CardContent 全量 EditMode/PlayMode**

使用 Task 2 的完整 fixture 命令重新生成最终 XML。Expected: 两套均 `failed="0"`。

- [ ] **Step 2: 跑 Network Builder/Verifier fixtures**

运行完整 `UANetworkSceneBuilderTests` 与 `UANetworkBuildVerifierTests`。Expected: 路径和 verifier 相关测试全过；若仍有已记录的响应式布局旧失败，必须独立报告，不能修改 Battle Scene 掩盖。

- [ ] **Step 3: 在仓库外构建 Windows Player**

使用项目现有 build entry point 输出：

```text
C:\Users\Inori\AppData\Local\Temp\FYP-PortableCardContent-Build\FYP.exe
```

如果没有 entry point，添加最小 Editor build method、验证后单独提交或移除该明确临时 helper。Expected: batchmode exit 0；Player 不内置源 PNG 或 `cards-*.bundle`。

- [ ] **Step 4: 自动启动并观察 Cards**

启动前只读记录旧 AppData 两目录的文件数、字节数和最后写入时间。启动 Player，最多等待 60 秒，直到 `<Build目录>/Cards/staging/*.tmp` 或 `Cards/cache` 出现，然后正常关闭。Expected: 新临时下载只进入 build 旁的 `Cards/staging`，旧 AppData 不增长。

- [ ] **Step 5: 验证正式 Cache 与删除语义**

真实远程下载若完成一个 Bundle，确认 `.tmp` 删除且 `Cards/cache` 增长；网络不足时以 Task 2 的小 Bundle PlayMode 结果证明正式 cache，并明确 Player 只验证 staging。关闭 Player 后，仅对已解析且严格位于 `%LOCALAPPDATA%/Temp/FYP-PortableCardContent-Build` 的临时 build 目录执行整目录删除，确认 EXE 与 `Cards` 同时消失；不得删除旧 AppData。

- [ ] **Step 6: 最终验证和审查**

```powershell
git branch --show-current
git diff --check 3a17dbfe..HEAD
git log --oneline --decorate -6
git status --short
```

执行独立 Spec/Quality review。Expected: branch 正确，任务提交边界准确，Critical/Important 为 0；既有脏状态未被清理或混入提交。

- [ ] **Step 7: 更新交接记录**

在 `.superpowers/sdd/progress.md` 和 `online_photo.md` 记录提交、测试计数、Windows build/`Cards` 证据、旧 AppData 是否变化、非阻塞失败及踩坑。保持当前跟踪策略，不提交测试 XML、Logs 或临时 Player build。

---

## Final Acceptance Checklist

- [ ] Windows 新卡图临时/正式内容、Catalog 和 active 状态全部位于 EXE 同级 `Cards`。
- [ ] 仅替换 EXE 可复用原目录 `Cards`；删除整个游戏文件夹会同时删除全部新下载内容。
- [ ] Android/Editor 使用 `persistentDataPath/CardContent`。
- [ ] Windows 不可写或 Cache 注册失败时明确失败且不回退 AppData。
- [ ] 空间检查针对实际内容根目录所在卷。
- [ ] Card Content Scene 保持新路径且 SHA-256 不变。
- [ ] CardContent EditMode/PlayMode、真实 Unity Cache、Builder/Verifier 有新鲜 0-failure 证据，已知旧失败单列。
- [ ] Windows Player 构建成功且不内置源 PNG/远程 Bundle。
- [ ] 旧 AppData 未被自动递归删除。
- [ ] 最终审查无 Critical/Important。
