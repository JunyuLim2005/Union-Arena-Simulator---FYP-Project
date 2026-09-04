# Card Effect Visualization Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** During the local active player's Main Phase, render a static blue outline for playable hand Character/Field cards and a static gold outline for field cards whose activated-main rule is currently legal.

**Architecture:** Keep legality host-authoritative. A pure MatchCore query probes the existing play engine and EVA activated-main registry on disposable `MatchState.DeepClone()` instances; `PlayerSnapshotBuilder` publishes only viewer-owned physical instance IDs. The existing DTO pipeline transports those IDs, and `UABattlePresenter` applies them through one runtime-added outline component after its existing attack presentation cleanup.

**Tech Stack:** Unity 6000.3.9f1, C#, NUnit EditMode/PlayMode tests, Unity UI `Outline`, Newtonsoft.Json DTOs.

## Global Constraints

- Work only on branch `card-effect-visualization`; do not create another worktree.
- Preserve all unrelated code, scene layout, prefabs, input behavior, attack/block/life-selection outlines, and card rules.
- Do not modify Unity scenes or prefabs; attach the actionable-outline component at runtime.
- Do not highlight Event cards.
- Show no actionable outline outside the active viewer's Main Phase, after match completion, while a decision/effect session is pending, or during presenter recovery.
- Use physical instance IDs only; never expose opponent hidden identities or definition IDs through availability collections.
- Use the existing real play and activated-main paths on deep clones so availability cannot drift from command legality.
- Register both requested cost effects in the general play-cost modifier table so later catalog additions trigger them without UI changes.
- Costs never fall below zero.
- Add no dependencies.

---

### Task 1: General Play-Cost Modifier Table and Turn Record

**Files:**
- Create: `Assets/Script/Network/Domain/Effects/UAPlayCostModifierRegistry.cs`
- Modify: `Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs`
- Modify: `Assets/Script/Network/Domain/Engine/UAPlayEngine.cs`
- Modify: `Assets/Script/Network/Domain/Engine/UARaidEligibility.cs`
- Modify: `Assets/Script/Network/Domain/Model/PlayerMatchState.cs`
- Modify: `Assets/Script/Network/Domain/Model/MatchState.cs`
- Modify: `Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs`
- Create: `Assets/Tests/EditMode/PlayCostModifierTests.cs`

**Interfaces:**
- Produces: `UAPlayKind { Normal, Raid }`.
- Produces: `UAPlayCost(EnergyRequirement Energy, int ActionPoints)`.
- Produces: `UAPlayCostModifierRegistry.Apply(MatchState, PlayerMatchState, CardState, UAPlayKind, UAPlayCost) : UAPlayCost`.
- Produces: `PlayerMatchState.FreeHandPlayNamesThisTurn : IReadOnlyList<string>` and internal `RecordFreeHandPlay(string)` / `ClearFreeHandPlayNames()`.
- Changes: `EvaRedRuleRegistry.GetPlayCost(MatchState state, PlayerMatchState player, CardState card, UAPlayKind playKind) : UAPlayCost`.

- [ ] **Step 1: Write failing modifier and turn-record tests**

Create `PlayCostModifierTests.cs` with tests named:

```csharp
[TestCase("UA44BT/EVA-1-031R")]
[TestCase("UA44BT/EVA-1-031SR★")]
public void Eva031ReducesOwnPurpleRequirementByTwoFromHand(string cardId)

[Test]
public void Eva031DoesNotReduceWhileOnAFieldLine()

[Test]
public void CostModifiersClampEnergyAndApAtZero()

[Test]
public void Wbk024ReducesRaidApWithFiveDistinctWindBreakerNames()

[Test]
public void Wbk024RejectsNormalPlayInsufficientAndDuplicateNames()

[Test]
public void Wbk024DoesNotReduceAfterAnotherSameNameWasPlayedForZeroAp()

[Test]
public void FreeHandPlayRecordClonesCommitsAndClearsForNextTurn()
```

Build cards with `PlayRuleFixture.Definition`, set `CardDefinition.Traits` to exact slash-separated values, and invoke `UAPlayCostModifierRegistry.Apply`. Assert the EVA result changes total `4` to `2` while preserving the purple color metadata; assert WBK changes Raid AP `1` to `0` only when five distinct field definition names have the exact `防風鈴` trait. Use two field cards with the same name in the negative test to prove names, not instances, are counted.

