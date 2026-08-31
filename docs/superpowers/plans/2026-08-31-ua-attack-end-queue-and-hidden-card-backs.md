# Union Arena Attack End Queue and Hidden Card Backs Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a Host-authoritative Attack End trigger queue across both players' Front and Energy Lines, return automatically to an actionable Attack Phase when the queue finishes, render unresolved authoritative candidates with the configured sleeve, and document the complete match phase flow in Chinese.

**Architecture:** Add a serializable `AttackEndQueueState` owned by `MatchState` and a focused `UAAttackEndEngine` that freezes eligible public sources, opens existing effect sessions for source ordering and activation confirmation, resumes after nested effects, and clears the completed attack. Reuse existing effect choice commands and transport rather than inventing client-authored trigger state; expose only public source cards in snapshots. Presentation recognizes the system activation session and renders an English Yes/No dialog, while unresolved card candidates use a serialized sleeve Sprite.

**Tech Stack:** Unity 6000.3.9f1, C#, NUnit EditMode/PlayMode tests, Netcode DTO mapping, Unity UI/TMP, YAML-prefab Sprite references, Markdown.

## Global Constraints

- Keep the Host authoritative; clients only submit opaque choice tokens and Yes/No decisions.
- Scan both players' Front Line and Energy Line at the Attack End timing point.
- Process the attacking player's sources before the defending player's sources; each owner chooses the order of their own simultaneous sources.
- Freeze eligible sources at the timing point; cards entering later do not join the batch.
- Every source uses English `Attack End Effect` / `Activate this effect?` / `Yes` / `No` confirmation copy.
- Finish one nested effect completely before continuing the Attack End queue.
- When no source remains, clear the single attack, set `AttackStep.None`, and keep `UAPhase.Attack` so another attack remains possible.
- Any authoritative candidate without resolvable face art uses `Assets/Resources/UA-Cards/sleeve/Screenshot 2026-06-08 155226.png` and shows no `Unknown card` fallback.
- Preserve all unrelated phase, block, Impact, Trigger, scene-layout, remote-card-art, and card-data behavior.
- Add root-level `phase.md` in Chinese and describe player-visible phases, not internal enum steps as separate phases.

---

## File Structure

