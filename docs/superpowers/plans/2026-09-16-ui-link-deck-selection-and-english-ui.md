# UI Link, Deck Selection, Restrictions, and English UI Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a polished English main-menu flow, allow two LAN players to select different legal decks, enforce the versioned official Japanese card-usage restriction list, and convert every UA runtime scene and selection panel to English sentence case.

**Architecture:** Keep deck construction and validation deterministic and offline: a versioned restriction JSON is loaded once and passed into the pure MatchCore validator. The lobby sends the Client's canonical 50-card list to the Host, which rebuilds and validates it before creating the authoritative two-deck match state. Unity scene builders remain the source of truth for generated UI scenes, while a focused audit test prevents non-English UI copy from returning.

**Tech Stack:** Unity 6000.3.9f1, C#, Unity UI, TextMesh Pro, Netcode for GameObjects 2.7.0, Unity Transport 2.6.0, Newtonsoft.Json, NUnit, existing PowerShell Unity runners.

## Global Constraints

- Work on `ui-link-branch`; preserve all unrelated dirty files and never stage `.plastic`, card-catalog JSON, font assets, Recovery scenes, `.superpowers`, `tmp`, or unrelated `docs/audits` content.
- All UA runtime scene UI copy uses English sentence case: capitalize the first letter of the first word, preserve proper nouns and `IP`, `LAN`, `AP`, `BP`, `UA`, and `TCG` capitalization, and avoid ordinary ALL CAPS or Title Case.
- The only Japanese UI text allowed is the card Effect body shown in the Big image section; its heading and controls remain English.
- All static and runtime Selection panel titles, descriptions, options, buttons, ordering instructions, empty states, and errors are English sentence case.
- Official card names, Card IDs, Japanese parser tokens, and text printed inside card artwork are content data and are not translated.
- Do not add third-party dependencies, live-web requirements, account systems, matchmaking, cloud deck sync, a Settings screen, or new copyrighted artwork.
- Card Content Bootstrap, Main menu, Network lobby, Battle zone, and Deck builder must remain usable at 1920 × 1080 and a smaller 16:9 window.
- Host authoritative validation is mandatory: Client validation is advisory and cannot authorize a deck.
- Use normalized full Card number for copy caps; parallel, starred, and alternate-art printings with the same Card number count together.
- The 2026-09-16 restriction snapshot treats `UA44BT/EVA-1-051`, `UA44BT/EVA-1-063`, and `UA44BT/EVA-1-004` as max 1; `UA44BT/EVA-1-041` as max 2; `UA01BT/CGH-1-083` and `UA34BT/CGD-1-070` as max 1; and `EX08BT/SAO-2-029` as unrestricted beyond the ordinary max 4.

---

## File Structure

### New files

- `Assets/Resources/UA-Rules/card_usage_restrictions_jp.json` — versioned, offline official restriction snapshot.
- `Assets/Script/Network/Domain/Decks/CardUsageRestrictionPolicy.cs` — pure normalized Card-number limit policy and violation result.
- `Assets/Script/CardTemplate&Database/Base/UADeckFileStore.cs` — shared Editor/Player deck folder, list, read, write, and delete operations.
- `Assets/Script/UI/UAMainMenuUI.cs` — Main menu navigation, Coming Soon feedback, and Exit behavior.
- `Assets/Script/UI/UASceneBackButton.cs` — reusable single-purpose Back-to-main-menu control.
- `Assets/Script/Editor/UAMainMenuSceneBuilder.cs` — deterministic Main menu scene builder and Deck builder Back-button patch.
- `Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs` — Main menu and build-order Editor tests.
- `Assets/Tests/EditMode/CardUsageRestrictionPolicyTests.cs` — restriction-policy and DeckValidator tests.
- `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs` — serialized-scene and targeted runtime-copy audit.
- `Assets/Scenes/UA/UA Main Menu.unity` — generated Main menu scene.

Unity generates and commits the corresponding `.meta` files when the Editor imports these assets.

### Modified files

- `Assets/Script/Network/Domain/Decks/DeckValidator.cs` — apply restriction policy and expose concrete violations.
- `Assets/Tests/EditMode/EvaRedDeckValidationTests.cs` — preserve existing behavior with the new validator overload.
- `Assets/Script/Network/Adapters/EvaRedDeckLoader.cs` — build and validate decks from `CardIds` plus a policy.
- `Assets/Script/CardTemplate&Database/Base/BaseDeckManager.cs` — delegate file storage to `UADeckFileStore`.
- `Assets/Script/CardTemplate&Database/UA/UADeckManager.cs` — validate with MatchCore plus official restrictions before save.
- `Assets/Script/CardTemplate&Database/UA/UADeckBuilderUI.cs` — English detail labels/filter matching and visible validation feedback.
- `Assets/Script/Network/Transport/UANetworkRoomSession.cs` — send full Client deck, validate it on Host, and build two-deck state.
- `Assets/Script/Network/Transport/UANetworkCoordinator.cs` — allow Host transport startup before authoritative Match state initialization.
- `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs` — distinct-deck handshake, invalid-deck rejection, dropdown, and English copy.
- `Assets/Tests/PlayMode/UANetworkCoordinatorTests.cs` — deferred Host state initialization behavior.
- `Assets/Script/UANetworkBootstrapRuntimeOwner.cs` — discover/load selected local deck and create/dispose sessions.
- `Assets/Script/Network/Presentation/UANetworkBootstrapUI.cs` — deck dropdown, locked lobby inputs, Back, and English sentence-case statuses.
- `Assets/Script/Editor/UANetworkSceneBuilder.cs` — B-style Network lobby, English Battle static copy, bindings, and idempotent rebuild.
- `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs` — updated indices, layout, bindings, and English labels.
- `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs` — five-scene order with Main menu.
- `Assets/CardContent/Runtime/UI/CardDownloadView.cs` — Main-menu destination and English download copy.
- `Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs` — English authored download controls and target scene.
- `Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs` — new scene order and English copy.
- `Assets/Script/Network/Presentation/UABattlePresenter.cs` — English Battle status, Mulligan, confirmation, and detail headings.
- `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs` — English Raid/Trigger/choice prompts and options.
- `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs` — English action labels.
- `Assets/Script/Battle/UA/UAActionExecutor.cs` — English card/option selection prompts and ordering instructions.
- `Assets/Script/Network/Transport/UANetworkCoordinator.cs` and `Assets/Script/Network/Transport/UANetworkRoomSession.cs` — English connection and room status.
- `Assets/Scenes/UA/Card Content Download Bootstrap.unity`, `Assets/Scenes/UA/UA Network Bootstrap.unity`, `Assets/Scenes/UA/UA Battle Zone.unity`, and `Assets/Scenes/UA/UA Deck Builder Scene.unity` — regenerated/patched scene assets.
- `ProjectSettings/EditorBuildSettings.asset` — generated exact five-scene order.
- `Assets/Script/Editor/UANetworkBuildVerifier.cs` and its tests — validate Main menu, restriction snapshot, bindings, and English scene copy.

