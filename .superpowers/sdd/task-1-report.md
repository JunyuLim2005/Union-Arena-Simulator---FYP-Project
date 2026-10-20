# Task 1 — Import and verify the CC0 audio assets

## Implementation

Base: `d6b044adf32d51a25b3d73ad44615d5894ddcaec` on the existing animation branch.

Added the exact `BattleAudioAssetsUseRuntimeAppropriateImportModes` test from the brief before importing assets. The test detects absent AudioClips and inappropriate runtime load types through Unity's real AssetDatabase/AudioImporter API.

Downloaded the music from `https://opengameart.org/sites/default/files/Slow%20Stride%20Loop_0.ogg`. Used the already available official `D:\Inori\Downloads\Cardsounds.zip`, extracting only `cockatrice/draw.wav` and `cockatrice/playcard.wav` through .NET ZipFile. Added the exact required provenance text.

Unity 6000.3.9f1 generated the folder/asset metadata. A temporary editor executeMethod set only `defaultSampleSettings.loadType`, preserving the remaining Unity defaults, called SaveAndReimport, and was removed before the final suite. No production helper code remains. Music is Streaming (`loadType: 2`); both effects are DecompressOnLoad (`loadType: 0`). Compression remains Vorbis/default (`compressionFormat: 1`), sample rate Preserve/default (`sampleRateSetting: 0`). `forceToMono: 0`; the untouched `normalize: 1` importer field only applies to forced mono conversion, which is disabled. Source file bytes are unchanged.

## Task files

- `Assets/Audio.meta`
- `Assets/Audio/UA.meta`
- `Assets/Audio/UA/Battle.meta`
- `Assets/Audio/UA/SFX.meta`
- `Assets/Audio/UA/Battle/Slow Stride Loop.ogg` and `.meta`
- `Assets/Audio/UA/SFX/draw.wav` and `.meta`
- `Assets/Audio/UA/SFX/playcard.wav` and `.meta`
- `Assets/Audio/UA/THIRD_PARTY_AUDIO.md` and `.meta`
- `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`

This report and RED/GREEN result snapshots are local task records under `.superpowers/sdd`, excluded from the asset commit. No changes were made to `docs/research/2026-10-15-card-game-audio-assets.md`.

## Commands and results

1. `git status --short`, `git rev-parse HEAD`: recorded initial user changes and confirmed the required base. Preserved the pre-existing dirty `TestResults-EditMode.xml` with Copy-Item before the runner removed it.
2. `& '.\Tools\RunUnityTests.ps1' -Platform EditMode`: first sandbox run stalled at licensing initialization (`Logs/UnityTests-EditMode-20261015T152533323Z.log`). After checking the exact launched Unity PID (32212), stopped only that process and reran the same command with approved elevated execution to access the installed license.
3. RED rerun: exit 1. `Logs/UnityTests-EditMode-20261015T152714707Z.log`, local snapshot `.superpowers/sdd/task-1-red-TestResults-EditMode.xml`. 902 total, 899 passed, 3 failed, 0 skipped.
4. `Invoke-WebRequest -Uri 'https://opengameart.org/sites/default/files/Slow%20Stride%20Loop_0.ogg' -OutFile '.superpowers\sdd\task-1-Slow-Stride-Loop.ogg'`: sandbox DNS failed; approved elevated download succeeded. Source size: 1,980,087 bytes.
5. `.NET ZipFile.OpenRead` / `ZipFileExtensions.ExtractToFile`: selected two archive entries only, 65,536 bytes each.
6. Unity import: `Start-Process -FilePath 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -ArgumentList '-batchmode -nographics -projectPath "C:\Users\Inori\Unity\FYP" -executeMethod Task1AudioImport.Configure -quit -logFile "C:\Users\Inori\Unity\FYP\Logs\task-1-audio-import.log"' -WindowStyle Hidden -Wait -PassThru`: exit 0. Log confirms all three requested load types. Temporary `Assets/Script/Editor/Task1AudioImport.cs` and its Unity-generated `.meta` removed using apply_patch.
7. `Get-FileHash` of source download and asset, plus SHA256.ComputeHash of each archive entry: exact byte matches listed below.
8. `git diff --check -- 'Assets/Audio.meta' 'Assets/Audio/UA' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs'`: exit 0, no whitespace errors.
9. GREEN verification: `& '.\Tools\RunUnityTests.ps1' -Platform EditMode` (approved elevated execution): exit 1 because the same two existing UI tests fail. 902 total, 900 passed, 2 failed, 0 skipped. Audio test passed. Log: `Logs/UnityTests-EditMode-20261015T153235548Z.log`; snapshot: `.superpowers/sdd/task-1-green-TestResults-EditMode.xml`.
10. Copied GREEN results to the snapshot, restored the original user result file byte-for-byte with Copy-Item. Restored only initially clean suite-generated addressable settings, battle/deck/main-menu/network-bootstrap scenes, and NotoSansJP font asset with `git restore --worktree --` and their exact explicit paths. Removed only the newly generated `card_identity.cpython-311.pyc.meta`; initial user files remained. Git index operations required approved elevated execution because `.git` is read-only in the sandbox.
11. `git add -- 'Assets/Audio.meta' 'Assets/Audio/UA.meta' 'Assets/Audio/UA' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs'`, then scoped `git diff --cached --stat` and `git diff --cached --check`: exactly 13 Task 1 files, 151 added lines, no whitespace errors.
12. `git commit --only -m 'assets: add UA battle audio' -- 'Assets/Audio.meta' 'Assets/Audio/UA.meta' 'Assets/Audio/UA' 'Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs'`: succeeded as `a2333381`. `git show --stat --oneline HEAD` confirmed only the 13 intended files. Used `--only` to exclude any unrelated staged user work.

