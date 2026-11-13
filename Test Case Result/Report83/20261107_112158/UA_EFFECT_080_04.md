# UA_EFFECT_080_04 — Apply Next-Card Cost Reduction

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_080_04 | Apply Next-Card Cost Reduction | The next eligible card used from hand receives a reduction of one red Required Energy and one AP. Ineligible cards do not consume the reduction; it expires after use or turn end. | 7 mapped instances passed; 0 failed. | Pass |

## Expected-result corrections (report unchanged)

- The supported fourteen-card oracle uses X赤1 Required Energy. Reduction changes the authoritative printed total and retains colour metadata; these tests do not independently audit multicolour or synthetic red2 reduction rulings. Local Q1746 establishes discount consumption timing, not synthetic colour-count reduction semantics.

## Original report expected result

The next eligible card used from hand receives a reduction of one red Required Energy and one AP. Ineligible cards do not consume the reduction; it expires after use or turn end.

## Required checks

- Ordinary nonmatching hand character pays normal AP and does not consume discount
- Next Shinji or Unit-One-named hand character plays with one less total Required Energy and one less AP
- Printed total four with red colour metadata one can use supply total three containing one red and two blue after the discount
- All-blue supply control fails the retained red colour condition without consuming the discount
- Use consumes discount and another matching character cannot reuse it
- Real turn-end progression expires unused discount
- Separate post-expiry total-Energy and AP boundaries reject for the expected resource reason while the other printed resources are sufficient

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.NextEligibleHandUseDiscountsRedEnergyAndApOnceOrExpiresAtTurnEnd("碇 シンジ",False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004049 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.NextEligibleHandUseDiscountsRedEnergyAndApOnceOrExpiresAtTurnEnd("エヴァンゲリオン初号機",False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003009 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.NextEligibleHandUseDiscountsRedEnergyAndApOnceOrExpiresAtTurnEnd("碇 シンジ",True)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.005365 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DiscountPreservesRequiredRedColourWhileReducingPrintedTotal(True)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004660 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DiscountPreservesRequiredRedColourWhileReducingPrintedTotal(False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.003676 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.UnusedDiscountExpiryRestoresEachCostIndependently("total-energy")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.006057 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.UnusedDiscountExpiryRestoresEachCostIndependently("ap")`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.038538 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
