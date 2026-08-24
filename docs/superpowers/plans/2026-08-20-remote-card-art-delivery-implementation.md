# 远程卡图分发实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**目标：** 使用公开 GitHub Releases 托管 Windows/Android Addressables 卡图，使首次启动完整下载、以后增量更新、失败时回退到上一完整版本，并让玩家构建不再包含原始卡图。

**架构：** 新增独立的 `FYP.CardContent` 运行时程序集，将内容清单、下载后端、启动协调器和 Sprite 租约缓存隔离；Editor 程序集负责稳定分组、源图恢复、构建和发布。现有 UI 只通过 `CardArtBinder` 异步绑定卡图，不再直接读取 `Resources`。

**技术栈：** Unity 6000.3.9f1、Addressables 2.7.6、Unity Test Framework 1.6.0、Newtonsoft.Json 3.2.2、UnityWebRequest、PowerShell、GitHub CLI。

## 全局约束

- Windows 与 Android 必须生成不同的 catalog 和 AssetBundle。
- 玩家端不得包含 GitHub Token；所有下载均使用公开 HTTPS URL。
- 首次安装没有完整缓存时必须下载成功才能进入主界面。
- 已有完整缓存时，检查或下载更新失败必须继续使用旧版本。
- 新 catalog 只能在全部新 Bundle 完成并通过校验后激活。
- 卡图地址继续使用 JSON 中的 `images/<filename>`，全部加标签 `ua-card-images`。
- 游戏代码仓库 `JunyuLim2005/FYP` 保持私有；所有玩家可下载的内容发布到独立公开仓库 `JunyuLim2005/FYP-CardContent`。
- 最新清单发现地址固定为 `https://github.com/JunyuLim2005/FYP-CardContent/releases/latest/download/content-manifest-windows.json` 与 `https://github.com/JunyuLim2005/FYP-CardContent/releases/latest/download/content-manifest-android.json`；清单内 catalog/Bundle URL 必须指向具体 tag。
- 原始 PNG 与生成的 ServerData 都不得进入普通 Git 提交。
- 不修改或提交现有 `.plastic/*`、字体与 `network_implementation.md` 工作区改动。
- 执行 Unity 批处理命令前，将 `FYP_UNITY_EDITOR` 设置为 Unity 6000.3.9f1 的 `Unity.exe` 绝对路径。

---

## 文件结构

- `Assets/CardContent/Runtime/Manifest/CardContentManifest.cs`：清单 DTO 与结构校验。
- `Assets/CardContent/Runtime/Bootstrap/CardContentCoordinator.cs`：与 Unity UI 无关的启动状态机。
- `Assets/CardContent/Runtime/Bootstrap/CardContentBootstrapper.cs`：场景入口和进度事件。
- `Assets/CardContent/Runtime/Backend/ICardContentBackend.cs`：可替换、可测试的下载边界。
- `Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs`：GitHub、Unity Cache 与 catalog 实现。
- `Assets/CardContent/Runtime/Storage/ActiveContentStore.cs`：原子保存当前完整版本。
- `Assets/CardContent/Runtime/Sprites/CardSpriteProvider.cs`：合并并发请求及引用计数。
- `Assets/CardContent/Runtime/Sprites/CardArtBinder.cs`：把 Sprite 生命周期绑定到 UI Image。
- `Assets/CardContent/Editor/CardContentGroupConfigurator.cs`：确定性创建 Addressables 组、地址和标签。
- `Assets/CardContent/Editor/CardContentPublisher.cs`：构建两平台内容及生成清单。
- `Assets/CardContent/Editor/CardSourceArchiveTool.cs`：按前缀生成/恢复源图 ZIP 和索引。
- `Assets/CardContent/Tests/EditMode/*`：纯逻辑、协调器、缓存与 Editor 测试。
- `Assets/CardContent/Tests/PlayMode/*`：绑定器和启动场景测试。
- `Assets/Scenes/Card Content Bootstrap.unity`：玩家第一场景。
- `Tools/publish-card-content.ps1`：创建并验证 GitHub Release。

### Task 1：建立 Addressables 与可测试程序集边界

