# UA_FUNC_002 — Apply Combined Card Filters

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_FUNC_002 | Apply Combined Card Filters | Displayed cards satisfy all selected filter conditions. Clearing the filters restores the applicable card list. | 2 mapped instances passed; 0 failed. Exercises the production filter execution with deterministic controls and cards; dropdown pointer navigation is not separately timed. | Blocked |

## Original report expected result

Displayed cards satisfy all selected filter conditions. Clearing the filters restores the applicable card list.

## Required checks

- Editor and PlayMode: name, type, color, Energy, AP, Trigger, series and trait filters are combined; one near-miss card for each condition is excluded.
- PlayMode: actual instantiated result-card identities contain only the complete match; clearing all filter controls and search restores all nine fixture cards.

## Actual execution evidence

- `FYP.UA.EditorTests.ReportApplicationCasesTests.CombinedFiltersRequireEveryConditionAndClearingRestoresList`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.021644 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.Networking.Tests.ReportInterfaceCasesTests.CombinedFiltersActuallyDisplayOnlyMatchesAndClearRestoresCards`: **Passed**, PlayMode, run `20261106T172712458Z-PlayMode`, 0.108335 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172712458Z-PlayMode\results.xml`
