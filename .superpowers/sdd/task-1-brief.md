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

