# UNION ARENA Draw Phase Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make `Start` a one-time opening/mulligan phase, begin every playable turn in an explicit authoritative `Draw` phase, automatically ask the active player about the AP draw, and confirm every manual phase advance.

**Architecture:** The MatchCore phase engine owns all automatic turn-start work and publishes `Draw` plus an `ExtraDraw` pending decision; the presentation layer reacts only to authoritative snapshots. A focused `UAYesNoConfirmationDialog` component supplies the only new UI and is reused by the AP-draw prompt and the phase-advance guard.

**Tech Stack:** Unity 6000.3.9f1, C#, NUnit, Unity Test Framework, Netcode snapshot DTOs, TextMesh Pro, Unity UI.

## Global Constraints

- Work only in the existing `codex/remote-card-art` worktree.
- `Start` permits the ordered opening mulligan exactly once; no later turn may return to `Start` or reopen Mulligan.
- Player 0 first turn skips the normal draw but still receives the AP-draw prompt.
- A Draw decision always ends in `Move`: yes pays 1 AP and draws 1; no changes no resources.
- End-of-turn hand-limit resolution must finish before the opponent's automatic turn-start processing.
- Do not modify card layout, drag/drop, combat UI, zone UI, scene art, or unrelated rules.
- Do not add packages or network SDKs.
- Preserve current wire values for `Start`, `Move`, `Main`, `Attack`, and `End`; append `Draw = 5`.
- Follow red-green-refactor for every production change.

---

## File Map

- `Assets/Script/Network/Domain/Model/MatchState.cs`: phase enum and stable wire values.
- `Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs`: start Player 0's turn after the second Mulligan.
- `Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs`: automatic turn-start work and End-to-Draw transition.
- `Assets/Tests/EditMode/MatchSetupTests.cs` and `PhaseProgressionTests.cs`: authoritative lifecycle tests.
- `Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs`: new reusable runtime modal.
- `Assets/Script/Network/Presentation/UABattlePresenter.cs`: snapshot-driven AP-draw prompt.
- `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs`: explicit ExtraDraw intent.
- `Assets/Script/Battle/UA/UAPhaseSectionUI.cs`: guarded phase advance.
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`: UI and adapter tests.
- `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`: Draw wire round-trip.
- `Assets/Tests/PlayMode/UALanFullMatchAcceptanceTests.cs` and `UAInMemoryMatchHost.cs`: end-to-end sequence updates.

---

### Task 1: Make Start One-Time and Introduce Authoritative Draw

**Files:**
- Modify: `Assets/Script/Network/Domain/Model/MatchState.cs:55-62`
- Modify: `Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs:48-91`
- Modify: `Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs:11-280`
- Test: `Assets/Tests/EditMode/MatchSetupTests.cs:10-53`
- Test: `Assets/Tests/EditMode/PhaseProgressionTests.cs:10-190`

**Interfaces:**
- Consumes: `MatchSetupEngine.DecideMulligan(MatchState, PlayerId, bool)` and `PendingDecisionState`.
- Produces: `UAPhase.Draw = 5` and `internal static void UAPhaseEngine.BeginTurn(MatchState state)`.

- [x] **Step 1: Write failing one-time-Start tests**

Change the final assertions in `SetupDealsLifeOnlyAfterOrderedMulligans`:

```csharp
Assert.That(state.PendingDecision, Is.Not.Null);
Assert.That(state.PendingDecision.Kind, Is.EqualTo(DecisionKind.ExtraDraw));
Assert.That(state.PendingDecision.Player, Is.EqualTo(new PlayerId(0)));
Assert.That(state.Player(0).Life, Has.Count.EqualTo(7));
Assert.That(state.Player(1).Life, Has.Count.EqualTo(7));
Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(0)));
Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
Assert.That(state.Player(0).MaximumActionPoints, Is.EqualTo(1));
Assert.That(state.Player(0).AvailableActionPoints, Is.EqualTo(1));
Assert.That(state.Player(0).Hand, Has.Count.EqualTo(7),
    "Player 0 skips the normal draw on the first turn.");
