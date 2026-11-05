# EVA 英文卡牌文字实施记录

在 `new-ui` 分支直接实施，没有创建 worktree。功能及初始资料已落地，保留分支供后续使用；没有 push、merge 或远端 Release 发布。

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
