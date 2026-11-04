# EVA Tutorial 验收清单

本清单用于 Windows Player 人工验收。自动测试通过不等同于下列视觉项目通过；所有未勾选项目均为待执行。记录 Player 构建版本、提交、Windows 版本、分辨率、执行人、时间及截图/录像路径；失败时记录课号、操作、实际文案和复现步骤。

## 入口与固定开局

- [ ] 从正常启动入口完成内容准备，进入 `UA Main Menu`，点击 `Tutorial`，经过 `UA Tutorial Bootstrap` 后进入 `UA Battle Zone`；无需 LAN/Online 房间或第二位玩家。
- [ ] 准备页显示 `Preparing Tutorial`、`Loading the fixed EVA lesson…`、`Back`；`Back` 返回 Main Menu。准备失败时显示 `Tutorial could not be prepared.`，仍可通过 `Back` 返回。
- [ ] 开局为 `Tutorial 1 / 8`，本地手牌顺序为 069、069、071、074、080、094、100；069 为 `UA44BT/EVA-1-069C`，074 为 `UA44BT/EVA-1-074U`。两张 069 要按高亮的具体实例操作。
- [ ] 固定本地 Life 首张是 084（`UA44BT/EVA-1-084C`），开局剩余牌库前两张为 085（`UA44BT/EVA-1-085R`）、074。未公开的 Life 保持背面，不能为了验收提前暴露身份；在后续抽牌/翻牌时确认这些卡。

## 八课路线与逐字文案

每课进度为 `Tutorial N / 8`，N 对应下表。正文中的大小写、标点、撇号和省略号均须逐字核对；系统处理和动画锁期间正文可暂时显示 `Opponent is taking a turn…`。

| 课 | 标题 | 正文（exact English） |
| --- | --- | --- |
| 1 | `Win the Battle` | `Reduce your opponent's Life to zero. Your Front Line attacks and blocks; your Energy Line provides energy.` |
| 2 | `Turn Phases` | `A turn follows Start, Movement, Main, Attack, then End. This game displays the automatic Start processing as Draw.` |
| 3 | `AP and Energy` | `Play the highlighted character to your Energy Line. AP is spent; energy remains as a requirement.` |
| 4 | `Opponent Turn` | `Opponent is taking a turn…` |
| 5 | `Movement` | `Move the highlighted character to your Front Line. It will stop providing Energy Line energy.` |
| 6 | `Main and Attack` | `Play one Energy Line character, then attack with the highlighted Active Front Line character.` |
| 7 | `Trigger` | `Choose No Block to see a Trigger. This tutorial will activate the Draw Trigger for you.` |
| 8 | `Block and BP` | `Block with the highlighted character. An attacker wins when its BP is greater than or equal to the blocker's BP.` |

- [ ] 第 1 课依序高亮 `Front Line`、`Energy Line`、`Life`、`Hand`、`AP`。每次 `Continue` 只推进一个目标，全程保持 `Tutorial 1 / 8`，场面、AP、Life、手牌和 Match revision 不变。第 5 次 `Continue` 才进入第 2 课。
- [ ] 第 2 课：核对阶段栏及 Start/Draw 解释，点击 `Continue` 进入第 3 课；阶段栏高亮不遮住说明和继续按钮。
- [ ] 第 3 课：点击高亮的阶段切换按钮，选择 `MAIN` 阶段；将高亮手牌 069 拖到 Energy Line。AP 消耗到 0，能量仍按 Energy Line 提供。等待入场动画完成，再通过阶段选择进入 `END`，在确认框点击 `Yes`。
- [ ] 第 4 课：等待脚本对手完成回合；对方把 074 放到 Front Line、069 放到 Energy Line。玩家不能操作。进入本地第二回合后自动拒绝额外 AP 抽牌；自然抽到 085，不应卡在额外抽牌确认框。
- [ ] 第 5 课：把第 3 课的同一张 069 从 Energy Line 拖到 Front Line。其 BP 为 1000，原 Energy Line 位置不再提供能量；进入第 6 课。
- [ ] 第 6 课：切到 `MAIN`，把高亮的另一张 069 放到 Energy Line，AP 剩余 1；切到 `BATTLE`。点击本地 Front Line 的 069，在卡牌操作菜单点击 `Attack`。在 `Choose life cards` 窗口选择显示顺序第一张并点击 `Confirm`；Tutorial 只高亮整个 opponent Life 区域，通用 modal 仅显示选中状态。对方 Life 从 7 减到 6。动画及对方自动处理结束后切到 `END` 并确认 `Yes`。
- [ ] 第 7 课：等对手第一击，在 `Block` / `Block this attack?` 对话框点击 `No`，即本课正文所称的 `No Block`。翻出的本地 Life 为 084；Draw Trigger 自动激活，不要求玩家手动处理其选项。随后本地 Life 为 6，手牌中 074 共两张。
- [ ] 第 8 课：对手第二击的攻击者是 074、BP 为 2000。在 `Block this attack?` 点击 `Yes`，再点击高亮的本地 Front Line 069 执行阻挡。1000 BP 的 069 被击败并移到 Outside；退场动画完成后出现 Summary。

