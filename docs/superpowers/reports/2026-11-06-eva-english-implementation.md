# EVA 英文卡牌文字实施记录

在 `new-ui` 分支直接实施，没有创建 worktree。初次交付仅完成本地构建验证；随后按用户对具体仓库和完整载荷的明确授权，公开发布了英文 Card Content，详情见下文。没有 push 或 merge 游戏源码分支。

## 功能与资料

- 默认 Japanese，Settings 的 Card language 可切换 English，Apply 后写入 PlayerPrefs。
- Deck Builder、牌组条目与 Battle Detail 共用显示解析；英文仅影响名称、效果与 Trigger 文字。玩法、网络和牌组权威数据仍为官方日文。
- 从 ExBurst 获取 173 个印刷版本，归并为 121 条 EVA 标准卡牌翻译，覆盖现有官方 EVA 的全部 121 个标准键。
- 按用户确认采用普通版效果：原始 BT/ST 普通版优先，其次无 ALT 的 UAPR/UAPB；名称、Trigger 或最高优先级普通版仍冲突时拒绝候选。七组实际差异见同目录的来源冲突报告。
- `download_images.py` 选项 4/5 同时处理英文；来源失败时保留已验证的上次英文资料。首次缺少英文时允许日文回退；已有英文或镜像损坏则阻止发布。
- receipt 记录英文文件哈希，并在构建后、验证后和发布前复核，防止处理中修改英文后继续发布。

正式英文与远端镜像 SHA-256 相同：

`E0834DCFE5B099C921347500D171B1166FDBFE1A27EE629DA58C43B9A082038E`

## 验证证据

| 范围 | 结果 | 本地证据 |
| --- | --- | --- |
| Python 最终全量，包含构建期间哈希变动保护 | 132/132 | `.superpowers/sdd/2026-10-29-eva-english-card-text/python-final.log` |
| Unity EditMode 全量，最终发布 gate 添加前 | 1197/1197 | `Logs/EvaEnglish-tests/eva-final-editmode.xml` |
| 后续发布、配置、目录与加载器针对性 EditMode | 70/70 | `Logs/EvaEnglish-tests/eva-review-fixes-green2.xml` |
| Settings 与 CardContent owner PlayMode | 21/21 | `Logs/EvaEnglish-tests/eva-task6-green.xml` |
| 完整 Networking PlayMode 首次运行 | 1016 通过，1 个旧字体断言失败 | `Logs/EvaEnglish-tests/eva-final-networking.xml` |
| 修正旧断言后整个 Bootstrap 测试类 | 152/152 | `Logs/EvaEnglish-tests/eva-bootstrap-style-green.xml` |
| 实际 Windows Bundle 加载 | 1/1 | `Logs/EvaEnglish-tests/eva-local-bundle-smoke2.xml` |
| Windows / Android Addressables 完整构建 | 两平台成功 | `Logs/EvaEnglish-LocalBuild.log` |
| 双平台本地发布载荷校验 | ValidateOnly 通过 | `CardContentPublish/eva-en-local-2026.11.06.1` |

Bundle 测试通过真实发布 catalog 获取内部资源 ID，加载包内日文与英文 TextAsset，确认 121 条翻译均可解析、样例显示为 `Rei Ayanami`，MatchCore 名称仍为日文、Trigger 仍为 Draw。

完整 Networking 回归发现一条在 `new-ui` 基线已存在的旧断言：要求 Network Bootstrap 状态字体为 SimHei。当前主题明确使用 Barlow 与 NotoSansJP 回退，因此只修正测试为检查现有主题字体及 CJK 回退，整个 Bootstrap 测试类随后通过。没有改动场景或字体；修正后没有重复运行全部 1017 项。

Addressables 自查覆盖 10,854 个唯一源地址，英文与日文数据地址均存在；345 个组引用中有 161 个既有失效引用，本次没有新增失效组引用。完整构建同步图片索引并按现有规则生成 UAPR 分组，因此配置差异大于纯英文数据改动；没有修改图片、UI 资源或日文卡牌语义。