**文件：**
- 修改：`Packages/manifest.json`
- 修改：`Packages/packages-lock.json`（由 Unity 解析后生成）
- 创建：`Assets/CardContent/Runtime/FYP.CardContent.Runtime.asmdef`
- 创建：`Assets/CardContent/Editor/FYP.CardContent.Editor.asmdef`
- 创建：`Assets/CardContent/Tests/EditMode/FYP.CardContent.EditModeTests.asmdef`
- 创建：`Assets/CardContent/Tests/PlayMode/FYP.CardContent.PlayModeTests.asmdef`

**接口：**
- 产出：运行时命名空间 `FYP.CardContent`、Editor 命名空间 `FYP.CardContent.Editor`。

- [ ] **Step 1：添加 Addressables 依赖**

在 `Packages/manifest.json` 的 dependencies 中加入：

```json
"com.unity.addressables": "2.7.6"
```

- [ ] **Step 2：创建四个 asmdef**

运行时 asmdef 引用 `Unity.Addressables` 与 `Unity.ResourceManager`；Editor asmdef 引用运行时程序集、`Unity.Addressables.Editor` 并设为 Editor 平台；EditMode/PlayMode 测试程序集引用运行时程序集、NUnit，并设置 `optionalUnityReferences: ["TestAssemblies"]`。

- [ ] **Step 3：让 Unity 解析包并验证编译**

```powershell
& $env:FYP_UNITY_EDITOR -batchmode -quit -projectPath (Get-Location) -logFile Logs/card-content-package.log
```

预期：退出码 `0`，`Packages/packages-lock.json` 出现 `com.unity.addressables`，日志没有 `error CS`。

- [ ] **Step 4：运行空测试程序集**

```powershell
& $env:FYP_UNITY_EDITOR -batchmode -quit -projectPath (Get-Location) -runTests -testPlatform EditMode -testResults Logs/card-content-editmode.xml -logFile Logs/card-content-editmode.log
```

预期：退出码 `0`，测试结果文件生成且没有失败。

- [ ] **Step 5：提交**

```powershell
git add Packages/manifest.json Packages/packages-lock.json Assets/CardContent
git commit -m "build: add addressables card content assemblies"
```

### Task 2：实现确定性卡图分组与源图索引

**文件：**
- 创建：`Assets/CardContent/Editor/CardContentNaming.cs`
- 创建：`Assets/CardContent/Editor/CardContentGroupConfigurator.cs`
- 创建：`Assets/CardContent/Editor/CardSourceArchiveTool.cs`
- 创建：`Assets/CardContent/Editor/card-source-index.json`
- 创建：`Assets/CardContent/Tests/EditMode/CardContentNamingTests.cs`
- 创建：`Assets/CardContent/Tests/EditMode/CardSourceIndexTests.cs`
- 修改：`Assets/Editor/Cardtextureimporter.cs`
- 修改：`.gitignore`

**接口：**
- 产出：`CardContentNaming.GetPrefix(string fileName): string`、`GetAddress(string assetPath): string`、`GetGroupName(string prefix): string`。
- 产出：Editor 菜单 `Tools/Card Content/Configure Groups`、`Pack Source Archives`、`Restore Source Archives`。

- [ ] **Step 1：先写命名失败测试**

```csharp
[TestCase("UA44BT_EVA-1-001C.png", "UA44BT")]
[TestCase("UAPR_EVA-1-001.png", "UAPR")]
public void GetPrefix_ReturnsTextBeforeFirstUnderscore(string file, string expected)
    => Assert.That(CardContentNaming.GetPrefix(file), Is.EqualTo(expected));

[Test]
public void GetAddress_PreservesExistingJsonContract()
    => Assert.That(
        CardContentNaming.GetAddress("Assets/RemoteContent/UA-Cards/images/UA44BT_EVA-1-001C.png"),
        Is.EqualTo("images/UA44BT_EVA-1-001C"));
```

- [ ] **Step 2：运行测试确认失败**

运行 Task 1 的 EditMode 命令。预期：`CardContentNaming` 不存在导致编译失败。

