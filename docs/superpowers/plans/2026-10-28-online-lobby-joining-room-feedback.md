# Online Lobby Joining Room Feedback Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 玩家从公开房间列表加入房间时，复用现有 Creating room 阻塞 Overlay，显示目标房名并锁定大厅操作，直到加入成功或失败。

**Architecture:** `UAOnlineLobbyUI` 继续以 `UAOnlineSessionState` 为唯一状态来源，把 `Creating` 与 `Joining` 视为同一个 room-entry 阻塞阶段；加入时仅保存玩家点击的 `UAOnlineRoomInfo.Name`，不改动 `UAOnlineSession`、UGS Session 或 Relay 流程。Scene Builder 为现有唯一 Overlay 补齐 Title／Message 序列化引用，Build Verifier 负责验证唯一性、默认英文文案、遮罩与引用完整性。

**Tech Stack:** Unity 6000.3.9f1、C#、Unity UI／TextMeshPro、Unity Test Framework（NUnit EditMode／PlayMode）、现有 `Tools/RunUnityTests.ps1` 与 `Tools/RunUnityEditor.ps1`。

## Global Constraints

- 只在当前 `codex/public-network` branch 与当前 workspace 原地实施；不得切换 branch 或建立 worktree。
- 采用 TDD：每个任务先写测试并看到预期 RED，才修改生产代码。
- 复用唯一的 `Creating room overlay` hierarchy；不得新增 `Joining room overlay`、Scene、Prefab、图片、字体、依赖或通用 Modal framework。
- 玩家可见新增文案必须精确为英文：标题 `Joining room`，描述 `Connecting to “{Room Name}”…`。
- `Creating` 保留标题 `Creating room` 与描述 `Setting up the online session and Relay connection.\nPlease wait. Do not close the game.`。
- `Creating` 与 `Joining` 都必须锁定列表、Join、Create、Refresh、Deck、Player name、Room name、Back、Ready 与 Leave；不提供 Cancel。
- 成功进入 `InRoom` 或失败返回 `Browsing` 时关闭 Overlay；失败保留 `UAOnlineSession` 既有稳定英文错误。
- 不修改 `UAOnlineSession`、UGS／Relay adapter、房间过滤、Deck 验证、Ready 流程或自动刷新间隔。
- 保留当前 dirty worktree。不得暂存或覆盖 `.superpowers/sdd/progress.md`、Addressables、ProjectSettings、测试结果 XML、CardArt XML、`.superpowers/brainstorm/2045-1793010227/` 及与本功能无关的 Scene 差异。
- `Assets/Scenes/UA/UA Online Lobby.unity` 已有未提交差异；执行 Builder 前后都必须检查该文件 diff，只提交由本计划新增的 Title／Message 引用与对应序列化变化。

## File Map

- `Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs`：保存目标房名、驱动共享 Overlay 文案／显隐／进度动画，并锁定 Back。
- `Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs`：为 Join fake 增加可暂停 gate，覆盖加入成功、失败、重复操作与 Create 回归。
- `Assets/Script/Editor/UANetworkSceneBuilder.cs`：把现有 Overlay 的 Title／Message 接到 `UAOnlineLobbyUI`，保持默认 Creating 文案与幂等构建。
- `Assets/Script/Editor/UANetworkBuildVerifier.cs`：验证共享 Overlay 唯一、无第二个 Joining hierarchy、引用完整、默认 inactive 且文案精确。
- `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`：锁定 Builder 生成的共享 hierarchy、Title／Message 引用与默认文案。
- `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`：证明缺失引用、错误默认文案与第二个 Joining Overlay 都会 fail closed。
- `Assets/Scenes/UA/UA Online Lobby.unity`：由 Builder 生成新增的两个序列化引用；不手改 YAML。
- `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`：不修改；完整 EditMode 回归继续验证 Scene 中默认玩家可见文案无中文，运行时 Joining 文案由 PlayMode 精确断言。

