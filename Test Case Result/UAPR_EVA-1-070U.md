# UAPR/EVA-1-070U - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **9**; Pass: **9**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UAPR_EVA-1-070U.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_052 | Eva070PromoOutsidesAtMostOneThenOrdersAllRemainingTopCards | Assertions must hold: Promo Outsides At Most One Then Orders All Remaining Top Cards. | Unity/NUnit: Passed; duration 0.015577 s. | Pass |
| AUTO_053 | Eva070ReprintsOpenSameOnPlaySessionAndKeepPrintedCardId("UAPR/EVA-1-070U") | Assertions must hold: Reprints Open Same On Play Session And Keep Printed Card Id. | Unity/NUnit: Passed; duration 0.003399 s. | Pass |
| AUTO_054 | Eva070ReprintsOpenSameOnPlaySessionAndKeepPrintedCardId("UA44BT/EVA-1-070U") | Assertions must hold: Reprints Open Same On Play Session And Keep Printed Card Id. | Unity/NUnit: Passed; duration 0.002874 s. | Pass |
| AUTO_089 | Eva070ReportCase03ShortDeckAndPrivateInspection(0,False) | Assertions must hold: Report Case03 Short Deck And Private Inspection. | Unity/NUnit: Passed; duration 0.051054 s. | Pass |
| AUTO_090 | Eva070ReportCase03ShortDeckAndPrivateInspection(1,False) | Assertions must hold: Report Case03 Short Deck And Private Inspection. | Unity/NUnit: Passed; duration 0.015956 s. | Pass |
| AUTO_091 | Eva070ReportCase03ShortDeckAndPrivateInspection(1,True) | Assertions must hold: Report Case03 Short Deck And Private Inspection. | Unity/NUnit: Passed; duration 0.006022 s. | Pass |
| AUTO_092 | Eva070ReportCase03ShortDeckAndPrivateInspection(2,False) | Assertions must hold: Report Case03 Short Deck And Private Inspection. | Unity/NUnit: Passed; duration 0.005072 s. | Pass |
| AUTO_093 | Eva070ReportCase03ShortDeckAndPrivateInspection(2,True) | Assertions must hold: Report Case03 Short Deck And Private Inspection. | Unity/NUnit: Passed; duration 0.004196 s. | Pass |
| AUTO_094 | Eva070ReportCase04DrawTriggerDrawsOneWithoutOnPlay | Assertions must hold: Report Case04 Draw Trigger Draws One Without On Play. | Unity/NUnit: Passed; duration 0.010588 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_070_01 | AUTO_052 | Pass | Placement into Sideline and ordering are checked. The report must replace Removal Area with Sideline; see report-corrections.md. Verify all selection-limit variations. |
| UA_EFFECT_070_02 | AUTO_052 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_070_03 | AUTO_089, AUTO_090, AUTO_091, AUTO_092, AUTO_093 | Pass | Dedicated report-case automation executed: 5 parameterised instance(s). Review the listed source assertions and any remaining integration requirements. Destination is Sideline (Japanese 場外), not Removal Area; see report-corrections.md. |
| UA_EFFECT_070_04 | AUTO_094 | Pass | Dedicated report-case automation executed: 1 parameterised instance(s). Review the listed source assertions and any remaining integration requirements. |

## Exact execution references

### AUTO_052

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva070PromoOutsidesAtMostOneThenOrdersAllRemainingTopCards`
- Original test-case ID: `2058`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:212`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_053

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva070ReprintsOpenSameOnPlaySessionAndKeepPrintedCardId("UAPR/EVA-1-070U")`
- Original test-case ID: `2059`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:256`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_054

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRulesStarterAndPromoTests.Eva070ReprintsOpenSameOnPlaySessionAndKeepPrintedCardId("UA44BT/EVA-1-070U")`
- Original test-case ID: `2060`
- Source: `Assets\Tests\EditMode\EvaRulesStarterAndPromoTests.cs:256`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRulesStarterAndPromoTests.cs`

### AUTO_089

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva070ReportCase03ShortDeckAndPrivateInspection(0,False)`
- Original test-case ID: `2304`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:25`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_090

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva070ReportCase03ShortDeckAndPrivateInspection(1,False)`
- Original test-case ID: `2305`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:25`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_091

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva070ReportCase03ShortDeckAndPrivateInspection(1,True)`
- Original test-case ID: `2306`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:25`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_092

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva070ReportCase03ShortDeckAndPrivateInspection(2,False)`
- Original test-case ID: `2307`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:25`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_093

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva070ReportCase03ShortDeckAndPrivateInspection(2,True)`
- Original test-case ID: `2308`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:25`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

### AUTO_094

- NUnit full name: `FYP.UA.MatchCore.Tests.ReportCardEffectCoverageTests.Eva070ReportCase04DrawTriggerDrawsOneWithoutOnPlay`
- Original test-case ID: `2310`
- Source: `Assets\Tests\EditMode\ReportCardEffectCoverageTests.cs:70`
- Preserved source: `_raw\20261106T142626Z\test-sources\ReportCardEffectCoverageTests.cs`

