# Task 8: end-to-end verification and final branch audit

Status: **DONE_WITH_CONCERNS**. Initial audit was at `6d12edd0adf55b17531cd5fe8ad2f39729b9483d`; review fixes were committed as `0568319f` on `ui-link-branch`. The review continuation below supersedes the initial test and whitespace conclusions.

## Fresh automated commands

| Command | Exit | Result |
| --- | ---: | --- |
| `& '.\Tools\RunUnityTests.ps1' -Platform EditMode` (first sandboxed attempt) | 1 after the Unity process was stopped | No test discovery or XML. `Logs/UnityTests-EditMode-20260923T054021051Z.log` records repeated `LicenseClient-Inori` IPC timeouts and `com.unity.editor.headless` licensing failure. |
| `& '.\Tools\RunUnityTests.ps1' -Platform EditMode` (outside sandbox, licensing available) | 1 | `TestResults-EditMode.xml`: 756 total, 754 passed, 2 failed, 0 skipped. Log: `Logs/UnityTests-EditMode-20260923T054354445Z.log`. |
| `& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'` (outside sandbox) | 0 | `TestResults-PlayMode.xml`: 399 total, 399 passed, 0 failed. Wrapper printed `Unity PlayMode tests passed: 399`. |
| `& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'` (outside sandbox) | 0 | Wrapper returned while its Unity process was still running, so this exit alone is not completion evidence. |
| Direct `Start-Process` of `D:\Unity\6000.3.9f1\Editor\Unity.exe` with `-batchmode -nographics -projectPath C:\Users\Inori\Unity\FYP -executeMethod FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate -quit -logFile Logs/Task8-BuildTwiceAndValidate.log`, `-Wait -PassThru -WindowStyle Hidden` | 0 | Log lines 386 and 408 record the two builds, and line 432 records `Exiting batchmode successfully now!`. The method checks single NetworkManager, UnityTransport, runtime owner, Canvas, EventSystem, bootstrap UI, and exact scene order. |

The two EditMode failures are:

1. `ProductionEva094And100EventsInvokeTheirTypedHandlers`: `NullReferenceException` at `UACardCatalogAdapterIntegrationTests.cs:317`, where `eva100State.PendingEffectSession.RuleId` is dereferenced after the play command was accepted. The test and effect implementation are unchanged relative to `main`; the relevant EVA-094 and EVA-100 catalog entries match `main`. This failure was also recorded before Task 8 in Task 6/7 runs. I did not alter the protected catalog JSON to diagnose it.
2. `CurrentProjectPassesEveryCollectedInvariant`: `Battle Zone scene requires exactly one UABattleRelativeLayout; found 0`. The scene contains no component with GUID `4e74672e7ccb4334869d2e25b83db590`, and neither does the `main` scene. The verifier's requirement is also on `main`, while `UANetworkSceneBuilderTests.BattleSceneUsesOnlyAuthoredRectTransformPositions` explicitly expects this component to be absent. This is a pre-existing verifier/test contradiction, not an effect of the protected 10/10 anchored-position diff. The Battle scene was not edited for Task 8.

## Source and serialized-copy audit

Exact commands run (both exit 0 because they found hits):

```powershell
rg -n 'm_Text:|m_text:' Assets/Scenes/UA -g '*.unity' | rg '\\u[0-9A-Fa-f]{4}|[^\x00-\x7F]'
rg -n '"[^"\r\n]*[\p{Han}\p{Hiragana}\p{Katakana}][^"\r\n]*"' Assets/CardContent/Runtime Assets/Script -g '*.cs'
```

Serialized hits: four Chinese `m_text` values are in `Assets/Scenes/UA/Card Content Download Bootstrap.unity`, the original comparison scene excluded from Build Settings. The two `UA Deck Builder Scene.unity` hits are `\u200B` zero-width blank text placeholders, not CJK UI copy. No active runtime scene has a CJK literal in this search. The Japanese official Effect body is supplied from card content at runtime and is the specified exception, rather than a serialized literal.

