# Starred Card and Trigger Arbitration Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make trailing-star alternate printings share their base card rules and ensure an Active Trigger target panel appears after life-damage animation without leaving the attacking player stuck on Attack End.

**Architecture:** Preserve complete printed card IDs everywhere except the single shared EVA rule lookup, which falls back from trailing-star IDs to the unstarred printing. In presentation, separate “this snapshot still belongs to the current life-trigger flow” from “this particular panel should be delayed,” so the immediate trigger-confirmation dialog can transition into a deferred Active Trigger target without losing the animation completion callback.

**Tech Stack:** Unity 6.3, C# 9, NUnit EditMode tests, Unity Test Framework PlayMode tests.

## Global Constraints

- Keep the complete printed `CardId`, including trailing `★`, in definitions, snapshots, and artwork lookup.
- Strip only trailing `★` characters for rule fallback; do not strip `R`, `SR`, or other rarity text.
- Active Trigger is actionable only for its session owner; the other player waits for the preserved Attack End queue.
- Do not add timeouts, automatic cancellation, client-side state mutation, new dependencies, or unrelated refactors.
- Preserve all unrelated uncommitted workspace changes.

---

## File Map

- `Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs`: owns the shared exact-then-unstarred rule resolution policy.
- `Assets/Tests/EditMode/EvaRules069To085Tests.cs`: proves starred EVA-085 retains its printed identity and opens the normal When Played session.
- `Assets/Script/Network/Presentation/UABattlePresenter.cs`: owns animation/panel arbitration across successive authoritative snapshots.
- `Assets/Tests/EditMode/AttackResolutionTests.cs`: locks the authoritative Player 0 Trigger → Player 1 Attack End ordering.
- `Assets/Tests/PlayMode/UACombatAnimationTests.cs`: reproduces the life-choice → activation confirmation → Active Trigger target transition while damage animation is running.

### Task 1: Resolve starred printings through the shared EVA rule registry

**Files:**
- Modify: `Assets/Tests/EditMode/EvaRules069To085Tests.cs:11-17,657-685,940-949`
- Modify: `Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs:267-276`

**Interfaces:**
- Consumes: `EvaRedRuleRegistry.TryGetRule(string exactCardId, out EvaRedCardRule rule)` and `EvaRedRuleRegistry.HasCoverage(string exactCardId)`.
- Produces: exact lookup first, then a one-way fallback from `...R★`/`...R★★` to `...R`; `CardDefinition.CardId` remains unchanged.

- [ ] **Step 1: Write the failing starred EVA-085 When Played test**

Add the constant and test to `EvaRules069To085Tests`:

```csharp
private const string StarredEva085 = "UA44BT/EVA-1-085R★";

[Test]
public void StarredEva085UsesBaseWhenPlayedRuleWithoutChangingPrintedId()
{
    MatchState state = CreateMainState();
    PlayerMatchState player = state.Player(0);
    AddRedEnergy(player, 3);
    CardDefinition baseDefinition =
        EvaRedFixture.CreateDeck().Catalog[Eva085];
    var starredDefinition = new CardDefinition(
        StarredEva085,
        baseDefinition.CardType,
        baseDefinition.BP,
        baseDefinition.APConsumption,
        baseDefinition.EnergyRequirement,
        baseDefinition.GeneratedEnergy,
        baseDefinition.Traits,
        baseDefinition.Body,
        baseDefinition.Trigger,
        baseDefinition.TriggerEffect,
        baseDefinition.Keywords,
        baseDefinition.Name,
        baseDefinition.RaidRequirement,
        baseDefinition.ImpactDamage,
        baseDefinition.DirectDamage);
    var source = new CardState("starred-085", starredDefinition,
        player.Id, CardZone.Hand);
    player.Hand.Add(source);

    CommandResult result = Process(state, 0, "starred-085-play",
        new PlayCharacterCommand(source.TopInstanceId,
            CardZone.FrontLine));

    Assert.That(result.Accepted, Is.True);
    Assert.That(state.PendingEffectSession, Is.Not.Null);
    Assert.That(state.PendingEffectSession.RuleId,
        Is.EqualTo("eva.085.on-play.option"));
    Assert.That(player.FrontLine.Single().TopDefinition.CardId,
        Is.EqualTo(StarredEva085));
}
```