- `Assets/Script/Network/Domain/Model/MatchState.cs`: owns cloneable/committable Attack End queue state.
- `Assets/Script/Network/Domain/Engine/UAAttackEndEngine.cs`: freezes, orders, confirms, resumes, and completes Attack End triggers.
- `Assets/Script/Network/Domain/Engine/UAAttackEngine.cs`: hands completed attacks to `UAAttackEndEngine` and blocks new attacks until queue completion.
- `Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs`: discovers eligible Attack End rules and invokes the selected source.
- `Assets/Script/Network/Domain/Effects/EvaRulesStarterAndPromo.cs`: declares EVA-1-079 eligibility explicitly.
- `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`: routes completed system effect sessions back to the queue.
- `Assets/Script/Network/Domain/Snapshots/PlayerSnapshot.cs`: public Attack End queue snapshot contract.
- `Assets/Script/Network/Domain/Snapshots/PlayerSnapshotBuilder.cs`: builds public source snapshots without hidden identity leakage.
- `Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs`: validates the public queue projection.
- `Assets/Script/Network/Transport/NetworkDtos.cs`: transport DTO for the new snapshot state.
- `Assets/Script/Network/Transport/NetworkDtoMapper.cs`: DTO round trip and validation.
- `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`: system Attack End Yes/No presentation and recovery.
- `Assets/Script/Network/Presentation/UABattlePresenter.cs`: player-visible `Attack Phase` status.
- `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`: identifies unresolved authoritative candidates without inventing a definition label.
- `Assets/Script/Battle/UA/UACardSelectionOptionUI.cs`: displays serialized sleeve Sprite for unresolved candidates.
- `Assets/Prefab/CardPrefab Option.prefab`: serialized sleeve Sprite reference.
- `Assets/Tests/EditMode/AttackResolutionTests.cs`: queue lifecycle and repeat-attack domain coverage.
- `Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs`: EVA-1-079 Attack End eligibility/activation regression.
- `Assets/Tests/EditMode/MatchCommandProcessorTests.cs`: system-session transaction and rejection coverage.
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`: status, dialog, sleeve, and recovery presentation coverage.
- `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`: queue snapshot transport coverage.
- `Assets/Tests/PlayMode/UAReconnectTests.cs`: pending selection/confirmation recovery coverage.
- `phase.md`: complete Chinese match phase reference.

---

### Task 1: Model a Frozen Attack End Queue and Rule Eligibility

**Files:**
- Modify: `Assets/Script/Network/Domain/Model/MatchState.cs`
- Modify: `Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs`
- Modify: `Assets/Script/Network/Domain/Effects/EvaRulesStarterAndPromo.cs`
- Test: `Assets/Tests/EditMode/AttackResolutionTests.cs`
- Test: `Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs`

**Interfaces:**
- Produces: `AttackEndQueueState`, `AttackEndSourceState`, `MatchState.PendingAttackEndQueue`.
- Produces: `EvaRedCardRule.CanTriggerAtAttackEnd(MatchState, CardState, PendingAttackState) : bool`.
- Produces: `EvaRedRuleRegistry.FindAttackEndSources(MatchState, PendingAttackState) : IReadOnlyList<AttackEndSourceState>`.
- Produces: `EvaRedRuleRegistry.ActivateAttackEnd(MatchState, string) : RuleResult`.

- [ ] **Step 1: Write failing model and discovery tests**

Add tests that place registered test cards in both players' Front/Energy Lines and assert frozen discovery order groups attacker-owned sources before defender-owned sources while preserving field slot order:

```csharp
[Test]
public void AttackEndDiscoveryScansBothPlayersFrontAndEnergyLines()
{
    MatchState state = StateReadyForAttackEnd();
    AddAttackEndCard(state.Player(0).FrontLine, "p0-front", 0);
    AddAttackEndCard(state.Player(0).EnergyLine, "p0-energy", 0);
    AddAttackEndCard(state.Player(1).FrontLine, "p1-front", 0);
    AddAttackEndCard(state.Player(1).EnergyLine, "p1-energy", 0);

    IReadOnlyList<AttackEndSourceState> sources =
        registry.FindAttackEndSources(state, state.PendingAttack);

    Assert.That(sources.Select(item => item.SourceInstanceId),
        Is.EqualTo(new[]
        {
            "p0-front", "p0-energy", "p1-front", "p1-energy"
        }));
}
```

Add clone/commit tests proving queue lists and current source are deep-copied, not aliased. Add an EVA-1-079 test asserting it is eligible only while its face-down attachment condition can open the existing return effect.

- [ ] **Step 2: Run focused EditMode tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests' -TestFilter 'FYP.UA.MatchCore.Tests.AttackResolutionTests;FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests'
```

Expected: FAIL because `AttackEndQueueState`, `PendingAttackEndQueue`, and discovery APIs do not exist.

- [ ] **Step 3: Add queue state and explicit rule eligibility**

Append focused domain types in `MatchState.cs`:

```csharp
public sealed class AttackEndSourceState
{
    internal AttackEndSourceState(string sourceInstanceId, PlayerId owner)
    {
        SourceInstanceId = sourceInstanceId ?? throw new ArgumentNullException(
            nameof(sourceInstanceId));
        Owner = owner;
    }

    public string SourceInstanceId { get; }
    public PlayerId Owner { get; }
}

public sealed class AttackEndQueueState
{
    private readonly List<AttackEndSourceState> remainingSources;

    internal AttackEndQueueState(PlayerId attackingPlayer,
        PlayerId defendingPlayer, IEnumerable<AttackEndSourceState> sources)
    {
        AttackingPlayer = attackingPlayer;
        DefendingPlayer = defendingPlayer;
        remainingSources = sources.ToList();
    }

    public PlayerId AttackingPlayer { get; }
    public PlayerId DefendingPlayer { get; }
    public IReadOnlyList<AttackEndSourceState> RemainingSources =>
        remainingSources;
    public string CurrentSourceInstanceId { get; internal set; }

    internal AttackEndQueueState DeepClone() => new(
        AttackingPlayer, DefendingPlayer,
        remainingSources.Select(item => new AttackEndSourceState(
            item.SourceInstanceId, item.Owner)))
    {
        CurrentSourceInstanceId = CurrentSourceInstanceId
    };
}
```

Wire `PendingAttackEndQueue` through `DeepClone` and `CommitFrom`. Replace the single `PendingAttackEndEffectInstanceId` path only after all references migrate in later tasks; do not leave two active authorities.

Add the virtual rule predicate and registry discovery:

```csharp
internal virtual bool CanTriggerAtAttackEnd(
    MatchState state, CardState source, PendingAttackState attack) => false;

internal IReadOnlyList<AttackEndSourceState> FindAttackEndSources(
    MatchState state, PendingAttackState attack) =>
    new[] { attack.AttackingPlayer, attack.DefendingPlayer }
        .SelectMany(owner => state.Player(owner).FrontLine
            .Concat(state.Player(owner).EnergyLine)
            .Where(card => TryGetRule(card.TopDefinition.CardId,
                out EvaRedCardRule rule) &&
                rule.CanTriggerAtAttackEnd(state, card, attack))
            .Select(card => new AttackEndSourceState(
                card.TopInstanceId, owner)))
        .ToArray();
```

EVA-1-079 overrides the predicate with `source.FaceDownCards.Count > 0`; keep its existing `OnAttackEnd` effect body unchanged.

- [ ] **Step 4: Run focused tests and verify GREEN**

Run the Step 2 command. Expected: all selected tests PASS.

- [ ] **Step 5: Commit Task 1**

```powershell
git add -- 'Assets/Script/Network/Domain/Model/MatchState.cs' 'Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs' 'Assets/Script/Network/Domain/Effects/EvaRulesStarterAndPromo.cs' 'Assets/Tests/EditMode/AttackResolutionTests.cs' 'Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs'
git commit -m "feat: model attack end trigger sources"
```

---

### Task 2: Drive Ordering, Confirmation, Nested Effects, and Attack Cleanup

**Files:**
- Create: `Assets/Script/Network/Domain/Engine/UAAttackEndEngine.cs`
- Modify: `Assets/Script/Network/Domain/Model/MatchState.cs`
- Modify: `Assets/Script/Network/Domain/Engine/UAAttackEngine.cs`
- Modify: `Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs`
- Modify: `Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs`
- Modify: `Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs`
- Test: `Assets/Tests/EditMode/AttackResolutionTests.cs`
- Test: `Assets/Tests/EditMode/MatchCommandProcessorTests.cs`

**Interfaces:**
- Consumes: `AttackEndQueueState`, registry discovery and activation from Task 1.
- Produces: `UAAttackEndEngine.Begin(MatchState) : RuleResult`.
- Produces: `UAAttackEndEngine.Resume(MatchState) : RuleResult`.
- Produces: `UAAttackEndEngine.TryResolveSystemSession(MatchState, out RuleResult) : bool`.
- Produces constants `SourceSelectionRuleId = "system.attack-end.source"` and `ActivationRuleId = "system.attack-end.activation"`.

- [ ] **Step 1: Write failing lifecycle tests**

Cover these independent behaviors:

```csharp
[Test]
public void NoAttackEndSourcesReturnsToActionableAttackPhase()
{
    MatchState state = StateReadyForAttackEnd();
    attackEnd.Begin(state);

    Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
    Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
    Assert.That(state.PendingAttack, Is.Null);
    Assert.That(state.PendingAttackEndQueue, Is.Null);
}

[Test]
public void SameOwnerChoosesSourceBeforeActivationConfirmation()
{
    MatchState state = StateWithAttackEndSources(
        ("first", 0), ("second", 0));
    attackEnd.Begin(state);

    Assert.That(state.PendingEffectSession.RuleId,
        Is.EqualTo(UAAttackEndEngine.SourceSelectionRuleId));
    Assert.That(state.PendingEffectSession.Owner, Is.EqualTo(new PlayerId(0)));
}

[Test]
public void DefenderSourcesWaitUntilAttackerSourcesFinish()
{
    MatchState state = StateWithAttackEndSources(
        ("attacker-owner", 0), ("defender-owner", 1));
    attackEnd.Begin(state);
    ResolveActivation(state, yes: false);

    Assert.That(state.PendingEffectSession.Owner, Is.EqualTo(new PlayerId(1)));
}
```

Also test: Yes activates exactly once; No skips; an activated nested effect blocks queue progress; completing/cancelling the nested effect resumes; a frozen source that left both lines is skipped; a card entering later is absent; queue completion permits a second `DeclareAttack`; `AdvancePhase` rejects while the queue or system session is pending.

- [ ] **Step 2: Run focused tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests' -TestFilter 'FYP.UA.MatchCore.Tests.AttackResolutionTests;FYP.UA.MatchCore.Tests.MatchCommandProcessorTests'
```

Expected: FAIL because `UAAttackEndEngine` and system sessions do not exist and completed attacks remain at `AttackEnd`.

- [ ] **Step 3: Implement the focused queue engine**

Create `UAAttackEndEngine` with one continuation loop:

```csharp
internal sealed class UAAttackEndEngine
{
    internal const string SourceSelectionRuleId =
        "system.attack-end.source";
    internal const string ActivationRuleId =
        "system.attack-end.activation";

