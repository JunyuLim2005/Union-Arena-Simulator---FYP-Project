# 创建房间反馈与英文 UI 统一实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 为线上大厅加入创建房间时的阻塞式反馈，并把 Download Bootstrap、Online Lobby 及其运行时状态统一为英文。

**Architecture:** 保留现有 Scene Builder 作为场景权威来源，运行时文案继续由现有 View／Session／Adapter 产生；不引入本地化框架。Online Lobby 额外增加一个由 `UAOnlineSessionState.Creating` 驱动的顶层阻塞 Modal，场景 Builder 负责创建与绑定，`UAOnlineLobbyUI` 负责显示、隐藏和禁止输入。

**Tech Stack:** Unity 6.3 LTS、C#、UGUI、TextMeshPro、NUnit、Unity Test Framework、Unity Multiplayer Services 2.4.1。

## Global Constraints

- 实施时使用隔离 worktree；主工作区目前有用户未提交资产且 Unity Editor 正在占用，禁止 reset、restore、stash 或清理用户文件。
- 保留 LAN 模式、Sessions + Relay、`development` UGS 环境及 Bootstrap 类视觉风格。
- 所有新界面文字使用英文 sentence case。
- 保留卡牌名称与卡牌效果原文；只翻译玩家界面、状态和错误讯息。
- 不翻译开发日志、代码注释及编辑器专用诊断文字。
- 不建立语言切换或通用 Localization Service，不增加第三方依赖。
- 创建期间不提供取消按钮，不显示百分比或伪造 SDK 阶段。
- 所有生产代码变更必须先有会因缺少该行为而失败的测试。

---

## 文件结构

- `Assets/CardContent/Runtime/UI/CardDownloadView.cs`：Download Bootstrap 运行时状态、Bundle 与错误详情文字。
- `Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs`：Download Bootstrap 静态场景文字的权威规范化入口。
- `Assets/CardContent/Tests/PlayMode/CardDownloadViewTests.cs`：下载状态英文文案与按钮状态测试。
- `Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs`：下载场景英文及重复建场测试。
- `Assets/Script/Editor/UANetworkSceneBuilder.cs`：Online Lobby 英文静态文字及创建中 Modal 场景结构。
- `Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs`：线上大厅英文显示、Modal 状态与输入锁定。
- `Assets/Script/UAOnlineBootstrapRuntimeOwner.cs`：预设玩家名称、牌组验证及场景切换错误文字。
- `Assets/Script/Network/Online/UAOnlineSession.cs`：Session 层稳定英文错误。
- `Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs`：UGS Adapter 稳定英文错误与区域文字。
- `Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs`：线上大厅英文显示与创建中阻塞行为。
- `Assets/Tests/PlayMode/UAOnlineSessionTests.cs`：Session 错误映射。
- `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`：Online room 资料的英文预设。
- `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`：Online Lobby Builder 文案、Modal 绑定及稳定性。
- `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`：Adapter 错误与区域预期。
- `Assets/Script/Editor/UANetworkBuildVerifier.cs`：Modal 场景引用验证。
- `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`：所有运行场景英文审计，只豁免两个卡牌原文正文路径。
- `Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity`：由 Card Content Builder 生成／规范化。
- `Assets/Scenes/UA/UA Online Lobby.unity`：由 Network Scene Builder 完整生成。

---

### Task 1: Download Bootstrap 运行时 UI 全英文

**Files:**
- Modify: `Assets/CardContent/Tests/PlayMode/CardDownloadViewTests.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs`
- Modify: `Assets/CardContent/Runtime/UI/CardDownloadView.cs`
- Modify: `Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs`
- Modify: `Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity`

**Interfaces:**
- Consumes: `CardDownloadPresentation.FromProgress(CardContentProgress, double)` 与 `FromResult(CardContentResult)`。
- Produces: Download Bootstrap 的稳定英文状态文字；不改变 Progress、按钮显示或场景跳转行为。

- [ ] **Step 1: 把 PlayMode 预期改为英文，形成 RED**

将现有中文断言与 TestCase 改为以下精确文案，并同步把测试名中的 `ChineseStatus`／`MapsChineseStatus` 改为 `EnglishStatus`／`MapsEnglishStatus`：

