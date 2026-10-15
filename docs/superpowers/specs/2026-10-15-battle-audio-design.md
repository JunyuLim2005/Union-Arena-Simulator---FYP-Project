# 对战背景音乐与卡牌音效设计

## 目标

为 UA 对战场景加入温和的循环背景音乐，以及抽卡、出牌和角色登场音效。音频只反映已经确认的权威状态与表现动画，不改变领域规则、网络命令、快照顺序或现有动画时序。

## 音频素材

- 对战 BGM：OpenGameArt 的 [Slow Stride](https://opengameart.org/content/slow-stride) 中 `Slow Stride Loop.ogg`。
- 抽卡音效：OpenGameArt 的 [Card Game sounds](https://opengameart.org/content/card-game-sounds) 中 `Draw Card`。
- 出牌与角色登场音效：同一素材包中的 `Play card`。

上述素材均为 CC0。项目仍应在素材记录中保留作者、来源与下载日期，便于后续追踪。

## 方案选择

新增单一 `UABattleAudioController`，由 `UABattlePresenter` 已有的权威事件和动画 cue 驱动。控制器挂在 Presenter 所在对象上，集中持有 BGM 与 SFX 播放源。

未采用以下方案：

- 不把 `AudioSource` 分散到卡牌 Prefab；这会产生大量重复配置，也容易在重绘卡牌时重复触发。
- 不把音频播放细节继续写入 `UABattlePresenter`；Presenter 只负责把已确认的表现信号转交给音频控制器。

## 组件与配置

`UABattleAudioController` 使用两个独立的 `AudioSource`：

- BGM Source：进入对战场景后播放 `Slow Stride Loop.ogg`，启用循环，不在对象 Disable/Enable 时叠加启动第二份音乐。
- SFX Source：使用 `PlayOneShot` 播放短音效，允许多张卡连续演出时自然重叠。

控制器提供三个可序列化音频槽：Battle BGM、Draw Card、Play Card。BGM 与 SFX 音量分开配置，默认分别为 `0.25` 和 `0.8`。所有 Source 均为 2D 音频，不启用空间衰减。

## 触发规则

### 抽卡

每个实际开始播放的 `Draw` cue 播放一次 `Draw Card`。多张抽卡按现有 cue 队列逐张发声，因此声音与每张牌的动画起点一致。

首次快照、初始手牌、换手、recovery 以及重连恢复不会产生 Draw cue，因此不补播历史抽卡声音。

### 角色登场

每个实际开始播放的 `Entry` cue 播放一次 `Play card`。它覆盖从手牌、Sideline、Removed 登场，以及 Raid 顶层进入目标槽位的现有动画路径。

### Field 与 Event 出牌

Field/Event 卡没有 Entry cue。Presenter 在接受对应 revision 的权威 `CardPlayed` 事件后请求一次 `Play card`。

当同一 revision 已由 Entry cue 表现角色出牌时，不再从 `CardPlayed` 事件重复播放。去重只作用于音频表现，不修改或吞掉领域事件。

## 数据流

1. 场景启用音频控制器，BGM Source 开始循环播放。
2. Presenter 接收事件与权威快照，并按现有逻辑建立 Draw/Entry cue。
3. 动画控制器开始播放单个 cue 时，通知音频控制器播放对应短音效。
4. Presenter 处理 `CardPlayed` 时，仅为没有 Entry cue 的 Field/Event 出牌请求 Play Card 音效。
5. 控制器通过 SFX Source 播放音效；播放成功与否不参与动画或规则完成条件。

## 生命周期与异常处理

- 任一 `AudioClip` 缺失时静默跳过该声音，不抛异常，也不阻断对局。
- 重复启用组件不会创建额外 `AudioSource` 或叠加 BGM。
- 离开或禁用对战对象时停止 BGM；重新启用时从头播放一份。
- 动画被取消时不补播、回滚或重复播放已经开始的声音。
- recovery、首次同步与 MatchId 切换清空音效去重状态，且不播放历史事件。

## 测试

- 控制器：BGM 使用独立 Source、循环开启、音量正确，重复启用不会叠加播放。
- 控制器：Draw 与 Play Card 分别调用正确 clip；clip 缺失时安全静默。
- Presenter/动画集成：每个 Draw cue 开始时播放一次 Draw Card。
- Presenter/动画集成：每个 Entry cue 开始时播放一次 Play Card。
- 事件集成：Field/Event 的 `CardPlayed` 播放一次 Play Card。
- 去重：角色同 revision 的 `CardPlayed` 与 Entry cue 只播放一次。
- 恢复：首次快照、recovery、重连恢复和旧 revision 不播放历史音效。
- 回归：运行相关 EditMode/PlayMode 音频测试与 `FYP.UA.Networking.Tests`。

## 验收标准

- 进入 UA 对战场景后只播放一份温和循环 BGM。
- 每张权威抽卡在动画开始时播放一次 Draw Card。
- 每张角色登场在动画开始时播放一次 Play Card。
- Field/Event 出牌播放一次 Play Card，角色出牌不会双响。
- 重连、恢复和首次同步不补播历史音效。
- 缺少或播放失败的音频不影响规则、动画、输入或网络同步。

