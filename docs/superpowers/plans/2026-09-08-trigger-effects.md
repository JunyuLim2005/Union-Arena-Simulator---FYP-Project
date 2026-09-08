# Trigger Effects Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make every standard Union Arena life Trigger resolve through the authoritative attack flow, including all five Color variants and nested play/Raid effects.

**Architecture:** Extend the existing `UATriggerEngine` instead of creating another Trigger system. Reuse opaque effect sessions for all player choices, add one shared activation gate for Yellow, and reuse `UAPlayEngine` capacity/stack movement for cards played by Trigger. Route completed system Trigger sessions and nested When Played effects back into the suspended Trigger Check.

**Tech Stack:** Unity 6.0, C# domain assemblies, NUnit EditMode/PlayMode tests, existing host-authoritative command/snapshot transport.

## Global Constraints

- Do not modify UI, presentation, scene, prefab, or visual asset files.
- Trigger activation is optional and ordered by the damaged player.
- Purple/Green candidates must be Characters of the matching color, printed AP consumption 1, and effective required energy 2 or less.
- Purple reads only the existing `Outside` zone; its revealed Trigger source is never a candidate.
- Green may play to Front Line or Energy Line.
- Full-line entry removes one existing card on that line to `Removed` before entry.
- Played/Raid cards resolve When Played effects before Trigger Check continues.
- Follow red-green-refactor for every production behavior.

---

## File Map

- Modify `Assets/Script/Network/Domain/Model/CardDefinition.cs`: expose deterministic structured card colors derived from existing energy metadata.
- Modify `Assets/Script/Network/Domain/Model/MatchState.cs`: add the `NextActivation` modifier expiry value.
- Modify `Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs`: define one authoritative activation attempt/Yellow prevention seam and route automatic activation through it.
- Modify `Assets/Script/Network/Domain/Engine/UAAttackEngine.cs`: route Double Block activation through the new seam.
- Modify `Assets/Script/Network/Domain/Engine/UAPlayEngine.cs`: expose a validated no-AP play-by-effect operation and route Raid activation through the new seam.
- Modify `Assets/Script/Network/Domain/Engine/UATriggerEngine.cs`: implement Blue/Purple/Yellow/Green, declarative Color choices, Raid When Played continuation, and nested resumption.
- Modify `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`: route completed system Trigger sessions and completed nested effects back to `UATriggerEngine`.
- Modify `Assets/Script/Network/Domain/Effects/EvaRules069To085.cs`, `EvaRules093To100.cs`, and `EvaRulesStarterAndPromo.cs`: route effect-driven activation through the shared seam.
- Modify `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`: focused standard Trigger behavior and attack-chain tests.
- Modify `Assets/Tests/EditMode/PhaseProgressionTests.cs`: Yellow prevention at Start/End activation timings.
- Modify `Assets/Tests/EditMode/MatchCommandProcessorTests.cs`: clone/invariant/canonical coverage for `NextActivation`.
- Modify `Assets/Script/Editor/Tests/UACardCatalogAdapterIntegrationTests.cs`: real catalog plus full attack-flow regression.
- Modify `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`: prove the new modifier expiry survives snapshot transport.

---

### Task 1: Structured Card Color

**Files:**
- Modify: `Assets/Script/Network/Domain/Model/CardDefinition.cs`
- Test: `Assets/Tests/EditMode/UACardDataParserTests.cs`

**Interfaces:**
- Produces: `CardDefinition.Colors : IReadOnlyList<UAColor>`
- Consumes: existing `EnergyRequirement.Colors` on required and generated energy.

- [ ] **Step 1: Write failing color metadata tests**

Add tests constructing red, zero-cost green, and ambiguous red/blue definitions. Assert that colors are the distinct union of required and generated energy colors in `UAColor` enum order:

```csharp
[Test]
public void CardDefinitionDerivesStableColorsFromPrintedEnergy()
{
    CardDefinition card = Definition(
        Required((UAColor.Blue, 1), (UAColor.Red, 1)),
        Required((UAColor.Green, 1), (UAColor.Red, 2)));

    Assert.That(card.Colors,
        Is.EqualTo(new[] { UAColor.Red, UAColor.Blue, UAColor.Green }));
}

[Test]
public void ZeroCostCardCanDeriveColorFromGeneratedEnergy()
{
    CardDefinition card = Definition(
        EnergyRequirement.None,
        Required((UAColor.Purple, 1)));

    Assert.That(card.Colors, Is.EqualTo(new[] { UAColor.Purple }));
}
```

- [ ] **Step 2: Run the focused tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: compile failure because `CardDefinition.Colors` does not exist.

- [ ] **Step 3: Add the minimal immutable property**

In `CardDefinition` constructor, after assigning `GeneratedEnergy`, derive and store colors:

```csharp
Colors = new ReadOnlyCollection<UAColor>(
    EnergyRequirement.Colors.Keys
        .Concat(GeneratedEnergy.Colors.Keys)
        .Distinct()
        .OrderBy(color => (int)color)
        .ToArray());
```

Expose:

```csharp
public IReadOnlyList<UAColor> Colors { get; }
```

- [ ] **Step 4: Run the focused tests and verify GREEN**

Run the Task 1 command. Expected: all `FYP.UA.MatchCore.Tests` tests pass.

- [ ] **Step 5: Commit**

```powershell
git add -- 'Assets/Script/Network/Domain/Model/CardDefinition.cs' 'Assets/Tests/EditMode/UACardDataParserTests.cs'
git commit -m "feat: expose structured card colors"
```

---

### Task 2: One-Use Yellow Activation Prevention

**Files:**
- Modify: `Assets/Script/Network/Domain/Model/MatchState.cs`
- Modify: `Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs`
- Modify: `Assets/Script/Network/Domain/Engine/UAAttackEngine.cs`
- Modify: `Assets/Script/Network/Domain/Engine/UATriggerEngine.cs`
- Modify: `Assets/Script/Network/Domain/Effects/EvaRules069To085.cs`
- Modify: `Assets/Script/Network/Domain/Effects/EvaRules093To100.cs`
- Modify: `Assets/Script/Network/Domain/Effects/EvaRulesStarterAndPromo.cs`
- Test: `Assets/Tests/EditMode/PhaseProgressionTests.cs`
- Test: `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`
- Test: `Assets/Tests/EditMode/MatchCommandProcessorTests.cs`

**Interfaces:**
- Produces: `UAActivationEngine.TryActivate(CardState card) : bool`
- Produces: `UAActivationEngine.PreventNextActivation(CardState card, string modifierId) : void`
- Consumes: `CardModifierState` with `EffectExpiry.NextActivation`.

- [ ] **Step 1: Write failing domain tests**

Add tests proving prevention is consumed once, does not stack, works during phase activation, and does not suppress Active Trigger's BP modifier:

```csharp
[Test]
public void YellowPreventionConsumesOnlyTheNextActivationAttempt()
{
    CardState card = Character("yellow-target");
    card.Orientation = CardOrientation.Rested;
    UAActivationEngine.PreventNextActivation(card, "yellow:first");
    UAActivationEngine.PreventNextActivation(card, "yellow:second");

    Assert.That(UAActivationEngine.TryActivate(card), Is.False);
    Assert.That(card.Orientation, Is.EqualTo(CardOrientation.Rested));
    Assert.That(card.Modifiers.Count(modifier =>
        modifier.Expiry == EffectExpiry.NextActivation), Is.Zero);
    Assert.That(UAActivationEngine.TryActivate(card), Is.True);
    Assert.That(card.Orientation, Is.EqualTo(CardOrientation.Active));
}
```

The Trigger integration assertion must expect `Rested`, one `BPDelta == 3000` modifier, and no `NextActivation` modifier after resolving Active against a Yellow-protected target.

