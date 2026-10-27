# Match Result Popup Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在 `UA Battle Zone` 的正常规则终局后显示英文 Bootstrap 风格 Victory／Defeat Modal，并支持只读查看战场与安全返回 Online／LAN 大厅。

**Architecture:** 新增只负责结果呈现与异步离场反馈的 `UAMatchResultDialog`。`UABattlePresenter` 根据 privacy-safe `PlayerSnapshot` 判定本地 Victory／Defeat，在终局 Snapshot 到达时立即锁定输入，并在所有终局动画完成后显示 Dialog；`UANetworkBattleBinding` 注入 `Func<Task>` 返回动作，使 Dialog 不依赖 Online 或 LAN 单例。复用 `UACollapsiblePanel` 实现 `View Battlefield`／`Expand`，由 Battle Scene Builder 稳定生成 hierarchy，并由 Verifier 和测试锁定引用、文案、输入与幂等性。

**Tech Stack:** Unity 6000.3.9f1、C#、Unity UI、TextMesh Pro、MatchCore／Networking／Presentation assemblies、NUnit EditMode／PlayMode、现有 PowerShell Unity runners。

## Global Constraints

- 只在当前 `codex/public-network` 分支与当前 worktree 工作；不切换 branch，不新建 worktree。
- 保留且不得提交既有 dirty 文件：`.superpowers/sdd/progress.md`、`Assets/AddressableAssetsData/AddressableAssetSettings.asset`、`ProjectSettings/ProjectSettings.asset`、根目录测试 XML、`.superpowers/brainstorm/2045-1793010227/` 与 CardArt 测试 XML。
- 不新增 package、第三方依赖、Localization framework、AudioMixer、字体或图片资产。
- Popup 属于 `UA Battle Zone`，不得新增 Result Scene。
- 正常规则终局只显示 `VICTORY` 或 `DEFEAT`；不得加入 `DRAW`、rematch、奖励、统计或排名。
- 玩家可见文案必须为英文；结果 Modal 精确保留 `VICTORY`、`DEFEAT`、`Return to Lobby`、`View Battlefield`，其余 UI 继续通过 sentence-case audit。
- terminal interaction lock 在收到终局 Snapshot 时立即生效；Popup 必须等待攻击／伤害／Trigger／退场／抽牌／回牌动画完成。
- 最小化／展开不能恢复任何比赛 Command 输入。
- Online 返回 `UA Online Lobby`；LAN 返回 `UA Network Bootstrap`；清理与场景请求各最多执行一次。
- 断线、重连失败、无效 Snapshot 与 `IsMatchEndedSafely` 不得伪装成 Victory／Defeat。
- Builder 重复执行必须产出 byte-identical Battle Scene；Build Settings 顺序不得改变。
- 当前基线：完整 EditMode `1078/1078`；Networking PlayMode 最近一次 `935/937`，两项既有 `UAYesNoConfirmationDialog` teardown signature 单独复跑通过。必须区分既有不稳定项与本功能 regression。
- 未执行 Windows Player 人工清单前，不得宣称真实 Player 视觉、输入阻塞或 Online／LAN 离场体验完全通过。

## File Map

- Modify `Assets/Script/Network/Presentation/UACollapsiblePanel.cs`：保留 authored collapse button 的 caption 与 geometry。
- Modify `Assets/Tests/PlayMode/UACollapsiblePanelTests.cs`：覆盖 authored button 与重复 Attach。
- Create `Assets/Script/Network/Presentation/UAMatchResultDialog.cs`：结果呈现、collapse operation、异步返回与失败重试。
- Create `Assets/Tests/PlayMode/UAMatchResultDialogTests.cs`：独立 Dialog 测试。
- Modify `Assets/Script/Network/Presentation/UABattlePresenter.cs`：terminal lock、结果映射、动画后显示与生命周期。
- Modify `Assets/Tests/PlayMode/UABattlePresenterTests.cs`：终局、动画、幂等、recovery 与缺失 Winner。
- Modify `Assets/Script/Network/Presentation/UANetworkBattleBinding.cs`：注入并清除 `Func<Task>`。
- Modify `Assets/Script/UANetworkBootstrapRuntimeOwner.cs`、`Assets/Script/UAOnlineBootstrapRuntimeOwner.cs`：来源大厅路由。
- Modify `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`：清理顺序与精确 Scene。
- Modify `Assets/Script/Editor/UANetworkSceneBuilder.cs`、`Assets/Script/Editor/UANetworkBuildVerifier.cs`：生成与验证 Popup。
- Modify `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`、`Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`：Builder／Verifier coverage。
- Modify `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`：只允许 Result hierarchy 的已批准 display copy。
- Modify by Builder `Assets/Scenes/UA/UA Battle Zone.unity`。
- Create `docs/testing/ua-match-result-popup-checklist.md`：中文验收记录。