- [ ] **Step 3：实现命名规则**

```csharp
public static class CardContentNaming
{
    public const string SourceRoot = "Assets/RemoteContent/UA-Cards/images";
    public const string Label = "ua-card-images";

    public static string GetPrefix(string fileName)
    {
        int split = Path.GetFileNameWithoutExtension(fileName).IndexOf('_');
        if (split <= 0) throw new ArgumentException($"Invalid card image name: {fileName}");
        return Path.GetFileNameWithoutExtension(fileName)[..split].ToUpperInvariant();
    }

    public static string GetAddress(string assetPath)
        => "images/" + Path.GetFileNameWithoutExtension(assetPath);

    public static string GetGroupName(string prefix)
        => "cards-" + prefix.ToLowerInvariant();
}
```

- [ ] **Step 4：实现组配置器并测试幂等性**

配置器枚举 `SourceRoot` 下 PNG，按 prefix 创建远程 group，设置 `BundleMode.PackTogether`，添加稳定 address 与 `ua-card-images` 标签。测试连续执行两次后 group、entry、label 数量不变，并验证所有 JSON `ImageUrl` 都存在对应 address。

- [ ] **Step 5：实现源图分包和索引**

索引格式固定为：

```json
{
  "schemaVersion": 1,
  "archives": [
    {
      "prefix": "UA44BT",
      "fileName": "source-ua44bt.zip",
      "url": "https://github.com/JunyuLim2005/FYP-CardContent/releases/download/cards-v2026.08.20.1/source-ua44bt.zip",
      "sha256": "64-lowercase-hex-characters"
    }
  ]
}
```

打包必须按 prefix 排序、ZIP entry 使用正斜线；恢复先验证 SHA-256，再解压到 `SourceRoot`，拒绝包含 `..` 或绝对路径的 entry。

- [ ] **Step 6：迁移导入规则与 ignore**

让 `CardTextureImporter` 同时匹配新 `SourceRoot`；在 `.gitignore` 加入：

```gitignore
/Assets/RemoteContent/UA-Cards/images/
/ServerData/
/CardContentPublish/
```

此任务只准备目标目录和工具，不删除旧 `Resources` 图片。

- [ ] **Step 7：运行测试并提交**

预期：EditMode 全部通过；`Configure Groups` 第二次运行无 diff。

```powershell
git add .gitignore Assets/CardContent Assets/Editor/Cardtextureimporter.cs
git commit -m "feat: configure deterministic remote card groups"
```

### Task 3：定义内容清单与活动版本存储

**文件：**
- 创建：`Assets/CardContent/Runtime/Manifest/CardContentManifest.cs`
- 创建：`Assets/CardContent/Runtime/Storage/IActiveContentStore.cs`
- 创建：`Assets/CardContent/Runtime/Storage/ActiveContentStore.cs`
- 创建：`Assets/CardContent/Tests/EditMode/CardContentManifestTests.cs`
- 创建：`Assets/CardContent/Tests/EditMode/ActiveContentStoreTests.cs`

**接口：**
- 产出：`CardContentManifest.ParseAndValidate(string json, RuntimePlatform platform): CardContentManifest`。
- 产出：`IActiveContentStore.Load()`、`Save(ActiveContentVersion)`、`Clear()`。

- [ ] **Step 1：写清单校验失败测试**

覆盖：schema 不是 1、平台不匹配、重复 bundle 名、非 HTTPS URL、负数大小、非 64 位小写 SHA-256、空 catalog URL。每项断言抛出 `CardContentManifestException`，消息包含字段名。

- [ ] **Step 2：实现 DTO 与严格校验**

```csharp
[Serializable]
public sealed class CardBundleRecord
{
    public string Name;
    public string Url;
    public long SizeBytes;
    public string Hash128;
    public string Sha256;
}

[Serializable]
public sealed class CardContentManifest
{
    public int SchemaVersion;
    public string ContentVersion;
    public string Platform;
    public string CatalogUrl;
    public string CatalogHash;
    public long TotalBytes;
    public List<CardBundleRecord> Bundles;
}
```