```csharp
Assert.That(presentation.StatusText, Is.EqualTo(
    "The first installation requires card content. Please retry.\n" +
    "Details: Invalid path in AssetBundleProvider: '<undefined>'."));

Assert.That(presentation.StatusText,
    Is.EqualTo("Downloading card image resources..."));
Assert.That(presentation.BundleText,
    Is.EqualTo("Current bundle: cards-ua44bt.bundle"));

[TestCase(CardContentState.AwaitingMobileConsent,
    "Mobile data detected. Confirm to start downloading.", true, false, true)]
[TestCase(CardContentState.InsufficientSpace,
    "Not enough storage space to download card content.", false, true, true)]
[TestCase(CardContentState.RetryableFailure,
    "Card content update failed. Please retry.", false, true, true)]
[TestCase(CardContentState.FatalFirstInstallFailure,
    "The first installation requires card content. Please retry.", false, true, true)]
```

把 Ready fallback 断言改为：

```csharp
Assert.That(presentation.StatusText,
    Is.EqualTo("Update failed. Using the installed card content."));
```

- [ ] **Step 2: 运行 Download PlayMode 测试并确认正确失败**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Expected: exit 非 0；失败集中在 `CardDownloadViewTests` 的中文实际值与英文预期不一致，下载数值与按钮可见性测试仍通过。

- [ ] **Step 3: 用最小替换实现英文 Download Presentation**

在 `CardDownloadView.cs` 使用以下精确实现：

```csharp
string bundle = downloading &&
    !string.IsNullOrWhiteSpace(progress.CurrentBundleName)
        ? "Current bundle: " + progress.CurrentBundleName
        : string.Empty;
```

```csharp
return new CardDownloadPresentation(
    presentation.StatusText + "\nDetails: " +
    result.ErrorMessage.Trim(),
    presentation.BundleText,
    presentation.BytesText,
    presentation.SpeedText,
    presentation.Progress01,
    presentation.ShowMobileConsent,
    presentation.ShowRetry,
    presentation.ShowExit);
```

```csharp
private static string StatusFor(CardContentState state)
{
    switch (state)
    {
        case CardContentState.Checking:
            return "Checking card image resources...";
        case CardContentState.AwaitingMobileConsent:
            return "Mobile data detected. Confirm to start downloading.";
        case CardContentState.InsufficientSpace:
            return "Not enough storage space to download card content.";
        case CardContentState.Downloading:
            return "Downloading card image resources...";
        case CardContentState.Validating:
            return "Validating card image resources...";
        case CardContentState.Ready:
            return "Card content is ready.";
        case CardContentState.ReadyWithOldVersion:
            return "Update failed. Using the installed card content.";
        case CardContentState.RetryableFailure:
            return "Card content update failed. Please retry.";
        case CardContentState.FatalFirstInstallFailure:
            return "The first installation requires card content. Please retry.";
        default:
            throw new ArgumentOutOfRangeException(nameof(state), state,
                "Unknown card-content state.");
    }
}
```

- [ ] **Step 4: 以场景内容审计替换过时的中文字形测试**

在 `CardContentBootstrapSceneBuilderTests.cs` 删除
`CardContentChineseUiTextIsCoveredByTheConfiguredFont`，加入必要的
`UnityEditor.SceneManagement`、`UnityEngine.SceneManagement`、`UnityEngine.UI`
using，并新增：

```csharp
[Test]
public void BuiltBootstrapSceneUsesEnglishUiCopy()
{
    FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.Build();
    Scene scene = EditorSceneManager.OpenScene(
        FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.ScenePath,
        OpenSceneMode.Single);
    GameObject[] roots = scene.GetRootGameObjects();
    string[] copy = roots.SelectMany(root =>
            root.GetComponentsInChildren<TMP_Text>(true))
        .Select(text => text.text)
        .Concat(roots.SelectMany(root =>
            root.GetComponentsInChildren<Text>(true))
            .Select(text => text.text))
        .ToArray();

    Assert.That(copy, Does.Contain("Checking card image resources..."));
    Assert.That(copy, Does.Contain("Confirm download"));
    Assert.That(copy, Does.Contain("Retry"));
    Assert.That(copy, Does.Contain("Exit"));
    foreach (string value in copy.Where(value =>
                 !string.IsNullOrWhiteSpace(value)))
        Assert.That(value, Does.Not.Match(
            "[\\p{IsCJKUnifiedIdeographs}\\p{IsHiragana}\\p{IsKatakana}]"),
            value);
}
```

