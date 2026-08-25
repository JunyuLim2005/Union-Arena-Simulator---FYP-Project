# Task 2 Report: Deterministic card groups and source archive index

## Status

Implemented and committed as `28daeda834fe7e400cad63f4d7d67d513fd51536`
(`feat: configure deterministic remote card groups`).

## TDD evidence

All Unity runs used Unity 6000.3.9f1 and the Task 1 focused EditMode command shape:

```powershell
$env:NODE_TLS_REJECT_UNAUTHORIZED = '0'
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' `
  -batchmode -nographics -projectPath (Get-Location) `
  -runTests -testPlatform EditMode `
  -testResults (Join-Path (Get-Location) '<result-path>') `
  -logFile (Join-Path (Get-Location) '<log-path>') `
  -assemblyNames FYP.CardContent.EditModeTests
```

### Baseline

- Result: `total=1`, `passed=1`, `failed=0`.
- Files: `Logs/task2-baseline.xml`, `Logs/task2-baseline.log`.

### Naming rules

- RED result: `CardContentNaming` was absent. Unity emitted
  `CardContentNamingTests.cs(2,23): error CS0234` for the missing
  `FYP.CardContent.Editor` namespace.
- GREEN result: `total=8`, `passed=8`, `failed=0`.
- Files: `Logs/task2-red-naming.log`, `Logs/task2-green-naming.xml`.

### Addressables group configuration

- The first RED exposed a test-framework compatibility mistake
  (`Assert.Multiple` is unavailable in this NUnit version). The test was fixed
  before any production implementation and rerun.
- Valid RED result: only `CardContentGroupConfigurator` was absent; Unity emitted
  `error CS0103` at every configurator call.
- GREEN result: `total=12`, `passed=12`, `failed=0`.
- The idempotence test runs configuration twice against a temporary persisted
  `AddressableAssetSettings`, compares group/entry/label/address snapshots, and
  compares every serialized `.asset` byte after the first and second runs.
- The fixture also verifies `PackTogether`, `Remote.BuildPath`,
  `Remote.LoadPath`, the `ua-card-images` label, JSON `ImageUrl` consistency,
  and the not-yet-migrated SourceRoot path.
- Files: `Logs/task2-red-groups-valid.log`, `Logs/task2-green-groups.xml`.

### Source ZIPs and index

- RED result: `CardSourceIndex`, `CardSourceArchive`, and
  `CardSourceArchiveTool` were absent (`CS0246`/`CS0103`).
- The first GREEN compile found one Unity 6 API ambiguity between
  `System.IO.Compression.CompressionLevel` and `UnityEngine.CompressionLevel`;
  the production reference was fully qualified and the unchanged tests reran.
- GREEN result: `total=19`, `passed=19`, `failed=0`.
- Seven archive/index test cases verify:
  - byte-identical ZIP output across two independent pack runs;
  - sorted prefixes and sorted forward-slash ZIP entries;
  - lowercase SHA-256 values matching the ZIP bytes;
  - full nested-file restore with byte equality;
  - SHA-256 mismatch rejection before target creation;
  - rejection of `../escaped.png`, `/absolute.png`, and `C:/absolute.png`
    before target creation;
  - the committed schema-v1 index is valid and empty.
- Files: `Logs/task2-red-archives.log`, `Logs/task2-green-archives.xml`.

### Importer and ignore rules

- RED result: `CardContentNaming.IsCardImageAssetPath` was absent (`CS0117`),
  and all three `git check-ignore --no-index` probes returned `ignored=False`.
- GREEN result: `total=23`, `passed=23`, `failed=0`; each ignore probe reported
  the exact new `.gitignore` rule.
- A self-review found that the first helper version narrowed the old importer
  root too far. A new sleeve regression test produced the expected RED:
  `total=24`, `passed=23`, `failed=1`, expected `True` but got `False` for
  `Assets/Resources/UA-Cards/sleeve/default.png`. Restoring the legacy
  `Assets/Resources/UA-Cards` root produced the final GREEN below.
- Files: `Logs/task2-red-importer.log`, `Logs/task2-green-importer.xml`,
  `Logs/task2-red-importer-legacy.xml`.

### Final fresh verification

```text
Logs/task2-final-editmode.xml
total=24 passed=24 failed=0 skipped=0 result=Passed duration=4.6940806
Test run completed. Exiting with code 0 (Ok). Run completed.
```

The Unity log also contains the host licensing message
`Access token is unavailable; failed to update`; it did not prevent compilation
or Test Runner completion.

## Files in the commit

- `.gitignore`
- `Assets/CardContent/Editor/CardContentNaming.cs` and `.meta`
- `Assets/CardContent/Editor/CardContentGroupConfigurator.cs` and `.meta`
- `Assets/CardContent/Editor/CardSourceArchiveTool.cs` and `.meta`
- `Assets/CardContent/Editor/card-source-index.json` and `.meta`
- `Assets/CardContent/Tests/EditMode/CardContentNamingTests.cs` and `.meta`
- `Assets/CardContent/Tests/EditMode/CardSourceIndexTests.cs` and `.meta`
- `Assets/CardContent/Tests/EditMode/FYP.CardContent.EditModeTests.asmdef`
- `Assets/Editor/Cardtextureimporter.cs`

## Self-check

- `git diff --cached --check` before commit: exit `0`.
- Staged file count before commit: 15; protected staged file count: 0.
- Hand-authored JSON and both affected asmdefs parse successfully.
- `card-source-index.json` is exactly a legal schema-v1 empty index; it contains
  no sample URL or fake SHA.
- Temporary AssetDatabase fixture directory is absent after tests.
- `Assets/RemoteContent/UA-Cards/images` remains absent; no real PNG was copied,
  moved, deleted, or committed.
- `CardContentPublish` and `ServerData` output were not created or committed.
- Existing protected changes under `.superpowers/sdd`, the UA battle scene, and
  `Assets/_Recovery/0 (4).*` were not staged or committed.
- Unity-generated `ua-eva-network-impl.slnx` test-run changes were restored.
- The legacy importer file's existing GB18030 encoding was preserved after the
  `apply_patch` logic edit.

## Concerns and deferred validation

- The current legacy directory contains 9,438 PNG plus 9,438 `.meta` files and
  has no Task 2 diff. The Task 10 plan expects 9,439 PNG, so Task 10 must resolve
  that pre-existing one-file discrepancy before publishing.
- Real 9,439-image address coverage, actual release ZIP creation, public URL
  download, and full source restore remain intentionally deferred to Task 10.
- `Tools/Card Content/Pack Source Archives` requires
  `FYP_CARD_SOURCE_RELEASE_BASE_URL` once SourceRoot exists, preventing the tool
  from writing placeholder or mutable URLs into the tracked index.

## Post-implementation review fixes

The Task 2 review was fixed in commit
`b9b83e6543875dbab65c126dfafe6c992e761af7` without entering Task 3. All Unity
review runs used Unity 6000.3.9f1, `-batchmode -nographics`, the EditMode
platform, and the `FYP.CardContent.EditModeTests` assembly.

### RED evidence

- Plan-first Addressables validation: `Logs/task2-review-red-config-plan.xml`
  reported `total=27`, `passed=23`, `failed=4`. The failures covered recursive
  nested PNG discovery, duplicate nested addresses, existing-entry address
  conflicts, and mutation before invalid JSON rejection.
- Restore safety: `Logs/task2-review-red-restore-safety.xml` reported
  `total=40`, `passed=30`, `failed=10`. The failures covered global normalized
  duplicate/file-directory conflicts, source/ancestor junction rejection,
  private archive copies, and case-insensitive index uniqueness.
- Transactional publish API: `Logs/task2-review-red-restore-rollback.log`
  contained the expected `CS1501` because the injectable four-argument
  `Restore` overload did not yet exist.
- Remote profile-variable preflight: after correcting the test to use the
  installed Addressables API, `Logs/task2-review-red-config-profile.xml`
  reported `total=9`, `passed=7`, `failed=2`; both cases failed because no
  exception was thrown for a missing `Remote.BuildPath` or `Remote.LoadPath`.

The focused command shape was:

```powershell
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' `
  -batchmode -nographics -projectPath (Get-Location) `
  -runTests -testPlatform EditMode `
  -testResults (Join-Path (Get-Location) '<review-result>.xml') `
  -logFile (Join-Path (Get-Location) '<review-log>.log') `
  -assemblyNames FYP.CardContent.EditModeTests `
  -testFilter FYP.CardContent.Tests.EditMode.CardContentGroupConfiguratorTests
```

