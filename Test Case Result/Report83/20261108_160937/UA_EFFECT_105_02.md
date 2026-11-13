# UA_EFFECT_105_02 — Reject Invalid Raid

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_105_02 | Reject Invalid Raid | An invalid base or insufficient resources prevents Raid. An illegal optional move is not accepted. | 4 mapped instances passed; 0 failed. | Pass |

## Original report expected result

An invalid base or insufficient resources prevents Raid. An illegal optional move is not accepted.

## Required checks

- Wrong-name base, insufficient AP or Energy rejected
- Illegal optional move replacement rejected
- Full canonical rollback, hand retention and original base stack

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges("wrong-base")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.004296 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges("insufficient-ap")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.003098 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges("insufficient-energy")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002909 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCasesLimitedPoolTests.Eva105ReportCase02InvalidRaidRejectsWithoutStateChanges("invalid-move-replacement")`: **Passed**, EditMode, run `20261108T075353624Z-EditMode`, 0.002797 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075353624Z-EditMode\results.xml`
