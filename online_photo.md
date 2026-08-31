# 远程卡图任务交接摘要

更新时间：2026-08-21（Asia/Kuala_Lumpur）

## 我们在做什么任务

目标是把 Union Arena 卡图从 Unity `Resources` 中移出，改为通过公开 GitHub Releases 分发的远程 Addressables 内容：

- Windows EXE 和未来 Android APK/AAB 不再内置全部卡图。
- 玩家第一次启动时必须下载并校验全部卡图后才能进入游戏。
- 后续版本只下载发生变化的稳定分包。
- 已有完整旧缓存时，检查或下载更新失败仍可进入游戏。
- Windows 与 Android 分别构建适合平台纹理压缩的 catalog/AssetBundle。
- 玩家端不保存 GitHub Token，只访问公开 HTTPS URL。
- 功能完成并验证恢复包后，再单独、安全地清理 Git 历史中的约 1.69 GiB 卡图对象。

设计和计划：

- `docs/superpowers/specs/2026-08-20-remote-card-art-delivery-design.md`
- `docs/superpowers/plans/2026-08-20-remote-card-art-delivery-implementation.md`
- `docs/superpowers/plans/2026-08-20-card-art-git-history-cleanup.md`

## 当前工作位置

- Worktree：`C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl`
- 分支：`codex/remote-card-art`
- 当前 HEAD：`b9b83e65`
- 基于原 `codex/ua-eva-network-impl` 的 `9f1662fa` 创建。
- 设计和计划提交已 cherry-pick 到此分支：`f40d1141`、`abc85af8`。

不要在主工作区 `C:\Users\Inori\Unity\FYP` 的 `network` 分支继续这项实现。

## 已经完成了什么

### 基线与场景决策

- 找到 Unity Editor：`D:\Unity\6000.3.9f1\Editor\Unity.exe`。
- 开工前现有 MatchCore EditMode 基线为 `251/251` 通过。
- 用户确认使用一个全新的卡图下载场景，不把下载 UI 塞进测试版 `UA Network Bootstrap`。
- 计划中的 Build Settings 顺序应调整为：
  1. `Card Content Bootstrap`
  2. `UA Network Bootstrap`
  3. `UA Battle Zone`
  4. `UA Deck Builder Scene`
- 后续必须同步修改原先断言“三场景固定顺序”的网络验证器与测试。

### Task 1：Addressables 与程序集边界（完成）

提交：

- `dcf87f6d build: add addressables card content assemblies`
- `ed459092 test: compile card content assemblies`

结果：

- 安装并锁定 `com.unity.addressables` `2.7.6`。
- 建立 Runtime、Editor、EditMode tests、PlayMode tests 四个程序集。
- 增加真实编译 marker 和 smoke test，确认 Runtime 程序集实际引用 `Unity.Addressables` 与 `Unity.ResourceManager`。
- 聚焦 EditMode smoke test：`1/1` 通过。
- 任务复审通过；没有 Critical/Important。

### Task 2：确定性分组与源图归档（完成）

提交：

- `28daeda8 feat: configure deterministic remote card groups`
- `b9b83e65 fix: harden card content restore planning`

结果：

- 实现稳定命名：prefix、`cards-<prefix>` group、`images/<filename>` address、`ua-card-images` label。
- Addressables group 使用 `PackTogether`、`Remote.BuildPath`、`Remote.LoadPath`。
- 配置器递归发现 PNG，并在任何 Addressables mutation 前完成 profile、GUID、JSON、重复地址和占用地址验证。
- 配置失败保持 Addressables settings 零变化；相同输入连续配置保持幂等。
- 当前 `card-source-index.json` 是合法空索引，没有假 URL 或假 SHA。
- 源图 ZIP 按 prefix/entry 确定性排序，使用正斜线、固定时间戳和 SHA-256。
- 恢复流程已加固为私有副本、同一独占句柄校验/读取、全局规范化路径计划、私有 staging、目录切换和失败回滚。
- 已覆盖 Windows junction/reparse 越界、UNC/drive/反斜线路径、大小写和跨 ZIP 重复、文件/目录冲突、第二 archive 失败、发布移动失败与回滚。
- 最终 CardContent EditMode：`43/43` 通过；focused profile 验证 `9/9` 通过。
- 原审查发现的 1 Critical + 5 Important 已全部关闭；任务复审批准。
- 旧 `Assets/Resources/UA-Cards/images` 尚未移动或删除。

## 当前卡在哪

没有代码阻塞。当前是按用户要求在 Task 2 完成后主动暂停，尚未开始 Task 3。

需要后续明确解决的事实/风险：

1. 当前分支实际只有 **9,438** 张 PNG，不是旧计划记录的 9,439。Task 10 发布前必须以 JSON `ImageUrl`、磁盘文件和重复/缺失清单做对账，不能硬改验收数字。
2. Unity Package Manager 在本机遇到 TLS 证书链错误；之前仅对子 Unity 进程临时设置 `NODE_TLS_REJECT_UNAUTHORIZED=0` 才完成首次包下载。这个绕过没有写入项目或系统环境，但不应成为发布脚本的长期方案。
3. 真实源图恢复目前只打包 PNG，不保存 `.meta`。重复恢复可能造成 Unity GUID 漂移；Task 10 前必须确定 `.meta`/GUID 迁移与恢复策略。
4. `CardSourceArchiveTool` 当前较大，仍有非阻塞 Minor：下载 setup/poll 异常的 temp 清理与 timeout、成功切换后 backup 删除失败、stale Addressables group/entry 清理、本地可信 source 的 reparse 枚举、职责膨胀。不要在没有测试和范围判断时顺手大改。
5. Task 1 的公共 assembly marker 暴露第三方 `Type`，是最终整分支审查要重新判断的 Minor，不影响当前功能。

