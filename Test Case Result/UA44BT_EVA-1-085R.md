# UA44BT/EVA-1-085R - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **5**; Pass: **5**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UA44BT_EVA-1-085R.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_023 | Eva085BuffChoiceExcludesSelfAndExpiresAtEndOfTurn | Assertions must hold: Buff Choice Excludes Self And Expires At End Of Turn. | Unity/NUnit: Passed; duration 0.010029 s. | Pass |
| AUTO_024 | Eva085MoveChoiceMovesSelectedCharacterToTheOtherOpenLine | Assertions must hold: Move Choice Moves Selected Character To The Other Open Line. | Unity/NUnit: Passed; duration 0.006212 s. | Pass |
| AUTO_025 | Eva085MoveIntoFullLineUsesOpaqueRemovalChoicePerFaqQ1748 | Assertions must hold: Move Into Full Line Uses Opaque Removal Choice Per Faq Q1748. | Unity/NUnit: Passed; duration 0.011271 s. | Pass |
| AUTO_029 | EvaDrawTriggersDrawExactlyOneCard("UA44BT/EVA-1-085R") | Assertions must hold: Eva Draw Triggers Draw Exactly One Card. | Unity/NUnit: Passed; duration 0.017368 s. | Pass |
| AUTO_032 | StarredEva085UsesBaseWhenPlayedRuleWithoutChangingPrintedId | Assertions must hold: Starred Eva085 Uses Base When Played Rule Without Changing Printed Id. | Unity/NUnit: Passed; duration 0.002426 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_085_01 | AUTO_023 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_085_02 | AUTO_024, AUTO_025 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_085_03 | AUTO_023, AUTO_024, AUTO_025 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_085_04 | AUTO_029 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |

## Exact execution references

### AUTO_023

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva085BuffChoiceExcludesSelfAndExpiresAtEndOfTurn`
- Original test-case ID: `2020`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:674`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_024

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva085MoveChoiceMovesSelectedCharacterToTheOtherOpenLine`
- Original test-case ID: `2022`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:744`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_025

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.Eva085MoveIntoFullLineUsesOpaqueRemovalChoicePerFaqQ1748`
- Original test-case ID: `2023`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:771`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_029

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.EvaDrawTriggersDrawExactlyOneCard("UA44BT/EVA-1-085R")`
- Original test-case ID: `2018`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:661`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

### AUTO_032

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules069To085Tests.StarredEva085UsesBaseWhenPlayedRuleWithoutChangingPrintedId`
- Original test-case ID: `2021`
- Source: `Assets\Tests\EditMode\EvaRules069To085Tests.cs:704`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules069To085Tests.cs`

