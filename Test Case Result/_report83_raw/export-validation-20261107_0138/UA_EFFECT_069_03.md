# UA_EFFECT_069_03 — Reject Invalid Activation

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_069_03 | Reject Invalid Activation | Activation during an invalid phase or while the character is Rested is rejected without changing the match state. | 4 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Activation during an invalid phase or while the character is Rested is rejected without changing the match state.

## Required checks

- Rested source rejects in Main
- Move, Attack and End phase activation rejects
- Every rejection preserves canonical match state

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidActivationIsAtomic(Main,Rested)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.005711 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidActivationIsAtomic(Move,Active)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003021 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidActivationIsAtomic(Attack,Active)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.002679 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidActivationIsAtomic(End,Active)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.003823 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