    private readonly EvaRedRuleRegistry rules;

    internal UAAttackEndEngine(EvaRedRuleRegistry rules) =>
        this.rules = rules ?? throw new ArgumentNullException(nameof(rules));

    internal RuleResult Begin(MatchState state)
    {
        PendingAttackState attack = state.PendingAttack;
        state.AttackStep = AttackStep.AttackEnd;
        state.PendingAttackEndQueue = new AttackEndQueueState(
            attack.AttackingPlayer, attack.DefendingPlayer,
            rules.FindAttackEndSources(state, attack));
        return Resume(state);
    }

    internal RuleResult Resume(MatchState state)
    {
        while (state.PendingAttackEndQueue != null &&
               state.PendingEffectSession == null &&
               state.CompletedEffectSession == null)
        {
            SkipInvalidFrozenSources(state);
            IReadOnlyList<AttackEndSourceState> currentOwner =
                CurrentOwnerSources(state.PendingAttackEndQueue);
            if (currentOwner.Count == 0)
            {
                CompleteAttack(state);
                return RuleResult.Accept();
            }
            if (currentOwner.Count > 1)
                return OpenSourceSelection(state, currentOwner);
            state.PendingAttackEndQueue.CurrentSourceInstanceId =
                currentOwner[0].SourceInstanceId;
            return OpenActivationConfirmation(state, currentOwner[0]);
        }
        return RuleResult.Accept();
    }
}
```

Use `EffectChoiceRequest` for both system sessions:

- source selection: `ChooseCards("source", 1, 1, false, FixedInstances(ids))`;
- activation: `ChooseOption("activate", true, new[] { "yes" })`.

Cancellation of the optional activation session is No. Completion with the `yes` selection removes the source from the remaining set before calling `rules.ActivateAttackEnd`; cancellation removes it and resumes. Remove-before-activate prevents duplicate execution after retries. Keep the queue paused while the invoked card creates a nested effect session.

`CompleteAttack` must be exact:

```csharp
private static void CompleteAttack(MatchState state)
{
    state.PendingAttackEndQueue = null;
    state.PendingAttack = null;
    state.PendingTriggerCheck = null;
    state.AttackStep = AttackStep.None;
}
```

- [ ] **Step 4: Integrate completed effect sessions transactionally**

Change `MatchCommandProcessor.ResolveCompletedEffect` to give the system queue first refusal, then card rules, then resume the queue only when neither a pending nor completed effect remains:

```csharp
private RuleResult ResolveCompletedEffect(MatchState state)
{
    if (attackEndEngine.TryResolveSystemSession(state, out RuleResult system))
        return system;

    RuleResult result = rules.ResolveCompletedEffect(state);
    if (!result.Accepted || state.CompletedEffectSession != null ||
        state.PendingEffectSession != null)
        return result;

    if (state.PendingAttackEndQueue != null)
        return attackEndEngine.Resume(state);
    return attackEngine.AdvancePendingAttack(state);
}
```

Keep the static `UAAttackEngine.FinishAttack` entry used by `UATriggerEngine` as the timing marker, then make `ResolvePostAttackEffectsIfReady` drain deferred sidelined effects and call `attackEndEngine.Begin(state)` exactly once when no queue exists. Remove the old single-source `PendingAttackEndEffectInstanceId` authority, update clone/commit and invariants, and make `UAPhaseEngine.Advance` reject while the queue or one of its sessions remains pending.

- [ ] **Step 5: Run focused tests and verify GREEN**

Run the Step 2 command. Expected: all selected tests PASS with no duplicate activation or state pollution.

- [ ] **Step 6: Commit Task 2**

```powershell
git add -- 'Assets/Script/Network/Domain/Engine/UAAttackEndEngine.cs' 'Assets/Script/Network/Domain/Model/MatchState.cs' 'Assets/Script/Network/Domain/Engine/UAAttackEngine.cs' 'Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs' 'Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs' 'Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs' 'Assets/Tests/EditMode/AttackResolutionTests.cs' 'Assets/Tests/EditMode/MatchCommandProcessorTests.cs'
git commit -m "feat: resolve authoritative attack end queue"
```

---

### Task 3: Snapshot, Privacy, DTO, Hash, and Reconnect the Queue

**Files:**
- Modify: `Assets/Script/Network/Domain/Snapshots/PlayerSnapshot.cs`
- Modify: `Assets/Script/Network/Domain/Snapshots/PlayerSnapshotBuilder.cs`
- Modify: `Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs`
- Modify: `Assets/Script/Network/Transport/NetworkDtos.cs`
- Modify: `Assets/Script/Network/Transport/NetworkDtoMapper.cs`
- Modify: `Assets/Tests/EditMode/MatchCommandProcessorTests.cs`
- Modify: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`
- Modify: `Assets/Tests/PlayMode/UAReconnectTests.cs`