---

### Task 1: Authored Collapse Button Compatibility

**Files:**
- Modify: `Assets/Script/Network/Presentation/UACollapsiblePanel.cs`
- Modify: `Assets/Tests/PlayMode/UACollapsiblePanelTests.cs`

**Interfaces:**
- Consumes: `UACollapsiblePanel.Attach(GameObject, GameObject, Graphic)`.
- Produces: 相同 public API；现有 direct child `Collapse Button` 保留 authored layout/caption，缺少时继续生成现有 top-right `Minimize`。

- [ ] **Step 1: Write failing authored-button tests**

Add:

```csharp
[Test]
public void AttachPreservesAuthoredCollapseButtonCaptionAndGeometry()
{
    canvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
    var root = new GameObject("Operation", typeof(RectTransform));
    root.transform.SetParent(canvas.transform, false);
    var backdropObject = new GameObject("Backdrop", typeof(RectTransform),
        typeof(Image), typeof(CanvasGroup));
    backdropObject.transform.SetParent(root.transform, false);
    var content = new GameObject("Content", typeof(RectTransform),
        typeof(CanvasGroup));
    content.transform.SetParent(root.transform, false);
    var authored = new GameObject("Collapse Button", typeof(RectTransform),
        typeof(Image), typeof(Button));
    authored.transform.SetParent(content.transform, false);
    RectTransform rect = (RectTransform)authored.transform;
    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
    rect.anchoredPosition = new Vector2(170f, 32f);
    rect.sizeDelta = new Vector2(240f, 64f);
    TMP_Text label = new GameObject("Label", typeof(RectTransform),
        typeof(TextMeshProUGUI)).GetComponent<TMP_Text>();
    label.transform.SetParent(authored.transform, false);
    label.text = "View Battlefield";

    UACollapsiblePanel panel = UACollapsiblePanel.Attach(root, content,
        backdropObject.GetComponent<Image>());

    Assert.That(rect.anchoredPosition, Is.EqualTo(new Vector2(170f, 32f)));
    Assert.That(rect.sizeDelta, Is.EqualTo(new Vector2(240f, 64f)));
    Assert.That(label.text, Is.EqualTo("View Battlefield"));
    panel.BeginOperation("match-result:m1:victory", "Match result", "Victory");
    authored.GetComponent<Button>().onClick.Invoke();
    Assert.That(panel.IsCollapsed, Is.True);
}

[Test]
public void RepeatedAttachDoesNotDuplicateAuthoredCollapseListener()
{
    UACollapsiblePanel panel = CreatePanel(out GameObject content,
        out Image backdrop);
    UACollapsiblePanel.Attach(panel.gameObject, content, backdrop);
    panel.BeginOperation("one", "One");
    content.transform.Find("Collapse Button").GetComponent<Button>()
        .onClick.Invoke();
    Assert.That(panel.IsCollapsed, Is.True);
}
```

- [ ] **Step 2: Run PlayMode RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: authored geometry test fails because current `EnsureVisuals()` overwrites it. Record unchanged teardown baseline separately.

- [ ] **Step 3: Implement authored-layout preservation**

Replace collapse-button setup with:

```csharp
if (collapseButton == null)
{
    Transform existing = fullContent.transform.Find("Collapse Button");
    bool generated = existing == null;
    collapseButton = generated
        ? CreateButton(fullContent.transform, "Collapse Button", "Minimize")
        : existing.GetComponent<Button>();
    if (collapseButton == null)
        throw new InvalidOperationException(
            "Collapse Button requires a Unity UI Button component.");
    if (generated)
    {
        RectTransform rect = (RectTransform)collapseButton.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-12f, -12f);
        rect.sizeDelta = new Vector2(120f, 40f);
    }
}
collapseButton.onClick.RemoveListener(Collapse);
collapseButton.onClick.AddListener(Collapse);
```

- [ ] **Step 4: Run PlayMode GREEN**

Expected: both new tests plus existing `UACollapsiblePanelTests` pass; unrelated baseline identity is unchanged.

- [ ] **Step 5: Commit**