保留 `CardContentBootstrapSceneBuilder.TranslateBootstrapCopy` 对旧场景中文字的迁移映射；这些字符串只用于 Editor 建场迁移，不会出现在 Player UI。

- [ ] **Step 5: 运行 Download EditMode 与 PlayMode 测试确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
```

Expected: 两个命令均 exit 0，并输出 `Unity EditMode tests passed:`／`Unity PlayMode tests passed:`；没有中文预期失败。

- [ ] **Step 6: 提交 Download Bootstrap 英文化**

```powershell
git add -- 'Assets/CardContent/Runtime/UI/CardDownloadView.cs' 'Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs' 'Assets/CardContent/Tests/PlayMode/CardDownloadViewTests.cs' 'Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs' 'Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity'
git commit -m "feat: make card download UI English"
```

---

### Task 2: Online Lobby 静态与运行时文案全英文

**Files:**
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`
- Modify: `Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs`
- Modify: `Assets/Tests/PlayMode/UAOnlineSessionTests.cs`
- Modify: `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: `Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs`
- Modify: `Assets/Script/UAOnlineBootstrapRuntimeOwner.cs`
- Modify: `Assets/Script/Network/Online/UAOnlineSession.cs`
- Modify: `Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs`
- Modify: `Assets/Scenes/UA/UA Online Lobby.unity`

**Interfaces:**
- Consumes: 现有 `UAOnlineSessionState`、`UAOnlineErrorCode`、`UAOnlineRoomStatus` 和房间状态字符串。
- Produces: Online Lobby 的稳定英文静态文字、运行时状态、区域、牌组验证与错误讯息；网络行为不变。

- [ ] **Step 1: 更新 Online Lobby 测试预期，形成 RED**

在 `UANetworkSceneBuilderTests` 把 Builder 恢复标题的预期与 finally 恢复值改为
`Online lobby`。牌组名称 `牌组甲`／`牌组乙` 属于用户资料，可保留以证明用户输入不会被翻译。

在 `UAOnlineSessionTests` 的错误映射 TestCase 使用：

```csharp
[TestCase(UAOnlineErrorCode.InitializationFailed, "Unable to initialize online services")]
[TestCase(UAOnlineErrorCode.SignInFailed, "Anonymous sign-in failed")]
[TestCase(UAOnlineErrorCode.QueryFailed, "Unable to retrieve the room list")]
[TestCase(UAOnlineErrorCode.RoomClosed, "The room is closed")]
[TestCase(UAOnlineErrorCode.RoomFull, "The room is full")]
[TestCase(UAOnlineErrorCode.IncompatibleVersion, "Game or card data versions are incompatible")]
[TestCase(UAOnlineErrorCode.RelayFailed, "Unable to create the Relay connection")]
[TestCase(UAOnlineErrorCode.ConnectionFailed, "Unable to connect to the host")]
[TestCase(UAOnlineErrorCode.Timeout, "Connection timed out")]
[TestCase(UAOnlineErrorCode.HostLeft, "The host disconnected. The match has ended.")]
[TestCase(UAOnlineErrorCode.ServiceUnavailable, "Online services are temporarily unavailable")]
[TestCase(UAOnlineErrorCode.InvalidInput, "The name or deck is invalid")]
```

在 `UAOnlineLobbyUITests` 精确替换：

```text
没有已储存的牌组 -> No saved decks
正在连接线上服务 -> Connecting to online services
无法初始化线上服务 -> Unable to initialize online services
刷新 -> Refresh
重试 -> Retry
等待玩家 -> Waiting for player
房间已经满员 -> The room is full
无法取得房间列表 -> Unable to retrieve the room list
自动（QoS） -> Automatic (QoS)
验证牌组 -> Validating decks
等待 Ready -> Waiting for ready
房间状态更新中 -> Updating room status
```

把 `SharedRoomStatusIsDisplayedAsStableChinese` 改名为
`SharedRoomStatusIsDisplayedAsStableEnglish`，并使用以下 source／expected：

```csharp
[TestCase("Host connected — waiting for opponent", "Waiting for opponent")]
[TestCase("Connecting to host", "Connecting to host")]
[TestCase("Opponent connected — validating deck", "Validating opponent deck")]
[TestCase("Connected — waiting for host to validate deck", "Waiting for host deck validation")]
[TestCase("Host ready — waiting for opponent", "Ready — waiting for opponent")]
[TestCase("Ready — waiting for host", "Ready — waiting for host")]
[TestCase("Opponent deck accepted", "Opponent deck accepted")]
[TestCase("Deck accepted — ready available", "Deck accepted — ready is available")]
[TestCase("Client ready", "Opponent is ready")]
[TestCase("Both players ready — starting match", "Both players are ready — starting match")]
[TestCase("Host authorized match — waiting for scene synchronization", "Waiting for battle scene synchronization")]
[TestCase("Host scene failed to start — both players remain in room", "Battle scene failed to load. Please ready up again.")]
[TestCase("Client disconnected", "Opponent disconnected")]
[TestCase("Host disconnected", "Host disconnected")]
[TestCase("untrusted SDK details", "Updating room status")]
```

同步把 `UANetworkBuildVerifierTests` 和 `UANetworkBootstrapTests` 的区域预期改为
`Automatic (QoS)`，满员／关闭预期改为 `The room is full`／`The room is closed`。

- [ ] **Step 2: 运行 Online 相关测试并确认 RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
```

