# UA EVA 联网权威战斗 UI 改良实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 复用 `main` 的 BigImage 与 SelectionPanel 体验，为联网权威模式补齐卡牌 Hover、EVA-1-084C 手牌选择、双方公开区域查看、双方牌库计数和自适应布局。

**Architecture:** `PlayerSnapshot` 仍是唯一显示状态来源。Presentation 程序集通过小型接口输出可见卡牌、效果选择和公开区域视图；`Assembly-CSharp` 适配器复用 `UACardDatabase`、`UABattleDetailPanel` 与 `UACardSelectionModalUI`，但不重新启用旧版状态修改逻辑。场景布局由一个相对 RectTransform 布局组件和幂等 SceneBuilder 迁移维护。

**Tech Stack:** Unity 6000.3.9f1、C#、UGUI、TextMeshPro、Unity Test Framework、NUnit、Unity Netcode。

**Design Spec:** `docs/superpowers/specs/2026-08-20-ua-eva-authoritative-battle-ui-design.md`

## Global Constraints

- 工作目录固定为 `C:/Users/Inori/Unity/FYP/.worktrees/ua-eva-network-impl`，分支为 `codex/ua-eva-network-impl`。
- `PlayerSnapshot` 是联网场景的唯一显示状态来源；不得从旧版 `UABattleManager` 推断牌库、Graveyard、Remove Area 或效果选择状态。
- 领域模型 `Outside` 在玩家界面中统一显示为 `Graveyard`。
- 对手隐藏手牌、未公开 Life 和缺少公开 `DefinitionId` 的卡牌不得触发 BigImage 或 Viewer 身份解析。
- 卡牌选择只回传候选 Token；客户端不得自行抽牌、弃牌、移动卡牌或结算效果。
- 强制效果选择优先于普通 Viewer；提交后等待权威快照期间必须防止重复命令。
- 不恢复会修改对局状态的旧版 `UABattleCardUI`／`UABattleManager` 流程。
- 不覆盖、暂存或提交现有 `.vscode`、字体、Settings、ProjectSettings、测试 XML、`.slnx` 等无关修改。
- 实施过程中可以运行 EditMode、PlayMode、SceneBuilder 和只读 Network Build Verifier；不得生成 Player Build，也不得创建 ZIP。
- 每个行为修改必须遵循 RED → GREEN → REFACTOR，且每个任务只提交列出的文件。

## File Structure

- Create `Assets/Script/Network/Presentation/UABattleUiContracts.cs`：跨程序集的详情、效果选择和公开区域显示契约。
- Create `Assets/Script/Network/Presentation/UABattleUiContracts.cs.meta`：Unity 资源元数据。
- Modify `Assets/Script/Network/Presentation/UABattlePresenter.cs`：绑定可见身份、转发 Hover、投影双方区域数据。
- Modify `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`：把卡牌类 EffectSession 路由到权威 SelectionPanel 视图。
- Modify `Assets/Script/Battle/UA/UACardDefinitionArtResolverAdapter.cs`：复用卡牌数据库并显示 BigImage 详情。
- Create `Assets/Script/Battle/UA/UAAuthoritativeSelectionViewAdapter.cs`：实现 Presentation 选择视图接口并桥接 `UACardSelectionModalUI`。
- Create `Assets/Script/Battle/UA/UAAuthoritativeSelectionViewAdapter.cs.meta`：Unity 资源元数据。
- Modify `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`：增加权威选择模式、ViewerKey 和等待服务器确认状态。
- Modify `Assets/Script/Battle/UA/UACardSelectionOptionUI.cs`：支持 DefinitionId／Token 候选、缺图占位与 Hover。
- Create `Assets/Script/Battle/UA/UAAuthoritativeZonePanelUI.cs`：显示单个玩家的 Deck／Graveyard／Remove 数量并打开公开 Viewer。
- Create `Assets/Script/Battle/UA/UAAuthoritativeZonePanelUI.cs.meta`：Unity 资源元数据。
- Create `Assets/Script/Battle/UA/UABattleRelativeLayout.cs`：相对对手 Energy 定位 AP，并把玩家手牌固定到底部 Hand Dock。
- Create `Assets/Script/Battle/UA/UABattleRelativeLayout.cs.meta`：Unity 资源元数据。
- Modify `Assets/Script/Editor/UANetworkSceneBuilder.cs`：幂等创建、定位并绑定新组件与双方区域控件。
- Modify `Assets/Script/Editor/UANetworkBuildVerifier.cs`：要求新增 Provider 与场景引用存在。
- Modify `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`：验证相对布局、双方镜像与幂等迁移。
- Modify `Assets/Tests/PlayMode/UABattlePresenterTests.cs`：覆盖 Hover、EffectSession 路由、重复提交、恢复和双方区域投影。
- Modify `Assets/Scenes/UA/UA Battle Zone.unity`：保存 SceneBuilder 生成后的最终绑定。

---

### Task 1: 可见卡牌 Hover 与 BigImage 桥接

**Files:**
- Create: `Assets/Script/Network/Presentation/UABattleUiContracts.cs`
- Create: `Assets/Script/Network/Presentation/UABattleUiContracts.cs.meta`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs:10-40,217-303,685-706`
- Modify: `Assets/Script/Battle/UA/UACardDefinitionArtResolverAdapter.cs:1-39`
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: `IUACardDefinitionArtResolver.Resolve(string definitionId)` and visible `CardSnapshot.DefinitionId`.
- Produces: `IUACardDetailPresenter.ShowDetail(string definitionId)` and `UAPresentedCardIntentRelay.BindDetail(IUACardDetailPresenter presenter, string definitionId, bool liftOnHover)`.

- [ ] **Step 1: Write failing Hover tests**

Add a `RecordingDetailPresenter` and two tests to `UABattlePresenterTests`:

```csharp
private sealed class RecordingDetailPresenter : IUACardDetailPresenter
{
    public List<string> Requests { get; } = new();
    public void ShowDetail(string definitionId) => Requests.Add(definitionId);
}

[Test]
public void VisiblePresentedCardHoverShowsDetailAndLocalHandLifts()
{
    PresenterFixture fixture = CreatePresenterFixture();
    var details = new RecordingDetailPresenter();
    SetField(fixture.Presenter, "cardDetailPresenter", details);
    fixture.Presenter.ApplySnapshot(Snapshot(1,
        Player(0, hand: Zone(Card("visible-hand", "DEF/VISIBLE", null,
            0, CardZone.Hand, 0))), Player(1)));

    Transform card = FindPresented(fixture.PlayerHand, "visible-hand");
    Vector3 originalPosition = card.localPosition;
    Vector3 originalScale = card.localScale;
    ExecuteEvents.Execute(card.gameObject, new PointerEventData(null),
        ExecuteEvents.pointerEnterHandler);

    Assert.That(details.Requests, Is.EqualTo(new[] { "DEF/VISIBLE" }));
    Assert.That(card.localPosition.y, Is.GreaterThan(originalPosition.y));
    Assert.That(card.localScale.x, Is.GreaterThan(originalScale.x));

    ExecuteEvents.Execute(card.gameObject, new PointerEventData(null),
        ExecuteEvents.pointerExitHandler);
    Assert.That(card.localPosition, Is.EqualTo(originalPosition));
    Assert.That(card.localScale, Is.EqualTo(originalScale));
}

[Test]
public void HiddenOpponentCardHoverNeverShowsDetail()
{
    PresenterFixture fixture = CreatePresenterFixture();
    var details = new RecordingDetailPresenter();
    SetField(fixture.Presenter, "cardDetailPresenter", details);
    fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0),
        Player(1, hand: Zone(Card(null, null, "hidden-token", 1,
            CardZone.Hand, 0)))));

    Transform card = FindPresented(fixture.OpponentHand, "hidden-token");
    ExecuteEvents.Execute(card.gameObject, new PointerEventData(null),
        ExecuteEvents.pointerEnterHandler);

    Assert.That(details.Requests, Is.Empty);
    Assert.That(card.localScale, Is.EqualTo(Vector3.one));
}
```

- [ ] **Step 2: Run PlayMode tests and confirm RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: compilation or assertion failure because `IUACardDetailPresenter`, `cardDetailPresenter`, and Relay Hover handlers do not exist.

- [ ] **Step 3: Add the detail contract and presenter binding**

Create `UABattleUiContracts.cs` with the first contract; later tasks extend the same file:

```csharp
public interface IUACardDetailPresenter
{
    void ShowDetail(string definitionId);
}
```

In `UABattlePresenter`, add a serialized provider and resolved interface:

```csharp
[SerializeField] private MonoBehaviour cardDetailPresenterProvider;
[NonSerialized] internal IUACardDetailPresenter cardDetailPresenter;

