using System;
using UnityEngine;

namespace FYP.CardContent
{
    internal sealed class CardContentRuntimeDependencies
    {
        internal CardContentRuntimeDependencies(
            ICardContentBackend backend,
            CardContentCoordinator coordinator)
            : this(backend, coordinator, new CardSpriteProvider())
        {
        }

        internal CardContentRuntimeDependencies(
            ICardContentBackend backend,
            CardContentCoordinator coordinator,
            CardSpriteProvider spriteProvider)
        {
            Backend = backend ?? throw new ArgumentNullException(nameof(backend));
            Coordinator = coordinator ??
                throw new ArgumentNullException(nameof(coordinator));
            SpriteProvider = spriteProvider ??
                throw new ArgumentNullException(nameof(spriteProvider));
        }

        internal ICardContentBackend Backend { get; }
        internal CardContentCoordinator Coordinator { get; }
        internal CardSpriteProvider SpriteProvider { get; }
    }

    internal sealed class CardContentRuntimeOwner : MonoBehaviour
    {
        private static CardContentRuntimeOwner instance;
        private ICardContentBackend backend;

        internal CardContentCoordinator Coordinator { get; private set; }
        internal CardSpriteProvider SpriteProvider { get; private set; }

        internal static CardContentRuntimeOwner GetOrCreate(
            Func<CardContentRuntimeDependencies> factory = null)
        {
            if (instance != null)
                return instance;

            CardContentRuntimeDependencies dependencies =
                (factory ?? CreateRuntimeDependencies)();
            var host = new GameObject("Card Content Runtime Owner");
            try
            {
                CardContentRuntimeOwner owner =
                    host.AddComponent<CardContentRuntimeOwner>();
                owner.backend = dependencies.Backend;
                owner.Coordinator = dependencies.Coordinator;
                owner.SpriteProvider = dependencies.SpriteProvider;
                instance = owner;
                DontDestroyOnLoad(host);
                return owner;
            }
            catch
            {
                dependencies.Backend.Dispose();
                Destroy(host);
                throw;
            }
        }

        private static CardContentRuntimeDependencies
            CreateRuntimeDependencies()
        {
            CardContentPaths paths = CardContentPaths.Resolve(
                Application.platform,
                Application.dataPath,
                Application.persistentDataPath);
            new CardContentStorageInitializer().Initialize(paths);

            var activeLocations = new ActiveCatalogLocationResolver();
            var backend = new AddressablesCardContentBackend(
                paths.StagingPath,
                UnityRuntimeEnvironment.NormalizePlatform(
                    Application.platform),
                new AddressablesCatalogLoader(),
                null,
                new ActiveCatalogArtifactStore(paths.CatalogsPath),
                new UnityCatalogBytesDownloader(),
                null,
                activeLocations);
            try
            {
                var coordinator = new CardContentCoordinator(
                    backend,
                    new ActiveContentStore(paths.ActiveVersionPath),
                    new ActiveManifestStore(paths.ActiveManifestPath),
                    new UnityRuntimeEnvironment(paths.RootPath));
                return new CardContentRuntimeDependencies(
                    backend,
                    coordinator,
                    new CardSpriteProvider(
                        new AddressableSpriteLoader(activeLocations),
                        CardSpriteProvider.DefaultIdleCapacity));
            }
            catch
            {
                backend.Dispose();
                throw;
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
            CardContentData.Clear();
            backend?.Dispose();
            backend = null;
            Coordinator = null;
            SpriteProvider?.Dispose();
            SpriteProvider = null;
        }
    }
}