## UI 与工作区

对照原始 `new-ui` Settings 场景，原有字体、颜色、图片属性不变。仅将 Settings card 高度从 860 调整至 960，增加语言行，并移动错误提示和底部按钮。1920×1080 与 1280×720 预览均已目视检查，无重叠。

预览保存在 `Logs/EvaEnglish-Settings-1920.png` 与 `Logs/EvaEnglish-Settings-1280.png`。测试与渲染副作用经用户明确授权还原，完整备份为 `Logs/EvaEnglish-test-artifacts-before-cleanup.patch`；Settings 语言控件和功能代码保留。

## 执行调整与验收边界

- 首次安装复用当前已验证的官方日文快照，通过真实 source transaction 安装英文，再分别执行真实 BuildAll 与发布 ValidateOnly；没有重新爬取全部日文系列，也没有执行远端发布确认步骤。
- 新增爬虫用标准库 HTMLParser 提取链接与 Nuxt 数据，没有增加依赖。
- 实际 Nuxt 的未定义状态引用、空 Trigger、无主效果和 UAPR 宣传卡键均已纳入解析回归。
- 最终审查者发现的真实 catalog 地址 gate、source-sync 事务测试与恢复流程摘要问题已修复；审查者随后因额度限制中止，未出具最终独立审查结论。剩余检查为作者自查。
- 尚未进行独立 Windows Player 的手动 GUI 验收；已完成编辑器 PlayMode、场景渲染与实际 Bundle 读取验证。
- 可选英文资源传输失败会回退日文；尚未新增该可选错误的运行时诊断日志。

## 后续：英文内容公开发布（2026-11-06）

用户报告 Settings 已选 English，但 EVA 在 Deck Builder 和 Battle 的效果文字栏仍为日文。检查实际 Windows Player `D:/FYP/Cards/active-version.json`，已安装版本为 `STEIN_GATE`；其缓存 catalog 有 `data/ua_cards_unity`，没有 `data/ua_card_text_en`。GitHub 当时的 latest 也仍是 `STEIN_GATE`，因此两个共用显示目录的场景均按既定规则回退日文。

本地已验证载荷包含英文地址。用户随后明确授权将 `CardContentPublish/eva-en-local-2026.11.06.1` 的全部 372 个文件（约 7.1 GiB，Windows/Android 完整内容）公开上传至指定的 `JunyuLim2005/FYP-CardContent` 仓库。发布前 ValidateOnly 再次通过，之后使用现有发布脚本创建草稿、上传、公开发布并完成全部公开 HTTP 完整性校验，退出码为 0。

公开版本：[eva-en-local-2026.11.06.1](https://github.com/JunyuLim2005/FYP-CardContent/releases/tag/eva-en-local-2026.11.06.1)

额外从两平台 latest 公共地址下载 manifest、catalog 和数据 Bundle，确认版本正确、英文地址存在、catalog 与本地验证版本字节一致、数据 Bundle SHA-256 同时匹配 manifest 和本地包。Windows 本地同一包此前已实载验证全部 121 条翻译。

| 平台 | 公开 CatalogHash | 公开数据 Bundle SHA-256 |
| --- | --- | --- |
| Windows | `14f1a182e062b9fa44ab3827a8f3e4ab` | `29F23C8CE97013CFAEA725A5689DBC6B3AEE0EA94C8584DBD554E68B3E01C9F1` |
| Android | `c2512e45294494645971c1bb0362832c` | `3F784585BB0D667D5011DCB35076334BB7DD71031089AB468D4B5F0EE3DA3924` |

证据：`Logs/EvaEnglish-ReleasePreflight.log`、`Logs/EvaEnglish-ReleasePublish.log`、`Logs/EvaEnglish-PublicVerification/english-public-proof.json`。客户端需重启并经过 Card Content 启动下载页完成更新，再进入 Deck Builder 或 Battle；本轮没有改动 UI 或玩法代码，尚未观察用户设备更新后的手动 GUI 结果。