- [ ] **Step 2: Run MatchCore tests and verify RED**

Expected: compile failures for `NextActivation` and `UAActivationEngine`.

- [ ] **Step 3: Implement the activation seam**

Add `NextActivation` to `EffectExpiry`, then add this namespace-level class to `UAPhaseEngine.cs`:

```csharp
namespace FYP.UA.MatchCore
{
    internal static class UAActivationEngine
    {
        internal static bool TryActivate(CardState card)
        {
            CardModifierState prevention = card.Modifiers.FirstOrDefault(
                modifier => modifier.Expiry == EffectExpiry.NextActivation);
            if (prevention != null)
            {
                card.Modifiers.RemoveAll(modifier =>
                    modifier.Expiry == EffectExpiry.NextActivation);
                return false;
            }

            card.Orientation = CardOrientation.Active;
            return true;
        }

        internal static void PreventNextActivation(
            CardState card,
            string modifierId)
        {
            if (card.Modifiers.Any(modifier =>
                modifier.Expiry == EffectExpiry.NextActivation))
                return;

            card.Modifiers.Add(new CardModifierState(
                modifierId,
                0,
                EnergyRequirement.None,
                Array.Empty<Keyword>(),
                EffectExpiry.NextActivation));
        }
    }
}
```

Add `using System;` and `using System.Linq;`.

- [ ] **Step 4: Route real activation attempts through the seam**

Replace effect/phase reactivation assignments for existing field cards with:

```csharp
UAActivationEngine.TryActivate(card);
```

Do this in `UAPhaseEngine.ActivateCharactersAndFields`, `UAAttackEngine` Double Block, both Active Trigger paths in `UATriggerEngine` and `EvaRules069To085`, the effect activation in `EvaRules093To100`, and the two-card attack-end activation in `EvaRulesStarterAndPromo`. Do not replace constructor initialization, zone-reset assignments, or Raid entry after modifiers are cleared because those create a new field object rather than attempting to activate the Yellow-affected object.

- [ ] **Step 5: Verify serialization and invariants**

Extend canonical-state coverage with a modifier using `EffectExpiry.NextActivation`. Existing modifier clone, snapshot, and transport paths serialize `Expiry`; update only tests or validation code that enumerates allowed expiry values explicitly.

- [ ] **Step 6: Run MatchCore tests and verify GREEN**

Expected: all MatchCore tests pass with one-use and non-stacking assertions.

- [ ] **Step 7: Commit**

```powershell
git add -- 'Assets/Script/Network/Domain/Model/MatchState.cs' 'Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs' 'Assets/Script/Network/Domain/Engine/UAAttackEngine.cs' 'Assets/Script/Network/Domain/Engine/UATriggerEngine.cs' 'Assets/Script/Network/Domain/Effects/EvaRules069To085.cs' 'Assets/Script/Network/Domain/Effects/EvaRules093To100.cs' 'Assets/Script/Network/Domain/Effects/EvaRulesStarterAndPromo.cs' 'Assets/Tests/EditMode/PhaseProgressionTests.cs' 'Assets/Tests/EditMode/TriggerAndVictoryTests.cs' 'Assets/Tests/EditMode/MatchCommandProcessorTests.cs'
git commit -m "feat: enforce next activation prevention"
```

---

### Task 3: Red, Blue, Yellow, and Special Target Resolution

**Files:**
- Modify: `Assets/Script/Network/Domain/Engine/UATriggerEngine.cs`
- Test: `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`

**Interfaces:**
- Consumes: `CardDefinition.Colors`, `UAActivationEngine`.
- Produces: color-specific candidate sets and authoritative target effects.
- Produces: an internal field-to-hand helper that applies official Raid-stack splitting.

- [ ] **Step 1: Write one failing test per color behavior**

Cover Red current BP ≤2500, Blue current BP ≤3500 and stack return, Yellow rest/prevention, and Special unrestricted retirement. Include over-threshold and protected-target rejection without mutation.