```

Replace the old enum-count and first-Start-advance tests in `PhaseProgressionTests.cs`:

```csharp
[Test]
public void AuthoritativePhasesPreserveWireValuesAndAddDraw()
{
    Assert.That((int)UAPhase.Start, Is.EqualTo(0));
    Assert.That((int)UAPhase.Move, Is.EqualTo(1));
    Assert.That((int)UAPhase.Main, Is.EqualTo(2));
    Assert.That((int)UAPhase.Attack, Is.EqualTo(3));
    Assert.That((int)UAPhase.End, Is.EqualTo(4));
    Assert.That((int)UAPhase.Draw, Is.EqualTo(5));
}

[Test]
public void StartedMatchIsAlreadyInPlayerZeroDrawWithExtraDrawChoice()
{
    MatchState state = EvaRedFixture.CreateStartedMatch();

    Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(0)));
    Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
    Assert.That(state.PendingDecision.Kind, Is.EqualTo(DecisionKind.ExtraDraw));
    Assert.That(state.PendingDecision.Player, Is.EqualTo(new PlayerId(0)));
    Assert.That(state.Player(0).Hand, Has.Count.EqualTo(7));
    Assert.That(state.Player(0).AvailableActionPoints, Is.EqualTo(1));
}
```

- [x] **Step 2: Run EditMode and verify RED**

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests
```

Expected: compilation/test failure because `UAPhase.Draw` is absent and completed setup remains in `Start`.

- [x] **Step 3: Add Draw without renumbering existing phases**

```csharp
public enum UAPhase
{
    Start = 0,
    Move = 1,
    Main = 2,
    Attack = 3,
    End = 4,
    Draw = 5
}
```

- [x] **Step 4: Convert RunStartPhase into automatic BeginTurn**

In `UAPhaseEngine.Advance`, replace manual Start handling with:

```csharp
case UAPhase.Start:
case UAPhase.Draw:
    return PhaseAdvanceResult.Reject(RejectReason.InvalidState);
```

Rename `RunStartPhase` to `BeginTurn`, make it `internal static`, and use:

```csharp
internal static void BeginTurn(MatchState state)
{
    PlayerId activePlayer = state.ActivePlayer;
    PlayerMatchState player = state.Player(activePlayer);
    state.TimedEffects.RemoveAll(effect =>
        effect.Owner == activePlayer &&
        effect.Expiry == EffectExpiry.NextTurnStart);
    RemoveCardModifiers(player, EffectExpiry.NextTurnStart);
    ActivateCharactersAndFields(player);
    player.MaximumActionPoints = MatchSetupEngine.RequiredAp(
        activePlayer, player.TurnsStarted);
    player.AvailableActionPoints = player.MaximumActionPoints;
    state.Phase = UAPhase.Draw;

    bool isFirstPlayerFirstTurn =
        activePlayer.Value == 0 && player.TurnsStarted == 1;
    if (!isFirstPlayerFirstTurn && !MatchSetupEngine.DrawTop(player))
    {
        UAAttackEngine.SetWinner(state, state.OpponentOf(activePlayer));
        return;
    }

    if (player.AvailableActionPoints >= 1 && player.Deck.Count > 0)
    {
        state.PendingDecision = new PendingDecisionState(
            DecisionKind.ExtraDraw, activePlayer);
        return;
    }

    state.Phase = UAPhase.Move;
}
```

Add this guard after the null check in `DecideExtraDraw`:

```csharp
if (state.Phase != UAPhase.Draw)
    return PhaseAdvanceResult.Reject(RejectReason.InvalidState);
```

Keep its accepted tail unchanged:

```csharp
state.PendingDecision = null;
state.Phase = UAPhase.Move;
return PhaseAdvanceResult.Accept();
```

- [x] **Step 5: Begin the first turn only after Player 1 Mulligan**

At the end of Player 1's success path in `MatchSetupEngine.DecideMulligan`, after dealing both life zones:

```csharp
UAPhaseEngine.BeginTurn(state);
return SetupResult.Accept();
```

Do not call `BeginTurn` after Player 0 decides; Player 1 must still receive the only remaining Mulligan decision.

- [x] **Step 6: Make End enter opponent Draw automatically**

At the end of `FinishEndPhase`, keep the active-player and turn-counter changes, delete `state.Phase = UAPhase.Start`, and finish with:

```csharp
state.AttackStep = AttackStep.None;
BeginTurn(state);
```

