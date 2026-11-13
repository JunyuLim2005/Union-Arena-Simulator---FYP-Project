# UA_EFFECT_071_04 — Enforce Activation Timing and Frequency

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_071_04 | Enforce Activation Timing and Frequency | Activation is permitted only during the appropriate Main Phase and no more than once per turn. | 4 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Activation is permitted only during the appropriate Main Phase and no more than once per turn.

## Required checks

- Valid own Main activation succeeds
- Same-turn second activation rejects as OncePerTurnUsed
- Move, Attack and nonactive player's activation attempts reject atomically
- Frequency reset after next own start is checked by case 071_02

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRequiresOwnMainAndOncePerTurn("repeat")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.016796 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRequiresOwnMainAndOncePerTurn("move")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.002748 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRequiresOwnMainAndOncePerTurn("attack")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.002976 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyRequiresOwnMainAndOncePerTurn("opponent")`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003572 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