---

### Task 1: 共享 Overlay 的 Joining 运行时行为

**Files:**
- Modify: `Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs`
- Modify: `Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs`

**Interfaces:**
- Consumes: `UAOnlineSession.JoinRoomAsync(string roomId, EvaRedDeckDefinition deck, CancellationToken token = default)` 与既有 `UAOnlineSessionState.Joining`。
- Produces: `UAOnlineLobbyUI` 私有序列化字段 `TMP_Text creatingRoomTitleText`、`TMP_Text creatingRoomMessageText`，以及私有状态 `string joiningRoomName`；Task 2 通过精确字段名完成 Scene 接线。

- [ ] **Step 1: 先扩充 Join fake，使测试可以暂停与失败**

在 `UAOnlineLobbyUITests.FakePlatform` 的现有 gate／计数字段中加入：

```csharp
public readonly TaskCompletionSource<bool> JoinGate =
    new TaskCompletionSource<bool>();
public bool PauseJoin;
public int JoinCalls;
```

以以下完整方法替换 fake 的现有 `JoinRoomAsync`：

```csharp
public async Task<UAOnlineMembership> JoinRoomAsync(string id, string player,
    UAOnlineCompatibility compatibility, CancellationToken token)
{
    JoinCalls++;
    JoinedId = id;
    HasActiveSession = true;
    ActiveSessionId = id;
    if (PauseJoin) await JoinGate.Task;
    return new UAOnlineMembership(Room(id), false);
}
```

在测试类的 helper 区加入共享 Overlay 测试夹具；它使用与 Task 2 相同的字段名，因此字段尚未存在时会形成明确 RED：

```csharp
private (GameObject overlay, TMP_Text title, TMP_Text message,
    TMP_Text progress) ConfigureRoomEntryOverlay(UAOnlineLobbyUI ui)
{
    var overlay = new GameObject("Creating room overlay");
    var modal = Child(overlay.transform, "Modal");
    TMP_Text title = Child(modal.transform, "Title")
        .AddComponent<TextMeshProUGUI>();
    TMP_Text message = Child(modal.transform, "Message")
        .AddComponent<TextMeshProUGUI>();
    TMP_Text progress = Child(modal.transform, "Progress")
        .AddComponent<TextMeshProUGUI>();
    title.text = "Creating room";
    message.text = "Setting up the online session and Relay connection.\n" +
        "Please wait. Do not close the game.";
    progress.text = "...";
    overlay.SetActive(false);
    cleanup.Add(overlay);
    Set(ui, "creatingRoomOverlay", overlay);
    Set(ui, "creatingRoomTitleText", title);
    Set(ui, "creatingRoomMessageText", message);
    Set(ui, "creatingProgressText", progress);
    return (overlay, title, message, progress);
}
```

- [ ] **Step 2: 写成功加入的 PlayMode 测试**

在 `UAOnlineLobbyUITests` 加入以下测试。它同时证明目标房名在点击时被保存、进度动画被复用、所有操作被锁定、重复 Join 被 single-flight 拦截，且成功后关闭 Overlay：