使用 Newtonsoft.Json 解析，校验 `TotalBytes == Bundles.Sum(SizeBytes)`，平台映射仅允许 `WindowsPlayer` 与 `Android`。

- [ ] **Step 3：写活动版本原子写入测试**

测试临时目录中 `Save` 产生有效 JSON、第二次保存替换旧版本、模拟残留 `.tmp` 不影响 `Load`、损坏 JSON 返回无活动版本而不抛出未处理异常。

- [ ] **Step 4：实现原子存储**

写到 `<path>.tmp`，flush/close 后使用同目录 `File.Replace` 或首次 `File.Move`；活动记录包含 `ContentVersion`、`CatalogUrl`、`CatalogHash` 与 `InstalledAtUtc`。默认路径为 `Path.Combine(Application.persistentDataPath, "CardContent", "active-version.json")`。

- [ ] **Step 5：运行 EditMode 测试并提交**

```powershell
git add Assets/CardContent
git commit -m "feat: add validated card content manifests"
```

### Task 4：实现可暂存的下载后端

**文件：**
- 创建：`Assets/CardContent/Runtime/Backend/ICardContentBackend.cs`
- 创建：`Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs`
- 创建：`Assets/CardContent/Runtime/Backend/UnityWebRequestTask.cs`
- 创建：`Assets/CardContent/Tests/EditMode/FakeCardContentBackend.cs`
- 创建：`Assets/CardContent/Tests/PlayMode/AddressablesCardContentBackendTests.cs`

**接口：**
- 产出：`LoadActiveCatalogAsync(ActiveContentVersion, CancellationToken)`、`FetchManifestAsync(Uri, CancellationToken)`、`IsBundleCached(CardBundleRecord)`、`StageBundleAsync(CardBundleRecord, IProgress<CardDownloadProgress>, CancellationToken)`、`ActivateCatalogAsync(CardContentManifest, CancellationToken)`。

- [ ] **Step 1：为本地 HTTP fixture 写失败测试**

PlayMode fixture 提供一个小测试 AssetBundle、正确/错误 SHA、404 URL。断言成功下载进入 Unity Cache；SHA 错误删除下载并返回 `IntegrityFailure`；取消返回 `Cancelled`；404 返回 `NetworkFailure`。

- [ ] **Step 2：实现 UnityWebRequest await 适配器**

`SendAsync` 用 `TaskCompletionSource` 包装 `UnityWebRequestAsyncOperation.completed`，取消时调用 `Abort()`，并始终在 `finally` 释放 request。

- [ ] **Step 3：实现 Bundle 暂存**

先用 `UnityWebRequest` + `DownloadHandlerFile` 下载到
`persistentDataPath/CardContent/staging/<bundle>.tmp`，同时累计
`downloadedBytes`。下载完成后检查 byte size 并流式计算 SHA-256；不匹配就删除
临时文件。校验通过后，用
`UnityWebRequestAssetBundle.GetAssetBundle(fileUri, Hash128.Parse(record.Hash128), 0)`
把本地临时文件导入 Unity Cache，再确认
`Caching.IsVersionCached(cachedAssetBundle)`，最后删除临时文件。任何退出路径都不得
遗留未登记的 `.tmp`。

- [ ] **Step 4：实现 catalog 激活顺序**

启动时先用活动记录的 immutable catalog URL 加载已缓存 catalog；远端不可达时仍以
Addressables catalog cache 为准。更新时用
`Addressables.LoadContentCatalogAsync(manifest.CatalogUrl, false)` 获得新 locator；只有
成功才替换当前 locator 并由调用者保存活动版本。失败时释放新 handle 并保留旧
locator。

- [ ] **Step 5：运行 EditMode 与 PlayMode 测试并提交**

```powershell
git add Assets/CardContent
git commit -m "feat: stage and activate remote card bundles"
```

### Task 5：实现首次下载与更新回退状态机