## TDD RED/GREEN evidence

RED: `FYP.UA.EditorTests.UANetworkSceneBuilderTests.BattleAudioAssetsUseRuntimeAppropriateImportModes` failed with `Expected: not null; But was: null` before asset placement. This is the intended missing-feature failure.

The same RED run also reported these two existing UI failures:

- `FYP.UA.EditorTests.UANetworkSceneBuilderTests.LeftDetailPanelContainsVisibleScrollableEffectText`: expected greater than 0.0f, actual 0.0f.
- `FYP.UA.Tests.EditMode.UAEnglishUiAuditTests.EveryActualSceneOwnedUiStringUsesSentenceCase`: `Assets/Scenes/UA/UA Battle Zone.unity`, `Canvas/Root_Horizontal_Layout/Right_Battle_Field/Player_Field_Area/Information/Energy Remaining`, text `Your Energy: `.

GREEN: the new test passed against all three real imported AudioClips and their importer settings. Full-suite result was 900 passed / 2 failed; failures are exactly the two listed above, already present in RED. No new regression appeared.

## Source integrity

| Asset | SHA256 of both source and imported file |
| --- | --- |
| Slow Stride Loop.ogg | `0F2A2217A950F79EB8F41322ECC78E0CF339004968D9F8EBD308A666DC8CA946` |
| draw.wav | `55E3D04CDAACDE727CCC9BF177FF2AB3AB68ECA1408C4D74479DB75F72BC306C` |
| playcard.wav | `B480C607962E17D11D707FCB5C17F0D2F555C57ED32BFF6B4AA262D47BAC14EC` |

## Self-review

Confirmed only three sound files are present in the new audio subtree, exact paths and provenance match the brief, all required Unity metadata is included, test body matches the specified test, and no source normalization/trimming/transcoding occurred. No additional runtime code or dependencies were introduced. Existing unrelated edits are excluded from the task commit. Existing suite failures will be reported rather than repaired outside Task 1 scope.

## Concerns and final status

Status: DONE_WITH_CONCERNS. Task commit: `a2333381` (`assets: add UA battle audio`). The audio requirements and RED/GREEN cycle are complete, but the overall EditMode suite remains red due to the two existing UI failures explicitly listed above. These are outside the asset-import task and were not altered.

HEAD moved concurrently from the provided base to `88cdde14` (`fix: tolerate placeholder AP duplicates`) during this task, before the asset commit. No unrelated commit was amended, reset, or staged by this task. The final asset commit is therefore based on that concurrent commit. The original dirty and untracked user files remain outside the task commit. Temporary import code and test-generated changes were removed/restored; local evidence snapshots and the downloaded source remain under `.superpowers/sdd`.