Source hits were classified as: official card names and typed-rule identifiers in tests/effect rules; Japanese catalog parser, color, type, trigger, and filter tokens; comments; Unity Console `Debug.Log` messages; two `[Header]` strings displayed only in the Unity inspector; and `UADeckBuilderUI` source-token mappings whose visible results are English. No hit is an identified live UI prompt or label. The dedicated scene/copy audit tests ran within the full EditMode suite and passed, as did Networking PlayMode copy tests. Official card/catalog/rule JSON was not edited.

## Two-instance manual acceptance

The workspace and its parent `C:\Users\Inori\Unity` contain no player `.exe` outside Unity's libraries. `Tools` has only test/editor/verifier runners, with no player build launcher. Native Unity UI automation is unavailable in this environment. I therefore could not operate two interactive instances. Automated tests are evidence for their covered contracts, but are not counted as manual passes.

| Brief item | Manual status | Evidence / missing gate |
| --- | --- | --- |
| 1. Bootstrap enters Main menu | BLOCKED | No interactive player or controllable Unity editor session; navigation is covered by EditMode tests only. |
| 2. Play, Deck builder, Settings, Exit, both Back buttons | BLOCKED | No interactive buttons could be exercised; builder and controller tests cover bindings/behavior only. |
| 3. Save two legal decks; reject restricted over-cap save | BLOCKED | Two existing files, `Eva Red.json` and `Eva Red 2.json`, were found, but UI saving/rejection was not manually exercised. |
| 4. Different-deck Host/Client; dropdown locks | BLOCKED | No two player instances to connect. Networking PlayMode passed 399/399 but is not a manual run. |
| 5. Both decks accepted and authoritative selections match | BLOCKED | No two-instance match was played; covered by networking tests only. |
| 6. Mulligan, Raid, Trigger, target, discard, order, Yes/No, reconnect, field-card Selection panels | BLOCKED | No interactive battle; presenter/copy tests passed but cannot establish actual panel layout. |
| 7. Only Big image Effect body remains Japanese | BLOCKED | Source/serialized and automated copy audits found no other UI producer, but the rendered screen was not inspected. |
| 8. Layout at 1920 × 1080 and 1280 × 720 | BLOCKED | No interactive player and no captured frames at either size. |

## Branch and protected-state audit

- `git diff --check main...HEAD`: exit 1. It reports trailing spaces in Unity-serialized empty `m_Name`, `m_text`, and transport fields; new Unity `.meta` empty fields; and one deliberate Markdown hard line break in the Chinese design spec. This does not satisfy the brief's zero-whitespace expectation. These generated scene/meta bytes were not rewritten as a verification-only change.
- `git status --short`: exit 0; protected dirt remains unstaged. The staged index is empty (`git diff --cached --name-only` produced no paths). Existing `.plastic`, Addressables, card catalog JSON, font, `FYP.slnx`, TestResults XML, Recovery, `.superpowers`, `docs/audits`, and `tmp` changes remain outside commits.
- `git diff --stat main...HEAD`: exit 0, 69 changed paths. The UI-link work covers the plan's code, runtime scenes, resources, tests, and Unity `.meta` sidecars. The pre-existing `docs/superpowers/specs/2026-09-16-authoritative-combat-keywords-design.md` commit is unrelated to this UI-link plan and is a branch-scope exception.
- Build Settings contains exactly, in order: `Card Content Download Bootstrap UI Link`, `UA Main Menu`, `UA Network Bootstrap`, `UA Battle Zone`, `UA Deck Builder Scene`; the comparison Bootstrap is absent.
- The comparison `Card Content Download Bootstrap.unity` working blob and `main` blob both equal `b215f754de9738b30c7a7758b167d2e763a70bd2`.
- The protected Battle Zone working diff is still exactly 10 additions and 10 deletions, exclusively the recorded anchor positions; its SHA256 stayed `214DF1886CB209F2047C63E6A877CB73E4C9D95253C9FED70207791C0464472D` during Task 8. The protected Task 7 backup/patch was not changed.
- Main Menu's pre-run SHA256 remained `65AD733C5BE5F013B33443D1CA63C452E54F462490086C024FC5094651E8E3BF`. Network Bootstrap's pre-run SHA256 was `99E7CAC046EE879B716B9CCB4B515057AFECC32C6F165A5620D1DD6ACB9C8199`. The builder regenerated Network Bootstrap with different serialized IDs; its exact pre-run file was backed up to `.superpowers/sdd/task-8-protected/UA Network Bootstrap.before-builder.unity` and restored after verification. Final SHA256 again equals the pre-run hash. Build Settings SHA256 remained `B15FEC02C444E4AE68B00CE7CB4AB54316A24758424C3484A3775E7F6935118B`.
- Task 6's two deferred Minors remain: `UANetworkBuildVerifier.cs` uses `CardContentBuildSceneOrder.Paths[0]` at lines 470/473 although a semantic Bootstrap constant exists; `UANetworkSceneBuilder.cs` retains unreferenced legacy font helper menu methods. Neither caused the verified build failure or a demonstrated Task 8 defect, so neither was changed.

