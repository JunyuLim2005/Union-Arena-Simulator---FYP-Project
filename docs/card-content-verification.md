# Card content verification record

## Source recovery and public catalog

The legacy source count is 9,438 PNG plus 9,438 `.png.meta` files, not the
planned 9,439. No source art moved in this slice. The ignored provisional
`cards-v2026.08.24.1` recovery package has 110 ZIPs and a schema-v2 index for
all 9,438 PNG/.meta pairs (1.699 GiB). Restricted restore compared 18,876
files with zero missing/extra files, SHA-256 mismatches, or GUID mismatches;
`Logs/task10-migration-restore-green.xml` is 25 passed, 0 failed. This is
local recovery evidence, not proof of a public source-archive release.

`Logs/task10-public-catalog-playmode.xml` is 2 passed, 0 failed. An anonymous
public Windows catalog supplied a real Sprite address, its HTTP catalog bytes
were hash-verified and stored as `da12c67dff61f8d5973eb6ad3afff8ef.json`, and
a new backend reloaded them with `file:` and `networkCalls=0`. The actual
catalog address is `images/EX01BT_HTR-1-030C★` (and `images/...` generally),
not the requested `cards/...` contract. Consumers must use `images/...` unless
a separately verified release changes the contract.

## Player audits

| Target | Result | Evidence |
| --- | --- | --- |
| Windows development player | Passed | `Build/CardContentVerification/Windows/CardContentVerification.exe` exists. `Reports/windows-build-audit.json` has `BuildResult: Succeeded`, `ForbiddenEntries: []`. |
| Android development player | Failed/blocker | `Reports/android-build-audit.json`: failed, 2 errors, 14 warnings, `ForbiddenEntries: []`; expected APK is absent. |

The Windows audit contains no legacy `UA-Cards/images`, ignored
`RemoteContent/UA-Cards/images`, or local `cards-*.bundle` path. Android
reached the same clean forbidden-entry audit but no APK exists, so it cannot
establish a shippable player.

Android stopped at generated Gradle `build.gradle` line 6 because it could not
resolve plugin marker `com.android.application:com.android.application.gradle.plugin:8.10.0` from Plugin Portal, Google, or Maven Central. Generated settings correctly include `google()`; there were no offline/proxy environment flags or user Gradle override. The authorized direct bundled-Gradle retries (`Logs/task10-android-gradle-diagnosis.log` and `Logs/task10-android-gradle-debug.log`) make HTTPS GET attempts to all three repositories, then each connection ends during TLS handshake before an HTTP response or cache write. The bundled JDK receives a `*.google.com` certificate issued by `Norton Web/Mail Shield Root`, which is absent from its `cacerts`; a read-only bundled-JDK HTTPS request fails with `SSLHandshakeException: PKIX path building failed`. This is the external dependency-resolution blocker, not a forbidden-content finding. No Gradle version, repository, proxy, trust-store, global setting, or production code was changed.

## Automated fault matrix

These are automated tests, not manual player/device observations.

| Scenario | Actual automated result | Expected state/recovery | Evidence |
| --- | --- | --- | --- |
| First install offline | Manifest failure is a first-install failure and clears invalid snapshot | Never claim ready without valid installed content | `first install manifest fails`, `task10-fault-coordinator-editmode.xml` |
| Download cancellation / simulated kill | Slow request returns `Cancelled`; temp files removed | Retryable cleanup; no stale transaction | `StageBundleAsync_AbortsSlowRequestOnCancellationAndCleansTemp`, `task10-fault-backend-playmode.xml` |
| Bundle 404 | `NetworkFailure`; temp files removed | Retryable network failure | `StageBundleAsync_ReportsNetworkFailureFor404AndCleansTemp`, backend log/XML |
| Wrong size/SHA/hash | `IntegrityFailure` for malformed records; no temp file | Reject and do not cache untrusted bundle | `StageBundleAsync_ReportsIntegrityFailureForWrongSizeShaOrHash`, backend log/XML |
| Update failure with old cache | Old version used only after complete old catalog loaded | Existing complete content stays ready | old-install/fallback cases, coordinator log/XML |
| Mobile-data consent | Carrier data enters consent state | Wait for consent before download | `carrier data awaits consent`, coordinator log/XML |
| Insufficient space | `InsufficientSpace`; old complete version retained | No eviction of ready old version | space/headroom cases, coordinator log/XML |
| Cleared/invalid cache | Orphaned, mismatched, and incomplete snapshots cleared | Do not offer invalid fallback | snapshot-clearing cases, coordinator log/XML |

Fresh focused results: `task10-fault-coordinator-editmode.xml` 32/32;
`task10-fault-backend-playmode.xml` 9/9;
`task10-player-verifier-final.xml` 1/1; all have zero failures.

## Manual scenarios not performed

No physical Android-device/player run was performed: no live offline first
launch, process kill during a real download, mobile-data confirmation, disk
exhaustion, or user cache clear. Android manual verification remains blocked
until Gradle can produce an APK. These must be recorded separately.