---

### Task 1: Add the official restriction policy to MatchCore

**Files:**
- Create: `Assets/Script/Network/Domain/Decks/CardUsageRestrictionPolicy.cs`
- Create: `Assets/Tests/EditMode/CardUsageRestrictionPolicyTests.cs`
- Modify: `Assets/Script/Network/Domain/Decks/DeckValidator.cs`
- Modify: `Assets/Tests/EditMode/EvaRedDeckValidationTests.cs`

**Interfaces:**
- Produces: `CardUsageRestrictionPolicy(IReadOnlyDictionary<string, int> maxCopiesByCardNumber)`.
- Produces: `int CardUsageRestrictionPolicy.GetMaxCopies(string cardId)`.
- Produces: `DeckRestrictionViolation(string cardNumber, int actualCopies, int maxCopies)`.
- Changes: `DeckValidator.Validate(ids, catalog, CardUsageRestrictionPolicy restrictions = null)`.
- Changes: `DeckValidationResult.RestrictionViolations` and `DeckValidationError.RestrictedCardLimitExceeded`.

- [ ] **Step 1: Write failing restriction-policy tests**

```csharp
[Test]
public void ParallelPrintingsShareOfficialRestrictionCap()
{
    var fixture = EvaRedFixture.CreateDeck();
    var cards = fixture.CardIds.ToList();
    cards[0] = "UA44BT/EVA-1-051";
    cards[1] = "UA44BT/EVA-1-051★";
    var catalog = new Dictionary<string, CardDefinition>(fixture.Catalog)
    {
        ["UA44BT/EVA-1-051"] = fixture.Catalog.Values.First(),
        ["UA44BT/EVA-1-051★"] = fixture.Catalog.Values.First()
    };
    var policy = new CardUsageRestrictionPolicy(
        new Dictionary<string, int> { ["UA44BT/EVA-1-051"] = 1 });

    DeckValidationResult result = DeckValidator.Validate(cards, catalog, policy);

    Assert.That(result.Errors,
        Does.Contain(DeckValidationError.RestrictedCardLimitExceeded));
    Assert.That(result.RestrictionViolations.Single().CardNumber,
        Is.EqualTo("UA44BT/EVA-1-051"));
    Assert.That(result.RestrictionViolations.Single().ActualCopies, Is.EqualTo(2));
    Assert.That(result.RestrictionViolations.Single().MaxCopies, Is.EqualTo(1));
}

[TestCase("UA44BT/EVA-1-041", 2)]
[TestCase("EX08BT/SAO-2-029", 4)]
public void PolicyReturnsCurrentOfficialCap(string cardNumber, int expected)
{
    var policy = CurrentRestrictionFixture.Create();
    Assert.That(policy.GetMaxCopies(cardNumber), Is.EqualTo(expected));
}
```

- [ ] **Step 2: Run the focused EditMode tests and confirm RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.UA.MatchCore.Tests'
```

Expected: compilation/test failure because `CardUsageRestrictionPolicy`, `RestrictionViolations`, and `RestrictedCardLimitExceeded` do not exist.

- [ ] **Step 3: Implement the minimal policy and validator integration**

```csharp
public sealed class CardUsageRestrictionPolicy
{
    private readonly IReadOnlyDictionary<string, int> limits;

