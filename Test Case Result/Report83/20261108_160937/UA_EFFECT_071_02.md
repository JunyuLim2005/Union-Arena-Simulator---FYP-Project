# UA_EFFECT_071_02 — Apply Conditional Energy Generation

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_071_02 | Apply Conditional Energy Generation | With the required red Rei Ayanami cards of different Required Energy values in the Sideline, activation grants additional red Energy generation until the start of the player's next turn. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

With the required red Rei Ayanami cards of different Required Energy values in the Sideline, activation grants additional red Energy generation until the start of the player's next turn.

## Required checks

- Two red Rei Sideline cards with distinct printed energy permit activation
- Calculated red and total Energy increase by one
- Bonus persists through own turn end and opponent turn
- Actual own next-turn start removes bonus
- New own Main permits activation again

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.ConditionalEnergyPersistsThroughOpponentTurnAndExpiresAtOwnStart`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.009648 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
