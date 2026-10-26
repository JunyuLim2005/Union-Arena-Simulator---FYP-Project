# Card Art Loading Performance Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Reuse bootstrapped bundle cache entries and recently displayed Sprites so card art appears without redundant download or decode work.

**Architecture:** Align cache identity in the generated catalog, then add a generation-aware bounded idle LRU around the existing coalescing Sprite provider. Keep UI changes to a same-binding no-op.

**Tech Stack:** Unity 6, C#, Addressables, NUnit EditMode/PlayMode tests

**Spec:** `docs/superpowers/specs/2026-10-26-card-art-loading-performance-design.md`

## Global Constraints

- Work on `animation-branch` in the isolated worktree.
- Do not alter or delete installed content under `D:\FYP\Cards` or Unity caches.
- Do not run a real crawl, Addressables publication, or GitHub Release.
- Preserve unrelated working-tree changes.
- Use a production idle Sprite capacity of exactly 128.

## Review Focus

- A tokenized non-bundle internal ID must remain tokenized after catalog rewriting.
- An inherited schema-v2 bundle must receive the manifest `Name` as its Addressables cache identity.
- Failed or cancelled Sprite loads must never enter the idle cache.
- Catalog changes must invalidate idle Sprites before the next acquisition.
- Same-address rebinding after failure must retry rather than becoming a permanent no-op.

---

### Task 1: Align published catalog and bootstrap cache identities

**Files:**
- Modify: `Assets/CardContent/Editor/CardContentCatalogRewriter.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardContentManifestBuilderTests.cs`

**Interfaces:**
- Consumes: `CardContentCatalogRewriteResult.Plans` and `CardBundleRecord.Name/Url`.
- Produces: a catalog where each planned remote bundle location has `AssetBundleRequestOptions.BundleName == CardBundleRecord.Name`.

- [ ] Add a failing EditMode test using a serialized `ContentCatalogData` with a remote bundle entry and a tokenized non-bundle entry.
- [ ] Run the focused EditMode test and confirm it fails because `BundleName` still has the build-time source name.
- [ ] Add the smallest catalog-entry round-trip that rewrites bundle cache names, preserves unresolved internal IDs, and fails unless every plan matches exactly once.
- [ ] Run the focused tests and the CardContent EditMode suite.
- [ ] Commit the task.

### Task 2: Add generation-aware bounded Sprite reuse

**Files:**
- Modify: `Assets/CardContent/Runtime/Backend/ActiveCatalogLocationResolver.cs`
- Modify: `Assets/CardContent/Runtime/Sprites/AddressableSpriteLoader.cs`
- Modify: `Assets/CardContent/Runtime/Sprites/CardSpriteProvider.cs`
- Modify: `Assets/CardContent/Runtime/Bootstrap/CardContentRuntimeOwner.cs`
- Modify: `Assets/CardContent/Tests/EditMode/ActiveCatalogLocationResolverTests.cs`
- Modify: `Assets/CardContent/Tests/EditMode/CardSpriteProviderTests.cs`

**Interfaces:**
- Produces: `ActiveCatalogLocationResolver.Version`, `AddressableSpriteLoader.CacheVersion`, and `CardSpriteProvider(loader, idleCapacity)` with LRU semantics.
- Production owner constructs the provider with capacity 128.

- [ ] Add failing tests for locator generation, same-address reuse, LRU eviction, and generation invalidation.
- [ ] Run focused tests and confirm the expected reload/release assertions fail.
- [ ] Implement the minimal generation counter and idle LRU; keep injected-loader default capacity zero.
- [ ] Configure production capacity to 128.
- [ ] Run the focused tests and CardContent EditMode suite.
- [ ] Commit the task.

### Task 3: Reuse identical UI bindings

**Files:**
- Modify: `Assets/CardContent/Runtime/Sprites/CardArtBinder.cs`
- Modify: `Assets/CardContent/Tests/PlayMode/CardArtBinderTests.cs`

**Interfaces:**
- Consumes: existing binder request/lease state.
- Produces: `Bind(Image, string)` no-ops only for the same Image/address while a request or lease is valid.

- [ ] Add failing PlayMode tests for identical loaded and in-flight bindings.
- [ ] Run the focused PlayMode tests and confirm they fail through an extra load, release, or placeholder reset.
- [ ] Add the minimal guarded early return while retaining retries after failure.
- [ ] Run focused tests and the CardContent PlayMode suite.
- [ ] Commit the task.

### Task 4: Whole-branch verification

**Files:**
- Verify only.

**Interfaces:**
- Consumes: Tasks 1-3.
- Produces: test evidence and a review-ready branch.

- [ ] Run CardContent EditMode tests.
- [ ] Run CardContent PlayMode tests and distinguish known unrelated failures from regressions.
- [ ] Inspect the diff against the starting `animation-branch` revision.
- [ ] Request one whole-branch code review and fix any Critical or Important findings test-first.