private void Awake()
{
    if (definitionArtResolverProvider != null)
        definitionArtResolver =
            definitionArtResolverProvider as IUACardDefinitionArtResolver;
    if (cardDetailPresenterProvider != null)
        cardDetailPresenter =
            cardDetailPresenterProvider as IUACardDetailPresenter;
    UpdatePassBlock(snapshot: null);
    UpdateApDrawCardButton(snapshot: null);
}
```

Change `ReconcileZone` to accept `bool liftOnHover`, pass `local && player.Hand == zone` from `ReconcilePlayer`, and bind identity after `ApplyIdentity`:

```csharp
UAPresentedCardIntentRelay relay =
    visual.GetComponent<UAPresentedCardIntentRelay>();
relay?.BindDetail(cardDetailPresenter, visibleDefinition, liftOnHover);
```

- [ ] **Step 4: Implement Relay Hover without state mutation**

Extend `UAPresentedCardIntentRelay`:

```csharp
public sealed class UAPresentedCardIntentRelay : MonoBehaviour,
    IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler,
    IPointerEnterHandler, IPointerExitHandler
{
    private IUACardDetailPresenter detailPresenter;
    private string visibleDefinitionId;
    private bool liftOnHover;
    private bool hoverApplied;
    private Vector3 basePosition;
    private Vector3 baseScale;

    internal void BindDetail(IUACardDetailPresenter presenter,
        string definitionId, bool shouldLift)
    {
        if (!string.Equals(visibleDefinitionId, definitionId,
                StringComparison.Ordinal) || liftOnHover != shouldLift)
            RestoreHover();
        detailPresenter = presenter;
        visibleDefinitionId = definitionId;
        liftOnHover = shouldLift;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (string.IsNullOrWhiteSpace(visibleDefinitionId))
            return;
        detailPresenter?.ShowDetail(visibleDefinitionId);
        if (!liftOnHover || hoverApplied)
            return;
        hoverApplied = true;
        basePosition = transform.localPosition;
        baseScale = transform.localScale;
        transform.localPosition = basePosition + new Vector3(0f, 20f, 0f);
        transform.localScale = baseScale * 1.2f;
    }

    public void OnPointerExit(PointerEventData eventData) => RestoreHover();
    private void OnDisable() => RestoreHover();

    private void RestoreHover()
    {
        if (!hoverApplied)
            return;
        transform.localPosition = basePosition;
        transform.localScale = baseScale;
        hoverApplied = false;
    }
}
```

- [ ] **Step 5: Make the existing database adapter show `main` details**

Change the declaration and add the method:

```csharp
public sealed class UACardDefinitionArtResolverAdapter : MonoBehaviour,
    IUACardDefinitionArtResolver, IUALocalCardTypeResolver,
    IUACardDetailPresenter
{
    public void ShowDetail(string definitionId)
    {
        UACardDatabase database = UACardDatabase.Instance;
        UACardTemplate card = database == null ||
            string.IsNullOrWhiteSpace(definitionId)
            ? null
            : database.GetCardData(definitionId);
        if (card != null && UABattleDetailPanel.Instance != null)
            UABattleDetailPanel.Instance.ShowDetail(card);
    }
}
```

- [ ] **Step 6: Run PlayMode tests and confirm GREEN**

Run the Step 2 command. Expected: all `FYP.UA.Networking.Tests` tests pass; visible Hover records one DefinitionId and hidden Hover records none.

- [ ] **Step 7: Commit Task 1**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattleUiContracts.cs' 'Assets/Script/Network/Presentation/UABattleUiContracts.cs.meta' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Battle/UA/UACardDefinitionArtResolverAdapter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m 'fix: restore authoritative card hover details'
```

Expected: only the five listed paths are committed.

---

### Task 2: EffectSession 权威卡牌选择状态机

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattleUiContracts.cs`
- Modify: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs:8-260`
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:800-980`

**Interfaces:**
- Consumes: owner-visible `EffectSessionSnapshot.Candidates` and `UAInputCommandAdapter` effect commands.
- Produces: `UAEffectCardSelectionRequest`, `IUAEffectCardSelectionView`, session-aware single-submit behavior.

- [ ] **Step 1: Add failing card-view routing and duplicate-submit tests**

Add a fake view and a test:

```csharp
private sealed class RecordingEffectCardView : IUAEffectCardSelectionView
{
    public UAEffectCardSelectionRequest Request { get; private set; }
    public Action<IReadOnlyList<string>> Confirm { get; private set; }
    public Action Cancel { get; private set; }
    public int CloseCount { get; private set; }
    public bool InteractionEnabled { get; private set; } = true;

    public void Open(UAEffectCardSelectionRequest request,
        Action<IReadOnlyList<string>> confirm, Action cancel)
    {
        Request = request;
        Confirm = confirm;
        Cancel = cancel;
    }

    public void SetInteractionEnabled(bool enabled) =>
        InteractionEnabled = enabled;
    public void Close() => CloseCount++;
}

[Test]
public void CardEffectUsesImageSelectionViewAndSubmitsOnlyOnce()
{
    GameObject owner = Track(new GameObject("effect-card-view"));
    UAInputCommandAdapter adapter = owner.AddComponent<UAInputCommandAdapter>();
    UAEffectSessionPresenter presenter =
        owner.AddComponent<UAEffectSessionPresenter>();
    var commands = new List<MatchCommand>();
    var view = new RecordingEffectCardView();
    adapter.Configure(commands.Add, 0);
    SetField(presenter, "inputAdapter", adapter);
    SetField(presenter, "cardSelectionView", view);
    EffectSessionSnapshot session = CreateCardSession(
        "eva-084-discard", EffectSessionKind.Generic,
        new EffectSessionCandidateSnapshot("hand-a", "DEF/A", "A"),
        new EffectSessionCandidateSnapshot("hand-b", "DEF/B", "B"));

    presenter.ApplySnapshot(session, new PlayerId(0));
    view.Confirm(new[] { "hand-b" });
    view.Confirm(new[] { "hand-b" });

    Assert.That(view.Request.Candidates.Select(item => item.DefinitionId),
        Is.EqualTo(new[] { "DEF/A", "DEF/B" }));
    Assert.That(commands, Has.Count.EqualTo(1));
    Assert.That(view.InteractionEnabled, Is.False);
    presenter.SetInteractionEnabled(false);
    presenter.SetInteractionEnabled(true);
    view.Confirm(new[] { "hand-b" });
    Assert.That(commands, Has.Count.EqualTo(2),
        "Recovery must allow retrying a still-pending server session.");
    presenter.ApplySnapshot(null, new PlayerId(0));
    Assert.That(view.CloseCount, Is.EqualTo(1));
}