- [x] **Step 7: Update progression and hand-limit tests**

Remove initial `Advance` calls that previously opened ExtraDraw. In the two-player test, assert this exact transition after Player 0 advances End:

```csharp
Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(1)));
Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
Assert.That(state.Player(1).Hand,
    Has.Count.EqualTo(secondHandBeforeTurn + 1));
Assert.That(state.Player(1).MaximumActionPoints, Is.EqualTo(2));
Assert.That(state.Player(1).AvailableActionPoints, Is.EqualTo(2));
Assert.That(state.PendingDecision.Kind, Is.EqualTo(DecisionKind.ExtraDraw));
Assert.That(state.PendingDecision.Player, Is.EqualTo(new PlayerId(1)));
```

After `ResolveHandLimit`, assert Player 1 `Draw` plus its ExtraDraw decision. Rewrite the NextTurnStart expiry setup exactly as follows so the effects exist before automatic `BeginTurn`:

```csharp
MatchState state = EvaRedFixture.CreateUnstartedMatch();
MatchSetupEngine.DecideMulligan(state, new PlayerId(0), false);
state.TimedEffects.Add(new TimedEffectState(
    "active-next-start", new PlayerId(0), EffectExpiry.NextTurnStart));
state.TimedEffects.Add(new TimedEffectState(
    "opponent-next-start", new PlayerId(1), EffectExpiry.NextTurnStart));
state.TimedEffects.Add(new TimedEffectState(
    "active-end", new PlayerId(0), EffectExpiry.EndOfTurn));

MatchSetupEngine.DecideMulligan(state, new PlayerId(1), false);

Assert.That(state.TimedEffects.Select(effect => effect.Id),
    Is.EquivalentTo(new[] { "opponent-next-start", "active-end" }));
```

Add this test for the no-legal-AP-draw automatic path:

```csharp
[Test]
public void NormalDrawOfLastCardSkipsExtraDrawAndEntersMove()
{
    MatchState state = EvaRedFixture.CreateStartedMatch();
    UAPhaseEngine.DecideExtraDraw(state, new PlayerId(0), false);
    UAPhaseEngine.Advance(state, new PlayerId(0));
    UAPhaseEngine.Advance(state, new PlayerId(0));
    UAPhaseEngine.Advance(state, new PlayerId(0));
    PlayerMatchState second = state.Player(1);
    while (second.Deck.Count > 1)
    {
        CardState card = second.Deck[second.Deck.Count - 1];
        second.Deck.RemoveAt(second.Deck.Count - 1);
        card.Zone = CardZone.Removed;
        second.Removed.Add(card);
    }
    int handBefore = second.Hand.Count;

    UAPhaseEngine.Advance(state, new PlayerId(0));

    Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(1)));
    Assert.That(second.Hand, Has.Count.EqualTo(handBefore + 1));
    Assert.That(second.Deck, Is.Empty);
    Assert.That(state.PendingDecision, Is.Null);
    Assert.That(state.Phase, Is.EqualTo(UAPhase.Move));
}
```

- [x] **Step 8: Run EditMode and verify GREEN**

Run the Step 2 command. Expected: `FYP.UA.MatchCore.Tests` passes with zero failures.

- [x] **Step 9: Commit**

```powershell
git add -- Assets/Script/Network/Domain/Model/MatchState.cs Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs Assets/Tests/EditMode/MatchSetupTests.cs Assets/Tests/EditMode/PhaseProgressionTests.cs
git commit -m "feat: make draw the playable turn start"
```

---

### Task 2: Add a Reusable Yes/No Dialog

**Files:**
- Create: `Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs`
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Produces: `Create(Transform host, string objectName)`, `Show(string title, string description, string yesCaption, string noCaption, Action onYes, Action onNo)`, and `Hide()`.

- [x] **Step 1: Write the failing dialog test**

