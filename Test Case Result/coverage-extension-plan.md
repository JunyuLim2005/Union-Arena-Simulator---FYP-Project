# Existing report-case automation extension

Scope: add executable checks for seven already defined report cases. Keep production card/rule behaviour unchanged. Execute the existing three card fixtures together with the new report-coverage fixture. Save a fresh raw Unity XML and log; export per-card evidence using the same output directory, while retaining previous raw runs.

| Report case | Required checks |
|---|---|
| UA_EFFECT_070_03 | Deck size 0, 1, 2; optional placement into Sideline (Japanese 場外); remaining order and conservation; owner-only choices and private snapshots |
| UA_EFFECT_070_04 | Actual Draw Trigger draws exactly one; does not execute When Played inspection |
| UA_EFFECT_102_02 | Deck size 0 or 1; retain/discard choices; exact zones and conservation |
| UA_EFFECT_093_03 | Deck size 0 through 4; choose none/one eligible card; complete remaining order and conservation |
| UA_EFFECT_105_02 | Wrong Raid base, insufficient AP/Energy, invalid movement replacement; rejected commands preserve authoritative state |
| UA_EFFECT_105_06 | Hand branch, Raid stay/move branches, insufficient Energy/wrong-base rejection; no normal AP payment |
| UA_EFFECT_079_07 | Hand branch, Raid stay/move branches, insufficient Energy/wrong-base rejection; no normal AP payment |

Run parameterised variations separately. Keep failures visible. A passing dedicated case is evidence for its listed assertions; it does not upgrade unrelated partial mappings or certify UI/LAN behaviour.