The restore-focused RED/GREEN runs used the same command without the fixture
filter so the complete Task 2 assembly exercised the Windows junction and
rollback cases.

### GREEN and final evidence

- `Logs/task2-review-green-config-plan.xml`: `27/27` passed.
- `Logs/task2-review-green-restore-safety.xml`: `41/41` passed.
- `Logs/task2-review-green-config-profile.xml`: `9/9` focused configurator
  tests passed.
- Fresh final run `Logs/task2-review-final-editmode.xml`: `total=43`,
  `passed=43`, `failed=0`, `skipped=0`, duration `8.0814804` seconds.

The fixes now validate the entire Addressables plan (including both remote
profile variables) before mutation, recursively plan PNGs, reject duplicate or
already-owned addresses, privately copy and exclusively hash/extract archives,
globally canonicalize ZIP targets, reject index aliases and reparse paths,
stage extraction, and roll back an existing source root after publish failure.
Download files remain owned by the menu-level `finally`, and request-result
failures delete their partial file before throwing.

### Review self-check

- `git diff --cached --check`: exit `0`.
- Staged file count: 4, exactly the two Task 2 Editor files and two EditMode
  test files; protected staged file count: 0.
- `Assets/__CardContentGroupConfiguratorTests` is absent.
- The shared `FYP-CardSourceIndexTests` temp container has 0 children.
- Restore work directory count is 0.
- Unity-generated `ua-eva-network-impl.slnx` was restored.
- Existing `.superpowers/sdd/*`, UA battle scene, and recovery-file changes
  remain unstaged and untouched.

The final read-only review found no Critical issue and confirmed the requested
security and plan-first coverage. It noted that preserving Unity image `.meta`
GUIDs across a future real-image restore/configure workflow needs explicit
migration design; real-image restore and publication remain deferred as stated
above rather than expanding this Task 2 review fix. The reviewer also noted
that an exception thrown inside UnityWebRequest setup/polling before
`DownloadArchive` returns could bypass the menu-owned path list; the tested
non-success request result and all successfully returned download paths are
cleaned, while a fully injectable request seam is deferred rather than added
after the Task 2 scope cutoff.
