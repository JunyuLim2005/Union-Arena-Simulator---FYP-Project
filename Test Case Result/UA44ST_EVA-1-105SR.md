# UA44ST/EVA-1-105SR - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **18**; Pass: **18**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UA44ST_EVA-1-105SR.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_067 | Eva105DecliningDiscardDoesNotOfferOutsideDeployment | Assertions must hold: Declining Discard Does Not Offer Outside Deployment. | Unity/NUnit: Passed; duration 0.013907 s. | Pass |
| AUTO_068 | Eva105DeploymentInvokesThePlayedReisPrintedOnPlayAbility | Assertions must hold: Deployment Invokes The Played Reis Printed On Play Ability. | Unity/NUnit: Passed; duration 0.009962 s. | Pass |
| AUTO_069 | Eva105HasRaidTriggerAndDoubleBlocksExactlyTwicePerTurn | Assertions must hold: Has Raid Trigger And Double Blocks Exactly Twice Per Turn. | Unity/NUnit: Passed; duration 0.006979 s. | Pass |
| AUTO_070 | Eva105SidelinedByImpactWaitsForDamageAndTriggersToFinish | Assertions must hold: Sidelined By Impact Waits For Damage And Triggers To Finish. | Unity/NUnit: Passed; duration 0.005635 s. | Pass |
| AUTO_071 | Eva105SidelinedDuringAnotherEffectWaitsUntilThatEffectCompletes | Assertions must hold: Sidelined During Another Effect Waits Until That Effect Completes. | Unity/NUnit: Passed; duration 0.004875 s. | Pass |
| AUTO_072 | Eva105WhenSidelinedDrawsTwoThenMayDiscardAndPlayLowCostRedReiRested | Assertions must hold: When Sidelined Draws Two Then May Discard And Play Low Cost Red Rei Rested. | Unity/NUnit: Passed; duration 0.006582 s. | Pass |
| AUTO_075 | NormallyPlayedRaidCardsDoNotEnablePostRaidAbilities | Assertions must hold: Normally Played Raid Cards Do Not Enable Post Raid Abilities. | Unity/NUnit: Passed; duration 0.007332 s. | Pass |
| AUTO_078 | RaidStateAuthorizesQueuedEva105SidelinedEffectAtEventTime | Assertions must hold: Raid State Authorizes Queued Eva105 Sidelined Effect At Event Time. | Unity/NUnit: Passed; duration 0.008825 s. | Pass |
| AUTO_088 | SidelinedEffectCompletesBeforeEva079AttackEndEffect | Assertions must hold: Sidelined Effect Completes Before Eva079 Attack End Effect. | Unity/NUnit: Passed; duration 0.005767 s. | Pass |
| AUTO_112 | Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges("wrong-base") | Assertions must hold: Report Case02 Invalid Raid Rejects Without State Changes. | Unity/NUnit: Passed; duration 0.004326 s. | Pass |
| AUTO_113 | Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges("insufficient-ap") | Assertions must hold: Report Case02 Invalid Raid Rejects Without State Changes. | Unity/NUnit: Passed; duration 0.003094 s. | Pass |
| AUTO_114 | Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges("insufficient-energy") | Assertions must hold: Report Case02 Invalid Raid Rejects Without State Changes. | Unity/NUnit: Passed; duration 0.004630 s. | Pass |
| AUTO_115 | Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges("invalid-move-replacement") | Assertions must hold: Report Case02 Invalid Raid Rejects Without State Changes. | Unity/NUnit: Passed; duration 0.003284 s. | Pass |
| AUTO_116 | Eva105ReportCase06RaidTriggerBranchesAndEligibility("hand") | Assertions must hold: Report Case06 Raid Trigger Branches And Eligibility. | Unity/NUnit: Passed; duration 0.003947 s. | Pass |
| AUTO_117 | Eva105ReportCase06RaidTriggerBranchesAndEligibility("raid-stay") | Assertions must hold: Report Case06 Raid Trigger Branches And Eligibility. | Unity/NUnit: Passed; duration 0.002954 s. | Pass |
| AUTO_118 | Eva105ReportCase06RaidTriggerBranchesAndEligibility("raid-move") | Assertions must hold: Report Case06 Raid Trigger Branches And Eligibility. | Unity/NUnit: Passed; duration 0.003610 s. | Pass |
| AUTO_119 | Eva105ReportCase06RaidTriggerBranchesAndEligibility("insufficient-energy") | Assertions must hold: Report Case06 Raid Trigger Branches And Eligibility. | Unity/NUnit: Passed; duration 0.003988 s. | Pass |
| AUTO_120 | Eva105ReportCase06RaidTriggerBranchesAndEligibility("wrong-base") | Assertions must hold: Report Case06 Raid Trigger Branches And Eligibility. | Unity/NUnit: Passed; duration 0.007233 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_105_01 | AUTO_069, AUTO_075 | Pass | Double Block/raid-state evidence is related; it is not alone proof of all Raid cost and movement checks. |
| UA_EFFECT_105_02 | AUTO_112, AUTO_113, AUTO_114, AUTO_115 | Pass | Dedicated report-case automation executed: 4 parameterised instance(s). Review the listed source assertions and any remaining integration requirements. |
| UA_EFFECT_105_03 | AUTO_069 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_105_04 | AUTO_068, AUTO_072 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_105_05 | AUTO_067, AUTO_072 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_105_06 | AUTO_116, AUTO_117, AUTO_118, AUTO_119, AUTO_120 | Pass | Dedicated report-case automation executed: 5 parameterised instance(s). Review the listed source assertions and any remaining integration requirements. |

