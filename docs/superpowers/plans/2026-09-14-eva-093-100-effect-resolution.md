# EVA 093/100 Effect Resolution Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make EVA 093's mandatory search UI visible and make EVA 100 automatically recover two AP without leaving the match input-locked.

**Architecture:** Keep EVA 093's existing declarative effect session and bring its shared authoritative card modal to the top whenever it opens. Replace EVA 100's unnecessary option session with an immediate capped AP mutation in its existing card rule.

**Tech Stack:** Unity 6.3, C#, NUnit EditMode and PlayMode tests.

## Global Constraints

- EVA 100 pays its printed 1 AP, then automatically recovers 2 AP without a quantity choice.
- Available AP must not exceed maximum AP.
- EVA 093 retains its zero-or-one search choice and mandatory remaining-card order.
- Pending sessions continue to lock unrelated input only while a real player choice is visible.
- Do not change EVA 100's life-area `[Final]` trigger behavior.

---

### Task 1: EVA 100 immediate AP recovery

**Files:**
- Modify: `Assets/Tests/EditMode/EvaRules093To100Tests.cs`
- Modify: `Assets/Script/Network/Domain/Effects/EvaRules093To100.cs`

**Interfaces:**
- Consumes: `PlayerMatchState.MaximumActionPoints` and `AvailableActionPoints`.
- Produces: `Eva100Rule.OnPlayed(MatchState, PlayerId, CardState)` returning an accepted result without an effect session.

- [ ] **Step 1: Rewrite the existing EVA 100 normal-play test to require immediate recovery**

Replace the option-session assertions with assertions that a play starting at 2/3 AP ends at 3/3 AP, `PendingEffectSession` is null, and a following legal main action is accepted. Change the boundary test to start at 3/3 AP and assert that paying 1 then recovering 2 ends capped at 3/3 AP.

- [ ] **Step 2: Run the focused EditMode tests and verify RED**

Run:
`powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests`

Expected: the rewritten EVA 100 tests fail because `PendingEffectSession` is non-null and AP remains at the post-payment value until an option command is submitted.

- [ ] **Step 3: Implement the minimal immediate effect**

Replace `Eva100Rule.OnPlayed` with:

```csharp
internal override RuleResult OnPlayed(
    MatchState state,
    PlayerId actor,
    CardState source)
{
    PlayerMatchState player = state.Player(actor);
    player.AvailableActionPoints = Math.Min(
        player.MaximumActionPoints,
        player.AvailableActionPoints + 2);
    return RuleResult.Accept();
}
```

Remove the now-unused quantity-selection constant and completed-effect resolver override from `Eva100Rule`.

- [ ] **Step 4: Run the focused EditMode tests and verify GREEN**

Run the command from Step 2.

Expected: all `FYP.UA.MatchCore.Tests` tests pass, including the unchanged life-trigger tests.

### Task 2: EVA 093 modal visibility

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Modify: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`

**Interfaces:**
- Consumes: `UAAuthoritativeSelectionViewAdapter.Open(...)` and `UACardSelectionModalUI.OpenAuthoritative(...)`.
- Produces: an authoritative modal that is the last sibling in its canvas whenever opened.

- [ ] **Step 1: Add a failing modal-layer regression test**

Build the existing authoritative modal test fixture, add a later full-screen sibling under the same parent, open a real EVA 093-style `UAEffectCardSelectionRequest`, and assert:

```csharp
Assert.That(modal.transform.GetSiblingIndex(),
    Is.EqualTo(modal.transform.parent.childCount - 1));
Assert.That(modal.gameObject.activeSelf, Is.True);
Assert.That(canvasGroup.alpha, Is.EqualTo(1f));
Assert.That(canvasGroup.blocksRaycasts, Is.True);
```

- [ ] **Step 2: Run PlayMode tests and verify RED**

Run:
`powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform PlayMode -AssemblyNames FYP.UA.Networking.Tests`

Expected: the new sibling-order assertion fails because `OpenAuthoritative` does not raise the modal above later UI siblings.

- [ ] **Step 3: Raise the shared card modal when opening**

In `UACardSelectionModalUI.OpenAuthoritative`, immediately after activating the object, add:

```csharp
transform.SetAsLastSibling();
```

Use the shared modal rather than adding a special EVA 093 UI path.

- [ ] **Step 4: Run PlayMode tests and verify GREEN**

Run the command from Step 2.

Expected: all `FYP.UA.Networking.Tests` tests pass and the new visibility assertion is green.

### Task 3: Final verification

**Files:**
- Verify only; no additional production changes.

**Interfaces:**
- Consumes: Tasks 1 and 2.
- Produces: fresh full-suite evidence.

- [ ] **Step 1: Run both full relevant assemblies**

Run the EditMode and PlayMode commands from Tasks 1 and 2 again after all edits.

Expected: both commands exit successfully with zero failed tests.

- [ ] **Step 2: Inspect the final diff**

Run:
`git diff --check` and `git diff -- Assets/Script/Network/Domain/Effects/EvaRules093To100.cs Assets/Script/Battle/UA/UACardSelectionModalUI.cs Assets/Tests/EditMode/EvaRules093To100Tests.cs Assets/Tests/PlayMode/UABattlePresenterTests.cs`

Expected: no whitespace errors and only the requested regression tests and minimal fixes are present.