Expected: exit 非 0；失败由当前中文 Online Lobby／Session／Adapter 实际值与英文预期不一致导致。

- [ ] **Step 3: 把 Online Lobby Builder 静态文字改为英文**

在 `UANetworkSceneBuilder.BuildOnlineLobby` 使用以下精确 copy：

```text
线上大厅 -> Online lobby
玩家名称 -> Player name
牌组 -> Deck
选择牌组 -> Select a deck
房间名称 -> Room name
我的房间 -> My room
建立房间 -> Create room
公开房间 -> Public rooms
刷新 -> Refresh
暂无房间 -> No rooms available
房主 -> Host
人数 -> Players
状态 -> Status
区域 -> Region
等待房间 -> Waiting room
自动分配 -> Automatic
房间玩家 -> Room players
等待玩家 -> Waiting for player
等待准备 -> Waiting for ready
准备 -> Ready
离开房间 -> Leave room
正在连接线上服务 -> Connecting to online services
返回 -> Back
```

保留 GameObject 名称、布局、色彩与 Scene Build Settings 顺序不变。

- [ ] **Step 4: 把 Session 与 Adapter 错误改为相同英文映射**

在 `UAOnlineSession.Message` 与 `UgsOnlinePlatformAdapter.Message` 分别使用完整 switch：

```csharp
switch (code)
{
    case UAOnlineErrorCode.InitializationFailed:
        return "Unable to initialize online services";
    case UAOnlineErrorCode.SignInFailed:
        return "Anonymous sign-in failed";
    case UAOnlineErrorCode.QueryFailed:
        return "Unable to retrieve the room list";
    case UAOnlineErrorCode.RoomClosed:
        return "The room is closed";
    case UAOnlineErrorCode.RoomFull:
        return "The room is full";
    case UAOnlineErrorCode.IncompatibleVersion:
        return "Game or card data versions are incompatible";
    case UAOnlineErrorCode.RelayFailed:
        return "Unable to create the Relay connection";
    case UAOnlineErrorCode.ConnectionFailed:
        return "Unable to connect to the host";
    case UAOnlineErrorCode.Timeout:
        return "Connection timed out";
    case UAOnlineErrorCode.HostLeft:
        return "The host disconnected. The match has ended.";
    case UAOnlineErrorCode.ServiceUnavailable:
        return "Online services are temporarily unavailable";
    case UAOnlineErrorCode.InvalidInput:
        return "The name or deck is invalid";
    default:
        throw new ArgumentOutOfRangeException(nameof(code));
}
```

同时把 Adapter 的 `Region` 常量改为 `Automatic (QoS)`，并把晚到 host-left fallback
字符串改为 `The host disconnected. The match has ended.`。

- [ ] **Step 5: 把 Owner 与 Lobby View 运行时文案改为英文**

