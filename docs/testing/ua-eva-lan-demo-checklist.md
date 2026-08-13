# UA EVA LAN 双机演示验收清单

> 当前状态：自动门禁与本机双端测试提供部分证据；实体双机结果必须由用户在两台电脑上实际填写，不得把自动化结果记作实体双机 PASS。

## 0. 生成并复制同一 Windows build

1. 在干净工作树记录 `git rev-parse HEAD`，把完整 40 位 hash 保存为 `BUILD_COMMIT.txt`。
2. 用 Unity `6000.3.9f1` 打开工程，进入 `File > Build Profiles`。
3. 选择 `Windows`，平台设为 `Windows x86_64`；确认三个 scene 已启用且顺序为 Bootstrap、Battle Zone、Deck Builder。
4. 点击 `Build`，输出到新的空目录，例如 `Builds/UA-EVA-LAN-<短hash>`。不要用 `Build And Run` 覆盖旧产物。
5. 把生成的 `.exe`、`*_Data`、`UnityPlayer.dll`、`UnityCrashHandler64.exe`、其他同目录 DLL 和 `BUILD_COMMIT.txt` **整个目录一起**压缩。不得只复制 `.exe`。
6. 把同一压缩包复制到两台电脑并分别解压。两端运行 `Get-FileHash .\BUILD_COMMIT.txt`，SHA256 必须相同；文件内容也必须等于步骤 1 的 40 位 commit。

## 1. 验收前记录与准备

- [ ] 两台 Windows 电脑接入同一个可信的局域网，并关闭会改写路由的 VPN。
- [ ] 两台电脑使用上述同一份完整 build 目录；hash 与 Git commit 均已核对。
- [ ] Windows 网络配置文件为“专用网络”。防火墙只为此 build 放行专用网络，不要放行公用网络。
- [ ] 两台电脑均使用默认端口 `7777`，且没有其他程序占用该端口。
- [ ] 两端均能打开首个场景，并看到标题 `Union Arena EVA Red LAN`、`建立 Host`、`加入`、`准备`、IP/主机名与端口输入框。
- [ ] 初始 IP 为 `127.0.0.1`、端口为 `7777`、状态为 `未连接`，此时 `准备`不可点击。
- [ ] 两端使用同一个 production `Eva Red` 牌组；不要临时改牌或复制旧 build 中的牌组文件。
- [ ] 为每台电脑建立日志保存目录，并准备屏幕录制或逐步截图。

第一阶段演示是纯 LAN：不需要 Relay、Lobby、UGS 账号或互联网连接。

## 2. 找到正确的 Host IPv4

1. 在 Host 按 `Win + R`，输入 `cmd`，再执行 `ipconfig`。
2. 找到当前实际联网的以太网或 Wi-Fi 适配器，记录其 `IPv4 地址`，例如 `192.168.1.20`。
3. 不要使用 `127.0.0.1`、公网 IP、VPN、Hyper-V、WSL、VirtualBox、VMware 或其他虚拟网卡地址。
4. 在 Client 执行 `ping <Host IPv4>`。若网络策略禁止 ping，可继续测试端口，但必须在记录区注明。

Host IPv4： 192.168.0.28
Client IPv4：192.168.0.38

## 3. 建房、加入、牌组校验与 Ready

严格按下表顺序操作。看到不同状态时先截图并停止，不要连续重复点击。

