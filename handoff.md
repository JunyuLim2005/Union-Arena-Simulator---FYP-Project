# UNION ARENA Unity 项目交接总结

## 2026-08-26 待实施目标：卡图抓取到 GitHub Release 的完整自动化

### 状态

- 当前仅完成需求确认与交接记录，**尚未修改或运行任何 Python 抓取、下载、Unity 构建或 GitHub 发布逻辑**。
- 实施位置固定为 worktree：`C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl`。
- 实施分支固定为：`codex/remote-card-art`。
- 不要在主工作区 `C:\Users\Inori\Unity\FYP` 修改另一份同名脚本。

### 已确认目标

更新以下两个脚本并建立完整发布入口：

- `Assets/Resources/UA-Cards/ua-crawler.py`
- `Assets/Resources/UA-Cards/download_images.py`

`download_images.py` 的菜单将新增“完整自动发布”选项，按以下顺序执行：

1. 使用 `ua-crawler.py` 抓取全部 UA 卡牌，而不是只抓 EVA。
2. 生成或安全更新 `ua_cards_cloud.json`。
3. 下载新增或变化的卡图并生成 `ua_cards_unity.json`。
4. 将卡图与数据同步到远程 Addressables 内容所需的位置，同时保护已有 Unity `.meta`/GUID。
5. 调用 Unity 的 `FYP.CardContent.Editor.CardContentPublisher.BuildAll`，构建 Windows 与 Android 的完整远程内容。
6. 调用现有 `Tools/publish-card-content.ps1` 先执行严格验证。
7. 验证全部通过后，要求操作者输入大写 `PUBLISH` 二次确认。
8. 二次确认后上传到公开仓库 `JunyuLim2005/FYP-CardContent` 的 GitHub Release，并执行现有匿名下载验证。

### 已确认交互和安全规则

- Release tag 由操作者每次手动输入，例如 `cards-v2026.09.01.1`。
- tag 必须是从未使用过的不可变 tag；禁止覆盖、复用、重命名或重新上传旧 Release。
- 自动流程不能在代码、配置、命令行历史或日志中保存 GitHub Token；继续使用独立完成认证的 GitHub CLI `gh`。
- 任一步骤失败就立即停止，不能继续发布部分内容。
- 抓取或下载失败时不能用不完整结果覆盖上一份可用 JSON。
- GitHub 上传前必须先完成本地构建产物验证；没有输入 `PUBLISH` 时绝不能创建正式 Release。
- 每次 Release 必须同时包含 Windows、Android catalog 及它们引用的全部 bundle。
- Card Content 启动 Scene 固定为 `Assets/Scenes/UA/Card Content Download Bootstrap.unity`；不要移动、复制或重建已废弃的旧 Bootstrap Scene，也不要新增第五个 Build Scene。
- 不自动 merge、push、清理现有脏工作树或执行 Git 历史重写。

### 恢复工作时的下一步

1. 继续 brainstorming，补齐失败恢复、源图同步与重复卡号策略的设计细节。
2. 提交设计文档给用户确认。
3. 设计确认后编写实施计划。
4. 使用测试优先方式修改 crawler/downloader，并以 fake `gh`/fake Unity 命令测试，避免测试阶段真实上传。
5. 最后才执行一次由用户明确触发的真实完整发布验收。

## 1. 我们在做什么任务

我们正在开发一个 Unity 的 UNION ARENA 卡牌战斗系统，主要分成三条线：

- 战斗规则：阶段、AP、能源、登场、移动、Raid、攻击、阻挡、退场等。
- 效果规则：把卡牌效果转成 JSON 规则，由 `UAActionExecutor` 自动执行。
- 卡牌数据管线：官网 crawler → `ua_cards_cloud.json` → 下载图片 → `ua_cards_unity.json` → Unity 读取。

当前重点已经转到第三条：**确保官网的发生产生能源正确抓取，并恢复图片下载和 Unity JSON 转换流程。**

## 2. 已经完成了什么

### 效果系统

已经建立或规划了：

- `UAEffectRule`
- `UAEffectAction`
- `UATargetRule`
- `UAEffectRuleDatabase`
- `UARuleManager`
- `UAActionExecutor`
- 卡牌关键词、BP Modifier、阻挡限制
- 多效果选择 UI
- 手牌、场上目标选择 UI
- 墓地、除外区查看 UI

目前执行器已经能处理部分基础动作：

```text
DrawCard
SendToOutside
ModifyBP
MoveCard
Active
Rest
Retire
ReturnToHand
RemoveFromGame
GainKeyword
LoseKeyword
BlockRestriction
PreventNextActive
```

### 战斗系统

已经处理或设计了：

- Draw / Move / Main / Battle / End 阶段
- 只有 Main Phase 可以正常使用卡牌
- 只有 Move Phase 可以主动移动场上角色
- Raid 需要检查 AP 和 Energy
- Energy 只统计 Energy Line 上的角色
- 场上卡牌显示当前 BP，手牌不显示
- 登场卡横置时只旋转卡图
- AP / Energy UI
- Deck、Graveyard、Remove Area 数量与查看
- Graveyard 和 Remove Area 的规则含义已经分开

