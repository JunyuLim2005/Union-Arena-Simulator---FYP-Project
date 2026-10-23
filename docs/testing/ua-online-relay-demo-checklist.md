# UA Online Relay 验收记录

本记录区分本地自动化证据与真实云端、双公网实机验收。自动化测试和场景 builder 不替代 Windows Build 的真实 Relay 对局；未执行项目维持“未执行”。

## 测试环境

| 项目 | 实际值 |
|---|---|
| 验证日期 | 2026-10-23（Asia/Kuala_Lumpur；日志文件名使用 UTC） |
| 产品源码 Git commit | `e009f6f758e51801e652d6f628cc213e94a12868`（复审空牌组提示修复；本清单的后续提交仅含文档） |
| 本轮起始基线 | `cb25350bfa1b75e2f5f70487b87195cac0109e92`（复审 Minor）；前次最终审查基线 `7b364758159b8373e508bea6d477b306f5713c65`，Task 8 原始基线 `0b0926703263e416cfbba7ccb3fe53b8fb54f1a2` |
| Unity | `6000.3.9f1`，revision `7a9955a4f2fa` |
| 自动化平台 | Windows、Unity batchmode / nographics |
| UGS Environment | 目标为 `development`；真实 Dashboard 配置未执行、未核实 |
| Unity Cloud Project | 专用项目连接与服务启用未执行 |
| Host 网络 / Windows Build hash | 未执行 / 未生成实机验收 Build |
| Client 网络 / Windows Build hash | 未执行 / 未生成实机验收 Build |

## Task 8 历史自动化证据

下列为隐私修复产品提交 `70675a77` 上的历史串行验证；本轮最终审查的最新证据见下一节。PASS 均要求进程 exit 0、测试 XML failed=0 或 builder/verifier 无异常。

| 命令 / 场景入口 | 结果 | 证据 |
|---|---|---|
| `Tools/RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests` | PASS：868/868、failed=0、exit 0 | `TestResults-Task8-PlayMode-HEAD.xml`（同 `TestResults-PlayMode.xml`）；`Logs/UnityTests-PlayMode-20261022T231845949Z.log`；UTC 23:19:08–23:24:14 |
| `Tools/RunUnityTests.ps1 -Platform EditMode` | PASS：1020/1020、failed=0、exit 0；含三条异常日志回归 | `TestResults-Task8-EditMode-HEAD.xml`（同 `TestResults-EditMode.xml`）；`Logs/UnityTests-EditMode-20261022T232432931Z.log`；UTC 23:24:50–23:27:40 |
| `FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate`（LAN 场景 builder） | PASS：exit 0，异常匹配 0 | `Logs/UnityBuilder-LAN-Task8-HEAD.log`；UTC 23:28:14–23:28:33 |
| `FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate`（Online 场景 builder） | PASS：exit 0，重复生成/验证成功，异常匹配 0 | `Logs/UnityBuilder-Online-Task8-HEAD.log`；UTC 23:28:49–23:29:07 |

builder 对应 `Tools/RunUnityEditor.ps1 -ExecuteMethod <上表入口>` 的 batchmode 场景生成与验证，不是可交付 Windows Player Build。
本轮 builder 使用相同 Unity 参数，通过 `Start-Process -Wait -PassThru` 等待实际退出并将日志写入上表文件。上表 UTC 时间均为 2026-10-22，对应本地 2026-10-23。

### 失败复现与隐私回归