[Test]
public void CardEffectWithDuplicateTokenFailsClosed()
{
    GameObject owner = Track(new GameObject("invalid-effect-card-view"));
    UAEffectSessionPresenter presenter =
        owner.AddComponent<UAEffectSessionPresenter>();
    var view = new RecordingEffectCardView();
    SetField(presenter, "cardSelectionView", view);
    EffectSessionSnapshot invalid = CreateCardSession("invalid",
        EffectSessionKind.Generic,
        new EffectSessionCandidateSnapshot("duplicate", "DEF/A", "A"),
        new EffectSessionCandidateSnapshot("duplicate", "DEF/B", "B"));

    LogAssert.Expect(LogType.Error,
        "Effect session contains an empty or duplicate token.");
    presenter.ApplySnapshot(invalid, new PlayerId(0));

    Assert.That(view.Request, Is.Null);
    Assert.That(view.CloseCount, Is.EqualTo(1));
}
```

Add `CreateCardSession` beside existing snapshot helpers; construct an `EffectSessionState` with `ChoiceKind.Cards`, copy candidates into an `EffectSessionView`, then return `new EffectSessionSnapshot(view, null, candidates)`.

- [ ] **Step 2: Run PlayMode tests and confirm RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: compilation fails because the request and view contract do not exist.

- [ ] **Step 3: Add immutable selection request contracts**

Append to `UABattleUiContracts.cs`:

```csharp
public readonly struct UAEffectCardCandidate
{
    public UAEffectCardCandidate(string token, string definitionId,
        string displayText)
    {
        Token = token;
        DefinitionId = definitionId;
        DisplayText = displayText;
    }
    public string Token { get; }
    public string DefinitionId { get; }
    public string DisplayText { get; }
}

public sealed class UAEffectCardSelectionRequest
{
    public UAEffectCardSelectionRequest(string sessionId, string title,
        int minimumSelections, int maximumSelections, bool allowCancel,
        bool showSelectionOrder,
        IEnumerable<UAEffectCardCandidate> candidates)
    {
        SessionId = sessionId;
        Title = title;
        MinimumSelections = minimumSelections;
        MaximumSelections = maximumSelections;
        AllowCancel = allowCancel;
        ShowSelectionOrder = showSelectionOrder;
        Candidates = new ReadOnlyCollection<UAEffectCardCandidate>(
            (candidates ?? Array.Empty<UAEffectCardCandidate>()).ToArray());
    }
    public string SessionId { get; }
    public string Title { get; }
    public int MinimumSelections { get; }
    public int MaximumSelections { get; }
    public bool AllowCancel { get; }
    public bool ShowSelectionOrder { get; }
    public IReadOnlyList<UAEffectCardCandidate> Candidates { get; }
}

public interface IUAEffectCardSelectionView
{
    void Open(UAEffectCardSelectionRequest request,
        Action<IReadOnlyList<string>> confirm, Action cancel);
    void SetInteractionEnabled(bool enabled);
    void Close();
}
```

Add the required `using System`, `System.Collections.Generic`, `System.Collections.ObjectModel`, and `System.Linq` directives.

- [ ] **Step 4: Route non-option EffectSessions to the card view**

Add fields and resolve the provider in `Awake`:

```csharp
[SerializeField] private MonoBehaviour cardSelectionViewProvider;
[NonSerialized] internal IUAEffectCardSelectionView cardSelectionView;
private string presentedCardSessionId;
private bool awaitingCardSelectionSnapshot;

private void Awake()
{
    if (cardSelectionViewProvider != null)
        cardSelectionView =
            cardSelectionViewProvider as IUAEffectCardSelectionView;
}
```

At the end of `ApplySnapshot`, call `ReconcileCardSelectionView()`. Use:

```csharp
private bool UsesCardSelectionView() => currentSession != null &&
    currentSession.ChoiceKind != EffectChoiceKind.Option;

private void ReconcileCardSelectionView()
{
    if (!UsesCardSelectionView())
    {
        if (presentedCardSessionId != null)
            cardSelectionView?.Close();
        presentedCardSessionId = null;
        awaitingCardSelectionSnapshot = false;
        return;
    }
    if (presentedCardSessionId == currentSession.Id)
        return;

    presentedCardSessionId = currentSession.Id;
    awaitingCardSelectionSnapshot = false;
    EffectSessionCandidateSnapshot[] candidates =
        currentSession.Candidates.ToArray();
    bool invalidTokens = candidates.Any(candidate =>
            string.IsNullOrWhiteSpace(candidate.Token)) ||
        candidates.GroupBy(candidate => candidate.Token,
            StringComparer.Ordinal).Any(group => group.Count() != 1);
    if (invalidTokens)
    {
        Debug.LogError("Effect session contains an empty or duplicate token.");
        awaitingCardSelectionSnapshot = true;
        cardSelectionView?.Close();
        return;
    }
    var request = new UAEffectCardSelectionRequest(
        currentSession.Id, currentSession.StepId,
        currentSession.MinimumSelections, currentSession.MaximumSelections,
        currentSession.IsOptional,
        currentSession.ChoiceKind == EffectChoiceKind.OrderCards ||
            currentSession.RuleId ==
                EffectSessionKind.LifeTriggerOrder.ToString(),
        candidates.Select(candidate =>
            new UAEffectCardCandidate(candidate.Token,
                candidate.DefinitionId, candidate.DisplayText)));
    cardSelectionView?.Open(request,
        tokens => SubmitCardViewSelection(request.SessionId, tokens),
        () => CancelCardViewSelection(request.SessionId));
    cardSelectionView?.SetInteractionEnabled(interactionEnabled);
}
```

Make `ReconcileCandidates` project an empty candidate list while `UsesCardSelectionView()` is true, so the text list and card modal never duplicate the same session.

- [ ] **Step 5: Implement session-aware submit and cancel**

```csharp
private void SubmitCardViewSelection(string sessionId,
    IReadOnlyList<string> tokens)
{
    if (!interactionEnabled || awaitingCardSelectionSnapshot ||
        currentSession == null || currentSession.Id != sessionId)
        return;
    string[] selected = (tokens ?? Array.Empty<string>())
        .Where(token => !string.IsNullOrWhiteSpace(token))
        .Distinct(StringComparer.Ordinal).ToArray();
    if (selected.Length < currentSession.MinimumSelections ||
        selected.Length > currentSession.MaximumSelections ||
        selected.Any(token => currentSession.Candidates.All(candidate =>
            candidate.Token != token)))
        return;
    awaitingCardSelectionSnapshot = true;
    cardSelectionView?.SetInteractionEnabled(false);
    DispatchSelection(selected);
}

private void CancelCardViewSelection(string sessionId)
{
    if (!interactionEnabled || awaitingCardSelectionSnapshot ||
        currentSession == null || currentSession.Id != sessionId ||
        !currentSession.IsOptional)
        return;
    awaitingCardSelectionSnapshot = true;
    cardSelectionView?.SetInteractionEnabled(false);
    CancelOptional();
}
```

Extract the existing command choice in `SubmitSelection()` into `DispatchSelection(IReadOnlyList<string> selected)` and call it from both selection paths. `SetInteractionEnabled` must also forward to `cardSelectionView` unless `awaitingCardSelectionSnapshot` is true.

An explicit recovery must re-enable a still-pending session:

```csharp
public void SetInteractionEnabled(bool enabled)
{
    interactionEnabled = enabled;
    if (enabled)
        awaitingCardSelectionSnapshot = false;
    cardSelectionView?.SetInteractionEnabled(
        enabled && !awaitingCardSelectionSnapshot);
    foreach (GameObject candidate in candidateViews.Values)
    {
        Button button = candidate == null
            ? null
            : candidate.GetComponent<Button>();
        if (button != null)
            button.interactable = enabled;
    }
    UpdateButtonState();
}
```

- [ ] **Step 6: Run PlayMode tests and confirm GREEN**

Run the Step 2 command. Expected: card sessions open the fake card view, duplicate confirmations emit one command, and option sessions retain the existing text-candidate tests.

- [ ] **Step 7: Commit Task 2**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattleUiContracts.cs' 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m 'feat: route authoritative card effects to selection view'
```

---

### Task 3: 复用 `main` SelectionPanel 与卡牌候选 Prefab

**Files:**
- Create: `Assets/Script/Battle/UA/UAAuthoritativeSelectionViewAdapter.cs`
- Create: `Assets/Script/Battle/UA/UAAuthoritativeSelectionViewAdapter.cs.meta`
- Modify: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs:7-350`
- Modify: `Assets/Script/Battle/UA/UACardSelectionOptionUI.cs:6-160`
- Test: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: `IUAEffectCardSelectionView`, `UAEffectCardSelectionRequest`, `UACardDatabase`, existing modal controls and option prefab.
- Produces: `UAAuthoritativeSelectionViewAdapter`, `UACardSelectionModalUI.OpenAuthoritative(...)`, `CurrentViewerKey`, and DefinitionId Viewer mode used by Task 4.

- [ ] **Step 1: Write a failing modal bridge test**

In `UANetworkSceneBuilderTests`, add a reflection contract test that does not depend on the serialized binding created in Task 5:

```csharp
Type adapterType = Type.GetType(
    "UAAuthoritativeSelectionViewAdapter, Assembly-CSharp");