    public CardUsageRestrictionPolicy(
        IReadOnlyDictionary<string, int> maxCopiesByCardNumber)
    {
        if (maxCopiesByCardNumber == null)
            throw new ArgumentNullException(nameof(maxCopiesByCardNumber));
        var normalized = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var item in maxCopiesByCardNumber)
        {
            string cardNumber = CardNumber.Normalize(item.Key);
            if (string.IsNullOrWhiteSpace(cardNumber) || item.Value < 0 ||
                item.Value > 4 || normalized.ContainsKey(cardNumber))
                throw new ArgumentException("Invalid restriction policy.");
            normalized.Add(cardNumber, item.Value);
        }
        limits = new ReadOnlyDictionary<string, int>(normalized);
    }

    public int GetMaxCopies(string cardId) =>
        limits.TryGetValue(CardNumber.Normalize(cardId), out int limit)
            ? limit
            : 4;
}
```

In `DeckValidator.Validate`, group once by normalized Card number, retain the existing ordinary four-copy check, and add a `DeckRestrictionViolation` whenever `group.Count() > restrictions.GetMaxCopies(group.Key)`. Passing `null` uses an empty policy and preserves existing callers.

- [ ] **Step 4: Run MatchCore tests and confirm GREEN**

Run the Step 2 command.

Expected: all `FYP.UA.MatchCore.Tests` tests pass with zero failures.

- [ ] **Step 5: Commit the domain rule**

```powershell
git add -- 'Assets/Script/Network/Domain/Decks/CardUsageRestrictionPolicy.cs' 'Assets/Script/Network/Domain/Decks/DeckValidator.cs' 'Assets/Tests/EditMode/CardUsageRestrictionPolicyTests.cs' 'Assets/Tests/EditMode/EvaRedDeckValidationTests.cs'
git commit -m "feat: enforce official card usage limits"
```

---

### Task 2: Load and verify the versioned restriction snapshot

**Files:**
- Create: `Assets/Resources/UA-Rules/card_usage_restrictions_jp.json`
- Modify: `Assets/Script/Network/Adapters/EvaRedDeckLoader.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`
- Test: `Assets/Tests/EditMode/CardUsageRestrictionPolicyTests.cs`

**Interfaces:**
- Produces: `EvaRedDeckLoader.LoadRestrictions(TextAsset json)`.
- Produces: `EvaRedDeckLoader.TryLoad(IReadOnlyList<string> cardIds, UACardDatabase database, CardUsageRestrictionPolicy restrictions, out EvaRedDeckDefinition deck, out DeckValidationResult validation)`.
- Consumes: Task 1 `CardUsageRestrictionPolicy` and `DeckValidator.Validate`.

- [ ] **Step 1: Add failing snapshot parsing tests**

```csharp
[Test]
public void OfficialSnapshotLoadsExpectedLimitsAndReleasedCard()
{
    TextAsset json = Resources.Load<TextAsset>(
        "UA-Rules/card_usage_restrictions_jp");
    CardUsageRestrictionPolicy policy = EvaRedDeckLoader.LoadRestrictions(json);

    Assert.That(policy.GetMaxCopies("UA44BT/EVA-1-051"), Is.EqualTo(1));
    Assert.That(policy.GetMaxCopies("UA44BT/EVA-1-041"), Is.EqualTo(2));
    Assert.That(policy.GetMaxCopies("EX08BT/SAO-2-029"), Is.EqualTo(4));
}

[Test]
public void DuplicateRestrictionCardNumberIsRejected()
{
    var json = new TextAsset(
        "{\"rulesetId\":\"JP-test\",\"sourceUrl\":\"https://www.unionarena-tcg.com/jp/rules/limited.php\",\"verifiedAt\":\"2026-09-16\",\"entries\":[" +
        "{\"cardNumber\":\"UA44BT/EVA-1-051\",\"cardName\":\"A\",\"maxCopies\":1}," +
        "{\"cardNumber\":\"UA44BT/EVA-1-051★\",\"cardName\":\"B\",\"maxCopies\":1}]}" );

    Assert.Throws<FormatException>(() => EvaRedDeckLoader.LoadRestrictions(json));
}
```

- [ ] **Step 2: Run focused EditMode tests and confirm RED**

Run the Task 1 test command.

Expected: failure because the snapshot and loader do not exist.

- [ ] **Step 3: Add the exact current snapshot**

```json
{
  "rulesetId": "JP-2026-09-16",
  "sourceUrl": "https://www.unionarena-tcg.com/jp/rules/limited.php",
  "verifiedAt": "2026-09-16",
  "entries": [
    { "cardNumber": "UA44BT/EVA-1-051", "cardName": "式波・アスカ・ラングレー", "maxCopies": 1, "effectiveFrom": "2026-04-01" },
    { "cardNumber": "UA44BT/EVA-1-063", "cardName": "ガイウスの槍", "maxCopies": 1, "effectiveFrom": "2026-04-01" },
    { "cardNumber": "UA44BT/EVA-1-004", "cardName": "綾波 レイ", "maxCopies": 1, "effectiveFrom": "2026-04-01" },
    { "cardNumber": "UA44BT/EVA-1-041", "cardName": "エヴァンゲリオン改2号機", "maxCopies": 2, "effectiveFrom": "2026-04-01" },
    { "cardNumber": "UA01BT/CGH-1-083", "cardName": "ナナリー・ランペルージ", "maxCopies": 1, "effectiveFrom": null },
    { "cardNumber": "UA34BT/CGD-1-070", "cardName": "ファウルバウト", "maxCopies": 1, "effectiveFrom": null }
  ]
}
```

Do not add `SAO-2-029`; absence means the ordinary cap of 4 after its restriction was lifted.

- [ ] **Step 4: Implement strict snapshot loading and deck creation**

Deserialize a private DTO, require non-empty `rulesetId`, official HTTPS `sourceUrl`, ISO `verifiedAt`, unique normalized Card numbers, non-empty audit names, and `maxCopies` in 0–4. `TryLoad` adapts the local catalog, calls `DeckValidator.Validate(cardIds, catalog, restrictions)`, and only constructs `EvaRedDeckDefinition` when valid.

```csharp
public static bool TryLoad(IReadOnlyList<string> cardIds,
    UACardDatabase database, CardUsageRestrictionPolicy restrictions,
    out EvaRedDeckDefinition deck, out DeckValidationResult validation)
{
    IReadOnlyDictionary<string, CardDefinition> catalog =
        UACardCatalogAdapter.Adapt(database, cardIds);
    validation = DeckValidator.Validate(cardIds, catalog, restrictions);
    deck = validation.IsValid
        ? EvaRedDeckCanonicalizer.Create(cardIds, catalog)
        : null;
    return validation.IsValid;
}
```

Add verifier coverage that loads the production TextAsset and calls the same strict loader.

```csharp
[Test]
public void ProductionRestrictionSnapshotPassesStrictVerification()
{
    TextAsset snapshot = Resources.Load<TextAsset>(
        "UA-Rules/card_usage_restrictions_jp");

    Assert.That(snapshot, Is.Not.Null);
    Assert.DoesNotThrow(() => EvaRedDeckLoader.LoadRestrictions(snapshot));
}

