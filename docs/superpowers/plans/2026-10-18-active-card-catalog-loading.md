# Active Card Catalog Loading Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Spec:** `docs/superpowers/specs/2026-10-18-active-card-catalog-loading-design.md`

**Goal:** Make card JSON and sprites load from the currently activated remote catalog and reject Player builds containing `<undefined>` catalog locations.

**Architecture:** A runtime-scoped resolver publishes the active catalog's `IResourceLocator`. The backend updates it transactionally; data and sprite loaders resolve concrete `IResourceLocation` values and pass those to Addressables. A post-build catalog guard and more informative failure UI prevent recurrence and shorten diagnosis.

**Tech Stack:** Unity 6.0, Addressables, C#, NUnit EditMode/PlayMode tests.

## Global Constraints

- Do not delete or invalidate `D:\FYP\Cards` or Unity's existing bundle cache.
- Preserve all unrelated uncommitted files on `animation-branch`.
- Write a failing regression test before each production behavior change.
- Do not change bundle grouping, manifest schema, or publishing behavior in this phase.

---

### Task 1: Active Catalog Location Resolver

**Files:**
- Create: `Assets/CardContent/Runtime/Backend/ActiveCatalogLocationResolver.cs`
- Create: `Assets/CardContent/Runtime/Backend/ActiveCatalogLocationResolver.cs.meta`
- Create: `Assets/CardContent/Tests/EditMode/ActiveCatalogLocationResolverTests.cs`
- Create: `Assets/CardContent/Tests/EditMode/ActiveCatalogLocationResolverTests.cs.meta`

**Interfaces:**
- Produces: `IActiveCatalogLocationResolver.TryLocate(object, Type, out IResourceLocation)`, `Activate(IResourceLocator)`, and `Deactivate(IResourceLocator)`.
- Consumers: Tasks 2 and 3.

- [ ] Write tests proving exact-location lookup uses only the activated locator, replacement selects the new locator, and deactivating an old locator cannot clear a newer one.
- [ ] Run the focused EditMode tests and verify they fail because the resolver does not exist.
- [ ] Implement a lock-protected resolver that returns the first non-null location from the current locator.
- [ ] Run the focused tests and verify they pass.
- [ ] Commit only Task 1 files.

### Task 2: Load JSON and Sprites by Concrete Location

**Files:**
- Modify: `Assets/CardContent/Runtime/Data/AddressableCardDataLoader.cs`
- Modify: `Assets/CardContent/Runtime/Sprites/AddressableSpriteLoader.cs`
- Modify: `Assets/CardContent/Tests/EditMode/AddressableCardDataLoaderTests.cs`
- Modify: `Assets/CardContent/Tests/EditMode/AddressableSpriteLoaderTests.cs`

**Interfaces:**
- Consumes: `IActiveCatalogLocationResolver.TryLocate` from Task 1.
- Produces: loader constructors accepting the resolver and Addressables operation factories accepting `IResourceLocation`.
- Consumers: Task 3.

- [ ] Add card-data and sprite tests whose fake active locator supplies a concrete remote location and assert that exact object reaches the asset operation factory.
- [ ] Run both focused fixtures and verify the new tests fail against string-address loading.
- [ ] Replace global string-address lookup with resolver lookup plus `Addressables.LoadAssetAsync<T>(IResourceLocation)`.
- [ ] Run both fixtures and verify all tests pass.
- [ ] Commit only Task 2 files.

### Task 3: Wire Catalog Lifecycle and Shared Sprite Provider

**Files:**
- Modify: `Assets/CardContent/Runtime/Backend/AddressablesCardContentBackend.cs`
- Modify: `Assets/CardContent/Runtime/Bootstrap/CardContentRuntimeOwner.cs`
- Modify: `Assets/CardContent/Runtime/Sprites/CardArtBinder.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentBackendReviewTests.cs`
- Modify: `Assets/CardContent/Tests/PlayMode/CardContentRuntimeOwnerTests.cs`

**Interfaces:**
- Consumes: resolver-aware loaders from Task 2.
- Produces: one resolver shared by backend, card-data loader, and runtime-owner sprite provider.

- [ ] Add lifecycle tests proving success publishes the new locator, failed activation preserves the old locator, and disposal deactivates the current locator.
- [ ] Run the focused fixtures and verify the lifecycle assertions fail.
- [ ] Inject the resolver into the backend, update it after successful replacement, clear it on disposal, and expose the resolver-backed sprite provider through `CardContentRuntimeOwner`.
- [ ] Make `CardArtBinder` use the runtime owner's provider when no test provider is injected.
- [ ] Run the focused fixtures and verify all tests pass.
- [ ] Commit only Task 3 files.

### Task 4: Error Detail and Player Catalog Guard

**Files:**
- Modify: `Assets/CardContent/Runtime/UI/CardDownloadView.cs`
- Modify: `Assets/CardContent/Tests/PlayMode/CardDownloadViewTests.cs`
- Create: `Assets/CardContent/Editor/CardContentPlayerCatalogGuard.cs`
- Create: `Assets/CardContent/Editor/CardContentPlayerCatalogGuard.cs.meta`
- Create: `Assets/CardContent/Tests/EditMode/CardContentPlayerCatalogGuardTests.cs`
- Create: `Assets/CardContent/Tests/EditMode/CardContentPlayerCatalogGuardTests.cs.meta`

**Interfaces:**
- Produces: visible `CardContentResult.ErrorMessage` on failure and an `IPostprocessBuildWithReport` guard for Windows/Android built-in catalog JSON.

- [ ] Add presentation tests for the exact failure detail and guard tests for Windows directory and Android APK catalog entries.
- [ ] Run the focused fixtures and verify they fail before implementation.
- [ ] Append nonblank failure details to the status text and implement the post-build catalog scan.
- [ ] Run focused tests, then the full `FYP.CardContent.EditModeTests` and `FYP.CardContent.PlayModeTests` suites.
- [ ] Commit only Task 4 files.

## Review Focus

- Confirm no loader falls back to a global string-address search after remote catalog activation.
- Confirm failed or superseded catalog activation cannot publish its locator.
- Confirm resolver lifetime never clears a newer locator when an older handle is retired.
- Confirm the build guard scans packaged built-in catalogs without scanning remote release payloads.
- Confirm no code path clears Unity's bundle cache or `D:\FYP\Cards`.
