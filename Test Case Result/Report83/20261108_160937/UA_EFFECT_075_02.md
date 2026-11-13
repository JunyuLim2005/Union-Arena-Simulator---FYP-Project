# UA_EFFECT_075_02 — Reject Invalid Sideline Activation

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_075_02 | Reject Invalid Sideline Activation | Insufficient AP, Energy, hand cards, or an invalid source zone causes rejection without partial payment or state changes. | 9 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Insufficient AP, Energy, hand cards, or an invalid source zone causes rejection without partial payment or state changes.

## Required checks

- Insufficient AP, Energy or hand cards reject before mutation
- Front Line, Energy Line, hand and Removal Area sources reject
- One-discard and duplicate-discard choices reject with no AP payment or card movement
- Canonical match state stays unchanged on every rejection

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("ap")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004226 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("energy")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003137 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("hand")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002825 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("front")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003300 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("energy-line")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003280 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("hand-source")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003383 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("removed-source")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003056 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("one-discard")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004105 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("duplicate-discard")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003518 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