**Interfaces:**
- Consumes: `MatchState.PendingAttackEndQueue` from Task 1.
- Produces: `AttackEndQueueSnapshot` with `Owner`, `CurrentSourceInstanceId`, and public `CandidateInstanceIds`.
- Produces: `AttackEndQueueDto` with the same public fields.

- [ ] **Step 1: Write failing projection and recovery tests**

Add a DTO round-trip test:

```csharp
[Test]
public void AttackEndQueueRoundTripsWithPublicSourcesAndCurrentOwner()
{
    PlayerSnapshot source = SnapshotWithAttackEndQueue(
        owner: new PlayerId(1), candidates: new[] { "field-a", "field-b" },
        current: "field-a");

    PlayerSnapshot restored = RoundTrip(source);

    Assert.That(restored.PendingAttackEnd.Owner,
        Is.EqualTo(new PlayerId(1)));
    Assert.That(restored.PendingAttackEnd.CandidateInstanceIds,
        Is.EqualTo(new[] { "field-a", "field-b" }));
    Assert.That(restored.PendingAttackEnd.CurrentSourceInstanceId,
        Is.EqualTo("field-a"));
}
```

Add tests proving candidates resolve only to public Front/Energy cards, no hidden hand/Life identity appears, malformed/duplicate DTO candidates are rejected, snapshot hashing changes when queue progress changes, and reconnect restores source selection or activation confirmation without reactivating a processed source.

- [ ] **Step 2: Run networking tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.NetworkDtoRoundTripTests;FYP.UA.Networking.Tests.UAReconnectTests'
```

Expected: FAIL because `PendingAttackEnd` is not in snapshots or DTOs.

- [ ] **Step 3: Add public snapshot and DTO contracts**

Add immutable contracts:

```csharp
public sealed class AttackEndQueueSnapshot
{
    internal AttackEndQueueSnapshot(PlayerId owner,
        IEnumerable<string> candidateInstanceIds,
        string currentSourceInstanceId)
    {
        Owner = owner;
        CandidateInstanceIds = new ReadOnlyCollection<string>(
            candidateInstanceIds.ToArray());
        CurrentSourceInstanceId = currentSourceInstanceId;
    }

    public PlayerId Owner { get; }
    public IReadOnlyList<string> CandidateInstanceIds { get; }
    public string CurrentSourceInstanceId { get; }
}
```

Builder logic must project only the current owner's remaining public sources. Validate every instance against that owner's Front/Energy snapshots. Add matching DTO fields, mapper methods, duplicate/nonempty checks, and privacy scanner assertions. Include the new snapshot fields in the deterministic state/snapshot serialization used by reconnect hashing.

- [ ] **Step 4: Run tests and verify GREEN**

Run Step 2 plus:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests' -TestFilter 'FYP.UA.MatchCore.Tests.MatchCommandProcessorTests'
```

Expected: all selected tests PASS.

- [ ] **Step 5: Commit Task 3**

```powershell
git add -- 'Assets/Script/Network/Domain/Snapshots/PlayerSnapshot.cs' 'Assets/Script/Network/Domain/Snapshots/PlayerSnapshotBuilder.cs' 'Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs' 'Assets/Script/Network/Transport/NetworkDtos.cs' 'Assets/Script/Network/Transport/NetworkDtoMapper.cs' 'Assets/Tests/EditMode/MatchCommandProcessorTests.cs' 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs' 'Assets/Tests/PlayMode/UAReconnectTests.cs'
git commit -m "feat: replicate attack end queue state"
```

---

### Task 4: Present Attack End Ordering, Yes/No, and Actionable Attack Phase

**Files:**
- Modify: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: system rule IDs from `UAAttackEndEngine` and existing opaque effect candidate tokens.
- Produces: recovered English Yes/No dialog for `system.attack-end.activation`.
- Produces: player-visible status `Attack Phase - Player {n}` without raw `AttackEnd`.

- [ ] **Step 1: Write failing presentation tests**