**文件：**
- 创建：`Assets/CardContent/Runtime/Bootstrap/CardContentState.cs`
- 创建：`Assets/CardContent/Runtime/Bootstrap/CardContentCoordinator.cs`
- 创建：`Assets/CardContent/Runtime/Bootstrap/CardContentBootstrapper.cs`
- 创建：`Assets/CardContent/Runtime/Bootstrap/IRuntimeEnvironment.cs`
- 创建：`Assets/CardContent/Runtime/Bootstrap/UnityRuntimeEnvironment.cs`
- 创建：`Assets/CardContent/Tests/EditMode/CardContentCoordinatorTests.cs`

**接口：**
- 产出：`EnsureReadyAsync(CardContentRequest, IProgress<CardContentProgress>, CancellationToken): Task<CardContentResult>`。
- 产出状态：`Checking`、`AwaitingMobileConsent`、`InsufficientSpace`、`Downloading`、`Validating`、`Ready`、`ReadyWithOldVersion`、`RetryableFailure`、`FatalFirstInstallFailure`。
- 产出：`IRuntimeEnvironment.GetManifestUri()`、`IsCarrierDataNetwork`、`TryGetAvailableBytes(out long bytes)`，测试使用 fake，玩家使用当前平台实现。

- [ ] **Step 1：写状态机表驱动测试**

至少覆盖：无缓存+成功、无缓存+manifest 失败、旧缓存+manifest 失败、旧缓存+新版成功、旧缓存+第三个包失败、无需更新、移动数据未确认、空间不足。每项断言最终结果、是否调用 Activate、是否保存版本及 progress 状态序列。

- [ ] **Step 2：运行并确认失败**

预期：`CardContentCoordinator` 不存在。

- [ ] **Step 3：实现最小协调器**

算法固定为：读取活动版本 → 加载已缓存的活动 catalog → 从当前平台固定 `latest/download` URL 获取清单 → 检查平台/空间/移动网络 → 过滤已缓存 Bundle → 顺序暂存并聚合 byte progress → 全部成功后激活 catalog → 原子保存版本。空间需求为缺失 Bundle 总 bytes 加上最大单个缺失 Bundle的临时文件空间和 10% 安全余量；无法可靠读取可用空间时允许继续并依靠下载错误回退。任何暂存失败时，有旧版本返回 `ReadyWithOldVersion`，无旧版本返回 `FatalFirstInstallFailure`。如果活动记录存在但活动 catalog 或任一必需 Bundle 已被系统清除，则该记录视为不完整安装并清除，不允许错误回退。

- [ ] **Step 4：实现 MonoBehaviour 桥接**

`CardContentBootstrapper` 在 `Start` 调用协调器，公开 `UnityEvent<CardContentProgress>` 与 `UnityEvent<CardContentResult>`，Android `Application.internetReachability == CarrierDataNetwork` 时暂停等待 `ConfirmMobileData()`。`Retry()` 创建新的 CancellationTokenSource；`OnDestroy()` 取消当前操作。

- [ ] **Step 5：运行测试并提交**

```powershell
git add Assets/CardContent
git commit -m "feat: add resilient card content bootstrap flow"
```

### Task 6：实现 Sprite 租约缓存与 UI 绑定器

**文件：**
- 创建：`Assets/CardContent/Runtime/Sprites/IAddressableSpriteLoader.cs`
- 创建：`Assets/CardContent/Runtime/Sprites/AddressableSpriteLoader.cs`
- 创建：`Assets/CardContent/Runtime/Sprites/CardSpriteProvider.cs`
- 创建：`Assets/CardContent/Runtime/Sprites/CardSpriteLease.cs`
- 创建：`Assets/CardContent/Runtime/Sprites/CardArtBinder.cs`
- 创建：`Assets/CardContent/Tests/EditMode/CardSpriteProviderTests.cs`
- 创建：`Assets/CardContent/Tests/PlayMode/CardArtBinderTests.cs`

**接口：**
- 产出：`AcquireAsync(string address, CancellationToken): Task<CardSpriteLease>`。
- 产出：`CardArtBinder.Bind(Image image, string address)`，自动取消旧请求并释放旧租约。

- [ ] **Step 1：写引用计数失败测试**