当前工作树还保留用户/流程状态，不能误提交：

- `Assets/Scenes/UA/UA Battle Zone.unity`（用户原有修改）
- `Assets/_Recovery/0 (4).unity` 与 `.meta`（未跟踪恢复文件）
- `.superpowers/sdd/*`（执行账本、brief、report）
- 本文件 `online_photo.md` 当前仅作为交接摘要创建，尚未提交。

## 下一步计划

用户明确恢复后，从 Task 3 开始，不要重做 Task 1/2：

1. Task 3：严格内容 manifest DTO、平台/URL/hash/总大小校验，以及 `active-version.json` 原子存储。
2. Task 4：可暂存下载后端；下载到 staging、客户端 byte size + SHA-256、导入 Unity Cache、catalog 安全激活。
3. Task 5：首次安装与旧版回退状态机、空间估算、Android 移动数据确认。
4. Task 6：Addressables Sprite lease、并发请求合并、引用计数和 UI binder。
5. Task 7：迁移所有 `Resources.Load<Sprite>` / `GetCardSprite` 同步调用者。
6. Task 8：创建新的 `Card Content Bootstrap` 场景，放在现有三个网络场景之前，并更新网络场景顺序测试。
7. Task 9：生成 Windows/Android manifests、完整 Release 内容和 GitHub 发布脚本。
8. Task 10：先解决 9,438/9,439 与 `.meta`/GUID，再迁移真实卡图、发布恢复包、验证 Windows/Android 构建不含卡图。
9. 全部分支审查通过后，才进入独立 Git 历史清理计划；force push 必须再次取得用户明确批准。

执行方式继续使用 subagent-driven development：每个 Task 一个新实现代理，完成后独立规格/质量审查，Critical/Important 清零才进入下一 Task。

## 绝对不要再踩的坑

1. **不要在错误分支/工作区实施。** 只在上述 worktree 的 `codex/remote-card-art` 工作。
2. **不要把用户未提交状态一起 stage/commit。** 每次提交都使用精确路径并检查 staged diff。
3. **不要在恢复包与哈希可公开下载、可重建之前移动/删除真实卡图。**
4. **不要把卡图继续放在 `Resources`，也不要把原始 PNG、`ServerData` 或 `CardContentPublish` 加入普通 Git 历史。**
5. **不要把 GitHub Token 写进 Unity、manifest、脚本默认值或 EXE/APK。**
6. **不要让 Addressables 配置器边改边验证。** 必须先构建完整 plan 并验证，之后才 mutation，否则异常会留下半配置状态。
7. **不要把 ZIP 直接解压到最终 SourceRoot。** 词法 `GetFullPath` 前缀检查不足以防 junction/symlink；必须保留私有副本、同句柄校验、全局冲突检测、staging 和回滚。
8. **不要校验 SHA 后关闭文件，再按原路径重开解压。** 这是 TOCTOU；解压内容可能不是已校验内容。
9. **不要只检查 `../`。** 还要处理 UNC、drive root、反斜线、`.`、大小写别名、跨 ZIP 重复和文件/目录冲突。
10. **不要假设卡图数量一定是 9,439。** 当前实测为 9,438，必须用数据对账决定正确值。
11. **不要让新下载场景破坏现有网络验证器。** 新场景 index 0 的同时，必须显式更新原三场景顺序测试和文档。
12. **不要用 `latest` 作为 catalog/Bundle 的长期地址。** 只有发现 manifest 使用 `latest/download`；manifest 内部必须引用不可变的具体 Release tag。
13. **不要在功能和恢复验证前清理 Git 历史或 force push。** 必须先 Git Bundle 备份、mirror rewrite、审计、人工批准和新 clone 验证。
14. **不要因为测试全绿就跳过安全审查。** Task 2 的 24/24 初版仍被审查找出真实越界写风险；必须继续保持实现后独立审查。

## 2026-08-22 Task 4 完成检查点

### 我们在做什么

继续在独立 worktree `C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl`、分支 `codex/remote-card-art` 实施公开 GitHub Releases + Unity Addressables 的远程卡图交付。当前功能任务仍按 Task 1–10 顺序执行；Git 历史清理仍是之后的独立破坏性计划。

### 已完成什么

- Task 3 已完成：严格 RFC 8259 manifest、不可变 tag URL、安全输入边界和原子 `active-version.json`；最终 EditMode `120/120`，独立审查通过。
- Task 4 已完成，提交：
  - `3b926ab0 feat: stage and activate remote card bundles`
  - `d011a42e fix: harden card content backend lifecycles`
  - `82310ca0 fix: close catalog cancellation ownership gaps`
- Task 4 现在具备：manifest 获取；临时文件下载；byte size/SHA-256/Hash128 校验；Unity Cache 导入；缓存命中；404/取消/无效 AssetBundle 分类；Catalog 成功替换与失败回滚；取消、Dispose、重叠 activation 的 locator/handle 所有权；stale `.tmp` sweep；完整 `FakeCardContentBackend`。
- Task 4 最终验证：CardContent EditMode `131/131`、PlayMode `8/8`。
- Task 4 经三轮独立审查，最终 `0 Critical / 0 Important / 0 Minor`，Task quality Approved。

