# Card Content Catalog 跨场景生命周期修复设计

## 背景

Windows Player 已成功下载并验证 `cards-v2026.08.24.1`：`D:\FYP\Cards` 中存在完整 manifest、catalog 和约 3.29 GB 的 110 个 Windows bundle。进入 Battle Scene 后，所有正面卡图仍显示为空白，Player 日志报告：

```text
UnityEngine.AddressableAssets.InvalidKeyException:
No Location found for Key=images/UA44BT_EVA-1-084C
```

卡牌对象、牌背、文字数据和 hover 行为均正常，因此 UI 不是故障来源。

## 根因

`CardContentBootstrapper` 在 Card Content Bootstrap 场景中创建并拥有 `AddressablesCardContentBackend`。远程 catalog 激活成功后，`CardDownloadView` 使用 `SceneManager.LoadSceneAsync` 进入 `UA Network Bootstrap`。默认单场景切换销毁原场景对象，随后执行：

```text
CardContentBootstrapper.OnDestroy()
→ AddressablesCardContentBackend.Dispose()
→ ReleaseActiveCatalog()
→ Addressables.RemoveResourceLocator(activeCatalogLocator)
```

因此下载完成、catalog 验证成功与 bundle 缓存成功都是真实的，但 Battle Scene 开始加载卡图前，提供 `images/...` 地址的 locator 已被移除。

## 目标

- 远程 catalog 从成功激活起持续可用，直到应用退出。
- Card Content Bootstrap 场景销毁后，Battle Scene 仍能定位并加载 `images/...` Sprite。
- 保留 retry、catalog 原子替换、旧版本回退和退出清理语义。
- 不修改任何 UI Component、卡牌 Image、hover、Presenter 或 Battle Scene。
- 不移动、重建或重新保存 `Assets/Scenes/UA/Card Content Bootstrap.unity`。

## 非目标

- 不修改卡图地址格式、JSON schema、GitHub Release 或 bundle 内容。
- 不重新下载已缓存的 3.29 GB 内容。
- 不处理当前工作树中的其他 Addressables、场景、字体或测试产物修改。
- 不改变自动抓取与 GitHub Release 发布目标；该目标继续处于待实施状态。

## 方案

新增一个非 UI 的 `CardContentRuntimeOwner`，作为应用生命周期内唯一的 Card Content runtime owner。

Owner 是一个独立的 `MonoBehaviour`：

- 首次由运行时 `CardContentBootstrapper` 请求时创建。
- 位于独立 GameObject 上，不挂载任何 UI Component。
- 使用 `DontDestroyOnLoad` 跨场景保留。
- 集中创建并持有 `CardContentPaths`、存储初始化结果、`AddressablesCardContentBackend` 和 `CardContentCoordinator`。
- 重复请求返回同一实例和同一 coordinator，避免加载多个相同 catalog locator。
- Owner 真正销毁时才 Dispose backend，释放 catalog handle 与 locator。

`CardContentBootstrapper` 继续负责当前下载操作、进度事件、重试、移动网络确认与取消，但运行时不再拥有 backend。它从 Owner 获取 coordinator。Bootstrap 场景销毁时只取消并清理属于本次操作的 cancellation source，不释放 Owner 持有的 catalog。

测试注入保持原语义：通过 `ConfigureForTests(..., ownedBackend)` 明确交给 Bootstrapper 的 fake backend，仍由 Bootstrapper 在销毁时 Dispose。这样现有隔离测试不会把测试资源泄漏到后续用例。

## 生命周期

```text
应用启动
→ CardContentBootstrapper 请求 Runtime Owner
→ Owner 初始化存储并创建 backend/coordinator
→ coordinator 下载、验证并激活 catalog
→ CardDownloadView 请求进入下一场景
→ Bootstrap 场景与下载 UI 被销毁
→ Runtime Owner 保留，catalog locator 继续注册
→ Network/Battle Scene 使用 CardSpriteProvider 加载 images/... Sprite
→ 应用退出或 Owner 被明确销毁
→ backend.Dispose() 释放 catalog handle 与 locator
```

## 错误处理

- Owner 初始化失败时不得创建半初始化的全局实例；异常继续由 Bootstrapper 转成现有 `RetryableFailure`。
- 重试不能重复创建 Owner 或重复注册相同 locator。
- Owner 销毁必须幂等；backend 最多 Dispose 一次。
- 测试或域重载后必须清除静态实例引用，避免引用已销毁的 Unity Object。
- 不通过跳过 `RemoveResourceLocator` 修复问题；catalog 替换与应用退出仍需要正确清理旧 locator。

## 测试设计

先增加会在当前实现失败的生命周期测试，再修改生产代码：

1. 创建 runtime owner 后重复获取只返回一个实例及同一 coordinator。
2. 模拟 Bootstrapper 完成并销毁，断言 runtime-owned backend 尚未 Dispose。
3. 模拟 Owner 销毁，断言 backend 恰好 Dispose 一次并移除 active locator。
4. 跨场景 PlayMode 测试：Owner 在单场景切换后仍存在，已注册 locator 仍可定位一个 `images/...` Sprite key。
5. 保留现有测试注入行为：Bootstrapper 明确拥有的 fake backend 在销毁时仍被 Dispose 一次。
6. 运行 CardContent EditMode、PlayMode、公开 catalog fixture 和 Network verifier 回归。
7. 使用现有 `D:\FYP\Cards` 构建/启动 Player，确认目标 EVA 地址不再产生 `InvalidKeyException`，卡图实际出现；此验证不得删除或重新下载已有 Cards 缓存。

## 验收标准

- 不修改 UI Component 或 Card Content/Battle 场景文件。
- 下载场景销毁后，远程 locator 仍存在且 `images/UA44BT_EVA-1-084C` 可作为 `Sprite` 定位。
- Battle Scene 正面卡图可见，Player 日志不再出现目标地址的 `InvalidKeyException`。
- 应用退出时资源仍被正确释放。
- 相关自动化测试通过，既有缓存不被清除或强制重新下载。