断言同地址两个并发 Acquire 只调用 loader 一次；释放第一租约不释放 handle；释放第二租约调用一次 Release；加载失败不会留缓存项；取消旧 Bind 后晚到结果不能覆盖新图片。

- [ ] **Step 2：实现 provider**

内部字典项保存共享 `Task<SpriteHandle>`、引用数与 loader handle。`CardSpriteLease.Dispose()` 只允许一次并回调 provider。失败或所有等待者取消时移除项；引用归零时调用 Addressables Release。

- [ ] **Step 3：实现绑定器**

`Bind` 立即显示序列化 placeholder、递增 request version、取消旧 token，等待租约后再次比较 request version；`OnDisable` 和 `OnDestroy` 都取消并释放。空地址或 `-` 只显示 placeholder。

- [ ] **Step 4：运行测试并提交**

```powershell
git add Assets/CardContent
git commit -m "feat: add reference-counted card sprite binding"
```

### Task 7：迁移全部同步卡图调用者

**文件：**
- 修改：`Assets/Script/CardTemplate&Database/Base/BaseCardDatabase.cs`
- 修改：`Assets/Script/CardTemplate&Database/UA/UACardDatabase.cs`
- 修改：`Assets/Script/CardTemplate&Database/Base/BaseCardUI.cs`
- 修改：`Assets/Script/CardTemplate&Database/Base/BaseDeckEntryUI.cs`
- 修改：`Assets/Script/CardTemplate&Database/Base/BaseDeckBuilderUI.cs`
- 修改：`Assets/Script/CardTemplate&Database/UA/UADeckBuilderUI.cs`
- 修改：`Assets/Script/Battle/Base/BaseBattleCardUI.cs`
- 修改：`Assets/Script/Battle/Base/BaseBattleManager.cs`
- 修改：`Assets/Script/Battle/Base/BaseBattleDetailPanel.cs`
- 修改：`Assets/Script/Battle/UA/UABattleManager.cs`
- 修改：`Assets/Script/Battle/UA/UABattleDetailPanel.cs`
- 修改：`Assets/Script/Battle/UA/UACardSelectionOptionUI.cs`
- 修改：`Assets/Script/Battle/UA/UAZoneViewerCardUI.cs`
- 修改：所有受签名变化影响的调用点。
- 创建：`Assets/CardContent/Tests/PlayMode/LegacyCardUiMigrationTests.cs`

**接口：**
- 消费：`CardArtBinder.Bind(Image, string)`。
- 产出：所有卡 UI 只传 `cardData.ImageUrl`，不再传同步 Sprite。

- [ ] **Step 1：写迁移守卫测试**

测试实例化基础测试 UI，调用 `SetupCard`/`Setup`/`Init` 后 fake loader 收到准确 `ImageUrl`。增加源码扫描 Editor 测试，断言 `Assets/Script` 中不存在 `Resources.Load<Sprite>("UA-Cards/` 和 `GetCardSprite(`。

- [ ] **Step 2：运行确认旧 API 导致失败**

预期：新签名不存在且源码扫描找到旧调用。

- [ ] **Step 3：修改基础 UI 签名**

改为 `SetupCard(T cardData, BaseDeckBuilderUI<T> manager)`、`Setup(T data, int count, BaseDeckBuilderUI<T> ui)`、`Init(T data)`；每处使用 `CardArtBinder.Bind(targetImage, data.ImageUrl)`。

- [ ] **Step 4：删除旧图片下载和同步接口**

从 `BaseCardDatabase` 删除 `ImageCache`、`GetCardSprite`、`GetCardImage`、`DownloadOrLoadImage`；从 `UACardDatabase` 删除 override。保留 JSON 解析和卡牌数据 API。

- [ ] **Step 5：逐个迁移 manager/detail/selection/zone 调用者**

删除抽象 `GetCardSprite` 链，让 prefab 创建后直接传 data；直接赋值 `cardImage.sprite` 的三处改为 `CardArtBinder.Bind`。完成后运行：

```powershell
rg -n 'GetCardSprite\(|Resources\.Load<Sprite>\("UA-Cards/' Assets/Script
```

预期：没有输出。