Type modalType = Type.GetType("UACardSelectionModalUI, Assembly-CSharp");
Assert.That(adapterType, Is.Not.Null);
Assert.That(modalType, Is.Not.Null);
Assert.That(typeof(IUAEffectCardSelectionView).IsAssignableFrom(adapterType),
    Is.True);
Assert.That(modalType.GetMethod("OpenAuthoritative"), Is.Not.Null);
Assert.That(modalType.GetMethod("SetAuthoritativeInteractionEnabled"),
    Is.Not.Null);
Assert.That(modalType.GetMethod("CloseAuthoritative"), Is.Not.Null);
Assert.That(modalType.GetMethod("OpenDefinitionViewer"), Is.Not.Null);
```

Add a PlayMode bridge test using reflection for the Assembly-CSharp types:

```csharp
[Test]
public void AuthoritativeSelectionReplacesViewerAndWaitsForServerClose()
{
    Type modalType = Type.GetType("UACardSelectionModalUI, Assembly-CSharp");
    Type optionType = Type.GetType("UACardSelectionOptionUI, Assembly-CSharp");
    Type adapterType = Type.GetType(
        "UAAuthoritativeSelectionViewAdapter, Assembly-CSharp");
    GameObject root = Track(new GameObject("modal", typeof(RectTransform),
        typeof(CanvasGroup)));
    Component modal = root.AddComponent(modalType);
    SetField(modal, "canvasGroup", root.GetComponent<CanvasGroup>());
    SetField(modal, "titleText", TmpChild(root, "Title"));
    SetField(modal, "descriptionText", TmpChild(root, "Description"));
    SetField(modal, "selectedCountText", TmpChild(root, "Count"));
    SetField(modal, "cardGridContent", Child(root, "Cards"));
    Button cancel = ButtonChild(root, "Cancel");
    Button confirm = ButtonChild(root, "Confirm");
    SetField(modal, "cancelButton", cancel);
    SetField(modal, "confirmButton", confirm);
    SetField(modal, "confirmButtonText", TmpChild(confirm.gameObject,
        "ConfirmText"));
    SetField(modal, "cancelButtonText", TmpChild(cancel.gameObject,
        "CancelText"));
    GameObject optionObject = Track(new GameObject("OptionPrefab",
        typeof(RectTransform), typeof(Image), typeof(Button)));
    Component optionPrefab = optionObject.AddComponent(optionType);
    SetField(optionPrefab, "cardImage", optionObject.GetComponent<Image>());
    SetField(optionPrefab, "button", optionObject.GetComponent<Button>());
    SetField(modal, "optionPrefab", optionPrefab);
    Component adapter = root.AddComponent(adapterType);
    SetField(adapter, "modalUI", modal);
    var view = (IUAEffectCardSelectionView)adapter;

    modalType.GetMethod("OpenDefinitionViewer").Invoke(modal,
        new object[] { "Player:graveyard", "Player Graveyard",
            Array.Empty<string>() });
    var request = new UAEffectCardSelectionRequest("session", "Discard",
        1, 1, false, false, new[]
        {
            new UAEffectCardCandidate("token", "DEF/MISSING", "Missing")
        });
    view.Open(request, _ => { }, () => { });

    Assert.That(modalType.GetProperty("CurrentViewerKey").GetValue(modal),
        Is.Null, "Forced selection must replace the ordinary viewer.");
    Component[] options = modal.GetComponentsInChildren(optionType, true);
    Assert.That(options, Has.Length.EqualTo(1));
    TMP_Text fallback = options[0].transform.Find("MissingArtLabel")
        .GetComponent<TMP_Text>();
    Assert.That(fallback.gameObject.activeSelf, Is.True);
    Assert.That(fallback.text, Is.EqualTo("DEF/MISSING"));
    view.SetInteractionEnabled(false);
    Assert.That(confirm.interactable, Is.False);
    Assert.That(root.activeSelf, Is.True,
        "The modal waits for a server snapshot instead of closing locally.");
    view.Close();
    Assert.That(root.activeSelf, Is.False);
}
```

Add these helpers beside the existing `TextChild` helper:

```csharp
private static TMP_Text TmpChild(GameObject parent, string name)
{
    GameObject child = new GameObject(name, typeof(RectTransform),
        typeof(CanvasRenderer), typeof(TextMeshProUGUI));
    child.transform.SetParent(parent.transform, false);
    return child.GetComponent<TMP_Text>();
}

private static Button ButtonChild(GameObject parent, string name)
{
    GameObject child = new GameObject(name, typeof(RectTransform),
        typeof(CanvasRenderer), typeof(Image), typeof(Button));
    child.transform.SetParent(parent.transform, false);
    return child.GetComponent<Button>();
}
```

- [ ] **Step 2: Run EditMode tests and confirm RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: adapter type or modal methods are missing, so both the reflection contract and bridge behavior are RED.

- [ ] **Step 3: Add authoritative candidate support to option UI**

Add state and initialization to `UACardSelectionOptionUI`:

```csharp
private string authoritativeToken;
private string authoritativeDefinitionId;
private TMP_Text fallbackText;
public string AuthoritativeToken => authoritativeToken;

public void InitAuthoritative(UACardTemplate cardData, string definitionId,
    string token, UACardSelectionModalUI modal)
{
    sourceCard = null;
    owner = modal;
    topDeckItem = null;
    viewCardData = cardData;
    authoritativeToken = token;
    authoritativeDefinitionId = definitionId;
    SetSelectionOrder(0);
    Sprite sprite = cardData == null || UACardDatabase.Instance == null
        ? null
        : UACardDatabase.Instance.GetCardSprite(cardData.ImageUrl);
    if (cardImage != null)
        cardImage.sprite = sprite;
    SetFallback(sprite == null ? definitionId : string.Empty);
    SetSelected(false);
    if (button == null)
        button = GetComponent<Button>();
    button.onClick.RemoveAllListeners();
    button.onClick.AddListener(() => owner.ToggleSelection(this));
    button.interactable = true;
}
```

Implement the missing-art label exactly once:

```csharp
private void SetFallback(string value)
{
    if (fallbackText == null)
    {
        Transform existing = transform.Find("MissingArtLabel");
        fallbackText = existing == null
            ? new GameObject("MissingArtLabel", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(TextMeshProUGUI))
                .GetComponent<TextMeshProUGUI>()
            : existing.GetComponent<TextMeshProUGUI>();
        fallbackText.transform.SetParent(transform, false);
        RectTransform rect = fallbackText.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(6f, 6f);
        rect.offsetMax = new Vector2(-6f, -6f);
        fallbackText.alignment = TextAlignmentOptions.Center;
        fallbackText.enableWordWrapping = true;
        fallbackText.raycastTarget = false;
    }
    fallbackText.text = value ?? string.Empty;
    fallbackText.gameObject.SetActive(!string.IsNullOrWhiteSpace(value));
}
```

Update `OnPointerEnter` to use only `viewCardData`; when it is null, return without consulting `authoritativeToken`.

- [ ] **Step 4: Add the authoritative mode to the existing modal**

Add fields:

```csharp
private UAEffectCardSelectionRequest authoritativeRequest;
private Action<IReadOnlyList<string>> authoritativeConfirm;
private Action authoritativeCancel;
public string CurrentViewerKey { get; private set; }
```

Add `OpenAuthoritative`:

```csharp
public void OpenAuthoritative(UAEffectCardSelectionRequest request,
    Action<IReadOnlyList<string>> onConfirm, Action onCancel)
{
    if (request == null)
        throw new ArgumentNullException(nameof(request));
    ResetModesAndOptions();
    authoritativeRequest = request;
    authoritativeConfirm = onConfirm;
    authoritativeCancel = onCancel;
    gameObject.SetActive(true);
    titleText.text = request.Title;
    descriptionText.text = string.Empty;
    confirmButton.gameObject.SetActive(true);
    cancelButton.gameObject.SetActive(request.AllowCancel);
    foreach (UAEffectCardCandidate candidate in request.Candidates)
    {
        UACardTemplate card = UACardDatabase.Instance == null
            ? null
            : UACardDatabase.Instance.GetCardData(candidate.DefinitionId);
        UACardSelectionOptionUI option =
            Instantiate(optionPrefab, cardGridContent);
        option.InitAuthoritative(card, candidate.DefinitionId,
            candidate.Token, this);
        optionUIs.Add(option);
    }
    SetCanvasVisible(true);
    RefreshState();
}
```

Refactor the existing repeated reset/canvas code into these exact helpers:

```csharp
private void ResetModesAndOptions()
{
    currentRequest = null;
    currentTopDeckRequest = null;
    authoritativeRequest = null;
    authoritativeConfirm = null;
    authoritativeCancel = null;
    CurrentViewerKey = null;
    selectedOptions.Clear();
    ClearOptions();
}