```csharp
[UnityTest]
public IEnumerator JoiningRoomOverlayShowsTargetAndBlocksControlsUntilJoinCompletes()
{
    UAOnlineLobbyUI ui = CreateUi();
    var feedback = ConfigureRoomEntryOverlay(ui);
    var platform = new FakePlatform { PauseJoin = true };
    var target = new UAOnlineRoomInfo("joinable", "Eva Lounge", "Host", 1, 2,
        UAOnlineRoomStatus.WaitingForPlayer, "asia", Compatibility,
        DateTimeOffset.UtcNow);
    platform.Rooms.Add(target);
    UAOnlineSession session = CreateSession(platform);
    yield return Wait(session.InitializeAsync("Player"));
    yield return Wait(session.RefreshRoomsAsync());
    int menuCalls = 0;
    ui.ConfigureActions(() => Deck("chosen"), () =>
    {
        menuCalls++;
        return Task.CompletedTask;
    });
    Bind(ui, session);
    Button join = ui.RoomListRoot.GetChild(0).GetComponent<Button>();
    int queryCalls = platform.QueryCalls;

    join.onClick.Invoke();

    Assert.That(session.State, Is.EqualTo(UAOnlineSessionState.Joining));
    Assert.That(platform.JoinCalls, Is.EqualTo(1));
    Assert.That(platform.JoinedId, Is.EqualTo("joinable"));
    Assert.That(feedback.overlay.activeSelf, Is.True);
    Assert.That(feedback.title.text, Is.EqualTo("Joining room"));
    Assert.That(feedback.message.text,
        Is.EqualTo("Connecting to “Eva Lounge”…"));
    InvokeUpdate(ui);
    Assert.That(feedback.progress.text, Does.Match("^\\.{1,3}$"));
    Assert.That(ui.CreateButton.interactable, Is.False);
    Assert.That(ui.RefreshButton.interactable, Is.False);
    Assert.That(ui.DeckDropdown.interactable, Is.False);
    Assert.That(Field<InputField>(ui, "playerNameInput").interactable, Is.False);
    Assert.That(Field<InputField>(ui, "roomNameInput").interactable, Is.False);
    Assert.That(join.interactable, Is.False);
    Assert.That(Field<Button>(ui, "backButton").interactable, Is.False);
    Assert.That(Field<Button>(ui, "readyButton").interactable, Is.False);
    Assert.That(Field<Button>(ui, "leaveButton").interactable, Is.False);

    join.onClick.Invoke();
    ui.CreateButton.onClick.Invoke();
    ui.RefreshButton.onClick.Invoke();
    Field<Button>(ui, "backButton").onClick.Invoke();
    Field<Button>(ui, "readyButton").onClick.Invoke();
    Field<Button>(ui, "leaveButton").onClick.Invoke();
    Assert.That(platform.JoinCalls, Is.EqualTo(1));
    Assert.That(platform.CreatedName, Is.Null);
    Assert.That(platform.QueryCalls, Is.EqualTo(queryCalls));
    Assert.That(platform.LeaveCalls, Is.Zero);
    Assert.That(menuCalls, Is.Zero);

    platform.JoinGate.SetResult(true);
    yield return Until(() => session.State == UAOnlineSessionState.InRoom);
    Assert.That(feedback.overlay.activeSelf, Is.False);
}
```

- [ ] **Step 3: 写失败加入与既有 Joining Back 语义测试**

加入以下失败测试：

```csharp
[UnityTest]
public IEnumerator FailedRoomJoinHidesOverlayRestoresBrowsingAndPreservesError()
{
    UAOnlineLobbyUI ui = CreateUi();
    var feedback = ConfigureRoomEntryOverlay(ui);
    var platform = new FakePlatform { PauseJoin = true };
    var target = new UAOnlineRoomInfo("joinable", "Failed Room", "Host", 1, 2,
        UAOnlineRoomStatus.WaitingForPlayer, "asia", Compatibility,
        DateTimeOffset.UtcNow);
    platform.Rooms.Add(target);
    UAOnlineSession session = CreateSession(platform);
    yield return Wait(session.InitializeAsync("Player"));
    yield return Wait(session.RefreshRoomsAsync());
    ui.ConfigureActions(() => Deck("chosen"), () => Task.CompletedTask);
    Bind(ui, session);

    ui.RoomListRoot.GetChild(0).GetComponent<Button>().onClick.Invoke();
    Assert.That(feedback.overlay.activeSelf, Is.True);
    platform.JoinGate.SetException(new InvalidOperationException("service detail"));

    yield return Until(() => session.State == UAOnlineSessionState.Browsing &&
        ui.CreateButton.interactable);
    Assert.That(feedback.overlay.activeSelf, Is.False);
    Assert.That(Field<string>(ui, "joiningRoomName"), Is.Empty);
    Assert.That(Field<Button>(ui, "backButton").interactable, Is.True);
    Assert.That(ui.RefreshButton.interactable, Is.True);
    Assert.That(ui.DeckDropdown.interactable, Is.True);
    Assert.That(Field<InputField>(ui, "playerNameInput").interactable, Is.True);
    Assert.That(Field<InputField>(ui, "roomNameInput").interactable, Is.True);
    Assert.That(ui.RoomListRoot.GetChild(0).GetComponent<Button>().interactable,
        Is.True);
    Assert.That(ui.StatusText.text, Is.EqualTo("Unable to connect to the host"));
}
```