Add tests asserting:

```csharp
[Test]
public void CompletedAttackShowsActionableAttackPhaseWithoutAttackEnd()
{
    PresenterFixture fixture = CreatePresenterFixture();
    fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
        UAPhase.Attack, new PlayerId(0), attackStep: AttackStep.None));

    Assert.That(fixture.Status.text, Does.StartWith("Attack Phase"));
    Assert.That(fixture.Status.text, Does.Not.Contain("AttackEnd"));
}

[UnityTest]
public IEnumerator AttackEndActivationUsesEnglishYesNoAndRecovers()
{
    // Apply an activation system session, click Yes, recover the same
    // authoritative snapshot, then click No.
    Assert.That(title.text, Is.EqualTo("Attack End Effect"));
    Assert.That(message.text, Is.EqualTo("Activate this effect?"));
    Assert.That(yes.text, Is.EqualTo("Yes"));
    Assert.That(no.text, Is.EqualTo("No"));
    Assert.That(commands[0], Is.TypeOf<ChooseOptionCommand>());
    Assert.That(commands[1], Is.TypeOf<CancelOptionalChoiceCommand>());
    yield return null;
}
```

Also assert source ordering still uses the card selection view with title `Choose an Attack End Effect`, only the queue owner sees actionable UI, repeated unchanged snapshots do not duplicate the dialog, and disabling/destroying the canvas is safe.

- [ ] **Step 2: Run presenter tests and verify RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests' -TestFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests'
```

Expected: FAIL because the system session uses legacy option UI and status exposes raw attack step names.

- [ ] **Step 3: Add the Attack End confirmation presentation**

In `UAEffectSessionPresenter`, detect the exact activation RuleId and suppress both legacy candidate root and card selection view. Create/reuse `UAYesNoConfirmationDialog` and map callbacks to existing commands:

```csharp
attackEndDialog.Show(
    "Attack End Effect",
    "Activate this effect?",
    "Yes", "No",
    () => inputAdapter?.RequestEffectOption(
        currentSession.Id, currentSession.Candidates.Single().Token),
    () => inputAdapter?.RequestCancelOptionalEffect(currentSession.Id));
```

Close the dialog when the session changes, presenter disables, new match starts, or object is destroyed. Re-enable it during recovery exactly as block/AP-draw dialogs already do.

Map `system.attack-end.source` requests to title `Choose an Attack End Effect` while retaining the public card selection modal.

- [ ] **Step 4: Format the high-level phase status**

Extract presentation-only formatting:

```csharp
private static string BuildPhaseStatus(PlayerSnapshot snapshot)
{
    string phase = snapshot.Phase == UAPhase.Attack
        ? "Attack Phase"
        : snapshot.Phase.ToString();
    return $"{phase} - Player {snapshot.ActivePlayer.Value}";
}
```

Never append `AttackStep.AttackEnd`; other actionable substeps and existing instructions remain available while pending.

- [ ] **Step 5: Run presenter tests and verify GREEN**

Run the Step 2 command. Expected: all presenter tests PASS.

- [ ] **Step 6: Commit Task 4**

```powershell
git add -- 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "feat: present attack end effect workflow"
```

---

### Task 5: Render Every Unresolved Authoritative Candidate with the Sleeve

**Files:**
- Modify: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`
- Modify: `Assets/Script/Battle/UA/UACardSelectionOptionUI.cs`
- Modify: `Assets/Prefab/CardPrefab Option.prefab`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Produces: serialized `Sprite unresolvedCardBack` on `UACardSelectionOptionUI`.
- Produces: `InitAuthoritative(..., bool showCardBack)` that never turns hidden identity into label text.

- [ ] **Step 1: Write failing sleeve regression tests**

Instantiate the production option prefab through the real authoritative modal and assert:

```csharp
[UnityTest]
public IEnumerator UnresolvedAuthoritativeCandidateUsesSleeveWithoutFallback()
{
    OpenAuthoritativeCandidate(definitionId: null);
    UACardSelectionOptionUI option = FindSingleOption();
    Image image = GetField<Image>(option, "cardImage");
    TMP_Text fallback = option.transform
        .Find("MissingArtLabel")?.GetComponent<TMP_Text>();

    Assert.That(image.sprite, Is.SameAs(AssetDatabase.LoadAssetAtPath<Sprite>(
        "Assets/Resources/UA-Cards/sleeve/" +
        "Screenshot 2026-06-08 155226.png")));
    Assert.That(fallback == null || !fallback.gameObject.activeSelf, Is.True);
    yield return null;
}
```