[TestCase("{\"rulesetId\":\"\",\"sourceUrl\":\"https://www.unionarena-tcg.com/jp/rules/limited.php\",\"verifiedAt\":\"2026-09-16\",\"entries\":[]}")]
[TestCase("{\"rulesetId\":\"JP-test\",\"sourceUrl\":\"\",\"verifiedAt\":\"2026-09-16\",\"entries\":[]}")]
[TestCase("{\"rulesetId\":\"JP-test\",\"sourceUrl\":\"https://www.unionarena-tcg.com/jp/rules/limited.php\",\"verifiedAt\":\"not-a-date\",\"entries\":[]}")]
public void InvalidSnapshotMetadataIsRejected(string rawJson)
{
    Assert.Throws<FormatException>(() =>
        EvaRedDeckLoader.LoadRestrictions(new TextAsset(rawJson)));
}
```

- [ ] **Step 5: Run MatchCore and build-verifier EditMode tests**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: zero failed tests; snapshot loader and build-verifier cases pass.

- [ ] **Step 6: Commit snapshot loading**

```powershell
git add -- 'Assets/Resources/UA-Rules' 'Assets/Script/Network/Adapters/EvaRedDeckLoader.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs' 'Assets/Tests/EditMode/CardUsageRestrictionPolicyTests.cs'
git commit -m "feat: load versioned card restriction rules"
```

---

### Task 3: Share deck storage and block invalid saves

**Files:**
- Create: `Assets/Script/CardTemplate&Database/Base/UADeckFileStore.cs`
- Modify: `Assets/Script/CardTemplate&Database/Base/BaseDeckManager.cs`
- Modify: `Assets/Script/CardTemplate&Database/UA/UADeckManager.cs`
- Modify: `Assets/Script/CardTemplate&Database/UA/UADeckBuilderUI.cs`
- Test: `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`

**Interfaces:**
- Produces: `UADeckFileStore.ResolveFolder()`.
- Produces: `UADeckFileStore.GetAllDeckNames()` and `UADeckFileStore.TryRead(string deckName, out DeckSaveData data, out string error)`.
- Produces: `UADeckManager.TryCreateDefinition(CardUsageRestrictionPolicy policy, out EvaRedDeckDefinition deck, out string error)`.
- Consumes: Task 2 restriction loader and `EvaRedDeckLoader.TryLoad`.

- [ ] **Step 1: Write failing storage and invalid-save tests**

Add tests using a temporary override folder so production `Assets/Decks/UA` is never mutated:

```csharp
[Test]
public void DeckNamesAreJsonOnlyAndOrdinallySorted()
{
    using var folder = TemporaryDeckFolder.Create("zeta.json", "Alpha.json", "note.txt");
    UADeckFileStore.FolderOverrideForTests = folder.Path;

    Assert.That(UADeckFileStore.GetAllDeckNames(),
        Is.EqualTo(new[] { "Alpha", "zeta" }));
}

[UnityTest]
public IEnumerator RestrictedDeckIsNotWrittenOrOverwritten()
{
    // Arrange a UADeckManager with two normalized copies of a max-one card.
    Assert.That(manager.SaveDeck("Illegal", out string error), Is.False);
    Assert.That(error, Does.StartWith(
        "Deck violates the official card restriction list"));
    Assert.That(File.Exists(Path.Combine(folder.Path, "Illegal.json")), Is.False);
    yield break;
}
```

- [ ] **Step 2: Run the networking PlayMode tests and confirm RED**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Expected: compile/test failure because `UADeckFileStore` and `TryCreateDefinition` do not exist.

- [ ] **Step 3: Implement the shared file store and reuse it**

Move folder resolution and JSON file operations out of `BaseDeckManager`. Reject blank names, directory separators, rooted paths, and invalid filename characters before combining paths. Sort names with `StringComparer.OrdinalIgnoreCase`; serialize the existing `DeckSaveData` format without changing its schema.

Override `UADeckManager.SaveDeck` to call full validation before `base.SaveDeck`, and translate validation results to sentence-case messages containing Card number, actual count, and cap.

- [ ] **Step 4: Run PlayMode tests and confirm GREEN**

Run the Step 2 command.

Expected: zero failures and no files created outside the temporary test folder.

- [ ] **Step 5: Commit deck storage**

```powershell
git add -- 'Assets/Script/CardTemplate&Database/Base/UADeckFileStore.cs' 'Assets/Script/CardTemplate&Database/Base/BaseDeckManager.cs' 'Assets/Script/CardTemplate&Database/UA/UADeckManager.cs' 'Assets/Script/CardTemplate&Database/UA/UADeckBuilderUI.cs' 'Assets/Tests/PlayMode/UANetworkBootstrapTests.cs'
git commit -m "feat: validate saved decks against official rules"
```

---

### Task 4: Send and authorize different Host and Client decks

**Files:**
- Modify: `Assets/Script/Network/Transport/UANetworkRoomSession.cs`
- Modify: `Assets/Script/Network/Transport/UANetworkCoordinator.cs`
- Modify: `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`
- Modify: `Assets/Tests/PlayMode/UANetworkCoordinatorTests.cs`

**Interfaces:**
- Changes: `UARoomMessage.Deck(int seat, UADeckIdentity identity, IReadOnlyList<string> cardIds)`.
- Produces: `UANetworkCoordinator.InitializeHostState(MatchState state)`.
- Changes internal session constructor to consume `EvaRedDeckDefinition localDeck`, `Func<IReadOnlyList<string>, EvaRedDeckDefinition> remoteDeckFactory`, and `Func<EvaRedDeckDefinition, EvaRedDeckDefinition, MatchState> hostStateFactory`.

- [ ] **Step 1: Add failing protocol and two-deck tests**

```csharp
[Test]
public void DeckMessageRoundTripsExactlyFiftyCardIds()
{
    EvaRedDeckDefinition deck = EvaRedFixture.CreateDeck();
    UARoomMessage source = UARoomMessage.Deck(1,
        UADeckIdentity.FromDeck(deck), deck.CardIds);

    Assert.That(UARoomMessageCodec.TryDeserialize(
        UARoomMessageCodec.Serialize(source), out UARoomMessage decoded), Is.True);
    Assert.That(decoded.CardIds, Is.EqualTo(deck.CardIds));
}