第 1 课的五个目标共用 `Win the Battle` 标题，逐字核对下列正文。

| 高亮目标 | 正文（exact English） |
| --- | --- |
| `Front Line` | `Reduce your opponent's Life to zero. Your Front Line attacks and blocks; your Energy Line provides energy.` |
| `Energy Line` | `Your Energy Line provides energy. Energy is a requirement; it is not spent when you play a card.` |
| `Life` | `Your Life protects you. Reduce your opponent's Life to zero to win the battle.` |
| `Hand` | `Your Hand holds the cards you can play during your Main Phase.` |
| `AP` | `AP pays for playing cards. Your first turn begins with 1 AP.` |

## 每步错误输入、反馈和 Hint

对以下每行分别记录结果。错误输入后再次完成该步正确操作；验证反馈在正确推进后清除，再在下一步制造错误，确保看到本次新反馈，不能只观察上一步遗留文本。

| 时机 | 错误操作例子 | 预期 |
| --- | --- | --- |
| 第 1、2 课说明 | 点击遮罩、非高亮卡牌/阶段控件 | 不推进；遮罩点击显示 `Follow the highlighted step.`，`Continue` 仍有效 |
| 第 3、6 课切阶段前 | 请求额外 AP 抽牌或选不被要求的阶段 | 保持当前步骤和场面，显示新的 `Follow the highlighted step.` |
| 第 3、6 课打 069 | 把高亮 069 放到 Front Line，或尝试操作非高亮手牌 | 不消耗 AP、不放置卡；显示新的 `Follow the highlighted step.` |
| 第 3 课结束回合 | 选择非 `END` 的动作 | 不推进；正确结束仍能继续 |
| 第 4 课、自动处理、动画期间 | 连点手牌、拖牌、切阶段、攻击 | 系统锁生效，无额外提交、重复动画或场面变化；不得跳过演出 |
| 第 5 课移动 | 尝试提前结束回合或移动别的卡 | 目标 069 留在原位，显示新的 `Follow the highlighted step.` |
| 第 6 课攻击前 | 提前结束回合 | 不跳过攻击；显示新的 `Follow the highlighted step.` |
| 第 6 课 Life 选择 | 在 `Choose life cards` 窗口选择其他候选并点击 `Confirm` | 确认提交后不结算伤害，才应看到新的 `Follow the highlighted step.`；随后改选显示顺序第一张并点击 `Confirm` 完成。仅选择但未点击 `Confirm` 不会提交，也不应期待 feedback。 |
| 第 7 课第一击 | 点击 `Yes` 尝试阻挡 | 不误入第 8 课；显示新的 `Follow the highlighted step.`，随后 `No` 正常执行 |
| 第 8 课第二击 | 点击 `No`；进入选阻挡者后点 `Cancel blocking` 或别的卡 | 不跳过指定阻挡者；显示新的 `Follow the highlighted step.`，目标 069 仍可完成阻挡 |