```csharp
[Test]
public void YesNoDialogInvokesOnlyTheChosenCallbackAndCloses()
{
    GameObject host = Track(new GameObject("dialog-host",
        typeof(RectTransform)));
    UAYesNoConfirmationDialog dialog =
        UAYesNoConfirmationDialog.Create(host.transform, "Confirmation");
    int yesCount = 0;
    int noCount = 0;

    dialog.Show("阶段确认", "是否前往下一个阶段？", "是", "否",
        () => yesCount++, () => noCount++);
    GetField<Button>(dialog, "yesButton").onClick.Invoke();

    Assert.That(yesCount, Is.EqualTo(1));
    Assert.That(noCount, Is.Zero);
    Assert.That(dialog.gameObject.activeSelf, Is.False);

    dialog.Show("阶段确认", "是否前往下一个阶段？", "是", "否",
        () => yesCount++, () => noCount++);
    GetField<Button>(dialog, "noButton").onClick.Invoke();

    Assert.That(yesCount, Is.EqualTo(1));
    Assert.That(noCount, Is.EqualTo(1));
    Assert.That(dialog.gameObject.activeSelf, Is.False);
}
```

- [x] **Step 2: Run PlayMode and verify RED**

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
```

Expected: compilation failure because `UAYesNoConfirmationDialog` does not exist.

- [x] **Step 3: Implement the dialog lifecycle**

Create `UAYesNoConfirmationDialog.cs` with:

```csharp
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UAYesNoConfirmationDialog : MonoBehaviour
{
    private TMP_Text titleText;
    private TMP_Text descriptionText;
    private Button yesButton;
    private Button noButton;
    private TMP_Text yesButtonText;
    private TMP_Text noButtonText;
    private Action onYes;
    private Action onNo;

    public static UAYesNoConfirmationDialog Create(
        Transform host, string objectName)
    {
        if (host == null)
            throw new ArgumentNullException(nameof(host));
        GameObject root = new GameObject(objectName,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(UAYesNoConfirmationDialog));
        RectTransform rect = (RectTransform)root.transform;
        rect.SetParent(host, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);
        UAYesNoConfirmationDialog dialog =
            root.GetComponent<UAYesNoConfirmationDialog>();
        dialog.BuildVisuals();
        root.SetActive(false);
        return dialog;
    }

    public void Show(string title, string description,
        string yesCaption, string noCaption, Action yes, Action no)
    {
        titleText.text = title ?? string.Empty;
        descriptionText.text = description ?? string.Empty;
        yesButtonText.text = yesCaption ?? string.Empty;
        noButtonText.text = noCaption ?? string.Empty;
        onYes = yes;
        onNo = no;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    public void Hide()
    {
        onYes = null;
        onNo = null;
        gameObject.SetActive(false);
    }

    private void Resolve(bool accepted)
    {
        Action callback = accepted ? onYes : onNo;
        Hide();
        callback?.Invoke();
    }
}
```

Add these complete private construction methods; they preserve the existing Mulligan palette without refactoring that UI:

```csharp
private void BuildVisuals()
{
    GameObject panel = new GameObject("Panel", typeof(RectTransform),
        typeof(CanvasRenderer), typeof(Image));
    RectTransform panelRect = (RectTransform)panel.transform;
    panelRect.SetParent(transform, false);
    panelRect.anchorMin = new Vector2(0.5f, 0.5f);
    panelRect.anchorMax = new Vector2(0.5f, 0.5f);
    panelRect.pivot = new Vector2(0.5f, 0.5f);
    panelRect.anchoredPosition = Vector2.zero;
    panelRect.sizeDelta = new Vector2(700f, 360f);
    panel.GetComponent<Image>().color =
        new Color(0.10f, 0.12f, 0.18f, 1f);

    titleText = CreateLabel(panel.transform, "Title",
        new Vector2(0f, -28f), new Vector2(-32f, 58f), 40f);
    descriptionText = CreateLabel(panel.transform, "Description",
        new Vector2(0f, -110f), new Vector2(-64f, 100f), 28f);
    yesButton = CreateButton(panel.transform, "Yes Button",
        new Color(0.24f, 0.50f, 0.30f, 1f),
        new Vector2(-178f, -250f), out yesButtonText);
    noButton = CreateButton(panel.transform, "No Button",
        new Color(0.24f, 0.28f, 0.38f, 1f),
        new Vector2(178f, -250f), out noButtonText);
    yesButton.onClick.AddListener(() => Resolve(true));
    noButton.onClick.AddListener(() => Resolve(false));
}

private static TMP_Text CreateLabel(Transform parent, string name,
    Vector2 position, Vector2 size, float fontSize)
{
    GameObject item = new GameObject(name, typeof(RectTransform),
        typeof(CanvasRenderer), typeof(TextMeshProUGUI));
    RectTransform rect = (RectTransform)item.transform;
    rect.SetParent(parent, false);
    rect.anchorMin = new Vector2(0f, 1f);
    rect.anchorMax = new Vector2(1f, 1f);
    rect.pivot = new Vector2(0.5f, 1f);
    rect.anchoredPosition = position;
    rect.sizeDelta = size;
    TextMeshProUGUI label = item.GetComponent<TextMeshProUGUI>();
    label.alignment = TextAlignmentOptions.Center;
    label.color = Color.white;
    label.fontSize = fontSize;
    label.raycastTarget = false;
    return label;
}

private static Button CreateButton(Transform parent, string name,
    Color color, Vector2 position, out TMP_Text caption)
{
    GameObject item = new GameObject(name, typeof(RectTransform),
        typeof(CanvasRenderer), typeof(Image), typeof(Button));
    RectTransform rect = (RectTransform)item.transform;
    rect.SetParent(parent, false);
    rect.anchorMin = new Vector2(0.5f, 1f);
    rect.anchorMax = new Vector2(0.5f, 1f);
    rect.pivot = new Vector2(0.5f, 1f);
    rect.anchoredPosition = position;
    rect.sizeDelta = new Vector2(320f, 64f);
    item.GetComponent<Image>().color = color;
    caption = CreateLabel(item.transform, "Label", Vector2.zero,
        Vector2.zero, 30f);
    RectTransform labelRect = (RectTransform)caption.transform;
    labelRect.anchorMin = Vector2.zero;
    labelRect.anchorMax = Vector2.one;
    labelRect.pivot = new Vector2(0.5f, 0.5f);
    labelRect.offsetMin = Vector2.zero;
    labelRect.offsetMax = Vector2.zero;
    return item.GetComponent<Button>();
}
```

- [x] **Step 4: Run PlayMode and verify GREEN**

Run the Step 2 command. Expected: dialog test and existing networking tests pass.

- [x] **Step 5: Commit**

```powershell
git add -- Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs.meta Assets/Tests/PlayMode/UABattlePresenterTests.cs
git commit -m "feat: add yes no confirmation dialog"
```

Unity must generate the `.meta` during test import; do not hand-author a GUID.

---

### Task 3: Replace the AP Draw Button with the Automatic Prompt

**Files:**
- Modify: `Assets/Script/Network/Presentation/UAInputCommandAdapter.cs:95-140`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs:46-110,138-198,582-613`
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:540-589,918-986`

**Interfaces:**
- Consumes: `UAYesNoConfirmationDialog` and `PlayerSnapshot.PendingDecision`.
- Produces: `public void UAInputCommandAdapter.RequestExtraDraw(bool draw)`.

- [x] **Step 1: Write failing prompt tests**

Replace `ApDrawCardButtonEmitsOnlyDuringLocalExtraDrawWindow` with a test that applies a local `UAPhase.Draw` snapshot and asserts the legacy button is inactive and `extraDrawDialog` is visible:

```csharp
fixture.Presenter.ApplySnapshot(Snapshot(1,
    Player(0, 3, 2, new ZoneSnapshot(20,
        Array.Empty<CardSnapshot>())), Player(1), UAPhase.Draw,
    decision: extraDraw));

UAYesNoConfirmationDialog dialog =
    GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
        "extraDrawDialog");
