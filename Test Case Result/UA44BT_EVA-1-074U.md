# UA44BT/EVA-1-074U - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **5**; Pass: **5**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UA44BT_EVA-1-074U.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_007 | Eva074CostsZeroEnergyWhenOwnFieldIsEmpty | Assertions must hold: Costs Zero Energy When Own Field Is Empty. | Unity/NUnit: Passed; duration 0.013438 s. | Pass |
| AUTO_008 | Eva074KeepsPrintedEnergyRequirementWhenOwnFieldIsNotEmpty | Assertions must hold: Keeps Printed Energy Requirement When Own Field Is Not Empty. | Unity/NUnit: Passed; duration 0.003848 s. | Pass |
| AUTO_009 | Eva074OnPlayCanInspectTopCardAndSendItOutsideWithOpaqueChoice | Assertions must hold: On Play Can Inspect Top Card And Send It Outside With Opaque Choice. | Unity/NUnit: Passed; duration 0.010562 s. | Pass |
| AUTO_010 | Eva074OnPlayMayLeaveInspectedCardOnTop | Assertions must hold: On Play May Leave Inspected Card On Top. | Unity/NUnit: Passed; duration 0.004121 s. | Pass |
| AUTO_026 | EvaActiveTriggerUsesOpaqueFriendlyTargetAndExpiresEndOfTurn("UA44BT/EVA-1-074U") | Assertions must hold: Eva Active Trigger Uses Opaque Friendly Target And Expires End Of Turn. | Unity/NUnit: Passed; duration 0.014401 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_074_01 | AUTO_007, AUTO_008 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_074_02 | AUTO_009, AUTO_010 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_074_03 | AUTO_026 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_074_04 | AUTO_026 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |

## Exact execution references

### AUTO_007

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva074CostsZeroEnergyWhenOwnFieldIsEmpty`
- Original test-case ID: `1996`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:196`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_008

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva074KeepsPrintedEnergyRequirementWhenOwnFieldIsNotEmpty`
- Original test-case ID: `1997`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:211`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_009

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva074OnPlayCanInspectTopCardAndSendItOutsideWithOpaqueChoice`
- Original test-case ID: `2001`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:259`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_010

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva074OnPlayMayLeaveInspectedCardOnTop`
- Original test-case ID: `2002`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:284`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_026

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.EvaActiveTriggerUsesOpaqueFriendlyTargetAndExpiresEndOfTurn("UA44BT/EVA-1-074U")`
- Original test-case ID: `1998`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:229`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