```powershell
git add -- 'Assets/Script/Network/Presentation/UACollapsiblePanel.cs' 'Assets/Tests/PlayMode/UACollapsiblePanelTests.cs'
git commit -m "fix: preserve authored collapse controls"
```

---

### Task 2: Match Result Dialog Component

**Files:**
- Create: `Assets/Script/Network/Presentation/UAMatchResultDialog.cs`
- Create by Unity import: `Assets/Script/Network/Presentation/UAMatchResultDialog.cs.meta`
- Create: `Assets/Tests/PlayMode/UAMatchResultDialogTests.cs`
- Create by Unity import: `Assets/Tests/PlayMode/UAMatchResultDialogTests.cs.meta`

**Interfaces:**
- Produces: `UAMatchResultKind { Victory, Defeat }`.
- Produces: `Show(string, UAMatchResultKind, Func<Task>)`, `HideForLifecycle()`, `IsShowing`, `CollapsiblePanel`.

- [ ] **Step 1: Write failing Dialog tests**

Create an inactive hierarchy helper, assign serialized fields by reflection, activate it, then test:

```csharp
[TestCase(UAMatchResultKind.Victory, "VICTORY", "You won the match.")]
[TestCase(UAMatchResultKind.Defeat, "DEFEAT",
    "Your opponent won the match.")]
public void ShowUsesExactLocalResultCopy(UAMatchResultKind result,
    string title, string description)
{
    UAMatchResultDialog dialog = CreateDialog();
    dialog.Show("m1", result, () => Task.CompletedTask);
    Assert.That(GetField<TMP_Text>(dialog, "titleText").text,
        Is.EqualTo(title));
    Assert.That(GetField<TMP_Text>(dialog, "descriptionText").text,
        Is.EqualTo(description));
    Assert.That(dialog.CollapsiblePanel.OperationId,
        Is.EqualTo($"match-result:m1:{result.ToString().ToLowerInvariant()}"));
}

[UnityTest]
public IEnumerator SameResultPreservesCollapsedState()
{
    UAMatchResultDialog dialog = CreateDialog();
    dialog.Show("m1", UAMatchResultKind.Victory,
        () => Task.CompletedTask);
    GetField<Button>(dialog, "viewBattlefieldButton").onClick.Invoke();
    yield return new WaitForSecondsRealtime(0.25f);
    dialog.Show("m1", UAMatchResultKind.Victory,
        () => Task.CompletedTask);
    Assert.That(dialog.CollapsiblePanel.IsCollapsed, Is.True);
    Assert.That(dialog.transform.Find("Collapsed Status Bar/Status")
        .GetComponent<TMP_Text>().text,
        Is.EqualTo("Match result · Victory"));
}

[UnityTest]
public IEnumerator ReturnRunsOnceAndFailureRestoresSafeRetry()
{
    UAMatchResultDialog dialog = CreateDialog();
    int calls = 0;
    dialog.Show("m1", UAMatchResultKind.Victory, () =>
    {
        calls++;
        return Task.FromException(new InvalidOperationException("secret path"));
    });
    Button button = GetField<Button>(dialog, "returnToLobbyButton");
    button.onClick.Invoke();
    button.onClick.Invoke();
    yield return null;
    yield return null;
    Assert.That(calls, Is.EqualTo(1));
    Assert.That(button.interactable, Is.True);
    Assert.That(GetField<TMP_Text>(dialog, "feedbackText").text,
        Is.EqualTo("Unable to leave the match. Please try again."));
}
```

在同一测试文件新增 `internal static UAMatchResultDialogFixtureFactory`。其 `Create(Transform parent = null)` 建立 root、blocker、frame、accent、三个 TMP labels 与两个 buttons；以 `BindingFlags.Instance | BindingFlags.NonPublic` 写入 Task 2 列出的九个 serialized fields。它必须先建立 direct child `MainFrame/Collapse Button`、写入 `View Battlefield`，再调用 `UACollapsiblePanel.Attach(root, frame, blockerImage)`，最后才启用 root 并回传 Dialog。Task 3 直接复用此 factory，不复制 hierarchy。

- [ ] **Step 2: Run PlayMode RED**

Expected: compilation fails because the new enum and component do not exist.

- [ ] **Step 3: Implement the Dialog**

Use these exact members and behavior:

```csharp
public enum UAMatchResultKind { Victory, Defeat }

public sealed class UAMatchResultDialog : MonoBehaviour
{
    [SerializeField] private GameObject fullContent;
    [SerializeField] private Image backdrop;
    [SerializeField] private Image accent;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text feedbackText;
    [SerializeField] private Button returnToLobbyButton;
    [SerializeField] private Button viewBattlefieldButton;
    [SerializeField] private UACollapsiblePanel collapsiblePanel;
    private Func<Task> returnAction;
    private string currentOperationId;
    private bool leaving;

    public bool IsShowing => collapsiblePanel != null && collapsiblePanel.IsOpen;
    public UACollapsiblePanel CollapsiblePanel => collapsiblePanel;
```

`Show` validates nonblank `matchId`, builds `match-result:{matchId}:{victory|defeat}`, returns early for the same open operation, sets green `#198754` or red `#DC3545`, writes the exact title/body, clears feedback, activates both buttons, calls `BeginOperation(operationId, "Match result", "Victory|Defeat")`, and moves the root to last sibling. `HandleReturnClicked` is `async void`, uses the `leaving` guard, disables both buttons, writes `Leaving the match…`, awaits the injected callback, and on exception logs only the exception type before restoring buttons with `Unable to leave the match. Please try again.`. `HideForLifecycle` clears callback/id/state, ends the operation and deactivates the root. `Awake`／`OnDestroy` add/remove only the Return listener; Task 1 owns the View listener.

- [ ] **Step 4: Run PlayMode GREEN**

Expected: exact copy, collapse idempotency, async single-flight, safe error and lifecycle tests pass.

- [ ] **Step 5: Commit**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAMatchResultDialog.cs' 'Assets/Script/Network/Presentation/UAMatchResultDialog.cs.meta' 'Assets/Tests/PlayMode/UAMatchResultDialogTests.cs' 'Assets/Tests/PlayMode/UAMatchResultDialogTests.cs.meta'
git commit -m "feat: add match result dialog"
```

---

### Task 3: Presenter Terminal Lock and Deferred Result

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: `UAMatchResultDialog`, `UAMatchResultKind`, `PlayerSnapshot.Outcome`, `WinnerPlayer`, existing deferred-animation lifecycle.
- Produces: `ConfigureReturnToLobby(Func<Task>)` and terminal-aware `AllowsInteraction`.

- [ ] **Step 1: Write failing terminal tests**

Extend the fixture to assign a test Dialog to `matchResultDialog`, then add:

```csharp
[TestCase(0, "VICTORY")]
[TestCase(1, "DEFEAT")]
public void TerminalSnapshotUsesLocalSeatPerspective(int winner,
    string expectedTitle)
{
    PresenterFixture fixture = CreatePresenterFixture();
    UAMatchResultDialog dialog =
        UAMatchResultDialogFixtureFactory.Create();
    SetField(fixture.Presenter, "matchResultDialog", dialog);
    fixture.Presenter.ConfigureLocalPlayer(new PlayerId(0));
    fixture.Presenter.ApplyRecoverySnapshot(Snapshot(1, Player(0), Player(1),
        outcome: winner == 0 ? MatchOutcome.PlayerZeroWon :
            MatchOutcome.PlayerOneWon,
        winner: new PlayerId(winner)));
    Assert.That(dialog.IsShowing, Is.True);
    Assert.That(GetField<TMP_Text>(dialog, "titleText").text,
        Is.EqualTo(expectedTitle));
    Assert.That(fixture.Presenter.AllowsInteraction, Is.False);
}

[Test]
public void TerminalSnapshotWithoutWinnerLocksAndDoesNotGuess()
{
    PresenterFixture fixture = CreatePresenterFixture();
    UAMatchResultDialog dialog =
        UAMatchResultDialogFixtureFactory.Create();
    SetField(fixture.Presenter, "matchResultDialog", dialog);
    UAInputCommandAdapter adapter = fixture.Presenter.GetComponent<
        UAInputCommandAdapter>();
    adapter.SetInputEnabled(true);
    fixture.Presenter.ApplyRecoverySnapshot(Snapshot(1, Player(0), Player(1),
        outcome: MatchOutcome.PlayerZeroWon, winner: null));
    Assert.That(adapter.InputEnabled, Is.False);
    Assert.That(dialog.IsShowing, Is.False);
}

