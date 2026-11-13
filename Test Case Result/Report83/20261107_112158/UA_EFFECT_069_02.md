# UA_EFFECT_069_02 — Enforce Once-Per-Turn Restriction

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_069_02 | Enforce Once-Per-Turn Restriction | A second activation in the same turn is rejected, including after the character becomes Active again. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

A second activation in the same turn is rejected, including after the character becomes Active again.

## Required checks

- Second activation is rejected with OncePerTurnUsed
- Reactivating the character does not reset frequency
- Rejection preserves canonical match state

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.OncePerTurnSurvivesReactivation(False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.002712 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.OncePerTurnSurvivesReactivation(True)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.002257 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