- [ ] 重复普通遮罩点击和教学 gate 拒绝不会累计成 Recovery；场面、Life、AP、阶段不变。不可把三次普通错误点击当作三次真实处理器拒绝。
- [ ] 在可操作步骤停止有效操作：不足 6 秒没有 Hint，达到 6 秒显示 `Need a hint? Look for the highlighted card.`；错误点击不能重置此计时。
- [ ] 有效动作或教学目标变化后 Hint 隐藏并重新计时；Pause、Recovery、Fatal、Summary、系统步骤、动画未就绪期间均不显示 Hint。
- [ ] Hint 出现后暂停或等待动画，保持超过 6 秒再恢复操作。恢复后的 5.9 秒仍隐藏，达到新的 6.0 秒才显示。重复刷新同一步说明不会重新计时。
- [ ] 反馈、Hint、教练框与高亮边框均可读；高亮目标可点击/拖动，遮罩外区域阻挡输入，教练框不遮住需要操作的目标。

## Esc、恢复与终态

- [ ] 在可操作步骤按 Esc：正文为 `Tutorial paused.`；按钮为 `Resume`、`Restart Tutorial`、`Exit to Main Menu`。下层 Battle 输入停止。
- [ ] 点击 `Resume`，以及再次按 Esc，均返回原步骤、原场面；可继续正确操作。系统/动画处理中打开暂停时，关闭后演出与教学能够正常完成。
- [ ] 在已有手牌选择、阶段菜单或 Life 窗口时暂停/恢复，确认没有穿透点击、重复提交或旧窗口抢输入。
- [ ] Recovery 通过受控 QA 故障注入触发三次真实玩家命令处理器拒绝；不要修改发布场景、卡牌规则或手动点击来假造此条件。出现 `Retry Step`、`Restart Tutorial`、`Exit to Main Menu`，Battle 输入锁定；`Retry Step` 保留当前权威场面并恢复当前步骤。
- [ ] Fatal 通过受控 QA 故障注入触发真实系统命令拒绝或不可继续的脚本状态；标题为 `Tutorial cannot continue.`，仅有 `Restart Tutorial`、`Exit to Main Menu`；Esc 不解除 Fatal，无 `Retry Step`，不进入普通 MatchResult。
- [ ] Fatal 日志恰好记录一次 `TutorialFatal`，包含 `step`、`revision`、`commandType`、`reason` 或异常。后续帧、Retry 不重复输出。普通错误点击及三次玩家处理器拒绝恢复流程均没有 Fatal 日志，玩家 UI 只显示规定的英文错误文案。
- [ ] 上述故障注入若没有可用 Player QA 工具，应记录为“手动未执行”；可引用自动测试 `RealProcessorRejectionsShowRecoveryThenFatalOnlyRestartAndExit` 的结果，不能据此勾选 Player 视觉通过。
- [ ] 最后 Block 权威结算完成、退场动画尚未就绪时，标题保持 `Block and BP`，正文为 `Opponent is taking a turn…`，全屏遮罩锁定，没有 Summary、`Play Again` 或退出按钮。动画全部完成后才显示完成页。
- [ ] Summary 为 `Tutorial Complete`、`Tutorial 8 / 8`，只显示 `Play Again`、`Return to Main Menu`。底层输入锁定，Esc 不退出 Summary。正文完整显示下列八项回顾，逐项清晰可读且不与按钮重叠。

```text
1. Win the Battle: Reduce your opponent's Life to zero.
2. Turn Phases: Start → Movement → Main → Attack → End (Start displays as Draw).
3. AP and Energy: Spend AP; Energy Line energy remains a requirement.
4. Opponent Turn: Wait while your opponent acts.
5. Movement: Moving to the Front Line stops providing energy.
6. Main and Attack: Play cards, then attack with an Active Front Line character.
7. Trigger: Revealed Life can grant an effect; this Draw Trigger was activated for you.
8. Block and BP: An attacker wins with greater or equal BP; the blocker retires.
```

## 重启复现与退出