The initial audit ended here. Its open findings were reviewed and addressed where in scope, as recorded below.

## Review continuation (2026-09-23)

### Verified diagnoses and TDD

- The authoritative Battle scene has no `UABattleRelativeLayout` component; the existing scene-builder test explicitly requires authored positions without one. `BattleSceneVerifierAcceptsAuthoredPositionsWithoutRelativeLayout` was added first. RED: `Logs/Task8-verifier-red.xml`, 1 total / 0 passed / 1 failed, Unity exit 2, exactly `Battle Zone scene requires exactly one UABattleRelativeLayout; found 0`. Removing the stale required-count, `FindSingle`, and six serialized-reference checks made focused GREEN `Logs/Task8-verifier-green.xml`, 1/1, exit 0. No Battle scene change was made.
- The original catalog integration failure reproduced in isolation: `Logs/Task8-catalog-focused.xml`, 1 total / 0 passed / 1 failed, Unity exit 2, `NullReferenceException` at `UACardCatalogAdapterIntegrationTests.cs:317`. It is not suite-order dependent. `Eva100Rule.OnPlayed` directly raises `AvailableActionPoints` by up to two and returns; it creates no `PendingEffectSession`. The unchanged integration test expects `PendingEffectSession.RuleId == "eva.100.activate-ap"`. Both files have no `main...HEAD` diff. The source test fixture sets maximum AP 3 and available AP 2 before playing this 1-AP event; the accepted play leaves room for the immediate AP restoration. This is a pre-existing gameplay/test expectation mismatch outside Task 8's file scope. Protected UA catalog JSON was not edited.
- Once the Battle check passed, `CurrentProjectPassesEveryCollectedInvariant` exposed a stale wire rule rejecting `UARoomMessage.CardIds`. The Task 4 room codec permits `CardIds` only in a deck-submission message, requires exactly 50 bounded IDs, and host validation reconstructs and checks the remote deck. `OnlyRoomDeckSubmissionMayExposeCardIds` was RED in `Logs/Task8-wire-red.xml` (1/0/1, exit 2, rejecting that exact member). Its negative half keeps another wire type's `CardIds` forbidden. The verifier now permits only the real room-message type; focused GREEN in `Logs/Task8-wire-green.xml` (1/1, exit 0).
- The next project-verifier run exposed a hard-coded count of 21 while the committed command enum and PlayMode round-trip corpus have 22 commands, including `BeginBlockSelection` at append-only wire value 22. `TestResults-PlayMode.xml` has 22/22 passed `EverySupportedCommandRoundTrips` cases. The updated focused count tests failed RED in `Logs/Task8-command-count-red.xml` and `Logs/Task8-roundtrip-count-red.xml` (each 1/0/1, exit 2); the verifier's exact-count and executed-evidence checks now require 22.
- The next project-verifier run exposed discovery that recognized NUnit `[Test]` and `[TestCaseSource]` but missed `[TestCase]`, falsely reporting `InvalidSnapshotMetadataIsRejected` absent. `ParameterizedTestCaseIsDiscoverable` failed RED in `Logs/Task8-testcase-discovery-red.xml` (1/0/1, exit 2, empty discovery). Adding `NUnit.Framework.TestCaseAttribute` made the entire verifier class GREEN in `Logs/Task8-verifier-class-green2.xml` (35/35, exit 0), including the project-wide invariant.

### Sustainable whitespace audit