Assert.That(legacyButton.gameObject.activeSelf, Is.False);
Assert.That(dialog.gameObject.activeSelf, Is.True);
GetField<Button>(dialog, "yesButton").onClick.Invoke();
Assert.That(commands, Has.Count.EqualTo(1));
Assert.That(((DecideExtraDrawCommand)commands[0]).Draw, Is.True);
```

Add three separate tests:

- clicking no emits exactly one `DecideExtraDrawCommand(false)`;
- a Player 1 ExtraDraw decision does not show an actionable dialog to a Player 0 presenter;
- `ApplyRecoverySnapshot` with a local ExtraDraw decision restores the visible prompt.

Replace adapter calls to `RequestDraw` / `RequestAdvancePhaseSkippingExtraDraw` with:

```csharp
adapter.RequestExtraDraw(true);
adapter.RequestExtraDraw(false);
```

Assert the two command payloads contain true and false.

- [x] **Step 2: Run PlayMode and verify RED**

Run Task 2 Step 2. Expected: `RequestExtraDraw(bool)` and `extraDrawDialog` are absent, and the button is not hidden.

- [x] **Step 3: Simplify the adapter API**

Replace the old AP draw methods with:

```csharp
public void RequestExtraDraw(bool draw) =>
    Emit(new DecideExtraDrawCommand(draw));

