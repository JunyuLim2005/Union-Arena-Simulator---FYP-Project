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

