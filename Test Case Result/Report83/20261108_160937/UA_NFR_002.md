# UA_NFR_002 — Display Essential Match Information

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_NFR_002 | Display Essential Match Information | AP, generated Energy, Life count, current phase, and active-player information remain accessible on the main gameplay screen without opening a secondary menu. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

AP, generated Energy, Life count, current phase, and active-player information remain accessible on the main gameplay screen without opening a secondary menu.

## Required checks

- Production battle scene and presenter display AP, local/opponent generated Energy, both Life counts, phase and active-player information from authoritative snapshots for either local seat.
- Tests Main, Attack/Battle and End phases plus Your turn/Opponent's turn; required labels must be active, nontransparent, attached to an enabled Canvas and overlap the gameplay viewport without opening a menu.

## Test conditions and scope

- Checks production HUD geometry, visibility state and text; does not establish human readability or pixel-perfect layout at all resolutions.

## Actual execution evidence

- `FYP.UA.Networking.Tests.ReportInterfaceCasesTests.MainGameplayScreenShowsResourcesLifePhaseAndActivePlayerForEitherSeat`: **Passed**, PlayMode, run `20261108T075718879Z-PlayMode`, 1.281836 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261108T075718879Z-PlayMode\results.xml`

```text
[UAEffectRuleDatabase] Loaded rules for 7 cards.
[UACombatAnimation] Revision 13: step None -> None, cues=
[UACombatAnimation] Revision 13: prepared cues=0.
[UACombatAnimation] Revision 14: step None -> None, cues=
[UACombatAnimation] Revision 14: prepared cues=0.
[UACombatAnimation] Revision 19: step None -> None, cues=
[UACombatAnimation] Revision 19: prepared cues=0.
[UACombatAnimation] Revision 22: step None -> None, cues=
[UACombatAnimation] Revision 22: prepared cues=0.
[UACombatAnimation] Revision 23: step None -> None, cues=
[UACombatAnimation] Revision 23: prepared cues=0.
[UACombatAnimation] Revision 24: step None -> None, cues=
[UACombatAnimation] Revision 24: prepared cues=0.
[UACombatAnimation] Revision 29: step None -> None, cues=
[UACombatAnimation] Revision 29: prepared cues=0.

```