[Test]
public void HostBuildsStateFromDifferentAcceptedDecks()
{
    EvaRedDeckDefinition hostDeck = EvaRedFixture.CreateDeck();
    EvaRedDeckDefinition clientDeck = EvaRedFixture.CreateDifferentLegalDeck();
    MatchState created = null;
    var session = new UANetworkRoomSession(transport, hostDeck,
        ids => clientDeck,
        (host, client) => created = MatchSetupEngine.Create(
            "different-decks", host, client, 17),
        () => new UAReconnectService());

    // Connect, submit client deck, ready both seats.
    Assert.That(created.Players[0].Deck.Select(card => card.DefinitionId),
        Is.EquivalentTo(hostDeck.CardIds));
    Assert.That(created.Players[1].Deck.Select(card => card.DefinitionId),
        Is.EquivalentTo(clientDeck.CardIds));
}
```

Add these concrete failure cases beside the round-trip test:

```csharp
[TestCase(49)]
[TestCase(51)]
public void DeckMessageRejectsWrongCardCount(int count)
{
    string[] ids = Enumerable.Repeat("UA44BT/EVA-1-001", count).ToArray();
    byte[] payload = UARoomMessageCodec.Serialize(
        UARoomMessage.Deck(1, identity, ids));

    Assert.That(UARoomMessageCodec.TryDeserialize(payload, out _), Is.False);
}

[TestCase("")]
[TestCase(" ")]
public void DeckMessageRejectsBlankCardId(string invalidId)
{
    string[] ids = Enumerable.Repeat("UA44BT/EVA-1-001", 50).ToArray();
    ids[17] = invalidId;
    Assert.That(UARoomMessageCodec.TryDeserialize(
        UARoomMessageCodec.Serialize(UARoomMessage.Deck(1, identity, ids)),
        out _), Is.False);
}

[Test]
public void DeckMessageRejectsOversizedCardId()
{
    string[] ids = Enumerable.Repeat("UA44BT/EVA-1-001", 50).ToArray();
    ids[17] = new string('X', 129);
    Assert.That(UARoomMessageCodec.TryDeserialize(
        UARoomMessageCodec.Serialize(UARoomMessage.Deck(1, identity, ids)),
        out _), Is.False);
}
```

Use literal malformed JSON fixtures for a non-array `cardIds` property and an array containing a non-string value:

```csharp
[TestCase("{\"type\":\"Deck\",\"protocolVersion\":1,\"identity\":{},\"cardIds\":{}}")]
[TestCase("{\"type\":\"Deck\",\"protocolVersion\":1,\"identity\":{},\"cardIds\":[17]}")]
public void DeckMessageRejectsMalformedCardIdArrays(string json)
{
    Assert.That(UARoomMessageCodec.TryDeserialize(
        Encoding.UTF8.GetBytes(json), out _), Is.False);
}
```

Add a session test whose `remoteDeckFactory` returns `null`; assert that remote deck acceptance and remote Ready remain false and that the room stays active. After accepting a legal remote deck, simulate disconnect and assert that both flags return to false.

- [ ] **Step 2: Run networking PlayMode tests and confirm RED**

Run the Task 3 PlayMode command.

Expected: compile/test failures for `CardIds`, the constructor, and deferred Host initialization.

- [ ] **Step 3: Extend the strict room-message codec**

Add `[JsonProperty("cardIds", Order = 6)]` to Deck messages only. Require exactly 50 strings, each non-empty and no longer than 128 characters. Extend `FlatJsonObjectReader.ReadValue` with an array-of-strings reader; keep all other message shapes exact and keep `MaximumPayloadBytes` enforcement.

- [ ] **Step 4: Defer the authoritative Host state**

Make `UANetworkCoordinator.hostState` assignable once. `StartHost` starts transport and assigns the Host seat even when state is not ready; gameplay command handling rejects work until initialized.

```csharp
internal bool InitializeHostState(MatchState state)
{
    if (disposed || !transport.IsHost || state == null || hostState != null)
        return false;
    hostState = state;
    return true;
}
```

In `UANetworkRoomSession`, retain the local deck, validate/build the remote deck from submitted IDs, and call `InitializeHostState(hostStateFactory(localDeck, remoteDeck))` only after both decks are accepted and both seats are Ready. Do this before sending Start or loading the Battle scene.

- [ ] **Step 5: Convert every room/coordinator status to English sentence case**

Use exact short copy such as `Not connected`, `Host connected`, `Connecting to host`, `Opponent connected — validating deck`, `Opponent deck accepted`, `Client disconnected`, `Connection interrupted — reconnecting`, and `Both players ready — starting match`.

- [ ] **Step 6: Run networking PlayMode tests and confirm GREEN**

Run the Task 3 command.

Expected: zero failures; distinct legal decks start, invalid remote decks stay in the room but cannot Ready, and malformed payloads fail closed.

- [ ] **Step 7: Commit the protocol change**

```powershell
git add -- 'Assets/Script/Network/Transport/UANetworkRoomSession.cs' 'Assets/Script/Network/Transport/UANetworkCoordinator.cs' 'Assets/Tests/PlayMode/UANetworkBootstrapTests.cs' 'Assets/Tests/PlayMode/UANetworkCoordinatorTests.cs'
git commit -m "feat: authorize separate LAN decks"
```

---

### Task 5: Add deck selection to the Network lobby

**Files:**
- Modify: `Assets/Script/UANetworkBootstrapRuntimeOwner.cs`
- Modify: `Assets/Script/Network/Presentation/UANetworkBootstrapUI.cs`
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`