| 步骤 | 操作 | 期望中文状态/界面 |
|---|---|---|
| 1 | Host 保持端口 `7777`，点击 `建立 Host` | Host：`Host 已启动，等待客户端连接。` |
| 2 | Client 在 IP 输入框填 Host 的局域网 IPv4，端口填 `7777`，点击 `加入` | Client 先显示 `正在连接 Host…`，连接后显示 `已连接，等待 Host 校验牌组。` |
| 3 | 等待自动提交牌组摘要 | Host 先显示 `客户端已连接，等待牌组校验。`，随后显示 `双方 EVA Red 牌组校验通过。` |
| 4 | 观察 Client | Client 显示 `牌组校验通过，可以准备。`，`准备`按钮变为可点击 |
| 5 | Client 点击 `准备` | Client：`已准备，等待 Host 开始。`；Host：`客户端已准备。` |
| 6 | Host 点击 `准备` | Host：`Host 已准备，等待客户端。`，然后两端显示 `Host 已授权，正在进入比赛。` |
| 7 | 等待场景切换 | 两端都进入 `UA Battle Zone`；不是 Client 自行加载，也不是迁移 Host |

牌组不一致的反向检查（可使用单独的一轮 build/受控测试，不要污染正式验收牌组）：Host 必须显示牌组摘要或版本不匹配，Client 不得进入准备/比赛。

标明：
1. 字体有重叠
2. 局内游戏“跳过阻挡”的按钮位置不对
3. Client端在进入局内游戏后呈现卡顿状态-一直在显示“正在连接Host"

## 4. 完整一局操作脚本

自动 production 牌序证明使用 Host seed `4` 加载真实 `Eva Red.json`/`UACardDatabase`（50 张、14 个 definition）：Player 0 起手含 `UAPR/EVA-1-079UR` 与 `UA44BT/EVA-1-074U`，Player 1 起手含 `UA44BT/EVA-1-071R`，Player 1 life 含 `UA44BT/EVA-1-100U`。实体 build 当前不提供 seed 输入框，因此实体演示仍需预演；不要用 Inspector 修改运行中的 `MatchState`。

预演记录：

- Raid 卡：`UAPR/EVA-1-079UR エヴァンゲリオン初号機 疑似シン化`；基底：`UA44BT/EVA-1-074U 碇 シンジ`
- 带 Impact 的攻击者：`UAPR/EVA-1-079UR`（0 张裏向き层时 Impact 3）
- 带 Nullify Impact 的防御者：`UA44BT/EVA-1-071R 綾波 レイ`
- 可一次造成多张 life damage 的攻击者：`UAPR/EVA-1-079UR`。保持它为 0 张暗置附件，让一个**不带 Nullify Impact 且 BP 低于它**的 blocker 阻挡；079 赢得角色战后由 Impact 3 产生多张 life 候选。
- 预期会从 life 触发的 Final：`UA44BT/EVA-1-100U 笑えばいいと思うよ`

当前 production UI 的 setup 快捷键是固定选择，不是二选一界面：`Enter` 发送“保留起手”（`redraw=false`），`Space` 发送“额外抽一张”（`draw=true`）。当前 UI **不支持** `redraw=true`（重抽）或 `draw=false`（不额外抽）；这两个分支只能引用自动化 engine/command 测试证据，不能在本轮实体 UI 验收中声称已操作通过。`Switch Phase Button` 只发送推进阶段命令，不能回答 mulligan/额外抽牌决定；存在 pending decision 时其推进功能不可用，必须先用对应快捷键完成决定。

逐步执行：

