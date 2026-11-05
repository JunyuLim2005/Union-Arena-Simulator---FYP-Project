### Task 1: Ordered Match Setup and Fixed EVA Deck Order

**Files:**
- Modify: `Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs`
- Create: `Assets/Script/Network/Domain/Tutorial/UATutorialDeckOrder.cs`
- Create: `Assets/Tests/EditMode/UATutorialDeckOrderTests.cs`

**Interfaces:**
- Produces: `MatchSetupEngine.CreateOrdered(string, EvaRedDeckDefinition, EvaRedDeckDefinition, int)`
- Produces: `UATutorialDeckOrder.CreatePlayerZero(EvaRedDeckDefinition)` and `CreatePlayerOne(EvaRedDeckDefinition)`
- Preserves: existing `MatchSetupEngine.Create(string, EvaRedDeckDefinition, EvaRedDeckDefinition, int)` shuffle behavior and public signature.

- [ ] **Step 1: Write failing ordered-setup tests**

Add tests that build `EvaRedFixture.CreateDeck()`, call both order factories, then assert:

```csharp
[Test]
public void OrderedSetupDealsExactTutorialZones()
{
    EvaRedDeckDefinition source = EvaRedFixture.CreateDeck();
    MatchState state = MatchSetupEngine.CreateOrdered(
        "tutorial-order",
        UATutorialDeckOrder.CreatePlayerZero(source),
        UATutorialDeckOrder.CreatePlayerOne(source),
        12012);

    Assert.That(state.Player(0).Hand.Select(CardId), Is.EqualTo(new[]
    {
        "UA44BT/EVA-1-069C", "UA44BT/EVA-1-069C",
        "UA44BT/EVA-1-071R", "UA44BT/EVA-1-074U",
        "UA44BT/EVA-1-080SR★", "UA44BT/EVA-1-094C",
        "UA44BT/EVA-1-100U"
    }));

    Assert.That(MatchSetupEngine.DecideMulligan(
        state, new PlayerId(0), false).Accepted, Is.True);
    Assert.That(MatchSetupEngine.DecideMulligan(
        state, new PlayerId(1), false).Accepted, Is.True);

    Assert.That(state.Player(0).Life.Select(CardId), Is.EqualTo(new[]
    {
        "UA44BT/EVA-1-084C", "UA44BT/EVA-1-075R",
        "UA44BT/EVA-1-071R", "UA44BT/EVA-1-080SR★",
        "UA44BT/EVA-1-094C", "UA44ST/EVA-1-105SR",
        "UAPR/EVA-1-070U"
    }));
    Assert.That(state.Player(0).Deck.Take(2).Select(CardId),
        Is.EqualTo(new[]
        {
            "UA44BT/EVA-1-085R", "UA44BT/EVA-1-074U"
        }));
}

[Test]
public void TutorialOrderPreservesExactSourceMultiset()
{
    EvaRedDeckDefinition source = EvaRedFixture.CreateDeck();
    foreach (EvaRedDeckDefinition arranged in new[]
    {
        UATutorialDeckOrder.CreatePlayerZero(source),
        UATutorialDeckOrder.CreatePlayerOne(source)
    })
    {
        Assert.That(arranged.CardIds.Count, Is.EqualTo(50));
        Assert.That(arranged.CardIds.GroupBy(CardNumber.Normalize)
            .ToDictionary(group => group.Key, group => group.Count()),
            Is.EqualTo(source.CardIds.GroupBy(CardNumber.Normalize)
                .ToDictionary(group => group.Key, group => group.Count())));
    }
}

private static string CardId(CardState card) => card.Definition.CardId;
```

- [ ] **Step 2: Run the focused tests and verify RED**

Run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Tools\RunUnityTests.ps1 -Platform EditMode -AssemblyNames FYP.UA.MatchCore.Tests
```

Expected: exit non-zero; compiler reports `CreateOrdered` and `UATutorialDeckOrder` do not exist.

- [ ] **Step 3: Add the minimal ordered setup seam**

Refactor `MatchSetupEngine.Create` so the existing method calls this private method with `shuffle: true`:

```csharp
private static MatchState CreateCore(
    string matchId,
    EvaRedDeckDefinition playerZeroDeck,
    EvaRedDeckDefinition playerOneDeck,
    int seed,
    bool shuffle)