[UnityTest]
public IEnumerator TerminalResultWaitsForFinalAnimationAndShowsOnce()
{
    PresenterFixture fixture = CreatePresenterFixture();
    UAMatchResultDialog dialog =
        UAMatchResultDialogFixtureFactory.Create();
    SetField(fixture.Presenter, "matchResultDialog", dialog);
    fixture.Presenter.ApplyRecoverySnapshot(Snapshot(1,
        Player(0, life: Zone(Card(null, null, "life", 0,
            CardZone.Life, 0))), Player(1)));
    fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
        outcome: MatchOutcome.PlayerOneWon, winner: new PlayerId(1)));
    UACombatAnimationController animation = fixture.Presenter.GetComponent<
        UACombatAnimationController>();
    Assert.That(animation.IsPlaying, Is.True);
    Assert.That(dialog.IsShowing, Is.False);
    yield return FinishEntryQueue(animation);
    Assert.That(dialog.IsShowing, Is.True);
    dialog.CollapsiblePanel.Collapse();
    fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
        outcome: MatchOutcome.PlayerOneWon, winner: new PlayerId(1)));
    Assert.That(dialog.CollapsiblePanel.IsCollapsed, Is.True);
}
```

Extend an existing binding test to assert terminal Snapshot leaves both `InputEnabled` and `InteractionEnabled` false.

- [ ] **Step 2: Run PlayMode RED**

Expected: no Dialog appears and recovery currently re-enables input.

- [ ] **Step 3: Implement terminal state**

Add `using System.Threading.Tasks`, serialized `UAMatchResultDialog matchResultDialog`, `Func<Task> returnToLobby`, and:

```csharp
public void ConfigureReturnToLobby(Func<Task> action) => returnToLobby = action;

private static bool IsTerminal(PlayerSnapshot snapshot) =>
    snapshot != null && snapshot.Outcome != MatchOutcome.InProgress;

private void LockTerminalInteraction()
{
    inputAdapter?.SetInputEnabled(false);
    effectSessionPresenter?.SetInteractionEnabled(false);
    effectSessionPresenter?.ApplySnapshot(null, new PlayerId(localPlayerSeat));
    fieldActionMenu?.Hide();
    ClearActionableOutlines();
    ResetConfirmationPanelsForLifecycle();
}

private void PresentMatchResult(PlayerSnapshot snapshot)
{
    if (!IsTerminal(snapshot) || matchResultDialog == null)
        return;
    LockTerminalInteraction();
    if (!snapshot.WinnerPlayer.HasValue)
    {
        Debug.LogError("[UABattlePresenter] Terminal snapshot has no winner.");
        return;
    }
    UAMatchResultKind result = snapshot.WinnerPlayer.Value.Value ==
        localPlayerSeat ? UAMatchResultKind.Victory : UAMatchResultKind.Defeat;
    matchResultDialog.Show(snapshot.MatchId, result, returnToLobby);
}
```

Change `AllowsInteraction` exactly to:

```csharp
internal bool AllowsInteraction => isActiveAndEnabled &&
    !recoveryInProgress && !animationInteractionDeferred &&
    !IsReadOnlyInspectionMode &&
    (latestAcceptedSnapshot == null ||
     latestAcceptedSnapshot.Outcome == MatchOutcome.InProgress);
```

Integration requirements:

- An accepted terminal Snapshot calls `LockTerminalInteraction()` immediately.
- Terminal Snapshot never passes a pending effect to `UAEffectSessionPresenter`.
- Recovery re-enables input/effect only for `Outcome == InProgress`.
- End of `ApplySnapshot` calls `PresentMatchResult` only when `!HasDeferredAnimations()`.
- `PresentLatestPanelsAfterAnimations` handles terminal Snapshot first, calls `PresentMatchResult`, then returns without enabling interaction.
- `ResetForNewMatch`, `OnDisable`, and `OnDestroy` call `matchResultDialog?.HideForLifecycle()`; destroy also clears `returnToLobby`.

- [ ] **Step 4: Run PlayMode GREEN**

Expected: perspective, missing-winner fail-closed, binding lock, deferred display, collapse preservation and recovery cases pass.

- [ ] **Step 5: Commit**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "feat: present terminal match results"
```

---

### Task 4: Online and LAN Return Routing

**Files:**
- Modify: `Assets/Script/Network/Presentation/UANetworkBattleBinding.cs`
- Modify: `Assets/Script/UANetworkBootstrapRuntimeOwner.cs`
- Modify: `Assets/Script/UAOnlineBootstrapRuntimeOwner.cs`
- Modify: `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`
- Modify constructor call sites only when required for compilation.

