# Active Card Catalog Loading Design

## Goal

Make the Windows and Android players load card JSON and card art exclusively from the catalog that the card-content bootstrapper activated, even when the built-in Addressables catalog contains the same logical addresses with invalid `<undefined>` internal IDs.

This repair must preserve the existing Unity bundle cache under `D:\FYP\Cards` and must not force a second multi-gigabyte download.

## Root Cause

The backend successfully downloads and activates the immutable remote catalog, but `AddressableCardDataLoader` and `AddressableSpriteLoader` subsequently call `Addressables.LoadAssetAsync` with a string address. That performs a new global locator search. The built-in player locator can win that search and return `<undefined>\cards-*.bundle`, so JSON activation fails after all bundles have already downloaded.

## Architecture

Introduce one runtime-scoped active-catalog location resolver. `AddressablesCardContentBackend` owns catalog activation and updates this resolver only after a candidate catalog has successfully replaced the previous catalog. The card-data and sprite loaders receive the same resolver and ask the active `IResourceLocator` for an exact `IResourceLocation`; Addressables then loads that location directly instead of searching globally by string key.

`CardContentRuntimeOwner` owns the shared resolver and sprite provider. `CardArtBinder` obtains that provider from the runtime owner unless a test injects a provider. Catalog replacement and disposal clear or replace the resolver without touching Unity's on-disk cache.

## Error Handling

- No active locator or no matching location returns a content-not-found result for card JSON and a clear exception for card art.
- Candidate activation failure leaves the old locator active.
- Successful replacement retires the old locator and then publishes the new locator.
- Disposal clears the published locator before releasing the catalog.
- The download UI appends `CardContentResult.ErrorMessage` to its user-facing failure status so a future catalog error is diagnosable.

## Build Safety

An editor post-build guard scans built-in Addressables JSON catalogs in Windows player directories and Android APK entries. A literal `<undefined>` internal ID fails the player build. The guard is content-based and does not reject valid remote URLs or unrelated JSON files.

## Tests

- Resolver tests cover activation, replacement, conditional clearing, and exact-location lookup.
- Card-data loader test proves it loads the remote locator's concrete location rather than a competing global address.
- Sprite-loader test proves the same behavior for card art.
- Backend tests prove successful catalog activation publishes the locator, failed activation preserves the old one, and disposal clears it.
- Download presentation test proves real failure details are visible.
- Build-guard tests cover Windows and Android catalogs containing `<undefined>`.

## Out of Scope

This phase does not change bundle grouping, build Addressables content updates, change manifest lineage, or add `.part` downloads. Those follow as a separate implementation phase after the repaired Player is verified to reuse the existing cache.