- [ ] **Step 6：运行全套测试并提交**

```powershell
git add Assets/Script Assets/CardContent
git commit -m "refactor: load all card art through addressables"
```

### Task 8：建立下载场景与玩家启动入口

**文件：**
- 创建：`Assets/CardContent/Runtime/UI/CardDownloadView.cs`
- 创建：`Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs`
- 创建：`Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`
- 创建：`Assets/Scenes/Card Content Bootstrap.unity`
- 创建：`Assets/CardContent/Tests/PlayMode/CardDownloadViewTests.cs`
- 修改：`ProjectSettings/EditorBuildSettings.asset`

**接口：**
- 消费：`CardContentBootstrapper` progress/result 事件。
- 产出：`CardContentProgress.CurrentBundleName` 独立承载当前 Bundle 身份，`Message` 继续只承载诊断文本。
- 产出：首场景在 Ready 或 ReadyWithOldVersion 后加载 `Assets/Scenes/UA/UA Network Bootstrap.unity`，且同一 View 生命周期只请求一次场景切换。

- [ ] **Step 1：写 ViewModel 映射测试**

断言 0/总量、下载中、移动网络确认、空间不足、可重试失败、旧版继续分别产生正确按钮可见性和中文状态文本；下载中显示当前 Bundle/group；速度使用 MiB/s，总量使用 MiB/GiB。

- [ ] **Step 2：实现 `CardDownloadView`**

序列化 TMP 文本、Slider、确认/重试/退出按钮；只订阅 bootstrapper 事件，不包含下载逻辑。Ready 使用 `SceneManager.LoadSceneAsync(nextScene)`。

- [ ] **Step 3：创建场景并调整 Build Settings**

使用确定性 Editor builder 创建场景；场景包含 EventSystem、Canvas、进度条、状态/当前 Bundle/字节/速度文本、移动数据确认面板、重试和退出按钮。Build Settings 固定为 Card Content Bootstrap index 0，UA Network Bootstrap/Battle Zone/Deck Builder 整体后移到 indexes 1-3；三个生产 Editor builder/verifier 共用一个不可变场景顺序契约，测试 expected 保持独立；不得重新加入 `SampleScene`。

- [ ] **Step 4：运行 PlayMode 测试并提交**

```powershell
git add Assets/CardContent Assets/Scenes/Card\ Content\ Bootstrap.unity ProjectSettings/EditorBuildSettings.asset
git commit -m "feat: add first-launch card download scene"
```

### Task 9：构建 manifest 与 GitHub Release 发布器

**文件：**
- 创建：`Assets/CardContent/Editor/CardContentPublisher.cs`
- 创建：`Assets/CardContent/Editor/CardContentManifestBuilder.cs`
- 创建：`Assets/CardContent/Tests/EditMode/CardContentManifestBuilderTests.cs`
- 创建：`Tools/publish-card-content.ps1`
- 创建：`docs/card-content-publishing.md`

**接口：**
- 产出：Unity 方法 `FYP.CardContent.Editor.CardContentPublisher.BuildAll`。
- 产出：PowerShell 参数 `-Tag`、`-Repository`、`-PublishRoot`。

- [ ] **Step 1：写 manifest builder 失败测试**

使用临时 bundle/catalog 文件，断言按文件名排序、总 bytes 正确、SHA-256 正确、Windows/Android URL 指向 `https://github.com/JunyuLim2005/FYP-CardContent/releases/download/<tag>/<asset>`，缺文件或重复文件名立即失败。

- [ ] **Step 2：实现双平台构建**

`BuildAll` 依次切换 `StandaloneWindows64` 与 `Android`，把当前 tag 写入 RemoteLoadPath，调用 group configurator并执行完整 Addressables content build，生成平台唯一文件名，并把每个平台当前 catalog 引用的全部 Bundle 放到 `CardContentPublish/<tag>`。即使 Bundle hash 未变化，也必须在新 Release 中存在；客户端仍依靠相同 hash 命中本地缓存而不重复下载。任何平台失败则整体退出非零，不上传半成品。

- [ ] **Step 3：实现 PowerShell 发布脚本**