**Interfaces:**
- Produces: optional final `Func<Task> returnToLobby = null` on `UANetworkBattleBinding`.
- Produces: `UANetworkBootstrapRuntimeOwner.ReturnToNetworkLobbyAsync()`.
- Consumes: existing `UAOnlineBootstrapRuntimeOwner.ReturnToOnlineLobbyAsync()`.

- [ ] **Step 1: Write failing routing tests**

Add a LAN test parallel to `ReturnToMainMenuTearsDownBeforeExactSceneRequest`:

```csharp
[UnityTest]
public IEnumerator MatchResultReturnTearsDownLanBeforeNetworkLobbyRequest()
{
    GameObject managerObject = Track(new GameObject("result-network-manager"));
    UnityTransport transport = managerObject.AddComponent<UnityTransport>();
    NetworkManager manager = managerObject.AddComponent<NetworkManager>();
    manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport };
    manager.SetSingleton();
    transport.SetConnectionData("127.0.0.1", 17896, "127.0.0.1");
    Assert.That(manager.StartHost(), Is.True);
    Component owner = CreateOwner("result-return-owner");
    SetField(owner, "networkManager", manager);
    var roomTransport = new FakeRoomTransport();
    var room = new UANetworkRoomSession(roomTransport, CreateRoomDeck(),
        ids => null, (host, client) => MatchSetupEngine.Create(
            "result-return-test", host, client, 18),
        () => new UAReconnectService());
    SetField(owner, "roomSession", room);
    string requestedScene = null;
    SetField(owner, "loadScene", new Action<string>(sceneName =>
    {
        requestedScene = sceneName;
        Assert.That(roomTransport.Disposed, Is.True);
        Assert.That(manager.ShutdownInProgress, Is.True);
    }));
    Task leaving = InvokeOwner<Task>(owner, "ReturnToNetworkLobbyAsync");
    while (!leaving.IsCompleted)
        yield return null;
    leaving.GetAwaiter().GetResult();
    Assert.That(requestedScene, Is.EqualTo("UA Network Bootstrap"));
}
```

Add an Online case using the existing `BattleReturnPlatform.LeaveGate`: click the terminal Dialog Return button, assert `LeaveCalls == 1` and no Scene before releasing the gate, then assert exactly `UA Online Lobby`.

- [ ] **Step 2: Run PlayMode RED**

Expected: LAN method is missing and result-button callback is not injected.

- [ ] **Step 3: Inject callbacks through the binding**

Add `using System.Threading.Tasks`; append `Func<Task> returnToLobby = null` to the constructor; call `presenter.ConfigureReturnToLobby(returnToLobby)` after local-player configuration; call `presenter.ConfigureReturnToLobby(null)` in `Dispose()` before recovery.

Refactor LAN cleanup without changing Main Menu behavior:

```csharp
private bool returningToMenu;

private void ReturnToMainMenu() => ReturnToScene("UA Main Menu");

private Task ReturnToNetworkLobbyAsync()
{
    ReturnToScene("UA Network Bootstrap");
    return Task.CompletedTask;
}

private void ReturnToScene(string sceneName)
{
    if (returningToMenu)
        return;
    returningToMenu = true;
    try
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        battleBinding?.Dispose();
        battleBinding = null;
        roomSession?.Dispose();
        roomSession = null;
        if (networkManager != null && networkManager.IsListening)
            networkManager.Shutdown();
        if (instance == this)
            instance = null;
        Action<string> transition = loadScene;
        Destroy(gameObject);
        transition(sceneName);
    }
    catch (Exception error)
    {
        returningToMenu = false;
        Debug.LogWarning("[UANetworkBootstrapRuntimeOwner] Leave failed: " +
            error.GetType().Name);
        throw;
    }
}
```

Pass `ReturnToNetworkLobbyAsync` from LAN owner and existing `ReturnToOnlineLobbyAsync` from Online owner as the final binding constructor argument. Preserve Online timeout/retry and `returningToMenu` single-flight behavior.

- [ ] **Step 4: Run PlayMode GREEN**

Expected: LAN cleans before `UA Network Bootstrap`; Online waits for leave then requests only `UA Online Lobby`; existing Main Menu test still requests `UA Main Menu`.

- [ ] **Step 5: Commit**

```powershell
git add -- 'Assets/Script/Network/Presentation/UANetworkBattleBinding.cs' 'Assets/Script/UANetworkBootstrapRuntimeOwner.cs' 'Assets/Script/UAOnlineBootstrapRuntimeOwner.cs' 'Assets/Tests/PlayMode/UANetworkBootstrapTests.cs'
git commit -m "feat: return match results to source lobby"
```