`UAOnlineBootstrapRuntimeOwner` 使用以下精确文案：

```text
玩家- -> Player-
无法初始化线上服务 -> Unable to initialize online services
请先返回房间列表 -> Return to the room list first
无法读取牌组 -> Unable to read the deck
牌组有效 — {count} 张卡 -> Deck valid — {count} cards
无法验证牌组 -> Unable to validate the deck
离开房间超时或失败，正在重试 -> Leaving the room timed out or failed. Retrying.
牌组无效 — {card} 最多可放 {count} 张 -> Deck invalid — {card} allows at most {count} copies
牌组不符合规则 -> The deck does not meet the rules
战斗场景网络组件不完整，对局已结束 -> Battle scene networking is incomplete. The match has ended.
```

`UAOnlineLobbyUI` 的一般 copy 使用：

```text
刷新 -> Refresh
重试 -> Retry
没有已储存的牌组 -> No saved decks
没有可加入的房间 -> No joinable rooms
正在连接线上服务 -> Connecting to online services
自动（QoS） -> Automatic (QoS)
名称或牌组无效 -> The name or deck is invalid
线上服务暂时不可用 -> Online services are temporarily unavailable
```

并替换状态方法：

```csharp
private static string RoomStatus(UAOnlineRoomStatus value) => value switch
{
    UAOnlineRoomStatus.Creating => "Creating",
    UAOnlineRoomStatus.WaitingForPlayer => "Waiting for player",
    UAOnlineRoomStatus.ValidatingDecks => "Validating decks",
    UAOnlineRoomStatus.WaitingForReady => "Waiting for ready",
    UAOnlineRoomStatus.InMatch => "In match",
    _ => "Closing"
};
```

```csharp
private static string SharedRoomStatus(string value) => value switch
{
    "Not connected" => "Not connected",
    "Host connected" or "Host connected — waiting for opponent" =>
        "Waiting for opponent",
    "Connecting to host" => "Connecting to host",
    "Opponent connected — validating deck" => "Validating opponent deck",
    "Connected — waiting for host to validate deck" =>
        "Waiting for host deck validation",
    "Host ready — waiting for opponent" => "Ready — waiting for opponent",
    "Ready — waiting for host" => "Ready — waiting for host",
    "Opponent deck accepted" => "Opponent deck accepted",
    "Deck accepted — ready available" => "Deck accepted — ready is available",
    "Client ready" => "Opponent is ready",
    "Both players ready — starting match" =>
        "Both players are ready — starting match",
    "Host authorized match — waiting for scene synchronization" =>
        "Waiting for battle scene synchronization",
    "Host scene failed to start — both players remain in room" =>
        "Battle scene failed to load. Please ready up again.",
    "Client disconnected" => "Opponent disconnected",
    "Host disconnected" => "Host disconnected",
    "Client disconnected — waiting for reconnect" =>
        "Opponent disconnected — waiting for reconnection",
    "Connection interrupted — reconnecting" =>
        "Connection interrupted — reconnecting",
    "Restoring match" => "Restoring match",
    "Reconnected" => "Reconnected",
    "Host disconnected — match ended" =>
        "Host disconnected — match ended",
    "Reconnect timed out — match ended safely" =>
        "Reconnection timed out — match ended safely",
    "Host ended the match" => "Host ended the match",
    "Validating decks" or "Waiting for ready" or "Waiting for player" => value,
    _ => "Updating room status"
};
```

