# UA 战斗区域 Tile 样式一致化设计

## 目标

让玩家的 Deck、Graveyard 和 Remove 控件，使用与现有对手控件相同的
Tile 外观及交互结构。玩家控件必须保留在当前场景已设定的位置。

## 范围

- 以 `codex/ua-eva-network-impl` 的 UI 更新作为 Battle Zone 的视觉参考。
- 令玩家和对手区域控件都具备相同的深色 `Image` Tile、标题文字、数量文字
  与 TMP 字体样式。
- 保留玩家 Deck、Graveyard、Remove 目前的锚点与尺寸；不可镜像、移动或以
  其他方式重新定位。
- Deck 仅用于显示数量；Graveyard 与 Remove 维持可点击，并为对应阵营打开其
  卡牌定义列表。
- 保留两个权威区域面板（`Player` 和 `Opponent`）及其现有 Presenter 绑定。

## 非目标

- 不改变战斗规则、区域数量、选择视窗资料或网络逻辑。
- 不重新设计对手区域位置，也不修改 Battle Screen 的其他部分。
- 不修改 remote-card-art 的 Addressables、Build 场景顺序或 Git 历史。

## 设计

`UANetworkSceneBuilder.EnsureAuthoritativeZonePanels` 会将既有玩家区域的
RectTransform 统一为目前由对手区域建立的相同 Tile 结构：

1. 复用每个玩家区域现有的 RectTransform，并保留其位置。
2. 调用共用 Tile 建造逻辑，建立或更新背景、`Label` 与 `Count` 子物件。
3. 以玩家 Tile 的数量文字和交互按钮，绑定 `Player`
   `UAAuthoritativeZonePanelUI`。
4. 对镜像后的对手 Tile RectTransform 调用相同的共用建造逻辑，再绑定
   `Opponent` 面板。

共用建造逻辑必须可重复执行：重复运行 Battle Scene 建造器时，只更新现有 UI
物件，不重复建立 `Image`、`Button`、`Label` 或 `Count` 元件。它也会确保不可
交互的 Deck Tile 不会保留旧场景布局留下的 `Button` 元件。

## 兼容性与失败处理

- 转换前仍必须能找到既有玩家控制项；若必要的 RectTransform 或绑定缺失，
  建造器应抛出清楚的 `InvalidOperationException`，而不是产生部分绑定的场景。
- 绑定权威玩家面板后，旧的 `UABattleZonePanelUI` 仍维持停用，以免两个元件
  同时更新同一组控制项。
- 建造器持续将 `UABattlePresenter.localZonePanelProvider` 绑定到玩家面板，
  并将 `opponentZonePanelProvider` 绑定到对手面板。

## 验证

编辑器测试会确认重新建造 Battle Scene 后：

- 玩家 Deck、Graveyard、Remove 的 RectTransform 位置不变；
- 玩家与对手 Tile 具有相同的视觉结构与深色背景颜色；
- 两方 Deck Tile 都不可交互，而两方 Graveyard、Remove Tile 都可交互；
- 恰好保留两个权威区域面板，并且 Presenter Provider 绑定正确；以及
- 可重复执行，且不会产生重复的 Tile 子物件或元件。

重新生成 Battle Scene 后，会执行相关 EditMode 测试及项目支持的 Unity 批次
模式测试命令。
