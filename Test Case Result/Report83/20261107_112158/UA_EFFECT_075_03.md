# UA_EFFECT_075_03 — Resolve Optional Line Swap

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_EFFECT_075_03 | Resolve Optional Line Swap | After deployment, the player can swap this character with a friendly character on the other line or decline the swap. | 2 mapped instances passed; 0 failed. | Pass |

## Original report expected result

After deployment, the player can swap this character with a friendly character on the other line or decline the swap.

## Required checks

- Sideline deployment opens the subsequent optional swap
- Choosing another-line friendly character exchanges their lines
- Zero-target decline leaves original lines unchanged
- Rested deployment orientation is preserved after either branch

## Actual execution evidence

- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DeploymentOpensOptionalOtherLineSwap(False)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.009754 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
- `FYP.UA.MatchCore.Tests.ReportCardCases069To085Tests.DeploymentOpensOptionalOtherLineSwap(True)`: **Passed**, EditMode, run `20261107T030954553Z-EditMode`, 0.004817 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261107T030954553Z-EditMode\results.xml`
