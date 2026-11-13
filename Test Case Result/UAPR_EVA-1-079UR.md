# UAPR/EVA-1-079UR - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **17**; Pass: **17**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UAPR_EVA-1-079UR.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_055 | Eva079AttackEndReturnsUpToTwoOwnerVisibleCardsAndReactivatesOnlyForTwo | Assertions must hold: Attack End Returns Up To Two Owner Visible Cards And Reactivates Only For Two. | Unity/NUnit: Passed; duration 0.033295 s. | Pass |
| AUTO_056 | Eva079IsAttackEndEligibleOnlyWithFaceDownAttachments | Assertions must hold: Is Attack End Eligible Only With Face Down Attachments. | Unity/NUnit: Passed; duration 0.003727 s. | Pass |
| AUTO_057 | Eva079OneUnderCardRemovesZeroCardBpAndImpactBonuses | Assertions must hold: One Under Card Removes Zero Card Bp And Impact Bonuses. | Unity/NUnit: Passed; duration 0.006765 s. | Pass |
| AUTO_058 | Eva079OwnerCanReorderOnlyTheUnreturnedFaceDownCards | Assertions must hold: Owner Can Reorder Only The Unreturned Face Down Cards. | Unity/NUnit: Passed; duration 0.012092 s. | Pass |
| AUTO_059 | Eva079PublicRevealContainsOnlyTheReturnedCards | Assertions must hold: Public Reveal Contains Only The Returned Cards. | Unity/NUnit: Passed; duration 0.008343 s. | Pass |
| AUTO_060 | Eva079RaidAttachesAtMostOneRedReiPerRequiredEnergy | Assertions must hold: Raid Attaches At Most One Red Rei Per Required Energy. | Unity/NUnit: Passed; duration 0.010459 s. | Pass |
| AUTO_061 | Eva079RaidStackAndAttachmentsLeaveToOwnerOutsideTogether | Assertions must hold: Raid Stack And Attachments Leave To Owner Outside Together. | Unity/NUnit: Passed; duration 0.003670 s. | Pass |
| AUTO_062 | Eva079TriggerTargetProtectionStartsAtFourUnderCards(3,True) | Assertions must hold: Trigger Target Protection Starts At Four Under Cards. | Unity/NUnit: Passed; duration 0.009615 s. | Pass |
| AUTO_063 | Eva079TriggerTargetProtectionStartsAtFourUnderCards(4,False) | Assertions must hold: Trigger Target Protection Starts At Four Under Cards. | Unity/NUnit: Passed; duration 0.004218 s. | Pass |
| AUTO_064 | Eva079WithNoUnderCardsGetsOwnTurnBpAndImpactThreeOnly | Assertions must hold: With No Under Cards Gets Own Turn Bp And Impact Three Only. | Unity/NUnit: Passed; duration 0.008578 s. | Pass |
| AUTO_075 | NormallyPlayedRaidCardsDoNotEnablePostRaidAbilities | Assertions must hold: Normally Played Raid Cards Do Not Enable Post Raid Abilities. | Unity/NUnit: Passed; duration 0.007332 s. | Pass |
| AUTO_088 | SidelinedEffectCompletesBeforeEva079AttackEndEffect | Assertions must hold: Sidelined Effect Completes Before Eva079 Attack End Effect. | Unity/NUnit: Passed; duration 0.005767 s. | Pass |
| AUTO_095 | Eva079ReportCase07RaidTriggerBranchesAndEligibility("hand") | Assertions must hold: Report Case07 Raid Trigger Branches And Eligibility. | Unity/NUnit: Passed; duration 0.017923 s. | Pass |
| AUTO_096 | Eva079ReportCase07RaidTriggerBranchesAndEligibility("raid-stay") | Assertions must hold: Report Case07 Raid Trigger Branches And Eligibility. | Unity/NUnit: Passed; duration 0.006808 s. | Pass |
| AUTO_097 | Eva079ReportCase07RaidTriggerBranchesAndEligibility("raid-move") | Assertions must hold: Report Case07 Raid Trigger Branches And Eligibility. | Unity/NUnit: Passed; duration 0.006575 s. | Pass |
| AUTO_098 | Eva079ReportCase07RaidTriggerBranchesAndEligibility("insufficient-energy") | Assertions must hold: Report Case07 Raid Trigger Branches And Eligibility. | Unity/NUnit: Passed; duration 0.008628 s. | Pass |
| AUTO_099 | Eva079ReportCase07RaidTriggerBranchesAndEligibility("wrong-base") | Assertions must hold: Report Case07 Raid Trigger Branches And Eligibility. | Unity/NUnit: Passed; duration 0.003953 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_079_01 | AUTO_060 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_079_02 | AUTO_060 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_079_03 | AUTO_057, AUTO_064 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_079_04 | AUTO_062, AUTO_063 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_079_05 | AUTO_055 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_079_06 | AUTO_057, AUTO_058, AUTO_059 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_079_07 | AUTO_095, AUTO_096, AUTO_097, AUTO_098, AUTO_099 | Pass | Dedicated report-case automation executed: 5 parameterised instance(s). Review the listed source assertions and any remaining integration requirements. |

## Exact execution references

### AUTO_055

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva079AttackEndReturnsUpToTwoOwnerVisibleCardsAndReactivatesOnlyForTwo`
- Original test-case ID: `2077`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:752`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_056

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva079IsAttackEndEligibleOnlyWithFaceDownAttachments`
- Original test-case ID: `2082`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:952`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_057

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva079OneUnderCardRemovesZeroCardBpAndImpactBonuses`
- Original test-case ID: `2073`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:700`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_058

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva079OwnerCanReorderOnlyTheUnreturnedFaceDownCards`
- Original test-case ID: `2078`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:803`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_059

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva079PublicRevealContainsOnlyTheReturnedCards`
- Original test-case ID: `2079`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:865`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_060

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva079RaidAttachesAtMostOneRedReiPerRequiredEnergy`
- Original test-case ID: `2071`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:619`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_061

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva079RaidStackAndAttachmentsLeaveToOwnerOutsideTogether`
- Original test-case ID: `2080`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:917`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_062

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva079TriggerTargetProtectionStartsAtFourUnderCards(3,True)`
- Original test-case ID: `2074`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:726`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_063

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva079TriggerTargetProtectionStartsAtFourUnderCards(4,False)`
- Original test-case ID: `2075`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:726`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_064

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva079WithNoUnderCardsGetsOwnTurnBpAndImpactThreeOnly`
- Original test-case ID: `2072`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:671`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_075

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.NormallyPlayedRaidCardsDoNotEnablePostRaidAbilities`
- Original test-case ID: `2062`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:288`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_088

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.SidelinedEffectCompletesBeforeEva079AttackEndEffect`
- Original test-case ID: `2070`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:585`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_095

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva079ReportCase07RaidTriggerBranchesAndEligibility("hand")`
- Original test-case ID: `2336`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:219`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_096

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva079ReportCase07RaidTriggerBranchesAndEligibility("raid-stay")`
- Original test-case ID: `2337`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:219`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_097

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva079ReportCase07RaidTriggerBranchesAndEligibility("raid-move")`
- Original test-case ID: `2338`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:219`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_098

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva079ReportCase07RaidTriggerBranchesAndEligibility("insufficient-energy")`
- Original test-case ID: `2339`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:219`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_099

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva079ReportCase07RaidTriggerBranchesAndEligibility("wrong-base")`
- Original test-case ID: `2340`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:219`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

