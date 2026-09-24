# EVA-1-093C Field Play Snapshot Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Spec:** `docs/superpowers/specs/2026-09-24-eva093-field-play-snapshot-design.md`

**Goal:** Deliver EVA-1-093C's accepted field play snapshot and keep its top-five choice usable until normal actions resume.

**Architecture:** The domain already creates the right effect session: all looked-at cards are displayed, but only eligible cards receive opaque tokens. Preserve that shape across the network mapper and render tokenless entries as nonselectable in the existing card modal. Do not add a client-owned workaround for a failed snapshot.

**Tech Stack:** Unity 6000.3.9f1, C#, NUnit PlayMode tests, PowerShell test runner.

## Global Constraints

- Keep all looked-at cards visible to the session owner; blank tokens mean display-only.
- Only nonempty opaque tokens may be submitted as card choices.
- Option choices still require a nonempty token.
- Do not add a command, state, fallback unlock, or rule change.
- Preserve the unrelated untracked `Assets/AddressableAssetsData/link.xml` and `.meta` files.
- Work on `codex/sequential-life-triggers`; stage only task files.

## File Map

- `Assets/Script/Network/Transport/NetworkDtoMapper.cs`: wire validation for effect-session candidates.
- `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`: actual 093 play, owner snapshot round-trip, and subsequent action regression.
- `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`: validates selectable tokens without rejecting display-only candidates.
- `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`: prevents selection of display-only candidates, including after interaction is re-enabled.
- `Assets/Script/Battle/UA/UACardSelectionOptionUI.cs`: initializes a display-only candidate's button as noninteractable.
- `Assets/Tests/PlayMode/UABattlePresenterTests.cs`: presenter and real modal behavior.

## Task 1: Send the Accepted 093 Snapshot

**Files:**
- Test: `Assets/Tests/PlayMode/NetworkDtoRoundTripTests.cs`
- Modify: `Assets/Script/Network/Transport/NetworkDtoMapper.cs:1048-1065`

**Interfaces:**
- Consumes: `MatchCommandProcessor.Process`, `PlayerSnapshotBuilder.Build`, `NetworkDtoMapper.SerializeSnapshot/TryDeserializeSnapshot`.
- Produces: card-choice candidate DTOs may carry `Token == ""`; option candidates and nonempty card tokens retain validation.

- [ ] **Step 1: Add a failing actual-card regression test.** In `NetworkDtoRoundTripTests`, construct a small `MatchState` in Main with one hand card whose definition id is `UA44BT/EVA-1-093C` and five deck cards: one Character named `零号機` and four ineligible cards. Give the actor three AP and use zero energy requirement on the test definition. Process `PlayFieldCommand("wire-093", CardZone.EnergyLine)`. Assert accepted, the field moved from Hand to EnergyLine, the owner's session displays five candidates with exactly one nonempty token, and the opponent has no private session. Serialize and deserialize the owner snapshot, asserting the same five candidates survive. Then submit `ChooseCardsCommand` with the eligible token, submit `OrderCardsCommand` with all remaining tokens, and assert `AdvancePhaseCommand` succeeds. Use unique action ids and the current `state.Revision` for every command.

