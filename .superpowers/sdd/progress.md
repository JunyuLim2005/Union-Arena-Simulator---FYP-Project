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

Plan: docs/superpowers/plans/2026-08-20-remote-card-art-delivery-implementation.md
Mode: isolated worktree at .worktrees/ua-eva-network-impl on codex/remote-card-art; subagent-driven development
Baseline: Unity 6000.3.9f1 at D:\Unity\6000.3.9f1\Editor\Unity.exe; MatchCore EditMode 251/251 GREEN
Protected user state: UA Battle Zone.unity modification and untracked PerformanceTest/_Recovery files remain unstaged
Plan resolution: Task 8 adds a new Card Content Bootstrap scene at build index 0; existing network scenes shift to indexes 1-3 and verifier/tests must be updated.
Task 1: complete (commits dcf87f6d..ed459092, Addressables 2.7.6 resolved, CardContent EditMode smoke 1/1 GREEN, review approved; Minor public marker API deferred to final review)
Task 2: complete (commits 28daeda8..b9b83e65, deterministic remote groups/source archives, final EditMode 43/43 GREEN, security review approved; no open Critical/Important)
Pause: user requested a handoff summary in online_photo.md before Task 3. Do not dispatch Task 3 until the user explicitly resumes.
Resume: user explicitly said "jixu"; Task 3 dispatch is authorized.
Task 3: complete (commits cfcd9cf8..b3c18756, strict RFC8259 manifest + immutable tagged URLs + atomic active store, final EditMode 120/120 GREEN, review approved; Minor explicit ASCII ContentVersion schema deferred)
Task 4: complete (commits 3b926ab0..82310ca0, staged UnityWebRequest/Unity Cache backend, strict size/SHA/Hash128 validation, transactional catalog ownership and cancellation cleanup, final EditMode 131/131 + PlayMode 8/8 GREEN, third review approved 0 Critical/0 Important/0 Minor)
Task 5: complete (commits 1c6fa946..bfd4a2ce, resilient catalog bootstrap/fallback with verified content-addressed artifacts; fourth review 0 Critical/0 Important, all current coverage minors closed; real native Addressables file-catalog fixture remains a Task 10 gate; final EditMode 186/186 + PlayMode 9/9 GREEN)
Task 6: complete (commits 6cc4d1bc..196effdd, reference-counted Sprite leases and generation-safe UI binding; failure/cancellation retry race fixed; final EditMode 192/192 + PlayMode 12/12 GREEN; review approved 0 Critical/0 Important/0 Minor)
Task 7: complete (commits b994d5c2..96c459e7, all synchronous Resources/GetCardSprite callers migrated to CardArtBinder; native Addressables lazy initialization preserved; Binder disable/enable recovery fixed; final CardContent EditMode 200/200 + PlayMode 21/21 + MatchCore 251/251 GREEN; Networking 242/243 with sole failure proven from protected uncommitted scene text; review approved 0 Critical/0 Important/0 Minor)
Task 8: complete (commits ec57a4e7..8bda60d0, deterministic Card Content Bootstrap scene at build index 0, network scenes shifted to 1-3, Chinese download UI and dedicated bundle progress, shared immutable scene-order contract, Editor/Player exit paths; final CardContent EditMode 203/203 + PlayMode 32/32 GREEN; review approved 0 Critical/0 Important/0 Minor)
Task 9: complete (commits daf1f442..50b28125, strict dual-platform manifest/catalog builder and transactional draft GitHub Release publisher; remote catalog/dependency completeness/platform naming/schema parity/retry cleanup fixes; final CardContent EditMode 222 + PlayMode 32 + PowerShell fake-publish tests GREEN; review approved 0 Critical/0 Important/0 Minor)

Plan: docs/superpowers/plans/2026-08-25-ua-battle-zone-tile-parity-implementation.md
Mode: existing isolated worktree at .worktrees/ua-eva-network-impl on codex/remote-card-art; subagent-driven development
Baseline: linked worktree verified. Existing full EditMode suite has the documented responsive-layout failure in BattleButtonAndLayoutBuilderRunsTwiceWithoutDuplicates; all 111 pre-existing Addressable/font modifications are protected and unstaged.
Task 1: complete (commits ef3eae4e..498ffb1e, targeted Tile contract 1/1 GREEN, focused BuildVerifier 1/1 GREEN, task review clean; full EditMode 528/530 with documented responsive-layout failure plus order-dependent verifier failure)
Final review: approved and ready to merge; 0 Critical / 0 Important / 1 nonblocking Minor (duplicate legacy/authoritative zone-control reads). Focused BattleZoneTiles, BuildVerifier, and CardBootstrap XML results are each 1/1 PASS. Full EditMode remains 528/530: one pre-existing responsive-layout failure and one migrating order-dependent scene/build-settings state-pollution failure, with both affected task-adjacent tests passing when rerun focused.

Plan: docs/superpowers/plans/2026-08-26-portable-card-content-storage-implementation.md
Mode: existing isolated worktree at .worktrees/ua-eva-network-impl on codex/remote-card-art; subagent-driven development
Baseline: HEAD 8709b27b; documented full EditMode baseline 528/530 with one pre-existing responsive-layout failure and one order-dependent state-pollution failure; protected dirty state retained
Task 1: complete (commit e62111c3, Windows Player/Editor/Android path resolver, focused EditMode 3/3 GREEN, task review approved 0 Critical/0 Important/0 Minor)
Task 2: complete (commits 10e35877..ac26df7f, Windows portable Cards cache/runtime composition/actual-volume probe, focused EditMode 6/6 + real Cache PlayMode 1/1 GREEN, full PlayMode 33 passed/0 failed/2 ignored, full EditMode 250/251 with sole protected dirty Battle Scene byte-idempotency failure; review fixes applied and approved 0 Critical/0 Important/0 open Minor)
Task 3: complete (commits 3c61b055..82592474, relocated Card Content Bootstrap scene tracked byte-for-byte at Assets/Scenes/UA and all Assets/ProjectSettings references updated; scene/meta SHA-256 unchanged, path EditMode 2/2 + BuildVerifier 1/1 + focused PlayMode 1/1 GREEN; review fix applied and approved, immutable Unity asset trailing-whitespace exception documented)
Task 4: complete (no code commit; fresh CardContent EditMode 251/251, PlayMode 33 passed/0 failed/2 ignored, Network Verifier 18/18, real Cache 1/1, Windows Player build exit 0 with no source PNG/cards bundles; Player created EXE-sibling Cards/cache/catalogs/staging but no live remote bundle completed in 60s; exact temp build root moved recoverably to Recycle Bin so EXE/Cards left together; Network Builder 3/4 with sole documented responsive-layout failure; task spec review 0 findings, standards 0 Critical/0 Important/2 Minor)
Final review: ready to merge from code/spec perspective, 0 Critical / 0 Important / 2 nonblocking Minor (rename TestCatalogArtifacts; replace bool portable with a named policy). Branch finishing gate is not reported fully green because UANetworkSceneBuilderTests remains 3/4 on the pre-existing responsive-layout Y-position expectation. Live remote bundle completion and Android device uninstall/offline reuse remain explicit validation limitations.

