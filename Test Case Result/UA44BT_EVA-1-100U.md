# UA44BT/EVA-1-100U - Automated Test Results

- Run ID: `20261106T142626Z`
- Test start (UTC): 2026-11-06 14:27:16Z
- Test end (UTC): 2026-11-06 14:27:17Z
- Local timezone: Malaysia (UTC+08:00)
- Runner: Unity 6000.3.9f1 / EditMode / FYP.UA.MatchCore.Tests
- Source commit: `f9575602d8dca28e3f6d7252c44dd1cba2406c64`; working tree contains local changes.
- Source consistency: 74 C# files matched their pre-run SHA-256 fingerprints.
- Executed automated instances for this card: **4**; Pass: **4**; Fail: **0**.
- Full batch XML: `_raw\20261106T142626Z\Unity-CardEffects.xml`
- Per-card XML: `UA44BT_EVA-1-100U.xml`

These results certify the outcomes of the listed existing automated checks only. They do not certify every report-case variation, official ruling, UI interaction, or LAN behaviour. Expected checks below describe test intent; the source assertion contracts are preserved in the raw test-source snapshots.

## Executed automated checks

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| AUTO_047 | Eva100AutomaticRecoveryNeverExceedsMaximumActionPoints | Assertions must hold: Automatic Recovery Never Exceeds Maximum Action Points. | Unity/NUnit: Passed; duration 0.002496 s. | Pass |
| AUTO_048 | Eva100FinalRestoresLifeOnlyWhenLifeIsZeroAtResolution | Assertions must hold: Final Restores Life Only When Life Is Zero At Resolution. | Unity/NUnit: Passed; duration 0.015010 s. | Pass |
| AUTO_049 | Eva100PaysOneThenImmediatelyActivatesTwoAp | Assertions must hold: Pays One Then Immediately Activates Two Ap. | Unity/NUnit: Passed; duration 0.004359 s. | Pass |
| AUTO_050 | MultipleEva100FinalsOnlyFirstRestoresLife | Assertions must hold: Multiple Eva100 Finals Only First Restores Life. | Unity/NUnit: Passed; duration 0.004963 s. | Pass |

## Report-case evidence links

These are related evidence links, not automatic Pass assignments to the report. Review the complete expected-result variations before updating the report status. An empty link means no dedicated matching check was identified in this selected batch.

| Report Test Case ID | Executed Evidence IDs | Automation Result | Coverage Review |
|---|---|---|---|
| UA_EFFECT_100_01 | AUTO_047, AUTO_049 | Pass | Existing checks use automatic numeric AP recovery capped at maximum AP, not an AP-card selection interface. |
| UA_EFFECT_100_02 | AUTO_048, AUTO_050 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |
| UA_EFFECT_100_03 | AUTO_048 | Pass | Related assertions are available; review every precondition, choice, boundary, and timing variation in the report definition. |

## Exact execution references

### AUTO_047

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva100AutomaticRecoveryNeverExceedsMaximumActionPoints`
- Original test-case ID: `2041`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:513`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_048

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva100FinalRestoresLifeOnlyWhenLifeIsZeroAtResolution`
- Original test-case ID: `2042`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:530`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_049

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.Eva100PaysOneThenImmediatelyActivatesTwoAp`
- Original test-case ID: `2040`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:495`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

### AUTO_050

- NUnit full name: `FYP.UA.MatchCore.Tests.EvaRules093To100Tests.MultipleEva100FinalsOnlyFirstRestoresLife`
- Original test-case ID: `2043`
- Source: `Assets\Tests\EditMode\EvaRules093To100Tests.cs:551`
- Preserved source: `_raw\20261106T142626Z\test-sources\EvaRules093To100Tests.cs`