- [ ] **Step 2: Run the focused tests and confirm RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests' -TestFilter 'FYP.UA.MatchCore.Tests.PlayCostModifierTests'
```

Expected: compilation/test failure because `UAPlayCostModifierRegistry`, `UAPlayKind`, and the turn record do not exist.

- [ ] **Step 3: Implement the table and exact shared helpers**

Create the following minimal public shape in `UAPlayCostModifierRegistry.cs`; keep the dictionary and delegates internal:

```csharp
namespace FYP.UA.MatchCore
{
    internal enum UAPlayKind { Normal, Raid }

    internal sealed class UAPlayCost
    {
        internal UAPlayCost(EnergyRequirement energy, int actionPoints)
        {
            Energy = energy ?? throw new ArgumentNullException(nameof(energy));
            ActionPoints = Math.Max(0, actionPoints);
        }

        internal EnergyRequirement Energy { get; }
        internal int ActionPoints { get; }
    }

    internal static class UAPlayCostModifierRegistry
    {
        private delegate UAPlayCost Modifier(MatchState state,
            PlayerMatchState player, CardState card, UAPlayKind kind,
            UAPlayCost printed);

        private static readonly IReadOnlyDictionary<string, Modifier> Rules =
            new Dictionary<string, Modifier>(StringComparer.Ordinal)
            {
                ["UA44BT/EVA-1-031"] = ApplyEva031,
                ["UA38BT/WBK-1-024"] = ApplyWbk024
            };

        internal static UAPlayCost Apply(MatchState state,
            PlayerMatchState player, CardState card, UAPlayKind kind,
            UAPlayCost printed)
        {
            return Rules.TryGetValue(CanonicalNumber(card.DefinitionId),
                    out Modifier modifier)
                ? modifier(state, player, card, kind, printed)
                : printed;
        }
    }
}
```

Implement `CanonicalNumber` by accepting exactly three decimal digits after the final `-` and returning the substring through those digits. `ApplyEva031` requires `card.Zone == CardZone.Hand || card.Zone == CardZone.Outside`, reduces total by two, and preserves `EnergyRequirement.Colors`; the current engine reaches the Hand case, while the explicit Outside case preserves the printed rule for a future supported play-from-outside route. `ApplyWbk024` requires `kind == UAPlayKind.Raid`, `card.Zone == CardZone.Hand`, five distinct `TopDefinition.Name` values across both lines whose parsed trait tokens contain exact `防風鈴`, and absence of `card.TopDefinition.Name` in `FreeHandPlayNamesThisTurn`; reduce AP by one. Extract the existing trait token split from `UARaidEligibility` into:

```csharp
internal static bool HasExactTrait(CardDefinition definition, string trait)
```

and reuse it for both Raid eligibility and WBK counting.

- [ ] **Step 4: Route every real hand play through the general table and record free plays**

Rename `EvaPlayCost` to `UAPlayCost`. Add `UAPlayKind.Normal` to Character, Field, and Event `GetPlayCost` calls and `UAPlayKind.Raid` to the Raid call. At the end of each successful play route, record the hand card's printed name when the effective AP cost is zero:

```csharp
private static void RecordFreeHandPlay(
    PlayerMatchState player, CardDefinition definition, UAPlayCost cost)
{
    if (cost.ActionPoints == 0)
        player.RecordFreeHandPlay(definition.Name);
}
```

Preserve the hand card definition before Raid stacking so the Raid route records the played card rather than the base. In `EvaRedRuleRegistry.GetPlayCost`, apply existing EVA rule and EVA-080 discounts first, then return:

```csharp
return UAPlayCostModifierRegistry.Apply(
    state, player, card, playKind, new UAPlayCost(energy, ap));