Plan: docs/superpowers/plans/2026-08-26-card-content-catalog-lifetime-implementation.md
Mode: existing isolated worktree at .worktrees/ua-eva-network-impl on codex/remote-card-art; subagent-driven development
Baseline: HEAD 132a6010; D:\FYP\Cards has active cards-v2026.08.24.1 with 110 Windows bundles; Player.log proves images/... InvalidKeyException after Bootstrap scene transition
Protected state: exactly four existing scenes and EditorBuildSettings are guarded by .superpowers/sdd/catalog-lifetime-scene-baseline.json; no UI component or scene file may be modified
Task 1: complete (commit 5f4180c2, persistent non-UI runtime owner, focused PlayMode 2/2 GREEN, review approved 0 Critical/0 Important/0 Minor)
Task 2: complete (commit 33374435, Bootstrapper borrows persistent owner while test-owned backend still disposes once, Owner PlayMode 3/3 + Coordinator/Bootstrapper EditMode 37/37 GREEN, review approved 0 Critical/0 Important/0 Minor)
Task 3: complete/partial (commit 35894b5b; exact public catalog key regression, CardContent EditMode 251/251 + PlayMode 38/38 + Windows Player build GREEN; Client Battle visibly loads card art with 0 InvalidKeyException / missing images key / failed-art errors; complete dual-Player visual gate remains PARTIAL because sharing one copied Unity cache caused a cache-move race, while the independent-cache retry did not reach Battle before automation ended; no UI or Scene files changed)
Final review: Ready to merge; 0 Critical / 0 Important / 1 nonblocking Minor (Owner PlayMode tests could guarantee failure-path cleanup with try/finally or UnityTearDown). The proposed combined locator-lifetime test was recalibrated to a nonblocking enhancement because the plan deliberately separates fake-backend lifetime, public-catalog key, and real Player Bootstrap-to-Battle evidence.

Plan: docs/superpowers/plans/2026-08-26-zone-component-top-card-and-windows-resolution-implementation.md
Mode: existing isolated worktree at .worktrees/ua-eva-network-impl on codex/remote-card-art; subagent-driven development
Baseline: HEAD 5b765722; only protected dirty file is Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset; running Player is D:\FYP\FYP.exe; D:\FYP\Cards must remain untouched
Task 1: complete (commits 5b765722..2731931b, focused top-preview/regression tests 3/3 GREEN; full Presenter 42/44 with two pre-existing missing Addressables-key failures; re-review approved 0 Critical/0 Important/0 Minor)
Task 2: complete (commit fd9d16c3, focused exact-wiring test 1/1 GREEN; verifier 18/19 with sole pre-existing disabled-scene invariant failure; Scene diff exactly six reference lines; review approved 0 Critical/0 Important/0 Minor)
Task 3: complete (commit 8312b2fd, focused Windows policy 2/2 GREEN; full EditMode 539/541 and Presenter 42/44 with four documented pre-existing failures; review approved 0 Critical/0 Important, two nonblocking test-coverage Minors)
Task 4: automated/build/deploy scope complete at fc114801 (preview reuse 1/1 GREEN; isolated 001C reconnect 1/1 GREEN; Presenter 44/46 with two known 084C failures; Networking 245/248 with the same 084C failures plus existing build-scene-order mismatch; Windows verifier Succeeded 0 errors/0 warnings/363 files; final HEAD safely deployed to D:\FYP; Cards preserved at 230 files/3,508,435,605 bytes and unchanged active-version SHA; final review found 0 Critical/0 code-level Important). Product acceptance remains pending: DXGI exclusive-fullscreen fallback and real two-player Graveyard/Remove visual/click/screenshots.
Final review: code conditionally ready; 0 Critical/0 code-level Important; one deferred future-prefab CanvasGroup Minor. Do not claim full green or complete product acceptance until the documented automated/environment/manual gates are closed or explicitly accepted.

