# 卡牌详情属性显示调整

用户指定日文与英文均将 BP、Energy Requirement、AP Cost 分行显示；英文需求值采用网页
Cost + Colors 的形式，例如 `6 Red`。继续在 `new-ui` 实施，不创建 worktree。

设计：只修改 Deck Builder 与 Battle 已共用的 `UACardDisplayText.FormatDetails`。
复用现有 `UACardDataParser.ParseRequiredEnergy` 的 Total 和 Colors，在英文模式下显示
总需求与英文颜色，省略颜色需求数量；多色用 ` / ` 连接，五色编码按网页显示为
`Rainbow`，无色数字保留数字。
日文模式保留官方原始需求值。无法解析的旧格式保留原文，避免详情显示抛错。
不改翻译目录、玩法解析器、网络数据、场景布局、字体、颜色或图片。

- [x] 新增日英三行显示与颜色格式回归，确认旧格式 RED。
- [x] 修改共用格式化逻辑并同步旧断言和预览示例，验证 GREEN。
- [x] 跑翻译显示与 Deck/Battle 相关回归，审阅差异并保留现有用户 UI 工作。

这是客户端显示代码变更；Editor 编译后可验收，已有 Player 需重新构建程序，单独下载
Card Content 不能更新客户端排版代码。无需新发内容包。

## 验证记录

- 旧格式在新增的 10 个用例中全部失败；Rainbow 单独复现为 1 个预期失败。
- 最终 EditMode 翻译显示类：22 通过、0 失败、1 个可选 Bundle 用例因未设置载荷路径跳过；进程退出 0。
- Battle Presenter 全类的 XML：367/367 通过；该轮 Editor 在退出阶段触及 runner 的 240 秒时限。
- 最终代码直接相关的 Deck/Battle 详情 PlayMode 再运行：1/1 通过，进程正常退出 0。
- 从已保存的真实网页结构化数据逐项核对，全部 121 个 EVA 标准卡号的 Cost + Colors 与现有总需求、颜色编码相符；五色卡 `EVA-P-001` 显示为 `4 Rainbow`。
- 预览 builder 只替换一条示例文字；反向替换后与本轮前的用户文件一致，没有纳入用户现有 Settings 样式修改。

证据在 `Logs/DetailStats-tests/`；网页核对脚本在
`.superpowers/sdd/2026-11-06-detail-stats/audit_web_stats.py`。
没有重新构建 Player，也没有发布新 Card Content。实际 GUI 渲染未重新截图；验证覆盖了
共享显示文本、属性分行及场景调用路径。