同时把既有 `BusyLocksControlsAndErrorUnlocksThem` 中 Joining 状态的 Back 断言改为：

```csharp
Assert.That(Field<Button>(ui, "backButton").interactable, Is.False);
```

- [ ] **Step 4: 运行 Networking PlayMode 并确认 RED**

Run：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected：命令非零退出；新增测试因 `creatingRoomTitleText`／`creatingRoomMessageText`／`joiningRoomName` 尚不存在，或 Joining 尚未显示 Overlay／锁定 Back 而失败。不得在未观察到这些预期失败前修改 `UAOnlineLobbyUI.cs`。

- [ ] **Step 5: 在 `UAOnlineLobbyUI` 加入最小字段与共享状态判断**

在现有 Overlay 字段旁加入：

```csharp
[SerializeField] private GameObject creatingRoomOverlay;
[SerializeField] private TMP_Text creatingRoomTitleText;
[SerializeField] private TMP_Text creatingRoomMessageText;
[SerializeField] private TMP_Text creatingProgressText;
```

在现有私有运行时字段中加入：

```csharp
private string joiningRoomName = string.Empty;
```

在 `CanEnter()` 附近加入唯一共享判断：

```csharp
private static bool IsRoomEntryState(UAOnlineSessionState value) =>
    value == UAOnlineSessionState.Creating ||
    value == UAOnlineSessionState.Joining;
```

- [ ] **Step 6: 让 `RenderState` 驱动共享 Overlay 与精确文案**

以以下完整方法替换 `RenderState`：

```csharp
public void RenderState(UAOnlineSessionState state)
{
    bool initialized = this.state == UAOnlineSessionState.Initializing &&
        state == UAOnlineSessionState.Browsing;
    this.state = state;
    bool enteringRoom = IsRoomEntryState(state);
    if (state == UAOnlineSessionState.Joining)
    {
        SetText(creatingRoomTitleText, "Joining room");
        SetText(creatingRoomMessageText,
            $"Connecting to “{joiningRoomName}”…");
    }
    else
    {
        joiningRoomName = string.Empty;
        if (state == UAOnlineSessionState.Creating)
        {
            SetText(creatingRoomTitleText, "Creating room");
            SetText(creatingRoomMessageText,
                "Setting up the online session and Relay connection.\n" +
                "Please wait. Do not close the game.");
        }
    }
    if (creatingRoomOverlay != null)
        creatingRoomOverlay.SetActive(enteringRoom);
    if (state == UAOnlineSessionState.Initializing)
        SetText(statusText, "Connecting to online services");
    if (initialized && session != null)
    {
        if (playerNameInput != null)
            playerNameInput.SetTextWithoutNotify(session.DisplayName);
        if (deckDropdown != null && deckDropdown.options.Count > 0)
            OnDeckChanged(deckDropdown.value);
        else
            SetText(statusText, "No saved decks");
        SetRefreshLabel("Refresh");
    }
    bool inRoom = state == UAOnlineSessionState.InRoom ||
        state == UAOnlineSessionState.Reconnecting ||
        (state == UAOnlineSessionState.Leaving && roomSession != null);
    if (browsingPanel != null) browsingPanel.SetActive(!inRoom);
    if (inRoomPanel != null) inRoomPanel.SetActive(inRoom);
    BindRoom(session?.RoomSession);
    RefreshControls();
}
```

