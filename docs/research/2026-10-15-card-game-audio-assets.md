# 卡牌对战项目音频素材候选（2026-10-15）

## 结论

建议先采用下面这一组。音效和菜单音乐为 **CC0 1.0**；对战音乐首选为 **CC BY 4.0**，可修改与商用，但发布时必须署名。无论授权是否强制，仍建议在游戏 Credits 记录作者和来源，方便之后追踪素材。

| 用途 | 首选素材 | 作者 | 为什么适合 | 授权 |
| --- | --- | --- | --- | --- |
| 菜单／组卡背景音乐 | [Chill Main Menu music](https://opengameart.org/content/chill-main-menu-music) | Augmentality（Brandon Morris；由 HaelDB 提交） | 页面明确说明为不抢注意力、可循环的菜单曲，并直接提供 OGG；适合卡组编辑、匹配等待等界面。气氛略带现代／神秘感。 | 页面标注 CC0（同时也提供 OGA-BY 选项）；可直接选择 CC0 使用 |
| 对战背景音乐 | [Indie Meditations FREE Music Pack](https://opengameart.org/content/indie-meditations-free-music-pack) 中的 `lvl_9_the_volcanic_ascent.ogg` | YannZ（Yanni Ziangos） | 温和、克制，但带一点危险与奇观感；比摇滚或史诗管弦乐更适合需要思考时间的动漫卡牌对战。官方页明确说明每曲 1:28、可完整循环，并提供 OGG。 | CC BY 4.0；Credits 需写 `Music by Yanni Ziangos a.k.a. YannZ CC BY 4.0`，并保留文件内 metadata |
| 抽卡 | [Card Game sounds](https://opengameart.org/content/card-game-sounds) 中的 `Draw Card` | HaelDB | 专为卡牌游戏制作；预览顺序中明确包含 Draw Card。 | CC0 |
| 出牌／使用卡牌 | [Card Game sounds](https://opengameart.org/content/card-game-sounds) 中的 `Play card` | HaelDB | 同一包中包含 Play card，音色与抽卡音保持一致；还附带 Shuffle、Tap、Untap、通知等后续可用音效。 | CC0 |
| 角色登场／卡牌飞入 | [Swishes Sound Pack](https://opengameart.org/content/swishes-sound-pack) | artisticdude | 13 个 WAV 呼啸音（4 个轻、9 个重）；轻音适合卡牌滑入，重音适合角色登场。角色落地时可再叠一层低音量冲击声。 | CC0 |
| 技能／效果发动 | [Magic Spell SFX](https://opengameart.org/content/magic-spell-sfx) | JaggedStone | 7 个短 OGG（`magical_1.ogg` 至 `magical_7.ogg`），页面明确用于施法，也说明可用于 UI；适合作为能量、技能或卡牌效果触发声。 | CC0；页面写明无需署名 |

## 温和对战 BGM 候选（已核验）

| 优先级 | 曲目 | 氛围与使用建议 | 循环／格式 | 授权核验 |
| --- | --- | --- | --- | --- |
| **首选** | [Indie Meditations FREE Music Pack](https://opengameart.org/content/indie-meditations-free-music-pack) — `lvl_9_the_volcanic_ascent.ogg` | 官方描述为有“紧张感，以及一点危险或奇观感”，但整体音乐包定位为温和、沉思、轻探索；能维持牌局张力，又不会催促玩家或盖过操作音效。 | 官方页明确写明每曲 **1:28、fully loopable**，并逐曲提供 OGG、MP3；另说明有 WAV 版本。 | **CC BY 4.0**；允许商用与非商用，必须按页面要求署名并保留 metadata。无 Content ID 声明，发布前仍建议留存页面与授权文本快照。 |
| 备选 1 | [Slow Stride](https://opengameart.org/content/slow-stride) — `Slow Stride Loop.ogg` | 缓慢、平滑、chill，适合更偏思考／休闲的对局；张力比首选更低。 | 页面直接称其为 song loop，并提供 OGG 与 FLAC。 | **CC0**；页面说明无需署名（作者欢迎自愿署名）。 |
| 备选 2 | [Heavenly Loop](https://opengameart.org/content/heavenly-loop) — `Heavenly Loop.ogg` | 梦幻、环境化、不抢注意力，适合较轻松或视觉演出较强的对局；官方建议单次场景约使用 1–2 分钟，短循环长期重复可能较明显。 | 页面明确写明 **seamless** loop，并提供 OGG 与 FLAC。 | **CC0**；页面说明无需署名（作者欢迎自愿署名）。 |

**推荐结论：** 使用 `lvl_9_the_volcanic_ascent.ogg` 作为常规对战 BGM。它是三者中唯一由作者明确描述带轻微紧张／危险感的曲目，同时仍属于温和、沉思取向；代价只是需要在 Credits 正确署名。若项目希望完全免署名，则改用 `Slow Stride Loop.ogg`。

## 备选素材

- 战斗音乐备选：[Battle Theme A](https://opengameart.org/content/battle-theme-a) — cynicmusic。管弦乐／铜管更强、偏史诗 RPG；CC0。页面没有明确说明无缝循环，导入 Unity 后应先检查首尾衔接。
- 轻快菜单备选：[Happy Adventure (Loop)](https://opengameart.org/content/happy-adventure-loop) — TinyWorlds。轻快 8-bit／chiptune；CC0。注意它只提供 MP3，页面评论指出 MP3 头部填充会形成循环间隙；使用前最好在音频编辑器中裁切并转成 OGG/WAV，或不要把它作为要求严格无缝的循环。
- 抽卡／落牌备选：[Casino Audio](https://kenney.nl/assets/casino-audio) — Kenney。50 个文件，官方标签包含 card、foley、casino、dice、chip；CC0，适合挑选更真实的纸牌摩擦／落桌声音。
- 通用交互备选：[Interface Sounds](https://kenney.nl/assets/interface-sounds) — Kenney。100 个按钮／界面短音；CC0，可补充选择、确认、取消、无效操作等反馈。
- 强登场／物理技能备选：[Impact Sounds](https://kenney.nl/assets/impact-sounds) — Kenney。130 个 impact／foley 音效；CC0。建议只以较低音量叠加在 swish 或技能音上，避免遮住卡牌操作反馈。

## 最小接入建议

1. BGM 先只接菜单曲和战斗曲各一首；BGM AudioSource 开启 `Loop`，战斗曲使用专门的 loop 文件。
2. 抽卡和出牌直接从 `Card Game sounds` 各取一个，保持操作音色统一。
3. 登场使用一条 swish；重要角色再叠一条很轻的 impact。
4. 技能效果从 `Magic Spell SFX` 选 2–3 个轮换，避免连续发动时听起来完全相同。
5. 在 Unity Import Settings 中，短音效建议使用 Decompress On Load；背景音乐使用 Streaming。最终音量仍需在实机上统一混音。

## 授权核验

- 菜单音乐与首选音效的官方资源页在 `License(s)` 或 `License` 字段中标注 **Creative Commons CC0**；首选对战音乐 `lvl_9_the_volcanic_ascent.ogg` 标注 **CC BY 4.0**，发布时必须按页面要求署名并保留 metadata。
- [Creative Commons CC0 1.0 官方说明](https://creativecommons.org/publicdomain/zero/1.0/)：可以复制、修改、分发及演出作品，包括商业用途，无需申请许可。CC0 不影响专利、商标、隐私或肖像等其他权利，也不代表作者为使用者背书。
- 因为本项目只使用音乐与抽象游戏音效，通常不涉及人物肖像或隐私；仍不要在宣传材料中暗示作者或素材站为游戏背书。

## 来源

- OpenGameArt 官方素材页：
  - https://opengameart.org/content/chill-main-menu-music
  - https://opengameart.org/content/indie-meditations-free-music-pack
  - https://opengameart.org/content/slow-stride
  - https://opengameart.org/content/heavenly-loop
  - https://opengameart.org/content/card-game-sounds
  - https://opengameart.org/content/swishes-sound-pack
  - https://opengameart.org/content/magic-spell-sfx
  - https://opengameart.org/content/battle-theme-a
  - https://opengameart.org/content/happy-adventure-loop
- Kenney 官方素材页：
  - https://kenney.nl/assets/casino-audio
  - https://kenney.nl/assets/interface-sounds
  - https://kenney.nl/assets/impact-sounds
- Creative Commons 官方 CC0 说明：
  - https://creativecommons.org/publicdomain/zero/1.0/