Plan: docs/superpowers/plans/2026-08-31-ua-attack-end-queue-and-hidden-card-backs.md
Mode: existing isolated worktree at .worktrees/ua-eva-network-impl on codex/ua-attack-end-queue; subagent-driven development
Baseline: HEAD 01834270; MatchCore EditMode 286/286 GREEN; Networking PlayMode 283/285 with only the two existing EVA-1-084C missing-Addressables-key Presenter failures
Protected scope: preserve all unrelated phase, block, Impact, Trigger, scene-layout, remote-card-art, and card-data behavior
Task 1: complete (commit d28ff4be, focused/full MatchCore 289/289 GREEN, review approved 0 Critical/0 Important/0 Minor)
Task 2: complete (commits b9669c24..35eb8c9d, fresh MatchCore 316/316 GREEN, spec review pass 0 findings, quality pass 0 Critical/0 Important/1 nonblocking Minor: invariant validator does not pre-reject an Attack End activation session whose source/owner differs from queue.CurrentSource; runtime resolution safely rejects it)
Task 3: complete (commits da6ac762..462e79cc, MatchCore 317/317 GREEN; Networking 287/290 with two known EVA-1-084C Addressables failures plus one Task 2 stale LAN expectation; review fix applied for empty-but-paused nested queue recovery, real processed-source non-replay, hidden-Life DTO rejection, and shared current-owner query; re-review approved 0 Critical/0 Important/0 Minor)
Task 2 LAN acceptance follow-up: complete (commits bb743616..06b435a9, helper now distinguishes completed AttackStep.None from pending TriggerCheck/AttackEnd; fresh Networking 288/290 with only the two known EVA-1-084C Addressables failures; independent review approved 0 Critical/0 Important/0 Minor)
Task 4: complete (commit 0178ec0f, exact English Attack End Yes/No, owner-only source ordering, recovery/disable lifecycle, and player-visible Attack Phase status; fresh Networking 290/292 with only two known EVA-1-084C Addressables failures; review approved 0 Critical/0 Important/0 Minor)
Task 5: complete (commit 0c57b42b, unresolved/failed authoritative card art uses exact serialized sleeve with no Unknown-card fallback while public face art still replaces the placeholder; fresh Networking 293/295 with only two known EVA-1-084C Addressables failures; review approved 0 Critical/0 Important/1 nonblocking test-strength Minor: public-face test manually binds the loader address instead of proving the modal's definition address end-to-end)
Task 6: complete (commits a2a37cbc..294d26ea, root phase.md documents the complete Chinese match flow and matches implemented End/sidelined timing; focused documentation 3/3 + full UAData 17/17 GREEN; fourth review approved 0 Critical/0 Important/1 nonblocking terminology Minor: 换手 can mean Mulligan or turn handoff)
Task 7: complete (verification-only at 294d26ea, committed diff check clean; MatchCore 317/317 GREEN; Networking 293/295 with the exact two pre-branch EVA-1-084C failures proven by timestamped logs/report; UAData 17/17 GREEN; scene builder double validation exit 0; review approved 0 Critical/0 Important/0 Minor; generated scene/TestResults/__pycache__ artifacts remain unstaged)
Final review: ready to merge at 0b6f237d after Important fix; invalid current-owner frozen sources are removed before source selection (TDD RED, GREEN 1/1, affected EditMode 116/116 + snapshot/reconnect PlayMode 78/78, full MatchCore 318/318); rereview 0 Critical/0 Important/3 deferred Minors. Fresh completion verification: MatchCore 318/318, Networking 293/295 with only the two proven pre-branch EVA-1-084C failures, UAData 17/17, scene builder double validation exit 0, committed diff check clean.

Plan: docs/superpowers/plans/2026-09-06-raid-effect-display.md
Mode: in-place on raid-effect-display, explicitly selected subagent-driven development
Baseline: HEAD 80c7615c from card-effect-visualization 320cb094; clean working tree
Global constraints: no DTO/MatchState/rule additions, preserve blocker direct-click flow, no scene/prefab changes, viewer-specific under-card privacy
Task 1: complete (commits baaed973..fd377d56, focused geometry/reuse GREEN, Networking PlayMode 307/307 GREEN, re-review clean)
Task 2: complete (commit 7101b8bc, focused menu commands GREEN, Networking PlayMode 309/309 GREEN, review clean)
Task 3: complete (commit cad05546, focused viewer/hidden/privacy GREEN, Networking PlayMode 311/311 GREEN, review clean)
Task 4: complete (commit 86a119fb, lifecycle RED/GREEN, Networking PlayMode 312/312 + MatchCore EditMode 338/338 GREEN, review clean)
Final review: approved after commit 2fb6a018; blocked-click reopening and Chinese label fit fixed; fresh verification PlayMode 313/313 and MatchCore EditMode 338/338; internal report removed from branch at d8c8b659
Task 3: complete (commit cad05546, viewer/hidden/privacy focused GREEN, Networking PlayMode 311/311 GREEN, review clean)

Plan: docs/superpowers/plans/2026-09-16-ui-link-deck-selection-and-english-ui.md
Mode: in-place on ui-link-branch, explicitly selected subagent-driven development
Baseline: HEAD 39872383; branch merge-base with main 4052de7b
Protected state: preserve and never stage existing .plastic files, UA card catalog JSON files, NotoSansJP font asset, Recovery scenes, .superpowers scratch except this ledger, tmp, and unrelated docs/audits
Task 1: complete (commit 4f1e19c5 on concurrent user commit 8760923a; implementer MatchCore EditMode 394/394 GREEN; task review approved 0 Critical/0 Important/0 Minor; controller rerun blocked before tests by Unity Licensing Client timeout and produced no result XML)
Task 2: complete (commits 6381cf71..b2b86d70; offline strict JP snapshot plus real UA/EX rarity-suffix normalization; full EditMode 708/711 with only three unrelated existing catalog/dirty-scene/layout failures; review fix applied and approved 0 Critical/0 Important/0 Minor)
Task 3: complete (commits 5cca0e35..46e3f328; shared path-safe UA deck store, validation-before-save, sentinel overwrite preservation; Networking PlayMode 358/358 GREEN; review fixes applied and approved 0 Critical/0 Important/0 Minor)
Task 4: complete (commit b2becae4; strict 50-card Host/Client deck protocol, Host-authoritative remote validation seam, deferred two-deck match initialization, pre-start disconnect reset; Networking PlayMode 381/381 GREEN; task review approved 0 Critical/0 Important/0 Minor)
Task 5: complete (commits 62fcc5e2..de481d5a; validated deck dropdown, real snapshot/database validation for local and remote decks, disconnected-only replacement, input locking, B-style Network lobby, path-safe errors, owner-level teardown/selection coverage; Networking PlayMode 387/387 GREEN; full EditMode 709/711 with only two protected unrelated dirty-state failures; re-review approved 0 Critical/0 Important/0 Minor; Main menu target deferred to Task 6 by plan)
Task 6: complete (commit 0b652f7; main comparison Bootstrap scene preserved byte-identically, new UI Link copy at build index 0, B-style Main menu, exact five runtime scenes, Card Content/Main/Network/Deck navigation and Back controls; Networking PlayMode 387/387 GREEN; full EditMode 713/715 with only two protected unrelated dirty-state failures; waited standalone BuildTwiceAndValidate exit 0 with two builds; review approved 0 Critical/0 Important; two nonblocking Minors deferred: Paths[0] semantic constant and dead legacy Bootstrap builder helpers)
Task 7: complete (commits 0b652f7..6d12edd0; English runtime/Selection UI with only exact Big image Effect bodies retaining Japanese, dynamic aliases/status/legacy option and phase copy, separate saved-deck empty-state identity, focused TDD RED/GREEN; Networking PlayMode 399/399, full EditMode 754/756 with only the two protected unrelated failures; third re-review approved 0 Critical/0 Important/0 Minor)
Task 8: automated acceptance complete at 965a9bc1 (current HEAD product code f89c724f plus internal-report cleanup; fresh MatchCore EditMode 451/451, Networking PlayMode 402/402, Battle-focused Editor 9/9; complete EditMode 772/773 with the sole unchanged ProductionEva094And100EventsInvokeTheirTypedHandlers NullReferenceException; waited BuildTwiceAndValidate Unity exit 0; Battle diff against local main text-only and forbidden-copy scan clean; final-fix independent review 0 Critical/0 Important/0 Minor). The two-instance flow and 1920x1080/1280x720 interaction matrix remain BLOCKED because no observable interactive Unity Game view is available.

Plan: docs/superpowers/plans/2026-09-23-battle-local-main-ui-english-copy.md
Mode: in-place on ui-link-branch, explicitly selected subagent-driven development
Baseline: HEAD 40c5b5cc; local main 4052de7b; focused baseline intentionally deferred because the existing Battle builder tests rewrite the scene under test
Plan resolution: user approved combining Tasks 1 and 2 so the parity guard, ten local-main layout restorations, English copy, and non-mutating Battle builder reach GREEN in one reviewed task
Protected state: preserve commit ec5b350b and all unrelated user changes; never fetch or reference origin/main
Combined Tasks 1-2: complete (commit e0610d3f, Battle 9/9 + MatchCore 441/441 GREEN; full Editor 68/69 with sole pre-existing EVA integration failure; task review approved 0 Critical/0 Important/0 Minor)
Task 3: automated verification complete at 965a9bc1 (fresh Battle-focused Editor 9/9, MatchCore EditMode 451/451, Networking PlayMode 402/402; complete EditMode 772/773 with sole known EVA catalog integration failure; waited builder Unity exit 0; Battle diff text-only and forbidden-copy scan clean; fix-range rereview 0 Critical/0 Important/0 Minor); 1920x1080 and 1280x720 manual acceptance remain BLOCKED because no observable interactive Unity Game view was available
Final: Ruling: interactive clipping and exact visual behavior at 1920x1080 and 1280x720 cannot be judged without an observable Game view, so automated parity is accepted only as code evidence and manual acceptance remains open — cost if wrong: clipped or unreachable controls may remain at a target resolution.
Final: Ruling: future option strings not covered by a dedicated mapping use the safe English `Option N` fallback — this prevents internal/Japanese leakage and future rule work should add descriptive mappings — cost if wrong: a future choice may be less descriptive until mapped.
Final: Ruling: localized operating-system exception details from rare deck-storage failures remain unchanged; authored validation and UI copy are English and the fix does not invent translations for external exception text — cost if wrong: an I/O failure on a localized OS may append non-English diagnostic text.
Final review: approved at 965a9bc1 with 0 Critical / 0 Important / 1 deferred Minor; cleanup-only commit removes the accidentally tracked stale internal fix report and does not change production behavior.
Final: minor (deferred): Deck-save validation can expose internal `DeckValidationError` names such as `NotFiftyCards`; map them to player-readable sentence-case explanations in a future copy-polish pass.
Final: Ruling: protected `.plastic`, scratch, PDF, Recovery, catalog/audit, and test-result artifacts remain outside this feature review and untouched — cost if wrong: unrelated artifacts may still make the branch-level diff noisy.
Final: Ruling: cleanup commit 965a9bc1 removes only an internal report and is accepted without product retesting beyond diff inspection — cost if wrong: only internal review traceability, not runtime behavior, would be affected.
Final: Ruling: the existing EVA-094/100 integration NullReferenceException remains outside this UI feature because it reproduces as the same sole full-EditMode failure while all affected suites are green — cost if wrong: a real integration regression could be misclassified as pre-existing.
Final: Ruling: the existing EVA-only deck eligibility and broader card-rule coverage are unchanged because this plan reuses the existing validator — cost if wrong: non-EVA deck support would require a separate product expansion.
Final: Ruling: the delivered official restriction policy is a versioned current snapshot, not a future-date/expiration/live-site engine — cost if wrong: policy data must be updated when official entries change.
Final: Ruling: official card names, card artwork, parser tokens, and console-only diagnostics are not translated UI surfaces — cost if wrong: any future path that surfaces one directly could violate the English-only UI requirement.
Final: Ruling: ordinal trait aliases and menu/lobby arrangement differences stand because filter behavior and requested navigation are preserved — cost if wrong: wording or arrangement may differ from a nonbinding design illustration.
Final: Ruling: pre-existing Deck Builder save-selection ordering, silent load/delete diagnostics, and unfinished-deck preservation are left for a separate workflow review — cost if wrong: those older workflows may still feel unclear or preserve state differently than a player expects.
Final: Ruling: hypothetical unsupported future selection rules and hostile-host copy injection are not current reachable failures; safe fallbacks remain the present boundary — cost if wrong: a future extension could need additional sanitization or dedicated English mappings.

Plan: docs/superpowers/plans/2026-09-25-actionable-outline-style.md
Mode: in-place on sideline-effect, explicitly selected subagent-driven development
Protected state: preserve and never stage Assets/Scenes/UA/UA Network Bootstrap.unity and Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset
Task 1: complete (commit dc839eda..8161064c, TDD RED 406/414 with expected actionable-outline failures, GREEN Networking PlayMode 414/414, task review approved 0 Critical/0 Important/0 Minor)
Task 2: complete (verification-only at 8161064c, fresh Networking PlayMode 414/414, committed diff check clean, task review approved 0 Critical/0 Important/0 Minor)

Plan: docs/superpowers/plans/2026-09-29-solid-actionable-card-border.md
Mode: in-place on panel-update, explicitly selected subagent-driven development
Protected state: preserve and never stage .plastic files, TestResults-PlayMode.xml, and unrelated generated or user files
Task 1: complete (commit bdb8e188, TDD RED confirmed actionable-border failures, GREEN Networking PlayMode 423/423, task review static spec and quality approved with verification gap subsequently closed by fresh user run)
Task 2: complete (verification-only at bdb8e188, fresh Networking PlayMode 423/423, linker files restored, committed diff check clean, task review approved)
Final review: ready to merge at bdb8e188; 0 Critical / 0 Important / 1 deferred Minor (outdated UABattlePresenter Graphic Outline comment); fresh Networking PlayMode 423/423.

Plan: docs/superpowers/plans/2026-10-15-battle-audio.md
Mode: in-place on animation-branch, explicitly requested by user; subagent-driven development
Baseline: HEAD d6b044ad; preserve all pre-existing unrelated dirty files and untracked docs/research note
Protected scope: stage and commit only battle-audio files named by each task
Task 1: complete (commit 88cdde14..a2333381, asset/import test passed; review clean; full EditMode 900/902 with two unchanged pre-existing UI failures)
Task 2: complete (commit a2333381..b36a0874, Networking PlayMode 686/686; review clean; full EditMode 900/902 with the same two pre-existing UI failures)
Task 3: complete (commits 696f6d05, d34c7a22, 157615c5; focused 8/8 + Networking PlayMode 692/692; scene builder idempotent; review fix applied and approved 0 Critical/0 Important/0 Minor)
Task 4: complete for automated verification (no commit; Networking PlayMode 692/692; EditMode 901/903 with exactly two pre-existing UI failures; build verifier UA_NETWORK_BUILD_VERIFY_OK; asset/scene audit clean; review approved; audible editor smoke remains manual)
Final review: code ready, 0 Critical / 0 Important / 1 nonblocking Minor (no direct repeated enable-cycle source-reuse or null-clip regression assertions); manual audible acceptance remains outstanding

Plan: docs/superpowers/plans/2026-10-17-collapsible-battle-panels.md
Mode: in-place on animation-branch, explicitly selected subagent-driven development
Baseline: HEAD 3cf4a5be; Networking PlayMode 692/692 GREEN
Protected state: preserve and never stage unrelated Addressables, card data, scene, cache, test-result, research, and existing .superpowers files
Task 1: complete (commits 3cf4a5be..9cd06785, TDD RED missing component plus review RED 3 targeted failures, focused 10/10 and Networking PlayMode 702/702 GREEN, review approved 0 Critical/0 Important/0 Minor)
Task 2: complete (commit e2041b54, first executable run exposed 2 new lifecycle failures, focused 4/4 and Networking PlayMode 706/706 GREEN, review approved 0 Critical/0 Important/1 Minor: selection isolation test does not compare token order/callback identity)
Task 3: complete (commits e2041b54..17c4c4ab, stable operation IDs and card/option/inline collapse state retention; Recovery lifecycle/double-presentation review fix applied; focused 51/51 and Networking PlayMode 721/721 GREEN; re-review approved 0 Critical/0 Important/0 Minor)
Task 4: complete (commits 17c4c4ab..07830a2d, collapsible Yes/No, Mulligan, block, extra-draw, AttackEnd, and phase confirmations; Mulligan new-operation listener isolation review fix applied; focused 11/11 and Networking PlayMode 732/732 GREEN; re-review approved 0 Critical/0 Important/0 Minor)
Task 5: complete (commits 07830a2d..8e987a94, collapsed read-only field/zone inspection with authoritative command gates preserved and lifecycle-safe input restoration; focused matrix 15/15 and Networking PlayMode 747/747 GREEN; re-review approved 0 Critical/0 Important/1 deferred Minor: hide no-op View Details when both inspector and detail presenter are unavailable)
Task 6: complete (commits 3c234cd8..d21c53e6, idempotent Battle Scene wiring and strict build verification; Inspector rebuild orphan-control and wrong-backdrop review fixes applied; final Builder third-run SHA256 E262F20EA52E993438EBE42BD2E8BFB69FD35551D2395027A43F3A7A6142AA60 unchanged with no scene diff; EditMode 918/918, Networking PlayMode 749/749, NetworkVerifier UA_NETWORK_BUILD_VERIFY_OK, Windows64 build exit 0; re-review approved 0 Critical/0 Important/0 Minor)
Final review fixes: complete (commit 3700688c, normal-operation Inspector cleanup, no-snapshot Mulligan restoration, phase-confirmation lifecycle cleanup, runtime Yes/No and Mulligan 0.2-second fade paths, selection identity coverage, and empty-details action suppression; focused 13/13, EditMode 918/918, Networking PlayMode 760/760, NetworkVerifier UA_NETWORK_BUILD_VERIFY_OK, Windows64 build exit 0; final re-review ready to merge with 0 Critical/0 Important/1 deferred Minor: nested Canvas phase-dialog filtering)
Manual acceptance: blocked before Battle UI. Fresh workspace Player downloaded 3.56 GiB first-install content but repeated validation failed with `First install must complete card download. Please retry.` Player.log reports `<undefined>/cards-data_assets_all_3ee27967c38553b6df6a438a91a3afa0.bundle` and `RemoteProviderException`; 1920x1080, 1600x900, resize, two-player interaction, and visual timing acceptance remain pending. No Win+Shift+S was used; D3D12 screenshot-triggered FYP.exe exit reminder remains active.

Plan: docs/superpowers/plans/2026-10-18-incremental-card-content-delivery.md
Mode: in-place on animation-branch, explicitly requested by user; subagent-driven development
Baseline: HEAD 31e0bdce; preserve all pre-existing unrelated Addressables, card data, scene, cache, test-result, and .superpowers changes
Task 1: complete (commit 02fb7054, UAPR split by work, EditMode 299/299 GREEN)
Task 2: complete (commit f034fe78, manifest v2 immutable bundle lineage, EditMode 306/306 GREEN)
Task 3: complete (commit ca2050c9, incremental Addressables build and fixed catalog lineage, EditMode 311/311 GREEN)
Task 4: complete (commit 47e9408c, automatic predecessor acquisition and schema-2 receipts, UAData 110/110 GREEN)
Task 5: complete (commit 5a2f070b, reduced lineage payload validation/publication, PowerShell fake-gh and Windows PowerShell 5.1 suites GREEN)
Task 6: complete (commit 9d8e5434, resumable `.part` bundle downloads with HTTP Range and cache-safe deletion; EditMode 336/336; PlayMode backend 14/14 with only two allowed pre-existing CardDownloadView failures in the full suite; review approved 0 Critical/0 Important/0 Minor)
Task 7: complete (commits 42b49fe1..f2f53e4c, operator docs and committed self-contained fake option-4 migration/update verification; Python 111/111, fake PowerShell publisher GREEN, EditMode 336/336, PlayMode backend 14/14 with only two unchanged CardDownloadView failures; re-review approved 0 Critical/0 Important/0 Minor)
Final review fixes: complete (commit 50f12df5, first-HTTP-200 interruption now resumes from retained prefix; schema2 catalogs selected only from the current build FileRegistry; public-verification docs corrected; EditMode 350/350; PlayMode backend 15/15 with only two unchanged CardDownloadView failures; final re-review Ready to merge with 0 Critical/0 Important/0 Minor)
Final verification: controller rerun on 50f12df5; Python UAData 111/111 GREEN after creating ignored Unity Temp directory; fake PowerShell publisher GREEN; EditMode 350/350 GREEN; PlayMode backend 15/15 GREEN and full suite 45 passed/2 unchanged CardDownloadView failures/3 opt-in skips; committed range diff-check clean; final task-owned paths and index clean. Real crawl/build/publication intentionally not run.

Plan: docs/superpowers/plans/2026-10-24-selectable-phase-menu.md
Mode: in-place on codex/public-network, explicitly selected subagent-driven development
Baseline: ca3ee6fb; preserve all pre-existing unrelated Plastic, VS Code, scene, font, solution, and test-result changes
Task 1: complete (commit ca3ee6fb..15330506, MatchCore 564/564 GREEN, review clean)
Task 2: complete (commit 15330506..165fbd4a, Networking PlayMode 898/898 GREEN, review clean)
Task 3: complete (commit 165fbd4a..a45a93af, Networking PlayMode 907/907 GREEN, BuildTwiceAndValidate exit 0, Battle scene SHA256 preserved, review approved; Minor pending-attack-end UI branch coverage deferred to final review)
Task 4: complete with documented workspace limitations (commits a45a93af..cbb52cfe, strict command coverage fixed and reviewed; selectable-menu recovery/new-match/disable lifecycle fixed against production hierarchy and Unity fake-null teardown; focused 16/16 + Networking 917/917 GREEN; full EditMode 1032/1034 with only two protected Battle-scene geometry comparison failures; real builder exit 0; Battle scene SHA256 preserved; seven live dual-player acceptance checks unexecuted)
Final review: approved at cbb52cfe, 0 Critical/0 Important/0 Minor; Ready to merge from code-review perspective. Do not claim fully green release acceptance until protected-scene EditMode discrepancies and live dual-player UI checks are resolved or explicitly accepted.

Plan: docs/superpowers/plans/2026-10-25-creating-room-feedback-and-english-ui.md
Mode: in-place on codex/public-network, explicitly requested by user; subagent-driven development
Baseline: CardContent EditMode 350/350, MatchCore EditMode 564/564, Networking PlayMode 917/917, Assembly-CSharp-Editor 121/121 GREEN; CardContent PlayMode has two explicitly accepted pre-existing UA Network Bootstrap vs UA Main Menu navigation failures
Protected state: preserve unrelated link.xml deletions, UA Main Menu scene, font, Unity serialization drift, test-result files, and user files
Task 1: complete (commits 0413f359..5794ba2b, English runtime download copy; TDD RED confirmed 8 copy failures plus 2 baselines; final PlayMode 48 passed/2 accepted baseline failures/3 skipped; fresh CardContent EditMode XML 350/350 with normal shutdown and no Unity lock; review approved 0 Critical/0 Important/0 Minor)
Task 2: complete (commit a046447d, Online Lobby static/runtime English copy; PlayMode RED 876/917 with 41 intended copy failures then GREEN 917/917; Editor RED 115/121 then GREEN 119/121 with only two identical pre-existing Battle/Main Menu geometry failures; review approved 0 Critical/0 Important/1 deferred Minor: reconnection display mappings lack exact UI-copy assertions)
Task 2 manual boundary: live UGS/Relay gameplay and rendered text fit remain unverified and must not be claimed as passed.
Task 3: complete (commits a046447d..6aa99e52, Creating-state blocking modal, full input/Back lock, success/failure recovery, stretch-to-Canvas coverage, and failed-return Back retry; initial PlayMode GREEN 918/918, review fixes TDD RED 1/1 PlayMode + 5/5 Editor and final Networking 919/919; Editor 123/125 with only two authorized geometry baselines; authoritative twice-build exit 0; re-review approved 0 Critical/0 Important/0 Minor)
Task 3 manual boundary: rendered appearance and live keyboard/pointer behavior remain unverified.
Task 4: complete (commit 01204d1f, Online Lobby removed from whole-scene English/sentence-case exemptions, exact English/no-CJK audit and narrow Relay proper-noun handling; MatchCore RED 562/563 then GREEN 564/564; CardContent EditMode XML 350/350; Networking 919/919; Editor 123/125 with two accepted geometry baselines; CardContent PlayMode 48 passed/2 accepted navigation failures/3 skipped; both waited builders exit 0 and target scenes/Build Settings git-identical; review approved 0 Critical/0 Important/0 Minor)
Task 4 manual boundary: real development-UGS public-room creation, visible modal, success path, forced-failure recovery, and two-public-Player acceptance remain pending.
Final whole-branch review: Ready to merge from code-review perspective at 01204d1f; 0 Critical / 0 Important / 1 deferred Minor (seven reconnection/end-of-match UI mappings lack exact copy assertions). Manual acceptance remains separate and pending.
Final independent verification at 01204d1f: MatchCore EditMode 564/564; CardContent EditMode XML 350/350 with normal shutdown/no lock; Networking PlayMode 919/919; CardContent PlayMode 48 passed/2 accepted navigation failures/3 skipped; Assembly-CSharp-Editor 123/125 with exactly two accepted Battle/Main Menu geometry failures; git diff --check has no whitespace errors (only line-ending warnings in protected unstaged files).
Finishing gate: no merge/PR/cleanup options offered because the full required suites are not all green; current codex/public-network branch is preserved.

Plan: docs/superpowers/plans/2026-10-27-settings-scene.md
Mode: in-place on codex/public-network, explicitly selected subagent-driven development; no worktree switch
Baseline: HEAD 3c4984be; design spec committed and implementation plan untracked
Protected state: preserve and never stage Assets/AddressableAssetsData/AddressableAssetSettings.asset, ProjectSettings/ProjectSettings.asset, TestResults-EditMode.xml, TestResults-PlayMode.xml, .superpowers/brainstorm/2045-1793010227, and CardArt test-result artifacts
Task 1: complete (commit 3c4984be..e19ae3e9; settings 4/4, EditMode 1048/1048, Networking 925/926 with unchanged teardown failure passing focused 1/1; task review approved 0 Critical/0 production-code Important/0 Minor; preservation incident: original dirty PlayMode XML backup was lost and generated XML remains unstaged)
Task 2: complete (commits e19ae3e9..5df2a31a; Settings/Audio focused 18/18 GREEN; full Networking 935/936 with unchanged teardown failure passing focused; review lifecycle and exact-copy fixes applied; re-review approved 0 Critical/0 Important/0 Minor)
Task 3: complete (commits 5df2a31a..f1a1a571; authoritative builder passed; EditMode 1064/1064 before final isolated ordering fix, focused final 14/14; Networking 936/937 with sole pre-task baseline teardown failure; three review rounds resolved dropdown contrast, stale/duplicate hierarchy, exact five-button verification and one-pass canonical ordering; final review approved 0 Critical/0 Important/0 Minor; original AddressableAssetSettings pre-task byte-preservation incident documented, file remains unstaged)
Task 4: complete (commit f1a1a571..7becf051; behavioral RED exact two navigation failures; EditMode 1071/1071, Networking 937/937, Main Menu builder exit 0; generated Main Menu semantic diff zero and original bytes restored; review approved 0 Critical/0 Important/0 Minor)
Task 5: complete with disclosed suite limitation (both authoritative builders exit 0; final task verification EditMode 1071/1071; exact-head Task 4 Networking 937/937; later Task 5 Networking 935/937 with two baseline-signature teardown failures each focused 1/1; Settings 14/14 and Battle audio 4/4; 2101/2101 entry hashes preserved; task re-review approved using same-HEAD full GREEN plus disclosed flaky rerun; Windows Player eight-item manual acceptance deferred)
Final whole-feature review: approved at dbdba9e2 after fixes (Canvas AudioListener, listener verifier/mutations, canonical active-state restoration); focused 21/21, complete final EditMode 1078/1078, authoritative Settings builder exit 0; final re-review Ready to merge with 0 Critical/0 Important/0 Minor; Networking teardown limitation and Windows Player manual acceptance remain disclosed.

Plan: docs/superpowers/plans/2026-10-28-online-lobby-joining-room-feedback.md
Mode: in-place on codex/public-network, explicitly selected subagent-driven development; no worktree switch
Baseline: HEAD 8c062ac3; Networking PlayMode 954/954 GREEN before new tests
Protected state: preserve and never stage unrelated Addressables, ProjectSettings, scenes, test-result XML, brainstorm, CardArt results, and existing .superpowers files
Task 1: complete (commit 8c062ac3..794e206a; TDD RED 953/956 with exactly Joining Back plus two new missing-overlay-field failures; GREEN Networking 956/956; task review approved 0 Critical/0 Important/0 Minor)
Task 1 preservation incident: the first sandboxed runner deleted the pre-existing dirty TestResults-PlayMode.xml before Unity Licensing IPC failed; the old XML was unrecoverable and the replacement GREEN XML remains unstaged. The pre-existing untracked AddressableAssetsData/link.xml and link.xml.meta also disappeared during the Unity runs and had no recoverable workspace copy.
Task 2: complete (commit 794e206a..045abc57; focused Editor 17/17, Networking 956/956, Builder double-run exit 0 and Scene SHA 36CDF1DA...BE6FD9; full EditMode 1085/1087 with only two protected Battle geometry baseline failures; task re-review approved 0 Critical/0 Important/0 Minor after user explicitly accepted current unstaged Main Menu SHA 8E396C28... as the new baseline for the unrecoverable preservation incident)
Final whole-feature review: Ready to merge at 045abc57; 0 Critical/0 Important/0 Minor. Fresh controller evidence audit: committed diff check clean, focused Editor 17/17, Networking PlayMode 956/956, Builder success marker present, Online Lobby Scene SHA 36CDF1DAC1BD48D2FF5C7CB67D646226DD42128EE531C547B12A9A4BEBBE6FD9. Full EditMode remains 1085/1087 with exactly BattleSceneMatchesLocalMainExceptUiText and BattleWiringPassPreservesAuthoredLocalMainUi; Windows Player Join success/failure acceptance remains unexecuted. No merge/PR/cleanup menu offered because the full suite is not all green and manual product acceptance remains open.

Plan: docs/superpowers/plans/2026-10-29-union-arena-tutorial-implementation.md
Mode: in-place on codex/public-network, explicitly selected subagent-driven development; no worktree switch
Baseline: HEAD aa601b6a; working tree clean before Task 1
Protected state: preserve and never stage .superpowers/sdd/progress.md except as explicit workflow bookkeeping; stage only files named by each task
Task 1: complete (commits aa601b6a..02bce9c1; RED missing ordered APIs, GREEN MatchCore 575/575 with scoped UTF-8 runner exit 0; task review approved 0 Critical/0 Important/0 Minor)
Plan resolution before Task 2: current UAAttackEngine legally preselects Life before the block decision. Tutorial scripts therefore use DeclareAttack -> attacker SelectLifeCards -> defender PassBlock/Block; this preserves the approved real-MatchCore requirement and replaces the plan sample's illegal PassBlock-before-Life order.
Task 3 dependency discovered during Task 2: real EVA-1-074U play opens optional session `eva.074.on-play.top`; the fixed opponent must submit `CancelOptionalChoiceCommand(session.Id)` through MatchCommandProcessor before continuing to play EVA-1-069C.
Task 2: complete (commit 02bce9c1..4dbf8d44; RED missing tutorial types plus focused behavioral REDs, GREEN MatchCore 599/599; task review approved 0 Critical/0 Important/1 deferred Minor: three isolated director tests directly mutate phase/AP instead of legal fixture or immutable snapshot construction)
Task 4 dependency discovered during Task 3: fixed local automation must submit seat-0 Extra Draw decline and the local Draw Trigger's real ChooseCards/ChooseOption commands through MatchCommandProcessor; these are not player UI actions and must remain distinct from the player command gate.
Task 3: complete (commit 4dbf8d44..413fecbe; RED missing opponent, GREEN MatchCore 600/600; real Life-before-Block order, EVA074 optional cancellation, seat-owner Trigger sessions and fixed Draw Trigger verified; task review approved 0 Critical/0 Important/0 Minor)
Task 4: complete (commits 413fecbe..731409c7; RED missing Host/Fail plus readiness and real-adapter latch regressions, GREEN MatchCore 601/601 and Networking PlayMode 971/971; review fix republishes same-revision recovery on gate denial so wrong Yes/No cannot deadlock correct input; re-review approved 0 Critical/0 Important/0 Minor)
Task 5: complete (commit 731409c7..a1c517db; lifecycle and production-database REDs, focused owner 11/11, focused Editor 7/7, final Networking PlayMode 982/982; protected five files byte/SHA256 identical and 52 scene hashes preserved; task review approved 0 Critical/0 Important/1 Minor: internal task report narration was English and was returned for Chinese translation; full EditMode remaining failures belong to Task 7 missing-scene integration and two pre-existing protected Battle geometry baselines)
Task 6: complete (commits a1c517db..7555578f; overlay/spotlight/target resolver TDD plus review-fix RED for animation wait copy; final focused 26/26 and Networking PlayMode 997/997; serialized authoring kept for Task 7 and no scene/build-settings changes; re-review approved 0 Critical/0 Important/0 Minor)
Task 7: complete (commits 7555578f..34ad9f97; idempotent Tutorial/Main Menu/Battle authoring and strict build verification; builder repeated byte-identical hashes, focused Editor 159/159, Networking focused 180/180, full EditMode 1141/1143 with only two unchanged protected Battle geometry baselines; verifier review fixes reject fake canonical targets, disabled blockers and extra raycast graphics, covering GREEN 111/111; re-review approved 0 Critical/0 Important/0 Minor)
Task 8: complete (commits 34ad9f97..59fc38f2; real Bootstrap-to-Battle eight-lesson UI flow, wrong-command/recovery/fatal/restart/exit and reverse spotlight raycast acceptance; tutorial-only animation readiness preserves ordinary LAN/Battle interaction; final focused 3/3 and Networking PlayMode 1000/1000; review fix requires one fresh exact rejection feedback event per wrong command; re-review approved 0 Critical/0 Important/0 Minor)
Task 9: complete (commits 59fc38f2..788d1591; Chinese Windows Player acceptance checklist plus final regression evidence; MatchCore 609/609, Networking 1000/1000, both builders exit 0 with markers, full EditMode 1150/1152 with only the two unchanged Battle geometry baselines; checklist review fix corrects Life modal selection/Confirm timing; re-review approved 0 Critical/0 Important/0 Minor; three-resolution Windows Player visual acceptance remains pending)
Final review fixes: complete (commit 9864f273; Summary waits for final presentation readiness, Lesson 1 tours Front/Energy/Life/Hand/AP without changing match revision, Summary uses a centralized eight-item recap, Hint timers reset on resume/readiness recovery, and Fatal emits one structured diagnostic; focused Core 27/27, Host/Overlay/Owner 46/46, Editor 36/36, FullFlow+Host 20/20; MatchCore 610/610, Networking 1005/1005, full EditMode 1159/1161 with the same two Battle geometry baselines; two independent Tutorial builder runs kept all four hashes identical; final re-review Ready to merge with 0 Critical/0 Important/0 Minor)
Manual acceptance: pending Windows Player 1920x1080, 1600x900 and 1280x720 full visual/interaction matrix plus controlled Recovery/Fatal visual checks; current codex/public-network branch intentionally preserved without merge, push or cleanup.

Plan: docs/superpowers/plans/2026-11-05-card-content-background-update-implementation.md
Mode: in-place on codex/public-network, explicitly selected subagent-driven development; no worktree switch
Baseline: HEAD 836eb739; preserve all unrelated dirty files and stage only the two task files
Task 1: complete (commit 836eb739..1ea9a610; focused RED failed at the intended background-setting assertion, focused GREEN 1/1; full CardContent PlayMode 52 passed/2 known scene-name baseline failures/3 skipped; task review approved 0 Critical/0 Important/1 Minor: test failure-path host cleanup is not guaranteed)
Final review: ready to merge at 1ea9a610; 0 Critical/0 Important/1 nonblocking Minor (guaranteed cleanup after a regression assertion failure). Fresh controller verification: focused background-update PlayMode 1/1 PASS. Full suite remains 52 passed/2 known CardDownloadView scene-name baseline failures/3 skipped, so branch-wide tests are not reported fully green.

