# Task 2 implementation report: visible zone Tile wiring

## Scope and implementation

Only the four task files were staged for the implementation commit. The builder now assigns the six `UABattlePresenter` preview roots to the existing Player/Opponent Deck, Graveyard, and Remove Tile `RectTransform`s. The build verifier now requires both Deck fields. The focused scene-builder test asserts all six exact object references.

The Card Content Scene builder was not invoked and no Card Content Scene was moved.

## RED evidence

The baseline was recorded before testing. Unity 6000.3.9f1 was started directly without `-quit` and its exact PID was terminated only after the XML result appeared:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl' -runTests -testPlatform EditMode -testFilter 'FYP.UA.EditorTests.UANetworkSceneBuilderTests.BattleZoneTilesMatchReferenceUiAtAuthoredPlayerPositions' -testResults 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\TestResults-ZoneComponentWiring-Red.xml' -logFile 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\Logs\ZoneComponentWiring-Red.log'
```

Result: `Failed`; expected Player Deck Tile `RectTransform`, but `presenter.playerDeck` was `null` at `UANetworkSceneBuilderTests.cs:289`. Unity PID 30824 was terminated after `TestResults-ZoneComponentWiring-Red.xml` existed.

## GREEN and verifier evidence

The combined GREEN command (also direct Unity 6000.3.9f1, no `-quit`) used these filters:

```powershell
-testFilter 'FYP.UA.EditorTests.UANetworkSceneBuilderTests.BattleZoneTilesMatchReferenceUiAtAuthoredPlayerPositions;FYP.UA.EditorTests.UANetworkBuildVerifierTests' -testResults 'C:\Users\Inori\Unity\FYP\.worktrees\ua-eva-network-impl\TestResults-ZoneComponentWiring-Green.xml'
```

Exact XML result: 19 total, 18 passed, 1 failed. The focused builder test passed. The sole full-verifier failure was pre-existing and outside Task 2: `UANetworkBuildVerifierTests.CurrentProjectPassesEveryCollectedInvariant` rejects the disabled `Card Content Bootstrap` entry in `EditorBuildSettings.asset` ("Build Settings contain a disabled scene; only the four required enabled scenes are allowed."). Build Settings were not changed.

A fresh final focused run wrote `TestResults-ZoneComponentWiring-Final.xml`: 1 total, 1 passed, 0 failed (Unity PID 13960; it exited after XML completion). A second direct builder invocation (PID 3136) produced identical Scene SHA-256 before and after: `4B7DB8F243AAEC27F75A532EC5844423252FCAF880B872151358530512C5934B`, confirming idempotency after the first serialization pass.

## Scene and Build Settings hashes

Baseline SHA-256:

| File | SHA-256 |
| --- | --- |
| `Card Content Download Bootstrap.unity` | `3C30F86415FC55A7F7CD552101E8A567C27BF3365FABD63616192D3A026C740E` |
| `UA Network Bootstrap.unity` | `AF40623396ACDCA204CE496FD4FC9232AC9888ED7351B7C9475BD71C03D76A23` |
| `UA Battle Zone.unity` | `D1FD06B2A1E645BF61D083593D5684C35A151406CBB407484BD5CE7BF38B6978` |
| `UA Deck Builder Scene.unity` | `A6973CAB56D23677943B923976537260A26656E8277ECA06EA22DD4DB8AD30DF` |
| `EditorBuildSettings.asset` | `BFB9F20617617B4CADEDD980FDD9E5553FEDA765C95A58B936D1D3B8359CA37B` |

Final SHA-256:

| File | SHA-256 |
| --- | --- |
| `Card Content Download Bootstrap.unity` | `3C30F86415FC55A7F7CD552101E8A567C27BF3365FABD63616192D3A026C740E` |
| `UA Network Bootstrap.unity` | `AF40623396ACDCA204CE496FD4FC9232AC9888ED7351B7C9475BD71C03D76A23` |
| `UA Battle Zone.unity` | `7197F8356AEAC8CD62AD240B4C57241D27ED7AD05C898B5924C00BE86179F02F` |
| `UA Deck Builder Scene.unity` | `A6973CAB56D23677943B923976537260A26656E8277ECA06EA22DD4DB8AD30DF` |
| `EditorBuildSettings.asset` | `BFB9F20617617B4CADEDD980FDD9E5553FEDA765C95A58B936D1D3B8359CA37B` |

`Assets/AddressableAssetsData/link.xml` and its `.meta` were checked before and after every Unity run. Unity deleted both during runs; both were restored exactly to their baseline SHA-256 values: `E676677802664DE09835833F8814BE9B139FA1BFF948D4D3A2D909C268F9A023` and `C7B1442CAB9ED11DF90F9A5832E6EE979EACA6FC308AB6F025A54940D2098911`.

## Scene YAML range audit

The final `git diff --unified=0` audit contains exactly six changed YAML property lines in the presenter block: add `playerDeck`; replace stale `opponentOutside`/`opponentRemoved` roots and add `opponentDeck`. It contains zero changes matching anchors, positions, sizes, fonts, or colors. The final references are:

- Player: Deck `1470720104`, Outside `221811786`, Removed `1476452185`.
- Opponent: Deck `388752800`, Outside `1080793101`, Removed `1826596403`.

## Git status, commit, and self-review

Before staging, the worktree also contained pre-existing modifications to SDD files and `Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset`; they were preserved and never staged/restored. Test XML files remain untracked as evidence. The implementation commit stages only the four brief-listed files.

Commit: `fd9d16c3a238ee45acb80e71640060880a078575` (`fix: wire card previews to visible zone tiles`).

Final `git status --short` after the commit:

```text
 M .superpowers/sdd/progress.md
 M .superpowers/sdd/task-1-brief.md
 M .superpowers/sdd/task-1-report.md
 M .superpowers/sdd/task-2-brief.md
 M .superpowers/sdd/task-2-report.md
 M Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset
?? TestResults-ZoneComponentWiring-Final.xml
?? TestResults-ZoneComponentWiring-Green.xml
?? TestResults-ZoneComponentWiring-Red.xml
```

Self-review: each assertion compares an exact serialized `UABattlePresenter` reference with the corresponding tile `RectTransform`; builder wiring uses those same existing variables, and the verifier requires both previously omitted Deck fields. `git diff --check` exited 0.

Concern: the all-verifier suite remains 18/19 because of the pre-existing disabled-scene Build Settings invariant. Task 2 does not modify Build Settings, and all four enabled-scene requirements remain unchanged.
