# Task 5 report: Add deck selection to the Network lobby

## STATUS

DONE_WITH_CONCERNS

Commit: `62fcc5e2b6bc6caeb9585f8429d81cfe67b5b4b9` — `feat: add validated deck selection to LAN lobby`

## RED evidence

Tests were added before production changes. The required Networking PlayMode command was run as:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

The first two sandboxed attempts could not reach compilation because Unity Licensing Client was denied access to `C:\Users\Inori\AppData\Local\Unity\config\production.json`. They were stopped only through their runner sessions. The same command was then run through approved elevated Windows PowerShell so Unity could read its existing license.

Expected RED: `Logs\UnityTests-PlayMode-20260922T023605520Z.log` failed compilation with return code 1. The only feature errors were:

- `Assets\Tests\PlayMode\UANetworkBootstrapTests.cs(333,24): error CS1061`: `UANetworkBootstrapUI` had no `ConfigureDecks`.
- `Assets\Tests\PlayMode\UANetworkBootstrapTests.cs(348,24): error CS1061`: `UANetworkBootstrapUI` had no `ConfigureDecks`.

Production implementation began only after this expected missing-binding failure.

## GREEN verification

Required Networking PlayMode command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

- Result: 384 total, 384 passed, 0 failed, 0 skipped.
- Result XML: `TestResults-PlayMode.xml`, start `2026-09-22 02:55:59Z`, end `2026-09-22 02:56:08Z`.
- Log: `Logs\UnityTests-PlayMode-20260922T025541160Z.log`.

Required full EditMode command:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform EditMode
```

- Result: 711 total, 709 passed, 2 failed, 0 skipped.
- Result XML: `TestResults-EditMode.xml`, start `2026-09-22 02:54:35Z`, end `2026-09-22 02:54:57Z`.
- Log: `Logs\UnityTests-EditMode-20260922T025420789Z.log`.
- Task 5 scene test `UANetworkSceneBuilderTests.BuilderRunsTwiceWithoutDuplicatesAndWritesExactSettings` passed. It verifies one TMP dropdown, one Back button, one runtime owner, one NetworkManager, one UnityTransport, one EventSystem, the required copy, the 1920 x 1080 scaler, and serialized deck/back/restriction bindings.
- The two full-suite failures are outside Task 5 and reproduce protected pre-existing dirty workspace state:
  - `UACardCatalogAdapterIntegrationTests.ProductionEva094And100EventsInvokeTheirTypedHandlers` throws at EVA-100 pending-effect access while `Assets/Resources/UA-Cards/ua_cards_unity.json` and its cloud counterpart contain unrelated, unstaged catalog expansion changes.
  - `UANetworkBuildVerifierTests.CurrentProjectPassesEveryCollectedInvariant` reports zero `UABattleRelativeLayout` components in the unrelated, unstaged dirty `Assets/Scenes/UA/UA Battle Zone.unity`; its invariant expects one.

The Network scene was generated only through:

```powershell
& '.\Tools\RunUnityEditor.ps1' -ExecuteMethod 'FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate'
```

## Changed files

- `Assets/Script/UANetworkBootstrapRuntimeOwner.cs`
- `Assets/Script/Network/Presentation/UANetworkBootstrapUI.cs`
- `Assets/Script/Editor/UANetworkSceneBuilder.cs`
- `Assets/Tests/PlayMode/UANetworkBootstrapTests.cs`
- `Assets/Script/Editor/Tests/UANetworkSceneBuilderTests.cs`
- `Assets/Scenes/UA/UA Network Bootstrap.unity`

Only these six files were staged and committed. `.plastic`, `.superpowers`, card catalog JSON, font assets, unrelated scenes, `FYP.slnx`, test result XML, Recovery, audits, and `tmp` remained unstaged.

## Self-review

- Presentation receives deck display names and `DeckSelectionResult` only; it never receives a filesystem path.
- `DeckSelectionResult` exposes validity, display status, and the opaque selected deck name.
- The runtime owner uses the production `UADeckFileStore`, loads the production restriction snapshot, validates local saved decks with `EvaRedDeckLoader.TryLoad`, and injects the same database/restriction validation for remote card IDs into `UANetworkRoomSession`.
- A valid deck creates or replaces the room session only before connection. Successful Host/Join locks deck, address, and port controls.
- Back unsubscribes scene events, disposes battle/room state, shuts down an active NetworkManager, clears the singleton, destroys the persistent runtime object, and requests `UA Main Menu`.
- The builder uses the exact B-style colors `#090D16`, `#101827`, `#172033`, `#C93636`, `#F8FAFC`, and `#94A3B8`, English sentence-case copy, and a 1920 x 1080 Canvas Scaler.
- The legacy serialized Eva Red asset reference remains bound but unused solely to preserve the existing project verifier contract; live deck selection and validation use the shared file store.

## Concerns

- Full EditMode is not globally green because of the two protected, unrelated dirty-file failures described above. Task 5's Editor test and all Networking PlayMode tests pass.
- The requested `UA Main Menu` scene is not present in the current repository/build settings. Back performs the required exact scene-load request, but runtime navigation cannot succeed until that scene is supplied by the navigation work.
- The UI Back binding is covered, but the runtime owner's disposal/singleton/network teardown sequence is not directly exercised by an automated owner-level lifecycle test because the target main-menu scene is absent.
- Unity-generated scene YAML contains blank serialized TMP names with trailing spaces; the scene was left exactly as produced and validated by the builder.

## Review-fix follow-up

### RED evidence

The required Networking PlayMode command was run before production changes:

```powershell
& '.\Tools\RunUnityTests.ps1' -Platform PlayMode -AssemblyNames 'FYP.UA.Networking.Tests'
```

- Initial compilation RED: `Logs\UnityTests-PlayMode-20260922T082616855Z.log` found missing `Unity.Netcode` and `Unity.Netcode.Transports.UTP` imports in the inherited tests. Only those test imports were added.
- True behavior RED: 387 total, 385 passed, 2 failed. `Logs\UnityTests-PlayMode-20260922T083409999Z.log` and `TestResults-PlayMode.xml` showed only the intended failures: raw `UADeckFileStore.TryRead` sharing-violation text reached `DeckSelectionResult`, and `UANetworkBootstrapRuntimeOwner` had no scene-load delegate seam for lifecycle testing. The production local/remote validation and disconnected-only replacement/disposal owner test passed after isolating its pre-existing static owner/card-database setup.

### GREEN evidence

The same required Networking PlayMode command passed after the minimal owner changes.

- Result: 387 total, 387 passed, 0 failed, 0 skipped.
- Result XML: `TestResults-PlayMode.xml`, start `2026-09-22 08:37:10Z`, end `2026-09-22 08:37:20Z`.
- Log: `Logs\UnityTests-PlayMode-20260922T083648635Z.log`.

### Review-fix changes

- `UANetworkBootstrapRuntimeOwner.SelectDeck` maps every local storage read failure to the path-free sentence-case status `Deck could not be loaded` before Presentation receives it.
- `UANetworkBootstrapRuntimeOwner` now uses a narrow internal `loadScene` delegate, allowing the owner-level test to prove room disposal, NetworkManager shutdown, singleton clearing, runtime-object destruction, and the exact `UA Main Menu` scene request without creating Task 6's scene.
- The focused PlayMode tests cover production local/remote deck validation, session replacement and disposal only while disconnected, and full Return-to-Main-Menu teardown.
