# UA Online Relay 验收记录

本记录区分本地自动化证据与真实云端、双公网实机验收。自动化测试和场景 builder 不替代 Windows Build 的真实 Relay 对局；未执行项目维持“未执行”。

## 测试环境

| 项目 | 实际值 |
|---|---|
| 验证日期 | 2026-10-23（Asia/Kuala_Lumpur；日志文件名使用 UTC） |
| 产品源码 Git commit | `70675a77dff43ae6a7a9e3fcd37b5c852d13714e`（隐私修复；本清单的后续提交仅含文档） |
| 起始基线 | `0b0926703263e416cfbba7ccb3fe53b8fb54f1a2` |
| Unity | `6000.3.9f1`，revision `7a9955a4f2fa` |
| 自动化平台 | Windows、Unity batchmode / nographics |
| UGS Environment | 目标为 `development`；真实 Dashboard 配置未执行、未核实 |
| Unity Cloud Project | 专用项目连接与服务启用未执行 |
| Host 网络 / Windows Build hash | 未执行 / 未生成实机验收 Build |
| Client 网络 / Windows Build hash | 未执行 / 未生成实机验收 Build |

## 自动化证据

下列四项须在隐私修复提交后的同一产品 HEAD 串行执行，并以进程 exit 0、测试 XML failed=0 或 builder/verifier 无异常作为 PASS 条件。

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
| 关闭 UGS 后 LAN 一局 | UGS 不可用时以 LAN 完成一局 | 未执行 |
| UI 隐私 | 不显示 IP、Authentication token、Relay 凭据、重连 token、完整牌组或隐藏卡身份 | 未执行 |
| 实际 properties / Player logs 隐私 | 检查双端真实输出与服务属性，无上述敏感内容 | 未执行 |

实机补验时记录日期、产品 commit、两端 Build hash、网络类型、步骤、实际中文讯息与结果。不要在验收记录或截图中转录实际 IP、凭据或隐藏卡身份。

## 隐私边界与静态扫描

静态扫描范围：`Assets/Script/UAOnlineBootstrapRuntimeOwner.cs`、`Assets/Script/Network/Online/`、`Assets/Script/Network/Transport/`、`Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs`。

- owner 的初始化、牌组验证及销毁清理日志仅记录固定操作名和异常类型；不读取或输出异常 `Message`、`StackTrace`、`InnerException`，不调用异常 `ToString()`。
- UGS adapter 仅记录固定操作、异常类型及服务 enum/数值错误码；session 对 UI 使用固定中文错误映射。静态扫描未见这些应用日志出口输出底层异常正文、IP、认证/Relay/重连凭据、完整 cardIds 或隐藏卡身份。
- 显式公开 session property keys 仅 `compatibility`、`status`、`region`、`hostName`；公开 player property key 仅 `displayName`。这是源码边界检查，真实 UGS properties 仍未执行检查。
- 原始 Editor 日志包含 Unity PlayerConnection / Mono debugger 基础设施 IP 与网络诊断，因此不能声称“原始日志完全无 IP”。本清单不转录实际地址或 token；应用日志边界扫描与真实 Player logs 验收分开记录。
- 真实 Player logs、真实 Session properties 与双端 UI 的隐私检查均未执行。后续发现任何应用敏感资料泄露即判失败，修复后重新跑完整自动化及相关实机项目。

## 当前结论

产品提交 `70675a77` 的四项自动化均 PASS；仍观察到冷启动动画测试时序不稳定。真实 Unity Cloud Dashboard、不同公网双 Windows Build、完整对局/断网重连/Host 断线、关闭 UGS 后 LAN 一局以及真实 properties / Player logs 隐私均未执行，不能作为已通过的演示验收。
