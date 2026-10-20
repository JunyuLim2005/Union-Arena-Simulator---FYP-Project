# Task 6 implementation report

Status: implementation and verification complete; only the two explicitly allowed pre-existing PlayMode scene assertions remain.
Base commit: `5a2f070b` on `animation-branch`.
Task commit: `9d8e5434` — `feat: resume interrupted card bundle downloads`.
Requirement source: `.superpowers/sdd/task-6-brief.md` only.

## Implementation

- Added `ResumableBundleDownload` with an injectable `BundleRangeRequest` and production UnityWebRequest transport.
- Uses `<Name>.<Sha256>.part`, resumes by existing byte count, validates exact Content-Range, and falls back once to offset zero when a successful ranged request receives HTTP 200.
- Valid completed parts bypass HTTP; successful downloads require exact manifest size and SHA-256. Invalid parts are deleted before integrity failure.
- Cancelled/failed transfers retain newly received bytes only for valid 206 ranges; otherwise their appended bytes are truncated to the original length.
- Unity uses GET, Range only for nonzero offsets, append-aware DownloadHandlerFile and `removeFileOnAbort = false`; progress includes the existing offset. Response status/range are read before request disposal.
- Backend preserves CachedAssetBundle identity and metadata checks, imports the validated part, checks Caching.IsVersionCached, and deletes only after registration. Failed imports retain validated parts. Existing cache hits report full progress without touching stale parts. Old `*.tmp` sweep never targets `*.part`.
- Backend tracks deterministic active paths to prevent simultaneous writers from corrupting the same part.

## Task files

1. `Assets/CardContent/Runtime/Backend/ResumableBundleDownload.cs` (new)
2. `Assets/CardContent/Runtime/Backend/ResumableBundleDownload.cs.meta` (new; required GUID `32fae12610f34dd2be6d334216d874bd`)
3. `Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs`
4. `Assets/CardContent/Tests/EditMode/ResumableBundleDownloadTests.cs` (new)
5. `Assets/CardContent/Tests/EditMode/ResumableBundleDownloadTests.cs.meta` (new; required GUID `9a6156be46c54530bbf63e84ef079cd1`)
6. `Assets/CardContent/Tests/EditMode/CardContentBackendReviewTests.cs`
7. `Assets/CardContent/Tests/PlayMode/AddressablesCardContentBackendTests.cs`

This report is not part of the seven-file commit. No unrelated source files were edited intentionally; Unity test logs/results and generated test assets are produced by the mandated runner.

## TDD RED evidence