```

Copy the free-play names in `MatchState.ClonePlayer` / `CopyPlayer`, and call `state.Player(nextPlayer).ClearFreeHandPlayNames()` immediately before `BeginTurn(state)` in `FinishEndPhase`.

- [ ] **Step 5: Run focused tests and commit**

Run the Step 2 command. Expected: all `PlayCostModifierTests` pass with zero failures.

```powershell
git add Assets/Script/Network/Domain/Effects/UAPlayCostModifierRegistry.cs Assets/Script/Network/Domain/Effects/UAPlayCostModifierRegistry.cs.meta Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs Assets/Script/Network/Domain/Engine/UAPlayEngine.cs Assets/Script/Network/Domain/Engine/UARaidEligibility.cs Assets/Script/Network/Domain/Model/PlayerMatchState.cs Assets/Script/Network/Domain/Model/MatchState.cs Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs Assets/Tests/EditMode/PlayCostModifierTests.cs Assets/Tests/EditMode/PlayCostModifierTests.cs.meta
git commit -m "feat: add table-driven play cost modifiers"
```

---

### Task 2: Authoritative Main-Action Availability Query

**Files:**
- Create: `Assets/Script/Network/Domain/Engine/UAMainActionAvailability.cs`
- Create: `Assets/Tests/EditMode/MainActionAvailabilityTests.cs`

**Interfaces:**
- Consumes: `UAPlayEngine.TryPlayCharacter`, `TryPlayField`, `TryRaid`, `EvaRedRuleRegistry.ActivateMain`, and `MatchState.DeepClone()`.
- Produces: `MainActionAvailability` with `PlayableHandInstanceIds` and `ActivatableMainInstanceIds`.
- Produces: `UAMainActionAvailability.Evaluate(MatchState, PlayerId) : MainActionAvailability`.

- [ ] **Step 1: Write failing availability tests**

Cover these exact cases in `MainActionAvailabilityTests.cs`:

```csharp
[Test] public void FindsNormalReplacementAndRaidRoutesWithoutListingEvents()
[Test] public void UsesEva031AndWbk024EffectiveCosts()
[Test] public void FindsEva071AndEva080OnlyWhenTheirActivateMainEntryAccepts()
[Test] public void ReturnsEmptyOutsideAvailableMainActionState()
[Test] public void OpponentViewerGetsNoIds()
[Test] public void EvaluationDoesNotMutateCanonicalState()
```

For the mutation assertion, compare `CanonicalStateWriter.Write(state)` before and after evaluation. Check wrong phase, completed match, `PendingDecision`, and `PendingEffectSession` independently.

- [ ] **Step 2: Run the focused tests and confirm RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests' -TestFilter 'FYP.UA.MatchCore.Tests.MainActionAvailabilityTests'
```

Expected: failure because the query types do not exist.

- [ ] **Step 3: Implement clone-based route probing**

Create immutable result collections and this entry gate:

```csharp
if (state.Outcome != MatchOutcome.InProgress ||
    state.ActivePlayer != viewer || state.Phase != UAPhase.Main ||
    state.PendingDecision != null || state.PendingEffectSession != null)
    return MainActionAvailability.Empty;
```

For each viewer hand Character, probe normal play to both lines with no replacement and with every current card on that target line as `replacementInstanceId`; probe Raid against every eligible Front/Energy line base with no replacement and with each Front Line card as `replacementFrontInstanceId`. For each hand Field, probe Energy Line similarly. Each probe must call the real engine on a new `state.DeepClone()` and add the original physical top instance ID when any route returns `Accepted`.

For every viewer Front/Energy line card, run:

```csharp
RuleResult result = EvaRedRuleRegistry.Shared.ActivateMain(
    state.DeepClone(), viewer, source.TopInstanceId);
```

Add the source ID only when accepted. Return `ReadOnlyCollection<string>` values with ordinal uniqueness.

- [ ] **Step 4: Run focused tests and commit**

Run the Step 2 command. Expected: all availability tests pass.

```powershell
git add Assets/Script/Network/Domain/Engine/UAMainActionAvailability.cs Assets/Script/Network/Domain/Engine/UAMainActionAvailability.cs.meta Assets/Tests/EditMode/MainActionAvailabilityTests.cs Assets/Tests/EditMode/MainActionAvailabilityTests.cs.meta
git commit -m "feat: derive authoritative main action availability"
```

---

### Task 3: Viewer-Specific Snapshot and Privacy Validation

**Files:**
- Modify: `Assets/Script/Network/Domain/Snapshots/PlayerSnapshot.cs`
- Modify: `Assets/Script/Network/Domain/Snapshots/PlayerSnapshotBuilder.cs`
- Modify: `Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs`
- Modify: `Assets/Tests/EditMode/PlayerSnapshotPrivacyTests.cs`

**Interfaces:**
- Consumes: `UAMainActionAvailability.Evaluate`.
- Produces: `PlayerSnapshot.PlayableHandInstanceIds` and `PlayerSnapshot.ActivatableMainInstanceIds` as read-only lists.

