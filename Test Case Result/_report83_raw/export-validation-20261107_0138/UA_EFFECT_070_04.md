# UA_EFFECT_070_04 — Resolve Draw Trigger

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_070_04 | Resolve Draw Trigger | The Draw Trigger draws one card without executing the top-three-card inspection effect. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The Draw Trigger draws one card without executing the top-three-card inspection effect.

## Required checks

- Draw Trigger draws exact top card and leaves next card
- Trigger goes to Sideline, never field
- No When Played inspection session

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva070ReportCase04DrawTriggerDrawsOneWithoutOnPlay`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.006323 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
