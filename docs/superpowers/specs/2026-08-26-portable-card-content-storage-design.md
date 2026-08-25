# Windows 便携式卡图存储设计

日期：2026-08-26
分支：`codex/remote-card-art`

## 目标

Windows Player 将所有新下载的卡图内容放在 EXE 同级的 `Cards` 文件夹中。当前发行方式是让用户直接保留或删除整个游戏文件夹，因此删除游戏文件夹时，卡图下载内容也会一并删除。

Android 没有可写的“EXE 同级目录”，继续使用应用私有的 `Application.persistentDataPath/CardContent`。Android 卸载应用时由系统删除该目录。

## 非目标

- 本次不制作 Windows 安装器或卸载器。
- 本次不自动删除旧测试版已经写入 `AppData` 的 Unity Cache，避免误删不属于当前版本的内容。
- 本次不迁移、移动或重建 `Card Content Bootstrap` 场景。
- 本次不改变 manifest、Catalog 或 Bundle 的远程 URL 与校验规则。
- 本次不改变 Git 历史清理计划。

## 目录布局

Windows Player 中，若 EXE 位于：

```text
D:\Games\FYP\FYP.exe
```

则卡图根目录为：

```text
D:\Games\FYP\Cards\
├── active-manifest.json
├── active-version.json
├── catalogs\
├── staging\
└── cache\
```

各目录职责：

- `staging`：下载过程中的 `.tmp` 文件；成功导入、失败或取消后清除。
- `catalogs`：经过哈希验证的本地 Catalog JSON。
- `cache`：Unity AssetBundle Cache，保存正式下载完成的卡图 Bundle。
- `active-manifest.json`：最近成功激活的完整 manifest。
- `active-version.json`：最近成功激活的版本、Catalog URL 与 Catalog 哈希。

Android、Editor 和其他平台继续使用：

```text
Application.persistentDataPath/CardContent
```

Editor 不使用项目根目录旁的 `Cards`，防止 PlayMode 测试和编辑器预览污染仓库。

## 路径解析

新增一个只负责路径决策的运行时组件。它接收真实运行平台、`Application.dataPath` 与 `Application.persistentDataPath`，返回一个不可变的路径集合。

Windows Player 的 `Application.dataPath` 指向 `<EXE名称>_Data`。路径组件取其父目录作为 EXE 目录，并追加 `Cards`。只有 `RuntimePlatform.WindowsPlayer` 使用该规则；`WindowsEditor` 不得使用。

路径组件集中提供根目录、staging、catalogs、cache、active manifest 和 active version 路径。下载后端、两个 active store 及磁盘空间检查不得分别拼接不同目录。

## Unity Cache 配置

Windows Player 启动卡图协调器之前：

1. 创建 `Cards` 与 `Cards/cache`。
2. 使用 Unity `Caching` API 查找或注册 `Cards/cache`。
3. 将该 Cache 设为 `Caching.currentCacheForWriting`。
4. 再执行缓存命中检查、Bundle staging、Catalog 激活和 Addressables 资源加载。

这保证显式预下载和后续 Addressables 请求都写入同一个便携式 Cache。初始化必须幂等：同一进程重复进入 Bootstrap 场景时不得重复注册或切换到另一个路径。

Android、Editor 和其他平台不注册自定义 Cache，继续使用 Unity 默认 Cache。

## 启动与数据流

`CardContentBootstrapper` 首次创建协调器时执行以下流程：

1. 解析当前平台的 `CardContentPaths`。
2. 初始化所需目录和 Windows 自定义 Unity Cache。
3. 用统一路径创建 `AddressablesCardContentBackend`、`ActiveContentStore` 与 `ActiveManifestStore`。
4. 让磁盘空间检查针对实际卡图根目录所在卷，而不是固定检查 `persistentDataPath` 所在卷。
5. 按现有流程检查 manifest、下载、校验、缓存并激活内容。

现有 SHA-256、size、Hash128、临时文件清理、Catalog 原子替换、取消和旧版本回退语义保持不变。

## 错误处理

如果 Windows EXE 目录不可写、目录创建失败或自定义 Cache 注册失败：

- 不静默回退到 `AppData`，否则会违反便携式删除约定。
- 不开始 Bundle 下载。
- 下载界面显示明确的本地存储初始化失败信息，并允许用户把游戏文件夹移动到可写位置后重试。
- 已存在且完整的 `Cards` 内容不得因为一次初始化失败而被递归删除。

程序运行期间用户删除或锁定 `Cards` 时，沿用现有缓存/IO 失败路径，不能留下被标记为 active 的不完整版本。

## 旧测试数据

旧构建已经写入以下位置的内容不会由新版自动迁移或递归删除：

```text
%USERPROFILE%\AppData\LocalLow\DefaultCompany\FYP\CardContent
%USERPROFILE%\AppData\LocalLow\Unity\DefaultCompany_FYP
```

这是有意的安全边界。验收新版时可以在关闭旧 EXE 后手动清理这些测试数据，再确认新下载只增长 `<EXE目录>/Cards`。

## Card Content Scene 路径约束

用户已经把场景移动到：

```text
Assets/Scenes/UA/Card Content Bootstrap.unity
```

实现只更新 `CardContentBuildSceneOrder`、Build Settings 验证器及相关测试中的引用。不得把场景移回 `Assets/Scenes` 根目录，也不得以路径更新为理由重建或覆盖场景内容。

## 测试与验收

测试先于生产代码，至少覆盖：

1. Windows Player：`<dataPath父目录>/Cards`。
2. Windows Editor：`persistentDataPath/CardContent`，不得写入项目根目录。
3. Android：`persistentDataPath/CardContent`。
4. 所有子路径来自同一个根目录。
5. Windows Cache 注册幂等并成为当前写入 Cache。
6. 根目录或 Cache 不可写时返回明确失败，且不会回退到 AppData。
7. 磁盘空间检查使用实际卡图根目录所在卷。
8. 原有 Bundle 下载、完整性校验、缓存命中、取消清理及 Catalog 回退测试继续通过。
9. Build Scene 顺序引用新的 `Assets/Scenes/UA/Card Content Bootstrap.unity`，并且测试或建造器不移动该场景。

Windows Player 手动验收：

1. 清除本轮专用测试目录后，从可写文件夹启动 EXE。
2. 确认下载过程中只在 `<EXE目录>/Cards/staging` 出现 `.tmp`。
3. 确认完成后 Bundle 位于 `<EXE目录>/Cards/cache`，Catalog 与 active 文件位于 `Cards`。
4. 断网重启，确认使用 `Cards` 中的旧缓存进入游戏。
5. 确认本轮下载期间旧 `AppData` 目录没有新增卡图内容。
6. 关闭游戏并删除整个游戏文件夹，确认 EXE 与全部新下载卡图同时消失。

Android 验收：安装、下载、断网重启成功；卸载后应用私有卡图目录由系统删除。