private void SetCanvasVisible(bool visible)
{
    if (canvasGroup == null)
        return;
    canvasGroup.alpha = visible ? 1f : 0f;
    canvasGroup.interactable = visible;
    canvasGroup.blocksRaycasts = visible;
}
```

Handle authoritative mode first in `Confirm()` and `Cancel()` without closing before server confirmation:

```csharp
if (authoritativeRequest != null)
{
    if (selectedOptions.Count < authoritativeRequest.MinimumSelections ||
        selectedOptions.Count > authoritativeRequest.MaximumSelections)
        return;
    string[] tokens = selectedOptions.Items
        .Select(item => item.AuthoritativeToken).ToArray();
    SetAuthoritativeInteractionEnabled(false);
    authoritativeConfirm?.Invoke(tokens);
    return;
}
```

```csharp
if (authoritativeRequest != null)
{
    if (!authoritativeRequest.AllowCancel)
        return;
    SetAuthoritativeInteractionEnabled(false);
    authoritativeCancel?.Invoke();
    return;
}
```

Keep both legacy request branches unchanged. In `RefreshOptionVisuals`, set
`showOrder` when either the top-deck request or authoritative request asks for
selection order.

Add:

```csharp
public void SetAuthoritativeInteractionEnabled(bool enabled)
{
    if (authoritativeRequest == null)
        return;
    confirmButton.interactable = enabled &&
        selectedOptions.Count >= authoritativeRequest.MinimumSelections;
    cancelButton.interactable = enabled && authoritativeRequest.AllowCancel;
    foreach (UACardSelectionOptionUI option in optionUIs)
        option.GetComponent<Button>().interactable = enabled;
}

public void CloseAuthoritative()
{
    if (authoritativeRequest != null)
        Close();
}
```

- [ ] **Step 5: Add keyed DefinitionId Viewer support**

Add an overload that cannot override an active authoritative request:

```csharp
public void OpenDefinitionViewer(string viewerKey, string title,
    IReadOnlyList<string> definitionIds)
{
    if (authoritativeRequest != null)
        return;
    ResetModesAndOptions();
    CurrentViewerKey = viewerKey;
    gameObject.SetActive(true);
    titleText.text = title;
    descriptionText.text = string.Empty;
    string[] ids = (definitionIds ?? Array.Empty<string>()).ToArray();
    selectedCountText.text = ids.Length.ToString();
    confirmButton.gameObject.SetActive(false);
    cancelButton.gameObject.SetActive(true);
    cancelButtonText.text = "Close";
    foreach (string definitionId in ids)
    {
        UACardTemplate card = UACardDatabase.Instance == null
            ? null
            : UACardDatabase.Instance.GetCardData(definitionId);
        UACardSelectionOptionUI option =
            Instantiate(optionPrefab, cardGridContent);
        option.InitAuthoritative(card, definitionId, null, this);
        option.GetComponent<Button>().interactable = false;
        optionUIs.Add(option);
    }
    SetCanvasVisible(true);
}
```

`Close()` and every non-Viewer `Open` path must clear `CurrentViewerKey`.

- [ ] **Step 6: Implement the Presentation adapter**

Create:

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class UAAuthoritativeSelectionViewAdapter : MonoBehaviour,
    IUAEffectCardSelectionView
{
    [SerializeField] private UACardSelectionModalUI modalUI;

    public void Open(UAEffectCardSelectionRequest request,
        Action<IReadOnlyList<string>> confirm, Action cancel) =>
        modalUI?.OpenAuthoritative(request, confirm, cancel);

    public void SetInteractionEnabled(bool enabled) =>
        modalUI?.SetAuthoritativeInteractionEnabled(enabled);

    public void Close() => modalUI?.CloseAuthoritative();
}
```

- [ ] **Step 7: Run EditMode tests and confirm GREEN**

Run both Step 2 commands. Expected: EditMode and PlayMode pass, forced selection replaces Viewer state, and the modal stays open but disabled until `Close()` represents the next server snapshot. Task 5 separately adds and verifies the serialized scene binding.

- [ ] **Step 8: Commit Task 3**

```powershell
git add -- 'Assets/Script/Battle/UA/UAAuthoritativeSelectionViewAdapter.cs' 'Assets/Script/Battle/UA/UAAuthoritativeSelectionViewAdapter.cs.meta' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Script/Battle/UA/UACardSelectionOptionUI.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m 'feat: reuse card selection modal for network effects'
```

---

### Task 4: 双方 Deck／Graveyard／Remove 权威区域面板

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattleUiContracts.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs:20-50,140-235`
- Create: `Assets/Script/Battle/UA/UAAuthoritativeZonePanelUI.cs`
- Create: `Assets/Script/Battle/UA/UAAuthoritativeZonePanelUI.cs.meta`
- Modify: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: each `PlayerStateSnapshot.Deck.Count`, `Outside`, `Removed` and Task 3 `OpenDefinitionViewer`.
- Produces: `UAPublicZonePanelView` and `IUAAuthoritativeZonePanelView.Apply(UAPublicZonePanelView view)` for local and opponent panels.

- [ ] **Step 1: Write failing local/opponent projection tests**

Add a fake panel and test:

```csharp
private sealed class RecordingZonePanel : IUAAuthoritativeZonePanelView
{
    public UAPublicZonePanelView Last { get; private set; }
    public void Apply(UAPublicZonePanelView view) => Last = view;
}

[Test]
public void SnapshotProjectsBothPlayersPublicZoneCountsAndDefinitions()
{
    PresenterFixture fixture = CreatePresenterFixture();
    var localPanel = new RecordingZonePanel();
    var opponentPanel = new RecordingZonePanel();
    SetField(fixture.Presenter, "localZonePanel", localPanel);
    SetField(fixture.Presenter, "opponentZonePanel", opponentPanel);
    fixture.Presenter.ApplySnapshot(Snapshot(1,
        Player(0, deck: new ZoneSnapshot(31, Array.Empty<CardSnapshot>()),
            outside: Zone(Card("local-g", "DEF/LG", null, 0,
                CardZone.Outside, 0)),
            removed: Zone(Card("local-r", "DEF/LR", null, 0,
                CardZone.Removed, 0))),
        Player(1, deck: new ZoneSnapshot(27, Array.Empty<CardSnapshot>()),
            outside: Zone(Card("opponent-g", "DEF/OG", null, 1,
                CardZone.Outside, 0)),
            removed: Zone(Card("opponent-r", "DEF/OR", null, 1,
                CardZone.Removed, 0)))));

    Assert.That(localPanel.Last.DeckCount, Is.EqualTo(31));
    Assert.That(localPanel.Last.GraveyardDefinitionIds,
        Is.EqualTo(new[] { "DEF/LG" }));
    Assert.That(opponentPanel.Last.DeckCount, Is.EqualTo(27));
    Assert.That(opponentPanel.Last.RemovedDefinitionIds,
        Is.EqualTo(new[] { "DEF/OR" }));
}
```

- [ ] **Step 2: Run PlayMode tests and confirm RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: zone view contract and Presenter fields are missing.

- [ ] **Step 3: Add immutable public-zone contracts**

Append:

```csharp
public sealed class UAPublicZonePanelView
{
    public UAPublicZonePanelView(int deckCount,
        IEnumerable<string> graveyardDefinitionIds,
        IEnumerable<string> removedDefinitionIds)
    {
        DeckCount = deckCount;
        GraveyardDefinitionIds = Copy(graveyardDefinitionIds);
        RemovedDefinitionIds = Copy(removedDefinitionIds);
    }
    public int DeckCount { get; }
    public IReadOnlyList<string> GraveyardDefinitionIds { get; }
    public IReadOnlyList<string> RemovedDefinitionIds { get; }
    private static IReadOnlyList<string> Copy(IEnumerable<string> source) =>
        new ReadOnlyCollection<string>((source ?? Array.Empty<string>())
            .Where(value => !string.IsNullOrWhiteSpace(value)).ToArray());
}