- 首次修复后全量 Networking PlayMode 为 867/868，唯一失败为 `UACombatAnimationTests.RetirementReachesOpponentOutside` 的固定时间透明度断言。
- 冷启动 focused 复现该断言失败；相同源码暖启动 focused 为 1/1、exit 0。证据为 `TestResults-Task8-Retirement-Focused.xml`、`TestResults-Task8-Retirement-Focused-Warm.xml` 与 `Logs/UnityTests-Task8-Retirement-Focused*.log`。
- 随后提交前完整 Networking PlayMode 重跑为 868/868、failed=0、exit 0，证据为 `TestResults-Task8-PlayMode-PreCommit.xml`、`Logs/UnityTests-PlayMode-20261022T231235451Z.log`；上表另记录修复提交 HEAD 上的最终四项串行验证。
- 动画源码及测试没有改动；该夹具不创建 Online owner。动画以分段逐帧协程推进，测试按真实时间采样，观察到时序不稳定；未定位到帧级根因，不将单次重跑通过写成该动画问题已经修复。
- owner 的三种异常日志回归：RED 0/3，GREEN 3/3，XML 分别为 `TestResults-Task8-Privacy-RED2.xml`、`TestResults-Task8-Privacy-GREEN.xml`。GREEN 日志中全部合成敏感 sentinel 匹配数为 0；不在本清单转录 sentinel 内容。
- 修复提交 HEAD 上的最终 PlayMode、EditMode、两份 builder 日志，以及 focused/提交前重跑日志，全部合成敏感 sentinel 匹配数均为 0。RED 日志属于修复前受控泄露回归证据，保留为本地未提交资料，不视为修复后通过证据。

## 最终审查修复与最新自动化证据

本轮产品提交为 `ae46c692c6a9445bf93bf87f715f60a7eebd8d55`（实际 deadline、旧 SDK task 所有权、Join 竞争错误核实）与 `818c894a74535b693249d157dc0923bcf276a223`（初始化失败重试、Battle 终止返回、线上中文状态）。只提交了八个源码/测试文件，没有提交 Unity/Addressables/scene/settings、测试结果或日志副作用。

- SDK 忽略取消时，等待仍按 deadline 返回；原进入、属性写入或离开 task 未完成前保留旧成员所有权，重试复用原操作，避免重复离开与迟到清除新成员。Online 不直接 Shutdown NGO。
- owner 在初始化前绑定 UI，失败显示“无法初始化线上服务”，现有刷新按钮提供“重试”，成功后正常浏览。
- Battle 的 Host End、不可恢复 Host loss / reconnect 失败由持久 owner await 清理并释放 binding；旧 owner 销毁后才加载新 Online Lobby。真实场景测试使用内存平台与传输，未调用真实 UGS。
- SDK 2.4.1 的 LobbyFull 会被映射为 SessionError.Unknown；Unknown Join 失败后只经 Sessions 查询核实目标的实际容量/状态，并处理分页。核实失败保留连接失败，不解析英文异常正文、不新增独立 Lobby API。
- 共享协议状态只在线上 UI 边界映射为稳定中文，未知状态显示安全中文 fallback；LAN 行为与程序集依赖未改。

| Finding | 有效 RED | 最终 focused GREEN |
|---|---|---|
| 忽略取消的 Leave / phase-write | 0/2；`TestResults-Final-F1-RED.xml` | session/UI/Battle 组合 80/80 |
| 进入 deadline 不额外等待未完成 acquisition | 0/1；下述组合 RED | 同上 80/80 |
| owner Start 初始化失败与重试 | 0/1；下述组合 RED | 同上 80/80 |
| 真实 Battle Host End / 不可恢复 Host loss 返回 | 0/2；`TestResults-Final-F3-RED.xml` | 同上 80/80 |
| SDK Unknown Join 满员 / 关闭 / 消失 | 0/3；`TestResults-Final-F4-RED2.xml` | 完整 BuildVerifier fixture 72/72 |
| 真实共享状态字符串与未知状态中文显示 | 0/15；下述组合 RED | session/UI/Battle 组合 80/80 |

组合 RED 为 `TestResults-Final-F1b-F2-F5-RED.xml`（0/17）；最终 focused 证据为 `TestResults-Final-F1-F2-F3-F5-GREEN3.xml`（80/80）与 `TestResults-Final-F4-GREEN.xml`（72/72），对应 `Logs/UnityTests-Final-*.log` 均实际 exit 0。F4 最初测试构造参数导致的编译错误不算行为 RED，已修正并取得上述 RED2；中间失败与原断言均保留。

四项最终验证均在 `818c894a` 上串行执行。为保护已有结果文件，使用与 Tools 脚本相同的 Unity 参数直接启动，写独立 XML/log，并用 `Start-Process -Wait -PassThru -WindowStyle Hidden` 确认实际退出码；没有执行脚本内删除旧 XML 的步骤。