- [ ] setup/mulligan：轮到各自决定时，两端依次按 `Enter`，固定选择保留起手（`redraw=false`）；第二位完成后，revision 前进且进入第一位玩家回合。不要记录“重抽”实体 PASS，当前 UI 没有该入口。
- [ ] Start/额外抽牌：先用 `Switch Phase Button` 推进到产生额外抽牌 pending decision；轮到决定的玩家按 `Space`，固定选择额外抽一张（`draw=true`）。pending decision 未完成时不要继续点 `Switch Phase Button`，它只推进阶段且此时不可用。不要记录“不额外抽”实体 PASS，当前 UI 没有该入口。
- [ ] Main 出牌：从手牌拖到正确区域，确认 AP 只扣一次；Client 与 Host 看到同一公开场面。
- [ ] Raid：先让满足名称/条件的基底在场，再从手牌把 Raid 卡拖到该基底；记录 Raid 结果与公开事件。
- [ ] Move：在 Move 阶段把至少一张卡在 Energy Line 与 Front Line 之间移动；两端区域与 revision 一致。
- [ ] Attack/block：攻击方在 Attack 阶段点击已激活的 Front Line 卡；防守方点击合法 blocker；另一次攻击点击明确的 `跳过阻挡` 按钮（只应在本地玩家处于 AwaitingBlock 时可用）。
- [ ] Impact/Nullify（独立攻击 A）：用 `UAPR/EVA-1-079UR` 进攻，由 `UA44BT/EVA-1-071R` block；预期这一次攻击的 Impact life damage 被 Nullify Impact 压制。不要用这次攻击验收 multi-life。
- [ ] multi-life（独立攻击 B）：让 0 张暗置附件的 `UAPR/EVA-1-079UR` 攻击，并由一个不带 Nullify Impact、BP 较低的角色 block；079 赢得角色战后应以 Impact 3 产生多张 life 候选。在权威选择窗口选择候选，确认两端显示相同数量与 resolution 次序。
- [ ] Trigger/Final：从 life 出现 Trigger/Final 时，在选择窗口中按显示的 opaque candidate 选择/排序；非 owner 端不得看到隐藏 definition。
- [ ] win：继续合法操作直到胜负产生；记录胜者，并核对 Host/Client 的最终 revision、生命与公开区域一致。

每一步只通过实际 UI 发送命令。不得用 Inspector、调试器、序列化文件或测试代码直接改 `MatchState` 来冒充通过。

## 5. Client 断线与 30 秒内重连

在比赛已开始、且最好正停在一个 EffectSession 选择窗口时执行：

1. 记录两端当前 revision、phase、active player、life 数与 EffectSession 候选数量。
2. 保持 Client 进程运行，只在 Client 临时禁用当前实体网卡；保持 Host 与 build 运行。
3. Host 应显示 `客户端已断线，正在等待重连…`，比赛暂停，不应继续接受会推进状态的输入。
4. 在 30 秒内重新启用同一网卡；不要关闭或重开 Client 进程。
5. Client 应使用本进程保存的重连凭据恢复；显示 `正在恢复对局…` 后为 `重连成功。`。
6. 恢复后核对 current revision、phase、active player、公开区域、自己的手牌以及自己的 EffectSession；不得回到旧快照，也不得分叉。
7. 恢复后继续一条合法命令；Host 与 Client revision 均只增加一次。

当前重连凭据只保存在进程内；关闭 Client 进程会清除它，因此不属于本项允许的重连步骤。超过 30 秒属于超时反向检查：预期安全结束，而不是任意接管席位。

## 6. Host 断线安全结束

1. 完成一局或另开一局，在 Client 已进入 Battle Zone 后关闭 Host build/禁用 Host 实体网卡。
2. Client 必须暂停输入，并最终显示 Host 已断线/对局安全结束状态。
3. Client 不得成为新 Host，不得出现 `Host migration`/`迁移`成功提示，不得自行继续推进 revision。
4. 截图 Client 状态与被禁用的输入，记录最后 revision。

## 7. 受控故障证据（自动化，不要求玩家构造 wire bytes）

以下项目由 `FYP.UA.Networking.Tests.UALanFullMatchAcceptanceTests.AllowedInjectedSocketSeamCompletesFaultedLanMatch` 在真实 NGO/UTP、生产 starter/scene adapter 与注入 named-message socket 的自动 seam 中验证。该测试使用可控测试牌组，不等于 production EVA 牌组整局，也不替代实体双机；请分别记录 XML 与实体演示结果：