The previous exact `git diff --check main...HEAD` was RED (exit 1) on Unity-generated empty YAML/meta values and an intentional Markdown hard line break. `.gitattributes` now sets `whitespace=-trailing-space` only for `*.unity`, `*.meta`, and the exact design document. `git check-attr whitespace` reports that value for those targets and `unspecified` for `Assets/Script/Editor/UANetworkBuildVerifier.cs`. A temporary trailing space in the new C# verifier test caused `git diff --check -- Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs` to exit 1 with `trailing whitespace`; that probe was removed. The exact post-commit `git diff --check main...HEAD` exits 0, and `git diff --cached --check` was 0 before commit. No scene or `.meta` file was normalized.

### Final fresh verification after fixes

| Command | Exit | Evidence |
| --- | ---: | --- |
| `& '.\Tools\RunUnityTests.ps1' -Platform EditMode` | 1 | 759 total / 758 passed / 1 failed / 0 skipped in `TestResults-EditMode.xml`; log `Logs/UnityTests-EditMode-20260923T061846322Z.log`. The only failure is the unchanged `ProductionEva094And100EventsInvokeTheirTypedHandlers` null session assertion. |
| `& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'` | 0 | 399/399, 0 failed in `TestResults-PlayMode.xml`. |
| Waited hidden direct Unity `-executeMethod FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate -quit` | 0 | `Logs/Task8-BuildTwiceAndValidate-review.log` records builds at lines 385 and 407 and successful batch exit at line 431. |
| `git diff --check main...HEAD` after commit | 0 | No output. |
| `git diff --cached --name-only` after commit | 0 | Empty index. |

`ProjectSettings/EditorBuildSettings.asset` still has exactly the five required scene paths in the prescribed order. The original comparison scene's working and `main` blobs remain `b215f754de9738b30c7a7758b167d2e763a70bd2`. The Battle layout remains an unstaged 10/10 diff and retains SHA256 `214DF1886CB209F2047C63E6A877CB73E4C9D95253C9FED70207791C0464472D`.

The full EditMode suite and builders regenerated dirty Main Menu and Network Bootstrap scene bytes. Their pre-run files were copied to `.superpowers/sdd/task-8-protected/` and restored byte-for-byte after verification. Final hashes match the initial audit: Main Menu `65AD733C5BE5F013B33443D1CA63C452E54F462490086C024FC5094651E8E3BF`; Network Bootstrap `99E7CAC046EE879B716B9CCB4B515057AFECC32C6F165A5620D1DD6ACB9C8199`. Build Settings retains SHA256 `B15FEC02C444E4AE68B00CE7CB4AB54316A24758424C3484A3775E7F6935118B`.

Commit `0568319f` (`fix: complete UI and deck validation acceptance`) contains exactly `.gitattributes`, `Assets/Script/Editor/UANetworkBuildVerifier.cs`, and `Assets/Script/Editor/Tests/UANetworkBuildVerifierTests.cs`. It does not touch commit `8760923a` or stage scenes, catalogs, TestResults XML, `.plastic`, fonts, recovery, docs/audits, `tmp`, or this report. Source/serialized-copy classification and the eight `BLOCKED` manual items from the initial audit remain current. The remaining manual gate is a user-controlled two-instance Windows Player pass covering all eight listed interactions and both resolutions; no test result is represented as a manual pass.

## Windows Player acceptance package

After the read-only re-review confirmed the verification-driven commit was
sound, the controller built the current branch with Unity 6000.3.9f1 using
the exact five-scene Build Settings order:

```powershell
Unity.exe -batchmode -nographics -quit -projectPath C:\Users\Inori\Unity\FYP `
  -buildWindows64Player C:\Users\Inori\Unity\FYP\Builds\Task8Acceptance\FYP.exe `
  -logFile C:\Users\Inori\Unity\FYP\Logs\Task8-WindowsPlayerBuild.log
```

Unity exited 0. The log records `Build Successful`, `Build Finished, Result:
Success`, and `Exiting batchmode successfully now!`. The acceptance folder
contains 222 files totaling 156,561,812 bytes. `FYP.exe` SHA-256 is
`A30757FDACED5B2B01A43651642425666CF958F9671C42AEA4A5837369535D33`.
This build makes the manual gate runnable, but no interactive check is marked
passed until a user launches and observes two Player instances.