- [ ] **Step 1: Write failing snapshot/privacy tests**

Add tests proving the builder publishes current viewer IDs, the opponent builder does not expose them, pending/non-Main snapshots have empty lists, invalid zone/ownership IDs are reported by `SnapshotPrivacyScanner`, and repeated IDs are rejected by the snapshot constructor.

- [ ] **Step 2: Run the focused tests and confirm RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests' -TestFilter 'FYP.UA.MatchCore.Tests.PlayerSnapshotPrivacyTests'
```

- [ ] **Step 3: Extend the snapshot contract and builder**

Append optional constructor parameters after `pendingAttackEnd` to minimize existing call-site churn:

```csharp
IEnumerable<string> playableHandInstanceIds = null,
IEnumerable<string> activatableMainInstanceIds = null
```

Normalize both with one helper that rejects blank or duplicate ordinal IDs, then exposes `IReadOnlyList<string>` properties. In `PlayerSnapshotBuilder.Build`, evaluate once and pass both collections through the new `playableHandInstanceIds` and `activatableMainInstanceIds` constructor arguments.

- [ ] **Step 4: Validate source state, ownership, visibility, and gating**

In `SnapshotPrivacyScanner.Scan`, recompute availability for `viewer` and compare both sets ordinally. Additionally assert playable IDs resolve only to the viewer's visible hand Character/Field cards and activatable IDs resolve only to viewer-controlled Front/Energy line cards. Add a mismatch when either collection is non-empty outside the query gate.

- [ ] **Step 5: Run focused tests and commit**

Run the Step 2 command. Expected: zero failures.

```powershell
git add Assets/Script/Network/Domain/Snapshots/PlayerSnapshot.cs Assets/Script/Network/Domain/Snapshots/PlayerSnapshotBuilder.cs Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs Assets/Tests/EditMode/PlayerSnapshotPrivacyTests.cs
git commit -m "feat: publish private main action availability"
```

---

### Task 4: Strict DTO Round Trip and Rejection

**Files:**
- Modify: `Assets/Script/Network/Transport/NetworkDtos.cs`
- Modify: `Assets/Script/Network/Transport/NetworkDtoMapper.cs`
- Modify: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`

**Interfaces:**
- Consumes/produces the two `PlayerSnapshot` ID collections without transformation.

- [ ] **Step 1: Write failing DTO tests**

Extend `RichSnapshot()` with one playable and one activatable visible local ID. Assert both survive `SerializeSnapshot` / `TryDeserializeSnapshot`. Add malformed JSON variants for blank IDs, duplicates, an opponent-hand ID in playable IDs, and an outside-zone ID in activatable IDs; each must make `TryDeserializeSnapshot` return `false`.

- [ ] **Step 2: Run the focused tests and confirm RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.NetworkDtoRoundTripTests'
```

- [ ] **Step 3: Add append-only DTO fields and strict validation**

Append required fields after `pendingAttackEnd`:

```csharp
[JsonProperty("playableHandInstanceIds", Order = 17,
    Required = Required.Always)]
public List<string> PlayableHandInstanceIds;

[JsonProperty("activatableMainInstanceIds", Order = 18,
    Required = Required.Always)]
public List<string> ActivatableMainInstanceIds;
```

Map both directions. In `ValidateSnapshot`, require valid collections; reject blank/duplicate strings; build the viewer's visible hand and public line ID sets from `dto.Players[viewerSeat]`; require playable IDs to belong to hand Character/Field visuals and activatable IDs to belong to Front/Energy visuals. Because DTO cards do not carry `CardType`, the wire validator can enforce visible viewer/zone membership while `SnapshotPrivacyScanner` enforces Character/Field semantics from authoritative state.

- [ ] **Step 4: Run focused tests and commit**

Run the Step 2 command. Expected: all round-trip and malformed-payload tests pass.

```powershell
git add Assets/Script/Network/Transport/NetworkDtos.cs Assets/Script/Network/Transport/NetworkDtoMapper.cs Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs
git commit -m "feat: transport actionable card ids"
```

---

### Task 5: Static Blue and Gold Runtime Outlines

**Files:**
- Create: `Assets/Script/Network/Presentation/UAActionableCardOutline.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Produces: `ActionableOutlineState { None, Playable, ActivatableMain }`.
- Produces: `UAActionableCardOutline.SetState(ActionableOutlineState state)`.
- Consumes: the two snapshot ID collections after visual reconciliation.