### 当前卡在哪

没有代码阻塞。下一步是 Task 5：首次安装/旧版回退协调器、空间估算、Android 移动数据确认和 Bootstrapper 状态机。

仍必须保护的工作树状态：

- `Assets/Scenes/UA/UA Battle Zone.unity`
- `Assets/_Recovery/0 (4).unity` 与 `.meta`
- `.superpowers/sdd/*`
- 本文件 `online_photo.md`

### 下一步计划

1. Task 5：下载协调器、首次安装 fatal/旧缓存回退、空间与移动数据策略。
2. Task 6：Sprite lease cache 与 UI binder。
3. Task 7：迁移所有同步 `Resources` 卡图调用者。
4. Task 8：新增 `Card Content Bootstrap` 场景为 index 0，并更新网络场景顺序验证。
5. Task 9：Windows/Android manifest、内容构建与 GitHub Release 发布器。
6. Task 10：对账 9,438/9,439 与 `.meta`/GUID，迁移真实卡图、发布恢复包并验证玩家构建不内置卡图。
7. 全分支审查和验证通过后，才考虑独立 Git 历史清理计划。

### 新增的绝对不要踩的坑

1. 不要在 `CancellationToken.Register` 的任意线程直接调用 Unity API；callback 只发信号，`Abort` 必须回 Unity 主线程。
2. 不要在读取 Addressables handle 的 `Succeeded/Error/Locator` 前 Release；真实 handle 释放后 getter 会失效。
3. Catalog candidate 被取消、被 Dispose 或被更新一代 supersede 时，必须先移除已注册 locator，再且只 Release 一次 handle。
4. `Dispose` 清理 locator 抛异常时仍必须尝试释放 handle；两个清理动作不能互相短路。
5. 不要让测试 loopback server 的 async I/O 捕获 `UnitySynchronizationContext` 后再在主线程同步等待，否则会在 ModeService 后死锁且不生成 XML。
6. 不要把 Unity Test Runner 自动生成的 `InitTestScene*`、`TestResults-*` 或 `.slnx` 提交；也不要用清理这些生成物为理由触碰用户场景和恢复文件。

## 2026-08-23 Task 7 完成检查点

### 当前工作位置

- Worktree：`C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl`
- Branch：`codex/remote-card-art`
- 当前 HEAD：`96c459e7`
- `online_photo.md` 继续保持未跟踪、未提交。

### 已完成

- Task 5 完成并复审通过：首次安装、完整旧缓存回退、空间/移动网络策略、活动 manifest snapshot、内容寻址 catalog artifact；最终 EditMode `186/186`、PlayMode `9/9`。
- Task 6 完成并复审通过：Sprite lease cache、并发合并、引用计数、Binder generation/lifecycle；提交 `6cc4d1bc`、`196effdd`，最终 EditMode `192/192`、PlayMode `12/12`，0 findings。
- Task 7 主迁移提交 `b994d5c2`：移除 `Assets/Script` 中全部同步 `GetCardSprite(` 与 `Resources.Load<Sprite>("UA-Cards/` 调用，迁移 UI、manager、database 和网络 Presenter 到 `CardArtBinder`。
- Task 7 第一轮 reviewer 找到两项 Important：Addressables 惰性初始化前 locator 预检会误拒绝合法 key；Binder disable 后释放 lease，但 enable 时不会自行重绑。
- 修复提交 `c769f58d` 完成 Binder enable 自动重绑及 Presenter cache 生命周期覆盖。
- 最终修复提交 `96c459e7` 删除错误的显式初始化、共享 init task、locator-first 预检和全局 `ResourceManager.ExceptionHandler` 替换，恢复 `Addressables.LoadAssetAsync<Sprite>` 原生 lazy initialization；Editor-only runtime-data 预检严格区分真实 settings GUID、本地/file URI 与 remote URI。
- 最终验证：Loader `8/8`、Binder `7/7`、Presenter lifecycle `1/1`、CardContent EditMode `200/200`、PlayMode `21/21`、MatchCore `251/251`。
- Networking 为 `242/243`；唯一失败仍来自受保护未提交场景把 `对手 AP 0/0` 改成 `Enemy: AP 0/0`。场景不在提交中，修复前后 SHA-256 相同。
- 最终同步调用扫描零匹配；Task 7 独立复审结论为 `Spec compliance: Pass`、`Task quality: Approved`，`0 Critical / 0 Important / 0 Minor`。

### 当前卡在哪

Task 7 没有代码阻塞，已通过最终 gate。下一项是 Task 8：新建独立下载场景并调整 Build Settings。

仍有一个不属于提交的本地验证噪声：用户修改中的 `UA Battle Zone.unity` 将对手 AP 文本改为英文，导致 Networking 完整套件固定 1 项失败。不得为此覆盖用户场景或弱化既有测试；合并/最终验证时应在干净场景基线再跑一次。

### 下一步

1. Task 8：创建独立 `Card Content Bootstrap` scene 作为 build index 0，并将现有网络场景顺序移到 1–3、更新验证器与场景顺序测试。
2. Task 9：Windows/Android 内容构建、manifest 与 GitHub Release 发布脚本。
3. Task 10：解决 9,438/9,439 和 `.meta`/GUID，真实迁移/发布/玩家构建/离线 `file:` catalog 验证。
4. 全分支独立审查与最终验证通过后，才考虑独立 Git 历史清理；不要在本功能任务中 force push。