| 命令 / 场景入口 | 最新结果 | 证据（UTC 均为 2026-10-23） |
|---|---|---|
| Networking PlayMode，程序集 `FYP.UA.Networking.Tests` | PASS：889/889、failed=0、exit 0 | `TestResults-Final-PlayMode-HEAD-Rerun.xml`；`Logs/UnityTests-Final-PlayMode-HEAD-Rerun.log`；04:57:10–05:02:13 |
| 完整 EditMode，无程序集过滤 | PASS：1023/1023、failed=0、exit 0 | `TestResults-Final-EditMode-HEAD.xml`；`Logs/UnityTests-Final-EditMode-HEAD.log`；05:02:51–05:04:49 |
| `FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate` | PASS：exit 0，异常匹配 0 | `Logs/UnityBuilder-LAN-Final-HEAD.log`；05:05:14–05:05:30 |
| `FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate` | PASS：exit 0，重复生成/验证成功，异常匹配 0 | `Logs/UnityBuilder-Online-Final-HEAD.log`；05:06:46–05:07:03 |

本轮首次完整 PlayMode 为 888/889、exit 2，唯一失败 `CompletedRetirementSidelineFaceClickOpensZoneViewer` 的入场/退休动画队列超过 5 秒 guard（case duration 10.481709 秒）。该合成 presenter 夹具不创建 Online owner；新 Online 场景测试在它失败约四分钟后才运行，动画源码/该测试对本轮基线没有 diff。同源码 focused 为 1/1、1.6131538 秒、exit 0；随后完整重跑得到上表 889/889。首次失败 XML `TestResults-Final-PlayMode-HEAD.xml`、focused XML `TestResults-Final-Retirement-Focused.xml` 与对应日志均保留。帧级根因未定位，未修改动画或放宽原期限，不把重跑通过当作动画问题已修复。

最终 focused、动画 focused、成功完整 PlayMode/EditMode、两个 builder 共八份成功日志的合成敏感 sentinel 匹配数均为 0（只记录计数，不转录其内容）。这项扫描不等同于原始 Editor 日志完全无基础设施 IP，也不替代真实 Session properties / Player logs 隐私验收。

### 复审 Minor：空牌组初始化完成提示

产品提交 `e009f6f758e51801e652d6f628cc213e94a12868` 只修改 `UAOnlineLobbyUI` 与其测试：沿用现有 Initializing→Browsing 渲染路径，空牌组时恢复“没有已储存的牌组”，避免成功后仍显示“正在连接线上服务”；有牌组时继续原有选择流程。

新增两项测试分别覆盖首次初始化成功、初始化失败后点击重试成功，并断言空牌组仍禁用建房与牌组选择。有效 RED 为 `TestResults-Final-Minor-EmptyDeck-RED.xml`（0/2，exit 2，均为中文状态断言）；最小修复后完整 `UAOnlineLobbyUITests` focused 为 `TestResults-Final-Minor-EmptyDeck-GREEN.xml`（32/32、failed=0、exit 0），对应 `Logs/UnityTests-Final-Minor-EmptyDeck-GREEN.log`，UTC 05:19:33–05:19:34。参数为 PlayMode、程序集 `FYP.UA.Networking.Tests`、`-testFilter UAOnlineLobbyUITests`；合成 SDK 细节日志匹配数为 0。

完成复审后，控制器在最终产品提交 `e009f6f7` 上重新串行执行四项完整验证：Networking PlayMode 891/891、failed=0、exit 0（`TestResults-PlayMode.xml`、`Logs/UnityTests-PlayMode-20261023T052343963Z.log`，UTC 05:24:10–05:29:24）；完整 EditMode 1023/1023、failed=0、exit 0（`TestResults-EditMode.xml`、`Logs/UnityTests-EditMode-20261023T052939409Z.log`，UTC 05:30:04–05:33:51）；LAN builder exit 0、异常匹配 0（`Logs/UnityBuilder-LAN-Final-Controller.log`）；Online builder exit 0、重复生成验证成功、异常匹配 0（`Logs/UnityBuilder-Online-Final-Controller.log`）。所有旧/新 XML、日志与 Unity 验证副作用保留未提交，真实 UGS/双公网项目仍未执行。

## Unity Cloud Dashboard（未执行）

