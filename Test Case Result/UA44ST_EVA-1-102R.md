# UA44ST/EVA-1-102R - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **6**; Pass: **6**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UA44ST_EVA-1-102R.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_027 | EvaActiveTriggerUsesOpaqueFriendlyTargetAndExpiresEndOfTurn("UA44ST/EVA-1-102R") | Assertions must hold: Eva Active Trigger Uses Opaque Friendly Target And Expires End Of Turn. | Unity/NUnit: Passed; duration 0.011677 s. | Pass |
| AUTO_065 | Eva102CanKeepNoneAndActiveTriggerUsesPrintedBehavior | Assertions must hold: Can Keep None And Active Trigger Uses Printed Behavior. | Unity/NUnit: Passed; duration 0.005945 s. | Pass |
| AUTO_066 | Eva102KeepsAnyNumberOfTopTwoInChosenOrderAndOutsidesRest | Assertions must hold: Keeps Any Number Of Top Two In Chosen Order And Outsides Rest. | Unity/NUnit: Passed; duration 0.010309 s. | Pass |
| AUTO_109 | Eva102ReportCase02ShortDeckPreservesEveryCard(0,False) | Assertions must hold: Report Case02 Short Deck Preserves Every Card. | Unity/NUnit: Passed; duration 0.005230 s. | Pass |
| AUTO_110 | Eva102ReportCase02ShortDeckPreservesEveryCard(1,False) | Assertions must hold: Report Case02 Short Deck Preserves Every Card. | Unity/NUnit: Passed; duration 0.005126 s. | Pass |
| AUTO_111 | Eva102ReportCase02ShortDeckPreservesEveryCard(1,True) | Assertions must hold: Report Case02 Short Deck Preserves Every Card. | Unity/NUnit: Passed; duration 0.004911 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_102_01 | AUTO_065, AUTO_066 | Pass | Keeping all and keeping none are checked; verify the one-card retention variation separately. |
| UA_EFFECT_102_02 | AUTO_109, AUTO_110, AUTO_111 | Pass | Dedicated report-case automation executed: 3 parameterised instance(s). Review the listed source assertions and any remaining integration requirements. |
| UA_EFFECT_102_03 | AUTO_027 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |

## Exact execution references

### AUTO_027

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.EvaActiveTriggerUsesOpaqueFriendlyTargetAndExpiresEndOfTurn("UA44ST/EVA-1-102R")`
- Original test-case ID: `1999`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:229`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_065

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva102CanKeepNoneAndActiveTriggerUsesPrintedBehavior`
- Original test-case ID: `2057`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:178`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_066

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva102KeepsAnyNumberOfTopTwoInChosenOrderAndOutsidesRest`
- Original test-case ID: `2056`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:118`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_109

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva102ReportCase02ShortDeckPreservesEveryCard(0,False)`
- Original test-case ID: `2311`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:96`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_110

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva102ReportCase02ShortDeckPreservesEveryCard(1,False)`
- Original test-case ID: `2312`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:96`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_111

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva102ReportCase02ShortDeckPreservesEveryCard(1,True)`
- Original test-case ID: `2313`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:96`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

