# UA 卡牌异画去重 Task 1 报告

## 状态

已完成，严格遵循 TDD RED -> GREEN。

## RED 证据

先创建 `Tests/UAData/test_download_images.py`，随后运行：

```text
python -m unittest discover -s Tests/UAData -p test_download_images.py -v
```

测试成功导入 `download_images.py`，但 4 个测试因模块尚不存在
`select_preferred_cards` 而失败，核心错误为：

```text
AttributeError: module 'download_images_under_test' has no attribute 'select_preferred_cards'
```

## GREEN 证据

加入最小实现后重新运行同一测试命令：

```text
Ran 4 tests in 0.006s
OK
```

另外，`download_images.py` 和 `test_download_images.py` 均通过 `py_compile` 语法检查。

## 改动文件

- 新增 `Tests/UAData/test_download_images.py`
- 修改 `Assets/Resources/UA-Cards/download_images.py`
- 新增本报告文件 `art-dedup-task-1-report.md`

## 实现内容

- `is_parallel_art_url(image_url)` 从 URL 路径文件名识别 `_p1` 后缀。
- `select_preferred_cards(cards)` 按 `CardId` 去重。
- 普通图优先于平行图，只有平行图时保留平行图。
- 缺少 `CardId` 的记录保持原顺序。
- 不修改输入列表或卡牌字典。
- 本任务没有把筛选函数接入下载或 Unity JSON 生成流程。

## 自审与风险

- 未访问网络。
- 未修改任何 JSON、crawler、C#、图片或其他项目文件。
- 未执行 stage 或 commit。
- Task 2 仍需单独将筛选函数接入 `download_images()` 和
  `generate_unity_json()`；本任务刻意没有提前接入。

## Task 1 审查修复

根据审查意见，位置语义采用方案 1：每个 `CardId` 保持第一次出现的位置；
后续普通图只替换该位置的 `_p1`，不会移动其他卡牌。

### 新增回归测试

- `None`、缺失字段、空字符串、纯空白字符串均作为无效 ID，分别保留。
- `A_p1, B, A_normal` 的结果固定为 `[A_normal, B]`。

### RED 证据

先添加回归测试并运行：

```powershell
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' -m unittest discover -s Tests/UAData -p test_download_images.py -v
```

结果：6 个测试中 1 个失败，失败测试为
`test_invalid_ids_are_kept_as_separate_records`。当前实现将重复的
`None` 转换为字符串 `"None"` 并合并，符合预期 RED 原因。

### GREEN 证据

最小修复为先读取 `raw_card_id`，`None` 直接作为空 ID；其他值才执行
`str(...).strip()`。随后运行相同 covering test：

```text
Ran 6 tests in 0.005s
OK
```

语法检查命令：

```powershell
& 'C:\Users\Inori\.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe' -m py_compile 'Assets\Resources\UA-Cards\download_images.py' 'Tests\UAData\test_download_images.py'
```

结果：通过。

### 修复范围与 concerns

- 修改仅涉及 `download_images.py` 和 `test_download_images.py`；本报告为按要求追加的记录。
- 未接入 `download_images()` 或 `generate_unity_json()`。
- 未修改 JSON、crawler、C# 或图片，未联网，未执行 Git stage/commit。