Stage changed constructor-call test files only if the optional argument could not leave them byte-identical.

---

### Task 5: Battle Scene Builder, Verifier, and English Audit

**Files:**
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`
- Modify: `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`
- Modify by Builder: `Assets/Scenes/UA/UA Battle Zone.unity`

**Interfaces:**
- Produces: exactly one `Canvas/Match Result Modal` with one Dialog, one collapsible panel, one blocker, one frame, one authored collapse button and one collapsed bar.
- Produces: serialized `UABattlePresenter.matchResultDialog`.

- [ ] **Step 1: Write failing Builder tests**

Extend `BattleButtonBuilderRunsTwiceWithoutDuplicates()`:

```csharp
UAMatchResultDialog[] results = roots.SelectMany(root =>
    root.GetComponentsInChildren<UAMatchResultDialog>(true)).ToArray();
Assert.That(results, Has.Length.EqualTo(1));
UAMatchResultDialog result = results[0];
Assert.That(result.name, Is.EqualTo("Match Result Modal"));
Assert.That(result.gameObject.activeSelf, Is.False);
Assert.That(result.transform.GetSiblingIndex(),
    Is.EqualTo(result.transform.parent.childCount - 1));
Assert.That(result.GetComponents<UACollapsiblePanel>(), Has.Length.EqualTo(1));
Assert.That(result.transform.Find("BackgroundBlocker"), Is.Not.Null);
Assert.That(result.transform.Find("MainFrame/Accent"), Is.Not.Null);
Assert.That(result.transform.Find("MainFrame/Collapse Button")
    .GetComponentInChildren<TMP_Text>(true).text,
    Is.EqualTo("View Battlefield"));
Assert.That(result.transform.Find("MainFrame/Return to Lobby")
    .GetComponentInChildren<TMP_Text>(true).text,
    Is.EqualTo("Return to Lobby"));
Assert.That(new SerializedObject(presenter).FindProperty("matchResultDialog")
    .objectReferenceValue, Is.SameAs(result));
Assert.That(roots.SelectMany(root =>
    root.GetComponentsInChildren<UACollapsiblePanel>(true)).Count(),
    Is.EqualTo(4));
```

Add Verifier fault cases for missing presenter reference, duplicate Dialog, wrong backdrop, wrong collapse caption, active-at-rest root and non-last sibling. Every case must fail with a message containing `match result`.

Add to English audit:

```csharp
private static bool IsApprovedMatchResultDisplayCopy(UiString value) =>
    value.Path.Contains("Match Result Modal") && value.Value is
        "VICTORY" or "DEFEAT" or "Return to Lobby" or
        "View Battlefield";
```

Use this predicate only to skip `EveryActualSceneOwnedUiStringUsesSentenceCase`; never skip the CJK audit.

- [ ] **Step 2: Run EditMode RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: no result hierarchy/reference exists, so the new Builder/Verifier assertions fail.

- [ ] **Step 3: Generate the canonical hierarchy**

Add `EnsureMatchResultDialog(GameObject[] roots, UABattlePresenter presenter)` and call it after `EnsureCollapsibleBattlePanels(roots, presenter, selectionModal, optionModal)`. Canonicalize on every run:

```text
Match Result Modal: stretch to Canvas, inactive, final sibling
BackgroundBlocker: stretch, rgba(0,0,0,0.62), raycastTarget true, CanvasGroup
MainFrame: centered 620×390, #F8FAFC, CanvasGroup
Accent: top stretch, height 8, initial #198754
Title: "VICTORY", 52 px, #111827, centered
Description: "You won the match.", 28 px, #475569, centered
Feedback: empty, 20 px, #B42318, centered
Return to Lobby: 250×58, #0D6EFD
Collapse Button: 250×58, light outline, "View Battlefield"
```

Wire exact fields:

```csharp
UAMatchResultDialog dialog = GetOrAdd<UAMatchResultDialog>(root.gameObject);
UACollapsiblePanel collapsible = UACollapsiblePanel.Attach(
    root.gameObject, frame.gameObject, backdrop);
