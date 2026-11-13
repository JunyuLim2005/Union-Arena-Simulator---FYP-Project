# UA44BT/EVA-1-084C - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **3**; Pass: **3**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UA44BT_EVA-1-084C.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_021 | Eva084DrawsThenDiscardsThroughOpaqueSession | Assertions must hold: Draws Then Discards Through Opaque Session. | Unity/NUnit: Passed; duration 0.005652 s. | Pass |
| AUTO_022 | Eva084WithNoDeckAndNoRemainingHandFinishesWithoutDeadSession | Assertions must hold: With No Deck And No Remaining Hand Finishes Without Dead Session. | Unity/NUnit: Passed; duration 0.002218 s. | Pass |
| AUTO_028 | EvaDrawTriggersDrawExactlyOneCard("UA44BT/EVA-1-084C") | Assertions must hold: Eva Draw Triggers Draw Exactly One Card. | Unity/NUnit: Passed; duration 0.011550 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_084_01 | AUTO_021 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_084_02 | AUTO_021 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_084_03 | AUTO_028 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |

## Exact execution references

### AUTO_021

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva084DrawsThenDiscardsThroughOpaqueSession`
- Original test-case ID: `2015`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:616`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_022

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva084WithNoDeckAndNoRemainingHandFinishesWithoutDeadSession`
- Original test-case ID: `2016`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:644`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_028

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.EvaDrawTriggersDrawExactlyOneCard("UA44BT/EVA-1-084C")`
- Original test-case ID: `2017`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:661`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