Add a companion test proving a resolvable public definition still binds its front art and does not display the sleeve.

- [ ] **Step 2: Run the presenter test and verify RED**

Run the Task 4 presenter command. Expected: unresolved candidate has a null/default Image and active `Unknown card` fallback.

- [ ] **Step 3: Implement serialized sleeve fallback**

Change the modal so a missing/failed definition remains semantically unresolved instead of becoming `Unknown card`:

```csharp
bool showCardBack = card == null;
option.InitAuthoritative(card, candidate.DefinitionId,
    candidate.Token, this, showCardBack);
```

Update the option:

```csharp
[SerializeField] private Sprite unresolvedCardBack;

if (cardData != null)
{
    BindCardArt(cardData);
    SetFallback(string.Empty);
}
else
{
    cardImage.sprite = unresolvedCardBack;
    cardImage.preserveAspect = true;
    SetFallback(string.Empty);
}
```

Assign the Sprite GUID `010b1d4a52cb38c4c9298284ab782bba` to `unresolvedCardBack` in `Assets/Prefab/CardPrefab Option.prefab`. Keep selection frames, ordering text, Button callbacks, and CanvasGroup behavior unchanged.

- [ ] **Step 4: Run tests and verify GREEN**

Run the Task 4 presenter command. Expected: all tests PASS, including public face-art behavior.

- [ ] **Step 5: Commit Task 5**

```powershell
git add -- 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Script/Battle/UA/UACardSelectionOptionUI.cs' 'Assets/Prefab/CardPrefab Option.prefab' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m "fix: show sleeve for unresolved card choices"
```

---

### Task 6: Write the Complete Chinese Phase Reference

**Files:**
- Create: `phase.md`
- Reference: `docs/research/2026-08-02-union-arena-official-rules.md`
- Reference: `docs/superpowers/specs/2026-08-27-ua-draw-phase-design.md`
- Reference: `docs/superpowers/specs/2026-08-29-ua-authoritative-attack-flow-design.md`
- Test: `Tests/UAData/test_phase_documentation.py`

**Interfaces:**
- Produces: root-level Chinese phase and match-flow reference.

- [ ] **Step 1: Add a failing documentation structure test**

Create `Tests/UAData/test_phase_documentation.py`:

```python
from pathlib import Path
import unittest


class PhaseDocumentationTests(unittest.TestCase):
    def test_phase_document_covers_complete_match_flow(self):
        text = Path("phase.md").read_text(encoding="utf-8")
        for heading in (
            "比赛初始化", "Start Phase", "Draw Phase", "Move Phase",
            "Main Phase", "Attack Phase", "End Phase", "换手与下一回合",
            "胜负检查", "断线重连"):
            self.assertIn(heading, text)
        for attack_step in (
            "攻击宣言", "When Attacking", "生命预选", "阻挡",
            "战斗或玩家伤害", "Impact", "Trigger Check", "Attack End"):
            self.assertIn(attack_step, text)
```

- [ ] **Step 2: Run the documentation test and verify RED**

Run:

```powershell
python -m unittest Tests.UAData.test_phase_documentation -v
```

Expected: FAIL because `phase.md` does not exist.

- [ ] **Step 3: Write `phase.md` in Chinese**

Use this required top-level structure and fill every section with entry conditions, automatic steps, player actions, blocking conditions, confirmation dialogs, and exit conditions:

```markdown
# Union Arena 比赛阶段与操作流程

## 1. 比赛初始化
## 2. Start Phase（仅整场比赛开始）
## 3. Draw Phase
## 4. Move Phase
## 5. Main Phase
## 6. Attack Phase
### 6.1 攻击宣言与横置
### 6.2 When Attacking
### 6.3 生命预选
### 6.4 阻挡确认与阻挡角色选择
### 6.5 战斗或玩家伤害
### 6.6 Impact 与最终生命选择
### 6.7 Trigger Check
### 6.8 Attack End 效果队列
### 6.9 返回可继续操作的 Attack Phase
## 7. End Phase
## 8. 换手与下一回合
## 9. 胜负检查
## 10. 效果会话、输入阻塞与断线重连
```

Explicitly document the match sequence:

```text
Start（初始化与双方依序换手一次）
→ Player 0: Draw → Move → Main → Attack → End
→ Player 1: Draw → Move → Main → Attack → End
→ Player 0: Draw → ...
```