- [ ] 在至少第 3、5、7 课分别使用 Esc → `Restart Tutorial`，重新从第 1 课开始；没有旧手牌、旧提示、旧选择框、旧 Overlay 或残留动画。
- [ ] Summary 点击 `Play Again` 后再次走完全部八课；开局手牌顺序、069 实例对应角色、085 自然抽牌、084 Draw Trigger、074 数量、BP 结果均与首次一致。MatchId 和实例标识可重建，卡牌定义与顺序必须复现。Life/牌库完整隐藏顺序另以自动回归或受控 QA 状态证据核对；Player 只观察自然公开的次序，不提前翻开隐藏卡。
- [ ] Recovery/Fatal 的 `Restart Tutorial` 同样创建完整新局；重启后可再正常完成八课。
- [ ] 暂停/Recovery/Fatal 点击 `Exit to Main Menu`，Summary 点击 `Return to Main Menu`，均回到 `UA Main Menu`；没有持续运行的 Tutorial、叠加 EventSystem、残留 Battle 输入或后台对手动作。
- [ ] 返回后再次点击 `Tutorial` 可正常开始；Main Menu 的 LAN、Online、Settings、Deck Builder 等入口仍正常可用。

## Windows Player 视觉矩阵（均待人工执行）

每个分辨率均从 Main Menu 进入并走完八课；附完整录像及第 3/6/7/8 课、Esc、Summary 截图。自动 PlayMode 的 UI raycast/布局断言不能替代此矩阵。

| 分辨率 | 八课与完整文案 | 高亮/拖动/Life 窗口 | Hint/反馈/动画锁 | Esc/恢复/Summary/重启/退出 | 证据 |
| --- | --- | --- | --- | --- | --- |
| 1920×1080 | 待执行 | 待执行 | 待执行 | 待执行 | 待填写 |
| 1600×900 | 待执行 | 待执行 | 待执行 | 待执行 | 待填写 |
| 1280×720 | 待执行 | 待执行 | 待执行 | 待执行 | 待填写 |

- [ ] 各分辨率没有截字、溢出、遮住按钮、边框错位、半透明遮罩漏点、卡图空白或中文玩家文案；保留卡图本身的原始印刷内容。

## 自动验证与证据边界

自动回归应在同一提交上串行运行，每条命令设定超时且一次只运行一个 Unity；先备份全部 scene/meta、ProjectSettings、Addressables、字体、已有根 TestResults XML、workflow 和 tmp，finally 按字节恢复。Builder 后另核对 Tutorial/Main Menu/Battle/BuildSettings 当前提交哈希、两次构建幂等和准确场景顺序；不得恢复到早于当前提交的旧备份。禁止使用 `dotnet build` 代替 Unity 验证。

Windows PowerShell 中 Editor runner 可能在 GUI Unity 结束前返回；外层执行器必须等待实际 Unity 进程退出，读取其 ExitCode 和完成 marker，再恢复文件及启动下一条命令。不能只凭 PowerShell 入口退出 0 判定 builder 完成。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityEditor.ps1 -ExecuteMethod FYP.UA.Editor.UATutorialSceneBuilder.BuildTwiceAndValidate
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityEditor.ps1 -ExecuteMethod FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode
git diff --check
git diff --check -- docs/testing/ua-tutorial-acceptance-checklist.md
git status --short
rg -n "[\p{Han}]" Assets/Script/Network/Presentation/Tutorial Assets/Script/Network/Domain/Tutorial Assets/Script/UATutorialBootstrapRuntimeOwner.cs Assets/Script/Editor/UATutorialSceneBuilder.cs
```

记录命令退出码、XML total/passed/failed/skipped、具体失败名与消息、builder marker、保护/恢复哈希。完整 EditMode 的任何既有 Battle 几何断言失败须与起点 XML 逐项比较，不能写“全部通过”。全局 whitespace 的既有 workflow 问题和本清单 scoped 检查分开报告。CJK 命中要区分源码注释、测试报告、卡图与真正玩家可见 UI 字符串，并检查实际 Tutorial scene-owned 文本。本轮仅提交 review findings 涉及的代码、测试、生成场景及本清单，按实际生成差异核对 settings。生成 XML、日志、备份、report、progress 均留作工作区证据。
