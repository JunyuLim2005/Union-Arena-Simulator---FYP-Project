# UA_EFFECT_079_03 — Apply Zero-Attachment Bonuses

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_079_03 | Apply Zero-Attachment Bonuses | With zero face-down cards underneath, the character gains 5000 BP and Impact (3) during its controller's turn. The bonuses do not apply outside those conditions. | 4 mapped instances passed; 0 failed. | Pass |

## Original report expected result

With zero face-down cards underneath, the character gains 5000 BP and Impact (3) during its controller's turn. The bonuses do not apply outside those conditions.

## Required checks

- Exact5000 BP bonus and Impact3 with zero undercards on controller turn
- No bonus on opponent turn
- One undercard disables both bonuses on either turn

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.ZeroAttachmentBpAndImpactRequireControllersTurn(0,True)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002139 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.ZeroAttachmentBpAndImpactRequireControllersTurn(0,False)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.001482 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.ZeroAttachmentBpAndImpactRequireControllersTurn(1,True)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.001577 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.ZeroAttachmentBpAndImpactRequireControllersTurn(1,False)`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002579 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
