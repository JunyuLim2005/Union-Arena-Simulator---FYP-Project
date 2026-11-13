# UA44BT/EVA-1-093C - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **15**; Pass: **15**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UA44BT_EVA-1-093C.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_034 | Eva093ActivateMainActivesOneEnergyCardOnlyOncePerTurn | Assertions must hold: Activate Main Actives One Energy Card Only Once Per Turn. | Unity/NUnit: Passed; duration 0.009497 s. | Pass |
| AUTO_035 | Eva093AllowsChoosingNoneAndRequiresCompleteOrdering | Assertions must hold: Allows Choosing None And Requires Complete Ordering. | Unity/NUnit: Passed; duration 0.054482 s. | Pass |
| AUTO_036 | Eva093CancellingOptionalAddContinuesToMandatoryBottomOrder | Assertions must hold: Cancelling Optional Add Continues To Mandatory Bottom Order. | Unity/NUnit: Passed; duration 0.007996 s. | Pass |
| AUTO_037 | Eva093GetTriggerMovesTheExactCardToHand | Assertions must hold: Get Trigger Moves The Exact Card To Hand. | Unity/NUnit: Passed; duration 0.006555 s. | Pass |
| AUTO_038 | Eva093SearchesOnlyEligibleTopFiveThenBottomsRemainderInChosenOrder | Assertions must hold: Searches Only Eligible Top Five Then Bottoms Remainder In Chosen Order. | Unity/NUnit: Passed; duration 0.016664 s. | Pass |
| AUTO_039 | Eva093ZeroEligibleCandidatesStillOrdersAllLookedCards | Assertions must hold: Zero Eligible Candidates Still Orders All Looked Cards. | Unity/NUnit: Passed; duration 0.002547 s. | Pass |
| AUTO_100 | Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(0,False) | Assertions must hold: Report Case03 Short Search Pool Preserves Order And Count. | Unity/NUnit: Passed; duration 0.005336 s. | Pass |
| AUTO_101 | Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(1,False) | Assertions must hold: Report Case03 Short Search Pool Preserves Order And Count. | Unity/NUnit: Passed; duration 0.006463 s. | Pass |
| AUTO_102 | Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(1,True) | Assertions must hold: Report Case03 Short Search Pool Preserves Order And Count. | Unity/NUnit: Passed; duration 0.005411 s. | Pass |
| AUTO_103 | Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(2,False) | Assertions must hold: Report Case03 Short Search Pool Preserves Order And Count. | Unity/NUnit: Passed; duration 0.003902 s. | Pass |
| AUTO_104 | Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(2,True) | Assertions must hold: Report Case03 Short Search Pool Preserves Order And Count. | Unity/NUnit: Passed; duration 0.007833 s. | Pass |
| AUTO_105 | Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(3,False) | Assertions must hold: Report Case03 Short Search Pool Preserves Order And Count. | Unity/NUnit: Passed; duration 0.004983 s. | Pass |
| AUTO_106 | Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(3,True) | Assertions must hold: Report Case03 Short Search Pool Preserves Order And Count. | Unity/NUnit: Passed; duration 0.004690 s. | Pass |
| AUTO_107 | Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(4,False) | Assertions must hold: Report Case03 Short Search Pool Preserves Order And Count. | Unity/NUnit: Passed; duration 0.004615 s. | Pass |
| AUTO_108 | Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(4,True) | Assertions must hold: Report Case03 Short Search Pool Preserves Order And Count. | Unity/NUnit: Passed; duration 0.006156 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_093_01 | AUTO_038 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_093_02 | AUTO_035, AUTO_036, AUTO_038, AUTO_039 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_093_03 | AUTO_100, AUTO_101, AUTO_102, AUTO_103, AUTO_104, AUTO_105, AUTO_106, AUTO_107, AUTO_108 | Pass | Dedicated report-case automation executed: 9 parameterised instance(s). Review the listed source assertions and any remaining integration requirements. |
| UA_EFFECT_093_04 | AUTO_034 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_093_05 | AUTO_037 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |

## Exact execution references

### AUTO_034

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva093ActivateMainActivesOneEnergyCardOnlyOncePerTurn`
- Original test-case ID: `2030`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:231`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_035

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva093AllowsChoosingNoneAndRequiresCompleteOrdering`
- Original test-case ID: `2027`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:137`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_036

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva093CancellingOptionalAddContinuesToMandatoryBottomOrder`
- Original test-case ID: `2029`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:202`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_037

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva093GetTriggerMovesTheExactCardToHand`
- Original test-case ID: `2031`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:262`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_038

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva093SearchesOnlyEligibleTopFiveThenBottomsRemainderInChosenOrder`
- Original test-case ID: `2026`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:51`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_039

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva093ZeroEligibleCandidatesStillOrdersAllLookedCards`
- Original test-case ID: `2028`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:178`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_100

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(0,False)`
- Original test-case ID: `2315`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:140`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_101

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(1,False)`
- Original test-case ID: `2316`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:140`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_102

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(1,True)`
- Original test-case ID: `2317`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:140`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_103

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(2,False)`
- Original test-case ID: `2318`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:140`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_104

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(2,True)`
- Original test-case ID: `2319`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:140`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_105

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(3,False)`
- Original test-case ID: `2320`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:140`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_106

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(3,True)`
- Original test-case ID: `2321`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:140`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_107

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(4,False)`
- Original test-case ID: `2322`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:140`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_108

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva093ReportCase03ShortSearchPoolPreservesOrderAndCount(4,True)`
- Original test-case ID: `2323`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:140`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