State that Draw automatically performs turn-start cleanup, activation, AP refill, and normal draw before asking `Pay 1 AP to draw 1 extra card?`; only Start permits mulligan. State that all manual phase changes require Yes/No confirmation. Distinguish internal Attack End timing from a player-visible phase.

- [ ] **Step 4: Run documentation tests and verify GREEN**

Run:

```powershell
python -m unittest Tests.UAData.test_phase_documentation -v
python -m unittest discover -s Tests/UAData -p "test_*.py" -v
```

Expected: documentation test PASS; full UAData suite PASS.

- [ ] **Step 5: Commit Task 6**

```powershell
git add -- 'phase.md' 'Tests/UAData/test_phase_documentation.py'
git commit -m "docs: describe complete union arena phase flow"
```

---

### Task 7: Full Regression, Scene Validation, and Final Review

**Files:**
- Modify only if a test identifies an in-scope defect.
- Verify: all files changed by Tasks 1-6.

**Interfaces:**
- Consumes all prior tasks.
- Produces final evidence that the requested scope works without unrelated changes.

- [ ] **Step 1: Run formatting and diff checks**

```powershell
git diff --check
git status --short
```

Expected: no whitespace errors; only planned files or known user-owned files appear.

- [ ] **Step 2: Run the complete MatchCore EditMode suite**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: all MatchCore tests PASS.

- [ ] **Step 3: Run the complete Networking PlayMode suite**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: all new Attack End, presentation, DTO, and reconnect tests PASS. If the two known EVA-1-084C Addressables failures remain, record them separately and prove they are unchanged from baseline; do not modify card-art behavior outside this task.

- [ ] **Step 4: Run offline UA data/document tests**

```powershell
python -m unittest discover -s Tests/UAData -p "test_*.py" -v
```

Expected: all tests PASS.

- [ ] **Step 5: Run scene builder validation twice**

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
```

Expected: validation PASS twice; the option prefab retains the serialized sleeve reference and the scene remains idempotent.

- [ ] **Step 6: Review the final diff against the specification**

Check these exact acceptance points:

```text
No effects -> PendingAttack null, AttackStep.None, still UAPhase.Attack
Both players Front/Energy scanned at timing point
Attacker owner group before defender owner group
Same-owner source order chosen by that owner
Every source gets English Yes/No
Nested effect completes before queue continues
Reconnect restores without duplicate activation
Unresolved authoritative cards use sleeve and no placeholder text
Right status says Attack Phase, never an independent AttackEnd phase
phase.md covers initialization through victory in Chinese
```

- [ ] **Step 7: Request code review and address only Critical/Important findings**

Use `superpowers:requesting-code-review` against the pre-implementation commit `4b4c9e67`. Re-run the focused suite for any corrected finding.

- [ ] **Step 8: Commit final in-scope corrections, if any**

```powershell
git add -- 'Assets/Script/Network/Domain/Model/MatchState.cs' 'Assets/Script/Network/Domain/Engine/UAAttackEndEngine.cs' 'Assets/Script/Network/Domain/Engine/UAAttackEngine.cs' 'Assets/Script/Network/Domain/Engine/UAPhaseEngine.cs' 'Assets/Script/Network/Domain/Engine/MatchCommandProcessor.cs' 'Assets/Script/Network/Domain/Effects/EvaRedRuleRegistry.cs' 'Assets/Script/Network/Domain/Effects/EvaRulesStarterAndPromo.cs' 'Assets/Script/Network/Domain/Snapshots/PlayerSnapshot.cs' 'Assets/Script/Network/Domain/Snapshots/PlayerSnapshotBuilder.cs' 'Assets/Script/Network/Domain/Snapshots/SnapshotPrivacyScanner.cs' 'Assets/Script/Network/Transport/NetworkDtos.cs' 'Assets/Script/Network/Transport/NetworkDtoMapper.cs' 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Script/Battle/UA/UACardSelectionOptionUI.cs' 'Assets/Prefab/CardPrefab Option.prefab' 'Assets/Tests/EditMode/AttackResolutionTests.cs' 'Assets/Tests/EditMode/EvaRulesStarterAndPromoTests.cs' 'Assets/Tests/EditMode/MatchCommandProcessorTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs' 'Assets/Tests/PlayMode/UAReconnectTests.cs' 'Tests/UAData/test_phase_documentation.py' 'phase.md'
git commit -m "fix: close attack end workflow review findings"
```

Expected: omit this commit when review has no in-scope Critical/Important findings.
