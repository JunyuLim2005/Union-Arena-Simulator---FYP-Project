# Task 3 Report: Shared Deck Storage and Save Validation

## Scope

- Added `UADeckFileStore` for the fixed UA editor and player deck folders.
- Routed `BaseDeckManager` persistence and `UADeckBuilderUI` folder lookup through the shared store.
- Added `UADeckManager.TryCreateDefinition` and validation-before-save using the packaged official restriction snapshot.
- Added PlayMode coverage for JSON-only ordinal name sorting and a restricted deck save that leaves no file behind.

## RED evidence

Controller ran the required escalated command before any production implementation:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

Result: 356 total, 354 passed, 2 failed. The only failures were the two new Task 3 tests:

- `DeckNamesAreJsonOnlyAndOrdinallySorted`
- `RestrictedDeckIsNotWrittenOrOverwritten`

Both failed for the expected reason: `UADeckFileStore` was absent.
The command log was `Logs\UnityTests-PlayMode-20260916T141008042Z.log`.

## GREEN evidence

Controller reran the same required escalated command after implementation.

Result: `Unity PlayMode tests passed: 356`. `TestResults-PlayMode.xml` records 356 total, 356 passed, 0 failed, at `2026-09-16 14:16:45Z` through `14:16:54Z`.
The command log was `Logs\UnityTests-PlayMode-20260916T141621011Z.log`.

## Files

- `Assets/Script/CardTemplate&Database/Base/UADeckFileStore.cs`
- `Assets/Script/CardTemplate&Database/Base/UADeckFileStore.cs.meta`
- `Assets/Script/CardTemplate&Database/Base/BaseDeckManager.cs`
- `Assets/Script/CardTemplate&Database/UA/UADeckManager.cs`
- `Assets/Script/CardTemplate&Database/UA/UADeckBuilderUI.cs`
- `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`

## Self-review

- `ResolveFolder` uses exactly `Assets/Decks/UA` in the Editor and `Application.persistentDataPath/Decks/UA` in players.
- The store checks blank, rooted, separator-containing, and invalid-filename names before combining a file path; read, write, and delete all use that guard.
- Enumeration is direct-folder JSON-only discovery with deterministic ordinal case-insensitive ordering.
- `DeckSaveData` is serialized with its existing Newtonsoft JSON shape.
- `UADeckManager.SaveDeck` loads the packaged restriction snapshot and calls `EvaRedDeckLoader.TryLoad` before delegating to the physical write.
- Restriction failures report the normalized card number, actual copies, and cap in sentence-case English.
- The restricted-save test asserts no `Illegal.json` is created in its temporary override folder.

## Concerns

- None for Task 3. Existing unrelated dirty/generated files were neither edited intentionally nor staged.

## Follow-up review

- RED was rerun after adding the review coverage: 358 total, 354 passed, and 4 failed. The four failures were the new private-override/separator/restricted-save cases, which correctly exposed the still-public `FolderOverrideForTests` field. The command log was `Logs\\UnityTests-PlayMode-20260916T183025934Z.log`.
- The minimum production fix made `FolderOverrideForTests` private and rejects both literal `/` and `\\` before path combination on every platform.
- The restricted-save test now invokes `TryCreateDefinition` with an official-policy equivalent, checks the null definition and exact normalized card/count/cap message, then verifies a pre-existing `Illegal.json` sentinel is unchanged after the rejected save.
- GREEN passed with the exact Networking PlayMode command: 358 total, 358 passed, 0 failed. `TestResults-PlayMode.xml` records the pass from `2026-09-16 18:34:30Z` through `18:34:41Z`; the command log was `Logs\\UnityTests-PlayMode-20260916T183405053Z.log`.
- Self-review found no remaining Task 3 concerns. The follow-up stages only the two changed Task 3 source/test files; unrelated dirty/generated files remain unstaged.
