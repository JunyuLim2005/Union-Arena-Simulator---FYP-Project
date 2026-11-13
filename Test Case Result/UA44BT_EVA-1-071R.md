# UA44BT/EVA-1-071R - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **4**; Pass: **4**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UA44BT_EVA-1-071R.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_001 | CharacterWithoutEva071RuleDoesNotNullifyImpact | Assertions must hold: Character Without Eva071 Rule Does Not Nullify Impact. | Unity/NUnit: Passed; duration 0.170854 s. | Pass |
| AUTO_004 | Eva071AddsRedEnergyUntilNextOwnTurnWhenTwoOutsideReiCostsDiffer | Assertions must hold: Adds Red Energy Until Next Own Turn When Two Outside Rei Costs Differ. | Unity/NUnit: Passed; duration 0.009165 s. | Pass |
| AUTO_005 | Eva071NullifiesImpactFromTheCharacterItBattles | Assertions must hold: Nullifies Impact From The Character It Battles. | Unity/NUnit: Passed; duration 0.011474 s. | Pass |
| AUTO_006 | Eva071RequiresTwoDistinctPrintedEnergyValuesInOutside | Assertions must hold: Requires Two Distinct Printed Energy Values In Outside. | Unity/NUnit: Passed; duration 0.003141 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_071_01 | AUTO_001, AUTO_005 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_071_02 | AUTO_004 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_071_03 | AUTO_006 | Pass | Distinct printed Energy values are checked; verify all requested colour/name/count negative variations. |
| UA_EFFECT_071_04 | AUTO_004 | Pass | Once-per-turn rejection is checked; the report also requests phase restrictions. |

## Exact execution references

### AUTO_001

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.CharacterWithoutEva071RuleDoesNotNullifyImpact`
- Original test-case ID: `1993`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:110`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_004

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva071AddsRedEnergyUntilNextOwnTurnWhenTwoOutsideReiCostsDiffer`
- Original test-case ID: `1994`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:153`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_005

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva071NullifiesImpactFromTheCharacterItBattles`
- Original test-case ID: `1992`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:88`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_006

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva071RequiresTwoDistinctPrintedEnergyValuesInOutside`
- Original test-case ID: `1995`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:178`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