- [ ] **Step 1: Write failing presentation tests**

Add tests for blue local hand Character/Field outlines, gold local field outlines, no Event/opponent outline, full replacement when IDs disappear, and clearing on phase change, active-player change, pending state, `BeginRecovery`, visual removal, and new match. Keep the existing attack-outline tests unchanged and add an assertion that Battle/Attack snapshots still use their existing color/enable behavior.

- [ ] **Step 2: Run focused tests and confirm RED**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests'
```

- [ ] **Step 3: Implement the single runtime component**

Create:

```csharp
public enum ActionableOutlineState { None, Playable, ActivatableMain }

public sealed class UAActionableCardOutline : MonoBehaviour
{
    private static readonly Color PlayableBlue =
        new Color32(40, 150, 255, 255);
    private static readonly Color ActivatableGold =
        new Color32(255, 196, 64, 255);
    private Outline ownedOutline;

    public void SetState(ActionableOutlineState state)
    {
        Transform face = transform.Find("Front") ?? transform.Find("Image");
        Graphic graphic = face == null ? null : face.GetComponent<Graphic>();
        if (graphic == null)
        {
            if (ownedOutline != null) ownedOutline.enabled = false;
            return;
        }

        if (ownedOutline == null)
            ownedOutline = graphic.GetComponent<Outline>() ??
                graphic.gameObject.AddComponent<Outline>();
        ownedOutline.effectColor = state == ActionableOutlineState.Playable
            ? PlayableBlue : ActivatableGold;
        ownedOutline.enabled = state != ActionableOutlineState.None;
    }
}
```

Do not add animation, timers, materials, sounds, or prefab fields.

- [ ] **Step 4: Apply after attack cleanup and clear at lifecycle boundaries**

When a visual is created, add/reuse `UAActionableCardOutline`. Add `ClearActionableOutlines()` and call it in `BeginRecovery`, `ResetForNewMatch`, and before applying every accepted snapshot set. At the end of `ApplySnapshot`, call existing `UpdateAttackPresentation(snapshot)` first, then:

```csharp
UpdateActionableOutlines(snapshot);
```

`UpdateActionableOutlines` clears every component, returns while recovery is active, then sets blue for keys in `PlayableHandInstanceIds` and gold for keys in `ActivatableMainInstanceIds`. Use `SafeKey(instanceId, null)` and ignore missing visuals. Since authoritative sets are phase-exclusive, no action outline is applied during attack flow.

- [ ] **Step 5: Run focused tests and commit**

Run the Step 2 command. Expected: all presenter tests pass, including existing attack-flow outline tests.

```powershell
git add Assets/Script/Network/Presentation/UAActionableCardOutline.cs Assets/Script/Network/Presentation/UAActionableCardOutline.cs.meta Assets/Script/Network/Presentation/UABattlePresenter.cs Assets/Tests/PlayMode/UABattlePresenterTests.cs
git commit -m "feat: show actionable main phase card outlines"
```

---

### Task 6: Full Regression Verification

**Files:**
- Verify only; do not add generated Unity XML, logs, caches, or unrelated import changes.

- [ ] **Step 1: Run the complete MatchCore EditMode suite**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: zero failed tests.

- [ ] **Step 2: Run the complete Networking PlayMode suite**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: zero failed tests.

- [ ] **Step 3: Remove only generated verification side effects**

Inspect `git status --short`. Restore tracked test-result/import artifacts only when the diff proves they were generated by Steps 1-2; do not restore any feature source or user-owned file. Leave all pre-existing stash entries untouched.

- [ ] **Step 4: Review the complete feature diff**

```powershell
git diff --check $(git merge-base main HEAD) HEAD
git diff --stat $(git merge-base main HEAD) HEAD
git status --short --branch
```

Expected: no whitespace errors; changes are limited to the files listed in Tasks 1-5 plus Unity-generated `.meta` files and this plan/spec; working tree is clean after the final commit.

- [ ] **Step 5: Final feature commit if verification required tracked corrections**

```powershell
git add Assets/Script/Network Assets/Tests docs/superpowers/plans/2026-09-05-card-effect-visualization.md
git commit -m "test: verify card effect visualization"
```

Skip this commit when verification made no tracked source/test corrections.