### Eva 卡牌效果数据

已经从 `ua_cards_unity.json` 检查 Eva Red 2 的卡牌效果，并分类为：

- 当前可执行
- 部分可执行
- 等待 ActionExecutor 扩展

例如 `UA44BT/EVA-1-084C` 的抽 1 丢 1、`UA44BT/EVA-1-085R` 的二选一效果已经适合作为规则测试卡。

### Crawler 与能源

已经确认官网实际 HTML：

```html
<img
    src=".../ico_resource_energy_blue3.png"
    alt="青青">
```

两个能源可能在同一个 `<img>` 里，因此已经设计了新的解析格式：

```text
alt="青"       → 青1
alt="青青"     → 青2
alt="青青青"   → 青3
alt="青3"      → 3青1
alt="赤青"     → 赤1青1
```

同时给出了兼容解析这些格式的完整 `UACardTemplate.cs`。

### 下载与转换

已经给出了完整新版：

- `ua-crawler.py`
- `download_images.py`

新版 downloader 会：

- 从脚本所在目录读取 `ua_cards_cloud.json`
- 下载到脚本旁边的 `images`
- 检查 HTTP 状态和图片格式
- 生成 `ua_cards_unity.json`
- 为 Unity 输出 `images/CardId` 相对路径

此前没有直接修改这些代码文件。

## 3. 当前卡在哪

当前主要卡在“代码已经给出，但尚未完成实际运行验证”。

工作区最后检查到：

- `ua_cards_cloud.json` 有效。
- 共 `10446` 条卡牌数据。
- 全部 `10446` 条都有 HTTP 图片 URL。
- `ua_cards_unity.json` 比 cloud JSON 更旧，说明最新 cloud 数据还没有成功转换。
- 原本的 downloader 使用相对路径，导致从项目根目录启动时找不到 cloud JSON。
- cloud JSON 中有 `172` 组重复 `CardId`，主要是普通 AP 图与 `_p1` 平行图共用卡号。

效果系统方面仍然缺少：

```text
LookTopDeck
SearchFromTopDeck
AddToHand
PutBottomDeck
AttachFaceDownUnderTarget
DiscardAndSpecialSummon
PlayCardRested
DealDamage
```

能源系统目前只检查**总数量**，还没有真正检查颜色需求，例如：

```text
3青1
```

目前只检查是否有总能源 3，还不会检查其中是否至少包含 1 个青能源。

## 4. 下一步计划

建议严格按这个顺序继续：

1. 将新的 `ua-crawler.py` 和 `download_images.py` 放入同一个目录。

```text
Assets/Resources/UA-Cards/
```

2. 暂时不要重新抓取全部官网数据，先用当前有效的 `ua_cards_cloud.json` 测试 downloader。

3. 运行：

```text
download_images.py
选择 3
```

4. 确认：

```text
images/ 中出现正常 PNG
ua_cards_unity.json 更新时间发生变化
ImageUrl 变成 images/UA44BT_EVA-1-xxx
```

5. 回到 Unity，确认：

```text
JSON 能正常反序列化
卡牌图片能通过 Resources.Load 加载
两能源角色提供 2 Energy
```

6. 决定重复 `CardId` 的处理方案。初期建议同一卡号只保留一种图片，避免 Unity 卡牌数据库发生覆盖。

7. 数据管线稳定后，再继续补 `UAActionExecutor`。推荐顺序：

```text
LookTopDeck
AddToHand / SendToOutside
PutBottomDeck
SearchFromTopDeck
PlayCardRested
AttachFaceDownUnderTarget
AP / Energy cost modifier
```

8. 最后再根据卡牌原始效果自动生成或半自动生成 `ua_effect_rules.json`。

## 5. 绝对不要再踩的坑

- 不要用 `<img>` 数量判断发生产生能源数量。
- 不要用 `blue3.png` 文件名末尾的数字判断数量。
- 必须读取 `alt`，并统计重复颜色字符。
- 不要让 `EnergyReq` 和 `GeneratedEnergy` 共用同一个解析规则。
- 不要让 Python 输入输出路径依赖当前启动目录。
- 不要在字典外写：

```python
"ImageUrl": image_filename,
```

- 不要在定义之前使用 `image_url`。
- 下载图片时不要直接保存 `response.content`，必须先检查 HTTP 状态和内容类型。
- 不要假设 `CardId` 永远唯一；AP 平行图存在重复卡号。
- 不要在 crawler 数据稳定前继续批量生成效果规则，否则错误能源会污染规则测试。
- 不要混淆 Graveyard 和 Remove Area：
  - discard / SendToOutside → Graveyard
  - RemoveArea → Banished area
- Raid 不能绕过 AP 和 Energy，也必须实际支付 AP。
- 场上卡牌移动时，不要只根据临时 parent 判断原区域；拖拽过程中对象可能已经被重新挂载。
- 强制选择效果不能允许 Cancel。
- 继续保持“先看代码、只给代码、不直接修改文件”的工作方式；只有用户明确要求时才写入文件。