- [ ] **Step 6: 运行 Online 测试确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
```

Expected: 两个命令 exit 0；输出对应 `tests passed:`，Online 文案断言全部通过。

- [ ] **Step 7: 提交 Online Lobby 英文化**

```powershell
git add -- 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs' 'Assets/Script/UAOnlineBootstrapRuntimeOwner.cs' 'Assets/Script/Network/Online/UAOnlineSession.cs' 'Assets/Script/Network/Online/UgsOnlinePlatformAdapter.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs' 'Assets/Tests/PlayMode/UAOnlineSessionTests.cs' 'Assets/Tests/PlayMode/UANetworkBootstrapTests.cs' 'Assets/Scenes/UA/UA Online Lobby.unity'
git commit -m "feat: make online lobby UI English"
```

---

### Task 3: 创建房间时显示阻塞 Modal

**Files:**
- Modify: `Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs`
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify: `Assets/Scenes/UA/UA Online Lobby.unity`

**Interfaces:**
- Consumes: `UAOnlineSessionState.Creating` 与现有 `RenderState`／`RefreshControls`。
- Produces: serialized `GameObject creatingRoomOverlay`、`TMP_Text creatingProgressText`；Builder 和 Verifier 使用相同字段名。

- [ ] **Step 1: 改写创建中行为测试，形成 RED**

把 `BackRemainsAvailableDuringCreateAndLeavesBeforeMenu` 改名为
`CreatingRoomOverlayBlocksAllControlsUntilCreationCompletes`。在测试内先用反射验证字段存在，
避免字段尚未实现时出现 NullReference：

```csharp
FieldInfo overlayField = typeof(UAOnlineLobbyUI).GetField(
    "creatingRoomOverlay", BindingFlags.Instance | BindingFlags.NonPublic);
Assert.That(overlayField, Is.Not.Null);
var overlay = new GameObject("Creating room overlay");
overlay.SetActive(false);
cleanup.Add(overlay);
overlayField.SetValue(ui, overlay);
```

开始暂停的 create 后断言：

```csharp
ui.CreateButton.onClick.Invoke();
Assert.That(session.State, Is.EqualTo(UAOnlineSessionState.Creating));
Assert.That(overlay.activeSelf, Is.True);
Assert.That(ui.CreateButton.interactable, Is.False);
Assert.That(ui.RefreshButton.interactable, Is.False);
Assert.That(ui.DeckDropdown.interactable, Is.False);
Assert.That(Field<InputField>(ui, "playerNameInput").interactable, Is.False);
Assert.That(Field<InputField>(ui, "roomNameInput").interactable, Is.False);
Button back = Field<Button>(ui, "backButton");
Assert.That(back.interactable, Is.False);
back.onClick.Invoke();
Assert.That(menu, Is.False);
```

解除 `CreateGate` 后等到 `InRoom`，断言遮罩关闭；随后点击 `Back`，确认先 Leave 再进入菜单。

新增 `FailedRoomCreationHidesOverlayAndRestoresBrowsingControls`：让
`CreateGate.SetException(new InvalidOperationException("service detail"))`，等待回到
`Browsing`，断言 overlay inactive、`CreateButton` 与 `Back` 恢复可用，状态为
`Unable to create the Relay connection`。

- [ ] **Step 2: 在 Builder 测试加入 Modal 结构预期并确认 RED**

在 `OnlineLobbyContainsNoIpOrPortControls` 取得 serialized UI 后加入：

```csharp
GameObject overlay = (GameObject)ui.FindProperty(
    "creatingRoomOverlay")?.objectReferenceValue;
TMP_Text progress = (TMP_Text)ui.FindProperty(
    "creatingProgressText")?.objectReferenceValue;
Assert.That(overlay, Is.Not.Null);
Assert.That(overlay.activeSelf, Is.False);
Assert.That(progress, Is.Not.Null);
Assert.That(overlay.GetComponent<Image>().raycastTarget, Is.True);
Assert.That(overlay.transform.GetSiblingIndex(),
    Is.EqualTo(overlay.transform.parent.childCount - 1));
Assert.That(overlay.GetComponentsInChildren<Button>(true), Is.Empty);
Assert.That(overlay.transform.Find("Modal/Title")
    ?.GetComponent<TMP_Text>()?.text, Is.EqualTo("Creating room"));
Assert.That(overlay.transform.Find("Modal/Message")
    ?.GetComponent<TMP_Text>()?.text,
    Is.EqualTo("Setting up the online session and Relay connection.\n" +
        "Please wait. Do not close the game."));
```

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
```

Expected: exit 非 0；PlayMode 因字段／锁定行为缺失失败，EditMode 因 Builder 未生成 Modal 失败。

- [ ] **Step 3: 在 Online Lobby Builder 建立 Bootstrap 风格 Modal**

在 `UANetworkSceneBuilder.BuildOnlineLobby` 创建 `backButton` 后、绑定 UI 前加入顶层 Overlay：

