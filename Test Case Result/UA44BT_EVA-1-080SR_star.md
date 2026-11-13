# UA44BT/EVA-1-080SR★ - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **8**; Pass: **8**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UA44BT_EVA-1-080SR_star.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_015 | Eva080ActivationRequiresSourceInFrontLine | Assertions must hold: Activation Requires Source In Front Line. | Unity/NUnit: Passed; duration 0.002277 s. | Pass |
| AUTO_016 | Eva080DiscountWaitsForNextMatchingHandCharacterPerFaqQ1746 | Assertions must hold: Discount Waits For Next Matching Hand Character Per Faq Q1746. | Unity/NUnit: Passed; duration 0.011417 s. | Pass |
| AUTO_017 | Eva080FrontActivationRetiresSelfDrawsTwoAndMayRetireEnemyFront | Assertions must hold: Front Activation Retires Self Draws Two And May Retire Enemy Front. | Unity/NUnit: Passed; duration 0.010100 s. | Pass |
| AUTO_018 | Eva080RaidsNamedReiActiveIntoFrontLine | Assertions must hold: Raids Named Rei Active Into Front Line. | Unity/NUnit: Passed; duration 0.005544 s. | Pass |
| AUTO_019 | Eva080RaidTriggerOffersOpaqueHandOrEligibleRaidChoice | Assertions must hold: Raid Trigger Offers Opaque Hand Or Eligible Raid Choice. | Unity/NUnit: Passed; duration 0.015625 s. | Pass |
| AUTO_020 | Eva080RejectsRaidAgainstCharacterWithoutPrintedReiName | Assertions must hold: Rejects Raid Against Character Without Printed Rei Name. | Unity/NUnit: Passed; duration 0.004731 s. | Pass |
| AUTO_030 | MultipleEva080DiscountsStackOnAndExpireWithNextMatchingUse | Assertions must hold: Multiple Eva080 Discounts Stack On And Expire With Next Matching Use. | Unity/NUnit: Passed; duration 0.058552 s. | Pass |
| AUTO_075 | NormallyPlayedRaidCardsDoNotEnablePostRaidAbilities | Assertions must hold: Normally Played Raid Cards Do Not Enable Post Raid Abilities. | Unity/NUnit: Passed; duration 0.007332 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_080_01 | AUTO_018 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_080_02 | AUTO_017 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_080_03 | AUTO_015 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_080_04 | AUTO_016, AUTO_030 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_080_05 | AUTO_017, AUTO_019 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |

## Exact execution references

### AUTO_015

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva080ActivationRequiresSourceInFrontLine`
- Original test-case ID: `2012`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:555`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_016

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva080DiscountWaitsForNextMatchingHandCharacterPerFaqQ1746`
- Original test-case ID: `2011`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:518`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_017

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva080FrontActivationRetiresSelfDrawsTwoAndMayRetireEnemyFront`
- Original test-case ID: `2010`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:481`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_018

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva080RaidsNamedReiActiveIntoFrontLine`
- Original test-case ID: `2007`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:423`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_019

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva080RaidTriggerOffersOpaqueHandOrEligibleRaidChoice`
- Original test-case ID: `2009`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:463`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_020

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva080RejectsRaidAgainstCharacterWithoutPrintedReiName`
- Original test-case ID: `2008`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:444`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_030

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.MultipleEva080DiscountsStackOnAndExpireWithNextMatchingUse`
- Original test-case ID: `2013`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:570`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_075

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.NormallyPlayedRaidCardsDoNotEnablePostRaidAbilities`
- Original test-case ID: `2062`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:288`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

