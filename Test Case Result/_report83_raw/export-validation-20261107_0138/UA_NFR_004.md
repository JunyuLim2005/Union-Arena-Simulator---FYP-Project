# UA_NFR_004 — Run on the Target Windows Platform

| Test Case ID | Test Case Name | Expected Result | Actual Result | Test Status |
|---|---|---|---|---|
| UA_NFR_004 | Run on the Target Windows Platform | The standalone application launches and completes the predefined playable-match scenario on a qualifying 64-bit Windows 11 computer without a blocking application error. | 1 mapped instances passed; 0 failed. | Pass |

## Original report expected result

The standalone application launches and completes the predefined playable-match scenario on a qualifying 64-bit Windows 11 computer without a blocking application error.

## Required checks

- Execute in actual Windows64 standalone test player, not Editor
- Verify Windows 11 build and 64-bit process
- Load production deck/data and complete the same playable network scenario without blocking error

## Actual execution evidence

- `FYP.UA.Networking.Tests.ReportNetworkCasesTests.Windows64StandaloneCompletesPlayableMatch`: **Passed**, StandaloneWindows64, run `20261106T173058537Z-StandaloneWindows64`, 72.439933 seconds.
  XML: `C:\Users\Inori\Unity\FYP\Test Case Result\_report83_raw\20261106T173058537Z-StandaloneWindows64\results.xml`

