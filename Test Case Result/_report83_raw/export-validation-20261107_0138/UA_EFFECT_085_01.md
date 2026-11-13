# UA_EFFECT_085_01 — Resolve BP Increase Option

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_085_01 | Resolve BP Increase Option | Another selected friendly field character gains 1000 BP until the end of the turn. The bonus expires correctly. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Another selected friendly field character gains 1000 BP until the end of the turn. The bonus expires correctly.

## Required checks

- Another friendly Front-Line or Energy-Line character gains actual 1000 BP
- Source receives no bonus and target does not move
- Real turn-end progression expires the modifier and restores actual BP

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.BuffAddsOneThousandActualBpUntilTurnEnd(FrontLine)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.021653 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.BuffAddsOneThousandActualBpUntilTurnEnd(EnergyLine)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.004178 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
