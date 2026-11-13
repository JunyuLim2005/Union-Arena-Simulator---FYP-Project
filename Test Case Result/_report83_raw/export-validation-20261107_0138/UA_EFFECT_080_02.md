# UA_EFFECT_080_02 — Resolve Front-Line Activated Ability

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_080_02 | Resolve Front-Line Activated Ability | The source character is sidelined as the activation cost. Up to one opponent Front Line character is sidelined, and the next-card cost reduction is established. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The source character is sidelined as the activation cost. Up to one opponent Front Line character is sidelined, and the next-card cost reduction is established.

## Required checks

- Activation sidelines raided source as cost before enemy target choice
- Zero or one enemy Front-Line target may be selected
- Two-target selection rejects unchanged
- Only chosen enemy is sidelined and others remain
- Next-use discount is established with EndOfTurn expiry

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ActivationPaysSourceSidelineAndMayRetireOneEnemyFront(False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.025475 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ActivationPaysSourceSidelineAndMayRetireOneEnemyFront(True)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.006112 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