public interface IUAAuthoritativeZonePanelView
{
    void Apply(UAPublicZonePanelView view);
}
```

- [ ] **Step 4: Project local and opponent snapshots**

Add serialized providers and internal interfaces to `UABattlePresenter`, resolve them in `Awake`, then call this after `UpdateStatus(snapshot)`:

```csharp
private void UpdateZonePanels(PlayerStateSnapshot local,
    PlayerStateSnapshot opponent)
{
    if (local != null)
        localZonePanel?.Apply(ToZonePanelView(local));
    if (opponent != null)
        opponentZonePanel?.Apply(ToZonePanelView(opponent));
}

private static UAPublicZonePanelView ToZonePanelView(
    PlayerStateSnapshot player) => new(
        player.Deck.Count,
        player.Outside.Cards.Select(card => card.DefinitionId),
        player.Removed.Cards.Select(card => card.DefinitionId));
```

Use fields `localZonePanelProvider`, `opponentZonePanelProvider`, `localZonePanel`, and `opponentZonePanel` with exact interface types.

- [ ] **Step 5: Implement one reusable authoritative zone panel**

Create:

```csharp
using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UAAuthoritativeZonePanelUI : MonoBehaviour,
    IUAAuthoritativeZonePanelView
{
    [SerializeField] private string panelKey;
    [SerializeField] private UACardSelectionModalUI modalUI;
    [SerializeField] private TMP_Text deckCountText;
    [SerializeField] private TMP_Text graveyardCountText;
    [SerializeField] private TMP_Text removeAreaCountText;
    [SerializeField] private Button graveyardButton;
    [SerializeField] private Button removeAreaButton;
    private UAPublicZonePanelView current;

    private void Awake()
    {
        graveyardButton?.onClick.AddListener(OpenGraveyard);
        removeAreaButton?.onClick.AddListener(OpenRemoved);
    }

    private void OnDestroy()
    {
        graveyardButton?.onClick.RemoveListener(OpenGraveyard);
        removeAreaButton?.onClick.RemoveListener(OpenRemoved);
    }

    public void Apply(UAPublicZonePanelView view)
    {
        current = view ?? new UAPublicZonePanelView(0,
            Array.Empty<string>(), Array.Empty<string>());
        SetText(deckCountText, current.DeckCount.ToString());
        SetText(graveyardCountText,
            current.GraveyardDefinitionIds.Count.ToString());
        SetText(removeAreaCountText,
            current.RemovedDefinitionIds.Count.ToString());
        string viewerKey = modalUI == null ? null : modalUI.CurrentViewerKey;
        if (viewerKey == panelKey + ":graveyard")
            OpenGraveyard();
        else if (viewerKey == panelKey + ":removed")
            OpenRemoved();
    }

    private void OpenGraveyard() => modalUI?.OpenDefinitionViewer(
        panelKey + ":graveyard", panelKey + " Graveyard",
        current?.GraveyardDefinitionIds ?? Array.Empty<string>());

    private void OpenRemoved() => modalUI?.OpenDefinitionViewer(
        panelKey + ":removed", panelKey + " Remove Area",
        current?.RemovedDefinitionIds ?? Array.Empty<string>());

    private static void SetText(TMP_Text target, string value)
    {
        if (target != null)
            target.text = value;
    }
}
```

The explicit `SetText` checks keep recovery safe before scene validation, while BuildVerifier still rejects missing production references.

- [ ] **Step 6: Run PlayMode tests and confirm GREEN**

Run the Step 2 command. Expected: both player views receive their own counts and public definitions; no hidden-zone regression appears.

- [ ] **Step 7: Commit Task 4**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattleUiContracts.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Battle/UA/UAAuthoritativeZonePanelUI.cs' 'Assets/Script/Battle/UA/UAAuthoritativeZonePanelUI.cs.meta' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m 'feat: present both players public zone panels'
```

---

### Task 5: 相对 AP／Hand Dock 布局与场景绑定

**Files:**
- Create: `Assets/Script/Battle/UA/UABattleRelativeLayout.cs`
- Create: `Assets/Script/Battle/UA/UABattleRelativeLayout.cs.meta`
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs:225-326`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs:520-555`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs:15-95`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:1176-1315`
- Modify: `Assets/Scenes/UA/UA Battle Zone.unity`

**Interfaces:**
- Consumes: Task 1 detail adapter, Task 3 selection adapter, Task 4 two zone panel views, existing Energy／Front／Hand RectTransforms.
- Produces: `UABattleRelativeLayout.ApplyLayout()`, complete scene serialization and strict BuildVerifier bindings.

- [ ] **Step 1: Replace fixed-coordinate tests with geometric RED assertions**

In `UANetworkSceneBuilderTests`, remove assertions for `(-380, -275)` and `Y=-760`. Add:

```csharp
Type layoutType = Type.GetType("UABattleRelativeLayout, Assembly-CSharp");
Component layout = allTransforms.Select(item =>
        item.GetComponent(layoutType)).FirstOrDefault(item => item != null);
Assert.That(layout, Is.Not.Null);
layoutType.GetMethod("ApplyLayout")?.Invoke(layout, null);
Canvas.ForceUpdateCanvases();

RectTransform opponentEnergy = GetSerializedRect(layout, "opponentEnergy");
RectTransform opponentAp = GetSerializedRect(layout, "opponentAp");
RectTransform playerHand = GetSerializedRect(layout, "playerHand");
RectTransform playerFront = GetSerializedRect(layout, "playerFront");
RectTransform playerEnergy = GetSerializedRect(layout, "playerEnergy");
RectTransform battleField = GetSerializedRect(layout, "battleField");
Bounds opponentEnergyBounds = RectTransformUtility
    .CalculateRelativeRectTransformBounds(battleField, opponentEnergy);
Bounds opponentApBounds = RectTransformUtility
    .CalculateRelativeRectTransformBounds(battleField, opponentAp);
Assert.That(opponentApBounds.max.y,
    Is.LessThan(opponentEnergyBounds.min.y));
Assert.That(opponentApBounds.center.x,
    Is.EqualTo(opponentEnergyBounds.center.x).Within(0.5f));

Bounds handBounds = RectTransformUtility
    .CalculateRelativeRectTransformBounds(battleField, playerHand);
float playerRowsBottom = Mathf.Min(
    RectTransformUtility.CalculateRelativeRectTransformBounds(
        battleField, playerFront).min.y,
    RectTransformUtility.CalculateRelativeRectTransformBounds(
        battleField, playerEnergy).min.y);
Assert.That(handBounds.max.y, Is.LessThan(playerRowsBottom));
Assert.That(handBounds.min.y,
    Is.GreaterThanOrEqualTo(battleField.rect.yMin));
```

Add the test helper beside the existing reflection helpers:

```csharp
private static RectTransform GetSerializedRect(Component component,
    string propertyName)
{
    var state = new SerializedObject(component);
    return state.FindProperty(propertyName).objectReferenceValue
        as RectTransform;
}
```