SetSerializedReference(dialog, "fullContent", frame.gameObject);
SetSerializedReference(dialog, "backdrop", backdrop);
SetSerializedReference(dialog, "accent", accent);
SetSerializedReference(dialog, "titleText", title);
SetSerializedReference(dialog, "descriptionText", description);
SetSerializedReference(dialog, "feedbackText", feedback);
SetSerializedReference(dialog, "returnToLobbyButton", returnButton);
SetSerializedReference(dialog, "viewBattlefieldButton", viewButton);
SetSerializedReference(dialog, "collapsiblePanel", collapsible);
SetSerializedReference(presenter, "matchResultDialog", dialog);
root.SetAsLastSibling();
root.gameObject.SetActive(false);
```

Destroy stale duplicate `Match Result Modal` roots only; do not rebuild unrelated Battle hierarchy.

- [ ] **Step 4: Extend production verification**

Require one `UAMatchResultDialog`; include `matchResultDialog` in Presenter references; validate every Dialog field belongs to the canonical root. Increase total collapsible-panel count from 3 to 4 and validate the result target without weakening selection／option／effect／inspector rules. Require inactive-at-rest and last-sibling invariants. Update `EnsureBattlePanelsTwiceAndValidate()` to require one Dialog and four panels.

- [ ] **Step 5: Run Builder twice**

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePanelsTwiceAndValidate'
```

Before running, hash and preserve every pre-existing dirty file. Afterward, restore only protected non-task drift from exact entry bytes; do not restore the intentionally generated Battle Scene. Expected: exit `0`, one result root, four panels, byte-identical second build.

- [ ] **Step 6: Run EditMode and PlayMode**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: no new failure. If the two documented teardown signatures recur, verify exact identity and focused pass before classifying them as baseline instability.

- [ ] **Step 7: Commit**

```powershell
git add -- 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Tests/EditMode/UAEnglishUiAuditTests.cs' 'Assets/Scenes/UA/UA Battle Zone.unity'
git commit -m "feat: build match result popup"
```

Confirm `git diff --cached --name-only` contains only these six paths.

---

### Task 6: Regression Evidence and Windows Player Acceptance

**Files:**
- Create: `docs/testing/ua-match-result-popup-checklist.md`

**Interfaces:**
- Consumes: Tasks 1–5 and existing baseline evidence.
- Produces: Chinese verification report separating automated proof, baseline instability and manual Player results.

- [ ] **Step 1: Record protected state**

Record branch, starting commit, task commits, `git status --short`, and before/after SHA-256 for every protected dirty file. State that historical unrecoverable dirty-file incidents were not repaired from HEAD or guessed bytes.

- [ ] **Step 2: Run final verification**

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePanelsTwiceAndValidate'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
git diff --check HEAD
git status --short
```

Record exact exit codes, totals, failing names and log paths. Never describe a non-zero suite as green. Confirm seven-scene Build Settings order is unchanged and protected dirty files remain unstaged.

- [ ] **Step 3: Execute or block the Windows Player checklist**

Record each item separately:

1. Winner sees green `VICTORY`; loser sees red `DEFEAT`.
2. Final animation completes before Modal.
3. Overlay blocks card, phase, selection and confirmation input.
4. `View Battlefield` minimizes to `Match result · Victory/Defeat`.
5. Minimized and expanded states never restore Commands.
6. `Expand` restores the same result without duplication.
7. Online leaves cloud session before `UA Online Lobby`.
8. LAN disposes room/NetworkManager before `UA Network Bootstrap`.
9. Double Return produces one cleanup and one Scene request.
10. 1280×720、1600×900、1920×1080 and Windowed／Borderless have no clipping.

Unavailable checks must be written as `BLOCKED — requires interactive Windows Player`, not inferred from automated tests.

- [ ] **Step 4: Commit evidence**

```powershell
git add -- 'docs/testing/ua-match-result-popup-checklist.md'
git commit -m "docs: record match result popup verification"
```

If Player verification is unavailable, commit automated evidence and explicit blocked items, then update the same document later.

---

## Final Review Gate

- `UAMatchResultDialog` has no UGS、LAN、owner or `SceneManager` dependency.
- Every terminal path stays non-interactive before and after collapse／expand.
- Repeated terminal Snapshot preserves collapsed state.
- Connection safety-end stays separate from Victory／Defeat.
- Online／LAN clean up before their exact Scene request.
- Battle Scene has one result root and four collapsible panels.
- Exact result copy is English; sentence-case exception is hierarchy-scoped.
- No protected dirty file is staged or replaced.
- Run final code review, resolve Critical／Important findings, rerun affected tests, then offer merge／push／retain options.