```csharp
Image creatingOverlay = CreatePanel(canvas.transform,
    "Creating room overlay", new Color(0.02f, 0.04f, 0.08f, 0.78f),
    Vector2.zero, new Vector2(1920f, 1080f));
creatingOverlay.raycastTarget = true;
Image modal = CreatePanel(creatingOverlay.transform, "Modal",
    Hex("#F8FAFC"), Vector2.zero, new Vector2(640f, 330f));
TMP_Text progress = CreateTmpText(modal.transform, "Progress", "...",
    tmpFont, 32f, new Vector2(0f, 82f), new Vector2(180f, 48f));
progress.alignment = TextAlignmentOptions.Center;
progress.color = Hex("#2563EB");
TMP_Text creatingTitle = CreateTmpText(modal.transform, "Title",
    "Creating room", tmpFont, 30f, new Vector2(0f, 25f),
    new Vector2(540f, 54f));
creatingTitle.alignment = TextAlignmentOptions.Center;
creatingTitle.color = Hex("#0F172A");
TMP_Text creatingMessage = CreateTmpText(modal.transform, "Message",
    "Setting up the online session and Relay connection.\n" +
    "Please wait. Do not close the game.", tmpFont, 19f,
    new Vector2(0f, -65f), new Vector2(550f, 95f));
creatingMessage.alignment = TextAlignmentOptions.Center;
creatingMessage.color = Hex("#475569");
references["creatingRoomOverlay"] = creatingOverlay.gameObject;
references["creatingProgressText"] = progress;
creatingOverlay.gameObject.SetActive(false);
creatingOverlay.transform.SetAsLastSibling();
```

不加入关闭图标、取消按钮或百分比。

- [ ] **Step 4: 以 `Creating` 状态驱动遮罩和输入锁定**

在 `UAOnlineLobbyUI` 加入：

```csharp
[SerializeField] private GameObject creatingRoomOverlay;
[SerializeField] private TMP_Text creatingProgressText;
```

在 `RenderState` 设定当前状态后立即同步遮罩：

```csharp
if (creatingRoomOverlay != null)
    creatingRoomOverlay.SetActive(state == UAOnlineSessionState.Creating);
```

在现有 `Update` 开头更新不确定进度点，再执行自动刷新守卫：

```csharp
if (state == UAOnlineSessionState.Creating && creatingProgressText != null)
{
    int dots = 1 + Mathf.FloorToInt(Time.unscaledTime * 2f) % 3;
    creatingProgressText.text = new string('.', dots);
}
```

把 `RefreshControls` 的 Back 规则改为：

```csharp
if (backButton != null)
    backButton.interactable = state != UAOnlineSessionState.Creating &&
        !returningToMenu;
```

并在 `OnBackClicked` 第一层守卫状态：

```csharp
if (state == UAOnlineSessionState.Creating || returningToMenu ||
    returnToMenu == null) return;
```

现有 `browsing`、`pendingOperations` 与 row button 规则维持不变。

- [ ] **Step 5: 扩展场景 Verifier 的引用契约**

把 `UANetworkBuildVerifier.ValidateOnlineLobbyRoots` 的 `uiFields` 加入：

```csharp
"creatingRoomOverlay", "creatingProgressText"
```

在引用验证后加入：

```csharp
GameObject creatingOverlay =
    (GameObject)ReadObjectReference(ui, "creatingRoomOverlay");
if (creatingOverlay.activeSelf ||
    creatingOverlay.transform.parent != ui.transform ||
    creatingOverlay.transform.GetSiblingIndex() !=
        ui.transform.childCount - 1 ||
    creatingOverlay.GetComponent<Image>()?.raycastTarget != true ||
    creatingOverlay.GetComponentsInChildren<Button>(true).Length != 0)
    throw new InvalidOperationException(
        "Creating-room overlay must be inactive, topmost, raycast-blocking and non-cancelable.");
```

- [ ] **Step 6: 运行创建中 UI 测试确认 GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate'
```

Expected: 三个命令均 exit 0；创建成功与失败路径均关闭遮罩，重复建场 byte-identical。

- [ ] **Step 7: 提交创建房间阻塞 Modal**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Scenes/UA/UA Online Lobby.unity'
git commit -m "feat: block online lobby while creating a room"
```

---