Tests were created before the production file. Command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode -AssemblyNames 'FYP.CardContent.EditModeTests'
```

The first sandboxed run stalled in licensing (`Logs/UnityTests-EditMode-20261018T183620443Z.log`). Its exact Unity PID 17244 was identified by command line and terminated; no user editor was stopped. An initial outside-sandbox attempt hit that process's project lock. Re-running outside the sandbox produced the intended RED:

`Logs/UnityTests-EditMode-20261018T183729965Z.log`:

```text
Assets\CardContent\Tests\EditMode\ResumableBundleDownloadTests.cs(170,39): error CS0246: The type or namespace name 'BundleRangeRequest' could not be found
Assets\CardContent\Tests\EditMode\ResumableBundleDownloadTests.cs(181,24): error CS0246: The type or namespace name 'BundleRangeRequest' could not be found
Scripts have compiler errors.
Application will terminate with return code 1
```

Expected cause: the resume downloader/transport types did not exist. The C# compiler stops at the missing delegate used in method signatures before resolving all method bodies. No tests ran during this compilation RED.

## Verification history

All Unity runs use `Tools/RunUnityTests.ps1`; successful startup runs require outside-sandbox access for Unity licensing.

- First implementation EditMode run: **333 total / 330 passed / 3 failed**, log `Logs/UnityTests-EditMode-20261018T184011999Z.log`. The 22 resume cases were 19 passed / 3 failed. Failures were `Interrupted_valid_206_retains_received_prefix(True)` and `Interrupted_response_without_valid_206_truncates_to_original_length(0,True)` / `(3,True)`: NUnit `ThrowsAsync<OperationCanceledException>` requires the exact runtime exception type, while async cancellation is observed as its subtype `TaskCanceledException`. Assertions changed to `CatchAsync<OperationCanceledException>`; cancellation/retained-byte expectations remain unchanged.
- First PlayMode implementation run: **48 total / 38 passed / 7 failed / 3 skipped**, log `Logs/UnityTests-PlayMode-20261018T184149533Z.log`. Five failures returned NetworkFailure with Curl 56 connection resets for large loopback bodies: `StageBundleAsync_DownloadsValidBundleIntoUnityCacheAndCleansTemp`, `StageBundleAsync_ReportsIntegrityFailureForWrongSizeShaOrHash`, `StageBundleAsync_ResumesPrefixWithRangeAndImportsIntoCache`, `StageBundleAsync_WhenAlreadyCached_DoesNotDownloadAgain`, and `StageBundleAsync_WhenServerIgnoresRange_RestartsOnce`. The other two are the documented CardDownloadView scene assertions below.
- A diagnostic assertion initially used the incorrect result property `Message`; log `Logs/UnityTests-PlayMode-20261018T184520920Z.log` records the resulting CS1061 compile failure. Corrected to `ErrorMessage` before continuing; this was not a feature failure.
- Controlled comparison run: **49 total / 40 passed / 6 failed / 3 skipped**, log `Logs/UnityTests-PlayMode-20261018T184548420Z.log`. Added `LoopbackLargeBundleCompletesWithExistingRequestHelper`: the pre-existing UnityWebRequestTask with DownloadHandlerFile also fails against the same 3,471,920-byte loopback response (`Failed to receive data`), with no server-side exception. Three backend cases (wrong-size, already-cached setup, ignored Range) still fail; normal download and valid 206 resume pass in this run. This isolates the intermittent large-body reset from the new state machine. Two known scene assertions remain.
- Half-close diagnostic: **49 total / 38 passed / 8 failed / 3 skipped**, log `Logs/UnityTests-PlayMode-20261018T184816494Z.log`. Calling `Socket.Shutdown(Send)` after writing, then waiting for the peer, did not solve the reset.
- Recovery diagnostic: **49 total / 40 passed / 6 failed / 3 skipped**, log `Logs/UnityTests-PlayMode-20261018T230207626Z.log`. The legacy-helper control passed this time, confirming intermittency; four large-response backend paths still failed in addition to the two known scene assertions.
- Standalone legacy-helper control, `Logs/Task6-loopback-diagnostic.xml`: **1 total / 0 passed / 1 failed**. The first independent server/request already failed, excluding contamination from previous tests. `request.timeout` was **0**. The server completed its 3,471,920-byte `NetworkStream.WriteAsync`, but the client downloaded and persisted only **3,459,840** bytes. The subsequent server receive observed the client's reset. This was not the fixture's 20-second Await assertion.
- A direct `Socket.SendAsync` diagnostic, `Logs/Task6-loopback-sendcounts.xml`: **1 total / 0 passed / 1 failed**. SendAsync reported one complete **3,471,920**-byte send, but the client persisted **3,467,960** bytes. Thus an unhandled short-send count was **not** the cause; that experiment was reverted.
- Keeping the response socket open until client EOF, without either Dispose or Shutdown immediately after writing, `Logs/Task6-loopback-no-shutdown.xml`: **1 total / 1 passed / 0 failed**, with three consecutive independent 3,471,920-byte downloads matching the fixture exactly.
- Initial complete recovery EditMode: **333 total / 333 passed / 0 failed**, log `Logs/UnityTests-EditMode-20261018T231017160Z.log`.
- Self-review boundary regression RED, `Logs/Task6-path-boundary-RED.xml`: **2 total / 0 passed / 2 failed**. Both malicious Name and Sha256 paths reached the fake transport before the guard existed. The fake deliberately throws before writing, so no file escaped the test directory.
- Initial boundary GREEN: **335 total / 335 passed / 0 failed**, resume fixture **24/24**, log `Logs/UnityTests-EditMode-20261018T231320090Z.log`.
- Complete fixture-fix PlayMode: **49 total / 44 passed / 2 failed / 3 skipped**, backend fixture **14/14**, log `Logs/UnityTests-PlayMode-20261018T231525735Z.log`. Only the two documented CardDownloadView scene-transition assertions remain.
- Follow-up alias regression RED, `Logs/Task6-path-alias-RED.xml`: **3 total / 2 passed / 1 failed**. Traversal paths were already rejected, but `sub/../cards.bundle` still reached transport. A basename-equality condition was added to the same guard, rejecting directory aliases rather than expanding backend support for them. Backend active-path registration retains its original path-combination behavior.
- **Final complete EditMode: 336 total / 336 passed / 0 failed / 0 skipped**, including **25/25** resume cases. Log: `Logs/UnityTests-EditMode-20261018T231939035Z.log`; results: `TestResults-EditMode.xml`; runner exit code **0**.
- **Final complete PlayMode: 49 total / 44 passed / 2 failed / 3 skipped**. The complete backend fixture is **14/14**, including three repeated legacy-helper large-body downloads, production 206 resume/cache import, ignored-Range restart, complete-part import without HTTP, valid-206 cancellation retention, stale-part preservation on cache hit, and failed-cache-import retention. Log: `Logs/UnityTests-PlayMode-20261018T232103480Z.log`; results: `TestResults-PlayMode.xml`; runner exit code **1** because the two documented scene assertions remain. No Task 6/backend failures remain.

## Loopback root cause and minimal fixture correction

The fixture ended the sending side immediately after a large asynchronous write. On this Unity Mono/Windows loopback path, completion of that write did not ensure that the HTTP client had consumed the queued tail: both direct disposal and explicit Shutdown(Send) produced truncated client bodies followed by Curl 56. The same failure occurred with the existing UnityWebRequestTask helper, independent of the resumable state machine. The diagnostics above locate the failure at response termination rather than manifest validation, HTTP timeout, or application retry policy; they do not claim to diagnose an underlying operating-system/runtime defect.

The minimal fix preserves the original NetworkStream writes and Content-Length, then reads until the client closes the connection before disposing the socket. Content-Length allows Unity's HTTP client to complete first. There is no fixed sleep, transport retry, reduced fixture body, or relaxed production integrity check. A retained legacy-helper regression downloads the entire large body three times. The backend tests independently exercise the production transport's normal, 206, ignored-Range, and cache-import paths.

## Self-review

- Checked the seven task source/metadata files against the brief. Required metadata GUIDs match exactly.
- Examined cancellation/error truncation, validated 206 retention, one restart on successful HTTP 200 at nonzero offset, exact size/SHA validation, completed-part reuse, cache registration before deletion, unchanged cache identity, and `.tmp`-only sweeping.
- Found and addressed a persistent-file boundary introduced by deterministic names: direct callers can construct records without going through manifest validation. The downloader requires a direct filename, canonicalizes the combined path, and requires its immediate parent to equal the canonical staging root before directory creation, requests, truncation, validation, or deletion. This is a boundary guard, not a general filename sanitizer. Name/Sha256 traversal and a directory alias have RED evidence above.
- Final source diff review found no remaining Task 6 correctness issues. `git diff --cached --check` passed, and an explicit comparison of staged names against the seven-file allowlist passed immediately before committing. Commit `9d8e5434` contains exactly those seven files (575 insertions, 83 deletions). The report, test results/logs, unrelated dirty files, and `PublicCardContentCatalogIntegrationTests.cs` were not staged. All seven task files match the committed versions after commit.
- Git initially refused staging because of an empty `.git/index.lock` dating from 18:40/18:41 UTC, before the recovery. Read-only inspection found no active git/git-remote-https/git-lfs process. The exact resolved zero-byte lock was removed after checking its path and size; the existing index/data were retained. Staging and commit then succeeded.

## Concerns

The final PlayMode suite is intentionally reported as partially failing, not green overall. Its only failures are the brief's two allowed pre-existing tests:

- `CardDownloadViewTests.ReadyResultLoadsNetworkBootstrapOnlyOnce(Ready)`
- `CardDownloadViewTests.ReadyResultLoadsNetworkBootstrapOnlyOnce(ReadyWithOldVersion)`

Both expect `UA Network Bootstrap` but observe `UA Main Menu`, unchanged from the recovery baseline. No view or scene files were changed for Task 6.

Three public-catalog integration cases are skipped because `FYP_CARD_CONTENT_PUBLIC_WINDOWS_CATALOG` is not set: `Active_catalog_data_location_loads_without_undefined_dependency`, `Anonymous_downloaded_file_catalog_loads_with_a_real_sprite_location`, and `Real_backend_downloads_activates_and_reloads_the_content_addressed_catalog_without_network`. Their source file was not edited or staged.

No remaining known Task 6 runtime concern. Verification used the local real AssetBundle/cache fixture and deterministic fake transport; public CDN coverage remains opt-in. The low-level reason Unity Mono/Windows discarded the queued response tail is not claimed beyond the proven fixture lifecycle boundary.
