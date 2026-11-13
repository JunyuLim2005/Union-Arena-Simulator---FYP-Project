# UA44BT/EVA-1-075R - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **4**; Pass: **4**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UA44BT_EVA-1-075R.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_011 | Eva075ColorTriggerOnlyOffersPrintedBp2500OrLessEnemyFrontTarget | Assertions must hold: Color Trigger Only Offers Printed Bp2500 Or Less Enemy Front Target. | Unity/NUnit: Passed; duration 0.014485 s. | Pass |
| AUTO_012 | Eva075OnPlayMaySwapWithOwnCharacterInTheOtherLine | Assertions must hold: On Play May Swap With Own Character In The Other Line. | Unity/NUnit: Passed; duration 0.007906 s. | Pass |
| AUTO_013 | Eva075OutsideActivationRejectsBeforeMutationWithoutTwoDiscards | Assertions must hold: Outside Activation Rejects Before Mutation Without Two Discards. | Unity/NUnit: Passed; duration 0.004837 s. | Pass |
| AUTO_014 | Eva075OutsideActivationUsesOpaqueDiscardAndPlaysRestedForOneAp | Assertions must hold: Outside Activation Uses Opaque Discard And Plays Rested For One Ap. | Unity/NUnit: Passed; duration 0.008748 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_075_01 | AUTO_014 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_075_02 | AUTO_013 | Pass | Insufficient discards are checked; verify AP, Energy, and source-zone variations separately. |
| UA_EFFECT_075_03 | AUTO_012 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_075_04 | AUTO_012 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_075_05 | AUTO_011 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |

## Exact execution references

### AUTO_011

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva075ColorTriggerOnlyOffersPrintedBp2500OrLessEnemyFrontTarget`
- Original test-case ID: `2005`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:368`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_012

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva075OnPlayMaySwapWithOwnCharacterInTheOtherLine`
- Original test-case ID: `2006`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:394`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_013

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva075OutsideActivationRejectsBeforeMutationWithoutTwoDiscards`
- Original test-case ID: `2004`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:348`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_014

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva075OutsideActivationUsesOpaqueDiscardAndPlaysRestedForOneAp`
- Original test-case ID: `2003`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:305`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

