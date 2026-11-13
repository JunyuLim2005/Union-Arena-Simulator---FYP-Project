# UA_EFFECT_100_01 — Activate Up to Two AP

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_100_01 | Activate Up to Two AP | After paying the Event cost, the player recovers up to two AP without exceeding the maximum AP. | 5 mapped instances passed; 0 failed. | Pass |

## Expected-result corrections (report unchanged)

- Current AP model automatically restores numeric AP after payment, capped at MaximumActionPoints; it does not provide an AP-card selection interface.
- Report adding2 AP means restore2 after paying Event AP cost, capped at maximum; net AP change depends on initial AP.

## Original report expected result

Adding 2 AP to the player.

## Required checks

- Initial AP1/2/3 produce2/3/3 after Event cost and recovery
- AP never exceeds maximum3
- Event goes to Sideline and no pending selection

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva100PaysOneThenImmediatelyActivatesTwoAp`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.002191 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.Eva100AutomaticRecoveryNeverExceedsMaximumActionPoints`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003202 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.EventRestoresTwoApAfterPayingOneAndCapsAtMaximum(1,2)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.004351 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.EventRestoresTwoApAfterPayingOneAndCapsAtMaximum(2,3)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003752 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesEventsTests.EventRestoresTwoApAfterPayingOneAndCapsAtMaximum(3,3)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.004290 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
