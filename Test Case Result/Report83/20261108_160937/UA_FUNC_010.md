# UA_FUNC_010 — Resolve Combat and Match Conclusion

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_FUNC_010 | Resolve Combat and Match Conclusion | Attack, block, BP comparison, damage, and applicable Triggers resolve in the required order. A confirmed victory produces a consistent result and prevents further gameplay actions. | 7 mapped instances passed; 0 failed. | Pass |

## Original report expected result

Attack, block, BP comparison, damage, and applicable Triggers resolve in the required order. A confirmed victory produces a consistent result and prevents further gameplay actions.

## Required checks

- Attack rests source and reserves/reveals damage Life before defender's trigger decisions
- BP comparison sidelines equal-BP blocker while lower-BP attacker leaves both characters in play
- Damage keyword selects its full damage count and Life remains pending until confirmation
- Multiple Life cards reveal together; defender chooses next trigger; target trigger completes before next panel
- Zero-Life victory waits until all revealed Life confirmations complete
- Confirmed outcome and winner agree, pending combat state clears, and subsequent gameplay commands reject without mutation

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCoreFunctionalCasesTests.VictoryWaitsForLastLifeConfirmationThenRejectsFurtherGameplay`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.086363 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.AttackResolutionTests.EqualBpSendsBlockerOutsideAndNeverSendsAttackerOutside`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.017667 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.AttackResolutionTests.LowerBpAttackerDoesNotSidelineEitherCharacter`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004667 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.AttackResolutionTests.DamageKeywordReplacesDirectOneDamageAndAttackerSelectsAllLifeCards`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.086893 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.TriggerAndVictoryTests.MultipleLifeCardsRevealTogetherAndDefenderChoosesNextCard`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.005904 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.TriggerAndVictoryTests.SelectingOneImmediateTriggerReopensSelectionForTheOther`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.006322 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.TriggerAndVictoryTests.TargetTriggerFinishesBeforeNextTriggerPanelOpens`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.006307 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`

```text
Saving results to: C:/Users/Inori/AppData/LocalLow/DefaultCompany/FYP\TestResults.xml

```
