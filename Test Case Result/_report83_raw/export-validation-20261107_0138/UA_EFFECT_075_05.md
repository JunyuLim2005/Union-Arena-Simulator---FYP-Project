# UA_EFFECT_075_05 — Resolve Color Trigger

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_075_05 | Resolve Color Trigger | A selected opponent Front Line character with 2500 BP or less is sidelined. Characters above the limit or outside the permitted zone cannot be selected. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

A selected opponent Front Line character with 2500 BP or less is sidelined. Characters above the limit or outside the permitted zone cannot be selected.

## Required checks

- Color Trigger sidelines selected opposing Front-Line character at and below 2500 BP
- Above-limit, Energy-Line, hand and friendly Front-Line targets are excluded
- All ineligible target commands reject unchanged
- Unselected enemy Front-Line and Energy-Line cards remain

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ColorTriggerRetiresOnlyEligibleEnemyFrontCharacter(2500)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.009601 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ColorTriggerRetiresOnlyEligibleEnemyFrontCharacter(2000)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.007271 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