**Interfaces:**
- Produces UI method: `ConfigureDecks(IReadOnlyList<string> deckNames, Func<string, DeckSelectionResult> selectDeck)`.
- Produces value: `DeckSelectionResult` with `IsValid`, `DisplayStatus`, and an opaque selected index/name; do not expose filesystem paths to Presentation.
- Consumes Tasks 2–4 loaders, policy, and session factory.

- [ ] **Step 1: Write failing lobby UI tests**

```csharp
[UnityTest]
public IEnumerator EmptyDeckListDisablesConnectionControls()
{
    ui.ConfigureDecks(Array.Empty<string>(), _ =>
        DeckSelectionResult.Invalid("No saved decks found"));

    Assert.That(deckDropdown.interactable, Is.False);
    Assert.That(hostButton.interactable, Is.False);
    Assert.That(joinButton.interactable, Is.False);
    Assert.That(status.text, Is.EqualTo("No saved decks found"));
    yield break;
}

[UnityTest]
public IEnumerator StartingConnectionLocksDeckAndAddressInputs()
{
    ui.ConfigureDecks(new[] { "Eva Red", "Second legal deck" },
        _ => DeckSelectionResult.Valid("Deck valid — 50 cards"));
    hostButton.onClick.Invoke();

    Assert.That(deckDropdown.interactable, Is.False);
    Assert.That(addressInput.interactable, Is.False);
    Assert.That(portInput.interactable, Is.False);
    yield break;
}
```

- [ ] **Step 2: Run networking PlayMode tests and confirm RED**

Run the Task 3 PlayMode command.

Expected: compilation failure for deck-selection bindings.

- [ ] **Step 3: Implement selection before session creation**

The Runtime Owner loads the restriction snapshot, lists decks, and asks `UADeckFileStore` plus `EvaRedDeckLoader.TryLoad` to validate the selected file. It creates/replaces `UANetworkRoomSession` only while disconnected. The selected validated deck is immutable after Host/Join. `Back` disposes the room, clears the singleton, and loads `UA Main Menu`.

- [ ] **Step 4: Rebuild the Network lobby in B style**

Update the scene builder to create `Network lobby`, `Choose deck · Connect · Ready`, `Deck`, `IP address`, `Port`, `Host`, `Join`, `Room status`, `Ready`, and `Back`. Use the approved colors `#090D16`, `#101827`, `#172033`, `#C93636`, `#F8FAFC`, and `#94A3B8`; retain Canvas Scaler 1920 × 1080 and bind the TMP dropdown and buttons through serialized fields.

- [ ] **Step 5: Run PlayMode and Editor tests and confirm GREEN**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Expected: zero failed tests; scene contains one dropdown, one Back, one runtime owner, one NetworkManager, one Transport, and one EventSystem.

- [ ] **Step 6: Commit Network lobby UI**

```powershell
git add -- 'Assets/Script/UANetworkBootstrapRuntimeOwner.cs' 'Assets/Script/Network/Presentation/UANetworkBootstrapUI.cs' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Tests/PlayMode/UANetworkBootstrapTests.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'Assets/Scenes/UA/UA Network Bootstrap.unity'
git commit -m "feat: add validated deck selection to LAN lobby"
```

---

### Task 6: Add Main menu and exact scene navigation

**Files:**
- Create: `Assets/Script/UI/UAMainMenuUI.cs`
- Create: `Assets/Script/UI/UASceneBackButton.cs`
- Create: `Assets/Script/Editor/UAMainMenuSceneBuilder.cs`
- Create: `Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs`
- Create: `Assets/Scenes/UA/UA Main Menu.unity`
- Modify: `Assets/CardContent/Editor/CardContentBuildSceneOrder.cs`
- Modify: `Assets/CardContent/Runtime/UI/CardDownloadView.cs`
- Modify: `Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs`
- Modify: `Assets/Script/Editor/UANetworkBuildVerifier.cs`
- Modify: `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- Modify: `ProjectSettings/EditorBuildSettings.asset`

**Interfaces:**
- Produces constants: `UAMainMenuUI.SceneName = "UA Main Menu"`, `NetworkSceneName`, and `DeckBuilderSceneName`.
- Produces `UASceneBackButton.GoBack()` that loads Main menu.
- Changes `CardDownloadView.NextSceneName` to `UA Main Menu`.

- [ ] **Step 1: Write failing navigation/build-order tests**

```csharp
[Test]
public void BuildOrderIncludesMainMenuBeforeNetworkLobby()
{
    Assert.That(CardContentBuildSceneOrder.Paths, Is.EqualTo(new[]
    {
        "Assets/Scenes/UA/Card Content Download Bootstrap.unity",
        "Assets/Scenes/UA/UA Main Menu.unity",
        "Assets/Scenes/UA/UA Network Bootstrap.unity",
        "Assets/Scenes/UA/UA Battle Zone.unity",
        "Assets/Scenes/UA/UA Deck Builder Scene.unity"
    }));
}

[UnityTest]
public IEnumerator SettingsStaysOnMenuAndShowsComingSoon()
{
    settingsButton.onClick.Invoke();
    Assert.That(statusText.text, Is.EqualTo("Settings are coming soon"));
    Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("UA Main Menu"));
    yield break;
}
```

Inject scene-load and quit delegates into `UAMainMenuUI` for tests, matching the existing `CardDownloadView.ConfigureForTests` pattern.

- [ ] **Step 2: Run EditMode/PlayMode tests and confirm RED**

Run both commands from Task 5.

Expected: failures for the missing Main menu scene/controller and old four-scene order.

- [ ] **Step 3: Implement the minimal navigation controllers**

`UAMainMenuUI` wires four serialized Buttons and one TMP status. `Play` and `Deck builder` call the injected scene loader, `Settings` updates status only, and `Exit` invokes injected quit; production quit stops Editor Play Mode under `#if UNITY_EDITOR` and calls `Application.Quit()` otherwise. `UASceneBackButton` contains one serialized Button and one injected/default loader.

- [ ] **Step 4: Build the B-style Main menu and patch Deck builder Back**

