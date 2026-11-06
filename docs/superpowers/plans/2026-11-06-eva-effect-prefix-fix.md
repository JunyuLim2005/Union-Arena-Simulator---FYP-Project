# EVA 英文效果数字前缀修正计划

用户在核对 EVA-1-080 的 `2`、EVA-1-079 的 `9` 后授权修复。继续在 `new-ui` 工作，不创建 worktree，不改 UI 或玩法代码。

## 修正范围与设计

已逐张将 16 张卡的英文首段与官方日文首效果对照：013、018、033、034、036、042、043、053、058、075、079、080、081、082、092、104。数字均位于效果标签之前，官方没有对应数字；真实数量位于标签之后或其他效果段。

仅在爬虫完成普通版优先选择后，对标准卡号和已确认的“数字＋空格＋首个效果标签”同时精确匹配的记录删除该数字前缀。原始页面解析结果、其他卡号、不同数字、其他效果段、名称及 Trigger 均保持不变。已经修好的来源再次导入时保持原样。相比全局正则删除，此方案不会误删未知卡牌的有效数字；相比仅在 UI 隐藏，它同时修正两个场景和未来内容更新的数据来源。

## 实施步骤

- [x] 添加回归：全部 16 项修正、源记录不被修改、真实数字/未知卡号/其他段不变，确认 RED。
- [x] 在 `eva_en_crawler.py` 的最终目录生成处加入小型明确映射，执行 GREEN 和 Python 全量。
- [x] 用已保存的真实 173 页重新生成 121 条目录，通过原 source transaction 同步正式和镜像；核对只有 16 条首段前缀改变，官方日文文件无语义改变。
- [x] 更新来源修正文档，记录两份英文新哈希。
- [x] 基于已发布的 schema-v2 内容构建双平台增量载荷，验证及检查只有数据 Bundle 更新；保留现有用户 UI 改动。
- [x] 在具体新版载荷可审阅后处理发布授权与交付，旧 Release 不覆盖。

## 当前验证

新增回归在修复前出现 16 个预期子用例失败；修复后 Python 全量 134/134 通过。
真实页面重建结果为 173 个印刷版本、121 条标准键、121 条翻译、0 缺失；断言确认只改变
上述 16 条记录的第一段数字前缀，其他文字、数字、名称、Trigger 和日文数据语义不变。

两份正式英文 JSON 的 SHA-256 均为：

`F008954030CBA78F5F06117CDC56C03966D3CC777DB4517256827DB6BA890E19`

本地证据：`Logs/EvaEnglish-Prefix-Red.log`、`Logs/EvaEnglish-Prefix-Green.log`；
重建和逐记录差异断言保存在 `.superpowers/sdd/2026-11-06-eva-effect-prefix-fix/regenerate.py`。

双平台增量 BuildAll 退出 0；载荷为 `CardContentPublish/eva-en-fix-2026.11.06.2`，
基线为已公开的 `eva-en-local-2026.11.06.1`。载荷共 8 个文件、7.87 MiB；
Windows/Android 各仅新增一个 611,093 字节的数据 Bundle，各继承 182 个既有卡图 Bundle。
`publish-card-content.ps1 -ValidateOnly` 通过；实际 Windows Bundle 实载测试 1/1 通过，
确认包内英文等于修正版全文、121 条均可解析、日文 MatchCore 数据不变。
证据：`Logs/EvaEnglish-Prefix-Build.log`、`Logs/EvaEnglish-Prefix-Validate.log`、
`Logs/EvaEnglish-tests/eva-prefix-bundle-smoke.xml`。

构建前已有 Settings 场景和两个 UI builder 脚本与构建后逐字节一致；64 项构建生成的
Addressables 配置/旧 ServerData 输出已恢复为构建前快照，完整差异保存在
`Logs/EvaEnglish-Prefix-build-side-effects.patch`。没有用 HEAD 覆盖用户原有 UI 工作。

## 公开发布

用户明确授权将上述 8 个文件公开至 `JunyuLim2005/FYP-CardContent`，tag 为
`eva-en-fix-2026.11.06.2`。现有发布脚本完成预检、草稿上传、公开发布及独立公开 HTTP
验证，退出码 0。两平台 latest manifest、catalog、新数据 Bundle、继承资源样本和
内容状态文件均通过检查，旧 Release 未覆盖或删除。

公开版本：[eva-en-fix-2026.11.06.2](https://github.com/JunyuLim2005/FYP-CardContent/releases/tag/eva-en-fix-2026.11.06.2)。
日志：`Logs/EvaEnglish-Prefix-Publish.log`。

已有英文功能的客户端无需重建程序，重启并经过 Card Content 启动下载页完成增量更新后
即可使用修正。尚未观察用户设备更新后的 GUI 结果；该交付已通过实际 Bundle 与公开下载验证。