在 `Update()` 中只替换进度动画条件，保留后方自动刷新逻辑不变：

```csharp
if (IsRoomEntryState(state) && creatingProgressText != null)
{
    int dots = 1 + Mathf.FloorToInt(Time.unscaledTime * 2f) % 3;
    creatingProgressText.text = new string('.', dots);
}
```

- [ ] **Step 7: 在调用 Session 前保存点击时房名，并锁定 Back**

以以下完整方法替换 `OnJoinClicked`：

```csharp
private void OnJoinClicked(UAOnlineRoomInfo room)
{
    if (!CanEnter() || room.Status != UAOnlineRoomStatus.WaitingForPlayer ||
        room.PlayerCount >= room.MaxPlayers) return;
    _ = RunAsync(() =>
    {
        if (!TrySetPlayerName()) return Task.CompletedTask;
        joiningRoomName = room.Name ?? string.Empty;
        SetText(roomNameText, room.Name);
        SetText(regionText, room.Region);
        return session.JoinRoomAsync(room.Id, getSelectedDeck?.Invoke());
    });
}
```

以以下完整方法替换 `OnBackClicked`：

```csharp
private void OnBackClicked()
{
    if (IsRoomEntryState(state) || returningToMenu ||
        returnToMenu == null) return;
    _ = ReturnAsync();
}
```

把 `RefreshControls()` 的 Back 赋值替换为：

```csharp
if (backButton != null)
    backButton.interactable = !IsRoomEntryState(state) &&
        !returningToMenu;
```

其余控制继续使用既有 `state == Browsing`、`pendingOperations` 与 `roomSession` 条件，不建立第二套 busy flag。

- [ ] **Step 8: 运行 Networking PlayMode 并确认 GREEN**

Run：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected：exit code `0`，`956/956` 通过；两个新增 Join Overlay 测试、两个既有 Create Overlay 测试及 `BusyLocksControlsAndErrorUnlocksThem` 全部通过。

- [ ] **Step 9: 仅提交 Task 1 文件**

```powershell
git diff --check -- 'Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs' 'Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs'
git add -- 'Assets/Script/Network/Presentation/UAOnlineLobbyUI.cs' 'Assets/Tests/PlayMode/UAOnlineLobbyUITests.cs'
git diff --cached --stat
git commit -m "feat: show joining room feedback"
```

Expected：commit 只包含上述两个文件；测试结果 XML 与任何既有 dirty 文件保持 unstaged。

---

### Task 2: Scene Builder、Verifier 与唯一共享 Overlay 接线

**Files:**
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify by Builder: `Assets/Scenes/UA/UA Online Lobby.unity`

**Interfaces:**
- Consumes: Task 1 的 `creatingRoomTitleText` 与 `creatingRoomMessageText` 精确字段名。
- Produces: 唯一 `Creating room overlay/Modal/{Progress,Title,Message}` hierarchy；Title／Message／Progress 均属于该 Overlay，初始 inactive，运行时可在 Creating／Joining 间切换。

- [ ] **Step 1: 先记录 Online Lobby Scene 的既有差异，防止覆盖用户修改**

Run：

```powershell
git status --short -- 'Assets/Scenes/UA/UA Online Lobby.unity'
git diff -- 'Assets/Scenes/UA/UA Online Lobby.unity'
Get-FileHash -Algorithm SHA256 -LiteralPath 'Assets/Scenes/UA/UA Online Lobby.unity'
```

Expected：保存输出作为 Builder 前证据。实施者必须确认现有差异来自当前 `UANetworkSceneBuilder` 可重建内容；若 diff 含 Builder 不负责的手工对象或字段，停止 Task 2 并向用户报告具体对象名，不得运行 Builder 覆盖它们。

- [ ] **Step 2: 扩展 Builder 测试，锁定共享引用与默认文案**