```text
Target: Windows 11  (10.0.26300); RAM=32595MB; CPU=13th Gen Intel(R) Core(TM) i5-13400F; graphics=NVIDIA GeForce RTX 4070; screen=1920x1080
[UAEffectRuleDatabase] Loaded rules for 7 cards.
[UACombatAnimation] Revision 1: step None -> None, cues=
[UACombatAnimation] Revision 1: prepared cues=0.
[UACombatAnimation] Revision 2: step None -> None, cues=
[UACombatAnimation] Revision 2: prepared cues=0.
[UACombatAnimation] Revision 3: step None -> None, cues=
[UACombatAnimation] Revision 3: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-079UR': The active catalog has no sprite address 'images/UAPR_EVA-1-079UR'.
Failed to load card art 'images/UAPR_EVA-1-079UR': The active catalog has no sprite address 'images/UAPR_EVA-1-079UR'.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
Failed to load card art 'images/UA44BT_EVA-1-100U': The active catalog has no sprite address 'images/UA44BT_EVA-1-100U'.
Failed to load card art 'images/UA44BT_EVA-1-074U': The active catalog has no sprite address 'images/UA44BT_EVA-1-074U'.
Failed to load card art 'images/UA44BT_EVA-1-084C': The active catalog has no sprite address 'images/UA44BT_EVA-1-084C'.
Failed to load card art 'images/UA44BT_EVA-1-084C': The active catalog has no sprite address 'images/UA44BT_EVA-1-084C'.
[UACombatAnimation] Revision 4: step None -> None, cues=
[UACombatAnimation] Revision 4: prepared cues=0.
[UACombatAnimation] Revision 5: step None -> None, cues=
[UACombatAnimation] Revision 5: prepared cues=0.
[UACombatAnimation] Revision 6: step None -> None, cues=
[UACombatAnimation] Revision 6: prepared cues=0.
[UACombatAnimation] Revision 7: step None -> None, cues=
[UACombatAnimation] Revision 7: prepared cues=0.
[UACombatAnimation] Revision 8: step None -> None, cues=
[UACombatAnimation] Revision 8: prepared cues=0.
Failed to load card art 'images/UA44BT_EVA-1-085R': The active catalog has no sprite address 'images/UA44BT_EVA-1-085R'.
[UACombatAnimation] Enqueued 2 cue(s); running=False.
[UACombatAnimation] Playing Entry with 1 proxy/proxies.
[UACombatAnimation] Playing Draw with 2 proxy/proxies.
[UACombatAnimation] Sequence completed.
Failed to load card art 'images/UAPR_EVA-1-079UR': The active catalog has no sprite address 'images/UAPR_EVA-1-079UR'.
Failed to load card art 'images/UAPR_EVA-1-079UR': The active catalog has no sprite address 'images/UAPR_EVA-1-079UR'.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
Failed to load card art 'images/UA44BT_EVA-1-100U': The active catalog has no sprite address 'images/UA44BT_EVA-1-100U'.
Failed to load card art 'images/UA44BT_EVA-1-074U': The active catalog has no sprite address 'images/UA44BT_EVA-1-074U'.
Failed to load card art 'images/UA44BT_EVA-1-084C': The active catalog has no sprite address 'images/UA44BT_EVA-1-084C'.
Failed to load card art 'images/UA44BT_EVA-1-085R': The active catalog has no sprite address 'images/UA44BT_EVA-1-085R'.
[UACombatAnimation] Revision 9: step None -> None, cues=
[UACombatAnimation] Revision 9: prepared cues=0.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Draw with 2 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 10: step None -> None, cues=
[UACombatAnimation] Revision 10: prepared cues=0.
[UACombatAnimation] Revision 11: step None -> None, cues=
[UACombatAnimation] Revision 11: prepared cues=0.
[UACombatAnimation] Revision 12: step None -> None, cues=
[UACombatAnimation] Revision 12: prepared cues=0.
Failed to load card art 'images/UA44BT_EVA-1-069C': The active catalog has no sprite address 'images/UA44BT_EVA-1-069C'.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Entry with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 13: step None -> None, cues=
[UACombatAnimation] Revision 13: prepared cues=0.
[UACombatAnimation] Revision 14: step None -> None, cues=
[UACombatAnimation] Revision 14: prepared cues=0.
[UACombatAnimation] Revision 15: step None -> None, cues=
[UACombatAnimation] Revision 15: prepared cues=0.
Failed to load card art 'images/UA44ST_EVA-1-102R': The active catalog has no sprite address 'images/UA44ST_EVA-1-102R'.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Draw with 2 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 16: step None -> None, cues=
[UACombatAnimation] Revision 16: prepared cues=0.
[UACombatAnimation] Revision 17: step None -> None, cues=
[UACombatAnimation] Revision 17: prepared cues=0.
[UACombatAnimation] Revision 18: step None -> None, cues=
[UACombatAnimation] Revision 18: prepared cues=0.
Failed to load card art 'images/UA44BT_EVA-1-069C': The active catalog has no sprite address 'images/UA44BT_EVA-1-069C'.
[UACombatAnimation] Enqueued 2 cue(s); running=False.
[UACombatAnimation] Playing Entry with 1 proxy/proxies.
[UACombatAnimation] Playing Draw with 2 proxy/proxies.
[UACombatAnimation] Sequence completed.
Failed to load card art 'images/UAPR_EVA-1-079UR': The active catalog has no sprite address 'images/UAPR_EVA-1-079UR'.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
Failed to load card art 'images/UA44BT_EVA-1-100U': The active catalog has no sprite address 'images/UA44BT_EVA-1-100U'.
Failed to load card art 'images/UA44BT_EVA-1-074U': The active catalog has no sprite address 'images/UA44BT_EVA-1-074U'.
Failed to load card art 'images/UA44BT_EVA-1-085R': The active catalog has no sprite address 'images/UA44BT_EVA-1-085R'.
Failed to load card art 'images/UA44ST_EVA-1-102R': The active catalog has no sprite address 'images/UA44ST_EVA-1-102R'.
Failed to load card art 'images/UA44BT_EVA-1-069C': The active catalog has no sprite address 'images/UA44BT_EVA-1-069C'.
[UACombatAnimation] Revision 19: step None -> None, cues=
[UACombatAnimation] Revision 19: prepared cues=0.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Draw with 2 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 20: step None -> None, cues=
[UACombatAnimation] Revision 20: prepared cues=0.
[UACombatAnimation] Revision 21: step None -> None, cues=
[UACombatAnimation] Revision 21: prepared cues=0.
[UACombatAnimation] Revision 22: step None -> None, cues=
[UACombatAnimation] Revision 22: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Entry with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 23: step None -> None, cues=
[UACombatAnimation] Revision 23: prepared cues=0.
[UACombatAnimation] Revision 24: step None -> None, cues=
[UACombatAnimation] Revision 24: prepared cues=0.
[UACombatAnimation] Revision 25: step None -> None, cues=
[UACombatAnimation] Revision 25: prepared cues=0.
Failed to load card art 'images/UA44BT_EVA-1-071R': The active catalog has no sprite address 'images/UA44BT_EVA-1-071R'.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Entry with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 26: step None -> None, cues=
[UACombatAnimation] Revision 26: prepared cues=0.
[UACombatAnimation] Revision 27: step None -> None, cues=
[UACombatAnimation] Revision 27: prepared cues=0.
[UACombatAnimation] Revision 28: step None -> None, cues=
[UACombatAnimation] Revision 28: prepared cues=0.
Failed to load card art 'images/UA44BT_EVA-1-075R': The active catalog has no sprite address 'images/UA44BT_EVA-1-075R'.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Draw with 2 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 29: step None -> None, cues=
[UACombatAnimation] Revision 29: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 30: step None -> None, cues=
[UACombatAnimation] Revision 30: prepared cues=0.
[UACombatAnimation] Revision 31: step None -> None, cues=
[UACombatAnimation] Revision 31: prepared cues=0.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Entry with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 32: step None -> None, cues=
[UACombatAnimation] Revision 32: prepared cues=0.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Entry with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
Failed to load card art 'images/UA44BT_EVA-1-074U': The active catalog has no sprite address 'images/UA44BT_EVA-1-074U'.
Failed to load card art 'images/UA44BT_EVA-1-071R': The active catalog has no sprite address 'images/UA44BT_EVA-1-071R'.
[UACombatAnimation] Revision 33: step None -> None, cues=
[UACombatAnimation] Revision 33: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
Failed to load card art 'images/UA44BT_EVA-1-074U': The active catalog has no sprite address 'images/UA44BT_EVA-1-074U'.
Failed to load card art 'images/UA44BT_EVA-1-071R': The active catalog has no sprite address 'images/UA44BT_EVA-1-071R'.
[UACombatAnimation] Revision 34: step None -> None, cues=
[UACombatAnimation] Revision 34: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 35: step None -> None, cues=
[UACombatAnimation] Revision 35: prepared cues=0.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Entry with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 36: step None -> None, cues=
[UACombatAnimation] Revision 36: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 37: step None -> None, cues=
[UACombatAnimation] Revision 37: prepared cues=0.
[UACombatAnimation] Revision 38: step None -> None, cues=
[UACombatAnimation] Revision 38: prepared cues=0.
[UACombatAnimation] Revision 39: step None -> None, cues=
[UACombatAnimation] Revision 39: prepared cues=0.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Draw with 2 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 40: step None -> None, cues=
[UACombatAnimation] Revision 40: prepared cues=0.
[UACombatAnimation] Revision 41: step None -> None, cues=
[UACombatAnimation] Revision 41: prepared cues=0.
[UACombatAnimation] Revision 42: step None -> None, cues=
[UACombatAnimation] Revision 42: prepared cues=0.
[UACombatAnimation] Revision 43: step None -> SelectingInitialLife, cues=
[UACombatAnimation] Revision 43: prepared cues=0.
[UACombatAnimation] Revision 44: step SelectingInitialLife -> AwaitingBlockDecision, cues=
[UACombatAnimation] Revision 44: prepared cues=0.
[UACombatAnimation] Revision 45: step AwaitingBlockDecision -> TriggerCheck, cues=Attack,LifeDamage
[UACombatAnimation] Revision 45: prepared cues=2.
Failed to load card art 'images/UA44BT_EVA-1-094C': The active catalog has no sprite address 'images/UA44BT_EVA-1-094C'.
[UACombatAnimation] Enqueued 2 cue(s); running=False.
[UACombatAnimation] Playing Attack with 1 proxy/proxies.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Playing LifeDamage with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
Failed to load card art 'images/UA44BT_EVA-1-094C': The active catalog has no sprite address 'images/UA44BT_EVA-1-094C'.
[UACombatAnimation] Revision 46: step TriggerCheck -> TriggerCheck, cues=
[UACombatAnimation] Revision 46: prepared cues=0.
[UACombatAnimation] Revision 47: step TriggerCheck -> None, cues=
[UACombatAnimation] Revision 47: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 48: step None -> None, cues=
[UACombatAnimation] Revision 48: prepared cues=0.
[UACombatAnimation] Revision 49: step None -> None, cues=
[UACombatAnimation] Revision 49: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Draw with 2 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 50: step None -> None, cues=
[UACombatAnimation] Revision 50: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 51: step None -> None, cues=
[UACombatAnimation] Revision 51: prepared cues=0.
[UACombatAnimation] Revision 52: step None -> None, cues=
[UACombatAnimation] Revision 52: prepared cues=0.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Entry with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
Failed to load card art 'images/UA44BT_EVA-1-074U': The active catalog has no sprite address 'images/UA44BT_EVA-1-074U'.
Failed to load card art 'images/UA44BT_EVA-1-071R': The active catalog has no sprite address 'images/UA44BT_EVA-1-071R'.
Failed to load card art 'images/UAPR_EVA-1-079UR': The active catalog has no sprite address 'images/UAPR_EVA-1-079UR'.
[UACombatAnimation] Revision 53: step None -> None, cues=
[UACombatAnimation] Revision 53: prepared cues=0.
Failed to load card art 'images/UA44BT_EVA-1-074U': The active catalog has no sprite address 'images/UA44BT_EVA-1-074U'.
Failed to load card art 'images/UA44BT_EVA-1-071R': The active catalog has no sprite address 'images/UA44BT_EVA-1-071R'.
Failed to load card art 'images/UAPR_EVA-1-079UR': The active catalog has no sprite address 'images/UAPR_EVA-1-079UR'.
[UACombatAnimation] Revision 54: step None -> None, cues=
[UACombatAnimation] Revision 54: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 55: step None -> None, cues=
[UACombatAnimation] Revision 55: prepared cues=0.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Entry with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 56: step None -> None, cues=
[UACombatAnimation] Revision 56: prepared cues=0.
Failed to load card art 'images/UA44BT_EVA-1-069C': The active catalog has no sprite address 'images/UA44BT_EVA-1-069C'.
Failed to load card art 'images/UA44BT_EVA-1-074U': The active catalog has no sprite address 'images/UA44BT_EVA-1-074U'.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
Failed to load card art 'images/UA44BT_EVA-1-084C': The active catalog has no sprite address 'images/UA44BT_EVA-1-084C'.
Failed to load card art 'images/UA44BT_EVA-1-084C': The active catalog has no sprite address 'images/UA44BT_EVA-1-084C'.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 57: step None -> None, cues=
[UACombatAnimation] Revision 57: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 58: step None -> None, cues=
[UACombatAnimation] Revision 58: prepared cues=0.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Entry with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
Failed to load card art 'images/UA44BT_EVA-1-074U': The active catalog has no sprite address 'images/UA44BT_EVA-1-074U'.
Failed to load card art 'images/UA44BT_EVA-1-071R': The active catalog has no sprite address 'images/UA44BT_EVA-1-071R'.
[UACombatAnimation] Revision 59: step None -> None, cues=
[UACombatAnimation] Revision 59: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 60: step None -> None, cues=
[UACombatAnimation] Revision 60: prepared cues=0.
[UACombatAnimation] Revision 61: step None -> SelectingInitialLife, cues=
[UACombatAnimation] Revision 61: prepared cues=0.
[UACombatAnimation] Revision 62: step SelectingInitialLife -> AwaitingBlockDecision, cues=
[UACombatAnimation] Revision 62: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 63: step AwaitingBlockDecision -> TriggerCheck, cues=Attack,LifeDamage
[UACombatAnimation] Revision 63: prepared cues=2.
Failed to load card art 'images/UA44BT_EVA-1-075R': The active catalog has no sprite address 'images/UA44BT_EVA-1-075R'.
[UACombatAnimation] Enqueued 2 cue(s); running=False.
[UACombatAnimation] Playing Attack with 1 proxy/proxies.
[UACombatAnimation] Playing LifeDamage with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 64: step TriggerCheck -> TriggerCheck, cues=
[UACombatAnimation] Revision 64: prepared cues=0.
[UACombatAnimation] Revision 65: step TriggerCheck -> None, cues=
[UACombatAnimation] Revision 65: prepared cues=0.
[UACombatAnimation] Revision 66: step None -> SelectingInitialLife, cues=
[UACombatAnimation] Revision 66: prepared cues=0.
[UACombatAnimation] Revision 67: step SelectingInitialLife -> AwaitingBlockDecision, cues=
[UACombatAnimation] Revision 67: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 68: step AwaitingBlockDecision -> TriggerCheck, cues=Attack,LifeDamage
[UACombatAnimation] Revision 68: prepared cues=2.
Failed to load card art 'images/UA44BT_EVA-1-100U': The active catalog has no sprite address 'images/UA44BT_EVA-1-100U'.
[UACombatAnimation] Enqueued 2 cue(s); running=False.
[UACombatAnimation] Playing Attack with 1 proxy/proxies.
[UACombatAnimation] Playing LifeDamage with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 69: step TriggerCheck -> TriggerCheck, cues=
[UACombatAnimation] Revision 69: prepared cues=0.
[UACombatAnimation] Revision 70: step TriggerCheck -> None, cues=
[UACombatAnimation] Revision 70: prepared cues=0.
[UACombatAnimation] Revision 71: step None -> None, cues=
[UACombatAnimation] Revision 71: prepared cues=0.
[UACombatAnimation] Revision 72: step None -> None, cues=
[UACombatAnimation] Revision 72: prepared cues=0.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Draw with 2 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 73: step None -> None, cues=
[UACombatAnimation] Revision 73: prepared cues=0.
[UACombatAnimation] Revision 74: step None -> None, cues=
[UACombatAnimation] Revision 74: prepared cues=0.
[UACombatAnimation] Revision 75: step None -> None, cues=
[UACombatAnimation] Revision 75: prepared cues=0.
[UACombatAnimation] Revision 76: step None -> SelectingInitialLife, cues=
[UACombatAnimation] Revision 76: prepared cues=0.
[UACombatAnimation] Revision 77: step SelectingInitialLife -> AwaitingBlockDecision, cues=
[UACombatAnimation] Revision 77: prepared cues=0.
[UACombatAnimation] Revision 78: step AwaitingBlockDecision -> TriggerCheck, cues=Attack,LifeDamage
[UACombatAnimation] Revision 78: prepared cues=2.
Failed to load card art 'images/UA44BT_EVA-1-071R': The active catalog has no sprite address 'images/UA44BT_EVA-1-071R'.
[UACombatAnimation] Enqueued 2 cue(s); running=False.
[UACombatAnimation] Playing Attack with 1 proxy/proxies.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Playing LifeDamage with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
Failed to load card art 'images/UA44BT_EVA-1-071R': The active catalog has no sprite address 'images/UA44BT_EVA-1-071R'.
[UACombatAnimation] Revision 79: step TriggerCheck -> TriggerCheck, cues=
[UACombatAnimation] Revision 79: prepared cues=0.
[UACombatAnimation] Revision 80: step TriggerCheck -> None, cues=
[UACombatAnimation] Revision 80: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 81: step None -> None, cues=
[UACombatAnimation] Revision 81: prepared cues=0.
[UACombatAnimation] Revision 82: step None -> None, cues=
[UACombatAnimation] Revision 82: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-079UR': The active catalog has no sprite address 'images/UAPR_EVA-1-079UR'.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Draw with 2 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 83: step None -> None, cues=
[UACombatAnimation] Revision 83: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 84: step None -> None, cues=
[UACombatAnimation] Revision 84: prepared cues=0.
[UACombatAnimation] Revision 85: step None -> None, cues=
[UACombatAnimation] Revision 85: prepared cues=0.
[UACombatAnimation] Revision 86: step None -> SelectingInitialLife, cues=
[UACombatAnimation] Revision 86: prepared cues=0.
[UACombatAnimation] Revision 87: step SelectingInitialLife -> AwaitingBlockDecision, cues=
[UACombatAnimation] Revision 87: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 88: step AwaitingBlockDecision -> TriggerCheck, cues=Attack,LifeDamage
[UACombatAnimation] Revision 88: prepared cues=2.
Failed to load card art 'images/UA44BT_EVA-1-069C': The active catalog has no sprite address 'images/UA44BT_EVA-1-069C'.
[UACombatAnimation] Enqueued 2 cue(s); running=False.
[UACombatAnimation] Playing Attack with 1 proxy/proxies.
[UACombatAnimation] Playing LifeDamage with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 89: step TriggerCheck -> TriggerCheck, cues=
[UACombatAnimation] Revision 89: prepared cues=0.
[UACombatAnimation] Revision 90: step TriggerCheck -> None, cues=
[UACombatAnimation] Revision 90: prepared cues=0.
[UACombatAnimation] Revision 91: step None -> SelectingInitialLife, cues=
[UACombatAnimation] Revision 91: prepared cues=0.
[UACombatAnimation] Revision 92: step SelectingInitialLife -> AwaitingBlockDecision, cues=
[UACombatAnimation] Revision 92: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 93: step AwaitingBlockDecision -> TriggerCheck, cues=Attack,LifeDamage
[UACombatAnimation] Revision 93: prepared cues=2.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Enqueued 2 cue(s); running=False.
[UACombatAnimation] Playing Attack with 1 proxy/proxies.
[UACombatAnimation] Playing LifeDamage with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 94: step TriggerCheck -> TriggerCheck, cues=
[UACombatAnimation] Revision 94: prepared cues=0.
[UACombatAnimation] Revision 95: step TriggerCheck -> None, cues=
[UACombatAnimation] Revision 95: prepared cues=0.
[UACombatAnimation] Revision 96: step None -> SelectingInitialLife, cues=
[UACombatAnimation] Revision 96: prepared cues=0.
[UACombatAnimation] Revision 97: step SelectingInitialLife -> AwaitingBlockDecision, cues=
[UACombatAnimation] Revision 97: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 98: step AwaitingBlockDecision -> TriggerCheck, cues=Attack,LifeDamage
[UACombatAnimation] Revision 98: prepared cues=2.
Failed to load card art 'images/UA44BT_EVA-1-075R': The active catalog has no sprite address 'images/UA44BT_EVA-1-075R'.
[UACombatAnimation] Enqueued 2 cue(s); running=False.
[UACombatAnimation] Playing Attack with 1 proxy/proxies.
[UACombatAnimation] Playing LifeDamage with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 99: step TriggerCheck -> TriggerCheck, cues=
[UACombatAnimation] Revision 99: prepared cues=0.
[UACombatAnimation] Revision 100: step TriggerCheck -> None, cues=
[UACombatAnimation] Revision 100: prepared cues=0.
[UACombatAnimation] Revision 101: step None -> SelectingInitialLife, cues=
[UACombatAnimation] Revision 101: prepared cues=0.
[UACombatAnimation] Revision 102: step SelectingInitialLife -> AwaitingBlockDecision, cues=
[UACombatAnimation] Revision 102: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 103: step AwaitingBlockDecision -> TriggerCheck, cues=Attack,LifeDamage
[UACombatAnimation] Revision 103: prepared cues=2.
Failed to load card art 'images/UA44BT_EVA-1-094C': The active catalog has no sprite address 'images/UA44BT_EVA-1-094C'.
[UACombatAnimation] Enqueued 2 cue(s); running=False.
[UACombatAnimation] Playing Attack with 1 proxy/proxies.
[UACombatAnimation] Playing LifeDamage with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 104: step TriggerCheck -> TriggerCheck, cues=
[UACombatAnimation] Revision 104: prepared cues=0.
[UACombatAnimation] Revision 105: step TriggerCheck -> None, cues=
[UACombatAnimation] Revision 105: prepared cues=0.
[UACombatAnimation] Revision 106: step None -> None, cues=
[UACombatAnimation] Revision 106: prepared cues=0.
[UACombatAnimation] Revision 107: step None -> None, cues=
[UACombatAnimation] Revision 107: prepared cues=0.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Draw with 2 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 108: step None -> None, cues=
[UACombatAnimation] Revision 108: prepared cues=0.
[UACombatAnimation] Revision 109: step None -> None, cues=
[UACombatAnimation] Revision 109: prepared cues=0.
[UACombatAnimation] Revision 110: step None -> None, cues=
[UACombatAnimation] Revision 110: prepared cues=0.
[UACombatAnimation] Revision 111: step None -> SelectingInitialLife, cues=
[UACombatAnimation] Revision 111: prepared cues=0.
[UACombatAnimation] Revision 112: step SelectingInitialLife -> AwaitingBlockDecision, cues=
[UACombatAnimation] Revision 112: prepared cues=0.
[UACombatAnimation] Revision 113: step AwaitingBlockDecision -> TriggerCheck, cues=Attack,LifeDamage
[UACombatAnimation] Revision 113: prepared cues=2.
Failed to load card art 'images/UA44BT_EVA-1-071R': The active catalog has no sprite address 'images/UA44BT_EVA-1-071R'.
[UACombatAnimation] Enqueued 2 cue(s); running=False.
[UACombatAnimation] Playing Attack with 1 proxy/proxies.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Playing LifeDamage with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
Failed to load card art 'images/UA44BT_EVA-1-071R': The active catalog has no sprite address 'images/UA44BT_EVA-1-071R'.
[UACombatAnimation] Revision 114: step TriggerCheck -> TriggerCheck, cues=
[UACombatAnimation] Revision 114: prepared cues=0.
[UACombatAnimation] Revision 115: step TriggerCheck -> None, cues=
[UACombatAnimation] Revision 115: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 116: step None -> None, cues=
[UACombatAnimation] Revision 116: prepared cues=0.
[UACombatAnimation] Revision 117: step None -> None, cues=
[UACombatAnimation] Revision 117: prepared cues=0.
[UACombatAnimation] Revision 118: step None -> None, cues=
[UACombatAnimation] Revision 118: prepared cues=0.
Failed to load card art 'images/UA44BT_EVA-1-069C': The active catalog has no sprite address 'images/UA44BT_EVA-1-069C'.
[UACombatAnimation] Enqueued 1 cue(s); running=False.
[UACombatAnimation] Playing Draw with 2 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 119: step None -> None, cues=
[UACombatAnimation] Revision 119: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 120: step None -> None, cues=
[UACombatAnimation] Revision 120: prepared cues=0.
[UACombatAnimation] Revision 121: step None -> None, cues=
[UACombatAnimation] Revision 121: prepared cues=0.
[UACombatAnimation] Revision 122: step None -> SelectingInitialLife, cues=
[UACombatAnimation] Revision 122: prepared cues=0.
[UACombatAnimation] Revision 123: step SelectingInitialLife -> AwaitingBlockDecision, cues=
[UACombatAnimation] Revision 123: prepared cues=0.
Failed to load card art 'images/UAPR_EVA-1-070U': The active catalog has no sprite address 'images/UAPR_EVA-1-070U'.
[UACombatAnimation] Revision 124: step AwaitingBlockDecision -> TriggerCheck, cues=Attack,LifeDamage
[UACombatAnimation] Revision 124: prepared cues=2.
Failed to load card art 'images/UA44BT_EVA-1-069C': The active catalog has no sprite address 'images/UA44BT_EVA-1-069C'.
[UACombatAnimation] Enqueued 2 cue(s); running=False.
[UACombatAnimation] Playing Attack with 1 proxy/proxies.
[UACombatAnimation] Playing LifeDamage with 1 proxy/proxies.
[UACombatAnimation] Sequence completed.
[UACombatAnimation] Revision 125: step TriggerCheck -> TriggerCheck, cues=
[UACombatAnimation] Revision 125: prepared cues=0.
[UACombatAnimation] Revision 126: step TriggerCheck -> None, cues=
[UACombatAnimation] Revision 126: prepared cues=0.
Roles: participant A seat=0, participant B seat=1; host seat=0, client seat=1; actual NGO loopback; production 50-card decks.
Connected 127.0.0.1:23500; revision=0
1: seat=0, SubmitRpsChoice, revision=1, turn=1, phase=Start, attack=None, outcome=InProgress
2: seat=1, SubmitRpsChoice, revision=2, turn=1, phase=Start, attack=None, outcome=InProgress
3: seat=0, ChooseTurnOrder, revision=3, turn=1, phase=Start, attack=None, outcome=InProgress
4: seat=0, DecideMulligan, revision=4, turn=1, phase=Start, attack=None, outcome=InProgress
5: seat=1, DecideMulligan, revision=5, turn=1, phase=Draw, attack=None, outcome=InProgress
6: seat=0, DecideExtraDraw, revision=6, turn=1, phase=Move, attack=None, outcome=InProgress
7: seat=0, AdvancePhase, revision=7, turn=1, phase=Main, attack=None, outcome=InProgress
8: seat=0, PlayCharacter, revision=8, turn=1, phase=Main, attack=None, outcome=InProgress
9: seat=0, ResolveHandLimit, revision=9, turn=2, phase=Draw, attack=None, outcome=InProgress
10: seat=1, DecideExtraDraw, revision=10, turn=2, phase=Move, attack=None, outcome=InProgress
11: seat=1, AdvancePhase, revision=11, turn=2, phase=Main, attack=None, outcome=InProgress
12: seat=1, PlayCharacter, revision=12, turn=2, phase=Main, attack=None, outcome=InProgress
13: seat=1, AdvancePhase, revision=13, turn=2, phase=Attack, attack=None, outcome=InProgress
14: seat=1, AdvancePhase, revision=14, turn=2, phase=End, attack=None, outcome=InProgress
15: seat=1, AdvancePhase, revision=15, turn=3, phase=Draw, attack=None, outcome=InProgress
16: seat=0, DecideExtraDraw, revision=16, turn=3, phase=Move, attack=None, outcome=InProgress
17: seat=0, AdvancePhase, revision=17, turn=3, phase=Main, attack=None, outcome=InProgress
18: seat=0, PlayCharacter, revision=18, turn=3, phase=Main, attack=None, outcome=InProgress
19: seat=0, ResolveHandLimit, revision=19, turn=4, phase=Draw, attack=None, outcome=InProgress
20: seat=1, DecideExtraDraw, revision=20, turn=4, phase=Move, attack=None, outcome=InProgress
21: seat=1, AdvancePhase, revision=21, turn=4, phase=Main, attack=None, outcome=InProgress
22: seat=1, PlayCharacter, revision=22, turn=4, phase=Main, attack=None, outcome=InProgress
23: seat=1, CancelOptionalChoice, revision=23, turn=4, phase=Main, attack=None, outcome=InProgress
24: seat=1, OrderCards, revision=24, turn=4, phase=Main, attack=None, outcome=InProgress
25: seat=1, PlayCharacter, revision=25, turn=4, phase=Main, attack=None, outcome=InProgress
26: seat=1, AdvancePhase, revision=26, turn=4, phase=Attack, attack=None, outcome=InProgress
27: seat=1, AdvancePhase, revision=27, turn=4, phase=End, attack=None, outcome=InProgress
28: seat=1, AdvancePhase, revision=28, turn=5, phase=Draw, attack=None, outcome=InProgress
29: seat=0, DecideExtraDraw, revision=29, turn=5, phase=Move, attack=None, outcome=InProgress
30: seat=0, AdvancePhase, revision=30, turn=5, phase=Main, attack=None, outcome=InProgress
31: seat=0, PlayCharacter, revision=31, turn=5, phase=Main, attack=None, outcome=InProgress
32: seat=0, PlayCharacter, revision=32, turn=5, phase=Main, attack=None, outcome=InProgress
33: seat=0, CancelOptionalChoice, revision=33, turn=5, phase=Main, attack=None, outcome=InProgress
34: seat=0, OrderCards, revision=34, turn=5, phase=Main, attack=None, outcome=InProgress
35: seat=0, PlayCharacter, revision=35, turn=5, phase=Main, attack=None, outcome=InProgress
36: seat=0, CancelOptionalChoice, revision=36, turn=5, phase=Main, attack=None, outcome=InProgress
37: seat=0, AdvancePhase, revision=37, turn=5, phase=Attack, attack=None, outcome=InProgress
38: seat=0, AdvancePhase, revision=38, turn=5, phase=End, attack=None, outcome=InProgress
39: seat=0, AdvancePhase, revision=39, turn=6, phase=Draw, attack=None, outcome=InProgress
40: seat=1, DecideExtraDraw, revision=40, turn=6, phase=Move, attack=None, outcome=InProgress
41: seat=1, AdvancePhase, revision=41, turn=6, phase=Main, attack=None, outcome=InProgress
42: seat=1, AdvancePhase, revision=42, turn=6, phase=Attack, attack=None, outcome=InProgress
43: seat=1, DeclareAttack, revision=43, turn=6, phase=Attack, attack=SelectingInitialLife, outcome=InProgress
44: seat=1, SelectLifeCards, revision=44, turn=6, phase=Attack, attack=AwaitingBlockDecision, outcome=InProgress
45: seat=0, PassBlock, revision=45, turn=6, phase=Attack, attack=TriggerCheck, outcome=InProgress
46: seat=0, ChooseCards, revision=46, turn=6, phase=Attack, attack=TriggerCheck, outcome=InProgress
47: seat=0, CancelOptionalChoice, revision=47, turn=6, phase=Attack, attack=None, outcome=InProgress
48: seat=1, AdvancePhase, revision=48, turn=6, phase=End, attack=None, outcome=InProgress
49: seat=1, AdvancePhase, revision=49, turn=7, phase=Draw, attack=None, outcome=InProgress
50: seat=0, DecideExtraDraw, revision=50, turn=7, phase=Move, attack=None, outcome=InProgress
51: seat=0, AdvancePhase, revision=51, turn=7, phase=Main, attack=None, outcome=InProgress
52: seat=0, PlayCharacter, revision=52, turn=7, phase=Main, attack=None, outcome=InProgress
53: seat=0, CancelOptionalChoice, revision=53, turn=7, phase=Main, attack=None, outcome=InProgress
54: seat=0, OrderCards, revision=54, turn=7, phase=Main, attack=None, outcome=InProgress
55: seat=0, PlayCharacter, revision=55, turn=7, phase=Main, attack=None, outcome=InProgress
56: seat=0, ChooseOption, revision=56, turn=7, phase=Main, attack=None, outcome=InProgress
57: seat=0, CancelOptionalChoice, revision=57, turn=7, phase=Main, attack=None, outcome=InProgress
58: seat=0, PlayCharacter, revision=58, turn=7, phase=Main, attack=None, outcome=InProgress
59: seat=0, CancelOptionalChoice, revision=59, turn=7, phase=Main, attack=None, outcome=InProgress
60: seat=0, AdvancePhase, revision=60, turn=7, phase=Attack, attack=None, outcome=InProgress
61: seat=0, DeclareAttack, revision=61, turn=7, phase=Attack, attack=SelectingInitialLife, outcome=InProgress
62: seat=0, SelectLifeCards, revision=62, turn=7, phase=Attack, attack=AwaitingBlockDecision, outcome=InProgress
63: seat=1, PassBlock, revision=63, turn=7, phase=Attack, attack=TriggerCheck, outcome=InProgress
64: seat=1, ChooseCards, revision=64, turn=7, phase=Attack, attack=TriggerCheck, outcome=InProgress
65: seat=1, CancelOptionalChoice, revision=65, turn=7, phase=Attack, attack=None, outcome=InProgress
66: seat=0, DeclareAttack, revision=66, turn=7, phase=Attack, attack=SelectingInitialLife, outcome=InProgress
67: seat=0, SelectLifeCards, revision=67, turn=7, phase=Attack, attack=AwaitingBlockDecision, outcome=InProgress
68: seat=1, PassBlock, revision=68, turn=7, phase=Attack, attack=TriggerCheck, outcome=InProgress
69: seat=1, ChooseCards, revision=69, turn=7, phase=Attack, attack=TriggerCheck, outcome=InProgress
70: seat=1, CancelOptionalChoice, revision=70, turn=7, phase=Attack, attack=None, outcome=InProgress
71: seat=0, AdvancePhase, revision=71, turn=7, phase=End, attack=None, outcome=InProgress
72: seat=0, AdvancePhase, revision=72, turn=8, phase=Draw, attack=None, outcome=InProgress
73: seat=1, DecideExtraDraw, revision=73, turn=8, phase=Move, attack=None, outcome=InProgress
74: seat=1, AdvancePhase, revision=74, turn=8, phase=Main, attack=None, outcome=InProgress
75: seat=1, AdvancePhase, revision=75, turn=8, phase=Attack, attack=None, outcome=InProgress
76: seat=1, DeclareAttack, revision=76, turn=8, phase=Attack, attack=SelectingInitialLife, outcome=InProgress
77: seat=1, SelectLifeCards, revision=77, turn=8, phase=Attack, attack=AwaitingBlockDecision, outcome=InProgress
78: seat=0, PassBlock, revision=78, turn=8, phase=Attack, attack=TriggerCheck, outcome=InProgress
79: seat=0, ChooseCards, revision=79, turn=8, phase=Attack, attack=TriggerCheck, outcome=InProgress
80: seat=0, ChooseOption, revision=80, turn=8, phase=Attack, attack=None, outcome=InProgress
81: seat=1, AdvancePhase, revision=81, turn=8, phase=End, attack=None, outcome=InProgress
82: seat=1, AdvancePhase, revision=82, turn=9, phase=Draw, attack=None, outcome=InProgress
83: seat=0, DecideExtraDraw, revision=83, turn=9, phase=Move, attack=None, outcome=InProgress
84: seat=0, AdvancePhase, revision=84, turn=9, phase=Main, attack=None, outcome=InProgress
85: seat=0, AdvancePhase, revision=85, turn=9, phase=Attack, attack=None, outcome=InProgress
86: seat=0, DeclareAttack, revision=86, turn=9, phase=Attack, attack=SelectingInitialLife, outcome=InProgress
87: seat=0, SelectLifeCards, revision=87, turn=9, phase=Attack, attack=AwaitingBlockDecision, outcome=InProgress
88: seat=1, PassBlock, revision=88, turn=9, phase=Attack, attack=TriggerCheck, outcome=InProgress
89: seat=1, ChooseCards, revision=89, turn=9, phase=Attack, attack=TriggerCheck, outcome=InProgress
90: seat=1, ChooseOption, revision=90, turn=9, phase=Attack, attack=None, outcome=InProgress
91: seat=0, DeclareAttack, revision=91, turn=9, phase=Attack, attack=SelectingInitialLife, outcome=InProgress
92: seat=0, SelectLifeCards, revision=92, turn=9, phase=Attack, attack=AwaitingBlockDecision, outcome=InProgress
93: seat=1, PassBlock, revision=93, turn=9, phase=Attack, attack=TriggerCheck, outcome=InProgress
94: seat=1, ChooseCards, revision=94, turn=9, phase=Attack, attack=TriggerCheck, outcome=InProgress
95: seat=1, CancelOptionalChoice, revision=95, turn=9, phase=Attack, attack=None, outcome=InProgress
96: seat=0, DeclareAttack, revision=96, turn=9, phase=Attack, attack=SelectingInitialLife, outcome=InProgress
97: seat=0, SelectLifeCards, revision=97, turn=9, phase=Attack, attack=AwaitingBlockDecision, outcome=InProgress
98: seat=1, PassBlock, revision=98, turn=9, phase=Attack, attack=TriggerCheck, outcome=InProgress
99: seat=1, ChooseCards, revision=99, turn=9, phase=Attack, attack=TriggerCheck, outcome=InProgress
100: seat=1, CancelOptionalChoice, revision=100, turn=9, phase=Attack, attack=None, outcome=InProgress
101: seat=0, DeclareAttack, revision=101, turn=9, phase=Attack, attack=SelectingInitialLife, outcome=InProgress
102: seat=0, SelectLifeCards, revision=102, turn=9, phase=Attack, attack=AwaitingBlockDecision, outcome=InProgress
103: seat=1, PassBlock, revision=103, turn=9, phase=Attack, attack=TriggerCheck, outcome=InProgress
104: seat=1, ChooseCards, revision=104, turn=9, phase=Attack, attack=TriggerCheck, outcome=InProgress
105: seat=1, CancelOptionalChoice, revision=105, turn=9, phase=Attack, attack=None, outcome=InProgress
106: seat=0, AdvancePhase, revision=106, turn=9, phase=End, attack=None, outcome=InProgress
107: seat=0, AdvancePhase, revision=107, turn=10, phase=Draw, attack=None, outcome=InProgress
108: seat=1, DecideExtraDraw, revision=108, turn=10, phase=Move, attack=None, outcome=InProgress
109: seat=1, AdvancePhase, revision=109, turn=10, phase=Main, attack=None, outcome=InProgress
110: seat=1, AdvancePhase, revision=110, turn=10, phase=Attack, attack=None, outcome=InProgress
111: seat=1, DeclareAttack, revision=111, turn=10, phase=Attack, attack=SelectingInitialLife, outcome=InProgress
112: seat=1, SelectLifeCards, revision=112, turn=10, phase=Attack, attack=AwaitingBlockDecision, outcome=InProgress
113: seat=0, PassBlock, revision=113, turn=10, phase=Attack, attack=TriggerCheck, outcome=InProgress
114: seat=0, ChooseCards, revision=114, turn=10, phase=Attack, attack=TriggerCheck, outcome=InProgress
115: seat=0, ChooseOption, revision=115, turn=10, phase=Attack, attack=None, outcome=InProgress
116: seat=1, AdvancePhase, revision=116, turn=10, phase=End, attack=None, outcome=InProgress
117: seat=1, AdvancePhase, revision=117, turn=10, phase=End, attack=None, outcome=InProgress
118: seat=1, ResolveHandLimit, revision=118, turn=11, phase=Draw, attack=None, outcome=InProgress
119: seat=0, DecideExtraDraw, revision=119, turn=11, phase=Move, attack=None, outcome=InProgress
120: seat=0, AdvancePhase, revision=120, turn=11, phase=Main, attack=None, outcome=InProgress
121: seat=0, AdvancePhase, revision=121, turn=11, phase=Attack, attack=None, outcome=InProgress
122: seat=0, DeclareAttack, revision=122, turn=11, phase=Attack, attack=SelectingInitialLife, outcome=InProgress
123: seat=0, SelectLifeCards, revision=123, turn=11, phase=Attack, attack=AwaitingBlockDecision, outcome=InProgress
124: seat=1, PassBlock, revision=124, turn=11, phase=Attack, attack=TriggerCheck, outcome=InProgress
125: seat=1, ChooseCards, revision=125, turn=11, phase=Attack, attack=TriggerCheck, outcome=InProgress
126: seat=1, ChooseOption, revision=126, turn=11, phase=Attack, attack=None, outcome=PlayerZeroWon
Completed after 126 actions, 10 attacks, outcome=PlayerZeroWon, revision=126.

```