### Task 4: 重建场景并收紧全项目英文 UI 审计

**Files:**
- Modify: `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`
- Modify: `Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity`
- Modify: `Assets/Scenes/UA/UA Online Lobby.unity`
- Verify only: `ProjectSettings/EditorBuildSettings.asset`

**Interfaces:**
- Consumes: 两个 Builder 生成的最终场景、Task 1–3 的运行时英文文案。
- Produces: 所有 Build Settings 运行场景统一英文的自动审计；只豁免两个精确卡牌原文正文路径。

- [ ] **Step 1: 移除整个 Online Lobby 的英文审计豁免，形成 RED**

把 `AllRuntimeSceneUiCopyIsEnglishExceptBigImageEffectBodyAndOnlineLobby` 改名为
`AllRuntimeSceneUiCopyIsEnglishExceptCardEffectBodies`，删除循环中的：

```csharp
if (path == "Assets/Scenes/UA/UA Online Lobby.unity")
    continue;
```

同样从 `EveryActualSceneOwnedUiStringUsesSentenceCase` 删除 Online Lobby skip。

删除 `OnlineLobbyPrimaryFontHasChineseFallback` 与
`OnlineLobbyHasChineseCopyAndOnlyThatSceneIsExempt`，新增：

```csharp
[Test]
public void OnlineLobbyUsesRequiredEnglishCopy()
{
    const string onlinePath = "Assets/Scenes/UA/UA Online Lobby.unity";
    Scene scene = EditorSceneManager.OpenScene(onlinePath, OpenSceneMode.Single);
    string[] copy = UiStrings(scene).Select(item => item.Value).ToArray();
    foreach (string label in new[]
    {
        "Online lobby", "Player name", "Room name", "Create room",
        "Public rooms", "Refresh", "Back", "Ready", "Leave room",
        "No rooms available", "Creating room"
    })
        Assert.That(copy, Does.Contain(label), label);
    foreach (string value in copy.Where(value =>
                 !string.IsNullOrWhiteSpace(value)))
        Assert.That(value, Does.Not.Match(
            "[\\p{IsCJKUnifiedIdeographs}\\p{IsHiragana}\\p{IsKatakana}]"),
            value);
}
```

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: 若场景尚未由最新 Builder 写入英文／Modal，测试明确列出 `UA Online Lobby.unity` 的中文或缺少标签；不是编译错误。

- [ ] **Step 2: 用权威 Builder 重建两个目标场景**

Run:

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.BuildTwiceAndValidate'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate'
```

Expected: 两个命令 exit 0；Download comparison scene 保持 byte-identical，Online Lobby 两次输出 byte-identical，Build Settings 仍为六个既定场景。

- [ ] **Step 3: 运行完整相关验证**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'Assembly-CSharp-Editor'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: 五个命令均 exit 0，并输出对应 `tests passed:`；英文 UI 审计没有 CJK 违规，网络与下载行为测试没有回归。

- [ ] **Step 4: 做最终可见文字与差异检查**

Run:

```powershell
rg -n '无法|房间|牌组|线上|玩家名称|刷新|返回|准备|离开|正在|卡图|详情|当前资源包' 'Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity' 'Assets/Scenes/UA/UA Online Lobby.unity'
git diff --check
git diff --stat
git status --short
```

Expected: `rg` 无输出；`git diff --check` 无错误；差异只包含计划列出的测试、生产代码与两个生成场景。卡牌内容资产及两个被允许的卡牌效果正文不在扫描目标中。

- [ ] **Step 5: 提交场景与最终英文审计**

```powershell
git add -- 'Assets/Tests/EditMode/UAEnglishUiAuditTests.cs' 'Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity' 'Assets/Scenes/UA/UA Online Lobby.unity'
git commit -m "test: enforce English runtime UI copy"
```

- [ ] **Step 6: 记录真实 Player 验收边界**

实现完成报告必须明确区分自动验证与人工验收：

```text
Automated: English scene audit, Download presentation tests, Online session/UI tests,
builder idempotency and serialized-reference validation passed.
Manual Player check still required: create a public room against the development UGS
environment, observe the blocking modal, then confirm success and forced-failure recovery.
```

不得把未执行的真实 Dashboard／双公网 Player 流程宣称为已通过。
