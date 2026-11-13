# UA_EFFECT_079_04 — Apply Trigger-Target Protection

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_079_04 | Apply Trigger-Target Protection | With at least four face-down cards underneath, the character cannot be chosen by opponent Trigger abilities. Protection does not incorrectly apply below four or to unrelated effects. | 3 mapped instances passed; 0 failed. | Pass |

## Original report expected result

With at least four face-down cards underneath, the character cannot be chosen by opponent Trigger abilities. Protection does not incorrectly apply below four or to unrelated effects.

## Required checks

- Opponent Special Trigger includes target at3 attachments and excludes at4
- Own Trigger selection predicate remains eligible
- Normal opposing Event can select and sideline four-attachment target

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.Eva079TriggerTargetProtectionStartsAtFourUnderCards(3,True)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.009232 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.Eva079TriggerTargetProtectionStartsAtFourUnderCards(4,False)`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.005234 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesPromoAndEventsTests.FourAttachmentsProtectOnlyFromOpponentTriggers`: **Passed**, EditMode, run `20261106T172510494Z-EditMode`, 0.007759 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T172510494Z-EditMode\results.xml`