```csharp
static CardDefinition Definition(string id, CardType type, string name) =>
    new CardDefinition(id, type, 0, 1, EnergyRequirement.None,
        EnergyRequirement.None, "-", "-", TriggerKind.None, string.Empty,
        Array.Empty<Keyword>(), name);

var state = new MatchState("wire-093", 93,
    new PlayerMatchState(new PlayerId(0)),
    new PlayerMatchState(new PlayerId(1))) { Phase = UAPhase.Main };
state.Player(0).MaximumActionPoints = 3;
state.Player(0).AvailableActionPoints = 3;
state.Player(0).Hand.Add(new CardState("wire-093",
    Definition("UA44BT/EVA-1-093C", CardType.Field, "作戦室"),
    new PlayerId(0), CardZone.Hand));
state.Player(0).Deck.Add(new CardState("eligible",
    Definition("TEST/ELIGIBLE", CardType.Character, "零号機"),
    new PlayerId(0), CardZone.Deck));
for (int index = 0; index < 4; index++)
    state.Player(0).Deck.Add(new CardState("other-" + index,
        Definition("TEST/OTHER-" + index, CardType.Event, "Other"),
        new PlayerId(0), CardZone.Deck));
var processor = new MatchCommandProcessor();
CommandResult Send(string id, MatchCommand command) => processor.Process(
    state, new PlayerId(0), new MatchCommandEnvelope(state.MatchId, id,
        state.Revision, command));
Assert.That(Send("play", new PlayFieldCommand("wire-093",
    CardZone.EnergyLine)).Accepted, Is.True);
PlayerSnapshot owner = PlayerSnapshotBuilder.Build(state, new PlayerId(0));
Assert.That(owner.Players[0].Hand.Cards, Is.Empty);
Assert.That(owner.Players[0].EnergyLine.Cards.Single().InstanceId,
    Is.EqualTo("wire-093"));
Assert.That(owner.PendingEffectSession.Candidates, Has.Count.EqualTo(5));
Assert.That(owner.PendingEffectSession.Candidates.Count(candidate =>
    !string.IsNullOrEmpty(candidate.Token)), Is.EqualTo(1));
Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
    NetworkDtoMapper.SerializeSnapshot(owner, new PlayerId(0),
        Array.Empty<MatchEvent>()), out PlayerSnapshot delivered, out _),
    Is.True);
Assert.That(delivered.PendingEffectSession.Candidates,
    Has.Count.EqualTo(5));
```

- [ ] **Step 2: Run the filtered PlayMode test and capture the red result.** Run Unity batchmode from `D:\Unity\6000.3.9f1\Editor\Unity.exe` with `-projectPath C:\Users\Inori\Unity\FYP -runTests -testPlatform PlayMode -assemblyNames FYP.UA.Networking.Tests -testFilter FYP.UA.Networking.Tests.NetworkDtoRoundTripTests.Eva093FieldPlaySnapshotRoundTripsAndResumes -testResults TestResults-Eva093-Red.xml -logFile Logs/Eva093-Red.log`. Expected: `SerializeSnapshot` throws `FormatException: Invalid effect candidate` because four display entries have empty tokens. If Unity reports a setup failure instead, fix only the test fixture and rerun until the wire failure is observed.

- [ ] **Step 3: Make the wire validation minimal.** In `ValidateEffectSessionDto`, accept an empty (not null) token for `Cards` and `OrderCards`; keep `Required(candidate.Token)` for `Option`. Reject duplicate nonempty tokens with a `HashSet<string>(StringComparer.Ordinal)`. Preserve the existing definition/display validation and maximum string length.

```csharp
var selectableTokens = new HashSet<string>(StringComparer.Ordinal);
foreach (EffectSessionCandidateDto candidate in dto.Candidates)
{
    if (candidate == null || candidate.Token == null ||
        candidate.Token.Length > MaximumStringLength ||
        candidate.Token.Length > 0 && !Required(candidate.Token) ||
        dto.ChoiceKind == (int)EffectChoiceKind.Option &&
            candidate.Token.Length == 0 ||
        !string.IsNullOrEmpty(candidate.Token) &&
            !selectableTokens.Add(candidate.Token) ||
        !Optional(candidate.DefinitionId) ||
        !Optional(candidate.DisplayText))
        throw new FormatException("Invalid effect candidate.");
}
```

- [ ] **Step 4: Verify the same test turns green and add strictness checks.** Complete the test with the commands below. Add a separate malformed-snapshot test using `RichSnapshot()` as an otherwise valid payload; parse its JSON with `Newtonsoft.Json.Linq.JObject`, duplicate a nonempty candidate token, and assert deserialization rejects it. Parse another fresh payload, change `choiceKind` to `Option`, set one token to `""`, and assert rejection. Rerun the filtered test, then `& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'` with zero failures expected.