### 新增绝对不要踩的坑

1. 不要在 Addressables 初始化前用空 `ResourceLocators` 判断合法 key 不存在。
2. 不要把“清除我们自己的 faulted Task”误当成“Unity Addressables 全局初始化已经可重试”。
3. 不要让 Presenter 的地址缓存成为 lease 生命周期真相；Binder disable/enable 必须能独立恢复。
4. 不要为了让 Networking 全绿修改用户脏场景或弱化 `对手 AP` 测试。
5. 不要把 `.superpowers/sdd/*`、`online_photo.md`、测试 XML、`.slnx`、`_Recovery` 或用户场景加入提交。

## 2026-08-24 Task 10 进行中检查点

### 当前工作位置

- Worktree：`C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl`
- Branch：`codex/remote-card-art`
- 当前 HEAD：`546f2d39`
- `online_photo.md` 继续保持未跟踪、未提交。

### Task 8–9 与 Task 10 前半段已完成

- Task 8 已完成：新增独立 `Card Content Bootstrap` 场景为 build index 0，网络场景顺移到 1–3。
- Task 9 已完成并复审批准：Windows/Android 分平台 catalog、manifest、严格 GitHub Release publisher；最终 CardContent EditMode `222/222`、PlayMode `32/32`，PowerShell fake-GitHub 发布测试通过。
- Task 9 最终提交：`daf1f442`、`8c8b2237`、`50b28125`。
- 源图实测为 PNG `9,438` + `.png.meta` `9,438`，共 `18,876` 个 Git 跟踪文件；不存在第 9,439 张卡图的证据。
- Unity JSON `169/169`、Cloud JSON `173/173` 均能匹配卡图；其余图片属于完整卡库，不能按当前 JSON 引用数量删除。
- 恢复包 schema v2 同时归档 PNG 与 `.meta`，分别校验 SHA-256 与 GUID；schema v1 仅保留只读恢复兼容。
- 本地 `CardContentPublish/source-archives` 已生成 110 个 ZIP + v2 index，约 1.699 GiB；空目录恢复后 `18,876/18,876` 文件匹配，missing/extra/SHA/GUID mismatch 均为 0。
- Task 10 前半段提交：`58039d67`、`34dc866f`、`546f2d39`。
- Unity Android 模块已补齐并核验：OpenJDK 17.0.9、ADB 36、Android platform 34/35/36、Build Tools 36、CMake 3.22.1、NDK r27c（7,935 files、2,361,056,613 bytes、Clang 18）。
- 正确 worktree 的 Android target batch 已完成，日志 `Logs/task10-android-target.log` 明确返回码 0，并导入全部 `9,438` 张卡图。

### 当前卡在哪

GitHub 页面已确认当前账户登录且拥有 `JunyuLim2005/FYP`，但仓库明确是 **Private repository**。现有客户端设计不包含 Token，固定 manifest URL 又指向该仓库，因此 Private Release 不能成为玩家可匿名访问的内容源。

在执行任何发布或源图迁移前，必须由用户选择并授权以下之一：

1. 把 `JunyuLim2005/FYP` 改为 Public，继续使用计划中的固定 URL；或
2. 新建独立 Public 内容仓库，并同步修改 manifest 固定 URL、发布脚本和测试。

在该选择完成前，不能上传公开恢复包，也不能移动 `Assets/Resources/UA-Cards/images`。GitHub CLI 当前仍未授权；创建持久 OAuth 访问需要在实际执行前单独确认。

用户已选择方案 2：保留 `JunyuLim2005/FYP` 为 Private，并使用独立 Public 内容仓库。现已创建并通过匿名 GitHub API 验证：`https://github.com/JunyuLim2005/FYP-CardContent`，`private=false`、`visibility=public`。

URL 迁移提交为 `c453eba6 fix: publish card content from public repository`：Runtime latest manifests、manifest builder、publisher、测试与发布文档均改用 `JunyuLim2005/FYP-CardContent`；EditMode `226/226`、PowerShell fake publish tests、`git diff --check` 全部通过，独立复审 Spec/Quality 均 Pass、0 findings。Git 历史清理计划仍保留私有代码仓库 `JunyuLim2005/FYP` 地址。

本地恢复 index 已改用独立不可变 tag `card-source-v2026.08.24.1`，110 个 ZIP SHA-256 全部重新核对通过。当前仅等待用户授权 GitHub CLI 的持久 OAuth 登录；在授权前无法执行真实 Release 上传。

### 下一步

1. 授权 GitHub CLI；初始化 Public 内容仓库的 `main` 分支。
2. 使用 `card-source-v2026.08.24.1` 上传 110 个恢复 ZIP 与 v2 index；从匿名环境抽样及完整验证。
4. 公开恢复验证成功后，才迁移 9,438 PNG + 9,438 meta 到 `Assets/RemoteContent/UA-Cards/images` 并保持 GUID。
5. Configure Groups，真实构建 Windows/Android Addressables 并发布内容 Release。
6. 验证 HTTP 下载、artifact 哈希、`file:` catalog 激活和断网重启旧缓存。
7. 构建 Windows/Android 玩家并验证不内置源图与 `cards-*.bundle`。
8. 执行故障矩阵、更新 `docs/card-content-verification.md`、跑全套回归、精确提交旧跟踪文件删除。
9. Task 10 独立审查通过后，再做全分支审查；仍不执行 Git 历史重写或 force push。