- [ ] **Step 2: Run the EditMode assembly and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: FAIL only because `state.PendingEffectSession` is null for `UA44BT/EVA-1-085R★`; the play command itself remains accepted.

- [ ] **Step 3: Implement exact-then-trailing-star lookup**

Replace the two public lookup methods in `EvaRedRuleRegistry`:

```csharp
public bool TryGetRule(string exactCardId, out EvaRedCardRule rule)
{
    string cardId = exactCardId ?? string.Empty;
    if (rules.TryGetValue(cardId, out rule))
    {
        return true;
    }

    string basePrintingId = cardId.TrimEnd('★');
    return basePrintingId.Length != cardId.Length &&
        rules.TryGetValue(basePrintingId, out rule);
}

public bool HasCoverage(string exactCardId)
{
    return TryGetRule(exactCardId, out _);
}
```

This is intentionally one-way: a registry rule explicitly keyed by a starred printing does not make its unstarred ID resolve.

- [ ] **Step 4: Run the EditMode assembly and verify GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: PASS, including the existing assertion that `UA44BT/EVA-1-080SR` does not resolve the explicitly starred `UA44BT/EVA-1-080SR★` rule.

- [ ] **Step 5: Commit Task 1**

```powershell
git add -- 'Assets/Tests/EditMode/EvaRules069To085Tests.cs' 'Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs'
git commit -m "fix: resolve starred printings through base rules"
```

### Task 2: Preserve trigger deferral across confirmation and Active Target snapshots