```csharp
EffectSessionState add = state.PendingEffectSession;
Assert.That(Send("choose", new ChooseCardsCommand(add.Id,
    new[] { add.TokenFor("eligible") })).Accepted, Is.True);
EffectSessionState order = state.PendingEffectSession;
Assert.That(Send("order", new OrderCardsCommand(order.Id,
    order.CandidateTokens)).Accepted, Is.True);
Assert.That(Send("phase", new AdvancePhaseCommand()).Accepted, Is.True);

byte[] valid = NetworkDtoMapper.SerializeSnapshot(RichSnapshot(),
    new PlayerId(0), Array.Empty<MatchEvent>());
JObject duplicate = JObject.Parse(Encoding.UTF8.GetString(valid));
JArray duplicateCandidates = (JArray)duplicate["snapshot"]
    ["pendingEffectSession"]["candidates"];
duplicateCandidates[1]["token"] =
    duplicateCandidates[0]["token"].Value<string>();
Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
    Encoding.UTF8.GetBytes(duplicate.ToString(Newtonsoft.Json.Formatting.None)),
    out _, out _), Is.False);
JObject emptyOption = JObject.Parse(Encoding.UTF8.GetString(valid));
JToken effect = emptyOption["snapshot"]["pendingEffectSession"];
effect["choiceKind"] = (int)EffectChoiceKind.Option;
effect["candidates"][1]["token"] = "";
Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
    Encoding.UTF8.GetBytes(emptyOption.ToString(Newtonsoft.Json.Formatting.None)),
    out _, out _), Is.False);
```

Add `using Newtonsoft.Json.Linq;` for `JObject` and `JArray`.

- [ ] **Step 5: Commit Task 1.** Stage only the mapper and its test, then commit `fix: transmit display-only EVA-093 candidates`.

## Task 2: Show the Choice Without Enabling Invalid Cards

**Files:**
- Test: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Modify: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs:687-711`
- Modify: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs:145-165,452-470`
- Modify: `Assets/Script/Battle/UA/UACardSelectionOptionUI.cs:142-169`

**Interfaces:**
- Consumes: `EffectSessionSnapshot.Candidates`, `UAEffectCardSelectionRequest`, `UACardSelectionModalUI.OpenAuthoritative`.
- Produces: the card view opens with all candidates; tokenless options stay disabled on open and after `SetAuthoritativeInteractionEnabled(true)`.

- [ ] **Step 1: Add two failing PlayMode tests.** In `UABattlePresenterTests`, use `CreateCardSession("093", EffectSessionKind.Generic, "add", EffectChoiceKind.Cards, true, ...)` with one empty and one nonempty token. Inject `RecordingEffectCardView` into `UAEffectSessionPresenter`; `ApplySnapshot` must open it with both candidates and permit only the nonempty token to be submitted. In a separate test use `CreateDefinitionViewer` to open a real `UACardSelectionModalUI` with the same two candidates. Assert both are visible, the empty-token option's `Button.interactable` is false before and after `SetAuthoritativeInteractionEnabled(true)`, invoking its selection handler does not add it, and selecting the valid option confirms only its token. Keep the existing duplicate-token test red/green behavior.