Add assertions for exactly two `UAAuthoritativeZonePanelUI` components, panel keys `Player` and `Opponent`, all count/button/modal references, and mirrored Deck／Graveyard／Remove RectTransform centers.

- [ ] **Step 2: Run EditMode tests and confirm RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: relative layout and zone panel scene components are missing; old fixed-coordinate assertions have been removed.

- [ ] **Step 3: Implement the relative layout component**

Create:

```csharp
using UnityEngine;

[ExecuteAlways]
public sealed class UABattleRelativeLayout : MonoBehaviour
{
    [SerializeField] private RectTransform battleField;
    [SerializeField] private RectTransform opponentEnergy;
    [SerializeField] private RectTransform opponentAp;
    [SerializeField] private RectTransform playerFront;
    [SerializeField] private RectTransform playerEnergy;
    [SerializeField] private RectTransform playerHand;
    [SerializeField] private float opponentApGap = 8f;
    [SerializeField] private float handBottomMargin = 12f;
    [SerializeField] private float handRowGap = 8f;
    private bool applyingLayout;

    private void OnEnable() => ApplyLayout();
    private void OnRectTransformDimensionsChange() => ApplyLayout();

    public void ApplyLayout()
    {
        if (applyingLayout)
            return;
        if (battleField == null || opponentEnergy == null ||
            opponentAp == null || playerFront == null ||
            playerEnergy == null || playerHand == null)
            return;

        applyingLayout = true;
        try
        {
            ApplyLayoutCore();
        }
        finally
        {
            applyingLayout = false;
        }
    }

    private void ApplyLayoutCore()
    {
        Bounds opponent = RectTransformUtility
            .CalculateRelativeRectTransformBounds(
                battleField, opponentEnergy);
        opponentAp.anchorMin = opponentAp.anchorMax =
            new Vector2(0.5f, 0.5f);
        opponentAp.pivot = new Vector2(0.5f, 1f);
        opponentAp.anchoredPosition = new Vector2(
            opponent.center.x, opponent.min.y - opponentApGap);

        Bounds front = RectTransformUtility
            .CalculateRelativeRectTransformBounds(battleField, playerFront);
        Bounds energy = RectTransformUtility
            .CalculateRelativeRectTransformBounds(battleField, playerEnergy);
        float rowsBottom = Mathf.Min(front.min.y, energy.min.y);
        float availableHeight = Mathf.Max(80f,
            rowsBottom - handRowGap - battleField.rect.yMin -
            handBottomMargin);
        playerHand.anchorMin = playerHand.anchorMax =
            new Vector2(0.5f, 0.5f);
        playerHand.pivot = new Vector2(0.5f, 0f);
        playerHand.sizeDelta = new Vector2(playerHand.sizeDelta.x,
            Mathf.Min(160f, availableHeight));
        float centerX = (front.center.x + energy.center.x) * 0.5f;
        playerHand.anchoredPosition = new Vector2(centerX,
            battleField.rect.yMin + handBottomMargin);
    }
}
```

SceneBuilder must make `opponentAp.parent == battleField` and
`playerHand.parent == battleField` before wiring the component. Both computed
`anchoredPosition` values are therefore always expressed in `battleField`
local space; the geometric tests, not screenshot constants, are authoritative.

- [ ] **Step 4: Extend SceneBuilder as one idempotent migration**

Rename `EnsureBattlePassBlockButton()` only if backward-compatible menu/test calls are preserved; otherwise keep the method name and add helpers:

```csharp
EnsureAuthoritativeSelectionAdapter(presenter, selectionModal);
EnsureAuthoritativeZonePanels(presenter, selectionModal, tmpFont);
EnsureRelativeBattleLayout(presenter);
```

Required behavior:

```csharp
GameObject runtime = presenter.gameObject;
// Existing runtime object:
UACardDefinitionArtResolverAdapter detailAdapter =
    runtime.GetComponent<UACardDefinitionArtResolverAdapter>();
serialized.FindProperty("cardDetailPresenterProvider")
    .objectReferenceValue = detailAdapter;

// Add once and bind existing main modal:
UAAuthoritativeSelectionViewAdapter selectionAdapter =
    GetOrAdd<UAAuthoritativeSelectionViewAdapter>(runtime.gameObject);
SetSerializedReference(selectionAdapter, "modalUI", selectionModal);
SetSerializedReference(effectPresenter, "cardSelectionViewProvider",
    selectionAdapter);

// Disable legacy local counter reader and bind two authoritative views:
legacyZonePanel.enabled = false;
SetSerializedReference(presenter, "localZonePanelProvider", localZonePanel);
SetSerializedReference(presenter, "opponentZonePanelProvider",
    opponentZonePanel);
```

Add the helpers used above to `UANetworkSceneBuilder`:

```csharp
private static T GetOrAdd<T>(GameObject target) where T : Component
{
    T component = target.GetComponent<T>();
    return component != null ? component : target.AddComponent<T>();
}

private static void SetSerializedReference(UnityEngine.Object target,
    string propertyName, UnityEngine.Object value)
{
    var state = new SerializedObject(target);
    SerializedProperty property = state.FindProperty(propertyName);
    if (property == null)
        throw new InvalidOperationException(
            $"{target.GetType().Name}.{propertyName} is missing.");
    property.objectReferenceValue = value;
    state.ApplyModifiedPropertiesWithoutUndo();
}

private static RectTransform FindOrCreateRect(Transform parent, string name)
{
    Transform existing = parent.Find(name);
    if (existing != null)
        return existing as RectTransform ??
            throw new InvalidOperationException(name + " is not UI.");
    var created = new GameObject(name, typeof(RectTransform));
    created.transform.SetParent(parent, false);
    return created.GetComponent<RectTransform>();
}
```

Create or reuse the opponent Deck tile, add Image/Button/TMP children to opponent Graveyard and Remove roots, and mirror their centers from the local tiles around the battle field’s horizontal midline. Use one helper for all three zones:

```csharp
private static RectTransform MirrorZoneRect(RectTransform local,
    Transform opponentRoot, string name)
{
    RectTransform target = FindOrCreateRect(opponentRoot, name);
    target.anchorMin = local.anchorMin;
    target.anchorMax = local.anchorMax;
    target.pivot = local.pivot;
    target.sizeDelta = local.sizeDelta;
    target.anchoredPosition = new Vector2(
        local.anchoredPosition.x, -local.anchoredPosition.y);
    return target;
}
```

Both local and opponent zone panel roots must be stretch-anchored direct children of `Right_Battle_Field`, whose local horizontal axis is the mirror axis. `FindOrCreateRect` looks up the stable child name before creating a new GameObject, so consecutive migrations do not duplicate controls.

Add `UABattleRelativeLayout` once, serialize all six RectTransform references, call `ApplyLayout()`, then save `UA Battle Zone.unity`.

- [ ] **Step 5: Tighten scene and BuildVerifier requirements**

Add Provider fields to the serialized-field allowlist in `UANetworkBuildVerifier`:

```csharp
"cardDetailPresenterProvider", "localZonePanelProvider",
"opponentZonePanelProvider"
```

Add `cardSelectionViewProvider` to the EffectPresenter reference list. Extend
`ValidateRequiredComponentCounts` in `ValidateBattleScene()` with exactly one
`UABattleRelativeLayout`, one `UAAuthoritativeSelectionViewAdapter`, and two
`UAAuthoritativeZonePanelUI` components. The existing
`MissingSerializedReferenceFailsClosed` verifier contract already covers every
entry passed through `ValidateSerializedReferences`, so no new verifier-test
name is introduced.

- [ ] **Step 6: Execute the scene migration**

