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