```csharp
EffectSessionSnapshot session = CreateCardSession("093",
    EffectSessionKind.Generic, "add", EffectChoiceKind.Cards, true,
    new EffectSessionCandidateSnapshot("", "DEF/OTHER", "Other"),
    new EffectSessionCandidateSnapshot("eligible-token", "DEF/UNIT", "Unit"));
presenter.ApplySnapshot(session, new PlayerId(0));
Assert.That(view.Request.Candidates.Select(candidate => candidate.Token),
    Is.EqualTo(new[] { "", "eligible-token" }));

Component modal = CreateDefinitionViewer(Track(new GameObject("canvas",
    typeof(RectTransform))).transform);
var request = new UAEffectCardSelectionRequest("093", "Choose cards",
    0, 1, true, false, new[]
    {
        new UAEffectCardCandidate("", "DEF/OTHER", "Other"),
        new UAEffectCardCandidate("eligible-token", "DEF/UNIT", "Unit")
    });
IReadOnlyList<string> submitted = null;
modal.GetType().GetMethod("OpenAuthoritative").Invoke(modal,
    new object[] { request,
        new Action<IReadOnlyList<string>>(tokens => submitted = tokens),
        new Action(() => { }) });
Type optionType = Type.GetType(
    "UACardSelectionOptionUI, Assembly-CSharp", true);
Component[] options = modal.GetComponentsInChildren(optionType, true);
Assert.That(options, Has.Length.EqualTo(2));
Assert.That(options[0].GetComponent<Button>().interactable, Is.False);
modal.GetType().GetMethod("SetAuthoritativeInteractionEnabled")
    .Invoke(modal, new object[] { true });
Assert.That(options[0].GetComponent<Button>().interactable, Is.False);
modal.GetType().GetMethod("ToggleSelection")
    .Invoke(modal, new object[] { options[0] });
Assert.That(GetField<TMP_Text>(modal, "selectedCountText").text,
    Is.EqualTo("0 / 1"));
modal.GetType().GetMethod("ToggleSelection")
    .Invoke(modal, new object[] { options[1] });
modal.GetType().GetMethod("Confirm", BindingFlags.Instance |
    BindingFlags.NonPublic).Invoke(modal, null);
Assert.That(submitted, Is.EqualTo(new[] { "eligible-token" }));
```

- [ ] **Step 2: Run filtered presenter tests and capture red.** Use the same Unity batchmode flags as Task 1 with `-testFilter FYP.UA.Networking.Tests.UABattlePresenterTests.Eva093DisplayOnlyCandidates`, a new result path and log path. Expected: presenter closes the card view on the empty token and the real modal leaves that option interactable.

- [ ] **Step 3: Fix both presentation boundaries.** In `UAEffectSessionPresenter.ReconcileCardSelectionView`, compute duplicate tokens only from candidates with a nonempty token; do not close the view for tokenless display entries. In `UACardSelectionOptionUI.InitAuthoritative`, set the button interactable only for nonempty tokens. In `UACardSelectionModalUI.SetAuthoritativeInteractionEnabled`, preserve the same condition instead of enabling every option. In `ToggleSelection`, return immediately for a tokenless authoritative option. Keep the duplicate-token error path and adjust its message/test only if needed.

```csharp
bool invalidTokens = candidates
    .Where(candidate => !string.IsNullOrWhiteSpace(candidate.Token))
    .GroupBy(candidate => candidate.Token, StringComparer.Ordinal)
    .Any(group => group.Count() != 1);

// UACardSelectionOptionUI.InitAuthoritative:
button.interactable = !string.IsNullOrWhiteSpace(token);

// UACardSelectionModalUI.SetAuthoritativeInteractionEnabled:
optionButton.interactable = enabled &&
    !string.IsNullOrWhiteSpace(option.AuthoritativeToken);

// UACardSelectionModalUI.ToggleSelection:
if (authoritativeRequest != null &&
    string.IsNullOrWhiteSpace(option.AuthoritativeToken))
    return;
```

- [ ] **Step 4: Run green and broader checks.** Run the filtered tests, the Networking PlayMode assembly, the MatchCore EditMode assembly, and `git diff --check`. Expected: all new tests pass, previous duplicate-token fail-closed coverage still passes, and no unrelated failures are introduced. Check `rg -n '\[DEBUG-' Assets/Script Assets/Tests` returns no new instrumentation.

- [ ] **Step 5: Commit Task 2.** Stage only the three presentation files and `UABattlePresenterTests.cs`, then commit `fix: show EVA-093 search without selectable decoys`.

## Final Verification

- [ ] Re-run the original actual-093 snapshot test after both tasks. Confirm the field leaves Hand, appears in EnergyLine, the five-card choice round-trips, and `AdvancePhaseCommand` succeeds after ordering.
- [ ] Inspect `git status --short`, `git log -3 --oneline`, and `git diff --check`. Leave the two pre-existing untracked Addressables files untouched.
