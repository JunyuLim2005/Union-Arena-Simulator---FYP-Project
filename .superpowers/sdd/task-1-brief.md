### Task 1: Reconcile one component-bound preview per zone

**Files:**
- Modify: `Assets/Script/Network/Presentation/UABattlePresenter.cs`
- Modify: `Assets/Tests/PlayMode/UABattlePresenterTests.cs`

**Interfaces:**
- Consumes: `PlayerStateSnapshot.Deck`, `.Outside`, `.Removed`, `GetOrCreateVisual(string)`, `ApplyIdentity(GameObject,string)`, and real zone `Transform`s.
- Produces: serialized `playerDeck`, `opponentDeck`; `ReconcileTopPreview(ZoneSnapshot, Transform, ISet<string>, string)`; parent-relative preview placement.

- [ ] **Step 1: Add fixture roots and failing top-preview tests**

Add `PlayerDeck` and `OpponentDeck` to `PresenterFixture`, create them in `CreatePresenterFixture`, and bind them as `playerDeck` and `opponentDeck`. Create all six Deck/Outside/Removed fixture roots with this helper so the tests exercise UI parenting rather than plain Transforms:

```csharp
private static RectTransform RectChild(GameObject parent, string name)
{
    var child = new GameObject(name, typeof(RectTransform));
    child.transform.SetParent(parent.transform, false);
    return child.GetComponent<RectTransform>();
}
```

Add this behavioral test:

```csharp
[Test]
public void PublicZonesShowOnlyTopPreviewAndDeckShowsOneOpaqueBack()
{
    PresenterFixture fixture = CreatePresenterFixture();
    ZoneSnapshot deck = new ZoneSnapshot(34, Array.Empty<CardSnapshot>());
    CardSnapshot graveBottom = Card("grave-bottom", "DEF/GB", null, 0,
        CardZone.Outside, 0);
    CardSnapshot graveTop = Card("grave-top", "DEF/GT", null, 0,
        CardZone.Outside, 1);
    CardSnapshot removeBottom = Card("remove-bottom", "DEF/RB", null, 0,
        CardZone.Removed, 0);
    CardSnapshot removeTop = Card("remove-top", "DEF/RT", null, 0,
        CardZone.Removed, 1);

    fixture.Presenter.ApplySnapshot(Snapshot(1,
        Player(0, deck: deck, outside: Zone(graveBottom, graveTop),
            removed: Zone(removeBottom, removeTop)),
        Player(1, deck: deck)));

    Assert.That(ActivePreviewCount(fixture.PlayerDeck), Is.EqualTo(1));
    Assert.That(FindPresented(fixture.PlayerOutside, "grave-top"), Is.Not.Null);
    Assert.That(FindPresented(fixture.PlayerOutside, "grave-bottom"), Is.Null);
    Assert.That(FindPresented(fixture.PlayerRemoved, "remove-top"), Is.Not.Null);
    Assert.That(FindPresented(fixture.PlayerRemoved, "remove-bottom"), Is.Null);
    Assert.That(ActivePreviewCount(fixture.OpponentDeck), Is.EqualTo(1));
}
```

Add a second test using RectTransform roots with Label and Count children:

```csharp
[Test]
public void TopPreviewIsAComponentChildBehindLabelsAndDoesNotBlockClicks()
{
    PresenterFixture fixture = CreatePresenterFixture();
    Transform label = Child(fixture.PlayerOutside.gameObject, "Label");
    Transform count = Child(fixture.PlayerOutside.gameObject, "Count");
    fixture.Presenter.ApplySnapshot(Snapshot(1,
        Player(0, outside: Zone(Card("top", "DEF/TOP", null, 0,
            CardZone.Outside, 0))), Player(1)));

    Transform preview = FindPresented(fixture.PlayerOutside, "top");
    Assert.That(preview.parent, Is.SameAs(fixture.PlayerOutside));
    Assert.That(preview.GetSiblingIndex(), Is.LessThan(label.GetSiblingIndex()));
    Assert.That(preview.GetSiblingIndex(), Is.LessThan(count.GetSiblingIndex()));
    Assert.That(preview.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
    Vector3 before = preview.position;
    fixture.PlayerOutside.position += new Vector3(73f, 41f, 0f);
    Assert.That(preview.position - before,
        Is.EqualTo(new Vector3(73f, 41f, 0f)));
}
```

