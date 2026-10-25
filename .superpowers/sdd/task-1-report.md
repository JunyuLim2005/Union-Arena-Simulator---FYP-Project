# Task 1 report: Download Bootstrap runtime UI in English

Status: DONE_WITH_CONCERNS

Commit: 373bb58c324fcde8592a9b8c52660a0752808755 — feat: make card download UI English

## Implementation

- Replaced every state/status string in CardDownloadPresentation with the exact English copy in the brief.
- Replaced the current bundle prefix with "Current bundle: " and the appended failure-detail prefix with "\nDetails: ".
- Updated existing PlayMode assertions and test names to English, preserving numeric progress, download speed, action visibility, and lifecycle checks.
- Replaced the Chinese-font glyph test with the exact specified scene-copy audit over both TMP_Text and legacy Text, including inactive descendants.
- Kept the existing Scene Builder authoritative. Its English migration mapping and the checked-in scene already contained the requested English copy. The EditMode tests rebuilt the scene and verified idempotence without any builder or scene diff; adding redundant source or YAML changes was unnecessary.
- No localization infrastructure or dependencies were introduced. Navigation remains UA Main Menu.

## Files changed and committed

1. Assets/CardContent/Runtime/UI/CardDownloadView.cs
2. Assets/CardContent/Tests/PlayMode/CardDownloadViewTests.cs
3. Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs

Two allowed task paths required no changes:
- Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs
- Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity

All work remained directly on codex/public-network. Commit contains exactly three files, 51 insertions and 37 deletions. No scratch/report/result files were staged.

## Test-first sequence and startup interruption

Both task test files were modified before production code. Initial attempts to run the PlayMode assembly exited 1 before any test execution:
- Logs/UnityTests-PlayMode-20261025T063203444Z.log: sandbox WMI/licensing startup assertions.
- Logs/UnityTests-PlayMode-20261025T063228227Z.log: licensed outside sandbox, but exited immediately after setting the project path.

Read-only diagnosis established that the project was held by a live user Editor (PID 34248, started 14:27:35); an exclusive read of Temp/UnityLockfile failed with a sharing violation. The sandbox process inventory had hidden the process. The editor and lock were left untouched. The controller asked the user to save/close Unity; after the user explicitly said continue, the controller confirmed the lock was gone.

These startup failures were not counted as RED. Production code remained unchanged until the valid assertion failures below.

## Exact test commands and RED evidence

Executed outside the sandbox for Unity licensing access:

~~~powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
~~~

Valid RED: exit 1.
- Log: Logs/UnityTests-PlayMode-20261025T072159602Z.log
- Result snapshot: .superpowers/sdd/download-bootstrap-task1-red-PlayMode.xml
- Total 50, passed 37, failed 10, skipped 3.
- Eight task-specific failures had English expected strings and Chinese actual strings: four blocking-state cases, downloading presentation, fatal details, old-version fallback, and event/lifecycle view mapping.
- Two other failures were the documented baseline navigation cases, both expecting UA Network Bootstrap while production loads UA Main Menu.
- Existing numeric MiB/GiB and speed checks passed.
- The fixture-dependent tests passed in this run; no fixture builder was needed.

Representative RED failure:

~~~text
Expected: "Downloading card image resources..."
But was:  "正在下载卡图资源…"
~~~

## Exact test commands and GREEN evidence

After the minimum production string replacements:

~~~powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
~~~

Exit 0. Exact stdout:

~~~text
Unity EditMode tests passed: 350
~~~

- Log: Logs/UnityTests-EditMode-20261025T072315205Z.log
- Result snapshot: .superpowers/sdd/download-bootstrap-task1-green-EditMode.xml
- Total 350, passed 350, failed 0, skipped 0.
- BuiltBootstrapSceneUsesEnglishUiCopy passed.
- BuilderRunsTwiceWithoutChangingBattleSceneAndWritesExactOrder passed.
- The PowerShell process briefly lingered after normal editor shutdown, then completed normally with the exit/output above.