public void RequestAdvancePhase() => Emit(new AdvancePhaseCommand());
```

Keep only one `RequestAdvancePhase` declaration.

- [x] **Step 4: Drive the prompt from snapshots**

In `UABattlePresenter`, remove `canApDrawCard`, `wiredApDrawCardButton`, listener cleanup, and `HandleApDrawCard`. Keep the serialized button field for scene compatibility and add:

```csharp
private UAYesNoConfirmationDialog extraDrawDialog;
```

Hide `apDrawCardButton.gameObject` in `Awake`. Replace `UpdateApDrawCardButton(snapshot)` with:

```csharp
private void UpdateExtraDrawDialog(PlayerSnapshot snapshot)
{
    if (apDrawCardButton != null)
        apDrawCardButton.gameObject.SetActive(false);

    bool shouldShow = snapshot != null &&
        snapshot.Outcome == MatchOutcome.InProgress &&
        snapshot.Phase == UAPhase.Draw &&
        snapshot.PendingDecision != null &&
        snapshot.PendingDecision.Kind == DecisionKind.ExtraDraw &&
        snapshot.PendingDecision.Player.Value == localPlayerSeat;
    if (!shouldShow)
    {
        extraDrawDialog?.Hide();
        return;
    }

    if (extraDrawDialog == null)
    {
        Canvas canvas = CanvasOf(matchStatusText) ??
            CanvasOf(eventLogText) ??
            GetComponentInParent<Canvas>() ??
            FindFirstObjectByType<Canvas>();
        Transform host = canvas != null ? canvas.transform : transform;
        extraDrawDialog = UAYesNoConfirmationDialog.Create(
            host, "AP Draw Confirmation");
    }

    extraDrawDialog.Show(
        "AP 抽卡",
        "是否要支付 1 AP 额外抽 1 张牌？",
        "是", "否",
        () => inputAdapter?.RequestExtraDraw(true),
        () => inputAdapter?.RequestExtraDraw(false));
}
```

Call it from `ApplySnapshot` and call `extraDrawDialog?.Hide()` in `ResetForNewMatch`.

- [x] **Step 5: Run PlayMode and verify GREEN**

Run Task 2 Step 2. Expected: AP prompt, adapter, and recovery tests pass.

- [x] **Step 6: Commit**

```powershell
git add -- Assets/Script/Network/Presentation/UAInputCommandAdapter.cs Assets/Script/Network/Presentation/UABattlePresenter.cs Assets/Tests/PlayMode/UABattlePresenterTests.cs
git commit -m "feat: prompt for ap draw during draw phase"
```

---

### Task 4: Confirm Every Manual Phase Advance

**Files:**
- Modify: `Assets/Script/Battle/UA/UAPhaseSectionUI.cs:38-68`
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:1729-1795`

**Interfaces:**
- Consumes: `UAYesNoConfirmationDialog` and existing advance methods.
- Produces: no new public API; a no choice emits no command and performs no legacy advance.

- [x] **Step 1: Write failing yes/no phase tests**

Rename the authoritative test to `AuthoritativePhaseButtonSendsOnlyAfterYesConfirmation`. Immediately after invoking `OnNextPhaseClicked`, assert `commands` is empty; then retrieve `phaseConfirmationDialog`, click yes, and expect one `AdvancePhaseCommand`.

Replace the old ExtraDraw-skip test with:

```csharp
[Test]
public void PhaseAdvanceNoClosesDialogWithoutSendingCommand()
{
    // Use the existing reflected manager/adapter/phase-UI setup.
    phaseType.GetMethod("OnNextPhaseClicked",
        BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(phaseUi, null);
    UAYesNoConfirmationDialog dialog =
        GetField<UAYesNoConfirmationDialog>(phaseUi,
            "phaseConfirmationDialog");
    GetField<Button>(dialog, "noButton").onClick.Invoke();

    Assert.That(commands, Is.Empty);
    Assert.That(dialog.gameObject.activeSelf, Is.False);
    Assert.That(ruleType.GetProperty("CurrentPhase")?.GetValue(rule),
        Is.EqualTo(phaseBefore));
}
```

- [x] **Step 2: Run PlayMode and verify RED**

Run Task 2 Step 2. Expected: advance is emitted immediately and the dialog field is absent.

- [x] **Step 3: Guard the unchanged advance body**

Add:

```csharp
private UAYesNoConfirmationDialog phaseConfirmationDialog;
```

Refactor the click handler:

```csharp
private void OnNextPhaseClicked()
{
    if (phaseConfirmationDialog == null)
    {
        Canvas canvas = GetComponentInParent<Canvas>() ??
            FindFirstObjectByType<Canvas>();
        Transform host = canvas != null ? canvas.transform : transform;
        phaseConfirmationDialog = UAYesNoConfirmationDialog.Create(
            host, "Phase Advance Confirmation");
    }

    phaseConfirmationDialog.Show(
        "阶段确认", "是否前往下一个阶段？", "是", "否",
        AdvanceConfirmed, null);
}
```

Use this complete callback, which preserves the existing legacy behavior and changes only the confirmation boundary:

```csharp
private void AdvanceConfirmed()
{
    UABattleManager battleManager =
        FindFirstObjectByType<UABattleManager>();
    if (battleManager != null && battleManager.IsAuthoritativePresentation)
    {
        battleManager.InputCommandAdapter.RequestAdvancePhase();
        return;
    }

    if (UARuleManager.Instance == null)
        return;

    UARuleManager.Instance.NextPhase();
    if (battleManager == null)
        return;
    if (UARuleManager.Instance.CurrentPhase == UAPhase.Draw)
        battleManager.DrawSingleCard();
    if (UARuleManager.Instance.CurrentPhase == UAPhase.End)
        battleManager.RefreshAllFieldCardsAtEndPhase();
}
```

Do not create a server Pending Decision.

- [x] **Step 4: Run PlayMode and verify GREEN**

Run Task 2 Step 2. Expected: yes emits exactly one command; no emits none; existing UI tests pass.

- [x] **Step 5: Commit**

```powershell
git add -- Assets/Script/Battle/UA/UAPhaseSectionUI.cs Assets/Tests/PlayMode/UABattlePresenterTests.cs
git commit -m "feat: confirm manual phase advances"
```

---

### Task 5: Align DTO and Full-Match Drivers

**Files:**
- Modify: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`
- Modify: `Assets/Tests/PlayMode/UALanFullMatchAcceptanceTests.cs:96-160`
- Modify: `Assets/Script/Network/Presentation/UAInMemoryMatchHost.cs:70-112`
- Modify: `Assets/Tests/EditMode/MatchCommandProcessorTests.cs:546-575`
- Modify: `Assets/Tests/EditMode/PlayAndMovementTests.cs:439-458`
- Modify: `Assets/Script/Editor/Tests/UACardCatalogAdapterIntegrationTests.cs:638-652`

**Interfaces:**
- Consumes: automatic `Start -> Draw` and unchanged command DTO types.
- Produces: deterministic drivers that send ExtraDraw immediately after setup and after each End.

- [x] **Step 1: Add a failing Draw DTO assertion**

Round-trip a PlayerSnapshot with `UAPhase.Draw` and an ExtraDraw decision, then assert:

```csharp
Assert.That(roundTripped.Phase, Is.EqualTo(UAPhase.Draw));
Assert.That(roundTripped.PendingDecision.Kind,
    Is.EqualTo(DecisionKind.ExtraDraw));
```

- [x] **Step 2: Run both focused suites and capture RED**

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests
```

Expected: drivers with explicit `p0-start` / `p1-start` commands fail because Draw already has a pending decision.