**Files:**
- Modify: `Assets/Tests/EditMode/AttackResolutionTests.cs:766-833,2467-2511,2657-2709`
- Modify: `Assets/Tests/PlayMode/UACombatAnimationTests.cs:3350-3439,3434-3715`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs:450-455,610-620`

**Interfaces:**
- Consumes: `PlayerSnapshot.PendingTriggerCheck`, `PlayerSnapshot.PendingEffectSession`, `UATriggerEngine.LifeCardSidelineRuleId`, and `UATriggerEngine.LifeTriggerActivationRuleId`.
- Produces: `IsLifeTriggerFlow(PlayerSnapshot)` and `ShouldDeferLifeTriggerPanel(PlayerSnapshot)`; the existing deferred sequence is retained through immediate confirmation and releases the latest Active Trigger target panel when animation completes.

- [ ] **Step 1: Lock the authoritative cross-player ordering**

Add this characterization test to `AttackResolutionTests`:

```csharp
[Test]
public void ActiveTriggerFinishesBeforeOpposingAttackEndDecisionOpens()
{
    var rule = new AttackEndProbeRule();
    var registry = new EvaRedRuleRegistry(
        new EvaRedCardRule[] { rule });
    var commandProcessor = new MatchCommandProcessor(registry);
    MatchState state = CreateAttackMatch();
    state.ActivePlayer = new PlayerId(1);
    ReplaceLifeWithTrigger(state, 0, TriggerKind.Active);
    CardState target = AddFrontCharacter(
        state, 0, "active-trigger-target", 1000);
    state.Player(0).FrontLine.Remove(target);
    target.Zone = CardZone.EnergyLine;
    target.Slot = 0;
    state.Player(0).EnergyLine.Add(target);
    CardState attacker = AddFrontCharacter(state, 1,
        "attack-end-attacker", 3000,
        cardId: AttackEndProbeRule.ProbeCardId);

    Assert.That(Process(commandProcessor, state, new PlayerId(1),
        "cross-player-attack",
        new DeclareAttackCommand(attacker.TopInstanceId)).Accepted, Is.True);
    EffectSessionState life = state.PendingEffectSession;
    Assert.That(Process(commandProcessor, state, new PlayerId(1),
        "cross-player-life", new SelectLifeCardsCommand(life.Id,
            new[] { life.CandidateTokens.Single() })).Accepted, Is.True);
    EffectSessionState choose = state.PendingEffectSession;
    Assert.That(Process(commandProcessor, state, new PlayerId(0),
        "cross-player-choose", new ChooseCardsCommand(choose.Id,
            new[] { choose.CandidateTokens.Single() })).Accepted, Is.True);
    EffectSessionState confirm = state.PendingEffectSession;
    Assert.That(Process(commandProcessor, state, new PlayerId(0),
        "cross-player-confirm", new ChooseOptionCommand(confirm.Id,
            confirm.CandidateTokens.Single())).Accepted, Is.True);

    EffectSessionState active = state.PendingEffectSession;
    Assert.That(active.Kind,
        Is.EqualTo(EffectSessionKind.ActiveTriggerTarget));
    Assert.That(active.Owner, Is.EqualTo(new PlayerId(0)));
    Assert.That(state.PendingAttackEndQueue, Is.Null);

    Assert.That(Process(commandProcessor, state, new PlayerId(0),
        "cross-player-active", new ResolveTriggerTargetCommand(active.Id,
            active.TokenFor(target.TopInstanceId))).Accepted, Is.True);

    Assert.That(state.PendingAttackEndQueue, Is.Not.Null);
    Assert.That(state.PendingEffectSession.RuleId,
        Is.EqualTo(UAAttackEndEngine.ActivationRuleId));
    Assert.That(state.PendingEffectSession.Owner,
        Is.EqualTo(new PlayerId(1)));
}
```

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: PASS. This proves the authoritative engine already waits for Player 0 and resumes Player 1's Attack End queue only after target resolution; the remaining defect is presentation arbitration.

- [ ] **Step 2: Add a failing PlayMode transition test**

Add this test beside the existing deferred-life-trigger tests:

```csharp
[UnityTest]
public IEnumerator ActiveTriggerTargetWaitsForDamageAnimationAfterConfirmation()
{
    return CheckDeferredLifeTrigger(
        confirmationRuleId: UATriggerEngine.LifeTriggerActivationRuleId,
        targetRuleId: nameof(EffectSessionKind.ActiveTriggerTarget));
}
```

Add `string targetRuleId = null` to the end of `CheckDeferredLifeTrigger` parameters. In its `confirmationRuleId != null` branch, immediately after the existing confirmation assertions, add:

```csharp
if (targetRuleId != null)
{
    var target = new EffectSessionSnapshot("active-trigger-target",
        targetRuleId, "life-card", new PlayerId(1), 0,
        "legacy", EffectChoiceKind.Cards, 1, 1, false,
        null, new[]
        {
            new EffectSessionCandidateSnapshot(
                "friendly-target", "DEF/friendly", "Friendly")
        });
    PlayerSnapshot targetSnapshot = Snapshot(revision++,
        Player(0, front: Zone(attacker)),
        Player(1, revealed: Zone(revealedCard)), attack,
        AttackStep.TriggerCheck, selectedTrigger, target);

    presenter.ApplySnapshot(targetSnapshot);

    Assert.That(optionView.IsOpen, Is.False,
        "The consumed activation confirmation must close.");
    Assert.That(cardView.IsOpen, Is.False,
        "The target Panel must remain behind the active damage sequence.");
    float targetDeadline = Time.realtimeSinceStartup + 5f;
    while (controller.IsPlaying &&
        Time.realtimeSinceStartup < targetDeadline)
        yield return null;
    Assert.That(controller.IsPlaying, Is.False);
    Assert.That(cardView.IsOpen, Is.True,
        "Animation completion must present the latest Active Trigger target.");
    Assert.That(cardView.Request.SessionId, Is.EqualTo(target.Id));
    Assert.That(cardView.InteractionEnabled, Is.True);
    yield break;
}
```

Keep the existing confirmation-only assertions and `yield break` after this new conditional.

- [ ] **Step 3: Run the PlayMode assembly and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: FAIL at “The target Panel must remain behind the active damage sequence.” The current code clears `deferredTriggerSequence` when the activation-confirmation snapshot arrives, so the target panel is opened under the combat overlay and cannot be restored authoritatively at animation completion.

- [ ] **Step 4: Split flow retention from panel-delay policy**

In `UABattlePresenter.ApplySnapshot`, replace the current life-trigger checks with:

```csharp
if (!IsLifeTriggerFlow(snapshot))
    deferredTriggerSequence = null;