The Blue stack assertion must be:

```csharp
Assert.That(defender.Hand.Select(card => card.TopInstanceId),
    Does.Contain("blue-target-top"));
Assert.That(defender.Outside.Select(card => card.TopInstanceId),
    Does.Contain("blue-target-base"));
Assert.That(defender.FrontLine, Is.Empty);
```

- [ ] **Step 2: Run MatchCore tests and verify RED**

Expected: Blue and Yellow fail because generic Color currently sidelines only Red-style targets.

- [ ] **Step 3: Dispatch Color by one unambiguous card color**

Add a helper that returns false unless the current Trigger definition has exactly one color:

```csharp
private static bool TryCurrentColor(MatchState state, out UAColor color)
{
    CardState source = CurrentTriggerCard(state);
    if (source != null && source.TopDefinition.Colors.Count == 1)
    {
        color = source.TopDefinition.Colors[0];
        return true;
    }

    color = default;
    return false;
}
```

Use Red and Blue BP thresholds at session creation. Yellow offers all selectable opponent Front Line Characters.

- [ ] **Step 4: Apply target effects**

In target resolution:

```csharp
switch (color)
{
    case UAColor.Red:
        UAAttackEngine.Sideline(state, target);
        break;
    case UAColor.Blue:
        ReturnFieldCardToOwnerHand(state, target);
        break;
    case UAColor.Yellow:
        target.Orientation = CardOrientation.Rested;
        UAActivationEngine.PreventNextActivation(
            target, session.Id + ":prevent-active");
        break;
    default:
        return RuleResult.Reject(RejectReason.InvalidState);
}
```

`ReturnFieldCardToOwnerHand` removes the stack from its controller's line, calls `SplitRaidStack(CardZone.Hand)`, puts the top into its owner's hand, puts underlying/attached cards into their owners' `Outside`, and normalizes both lines.

- [ ] **Step 5: Run MatchCore tests and verify GREEN**

- [ ] **Step 6: Commit**

```powershell
git add -- 'Assets/Script/Network/Domain/Engine/UATriggerEngine.cs' 'Assets/Tests/EditMode/TriggerAndVictoryTests.cs'
git commit -m "feat: resolve colored removal triggers"
```

---

### Task 4: Purple and Green Trigger Plays

**Files:**
- Modify: `Assets/Script/Network/Domain/Engine/UAPlayEngine.cs`
- Modify: `Assets/Script/Network/Domain/Engine/UATriggerEngine.cs`
- Modify: `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`
- Test: `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`
- Test: `Assets/Tests/EditMode/EffectSessionTests.cs`

**Interfaces:**
- Produces: `UAPlayEngine.PlayCharacterFromEffect(...) : RuleResult`.
- Produces: `UATriggerEngine.TryResolveCompletedSession(MatchState, out RuleResult) : bool`.
- Produces: system rule IDs `system.trigger.color.purple`, `system.trigger.color.green`, and `system.trigger.color.replace.{front|energy}`.

- [ ] **Step 1: Write failing Purple/Green tests**

Add separate tests for:

- Purple selects only a purple Character already in `Outside`, AP=1, effective energy≤2.
- Purple excludes `Removed`, wrong color, AP≠1, energy>2, non-Character, and the current revealed Trigger card.
- Purple plays Active to Front Line and runs When Played.
- Green selects only legal hand cards and offers both Front/Energy options.
- Green plays Active to either selected line and runs When Played.
- A full destination requires selecting exactly one existing card from that line, sends it to `Removed`, and then enters atomically.
- Forged, stale, or wrong-line replacement tokens reject without mutation.

The Purple source-isolation assertion must inspect the host session values and prove the Trigger instance is absent before it ever leaves `RevealedLife`.

- [ ] **Step 2: Run MatchCore tests and verify RED**

Expected: no Purple/Green declarative sessions or play-by-effect operation exist.