Task 5 execution note: per user instruction, the broad assembly commands above
were deferred to final verification. Exact affected filters produced LAN RED
0/1; the Draw DTO assertion passed 1/1 on existing generic codec support.
The RED filter was
`FYP.UA.Networking.Tests.UALanFullMatchAcceptanceTests.AllowedInjectedSocketSeamCompletesFaultedLanMatch`;
the DTO filter was
`FYP.UA.Networking.Tests.NetworkDtoRoundTripTests.SnapshotRoundTripPreservesSafePublicAndOpaqueData`.

- [x] **Step 3: Remove obsolete Start advances**

In `UALanFullMatchAcceptanceTests.cs` delete:

```csharp
SubmitHost(new AdvancePhaseCommand(), "p0-start");
SubmitClient(new AdvancePhaseCommand(), "p1-start");
SubmitHost(new AdvancePhaseCommand(), "p0-second-start");
```

Keep the immediately following `DecideExtraDrawCommand(false)` calls. After each End advance assert the opponent is active, phase is Draw, the normal draw occurred, and ExtraDraw belongs to that opponent.

Apply the same sequence correction in `UAInMemoryMatchHost`. Change completed-setup helpers from:

```csharp
UAPhaseEngine.Advance(state, state.ActivePlayer);
UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
```

to:

```csharp
UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
```

Do not alter tests intentionally constructing raw Start state.

- [x] **Step 4: Run focused suites and verify GREEN**

Run the Step 2 commands. Expected: both assemblies pass with zero failures. Update only assertions encoding repeated Start; do not loosen privacy, reconnect, duplicate-command, card-rule, or combat assertions.

Task 5 execution note: GREEN used exact affected filters only: PlayMode 2/2
and relevant EditMode fixtures 43/43. The full MatchCore and Networking
assemblies remain deferred to final verification.
The GREEN PlayMode filter was
`FYP.UA.Networking.Tests.NetworkDtoRoundTripTests.SnapshotRoundTripPreservesSafePublicAndOpaqueData;FYP.UA.Networking.Tests.UALanFullMatchAcceptanceTests.AllowedInjectedSocketSeamCompletesFaultedLanMatch`;
the GREEN EditMode filter was
`FYP.UA.MatchCore.Tests.MatchCommandProcessorTests;FYP.UA.MatchCore.Tests.PlayAndMovementTests;FYP.UA.EditorTests.UACardCatalogAdapterIntegrationTests`.

- [x] **Step 5: Commit**

Stage only changed files from this task:

```powershell
git add -- Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs Assets/Tests/PlayMode/UALanFullMatchAcceptanceTests.cs Assets/Script/Network/Presentation/UAInMemoryMatchHost.cs Assets/Tests/EditMode/MatchCommandProcessorTests.cs Assets/Tests/EditMode/PlayAndMovementTests.cs Assets/Script/Editor/Tests/UACardCatalogAdapterIntegrationTests.cs
git commit -m "test: align match flows with draw phase"
```

---

### Task 6: Final Regression and Scope Audit

**Files:**
- Verify only; no planned production edits.

**Interfaces:**
- Consumes: Tasks 1-5.
- Produces: test and scope evidence for handoff.

- [ ] **Step 1: Run complete Unity suites**

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform PlayMode
```

Expected: both commands report passed tests and zero failures.

- [ ] **Step 2: Prove repeated Start and old AP-button routes are gone**

```powershell
rg -n "state\.Phase = UAPhase\.Start|p0-start|p1-start|second-start|RequestAdvancePhaseSkippingExtraDraw|RequestDraw\(" Assets/Script Assets/Tests
```

Expected: only the `MatchState` constructor assigns `UAPhase.Start`; no obsolete Start-driving command or AP-draw method remains.

- [ ] **Step 3: Audit scope**

```powershell
git status --short
git diff --stat 76a64903..HEAD
git diff --check 76a64903..HEAD
```

Expected: only planned C# tests/code and Unity-generated metadata changed; no scene, prefab, card data, font, image, or unrelated UI asset changed. `git diff --check` emits no errors.

- [ ] **Step 4: Report verified transitions**

The final handoff must include observed test counts and these verified outcomes:

```text
Start/Mulligan -> P0 Draw decision
P0 Draw yes/no -> P0 Move
P0 End confirmation -> P1 normal draw -> P1 Draw decision
P1 End confirmation -> P0 normal draw -> P0 Draw decision
phase confirmation No -> no command and no state change
```
