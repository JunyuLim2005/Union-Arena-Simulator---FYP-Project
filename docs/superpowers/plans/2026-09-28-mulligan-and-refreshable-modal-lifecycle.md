# Mulligan and Refreshable Modal Lifecycle Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Draw replacement mulligan hands before returning rejected cards, and keep every shared modal viewer locally dismissible while authoritative input is blocked or refreshed.

**Architecture:** Keep the two independent fixes in their existing seams. `MatchSetupEngine` owns the mulligan zone ordering; `UACardSelectionModalUI` owns the distinction between server-gated selection actions and the always-local viewer dismissal action. No new abstraction or scene state is added.

**Tech Stack:** Unity 6, C#, NUnit EditMode tests, Unity Test Framework PlayMode tests.

## Global Constraints

- A mulligan draws seven replacements from the remaining deck before returning and shuffling the rejected hand.
- Viewer panels remain open and refresh across snapshots until the user closes them.
- Close or Cancel on a viewer is a local UI action and remains usable even when authoritative selection input is disabled.
- Mandatory effect selections remain non-cancellable.
- Apply the modal behavior to every `UACardSelectionModalUI` viewer key, not a Graveyard-only branch.
- Add no dependency, new panel abstraction, persistence layer, or scene-specific state.

---

## File map

- `Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs`: authoritative mulligan card-zone ordering.
- `Assets/Tests/EditMode/MatchSetupTests.cs`: rules regression for replacement-hand disjointness and rejected-card return.
- `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`: shared viewer dismissal and authoritative-interaction gating.
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`: real modal regression for generic viewer keys and input-block transitions.

### Task 1: Draw the mulligan replacement hand before shuffling rejected cards

**Files:**
- Modify: `Assets/Tests/EditMode/MatchSetupTests.cs:104-129`
- Modify: `Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs:153-166`

**Interfaces:**
- Consumes: `MatchSetupEngine.DecideMulligan(MatchState state, PlayerId player, bool redraw) -> SetupResult`
- Produces: unchanged public API; `ReturnHandAndRedraw` changes only its internal zone-operation order.

- [ ] **Step 1: Write the failing mulligan-order regression test**

Add this test after `RedrawReturnsTheWholeHandAndKeepsStableInstanceIds`:

```csharp
[Test]
public void RedrawDrawsReplacementBeforeReturningRejectedHand()
{
    MatchState state = EvaRedFixture.CreateUnstartedMatch(seed: 4401);
    string[] rejected = state.Player(0).Hand
        .Select(card => card.InstanceId)
        .ToArray();

    Assert.That(MatchSetupEngine.DecideMulligan(
        state, new PlayerId(0), true).Accepted, Is.True);

    string[] replacement = state.Player(0).Hand
        .Select(card => card.InstanceId)
        .ToArray();
    Assert.That(replacement.Intersect(rejected), Is.Empty,
        "Rejected cards cannot be drawn back into the replacement hand.");
    Assert.That(state.Player(0).Deck.Select(card => card.InstanceId),
        Is.SupersetOf(rejected),
        "Every rejected card returns to the deck after replacements are drawn.");
}
```

- [ ] **Step 2: Run the focused test and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: exit non-zero; the replacement hand intersects `rejected` under the current return-shuffle-draw implementation.

- [ ] **Step 3: Implement draw-return-shuffle ordering**

Replace `ReturnHandAndRedraw` with:

```csharp
private static void ReturnHandAndRedraw(
    MatchState state,
    PlayerMatchState player)
{
    var rejected = new List<CardState>(player.Hand);
    player.Hand.Clear();

    DealTop(player, player.Hand, OpeningHandSize, CardZone.Hand);

    foreach (CardState card in rejected)
    {
        card.Zone = CardZone.Deck;
        card.Slot = -1;
        player.Deck.Add(card);
    }

    Shuffle(state, player.Deck);
}
```

- [ ] **Step 4: Run focused and assembly tests and verify GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: the command exits `0`; all MatchSetup tests and the complete MatchCore assembly pass.

- [ ] **Step 5: Commit the mulligan fix**

```powershell
git add -- 'Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs' 'Assets/Tests/EditMode/MatchSetupTests.cs'
git commit -m "fix: draw mulligan replacements before shuffle"
```

### Task 2: Keep shared modal viewers dismissible during input gating

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:4069-4170`
- Modify: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs:416-439`

**Interfaces:**
- Consumes: `UACardSelectionModalUI.OpenDefinitionSelectionViewer(string viewerKey, string title, IReadOnlyList<UAPublicZoneCardView> items, Action<string> onConfirm)` and `SetAuthoritativeInteractionEnabled(bool enabled)`.
- Produces: unchanged public API; a non-null `CurrentViewerKey` makes the viewer's Cancel button independent of authoritative command gating.

- [ ] **Step 1: Write the failing shared-viewer regression test**

Add the following parameterized test near `AuthoritativeSelectionReplacesViewerAndWaitsForServerClose`. The arbitrary keys prove the contract is shared rather than Graveyard-specific:

```csharp
[TestCase("Player:graveyard")]
[TestCase("Player:removed")]
[TestCase("field:under-cards")]
public void SharedSelectionViewerCloseStaysUsableWhenInputIsBlocked(
    string viewerKey)
{
    Component modal = CreateDefinitionViewer(Track(new GameObject(
        "shared-viewer-canvas", typeof(RectTransform))).transform);
    Type modalType = modal.GetType();
    modalType.GetMethod("Awake", BindingFlags.Instance |
        BindingFlags.NonPublic).Invoke(modal, null);
    var cards = new[]
    {
        new UAPublicZoneCardView("instance", "DEF/CARD", true)
    };

    modalType.GetMethod("OpenDefinitionSelectionViewer").Invoke(modal,
        new object[]
        {
            viewerKey,
            "Viewer",
            cards,
            new Action<string>(_ => { })
        });
    modalType.GetMethod("SetAuthoritativeInteractionEnabled").Invoke(
        modal, new object[] { false });

    Button close = GetField<Button>(modal, "cancelButton");
    Assert.That(close.interactable, Is.True,
        "Viewer dismissal is local and must not be command-gated.");
    close.onClick.Invoke();
    Assert.That(modal.gameObject.activeSelf, Is.False);
    Assert.That(modalType.GetProperty("CurrentViewerKey").GetValue(modal),
        Is.Null);
}
```

- [ ] **Step 2: Run the focused test and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: exit non-zero because `SetAuthoritativeInteractionEnabled(false)` currently sets the viewer Cancel button to non-interactable.

- [ ] **Step 3: Decouple viewer dismissal from authoritative input gating**

In `SetAuthoritativeInteractionEnabled`, retain server gating for Confirm and card options, but replace the Cancel assignment with:

```csharp
if (cancelButton != null)
{
    cancelButton.interactable = CurrentViewerKey != null ||
        enabled && authoritativeRequest.AllowCancel;
}
```

This keeps mandatory effect selections unchanged because ordinary authoritative requests have `CurrentViewerKey == null`.

- [ ] **Step 4: Run focused and assembly tests and verify GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: the command exits `0`; all three viewer-key cases and the complete Networking PlayMode assembly pass.

- [ ] **Step 5: Commit the shared modal fix**

```powershell
git add -- 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "fix: keep shared viewers dismissible"
```

### Task 3: Final verification and cleanup

**Files:**
- Verify only: all files modified by Tasks 1 and 2.

**Interfaces:**
- Consumes: the unchanged MatchCore and modal public APIs.
- Produces: verified focused regression coverage with no debug residue or unintended changes.

- [ ] **Step 1: Run both complete affected assemblies**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: both commands exit `0` with zero failed tests.

- [ ] **Step 2: Check the final diff and working tree**

```powershell
rg -n "DEBUG-" 'Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Tests/EditMode/MatchSetupTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git diff --check
git status --short
```

Expected: no new debug markers; `git diff --check` emits no output; the working tree contains no uncommitted task files.
