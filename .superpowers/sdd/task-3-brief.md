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