Run:

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton'
```

Expected: exit code 0; `UA Battle Zone.unity` is updated; no Player Build or ZIP is produced.

- [ ] **Step 7: Run EditMode and scene PlayMode tests and confirm GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: all tests pass; scene test finds both authoritative panels, relative layout, selection adapter, detail adapter, and no missing scripts.

- [ ] **Step 8: Commit Task 5**

```powershell
git add -- 'Assets/Script/Battle/UA/UABattleRelativeLayout.cs' 'Assets/Script/Battle/UA/UABattleRelativeLayout.cs.meta' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Scenes/UA/UA Battle Zone.unity'
git commit -m 'fix: align authoritative battle zones and status layout'
```

---

### Task 6: EVA-1-084C 实体链路回归与最终验证

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Verify only: all files committed by Tasks 1-5

**Interfaces:**
- Consumes: completed Hover, SelectionPanel, zone panel and layout implementations.
- Produces: fresh automated evidence and a clean, reviewable feature diff; no Player Build and no ZIP.

- [ ] **Step 1: Add the end-to-end presenter acceptance test before any final fix**

First extend the existing `Snapshot` helper with
`EffectSessionSnapshot effectSession = null`, and pass it into the
`PlayerSnapshot` constructor in place of the second current `null` after
`pendingAttack`.

Then add this owner-view acceptance test:

```csharp
[Test]
public void Eva084PostDrawHandSelectsOneImageCandidateThenUpdatesGraveyard()
{
    PresenterFixture fixture = CreatePresenterFixture();
    UAInputCommandAdapter adapter = fixture.Presenter.gameObject
        .AddComponent<UAInputCommandAdapter>();
    UAEffectSessionPresenter effect = fixture.Presenter.gameObject
        .AddComponent<UAEffectSessionPresenter>();
    var selectionView = new RecordingEffectCardView();
    var localZonePanel = new RecordingZonePanel();
    var commands = new List<MatchCommand>();
    adapter.Configure(commands.Add, 0);
    SetField(fixture.Presenter, "inputAdapter", adapter);
    SetField(fixture.Presenter, "effectSessionPresenter", effect);
    SetField(fixture.Presenter, "localZonePanel", localZonePanel);
    SetField(effect, "inputAdapter", adapter);
    SetField(effect, "cardSelectionView", selectionView);

    CardSnapshot[] postDrawHand = Enumerable.Range(0, 7)
        .Select(index => Card("hand-" + index, "DEF/HAND-" + index,
            null, 0, CardZone.Hand, index)).ToArray();
    EffectSessionCandidateSnapshot[] candidates = postDrawHand
        .Select(card => new EffectSessionCandidateSnapshot(
            "token:" + card.InstanceId, card.DefinitionId,
            card.DefinitionId)).ToArray();
    EffectSessionSnapshot session = CreateCardSession(
        "eva.084.on-play.discard", EffectSessionKind.Generic, candidates);

    fixture.Presenter.ApplySnapshot(Snapshot(1,
        Player(0, hand: Zone(postDrawHand)), Player(1),
        effectSession: session));

    Assert.That(selectionView.Request.Candidates, Has.Count.EqualTo(7));
    Assert.That(selectionView.Request.Candidates.All(candidate =>
        !string.IsNullOrWhiteSpace(candidate.DefinitionId)), Is.True);
    UAEffectCardCandidate discarded =
        selectionView.Request.Candidates[3];
    selectionView.Confirm(new[] { discarded.Token });
    Assert.That(commands.OfType<ChooseCardsCommand>(), Has.Count.EqualTo(1));

    CardSnapshot discardedCard = postDrawHand[3];
    CardSnapshot[] remaining = postDrawHand
        .Where(card => card.InstanceId != discardedCard.InstanceId).ToArray();
    fixture.Presenter.ApplySnapshot(Snapshot(2,
        Player(0, hand: Zone(remaining), outside: Zone(Card(
            discardedCard.InstanceId, discardedCard.DefinitionId, null, 0,
            CardZone.Outside, 0))), Player(1)));

    Assert.That(selectionView.CloseCount, Is.EqualTo(1));
    Assert.That(localZonePanel.Last.GraveyardDefinitionIds,
        Does.Contain(discardedCard.DefinitionId));
}
```

The EVA-1-084C discard step has `EffectChoiceKind.Cards`, so the exact emitted type must be `ChooseCardsCommand`.

Add one real-scene integration test beside the existing Battle scene test:

```csharp
[UnityTest]
public IEnumerator AuthoritativeSelectionCandidateHoverUpdatesMainDetailPanel()
{
    AsyncOperation load = SceneManager.LoadSceneAsync("UA Battle Zone");
    while (!load.isDone)
        yield return null;

    Type modalType = Type.GetType("UACardSelectionModalUI, Assembly-CSharp");
    Type optionType = Type.GetType("UACardSelectionOptionUI, Assembly-CSharp");
    Type detailType = Type.GetType("UABattleDetailPanel, Assembly-CSharp");
    Component modal = SceneManager.GetActiveScene().GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren(modalType, true))
        .Single();
    var request = new UAEffectCardSelectionRequest("hover-session",
        "Choose", 1, 1, false, false, new[]
        {
            new UAEffectCardCandidate("hover-token",
                "UA44BT/EVA-1-084C", "EVA-1-084C")
        });
    modalType.GetMethod("OpenAuthoritative").Invoke(modal, new object[]
    {
        request, new Action<IReadOnlyList<string>>(_ => { }),
        new Action(() => { })
    });

    Component option = modal.GetComponentsInChildren(optionType, true).Single();
    ExecuteEvents.Execute(option.gameObject, new PointerEventData(
        EventSystem.current), ExecuteEvents.pointerEnterHandler);
    Component detail = SceneManager.GetActiveScene().GetRootGameObjects()
        .SelectMany(root => root.GetComponentsInChildren(detailType, true))
        .Single();
    Image bigImage = detailType.GetField("bigCardImage").GetValue(detail)
        as Image;
    TMP_Text effectText = detailType.GetField("effectText").GetValue(detail)
        as TMP_Text;

    Assert.That(bigImage.sprite, Is.Not.Null);
    Assert.That(effectText.text, Is.Not.Empty.And.Not.EqualTo("New Text"));
    modalType.GetMethod("CloseAuthoritative").Invoke(modal, null);
}
```

- [ ] **Step 2: Run the acceptance test and confirm composition**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: PASS. The preceding tasks already implemented each seam under RED/GREEN tests; this test verifies that the seams compose for the exact EVA-1-084C flow.

- [ ] **Step 3: Run full automated verification**

Run in this order:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkBuildVerifier.Verify'
git diff --check
git status --short
```

Expected:

- EditMode: zero failures.
- PlayMode `FYP.UA.Networking.Tests`: zero failures.
- Verifier log contains `UA_NETWORK_BUILD_VERIFY_OK`.
- `git diff --check` has no output.
- `git status --short` still shows the user’s pre-existing unrelated modifications, but no uncommitted feature files.

- [ ] **Step 4: Review the complete feature diff**

```powershell
$implementationBase = git log -1 --format=%H -- 'docs/superpowers/plans/2026-08-20-ua-eva-authoritative-battle-ui-implementation.md'
git diff --stat "$implementationBase..HEAD"
git diff --name-status "$implementationBase..HEAD"
```

Expected: only the files declared in this plan appear. Confirm no `Build/`, executable, archive, font, render-pipeline setting, ProjectSettings, test XML, `.vscode`, or `.slnx` path was committed.

- [ ] **Step 5: Commit the acceptance test if it changed**

```powershell
git add -- 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m 'test: cover authoritative EVA 084 battle UI flow'
```

- [ ] **Step 6: Hand off manual build and LAN validation**

Report the final commit, automated test counts and the remaining checklist items. Instruct the user to perform Player Build and ZIP themselves, then validate at 1920×1080:

1. 对手 AP 位于对手 Energy 正下方且未裁切。
2. 玩家手牌完整可读、Hover 向上放大且不覆盖 Front／Energy。
3. 打出 `UA44BT/EVA-1-084C` 后，抽牌后的全部手牌以卡图显示；Hover 更新 BigImage；只能提交一张。
4. 双方 Deck 数量正确。
5. 双方 Graveyard／Remove 上下对称，`List` 可打开且 Hover 更新 BigImage。
6. 对手隐藏手牌和未公开 Life 不显示详情。

Do not run a Player Build or create a ZIP in this step.
