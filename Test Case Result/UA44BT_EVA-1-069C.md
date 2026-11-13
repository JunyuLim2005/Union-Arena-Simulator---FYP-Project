# UA44BT/EVA-1-069C - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **2**; Pass: **2**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UA44BT_EVA-1-069C.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_002 | Eva069CannotPayItsRestCostWhileAlreadyRested | Assertions must hold: Cannot Pay Its Rest Cost While Already Rested. | Unity/NUnit: Passed; duration 0.006649 s. | Pass |
| AUTO_003 | Eva069GeneratesOneRedEnergyOnceThenRetiresAtEndOfMain | Assertions must hold: Generates One Red Energy Once Then Retires At End Of Main. | Unity/NUnit: Passed; duration 0.016332 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_069_01 | AUTO_003 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_069_02 | AUTO_003 | Pass | Existing repeat-activation check does not explicitly reactivate the source before the second attempt. |
| UA_EFFECT_069_03 | AUTO_002 | Pass | Already-rested source is checked; the report also requests a wrong-phase variation. |
| UA_EFFECT_069_04 | AUTO_003 | Pass | Activated retirement is checked; a non-activated control is not explicit in the linked method. |

## Exact execution references

### AUTO_002

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva069CannotPayItsRestCostWhileAlreadyRested`
- Original test-case ID: `1991`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:73`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_003

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva069GeneratesOneRedEnergyOnceThenRetiresAtEndOfMain`
- Original test-case ID: `1990`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:43`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

