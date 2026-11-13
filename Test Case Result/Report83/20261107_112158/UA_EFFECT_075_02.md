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

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("ap")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004077 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("energy")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003386 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("hand")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003023 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("front")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003430 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("energy-line")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003044 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("hand-source")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003147 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("removed-source")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003026 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("one-discard")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004103 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.InvalidSidelineActivationNeverPartiallyPays("duplicate-discard")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004510 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