| 项目 | 通过标准 | 结果 |
|---|---|---|
| 专用 Cloud Project | 正确连接项目并选择 `development` | 未执行 |
| Anonymous Authentication | 匿名登入已启用并可在 Build 登入 | 未执行 |
| Multiplayer Sessions / Relay | 服务可用并实际建立 Relay 会话 | 未执行 |
| 配置错误提示 | 暂时断开 Cloud Project，Online 显示中文配置错误，LAN 仍可进入 | 未执行 |

不得提交 Dashboard key、token 或 authentication cache。当前没有可操作的专用 Dashboard 与双公网设备，不能据本地自动化推定这些配置正确。

## 不同公网双 Windows Build（未执行）

| 场景 | 通过标准 | 结果 / 实际讯息 |
|---|---|---|
| 公开房间 | 列表显示房名、房主、1/2、状态、区域 | 未执行 |
| 真实 Relay 加入 | Host 建房，另一公网 Client 从列表加入；不输入 IP、不转发端口 | 未执行 |
| 房间流程 | 双方牌组验证、Ready 后进入 Battle Zone | 未执行 |
| 权威完整对局 | 完成一局，Client 不产生权威 MatchState | 未执行 |
| Client 真实断网重连 | 30 秒内恢复私有 Snapshot 与 EffectSession | 未执行 |
| Host 断线 | Client 结束对局并回大厅，无 Host Migration | 未执行 |
| Host 主动结束 | 双端清理会话后返回 Online Lobby，网络 owner 不重复 | 未执行 |
| 服务初始化失败后重试 | 显示中文失败与重试入口，服务恢复后正常浏览 | 未执行 |
| 最后席位竞争 | 实际并发加入失败准确显示满员或已关闭 | 未执行 |
| 关闭 UGS 后 LAN 一局 | UGS 不可用时以 LAN 完成一局 | 未执行 |
| UI 隐私 | 不显示 IP、Authentication token、Relay 凭据、重连 token、完整牌组或隐藏卡身份 | 未执行 |
| 实际 properties / Player logs 隐私 | 检查双端真实输出与服务属性，无上述敏感内容 | 未执行 |

实机补验时记录日期、产品 commit、两端 Build hash、网络类型、步骤、实际中文讯息与结果。不要在验收记录或截图中转录实际 IP、凭据或隐藏卡身份。

## 隐私边界与静态扫描

静态扫描范围：`Assets/Script/UAOnlineBootstrapRuntimeOwner.cs`、`Assets/Script/Network/Online/`、`Assets/Script/Network/Transport/`、`Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs`。

- owner 的初始化、牌组验证、战斗终止及销毁清理日志仅记录固定操作名和异常类型；不读取或输出异常 `Message`、`StackTrace`、`InnerException`，不调用异常 `ToString()`。
- UGS adapter 仅记录固定操作、异常类型及服务 enum/数值错误码；session 对 UI 使用固定中文错误映射。静态扫描未见这些应用日志出口输出底层异常正文、IP、认证/Relay/重连凭据、完整 cardIds 或隐藏卡身份。
- 显式公开 session property keys 仅 `compatibility`、`status`、`region`、`hostName`；公开 player property key 仅 `displayName`。这是源码边界检查，真实 UGS properties 仍未执行检查。
- 原始 Editor 日志包含 Unity PlayerConnection / Mono debugger 基础设施 IP 与网络诊断，因此不能声称“原始日志完全无 IP”。本清单不转录实际地址或 token；应用日志边界扫描与真实 Player logs 验收分开记录。
- 真实 Player logs、真实 Session properties 与双端 UI 的隐私检查均未执行。后续发现任何应用敏感资料泄露即判失败，修复后重新跑完整自动化及相关实机项目。

## 当前结论

最终产品提交 `e009f6f7` 的 UI focused 32/32、完整 Networking PlayMode 891/891、完整 EditMode 1023/1023、LAN 与 Online builder 均 PASS。仍保留既有动画时序 concern。真实 Unity Cloud Dashboard、不同公网双 Windows Build、实际并发加入、完整对局/断网重连/Host 结束、关闭 UGS 后 LAN 一局以及真实 properties / Player logs 隐私均未执行，不能作为已通过的演示验收。