## Exact execution references

### AUTO_067

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva105DecliningDiscardDoesNotOfferOutsideDeployment`
- Original test-case ID: `2066`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:453`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_068

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva105DeploymentInvokesThePlayedReisPrintedOnPlayAbility`
- Original test-case ID: `2067`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:471`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_069

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva105HasRaidTriggerAndDoubleBlocksExactlyTwicePerTurn`
- Original test-case ID: `2064`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:366`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_070

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva105SidelinedByImpactWaitsForDamageAndTriggersToFinish`
- Original test-case ID: `2069`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:551`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_071

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva105SidelinedDuringAnotherEffectWaitsUntilThatEffectCompletes`
- Original test-case ID: `2068`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:509`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_072

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva105WhenSidelinedDrawsTwoThenMayDiscardAndPlayLowCostRedReiRested`
- Original test-case ID: `2065`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:396`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_075

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.NormallyPlayedRaidCardsDoNotEnablePostRaidAbilities`
- Original test-case ID: `2062`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:288`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_078

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.RaidStateAuthorizesQueuedEva105SidelinedEffectAtEventTime`
- Original test-case ID: `2063`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:339`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_088

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.SidelinedEffectCompletesBeforeEva079AttackEndEffect`
- Original test-case ID: `2070`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:585`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_112

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges("wrong-base")`
- Original test-case ID: `2325`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:180`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_113

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges("insufficient-ap")`
- Original test-case ID: `2326`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:180`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_114

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges("insufficient-energy")`
- Original test-case ID: `2327`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:180`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_115

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges("invalid-move-replacement")`
- Original test-case ID: `2328`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:180`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_116

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva105ReportCase06RaidTriggerBranchesAndEligibility("hand")`
- Original test-case ID: `2330`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:208`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_117

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva105ReportCase06RaidTriggerBranchesAndEligibility("raid-stay")`
- Original test-case ID: `2331`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:208`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_118

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva105ReportCase06RaidTriggerBranchesAndEligibility("raid-move")`
- Original test-case ID: `2332`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:208`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_119

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva105ReportCase06RaidTriggerBranchesAndEligibility("insufficient-energy")`
- Original test-case ID: `2333`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:208`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_120

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva105ReportCase06RaidTriggerBranchesAndEligibility("wrong-base")`
- Original test-case ID: `2334`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:208`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