在 `OnlineLobbyContainsNoIpOrPortControls` 取得 `progress` 的位置加入：

```csharp
TMP_Text title = (TMP_Text)ui.FindProperty(
    "creatingRoomTitleText")?.objectReferenceValue;
TMP_Text message = (TMP_Text)ui.FindProperty(
    "creatingRoomMessageText")?.objectReferenceValue;
```

以以下断言取代该测试目前只通过 hierarchy 查找 Title／Message 的断言：

```csharp
Assert.That(roots.SelectMany(root =>
    root.GetComponentsInChildren<Transform>(true)).Count(item =>
        item.name == "Creating room overlay"), Is.EqualTo(1));
Assert.That(roots.SelectMany(root =>
    root.GetComponentsInChildren<Transform>(true)).Count(item =>
        item.name == "Joining room overlay"), Is.Zero);
Assert.That(title, Is.Not.Null);
Assert.That(message, Is.Not.Null);
Assert.That(title.transform, Is.EqualTo(overlay.transform.Find("Modal/Title")));
Assert.That(message.transform, Is.EqualTo(overlay.transform.Find("Modal/Message")));
Assert.That(title.text, Is.EqualTo("Creating room"));
Assert.That(message.text,
    Is.EqualTo("Setting up the online session and Relay connection.\n" +
        "Please wait. Do not close the game."));
```

保留现有对 inactive、全屏 anchor／offset、topmost、raycast blocker、无 Button、Progress 子节点与全部 `[SerializeField]` 非空的断言。

- [ ] **Step 3: 扩展 Verifier fail-closed 测试**

在 `InvalidOnlineLobbyWiringFailsClosed` 的 TestCase 列表加入：

```csharp
[TestCase("missing overlay title", "creatingRoomTitleText")]
[TestCase("wrong overlay copy", "default English copy")]
[TestCase("duplicate joining overlay", "one shared room-entry overlay")]
```

在该测试的 `switch (fault)` 加入：

```csharp
case "missing overlay title":
    SetReference(ui, "creatingRoomTitleText", null);
    break;
case "wrong overlay copy":
    ((TMP_Text)state.FindProperty("creatingRoomMessageText")
        .objectReferenceValue).text = "Connecting";
    break;
case "duplicate joining overlay":
    new GameObject("Joining room overlay", typeof(RectTransform))
        .transform.SetParent(ui.transform, false);
    break;
```

- [ ] **Step 4: 运行 EditMode 并确认 RED**

Run：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected：命令非零退出；Builder 测试因 Scene 尚未接入 `creatingRoomTitleText`／`creatingRoomMessageText` 而失败，Verifier 新增的错误默认文案与第二个 Joining Overlay case 尚未被拒绝。不得以修改测试期望绕过 RED。

- [ ] **Step 5: 让 Builder 接线现有 Title 与 Message**

在 `UANetworkSceneBuilder.BuildOnlineLobby()` 创建 `creatingTitle`／`creatingMessage` 后、关闭 Overlay 前，把现有 reference block 改为：

```csharp
references["creatingRoomOverlay"] = creatingOverlay.gameObject;
references["creatingRoomTitleText"] = creatingTitle;
references["creatingRoomMessageText"] = creatingMessage;
references["creatingProgressText"] = progress;
creatingOverlay.gameObject.SetActive(false);
creatingOverlay.transform.SetAsLastSibling();
```

不创建新对象：沿用现有 `Creating room overlay/Modal/Title`、`Message` 与 `Progress`。

- [ ] **Step 6: 让 Build Verifier 验证引用、唯一性与精确默认文案**

把 `ValidateOnlineLobbyRoots` 的 `uiFields` 尾部改为：

```csharp
"regionText", "playerNamesText", "readyStatusText",
"creatingRoomOverlay", "creatingRoomTitleText",
"creatingRoomMessageText", "creatingProgressText"
```

在取得 `creatingOverlay` 后、现有 inactive／topmost 检查前加入：