### 新增绝对不要踩的坑

1. **任何 Unity batch 前必须断言 `projectPath` 是 worktree 绝对路径。** 曾误把一次 Android 验证指向主工作区，导致主工作区出现约 9,445 项 Unity 导入变更；已立即停止，未清理、未提交，不能再发生。
2. **不要把 `C:\Temp` 当作 `$env:TEMP`。** NDK 完整 staging 实际位于用户临时目录；错误路径判断曾造成“文件消失”的假象。
3. **不要使用 `Copy-Item -LiteralPath` 搭配通配符。** `-LiteralPath` 不展开 `*`，会产生空/残缺 staging；NDK 最终使用独立 robocopy staging，核对文件数/字节数/版本/clang 后原子 rename。
4. **不要因仓库已登录就假设 Release 可公开下载。** 必须同时验证仓库 visibility 和匿名 URL。
5. **不要擅自把 Private 仓库改为 Public。** 这是权限与代码公开范围决策，必须取得用户明确授权。
6. **不要在公开恢复包验证前迁移源图。** 本地 ZIP 成功不等于远端匿名恢复链路成功。

## 2026-08-26 Battle Zone Tile 统一完成检查点

### 我们在做什么

在独立 worktree `C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl` 的 `codex/remote-card-art` 分支上，让 Battle Screen 跟随 `codex/ua-eva-network-impl` 的 `abaafa47 (ui update)`，并在不改变玩家 Deck、Graveyard、Remove 位置的前提下，把它们统一成对手现有的深色 Tile、标题、数量及点击结构。Deck 不可点击，Graveyard 与 Remove 可点击。

### 已经完成了什么

- 设计与实施计划已经写入：
  - `docs/superpowers/specs/2026-08-25-ua-battle-zone-tile-parity-design.md`
  - `docs/superpowers/plans/2026-08-25-ua-battle-zone-tile-parity-implementation.md`