bool deferTriggerPanel = !recovery &&
    ShouldDeferLifeTriggerPanel(snapshot) &&
    (startsLifeDamageAnimation || deferredTriggerSequence != null);
if (startsLifeDamageAnimation && deferTriggerPanel)
    deferredTriggerSequence = preparedAnimation;
```

Replace `IsLifeTriggerSession` with these two helpers:

```csharp
private static bool IsLifeTriggerFlow(PlayerSnapshot snapshot)
{
    return snapshot?.PendingTriggerCheck != null &&
        snapshot.PendingEffectSession != null;
}

private static bool ShouldDeferLifeTriggerPanel(PlayerSnapshot snapshot)
{
    if (!IsLifeTriggerFlow(snapshot))
        return false;

    string ruleId = snapshot.PendingEffectSession.RuleId;
    return ruleId != UATriggerEngine.LifeCardSidelineRuleId &&
        ruleId != UATriggerEngine.LifeTriggerActivationRuleId;
}
```

This preserves the running sequence while the yes/no confirmation opens immediately, then defers the next target-selection panel and replays only the latest authoritative session after animation.

- [ ] **Step 5: Run the PlayMode assembly and verify GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: PASS. Existing confirmation tests must continue to prove that the yes/no panel opens immediately, while the new Active Trigger target test proves the target panel opens exactly after animation.

- [ ] **Step 6: Confirm the existing Attack End ownership regression remains green**

Inspect the same PlayMode result for `AttackEndActivationUsesEnglishYesNoAndRecovers`. It must pass its assertion that changing the session owner away from the local player closes the Attack End dialog. No additional presenter state or timeout is added.

- [ ] **Step 7: Commit Task 2**

```powershell
git add -- 'Assets/Tests/EditMode/AttackResolutionTests.cs' 'Assets/Tests/PlayMode/UACombatAnimationTests.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs'
git commit -m "fix: defer active trigger target through damage animation"
```

### Task 3: Final verification

**Files:**
- Verify only; no new source files.

**Interfaces:**
- Consumes: the Task 1 rule lookup and Task 2 presentation arbitration.
- Produces: fresh Unity test evidence for both affected assemblies and a clean targeted diff.

- [ ] **Step 1: Run both relevant Unity suites from a clean test result state**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: both commands exit `0`; each reports zero failed tests.

- [ ] **Step 2: Verify scope and accidental instrumentation**

```powershell
git diff --check HEAD~2..HEAD
rg -n '\[DEBUG-[^]]+\]' 'Assets/Script/Network' 'Assets/Tests'
git status --short
```

Expected: `git diff --check` exits `0`; the debug-prefix search returns no matches; only pre-existing unrelated workspace changes remain unstaged.

- [ ] **Step 3: Record the root causes in the completion report**

Report exactly:

```text
Starred printings retained their distinct CardId but the shared rule registry only performed exact lookup, so EVA-085★ skipped its When Played rule.
The life-trigger confirmation snapshot cleared the running damage sequence's deferred-trigger marker; the following Active Trigger target panel therefore opened under the animation overlay and was not re-presented by the completion callback.
```
