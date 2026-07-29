# UA 卡牌异画去重设计

## 目标

避免 `download_images.py` 处理相同 `CardId` 的卡牌时，让 `_p1` 异画记录
覆盖普通卡图。

## 范围

- 修改 `Assets/Resources/UA-Cards/download_images.py`。
- 在 `Tests/UAData/` 下新增针对性的离线测试。
- 不修改 `ua_cards_cloud.json`。
- 自动化测试不得下载图片或访问网络。
- 不修改 crawler 解析逻辑或 Unity C# 代码。

## 筛选规则

先使用去除首尾空白后的 `CardId` 对卡牌分组。

1. `CardId` 唯一的卡牌保持不变。
2. 相同 `CardId` 同时存在普通图与 `_p1` 图时，保留普通图。
3. 某个 `CardId` 只有 `_p1` 图时，保留第一条 `_p1` 记录，避免整张卡丢失。
4. 没有有效 `CardId` 的记录分别保留，不把它们错误合并。
5. 筛选过程不得修改输入列表或其中的卡牌字典。
6. 每个有效 `CardId` 保持其第一次出现的位置；如果后续普通图替换先出现的
   `_p1`，只替换该位置的记录，不重新排列其他卡牌。

判断 `_p1` 时只检查图片 URL 路径中的文件名：扩展名前以 `_p1` 结尾即视为
异画。URL 查询参数不参与判断。

## 数据流程

`load_cloud_cards()` 继续原样读取并返回来源 JSON。

`download_images()` 与 `generate_unity_json()` 都必须先通过共享函数
`select_preferred_cards(cards)` 筛选卡牌，再执行后续处理。这样可以确保下载
图片和生成 Unity JSON 使用完全相同的卡牌集合。

当前 EVA 数据共有 173 条记录，其中有 4 组重复 `CardId`，因此筛选后的 Unity
输出预期为 169 条记录。

## 输出行为

- `ua_cards_cloud.json` 保持不变。
- 普通图继续下载到现有的、基于 `CardId` 生成的文件名。
- 同一卡号存在普通图时，不下载对应的 `_p1` 图。
- `ua_cards_unity.json` 对每个有效 `CardId` 只保留一条首选记录。
- 现有 `ImageUrl` 转换格式 `images/<安全化 CardId>` 保持不变。

## 错误处理

筛选过程不能隐藏其他格式错误。缺少 `CardId` 或图片 URL 无效的记录仍进入
原有的跳过或报错流程。

## 测试

离线测试需要验证：

- 无论输入顺序如何，普通图都优先于 `_p1` 图；
- 只有 `_p1` 图时仍保留该记录；
- 没有重复的卡牌保持内容和顺序不变；
- 没有有效 `CardId` 的记录不会被合并；
- 当前 EVA JSON 筛选后得到 169 条记录，并且来源数据不被修改。