~~~powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
~~~

Exit 1: full assembly is not green.
- Log: Logs/UnityTests-PlayMode-20261025T072502080Z.log
- Result snapshot: .superpowers/sdd/download-bootstrap-task1-green-PlayMode.xml
- Total 50, passed 45, failed 2, skipped 3.
- All eight formerly failing task-specific English-copy cases passed.
- CardDownloadViewTests: 12 total, 10 passed, 2 failed.
- The only failures are the unchanged baseline navigation cases:
  - ReadyResultLoadsNetworkBootstrapOnlyOnce(Ready)
  - ReadyResultLoadsNetworkBootstrapOnlyOnce(ReadyWithOldVersion)
- Both still report expected UA Network Bootstrap, actual UA Main Menu. Neither their assertions nor production navigation were changed, per the controller's explicit instruction and the user's authorization to proceed with these baseline failures.
- No Chinese-copy expectation failures remain.

## Diff validation and commit commands

~~~powershell
git diff --check -- 'Assets/CardContent/Runtime/UI/CardDownloadView.cs' 'Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs' 'Assets/CardContent/Tests/PlayMode/CardDownloadViewTests.cs' 'Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs' 'Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity'
git add -- 'Assets/CardContent/Runtime/UI/CardDownloadView.cs' 'Assets/CardContent/Editor/CardContentBootstrapSceneBuilder.cs' 'Assets/CardContent/Tests/PlayMode/CardDownloadViewTests.cs' 'Assets/CardContent/Tests/EditMode/CardContentBootstrapSceneBuilderTests.cs' 'Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity'
git diff --cached --stat
git diff --cached --check
git commit -m 'feat: make card download UI English'
git log -1 --format='%H%n%s'
git show --stat --oneline HEAD
git status --short
~~~

Whitespace checks exited 0 without output. Staged stat and committed stat both contain only the three task files listed above. Commit command exited 0.

## Self-review

- Compared all nine status mappings, bundle label and detail prefix to the exact brief; they match.
- Runtime diff changes string literals only: no progress calculations, visibility predicates, event subscriptions, retries, scene transitions or error conditions changed.
- All existing Chinese assertions in the task PlayMode file were translated, including the view lifecycle checks; navigation assertions remain untouched.
- New scene test matches the requested audit, includes inactive text, covers TMP and legacy UI text, and rejects CJK/Hiragana/Katakana copy.
- Existing Editor-only Chinese migration inputs are preserved.
- Verified the authoritative builder and generated scene require no source or serialization changes.
- Re-read the final staged diff and confirmed the commit excludes unrelated state.

## Concerns and preserved unrelated state

Full PlayMode remains red solely on the two documented baseline navigation assertions, so this report does not claim full assembly GREEN.

The final unstaged working tree includes:
- Modified .superpowers/sdd/task-1-brief.md (pre-existing controller scratch).
- Modified Assets/AddressableAssetsData/AddressableAssetSettings.asset (Unity test serialization drift).
- Deleted Assets/AddressableAssetsData/link.xml and .meta (pre-existing protected deletions).
- Modified Assets/Scenes/UA/UA Main Menu.unity (pre-existing protected change).
- Modified TestResults-EditMode.xml and TestResults-PlayMode.xml (generated evidence).

The protected NotoSansJP font asset was modified at initial inspection and during some test/editor activity; it has no final Git diff. It was never manually edited/restored/staged. No protected files were manually modified or restored, and all unrelated drift was excluded from the commit. This report and the XML evidence snapshots remain controller scratch and are not committed.

## Review fix: direct Checking, Validating and Ready runtime coverage

Status: DONE_WITH_CONCERNS.

Fix commit: 5794ba2bfdb1a71cd0994687f054992ebf0e75c7 — test: cover remaining English download statuses.

