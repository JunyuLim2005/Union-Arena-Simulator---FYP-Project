# Task 2 report: versioned card restriction snapshot

## Status

Implemented the offline JP restriction snapshot, strict snapshot loader, shared
validated deck-construction entry point, and build-verifier coverage.

Commit: `6381cf71 feat: load versioned card restriction rules`.

`CardUsageRestrictionPolicyTests.cs` remains a MatchCore-only test assembly.
The snapshot tests are in the existing editor verifier test assembly so they
can legitimately access `TextAsset`, `Resources`, and `EvaRedDeckLoader`
without broadening the MatchCore dependency boundary.

## TDD evidence

### RED

Exact command:

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Result: exit code 1, as expected before implementation. The runner log
`Logs\UnityTests-EditMode-20260916T133412214Z.log` records four CS0117
compiler errors at lines 37, 56, 66, and 76 of
`UANetworkBuildVerifierTests.cs`: `EvaRedDeckLoader` has no definition for
`LoadRestrictions`.

The first in-sandbox invocation and its one allowed retry were blocked before
compilation by Unity Licensing Client IPC. Their logs record
`Channel LicenseClient-Inori doesn't exist` and
`Timed-out after 60.00s, waiting for channel: "LicenseClient-Inori"`.
The observable RED above was then run outside that sandbox restriction.

### GREEN

Exact command:

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

Result: `TestResults-EditMode.xml` reports 698 total, 694 passed, 4 failed.
All six new snapshot cases passed:

- `OfficialSnapshotLoadsExpectedLimitsAndReleasedCard`
- `DuplicateRestrictionCardNumberIsRejected`
- `ProductionRestrictionSnapshotPassesStrictVerification`
- all three `InvalidSnapshotMetadataIsRejected` cases

The four remaining full-suite failures are unrelated pre-existing dirty-scene
or card-content invariants:

- `ProductionEva094And100EventsInvokeTheirTypedHandlers`
- `CurrentProjectPassesEveryCollectedInvariant` (Battle Zone has 0
  `UABattleRelativeLayout`)
- `LeftDetailPanelContainsVisibleScrollableEffectText`
- `BuilderRunsTwiceWithoutChangingBattleSceneAndWritesExactOrder`

The GREEN log is
`Logs\UnityTests-EditMode-20260916T134022833Z.log`.

## Implementation and self-review

- Added the exact six-entry `JP-2026-09-16` snapshot at the Resources path,
  intentionally excluding `EX08BT/SAO-2-029` so its default maximum remains 4.
- `LoadRestrictions` uses a private DTO and rejects missing/blank ruleset IDs,
  non-exact official HTTPS source URLs, non-ISO dates, null/invalid entries,
  missing or out-of-range caps, blank audit names, and duplicate normalized
  card numbers.
- `TryLoad` reuses `UACardCatalogAdapter`, `DeckValidator.Validate` with the
  supplied restrictions, and `EvaRedDeckCanonicalizer`; it leaves `deck` null
  when validation fails.
- The production verifier loads the same Resources `TextAsset` through the
  strict loader and requires all snapshot tests to be discoverable.
- The staged Task 2 source and JSON diff passed `git diff --cached --check`.
  Unity-generated `.meta` files contain Unity's standard blank YAML values,
  which `git diff --check` flags as trailing whitespace; they were left
  unmodified to preserve Unity serialization.

## Concerns

- The full EditMode suite is not all-green because of the four unrelated
  failures listed above; the Task 2 snapshot behavior and verifier path passed.
- Existing unrelated dirty workspace files, including `.plastic`, card catalog
  JSON, font asset, Recovery scene, `.superpowers` artifacts, `tmp`, docs,
  `FYP.slnx`, and `TestResults-EditMode.xml`, remain unstaged.

## Follow-up: production rarity suffix normalization

### RED

The first valid regression RED command was:

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

`Logs\UnityTests-EditMode-20260916T135516957Z.log` showed all seven
catalog-backed suffixed restriction cases, the real `R`/`R★` grouping case,
and the initial `U`/`R`/`SP` normalization cases fail because rarity suffixes
were not normalized. After the first minimal shared fix, the same command in
`Logs\UnityTests-EditMode-20260916T135730142Z.log` isolated two additional
RED regressions: `EX08BT/SAO-2-029C` remained suffixed, and a starred
`UA44BT/EVA-1-094C★` lost the catalog's unstarred `...094C` definition.
The explicit EX normalizer test was then added and verified RED in
`Logs\UnityTests-EditMode-20260916T140022935Z.log` before the final fixes.

### GREEN

Exact command:

```powershell
& 'C:\WINDOWS\System32\WindowsPowerShell\v1.0\powershell.exe' -NoProfile -ExecutionPolicy Bypass -File '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

`Logs\UnityTests-EditMode-20260916T140207092Z.log` and its XML report 711
total, 708 passed, 3 failed, and 0 skipped. The six active restrictions, the
released SAO default, `R`/`R★` grouping, snapshot `TryLoad` behavior, all
normalizer cases, and the starred-printing lookup regression all pass.

The remaining failures are unrelated existing catalog integration, dirty
Battle Zone verifier, and detail-layout tests.

### Implementation and self-review

- Follow-up commit: `b2b86d70 fix: normalize official card restriction numbers`.
- `CardNumber.Normalize` is the sole official-number normalizer. It removes
  only the actual catalog rarity suffixes (`C`, `U`, `R`, `SR`, `SP`, `UR`,
  `PR`, `OBC`, `PcC`) from strict `UA` or `EX` card-number shapes, after
  trimming `★`; arbitrary suffixes remain unchanged.
- `DeckValidator` retains catalog compatibility by looking up a trimmed,
  unstarred printing before trying the official normalized number. This does
  not introduce another official-number normalizer.