`ActivePreviewCount` counts active direct children excluding Label and Count.

- [ ] **Step 2: Run focused tests and verify RED**

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics `
  -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' `
  -runTests -testPlatform PlayMode `
  -testFilter 'FYP.UA.Networking.Tests.UABattlePresenterTests.PublicZonesShowOnlyTopPreviewAndDeckShowsOneOpaqueBack;FYP.UA.Networking.Tests.UABattlePresenterTests.TopPreviewIsAComponentChildBehindLabelsAndDoesNotBlockClicks' `
  -testResults 'TestResults-ZoneTopPreview-Red.xml' `
  -logFile 'Logs/zone-top-preview-red.log'
```

Expected: RED because Deck roots do not exist and all Outside/Removed cards are currently reconciled.

- [ ] **Step 3: Implement top-only reconciliation**

Add:

```csharp
[SerializeField] private Transform playerDeck;
[SerializeField] private Transform opponentDeck;
```

Keep Hand/Life/field calls unchanged. Replace the Outside/Removed calls in `ReconcilePlayer` with:

```csharp
string side = player.Id.Value.ToString();
ReconcileTopPreview(player.Deck,
    local ? playerDeck : opponentDeck, desired, "deck-back:" + side);
ReconcileTopPreview(player.Outside,
    local ? playerOutside : opponentOutside, desired, null);
ReconcileTopPreview(player.Removed,
    local ? playerRemoved : opponentRemoved, desired, null);
```

Extract the current loop body into `ReconcileCard(CardSnapshot, Transform, ISet<string>, bool, bool)`, where the final flag selects preview placement. Implement:

```csharp
private void ReconcileTopPreview(ZoneSnapshot zone, Transform root,
    ISet<string> desired, string deckBackKey)
{
    if (zone == null || root == null || zone.Count <= 0)
        return;
    if (deckBackKey != null)
    {
        if (!desired.Add(deckBackKey)) return;
        GameObject back = GetOrCreateVisual(deckBackKey);
        back.name = deckBackKey;
        PlaceZonePreview(back, root);
        ApplyIdentity(back, null);
        return;
    }
    CardSnapshot top = zone.Cards.LastOrDefault();
    if (top != null && !string.IsNullOrWhiteSpace(top.DefinitionId))
        ReconcileCard(top, root, desired, false, true);
}

private static void PlaceZonePreview(GameObject visual, Transform root)
{
    visual.transform.SetParent(root, false);
    if (visual.transform is RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
    else visual.transform.localPosition = Vector3.zero;
    visual.transform.localScale = Vector3.one;
    visual.transform.localRotation = Quaternion.identity;
    visual.transform.SetAsFirstSibling();
    CanvasGroup group = visual.GetComponent<CanvasGroup>() ??
        visual.AddComponent<CanvasGroup>();
    group.blocksRaycasts = false;
    group.interactable = false;
}
```

Normal non-preview reconciliation must restore `CanvasGroup.blocksRaycasts = true`. Include both Deck roots in `RetireLegacyVisuals`. Do not add coordinates.

- [ ] **Step 4: Verify GREEN and full presenter regression**

Run Step 2 with `TestResults-ZoneTopPreview-Green.xml`, then run all `UABattlePresenterTests` to `TestResults-ZoneTopPreview-Presenter.xml`. Update old Outside/Removed assertions to expect only the final card, without weakening hand/field/recovery assertions.

- [ ] **Step 5: Commit Task 1**

```powershell
git add -- 'Assets/Script/Network/Presentation/UABattlePresenter.cs' `
  'Assets/Tests/PlayMode/UABattlePresenterTests.cs'
git commit -m 'fix: bind public zone top previews to components'
```

---

