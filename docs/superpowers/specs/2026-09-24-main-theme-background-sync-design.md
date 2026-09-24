# Main Menu 主题背景同步设计规格

## 目标

让 `UA Deck Builder Scene` 与 `UA Battle Zone` 使用和 `UA Main Menu` 一致的深蓝色背景，同时完整保留两个场景现有的 UI 布局、位置、尺寸、层级和交互。

## 视觉基准

`UA Main Menu` 的全屏 `Background` Image 使用以下颜色：

```text
{r: 0.035, g: 0.055, b: 0.09, a: 1}
```

Deck Builder 与 Battle Scene 应采用相同 RGB 值，使场景切换时背景主题保持一致。

## 实现范围

只修改以下两个场景中 `Main Camera` 的 `m_BackGroundColor`：

- `Assets/Scenes/UA/UA Deck Builder Scene.unity`
- `Assets/Scenes/UA/UA Battle Zone.unity`

目标序列化值为：

```text
{r: 0.035, g: 0.055, b: 0.09, a: 1}
```

不新增全屏背景 Image、Prefab、材质、主题组件或运行时代码。

## 布局保护

本修改不得改变以下内容：

- RectTransform 的锚点、位置、尺寸或 Pivot；
- Canvas 与 UI 对象层级；
- 字体、文案、按钮、Selection panel 或其他控件；
- 场景中的游戏逻辑和序列化引用。

工作区中两个场景已有的未提交修改必须原样保留，背景同步不能覆盖或回退这些修改。

## Battle Scene 本地 Main 对比规则

`UA Battle Zone` 继续以本地 `main` 分支的场景作为视觉基准。现有 parity canonicalizer 只额外忽略 `Main Camera` 的准确 `m_BackGroundColor` 标量，允许背景主题偏离本地 `main`；其他非文字视觉属性继续严格比较。

该例外不得扩展到其他 Camera 属性、Image 颜色或任意位置属性。

## 验收与测试

自动化验证应覆盖：

1. Main Menu、Deck Builder 与 Battle Scene 的目标背景 RGB 完全一致；
2. Battle Scene parity 测试只允许 UI 文字与 Main Camera 背景色差异；
3. 两个场景相对实施前没有新增 RectTransform 或 UI 布局变化；
4. 相关 EditMode 测试通过。

最终差异审计应确认生产修改仅包含两个场景各一处 Camera 背景色，以及为该例外增加的精确测试改动。
