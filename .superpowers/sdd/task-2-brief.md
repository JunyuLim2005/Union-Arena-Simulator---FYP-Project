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

