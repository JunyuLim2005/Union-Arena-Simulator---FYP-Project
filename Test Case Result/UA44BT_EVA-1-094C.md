# UA44BT/EVA-1-094C - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **7**; Pass: **7**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UA44BT_EVA-1-094C.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_040 | Eva094AttachedCardSurvivesCloneAndLeavesWithItsHost | Assertions must hold: Attached Card Survives Clone And Leaves With Its Host. | Unity/NUnit: Passed; duration 0.005540 s. | Pass |
| AUTO_041 | Eva094MayBeUsedWithEitherPrintedFieldCondition("碇 シンジ") | Assertions must hold: May Be Used With Either Printed Field Condition. | Unity/NUnit: Passed; duration 0.005926 s. | Pass |
| AUTO_042 | Eva094MayBeUsedWithEitherPrintedFieldCondition("pilot 初号機") | Assertions must hold: May Be Used With Either Printed Field Condition. | Unity/NUnit: Passed; duration 0.002683 s. | Pass |
| AUTO_043 | Eva094MayChooseNoReiAndEndsWithoutShinjiChoice | Assertions must hold: May Choose No Rei And Ends Without Shinji Choice. | Unity/NUnit: Passed; duration 0.006608 s. | Pass |
| AUTO_044 | Eva094RejectsWithoutShinjiOrUnit01AndRollsBackCosts | Assertions must hold: Rejects Without Shinji Or Unit01 And Rolls Back Costs. | Unity/NUnit: Passed; duration 0.003809 s. | Pass |
| AUTO_045 | Eva094RetiresBp5000ThenOptionallyAttachesOutsideReiFaceDown | Assertions must hold: Retires Bp5000 Then Optionally Attaches Outside Rei Face Down. | Unity/NUnit: Passed; duration 0.009836 s. | Pass |
| AUTO_046 | Eva094SpecialCanRetireAnyBpFromAFullEnemyFrontLine | Assertions must hold: Special Can Retire Any Bp From AFull Enemy Front Line. | Unity/NUnit: Passed; duration 0.004402 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_094_01 | AUTO_041, AUTO_042, AUTO_044 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_094_02 | AUTO_045 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_094_03 | AUTO_040, AUTO_043, AUTO_045 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_094_04 | AUTO_046 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |

## Exact execution references

### AUTO_040

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva094AttachedCardSurvivesCloneAndLeavesWithItsHost`
- Original test-case ID: `2039`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:471`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_041

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva094MayBeUsedWithEitherPrintedFieldCondition("碇 シンジ")`
- Original test-case ID: `2032`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:275`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_042

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva094MayBeUsedWithEitherPrintedFieldCondition("pilot 初号機")`
- Original test-case ID: `2033`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:275`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_043

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva094MayChooseNoReiAndEndsWithoutShinjiChoice`
- Original test-case ID: `2037`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:407`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_044

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva094RejectsWithoutShinjiOrUnit01AndRollsBackCosts`
- Original test-case ID: `2035`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:295`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_045

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva094RetiresBp5000ThenOptionallyAttachesOutsideReiFaceDown`
- Original test-case ID: `2036`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:314`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_046

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva094SpecialCanRetireAnyBpFromAFullEnemyFrontLine`
- Original test-case ID: `2038`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:438`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

