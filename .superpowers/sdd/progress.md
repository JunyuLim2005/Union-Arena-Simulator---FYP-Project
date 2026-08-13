# SDD Progress

Plan: docs/superpowers/plans/2026-07-28-eva-crawler.md
Mode: in-place on main, explicitly approved by user
Git actions: none authorized
Scope override: do not overwrite project JSON during implementation verification
Task 1: complete (offline contract tests RED; task review approved)
Task 2: complete (implementation GREEN; task review approved)
Task 3: complete (official live validation to system Temp: 173 EVA cards)
Final review: approved; fresh verification 5/5 PASS; project JSON hashes unchanged

Plan: docs/superpowers/plans/2026-07-28-ua-card-art-deduplication.md
Mode: in-place on main, previously approved by user
Git actions: none authorized
Baseline:
- download_images.py D22DC4BE4941D9CA3152A1329B59B64271CBF075189068526D4421A166B86C0B
- ua_cards_cloud.json 14A4FF87592C50B7CF5716E24FE17B6CD432BEDC2EAD59E162D8E08BA7223F8F
- ua_cards_unity.json FDB23D19D863ACB2EB81DBFCA1FB85DC7C31B8B0BEF6CD6003714802F18D2CB2
Art dedup Task 1: complete (6/6 GREEN; task review approved)
Art dedup Task 2: complete (14/14 GREEN; task review approved)
Art dedup final review: approved; fresh verification 14/14 PASS; JSON hashes unchanged

Plan: docs/superpowers/plans/2026-08-02-ua-eva-network-implementation.md
Mode: isolated worktree at .worktrees/ua-eva-network-impl on codex/ua-eva-network-impl; merge to network after final review
Baseline: Unity 6000.3.9f1 batchmode import/compile exit 0; zero compiler-error matches; no automated test assembly existed before Task 1
Protected user state: network worktree handoff.md remains unmodified and unstaged
Task 1: complete (commits d83ffbb1..6a779b42, focused/full 1/1 GREEN, spaced-path runner GREEN, review clean)
Task 2: complete (commits fbb08879..97df8e36, 40/40 GREEN, whole-project compile clean, three review rounds clean)
Task 3: complete (commits 46197ecd..da4d62f8, deterministic setup/mulligan/AP/phases, 58/58 GREEN, review fix applied and approved)
Task 4: complete (commits d7b4588e..4c21690b, atomic/idempotent revisioned commands, 73/73 GREEN, review approved; minor decline-path processor test deferred)
Task 5: complete (commits fbb872ab..c8f2f354, play/energy/AP/movement/Raid, MatchCore 100/100 + production adapter 5/5 GREEN, review fixes applied and approved)
Task 6: complete (commits 2c80971d..5856e067, combat/triggers/victory and replay-safe sessions, MatchCore 130/130 + full EditMode 135/135 GREEN, review fixes applied and approved; nonblocking dispatch duplication deferred)
Task 7: complete (commits 028799be..45731412, authoritative opaque EffectSession choices and secured hidden-information boundaries, MatchCore 143/143 + full EditMode 148/148 GREEN, review fixes applied and approved)
Task 8: complete (commit 17fa88b2, complete printed rules for EVA Red 069C/071R/074U/075R/080SR★/084C/085R, focused 174/174 + fresh full EditMode 180/180 GREEN, review approved; minor production-definition behavior coverage and duplicated zone/Raid movement helpers deferred)
Task 9: complete (commits 47ca7001..fc04a2a1, complete printed rules for EVA Red 093C/094C/100U plus owner-only look/reorder and face-down attachments, focused 193/193 + fresh full EditMode 202/202 GREEN, review fixes applied and approved)
Task 10: complete (commits 7505a4f6..f5df7a5b, complete printed rules for EVA Red 102R/105SR/070U/079UR and exact 14-card registry coverage, focused 216/216 + fresh full EditMode 230/230 GREEN, review fixes applied and approved)
Task 11: complete (commits ea0451a4..d9864751, viewer-filtered snapshots, stable hidden-zone backs, scoped reveal revocation and independent privacy scanning, focused 247/247 + fresh full EditMode 261/261 GREEN, review fixes applied and approved)
Task 12: complete (commits 281fb072..1fbdf34a, snapshot-only authoritative presentation, command-only input/host flow, exact slot routing, EffectSession UI, MatchId-scoped reconciliation and legacy mutation guards; fresh PlayMode focused/full 18/18 + EditMode focused 250/250 and full 264/264 GREEN; review fixes applied and approved 0 Critical/0 Important/0 Minor)
Task 13: complete (commits 58ca4534..395d506f, exact Unity 6 NGO/Transport packages, explicit bounded wire DTOs for all 21 commands, sender-authenticated seat mapping, per-viewer snapshot/event transport and deep LAN service seam; fresh PlayMode focused/full 64/64 + EditMode focused 250/250 and full 264/264 GREEN; review fixes applied and approved 0 Critical/0 Important/0 Minor)
Task 14: complete (commits 0f3753fb..606318f5, Host-authoritative EVA Red deck-hash/Ready room handshake, NGO scene transition, Chinese LAN Bootstrap UI, idempotent scene builder and exact three-scene Build Settings; fresh builder double-run exit 0, PlayMode focused/full 177/177 + EditMode focused 250/250 and full 265/265 GREEN; strict flat RFC 8259 codec and exact per-kind shapes; review fixes applied and approved 0 Critical/0 Important/0 Minor)
Task 15: complete (commits b897f54f..99bdceba, 128-bit single-use Client reconnect grants, disconnect-activated 30-second grace, fixed seat rebind, full-match pause, strict typed reconnect wire, current viewer recovery Snapshot and same-revision Presenter reconciliation, real NGO Client restart/auto-request lifecycle, typed Host End/no migration, late-binding hydration and production Battle Zone authority wiring; fresh PlayMode focused/full 216/216 + EditMode focused 250/250 and full 265/265 GREEN; review fixes applied and approved 0 Critical/0 Important/0 Minor)