Verified the review finding: the scene audit covered initial serialized checking text, but there were no direct runtime StatusText assertions for Checking, Validating or Ready. Added one parameterized ProgressMapsEnglishStatus test with the three exact required English values. It calls the real CardDownloadPresentation.FromProgress and asserts StatusText. The fix commit contains only Assets/CardContent/Tests/PlayMode/CardDownloadViewTests.cs, 15 insertions.

### Regression RED

After adding the tests, temporarily changed only the three corresponding production return strings to their former Chinese values. This was the explicitly authorized regression simulation. No other runtime code changed.

Exact command (outside the sandbox for licensing):

~~~powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
~~~

Exit 1. Total 53, passed 45, failed 5, skipped 3.

Log: Logs/UnityTests-PlayMode-20261025T072921348Z.log.
Result snapshot: .superpowers/sdd/download-bootstrap-task1-review-fix-red-PlayMode.xml.

The three new assertions failed for exactly the intended copy mismatches:

~~~text
Checking: Expected "Checking card image resources...", actual "正在检查卡图内容…"
Validating: Expected "Validating card image resources...", actual "正在验证卡图内容…"
Ready: Expected "Card content is ready.", actual "卡图内容已准备完成。"
~~~

The other two failures were the unchanged accepted ReadyResultLoadsNetworkBootstrapOnlyOnce navigation cases. All previously passing cases remained passing.

### Restore and GREEN

Restored the correct English strings before the GREEN run. This command exited 0 with no output, confirming production has no diff from the committed English implementation:

~~~powershell
git diff --exit-code -- 'Assets/CardContent/Runtime/UI/CardDownloadView.cs'
~~~

Exact PlayMode command:

~~~powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.CardContent.PlayModeTests'
~~~

Exit 1. Total 53, passed 48, failed 2, skipped 3. All three ProgressMapsEnglishStatus cases passed. The only failures remain ReadyResultLoadsNetworkBootstrapOnlyOnce(Ready) and ReadyResultLoadsNetworkBootstrapOnlyOnce(ReadyWithOldVersion), expected UA Network Bootstrap versus actual UA Main Menu. Full PlayMode is therefore not claimed green.

Log: Logs/UnityTests-PlayMode-20261025T073018475Z.log.
Result snapshot: .superpowers/sdd/download-bootstrap-task1-review-fix-green-PlayMode.xml.

Exact EditMode command:

~~~powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
~~~

Fresh XML result: Passed, total 350, passed 350, failed 0, skipped 0. The log completed normal editor shutdown. At report time the PowerShell runner session 58245 was still waiting, so no runner exit code or stdout is asserted here. Escalated process inspection found only the Unity Hub helper at D:\Unity\Unity Hub\resources\unity.exe, and Temp/UnityLockfile was absent; no test Editor remains running.

Log: Logs/UnityTests-EditMode-20261025T073103593Z.log.
Result snapshot: .superpowers/sdd/download-bootstrap-task1-review-fix-green-EditMode.xml.

### Fix self-review and commit verification

- Confirmed the three new direct runtime cases fail against the former Chinese strings and pass against the exact required English values.
- Confirmed the production regression was fully restored before the GREEN runs and commit; production file is absent from the fix commit.
- Confirmed the test uses the actual presentation path with no mocks or dependencies, and leaves baseline navigation tests unchanged.
- Ran git diff --check on the test file and git diff --cached --check; both exited 0 without output.
- Staged only Assets/CardContent/Tests/PlayMode/CardDownloadViewTests.cs, reviewed the staged stat, and committed with git commit -m 'test: cover remaining English download statuses' (exit 0).
- git show --stat --oneline HEAD confirms exactly one file changed, 15 insertions. All existing unrelated state, result snapshots and this report remain unstaged.

Remaining concerns are the two accepted baseline navigation failures and the completed EditMode runner's lingering wait described above. No production regression was committed.
