# Card Art Loading Performance Design

## Goal

Make already-downloaded card art appear quickly and prevent the same bundle or Sprite from being loaded again during ordinary browsing.

## Scope

This change has three parts:

1. During catalog publication, rewrite every remote `AssetBundleRequestOptions.BundleName` to the exact manifest bundle `Name`. The bootstrapper and Addressables will then use the same Unity cache identity (`Name` + `Hash128`), so staging a bundle satisfies the later Sprite load.
2. Keep up to 128 unused Sprite handles in a least-recently-used cache. Active leases never count toward eviction. A catalog activation/deactivation generation change invalidates idle entries before the next acquisition, so an updated address cannot return old artwork.
3. When `CardArtBinder.Bind` receives the same `Image` and address while its request or lease is still valid, keep that work instead of resetting the placeholder and restarting the request.

No page prediction, background prefetch, bundle-download parallelism, texture import changes, real Addressables build, or GitHub publication is included. Those should be considered only after measuring this change.

## Catalog Data Flow

The publisher already maps each built remote bundle to an immutable release URL and manifest record. After that mapping, it will deserialize the Addressables catalog, reconstruct its entries without resolving tokenized internal IDs, update only remote bundle request options, and serialize the catalog again. Publication fails closed if a planned manifest bundle does not have exactly one matching bundle request-options entry.

Existing releases remain immutable. The cache-identity correction takes effect only in a newly built catalog and requires no manifest schema change.

## Runtime Sprite Cache

`CardSpriteProvider` continues to coalesce concurrent requests. Production construction uses an idle capacity of 128; tests and explicitly injected loaders retain capacity zero unless they request a cache. Releasing the last lease moves a successfully loaded entry into the idle LRU. Acquiring it again removes it from the idle list without another Addressables load. When capacity is exceeded, the least-recently-used idle handle is released.

`ActiveCatalogLocationResolver` increments a generation whenever its active locator changes. The production Sprite loader exposes that generation to the provider. Before each acquisition, the provider releases all idle entries if the generation changed. In-flight and leased entries remain valid until their owners release them, while new acquisitions resolve against the new catalog.

## Error Handling

- Failed and cancelled Sprite loads are never retained.
- A zero-capacity provider keeps the previous immediate-release behavior.
- Catalog rewrite rejects missing, duplicate, or non-bundle matches instead of publishing a catalog whose cache identity is uncertain.
- Rebinding after a previous load failure is still allowed because the no-op applies only while a request or lease exists.

## Verification

- EditMode catalog tests inspect the rewritten catalog and assert that bundle URL, manifest name, and `BundleName` agree while tokenized non-bundle IDs remain tokenized.
- EditMode provider tests prove cache reuse, LRU eviction, and catalog-generation invalidation.
- PlayMode binder tests prove loaded and in-flight same-address rebinds do not restart.
- Existing CardContent EditMode and PlayMode suites remain green except for already documented unrelated failures.
