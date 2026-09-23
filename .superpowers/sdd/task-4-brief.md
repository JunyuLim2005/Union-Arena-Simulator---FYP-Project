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