- 固定 `500 ms` 单向投递延迟：到期前 0 条消息，到期后才投递。
- 重复 `actionId`：Host 返回 `DuplicateAction`，AP 不会再次支付。
- stale `expectedRevision`：Host 返回 `StaleRevision`，权威 revision 不变。
- Client disconnect/reconnect：恢复的是当前 viewer snapshot，含当前 EffectSession；无 state fork。
- Host/Client 最终 revision 一致；viewer snapshot 不含对手隐藏 CardId/DefinitionId，客户端日志不记录 raw reconnect token。重连凭据按协议在 reconnect wire 上传输，因此不能声称完整 wire capture 没有 token。
- Host 结束后 Client 安全结束，输入禁用且不迁移 Host。

自动化证据不能替代本清单的实体双机执行结果。

## 8. 隐私检查

- [ ] 打开 Client Player 日志：`%USERPROFILE%\AppData\LocalLow\DefaultCompany\FYP\Player.log`（若 Player Settings 更改 Company/Product，则对应替换最后两级目录）。本工程没有面向用户的 transport-capture 工具，不要寻找不存在的 capture 文件。
- [ ] 搜索对手仍在手牌、牌库或未揭示 life 中的已知 CardId/DefinitionId；结果必须为 0。
- [ ] 在 PowerShell 执行 `Select-String -Path "$env:USERPROFILE\AppData\LocalLow\DefaultCompany\FYP\Player.log" -Pattern 'reconnectToken|raw token|[0-9a-f]{32}'`；不得出现 raw reconnect token。协议 wire 上出现凭据本身不属于日志泄露。
- [ ] 对手未公开卡只允许显示 opaque back token/数量；公开后才允许显示其 definition。
- [ ] 把搜索命令、结果截图与日志路径写入记录区；不要把真实 token 粘贴进报告。

## 9. Windows LAN 排障

按顺序排查，每次只改一个条件：

1. 核对两端 build commit、牌组摘要与端口完全相同。
2. 在 Host 再跑一次 `ipconfig`，确认 DHCP 没有改变 IPv4；Client 输入框不能有前后空格。
3. `ping <Host IPv4>`，确认不是访客 Wi-Fi/AP isolation 导致设备互相不可见。
4. 在 Host 执行 `netstat -ano | findstr :7777`，确认端口已监听且未被其他进程占用。
5. 检查 Windows Defender 防火墙：只为专用网络允许该 build；不要永久关闭防火墙。
6. 排除 VPN/虚拟网卡地址与多网卡错误路由；必要时暂时禁用未使用的虚拟适配器。
7. 若 IP 已改变，停止两端，使用新 IPv4 重新建房；不要使用公网 IP。
8. 保存两端同一时间段的日志、失败状态截图、`ipconfig` 与 `netstat` 输出。

## 10. 实体双机验收记录（由用户填写）

验收日期/时区：`________________`  Build commit：`________________`

Host 机器/IPv4：`________________`  Client 机器/IPv4：`________________`

端口：`7777`  网络类型（有线/Wi-Fi）：`________________`

| 项目 | PASS / FAIL / 未执行 | 证据或失败日志路径 |
|---|---|---|
| 同 build、同 LAN、专用防火墙规则 |  |  |
| 建立 Host 与 IP Join |  |  |
| 双方 production 牌组校验 |  |  |
| 双方 Ready 并进入 Battle Zone |  |  |
| setup/mulligan |  |  |
| legal play 与 AP 单次支付 |  |  |
| Raid 与 Move |  |  |
| attack/block |  |  |
| Impact 被 Nullify Impact 压制 |  |  |
| multi-life Trigger/Final |  |  |
| win 与最终 revision 一致 |  |  |
| 30 秒内 Client 重连并恢复 current snapshot/EffectSession |  |  |
| Client Player.log 无对手隐藏 CardId/DefinitionId/raw token |  |  |
| Host 断线安全结束且无 migration |  |  |
| 500 ms、duplicate、stale 自动化 XML/日志已附 |  |  |

Host 验收人签名：`________________`  Client 验收人签名：`________________`

备注/失败复现步骤：

```text

```

只有用户实际完成以上实体双机步骤并确认结果后，Task 16 才能记为完整完成。在此之前统一写：**自动化完成，实体双机验收待执行**。
