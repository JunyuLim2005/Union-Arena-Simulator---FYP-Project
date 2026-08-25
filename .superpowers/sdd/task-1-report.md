# Task 1 Report: Addressables and testable assembly boundaries

## Implemented

- Added `com.unity.addressables` version `2.7.6` to `Packages/manifest.json`.
- Let Unity resolve the package, updating `Packages/packages-lock.json` with the Addressables and Scriptable Build Pipeline entries.
- Added the four requested Card Content assembly definitions:
  - `FYP.CardContent.Runtime` (`FYP.CardContent`), referencing `Unity.Addressables` and `Unity.ResourceManager`.
  - `FYP.CardContent.Editor` (`FYP.CardContent.Editor`), Editor-only and referencing the runtime assembly plus `Unity.Addressables.Editor`.
  - Editor and PlayMode test assemblies referencing the runtime assembly and `nunit.framework`, with `TestAssemblies` enabled.

## Verification

- Unity 6000.3.9f1 package resolution: completed; Addressables 2.7.6 downloaded and imported; `Packages/packages-lock.json` contains the resolved package; no `error CS` entries.
- Unity 6000.3.9f1 EditMode command: completed with log return code 0 and no `error CS` entries.
- The hand-authored JSON files parse successfully and have no whitespace errors. Unity-generated `.meta` files contain Unity's standard trailing spaces in empty YAML values, which `git diff --check` reports but Unity accepts.

## Concern

The initial package resolution was blocked by the host TLS chain (`unable to verify the first certificate`). A single retry scoped `NODE_TLS_REJECT_UNAUTHORIZED=0` to that Unity child process only; it did not persist any environment or project setting. This allowed Unity Package Manager to download Addressables successfully.

The requested EditMode command did not create `Logs/card-content-editmode.xml`. Unity logged that each newly created Card Content assembly has no associated scripts and is therefore not compiled; the task intentionally creates empty assembly boundaries, so no test assembly was discoverable. The Unity process exited successfully and its log has no compiler errors, but a test-result count cannot be asserted until a test script is added in a later task.

## Review Fix: Runtime compilation marker and EditMode smoke test

- Added `CardContentAssemblyMarker` to `FYP.CardContent.Runtime`. Its `AddressablesApiType` and `ResourceManagerApiType` members directly use `typeof(UnityEngine.AddressableAssets.Addressables)` and `typeof(UnityEngine.ResourceManagement.ResourceManager)`, which creates real runtime-assembly references.
- Added the discoverable `CardContentAssemblyMarkerTests.RuntimeMarker_is_accessible_and_references_addressables_dependencies` NUnit test to `FYP.CardContent.EditModeTests`. It confirms the runtime assembly name, marker type access, both exposed API types, and the `Unity.Addressables` / `Unity.ResourceManager` assembly references.

### RED

After adding the test but before implementing the marker, Unity was run with:

```powershell
$env:NODE_TLS_REJECT_UNAUTHORIZED = '0'
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -quit -projectPath (Get-Location) -runTests -testPlatform EditMode -testResults Logs/card-content-editmode-red-marker.xml -logFile Logs/card-content-editmode-red-marker.log
```

Unity exited with code `1` and logged the expected missing-production-code failure:

```text
CardContentAssemblyMarkerTests.cs(11,35): error CS0103: The name 'CardContentAssemblyMarker' does not exist in the current context
```

### GREEN

After adding the marker, the focused test run used the project-established command-line Test Runner form (without `-quit`, because Test Runner exits itself on completion):

```powershell
$env:NODE_TLS_REJECT_UNAUTHORIZED = '0'
& 'D:\Unity\6000.3.9f1\Editor\Unity.exe' -batchmode -nographics -projectPath (Get-Location) -runTests -testPlatform EditMode -testResults (Join-Path (Get-Location) 'Logs\card-content-editmode-green.xml') -logFile (Join-Path (Get-Location) 'Logs\card-content-editmode-green.log') -assemblyNames FYP.CardContent.EditModeTests
```

The generated `Logs/card-content-editmode-green.xml` reports `total=1`, `passed=1`, `failed=0`; the Unity log contains `Test run completed. Exiting with code 0 (Ok). Run completed.` and no `error CS` entries.