```csharp
Transform[] transforms = roots.SelectMany(root =>
    root.GetComponentsInChildren<Transform>(true)).ToArray();
if (transforms.Count(item => item.name == "Creating room overlay") != 1 ||
    transforms.Any(item => item.name == "Joining room overlay"))
    throw new InvalidOperationException(
        "Online lobby requires one shared room-entry overlay and no Joining room overlay.");
TMP_Text creatingTitle =
    (TMP_Text)ReadObjectReference(ui, "creatingRoomTitleText");
TMP_Text creatingMessage =
    (TMP_Text)ReadObjectReference(ui, "creatingRoomMessageText");
if (creatingTitle.transform != creatingOverlay.transform.Find("Modal/Title") ||
    creatingMessage.transform != creatingOverlay.transform.Find("Modal/Message"))
    throw new InvalidOperationException(
        "Room-entry overlay title and message references must target the shared overlay.");
if (creatingTitle.text != "Creating room" ||
    creatingMessage.text !=
        "Setting up the online session and Relay connection.\n" +
        "Please wait. Do not close the game.")
    throw new InvalidOperationException(
        "Room-entry overlay requires the exact default English copy.");
```

保留现有 scene ownership、inactive、topmost、raycast blocker、non-cancelable、全屏 anchor／offset 检查。

- [ ] **Step 7: 用 Builder 生成 Scene，并证明两次构建 byte-identical**

Run：

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobbyTwiceAndValidate'
Get-FileHash -Algorithm SHA256 -LiteralPath 'Assets/Scenes/UA/UA Online Lobby.unity'
git diff -- 'Assets/Scenes/UA/UA Online Lobby.unity'
```

Expected：Editor exit code `0`，日志包含 `UA Online Lobby repeated build and validation passed.`；Builder 内建的前后 byte 比较通过。Scene diff 只新增 `creatingRoomTitleText`／`creatingRoomMessageText` 的序列化引用及 Builder 已定义的共享 Overlay 数据，不出现第二个 Overlay。

- [ ] **Step 8: 运行完整 EditMode 与 Networking PlayMode 回归**

Run：

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected：两条命令 exit code `0`；EditMode `1087/1087`、Networking PlayMode `956/956` 通过。既有 `UAEnglishUiAuditTests.OnlineLobbyUsesRequiredEnglishCopy`、Create Room Overlay、房间列表与 Online Session 测试不得新增失败。

- [ ] **Step 9: 审查最小 diff 并仅提交 Task 2 文件**

```powershell
git diff --check -- 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Scenes/UA/UA Online Lobby.unity'
git add -- 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Scenes/UA/UA Online Lobby.unity'
git diff --cached --stat
git diff --cached -- 'Assets/Scenes/UA/UA Online Lobby.unity'
git commit -m "build: wire shared room entry overlay"
```

Expected：commit 仅包含五个列出的 Task 2 文件；Scene 中只有一个 `Creating room overlay`，没有 `Joining room overlay`；所有预先存在的无关 dirty 文件保持 unstaged。

## Final Acceptance Evidence

- [ ] `git status --short` 证明受保护 dirty 文件仍未被提交，两个功能 commit 之外没有意外文件。
- [ ] `TestResults-PlayMode.xml` 显示 `FYP.UA.Networking.Tests` 零失败，Join 成功／失败与 Create 回归均通过。
- [ ] `TestResults-EditMode.xml` 显示零失败，Builder、Verifier 与英文 UI audit 均通过。
- [ ] Builder 日志证明连续两次 Online Lobby 构建 byte-identical；记录最终 Scene SHA-256。
- [ ] 人工启动 Windows Player：点击 `Eva Lounge` 的 Join 后，同一 Overlay 显示 `Joining room` 与 `Connecting to “Eva Lounge”…`；连接期间按钮不可用；成功进入等待房，失败则回到可操作列表并显示既有英文错误。
