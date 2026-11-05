# Task 2：下载与 Unity JSON 共用异画筛选结果

## 状态

DONE

## RED 证据

先在 `test_download_images.py` 中加入三个流程测试，未修改生产代码。

- 下载流程实际处理了 3 条记录，预期为 2 条，测试失败。
- Unity JSON 实际输出了 3 条记录，预期为 2 条，测试失败。
- EVA 当前数据筛选测试通过：原始 173 条，筛选后 169 条。
- 失败原因正是两个流程尚未调用 `select_preferred_cards`，不是测试错误。

## GREEN 证据

在两个流程函数的输入处接入同一筛选函数：

- `download_images()` 使用 `select_preferred_cards(load_cloud_cards())`。
- `generate_unity_json()` 使用 `select_preferred_cards(load_cloud_cards())`。

验证结果：

- `Tests/UAData` 下全部 `test_*.py`：14/14 通过。
- downloader 测试：9/9 通过。
- EVA crawler 测试：5/5 通过。
- Python AST 语法检查：`syntax: PASS`。
- 测试全程离线，未访问网络。

## 改动

- 新增 3 个流程集成测试，覆盖下载筛选、Unity JSON 筛选、EVA 173→169 条基准。
- 将已完成的异画筛选函数接入图片下载和 Unity JSON 生成流程。
- 保持每个 `CardId` 第一次出现的位置；普通图替换异画时只替换记录，不移动位置。
- 保持无有效 `CardId` 的记录分别保留。

## 副作用核对

- 未修改 `ua_cards_cloud.json`。
- 未修改 `ua_cards_unity.json`。
- 未修改图片、crawler、C# 或其他项目文件。
- 流程测试的输出均写入临时目录。
- 未执行 stage/commit。

## 风险

- 本任务只验证流程筛选和离线行为，没有执行正式图片批量下载。
- 正式运行前仍需确认 Python 环境具备 `requests`；本次测试通过注入的离线 fake session，未验证真实网络传输。