脚本先用 `gh auth status`、验证 manifest 中每个文件大小/SHA，再执行 `gh release create $Tag --repo $Repository` 和 `gh release upload`。上传后用 `Invoke-WebRequest` 下载两个 `latest` manifest 与每个平台一个 Bundle，重新校验后才成功退出。

- [ ] **Step 4：记录完整命令**

```powershell
& $env:FYP_UNITY_EDITOR -batchmode -quit -projectPath (Get-Location) -executeMethod FYP.CardContent.Editor.CardContentPublisher.BuildAll -cardContentTag cards-v2026.08.20.1 -logFile Logs/card-content-build.log
.\Tools\publish-card-content.ps1 -Tag cards-v2026.08.20.1 -Repository JunyuLim2005/FYP-CardContent -PublishRoot .\CardContentPublish\cards-v2026.08.20.1
```

- [ ] **Step 5：运行测试并提交**

```powershell
git add Assets/CardContent Tools/publish-card-content.ps1 docs/card-content-publishing.md
git commit -m "feat: build and publish card content releases"
```

### Task 10：迁移源图、发布恢复包并验证玩家构建

**文件：**
- 移动但不跟踪：`Assets/Resources/UA-Cards/images/*` → `Assets/RemoteContent/UA-Cards/images/*`
- 修改：`Assets/CardContent/Editor/card-source-index.json`
- 修改：`Assets/Resources/UA-Cards/ua_cards_unity.json`（仅在地址验证发现扩展名或路径不一致时修改）
- 创建：`docs/card-content-verification.md`

**接口：**
- 前置：Tasks 1–9 全部通过。
- 产出：公开可恢复源图分包、Windows/Android 内容 Release、无卡图玩家构建。

- [ ] **Step 1：生成并校验源图分包**

运行 `Pack Source Archives`，确认 PNG 总数仍为 9,439、每个 prefix 只出现一次、所有 ZIP SHA-256 写入索引；上传分包后在空临时目录运行 `Restore Source Archives` 并逐文件哈希比较。

- [ ] **Step 2：迁移源文件并配置 Addressables**

在同一 PowerShell 会话中解析两个绝对目录并确认都位于 `C:\Users\Inori\Unity\FYP\Assets` 后再移动；运行 Configure Groups。不得删除 JSON、effect rules、`.py` 工具或未识别文件。

- [ ] **Step 3：发布真实 Windows 与 Android 内容**

执行 Task 9 的两个命令；从未登录环境使用公开 URL 下载 manifests 和抽样 bundles，验证无需 Token。

- [ ] **Step 4：构建并检查 Windows/Android 玩家**

生成 Build Report，断言没有路径包含 `UA-Cards/images`、`RemoteContent/UA-Cards/images` 或 `cards-*.bundle` 的本地内容。Windows 干净缓存完成全量下载；Android development build 使用 Android catalog。

- [ ] **Step 5：执行故障矩阵**

依次记录：首次断网、下载中杀进程、Bundle 404、hash 错误、旧缓存更新失败、移动数据确认、空间不足、清理缓存。每项把实际状态、预期状态与日志路径写入 `docs/card-content-verification.md`。

- [ ] **Step 6：运行全套回归并提交跟踪文件删除**

```powershell
& $env:FYP_UNITY_EDITOR -batchmode -quit -projectPath (Get-Location) -runTests -testPlatform EditMode -testResults Logs/final-editmode.xml -logFile Logs/final-editmode.log
& $env:FYP_UNITY_EDITOR -batchmode -quit -projectPath (Get-Location) -runTests -testPlatform PlayMode -testResults Logs/final-playmode.xml -logFile Logs/final-playmode.log
git add -u Assets/Resources/UA-Cards/images
git add Assets/CardContent/Editor/card-source-index.json docs/card-content-verification.md
git commit -m "chore: remove card art from player and git tree"
```

预期：测试零失败；`git ls-files Assets/Resources/UA-Cards/images` 无输出；被 ignore 的新源目录仍包含 9,439 PNG。完成后才允许执行独立的 Git 历史清理计划。
