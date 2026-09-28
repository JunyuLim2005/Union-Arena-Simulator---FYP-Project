# Actionable Hand Outline and Global Viewer Dismissal Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Give playable local hand cards a `#00C8FF` outline and lock down local Close behavior for every shared viewer across AP draw and effect-driven snapshot refreshes.

**Architecture:** Reuse `UAActionableCardOutline` for the visual change. Exercise panel refresh through `UAAuthoritativeZonePanelUI` and keep dismissal policy in `UACardSelectionModalUI`; add no panel-specific state or abstraction.

**Tech Stack:** Unity 6, C#, Unity UI, NUnit, Unity Test Framework PlayMode tests

**Spec:** `docs/superpowers/specs/2026-09-28-actionable-hand-outline-and-global-viewer-dismissal-design.md`

## Global Constraints

- Only local cards in `PlayableHandInstanceIds` use `#00C8FF`.
- Main activation outlines remain gold; opponent and non-playable cards remain unoutlined.
- Viewer Close is a local action and is never gated by AP draw, opponent effects, effect resolution, or command waiting.
- Snapshot refresh keeps an open viewer open and refreshes its contents.
- Closing clears viewer identity so later snapshots do not reopen it.
- Mandatory authoritative selections remain non-cancellable when `AllowCancel` is false.
- Add no dependency, scene object, persistence layer, or panel-specific workaround.

## Review Focus

- A repeated snapshot must reuse one `Outline` component instead of stacking outlines; covered by Task 1.
- A non-playable local hand card and an opponent card must not receive the playable outline; covered by Task 1.
- Read-only opponent Sideline must remain dismissible after AP draw resolution; covered by Task 2.
- Remove Area must obey the same local dismissal contract while authoritative input is blocked; covered by Task 2.
- Mandatory effect selection must remain non-cancellable and a closed viewer must stay closed; covered by Task 2.

---

### Task 1: Bright-blue playable hand outline

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:509-555`
- Modify: `Assets/Script/Network/Presentation/UAActionableCardOutline.cs:13-16`

**Interfaces:**
- Consumes: `UAActionableCardOutline.SetState(ActionableOutlineState state)` and `PlayerSnapshot.PlayableHandInstanceIds`.
- Produces: unchanged API; `ActionableOutlineState.Playable` renders as `Color32(0, 200, 255, 255)`.

- [ ] **Step 1: Change the existing regression expectation first**

In `MainSnapshotShowsBlueHandAndGoldMainOutlinesOnlyLocally`, expect the playable hand outline to equal `new Color32(0, 200, 255, 255)`. Retain the assertions that the reconciled card has exactly one `Outline`, main-action cards are gold, and the opponent card has no enabled outline. Add a non-playable local hand card and assert that it has no enabled outline.

- [ ] **Step 2: Run the PlayMode assembly and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: the focused outline assertion fails because the production color is still `Color32(40, 150, 255, 255)`. If Unity fails before discovery because `LicenseClient` is unavailable, record that infrastructure block; do not claim RED or GREEN.

- [ ] **Step 3: Apply the minimal production change**

Change only `UAActionableCardOutline.PlayableBlue` to `new Color32(0, 200, 255, 255)`. Do not change effect distance, gold, selection outlines, or presenter logic.

- [ ] **Step 4: Run the PlayMode assembly and verify GREEN**

Run the same command. Expected: exit `0` with the outline test and full Networking PlayMode assembly passing; otherwise report the licensing limitation exactly.

- [ ] **Step 5: Commit Task 1**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAActionableCardOutline.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "fix: brighten playable hand outlines"
```

### Task 2: Global viewer dismissal through decision refreshes

**Files:**
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs:4184-4217,4451-4575`
- Modify only if the exact regression is red: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs:239-257,418-434`

**Interfaces:**
- Consumes: `UAAuthoritativeZonePanelUI.Apply(UAPublicZonePanelView view)`, `UACardSelectionModalUI.CurrentViewerKey`, `SetAuthoritativeInteractionEnabled(bool enabled)`, and `CloseAuthoritative()`.
- Produces: unchanged API; any non-null `CurrentViewerKey` keeps Close local and immediately usable, while ordinary authoritative requests continue to honor `AllowCancel`.

- [ ] **Step 1: Add the exact opponent AP-draw regression**

Add `OpponentSidelineCloseSurvivesApDrawDecisionRefresh`. Build a presenter fixture with the real modal and an `Opponent` `UAAuthoritativeZonePanelUI`. Apply a Draw-phase snapshot whose `PendingDecisionSnapshot` is an opponent `ExtraDraw`, open the opponent graveyard, then apply the next snapshot without that pending decision and with changed graveyard contents. Assert:

- the modal remains active;
- `CurrentViewerKey` is `Opponent:graveyard`;
- the refreshed card count/content is present;
- the Close button is interactable;
- clicking Close deactivates the modal and clears `CurrentViewerKey`.

- [ ] **Step 2: Generalize the blocked-input regression beyond Sideline**

Keep `SharedSelectionViewerCloseStaysUsableWhenInputIsBlocked` parameterized for graveyard, removed, and under-card keys. Add `OpponentRemoveAreaCloseSurvivesRemoteEffectResolution`: apply a snapshot with an opponent-owned pending effect, open Remove Area through the real opponent zone panel, then apply the resolved snapshot with changed Remove Area contents and close it. Retain the existing mandatory-selection and later-snapshot-does-not-reopen assertions.

- [ ] **Step 3: Run the PlayMode assembly and inspect the signal**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected for a remaining defect: failure at Close interactivity, dismissal, or viewer identity. If these exact regressions already pass, the shared fix in `21b0c34f`/`8d366ef3` already covers the reported lifecycle and no further production change is justified. If Unity fails before discovery, preserve the tests and report that no runtime verdict was available.

- [ ] **Step 4: If RED, fix only the shared modal seam**

In `UACardSelectionModalUI`, make local viewer dismissal take precedence whenever `CurrentViewerKey != null`: Close must call the modal's local `Close()` path regardless of authoritative interaction gating. Keep authoritative Cancel callback behavior and `AllowCancel` unchanged when `CurrentViewerKey == null`. Do not edit `UAAuthoritativeZonePanelUI` for a named panel exception.

- [ ] **Step 5: Re-run PlayMode verification**

Run the same command. Expected: exit `0`, with AP-draw, effect/input-block, mandatory selection, and no-reopen coverage passing. If testing remains license-blocked, run `git diff --check` and static checks but report tests as unverified.

- [ ] **Step 6: Commit Task 2**

Stage only files changed by this task and commit:

```powershell
git commit -m "test: cover global viewer dismissal refreshes"
```

Use `fix: keep refreshed viewers locally dismissible` instead if Task 2 requires production code.

### Task 3: Final verification and cleanup

**Files:**
- Verify only the files modified in Tasks 1 and 2.

**Interfaces:**
- Consumes: the unchanged outline and modal public APIs.
- Produces: a clean task diff with focused regression coverage and no debug residue.

- [ ] **Step 1: Run affected assembly verification**

Run the Networking PlayMode command once more from `C:\Users\Inori\Unity\FYP`. Never substitute a run from `C:\Users\Inori`, where the relative script path does not exist.

- [ ] **Step 2: Check only task changes**

Run:

```powershell
rg -n "DEBUG-" 'Assets/Script/Network/Presentation/UAActionableCardOutline.cs' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git diff --check
git status --short
```

Expected: no debug markers or whitespace errors. Preserve and exclude the existing `NotoSansJP-VariableFont_wght SDF.asset` and Addressables `link.xml` changes.