- [ ] **Step 3: Add validated play-by-effect reuse in `UAPlayEngine`**

Add an internal operation with this exact contract:

```csharp
internal RuleResult PlayCharacterFromEffect(
    MatchState state,
    PlayerId actor,
    string instanceId,
    CardZone sourceZone,
    CardZone targetZone,
    string replacementInstanceId,
    CardOrientation orientation)
```

It must locate the standalone Character in exactly `sourceZone`, validate Front/Energy destination and capacity with the existing `CapacityPlan`, apply any full-line replacement through existing stack-aware removal, move the card without AP payment, assign `orientation`, normalize slots, and return `rules.OnPlayed(state, actor, card)`. It must reject before mutation when any condition fails.

- [ ] **Step 4: Open declarative Trigger choices**

Use `EffectChoiceRequest` with fixed eligible instance IDs. Purple opens one `ChooseCards("card", 1, 1, false, ...)` step. Green opens that card step plus:

```csharp
EffectChoiceStepDefinition.ChooseOption(
    "line", false, new[] { "front", "energy" })
```

If the resolved destination is full, open a second system session whose source is the selected Character and whose candidates are exactly the cards currently on that destination line.

- [ ] **Step 5: Route completed Trigger sessions**

Before card-specific resolution in `MatchCommandProcessor.ResolveCompletedEffect`, add:

```csharp
if (UATriggerEngine.TryResolveCompletedSession(
        state, out RuleResult triggerResult))
    return triggerResult;
```

`TryResolveCompletedSession` recognizes only the exact system rule IDs, consumes `CompletedEffectSession`, revalidates all card/color/AP/effective-energy/zone/line/replacement conditions, calls `PlayCharacterFromEffect`, and either waits for its When Played session or finishes the current Trigger and continues `ResolveUntilInput`.

- [ ] **Step 6: Resume after nested When Played completion**

After the card rule registry resolves a completed effect and leaves no pending/completed session, route an existing `PendingTriggerCheck` to:

```csharp
return UATriggerEngine.ResumeAfterNestedEffect(state);
```

The method finishes the current Trigger source exactly once, then calls `ResolveUntilInput`.

- [ ] **Step 7: Run MatchCore tests and verify GREEN**

- [ ] **Step 8: Commit**

```powershell
git add -- 'Assets/Script/Network/Domain/Engine/UAPlayEngine.cs' 'Assets/Script/Network/Domain/Engine/UATriggerEngine.cs' 'Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs' 'Assets/Tests/EditMode/TriggerAndVictoryTests.cs' 'Assets/Tests/EditMode/EffectSessionTests.cs'
git commit -m "feat: play characters from color triggers"
```

---

### Task 5: Raid Trigger Nested Effects

**Files:**
- Modify: `Assets/Script/Network/Domain/Engine/UATriggerEngine.cs`
- Test: `Assets/Tests/EditMode/TriggerAndVictoryTests.cs`

**Interfaces:**
- Consumes: `UAActivationEngine.TryActivate`, `UATriggerEngine.ResumeAfterNestedEffect`.
- Produces: Raid Trigger continuation through `EvaRedRuleRegistry.OnPlayed`.

- [ ] **Step 1: Write the failing Raid When Played test**

Register a test Raid card rule whose `OnPlayed` opens a serializable choice session. Resolve Raid Trigger and assert that the nested session is pending, the Raid stack is on the chosen field card, the original Trigger source is absent from `RevealedLife`, and `PendingTriggerCheck.CurrentTriggerInstanceId` is retained until the nested session finishes.

- [ ] **Step 2: Run MatchCore tests and verify RED**

Expected: Raid finishes immediately without calling `OnPlayed`.

- [ ] **Step 3: Invoke and suspend for When Played**

After the validated Raid mutation, use the shared activation helper and call:

```csharp
RuleResult played = EvaRedRuleRegistry.Shared.OnPlayed(
    state, check.DamagedPlayer, target);
if (!played.Accepted || state.PendingEffectSession != null)
    return played;
```