- 实现提交为 `498ffb1e fix: unify authoritative battle zone tiles`，只包含：
  - `Assets/Script/Editor/UANetworkSceneBuilder.cs`
  - `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
  - `Assets/Scenes/UA/UA Battle Zone.unity`
- 玩家三区继续使用原锚点与 `(100, 140)` 尺寸；双方三区统一经 `EnsureZoneTile` 创建深色 Tile。
- 玩家与对手的 Deck 均无 Button，Graveyard/Remove 均保留一个 Button；权威面板与 Presenter Provider 绑定保持不变。
- 修复 Scene Builder 第二次运行时旧引用已被销毁的问题；重复构建会从现有 `UAAuthoritativeZonePanelUI` 恢复控制引用。
- 同步 Phase Section、Opponent Zone Panel 与 SimHei TMP 默认材质，旧 `UABattleZonePanelUI` 保持停用。
- 聚焦验证：BattleZoneTiles、BuildVerifier、CardBootstrap 均为 `1/1 PASS`。
- 最终独立审查：Ready to merge，`0 Critical / 0 Important / 1 Minor`；Minor 仅是 legacy/authoritative 五个区域字段读取重复，不阻塞本次合并。

### 当前卡在哪

本 UI 任务没有实现阻塞，当前 HEAD 是 `498ffb1e`。完整 EditMode 两次均为 `528/530`：一个是已有响应式布局测试仍期望玩家行区 Y=0、实际约 190；另一个失败会在 BuildVerifier 与 Card Content Bootstrap 场景 YAML 测试之间随执行状态迁移，二者随后聚焦复跑都通过，判断为本任务范围外的测试状态污染。

工作树仍包含大量 Addressables、字体、Build Settings、测试场景/XML/Logs 等测试或既有修改，全部受到保护且未纳入 `498ffb1e`。`UA Battle Zone.unity` 当前相对 HEAD 显示 9 行换行符差异；忽略行尾空白后内容无差异，不应为清理状态而覆盖整个脏工作树。

### 下一步计划

1. 如需集成，由用户明确选择后再把 `codex/remote-card-art` 合并回目标分支；当前尚未自动 merge 或 push。
2. 单独修复完整 EditMode 的测试隔离：setup/teardown 必须恢复 Build Settings 与生成场景状态。
3. 可选重构 `UANetworkSceneBuilder` 中 legacy/authoritative 的区域字段读取，提取统一 `ReadZoneControls`。
4. 继续远程卡图 Task 10 时，仍遵守公开恢复包验证、真实内容发布、玩家构建验证和 Git 历史清理的既定顺序。

### 绝对不要踩的坑

1. 不要为了得到干净 `git status` 而还原或提交 Addressables、字体、Build Settings、测试 XML/Logs、生成场景或其他既有用户修改。
2. 不要重新摆放玩家 Deck、Graveyard、Remove；本次需求只是样式与点击结构统一，位置必须保持。
3. 不要给 Deck 添加 Button，也不要移除 Graveyard/Remove 的 Button 或权威 Presenter 绑定。
4. 不要把完整 EditMode 的第二项漂移失败误报为 Battle UI 回归；必须结合聚焦复跑与状态隔离证据判断。
5. 不要在用户未明确要求时自动合并、推送或执行 Git 历史重写。

## 2026-08-26 Windows 便携式 Cards 存储完成检查点

### 我们在做什么

让 Windows Player 把全部新卡图下载内容放到 EXE 同级 `Cards`，用户删除整个游戏文件夹时 EXE 与卡图一起移除；Android 和 Editor 继续使用 `Application.persistentDataPath/CardContent`。Card Content 启动 Scene 固定为 `Assets/Scenes/UA/Card Content Download Bootstrap.unity`。

### 已完成

- 设计提交 `3a17dbfe`，实施计划提交 `8709b27b`。
- Task 1 提交 `e62111c3`：集中式 `CardContentPaths`，Windows Player 使用 `<EXE目录>/Cards`，Editor/Android 使用 persistent data；聚焦 EditMode `3/3`。
- Task 2 提交 `10e35877`、`b478cf8e`、`ac26df7f`：Windows 注册 `Cards/cache` 为 Unity 写入 Cache；staging、catalogs、active JSON、磁盘空间检查统一消费同一组路径；初始化失败明确报错且不回退 AppData。聚焦 EditMode `6/6`、真实 Cache PlayMode `1/1`，独立复审通过。
- Task 3 提交 `3c61b055`、`82592474`：Build Settings、场景顺序常量及全部 Assets/ProjectSettings 测试引用改到新路径。旧路径零匹配；scene/meta SHA-256 与用户移动后的基线完全一致，未调用 Scene Builder。
- 最终回归：CardContent EditMode `251/251`；PlayMode `33 passed / 0 failed / 2 ignored`；Network Verifier `18/18`；真实 Unity Cache fixture `1/1`。
- Windows Player 构建 exit 0，构建中没有源卡图 PNG、`cards-*.bundle` 或远程 manifest artifact。
- 真实 Player 在约 4.6 秒创建 EXE 同级 `Cards/cache`、`Cards/catalogs`、`Cards/staging`。60 秒内没有完成远程 Bundle，因此此轮 Player 只证明便携式目录与 Cache 注册；正式 Cache 行为由真实 Unity Cache fixture `1/1` 覆盖。
- 临时验收 build 的精确目录已通过路径、reparse-point、进程检查后发送到 Windows 回收站；原位置的 EXE 与 `Cards` 同时消失，操作可恢复。

### 当前剩余情况

- Network Builder fixture 为 `3/4`；唯一失败是已知响应式布局测试，期望展开后 Y=0，实际约 49.77。本任务没有修改 Battle Scene 或弱化测试掩盖它。
- 旧版 `LocalLow/Unity/DefaultCompany_FYP` 在最终只读检查中只有 15-byte `__info`，但本轮启动前没有对这个精确旧路径做完整基线统计，因此不能声称其所有字节绝对未变化；没有观察到旧路径中的卡图 Bundle。
- Task 4 标准审查只有两个非阻塞 Minor：测试辅助方法命名和 `bool portable` 的表达方式。
- 尚未 merge 或 push。

### 下一步

1. 完成整个变更范围的最终代码审查。
2. 如最终审查无 Critical/Important，由用户决定是否合并到目标分支。
3. 后续单独修复响应式布局测试/实现，不与便携式存储提交混合。
4. 如需完整真实远程下载证据，可在网络稳定时让 Player 完成至少一个 Bundle，再验证 `.tmp` 清除、`Cards/cache` 增长与断网重启。

### 新增绝对不要踩的坑

1. 不要在 Windows Editor 使用项目根目录旁的 `Cards`；只有 `RuntimePlatform.WindowsPlayer` 使用便携式目录。
2. 不要在 `Cards` 初始化失败时静默回退 AppData，否则删除整个游戏文件夹无法清除下载内容。
3. Cache 测试 teardown 必须先恢复原写入 Cache，再按预期测试路径移除自己的 Cache；不能删除共享 Cache。
4. 不要格式化或重新保存 Card Content Scene/meta 来消除 trailing whitespace；它们必须保持用户移动后的原始 SHA-256。
5. 不要把“Player 创建 Cards 目录”误报成“远程 Bundle 已下载完成”。两者是不同验收证据。
6. 不要递归删除宽泛 Temp 或 AppData；只能对解析并严格核验的单一测试 build 根执行可恢复移除。

### 最终整体审查补充

- 最终审查范围：`3a17dbfe..82592474`。
- 结论：代码与规格角度 Ready to merge，`0 Critical / 0 Important / 2 nonblocking Minor`。
- 新鲜最终证据再次确认：CardContent EditMode `251/251`、PlayMode `33 passed / 0 failed / 2 ignored`、Network Verifier `18/18`、真实 Cache `1/1`；旧场景路径零匹配，Card Content scene/meta SHA-256 不变，mutable task diff check exit 0。
- `UANetworkSceneBuilderTests` 仍为 `3/4`，所以不能声称整个 finishing gate 全绿。该失败是已有响应式布局 Y 位置问题，不属于便携式 Cards 存储实现。
- 当前 HEAD：`82592474`；尚未自动 merge 或 push。

## 2026-08-27 Task 4 Zone Preview final validation / safe Player deployment

- Final EditMode command used Unity `6000.3.9f1` without `-quit`: `541 total / 539 passed / 2 failed / 0 skipped`. Existing failures were the disabled-scene invariant and the known authored-row Y drift (`49.769989` vs `0±0.5`); no production code was changed.
- Final `FYP.UA.Networking.Tests` PlayMode: `246 total / 243 passed / 3 failed / 0 skipped`. The two Presenter key failures for `images/UA44BT_EVA-1-084C` have focused-suite evidence in Task 3; `images/UA44BT_EVA-1-001C` appeared in this full Networking run, but the current materials have no complete historical baseline, so it remains an unwaived automated gate.
- Exact allowed verifier invocation `FYP.CardContent.Editor.CardContentPlayerBuildVerifier.BuildAndVerifyWindows` passed after moving stale staging output to `Build/CardContentVerification/Windows-preverify-backup-20260827-023022`: `Succeeded`, `0 errors`, `0 warnings`, source `2959`, packed `11`, build files `362`, forbidden `0`; no Scene Builder was called.
- Safe deployment backup retained at `D:\FYP-player-backup-20260827-024119263`. Fresh `FYP.exe` SHA-256 is `C7E054EDF3CD28B374E29139288D6D3CB0077A75F677EBD0DEA5EBDD91C53607`; fresh `UnityPlayer.dll` SHA-256 is `AACEAFD390EA6835CA3E687599A4CA8E02F8692C48EA1EAC3661086F2DA129A2`.
- `D:\FYP\Cards` before/after: `230 files / 3,508,435,605 bytes`; `active-version.json` SHA-256 before/after `D616B9656B350579FD801165EDF4C394F8F60DDB92AC7F06B7A283C12D5122A7`. `FYP.zip` SHA-256 before/after `DCE2B04D536CFDF52C76BFCDAA2ED5706DD4EA916E38F9B69B049A7C063AE125`. Cards and zip stayed in place.
- Real Player PID `268` launched with 1920x1080 arguments and was stopped exactly after startup log scan. Player.log had 0 `InvalidKeyException`, 0 missing `images/` key, and 0 card-art load failures; this does not prove card database loading. Exclusive fullscreen was rejected by DXGI and fell back to `FullscreenWindow`. No passing screenshot was captured or can be claimed; real screenshots must be added after manual two-person acceptance. Two-person Graveyard/Remove visual interaction remains an explicit manual gate.
- Four-scene/build-settings hashes were recorded in `.superpowers/sdd/task-4-report.md`; generated test scene/meta and Addressables/link side effects were restored. No commit/merge/push; original font/SDD dirty files remain protected.

### Focused diagnosis of the un-baselined `...001C` failure

- `TestResults-ZonePreview-001C-Focused.xml`: `1 total / 0 passed / 1 failed`; `ProductionServicesRoomClientCoordinatorAndRuntimeOwnerRecover` again fails on `InvalidKeyException` for `images/UA44BT_EVA-1-001C`, so it is not a full-suite-only flake. Unity PID `30360` was terminated by exact PID; `link.xml.meta` was restored to HEAD.
- Historical `TestResults-PlayMode.xml` (2026-08-25) records the same test `Passed` in a 277-test PlayMode run (`275 passed / 0 failed / 2 skipped`), but that run was not Networking-assembly-isolated. Scoped `git diff --name-only 5b765722..HEAD --` for `UANetworkCoordinatorTests.cs`, `AddressableSpriteLoader.cs`, `UANetworkBootstrapRuntimeOwner.cs`, and `UANetworkBattleBinding.cs` was empty (exit 0); unrelated `UABattlePresenterTests.cs` changes are outside that scoped claim.
- The test directly loads Battle Scene and manually calls `UANetworkBootstrapRuntimeOwner.HandleSceneLoaded`, bypassing Card Content Bootstrap/runtime catalog initialization; BattleBinding then applies a snapshot and CardArtBinder requests the real key. The historical pass may have inherited catalog/locator state from prior PlayMode tests. Classification: existing test-isolation debt exposed by isolated execution, not a Task 1–3 code regression. The gate remains non-green and is not claimed passed.
- This is a documentation/evidence follow-up only; build, deployment, backup, Player, Cards, and screenshot/manual-acceptance evidence are unchanged.

### Task 1–3 implementation commits referenced by this handoff

- `fc834ba7`: bind public zone top previews to their visible components.
- `2731931b`: restore card geometry after zone previews.
- `fd9d16c3`: wire card previews to visible zone tiles.
- `8312b2fd`: enforce Windows exclusive 1080p resolution.

## 2026-08-27 Final HEAD `fc114801` rebuild/deploy

- Final HEAD verified as `fc114801e38e7f04d24109067a85797a811b518c`. Final focused evidence: preview reuse `1/1`, `...001C` `1/1`, Presenter `44/46` (two `084C` failures), Networking `245/248` (two `084C` failures plus build-scene-order mismatch). Review found no code-level Important issue; CanvasGroup future-prefab concern is a deferred Minor.
- Fresh allowed `FYP.CardContent.Editor.CardContentPlayerBuildVerifier.BuildAndVerifyWindows` passed without Scene Builder: `Succeeded`, `0 errors`, `0 warnings`, source `2959`, packed `11`, build files `363`, forbidden `0`. Fresh `FYP.exe` SHA-256: `C7E054EDF3CD28B374E29139288D6D3CB0077A75F677EBD0DEA5EBDD91C53607`.
- New deployment backup: `D:\FYP-player-backup-20260827-033651625`; old `D:\FYP-player-backup-20260827-024119263` retained. `D:\FYP\Cards` before/after remained `230 files / 3,508,435,605 bytes`; active-version SHA-256 remained `D616B9656B350579FD801165EDF4C394F8F60DDB92AC7F06B7A283C12D5122A7`; FYP.zip SHA-256 remained `DCE2B04D536CFDF52C76BFCDAA2ED5706DD4EA916E38F9B69B049A7C063AE125`.
- Final Player PID `34408` launched with 1920x1080 arguments and was stopped by exact PID. Player.log scan found `0 InvalidKeyException`, `0 missing images/ key`, and `0 card-art load-failure` matches. No passing screenshot exists and no visual/two-player acceptance is claimed; screenshot evidence must be added only after manual acceptance. Test-generated link.xml/meta side effects were restored to HEAD. No code/font/Scene/Cards changes, commit, merge, or push.

## 2026-08-26 Card Content catalog 生命周期真实回归

- 根因：bootstrap scene 销毁时曾释放其 Addressables backend，导致已安装 catalog locator 随场景切换消失；`5f4180c2` 引入跨场景 `CardContentRuntimeOwner`，`33374435` 让 bootstrapper 借用 owner coordinator 并只释放显式测试拥有的 backend。
- 回归提交：`35894b5b test: cover card catalog lifetime regression`；公开 catalog 测试现在精确断言 `images/UA44BT_EVA-1-084C` 可按 `Sprite` 定位。
- 新鲜匿名 fixture：公开 Windows catalog SHA-256 `DA12C67DFF61F8D5973EB6AD3AFFF8EF28FC7CD4F898C2101CBA1EBD0DD935E0`，manifest content version `cards-v2026.08.24.1`。
- Unity 结果：公开 catalog 聚焦 `2/2`、Card Content EditMode `251/251`、带公开 fixture 的 Card Content PlayMode `38/38`，均为 0 failed / 0 skipped；日志明确记录精确 EVA regression Sprite address。
- 四场景基线在测试前完全匹配；完整 EditMode 的既有 `CardContentBootstrapSceneBuilderTests.BuilderRunsTwiceWithoutChangingBattleSceneAndWritesExactOrder` 曾生成原本缺失的 Card Content Bootstrap scene/meta 并改写 Build Settings。取得精确授权后仅清除了这三项测试污染，最终整个 baseline JSON 再次 `match=True`，Build Settings SHA-256 恢复为 `BFB9F20617617B4CADEDD980FDD9E5553FEDA765C95A58B936D1D3B8359CA37B`。
- Windows `BuildAndVerifyWindows` 实际构建成功：0 errors、1 warning、audit `ForbiddenEntries=0`，source/packed/build paths 为 2958/11/363；构建后 scene baseline 仍完全匹配。无 `-quit` 的 executeMethod 完成后未自动退出，仅在 PID/名称/创建时间/worktree/method 全部匹配后终止本次自有 Unity PID，未碰其他进程。
- 真实新 Player 使用 `D:\FYP\Cards` 的复制品，未启动旧 `D:\FYP\FYP.exe`。双端自动化确实进入 Battle Scene；client 截图显示 7 张手牌正面且其独立 log 对 `InvalidKeyException|No Location found for Key=images/|Failed to load card art` 为 0 匹配。host 与 client 共用同一复制 cache 时出现并发 cache move 竞争，host 因此有 `Failed to load card art`；最后一次独立-cache复跑因点击早于 Network UI 可交互而停留未连接。故 Player 证据为 **PARTIAL**，不能声称双端/field art 全绿。原始 `D:\FYP\Cards` 最终仍是 `cards-v2026.08.24.1`、224 files / 3,292,462,670 bytes。
- Task 3 commit 只含公开 catalog 测试；没有提交 UI、Presenter、CardDownloadView、scene、Build Settings、Addressables group、生成 XML/log 或 Player artifact。`online_photo.md` 保留既有内容并继续不提交。
- 最终审查范围 `132a6010..35894b5b`：Ready to merge，`0 Critical / 0 Important / 1 nonblocking Minor`。Minor 仅是 Owner PlayMode 测试可用 `try/finally` 或 `UnityTearDown` 加强断言失败路径的清理；不影响生产生命周期修复。组合 locator 生命周期测试不是计划硬性要求，现有三层证据分别覆盖 fake backend 跨 Scene/Dispose、public catalog 精确 Sprite key，以及真实 Player Bootstrap → Battle。
- 收尾重新核验：测试 XML 为 public catalog `2/2`、CardContent EditMode `251/251`、PlayMode `38/38`；scene/build-settings baseline mismatch `0`；提交文件 `7`、越界 UI/Scene/Build Settings 文件 `0`、`git diff --check` exit `0`。Windows build audit 为 `Succeeded`、`0 errors / 1 warning`、`ForbiddenEntries=[]`；Client Player 三类卡图错误均为 `0`。

## 2026-08-27 Card Content Bootstrap Scene 清理

- 已确认旧 Bootstrap Scene 文件及 `.meta` 均不存在，不进行恢复或重建。
- Build Settings 已收口为现有四个 enabled Scene，index 0 为 `Assets/Scenes/UA/Card Content Download Bootstrap.unity`。
- `CardContentBuildSceneOrder`、Scene Builder、Build Verifier 与相关测试共享同一四场景顺序。
- 测试契约提交为 `95a2371c`，生产配置迁移提交为 `9b1d1b61`。
- 本次未新增、移动或修改任何 Scene，也未处理 Zone Tile 或 Legacy Zone Component。
- 新鲜最终验证：Card Content EditMode `252/252`、Network Build Verifier `18/18`、Bootstrap PlayMode `110/110`，全部 0 failed / 0 skipped。
- Unity 测试生成器曾改写 Download Bootstrap Scene、删除 Addressables `link.xml/.meta` 并重新序列化 `AddressableAssetSettings.asset`；这些测试副作用均已按测试前基线精确恢复，未进入提交。