Create the approved two-column visual hierarchy with sentence-case copy: `Union Arena`, `LAN TCG simulator`, `Play`, `Deck builder`, `Settings`, `Exit`. Add a single `Back` button and `UASceneBackButton` to Deck builder without changing its four content regions.

- [ ] **Step 5: Update startup and Build Settings**

Insert `MainMenuScenePath` at index 1, update every hard-coded scene index to named constants or the new index, set Card Content Bootstrap's next scene to Main menu, and generate exact Editor Build Settings from `CardContentBuildSceneOrder.Paths`.

- [ ] **Step 6: Run tests and the idempotent builder**

Run:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
```

Expected: zero failures; five exact scenes in order; one Main menu Canvas/EventSystem/controller; one Deck builder Back control after two builds.

- [ ] **Step 7: Commit Main menu navigation**

```powershell
git add -- 'Assets/Script/UI' 'Assets/Script/Editor/UAMainMenuSceneBuilder.cs' 'Assets/Script/Editor/Tests/UAMainMenuSceneBuilderTests.cs' 'Assets/Scenes/UA/UA Main Menu.unity' 'Assets/Scenes/UA/UA Main Menu.unity.meta' 'Assets/CardContent/Editor/CardContentBuildSceneOrder.cs' 'Assets/CardContent/Runtime/UI/CardDownloadView.cs' 'Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs' 'Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs' 'Assets/Script/Editor/UANetworkBuildVerifier.cs' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs' 'ProjectSettings/EditorBuildSettings.asset' 'Assets/Scenes/UA/UA Deck Builder Scene.unity'
git commit -m "feat: add main menu scene navigation"
```

---

### Task 7: Convert every UA scene and Selection panel to English sentence case

**Files:**
- Create: `Assets/Tests/EditMode/UAEnglishUiAuditTests.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`
- Modify: `Assets/Tests/EditMode/EffectSessionTests.cs`
- Modify: `Assets/CardContent/Runtime/UI/CardDownloadView.cs`
- Modify: `Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs`
- Modify: `Assets/Script/UANetworkBootstrapRuntimeOwner.cs`
- Modify: `Assets/Script/CardTemplate&Database/UA/UADeckBuilderUI.cs`
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs`
- Modify: `Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs`
- Modify: `Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs`
- Modify: `Assets/Script/Battle/UA/UACardSelectionModalUI.cs`
- Modify: `Assets/Script/Battle/UA/UAOptionSelectionModalUI.cs`
- Modify: `Assets/Script/Battle/UA/UAPhaseSectionUI.cs`
- Modify: `Assets/Script/Battle/UA/UAActionExecutor.cs`
- Modify: `Assets/Script/Network/Transport/UANetworkCoordinator.cs`
- Modify: `Assets/Script/Network/Transport/UANetworkRoomSession.cs`
- Modify: `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- Modify: all five `Assets/Scenes/UA/*.unity` runtime scenes through their builders/patchers.

**Interfaces:**
- No new abstraction. This task changes user-visible copy only and adds an audit test.
- Big image Effect body continues to use `fullEffect`/official Japanese content; only its heading becomes `Effect`.

- [ ] **Step 1: Add a failing English UI audit**

The audit loads every path in `CardContentBuildSceneOrder.Paths`, enumerates active/inactive `Text`, `TMP_Text`, `InputField` placeholders, and `TMP_Dropdown` options, and rejects Han/Hiragana/Katakana in UI-owned strings. The only serialized exception is the designated Big image Effect body component, identified by an exact hierarchy path rather than a broad character whitelist.

```csharp
[Test]
public void AllRuntimeSceneUiCopyIsEnglishExceptBigImageEffectBody()
{
    foreach (string path in CardContentBuildSceneOrder.Paths)
    {
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        foreach (TMP_Text text in scene.GetRootGameObjects()
                     .SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true)))
        {
            if (UiHierarchy.Path(text.transform) ==
                "Canvas/Big image section/Effect scroll/Viewport/Content/Effect body")
                continue;
            Assert.That(text.text, Does.Not.Match("[\\p{IsCJKUnifiedIdeographs}\\p{IsHiragana}\\p{IsKatakana}]"),
                $"{path}: {UiHierarchy.Path(text.transform)}");
        }
    }
}
```

In `UABattlePresenterTests.cs` and `EffectSessionTests.cs`, add one test per row of this exact expected-copy matrix; construct the named flow, capture the resulting modal/status model, and assert every listed string rather than only asserting that CJK is absent:

| Flow | Title or status | Description/options | Buttons |
|---|---|---|---|
| Mulligan | `Redraw opening hand?` | `Redraw seven cards` / `Keep opening hand` | `Redraw` / `Keep` |
| Target | `Choose a target` | `Choose {n} card(s)` | `Confirm selection` / `Cancel` |
| Discard | `Discard cards` | `Choose {n} card(s) to move to the sideline` | `Discard` / `Cancel` |
| Top-deck split | `Choose cards from the top of the deck` | `Choose up to {n} card(s) for the removal area` | `Confirm selection` / `Cancel` |
| Top-deck order | `Order cards on top of the deck` | `Select cards in top-to-bottom order` | `Confirm order` / `Cancel` |
| Raid destination | `Choose a position after Raid` | `Stay on the energy line` / `Move to the front line` | `Confirm` / `Cancel` |
| Yes / No | caller-supplied sentence-case question | caller-supplied English description | `Yes` / `No` |
| Field action | n/a | `Inspect under cards` / `Activate main` / `Attack` | n/a |
| Reconnect | `Connection interrupted — reconnecting` | n/a | n/a |

Add a parameterized audit over the fixed scene-owned copy list that rejects ordinary labels containing a second capitalized word unless that token is a proper noun or one of `IP`, `LAN`, `AP`, `BP`, `UA`, or `TCG`. This supplements the CJK audit so `Network Lobby` and `Deck Builder` fail while `Network lobby` and `Deck builder` pass.

- [ ] **Step 2: Run EditMode and networking PlayMode tests and confirm RED**

Run both test commands from Task 5.

Expected: failures listing current Chinese/Japanese scene strings and runtime prompts.

- [ ] **Step 3: Translate Card Content, Network, Battle, and Deck builder static copy**

Use sentence-case copy such as `Checking card content`, `Confirm download`, `Retry`, `Exit`, `Current bundle`, `AP draw`, `Skip block`, `Opponent AP`, `Deck count`, `Deck name`, `Card type`, and the English color/Trigger options from the spec.

- [ ] **Step 4: Translate every dynamic Selection panel producer**

Replace all user-visible `Title`, `Description`, `ConfirmText`, `CancelText`, and option labels in `UAActionExecutor`, `UAEffectSessionPresenter`, and `UABattlePresenter`. Examples:

```csharp
Title = "Choose a target";
Description = $"Choose {targetRule.Amount} card(s)";
ConfirmText = "Confirm selection";
CancelText = "Cancel";
```

```csharp
Title = "Choose cards from the top of the deck";
Description = $"Choose up to {maxOutsideCount} card(s) for the removal area";
ConfirmText = "Confirm selection";
CancelText = "Cancel";
```

Keep Japanese effect text only where the Big image Effect body binds `fullEffect`; do not copy Japanese effect prose into Selection panel descriptions.

- [ ] **Step 5: Run builders, audit, and focused UI tests and confirm GREEN**

Run the three commands from Task 6.

Expected: zero failures; no unauthorized CJK UI copy; all Selection panel assertions pass; Big image Effect body still renders Japanese effect content.

- [ ] **Step 6: Commit the English UI conversion**

```powershell
git add -- 'Assets/CardContent/Runtime/UI/CardDownloadView.cs' 'Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs' 'Assets/Script/UANetworkBootstrapRuntimeOwner.cs' 'Assets/Script/CardTemplate&Database/UA/UADeckBuilderUI.cs' 'Assets/Script/Network/Presentation/UABattlePresenter.cs' 'Assets/Script/Network/Presentation/UAEffectSessionPresenter.cs' 'Assets/Script/Network/Presentation/UAFieldCardActionMenu.cs' 'Assets/Script/Network/Presentation/UAYesNoConfirmationDialog.cs' 'Assets/Script/Battle/UA/UACardSelectionModalUI.cs' 'Assets/Script/Battle/UA/UAOptionSelectionModalUI.cs' 'Assets/Script/Battle/UA/UAPhaseSectionUI.cs' 'Assets/Script/Battle/UA/UAActionExecutor.cs' 'Assets/Script/Network/Transport/UANetworkCoordinator.cs' 'Assets/Script/Network/Transport/UANetworkRoomSession.cs' 'Assets/Script/Editor/UANetworkSceneBuilder.cs' 'Assets/Tests/EditMode/UAEnglishUiAuditTests.cs' 'Assets/Tests/EditMode/EffectSessionTests.cs' 'Assets/Tests/PlayMode/UABattlePresenterTests.cs' 'Assets/Scenes/UA'
git commit -m "feat: convert UA runtime UI to English"
```

---

### Task 8: End-to-end verification and final branch audit

**Files:**
- Modify only if verification exposes a defect in files already listed above.
- Review: `docs/superpowers/specs/2026-09-16-ui-link-and-deck-selection-design.md`
- Review: `docs/research/2026-09-16-union-arena-card-usage-restrictions.md`

**Interfaces:**
- Consumes every task output; produces no new feature interface.

- [ ] **Step 1: Run all relevant automated tests fresh**

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
```

Expected: every command exits 0; Unity XML reports zero failures; builder reports exact scene order and no duplicate components.

- [ ] **Step 2: Run source and serialized-copy audits**

```powershell
rg -n 'm_Text:|m_text:' Assets/Scenes/UA -g '*.unity' | rg '\\u[0-9A-Fa-f]{4}|[^\x00-\x7F]'
rg -n '"[^"\r\n]*[\p{Han}\p{Hiragana}\p{Katakana}][^"\r\n]*"' Assets/CardContent/Runtime Assets/Script -g '*.cs'
```

Expected: scene search returns only the exact Big image Effect-body exception if serialized with content; source search returns only official card data/parser constants, comments, logs that are not shown in UI, and the audited Big image effect path. Any UI producer hit must be fixed before completion.

- [ ] **Step 3: Perform the two-instance manual acceptance pass**

1. Start from Card Content Bootstrap and confirm it enters Main menu.
2. Check `Play`, `Deck builder`, `Settings`, `Exit`, and both Back buttons.
3. Save two different legal decks; confirm an officially restricted over-cap deck cannot be saved.
4. Start Host and Client with different legal decks; confirm the dropdown locks after connection starts.
5. Confirm both decks are accepted and each player's authoritative deck matches their selection.
6. Exercise Mulligan, Raid, Trigger, target, discard, deck-order, Yes/No, reconnect, and field-card Selection panels; verify English sentence case.
7. Confirm only Big image Effect body remains Japanese.
8. Repeat layout inspection at 1920 × 1080 and 1280 × 720.

Expected: all eight checks pass without stale network objects, clipped controls, non-English UI prompts, or restriction bypasses.

- [ ] **Step 4: Audit the diff and unrelated dirty files**

```powershell
git diff --check main...HEAD
git status --short
git diff --stat main...HEAD
```

Expected: no whitespace errors; branch changes are limited to the spec/research/plan and files explicitly listed in this plan. Pre-existing `.plastic`, card-catalog JSON, font, Recovery, `.superpowers`, `tmp`, and unrelated `docs/audits` changes remain uncommitted and untouched.

- [ ] **Step 5: Commit only verification-driven fixes**

If Step 1–4 required an in-scope correction, stage only the named files and commit:

```powershell
git commit -m "fix: complete UI and deck validation acceptance"
```

If no files changed, do not create an empty commit.