If no nested session opens, clear the current trigger marker, increment its index, and continue. If one opens, leave the marker intact so Task 4's resume seam finishes it later.

- [ ] **Step 4: Run MatchCore tests and verify GREEN**

- [ ] **Step 5: Commit**

```powershell
git add -- 'Assets/Script/Network/Domain/Engine/UATriggerEngine.cs' 'Assets/Tests/EditMode/TriggerAndVictoryTests.cs'
git commit -m "fix: resume trigger check after raid effects"
```

---

### Task 6: Real Attack-Chain and Network Regression

**Files:**
- Modify: `Assets/Script/Editor/Tests/UACardCatalogAdapterIntegrationTests.cs`
- Modify: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`
- Do not modify any file under `Assets/Script/Network/Presentation`, scenes, prefabs, or visual assets.

**Interfaces:**
- Consumes: public commands `DeclareAttackCommand`, `SelectLifeCardsCommand`, `OrderLifeTriggersCommand`, `ChooseCardsCommand`, and `ChooseOptionCommand`.
- Produces: regression proof that real catalog definitions reach and complete Trigger behavior after successful player damage.

- [ ] **Step 1: Add the real-catalog end-to-end failing test**

Adapt real yellow, purple, and red Color cards from `UACardDatabase`. For each representative case, construct an attack-phase match with that real definition in Life, declare an unblocked attack, select the life token, order the Trigger token, resolve its target choices, and assert the final zones/modifiers plus `AttackStep.None` and `PendingAttack == null` after Trigger Check completes.

Use production IDs already present in `ua_cards_unity.json`:

```csharp
const string YellowColor = "UA44BT/EVA-1-017R";
const string PurpleColor = "UA44BT/EVA-1-039SR";
const string RedColor = "UA44BT/EVA-1-075R";
```

- [ ] **Step 2: Run adapter integration tests and verify RED or missing coverage**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected before final implementation: at least the Yellow/Purple real-card cases fail on missing behavior. If Unity is already open on this project, do not launch competing batchmode processes; run after the project lock is released.

- [ ] **Step 3: Make only minimal integration corrections**

If the full-chain test exposes a catalog/domain mismatch, fix it in the catalog adapter or domain model. Do not add presentation fallbacks and do not duplicate Trigger rules in legacy `UAActionExecutor`.

- [ ] **Step 4: Run all EditMode tests and verify GREEN**

Expected: zero failures, with a fresh `TestResults-EditMode.xml` showing the new tests.

- [ ] **Step 5: Run relevant PlayMode transport/reconnect tests**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: zero failures. Confirm opaque sessions survive DTO round trips and reconnect without revealing hidden Hand/Life identities.

- [ ] **Step 6: Enforce the UI exclusion and inspect the diff**

Run:

```powershell
git diff --name-only main...HEAD
git diff --check
```

Expected: no paths under `Assets/Script/Network/Presentation`, no `.unity`, `.prefab`, font, image, or other UI asset changes; `git diff --check` prints nothing.

- [ ] **Step 7: Commit**

```powershell
git add -- 'Assets/Script/Editor/Tests/UACardCatalogAdapterIntegrationTests.cs' 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs'
git commit -m "test: cover life triggers through real attacks"
```

---

## Final Verification

- [ ] Run all focused EditMode and Networking PlayMode tests with no competing Unity project lock.
- [ ] Confirm every new test was observed failing for the intended missing behavior before implementation.
- [ ] Confirm `git status --short` contains no generated reports, logs, imported assets, scenes, prefabs, or UI changes.
- [ ] Confirm the full diff contains no runtime Japanese-text parsing and no second Trigger engine.
- [ ] Confirm Purple's source Trigger remains in `RevealedLife` and cannot appear in its own candidate set.
- [ ] Confirm all official facts used by tests link back to `docs/research/2026-09-08-union-arena-trigger-rules.md`.