```

Then add:

```csharp
public static MatchState CreateOrdered(
    string matchId,
    EvaRedDeckDefinition playerZeroDeck,
    EvaRedDeckDefinition playerOneDeck,
    int seed)
{
    return CreateCore(matchId, playerZeroDeck, playerOneDeck, seed,
        shuffle: false);
}
```

Inside `CreateCore`, keep every existing validation and deal call unchanged; wrap only the two existing `Shuffle` calls:

```csharp
if (shuffle)
{
    Shuffle(state, playerZero.Deck);
    Shuffle(state, playerOne.Deck);
}
```

- [ ] **Step 4: Implement exact fixed order extraction**

Create `UATutorialDeckOrder` with the exact arrays from the design. `Arrange` must remove one matching occurrence from a mutable copy for every fixed id and throw if the source lacks it; append untouched source occurrences in original order and canonicalize the result:

```csharp
private static EvaRedDeckDefinition Arrange(
    EvaRedDeckDefinition source,
    IEnumerable<string> fixedPrefix)
{
    if (source == null)
        throw new ArgumentNullException(nameof(source));

    var remaining = new List<string>(source.CardIds);
    var ordered = new List<string>(source.CardIds.Count);
    foreach (string cardId in fixedPrefix)
    {
        int index = remaining.FindIndex(candidate =>
            string.Equals(candidate, cardId, StringComparison.Ordinal));
        if (index < 0)
            throw new ArgumentException(
                $"Tutorial card '{cardId}' is missing from the deck.",
                nameof(source));
        ordered.Add(remaining[index]);
        remaining.RemoveAt(index);
    }
    ordered.AddRange(remaining);
    if (ordered.Count != 50)
        throw new ArgumentException(
            "Tutorial requires a 50-card deck.", nameof(source));
    return EvaRedDeckCanonicalizer.Create(ordered, source.Catalog);
}
```

Expose these ids for the Director and opponent, then use the exact prefixes below. The first 7 are opening hand, next 7 are Life, and final 2 are the relevant top-deck draws:

```csharp
public const string Eva069 = "UA44BT/EVA-1-069C";
public const string Eva071 = "UA44BT/EVA-1-071R";
public const string Eva074 = "UA44BT/EVA-1-074U";
public const string Eva075 = "UA44BT/EVA-1-075R";
public const string Eva080 = "UA44BT/EVA-1-080SR★";
public const string Eva084 = "UA44BT/EVA-1-084C";
public const string Eva085 = "UA44BT/EVA-1-085R";
public const string Eva094 = "UA44BT/EVA-1-094C";
public const string Eva100 = "UA44BT/EVA-1-100U";
public const string Eva105 = "UA44ST/EVA-1-105SR";
public const string Eva070Promo = "UAPR/EVA-1-070U";

private static readonly string[] PlayerZeroPrefix =
{
    Eva069, Eva069, Eva071, Eva074, Eva080, Eva094, Eva100,
    Eva084, Eva075, Eva071, Eva080, Eva094, Eva105, Eva070Promo,
    Eva085, Eva074
};

private static readonly string[] PlayerOnePrefix =
{
    Eva074, Eva069, Eva071, Eva080, Eva094, Eva100, Eva105,
    Eva069, Eva075, Eva071, Eva080, Eva094, Eva105, Eva070Promo,
    Eva084, Eva085
};
```

- [ ] **Step 5: Run MatchCore tests and verify GREEN**

Run the Task 1 command again.

Expected: `FYP.UA.MatchCore.Tests` passes with the two new tests; existing shuffle tests remain green.

- [ ] **Step 6: Commit Task 1**

```powershell
git add -- 'Assets/Script/Network/Domain/Engine/MatchSetupEngine.cs' 'Assets/Script/Network/Domain/Tutorial/UATutorialDeckOrder.cs' 'Assets/Tests/EditMode/UATutorialDeckOrderTests.cs'
git commit -m "feat: add deterministic EVA tutorial setup"
```

---

