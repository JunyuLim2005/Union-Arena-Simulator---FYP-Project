using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class FakeCardContentBackend : ICardContentBackend
    {
        private readonly Queue<CardContentBackendResult> loadResults = new Queue<CardContentBackendResult>();
        private readonly Queue<CardContentBackendResult<CardContentManifest>> manifestResults = new Queue<CardContentBackendResult<CardContentManifest>>();
        private readonly Queue<CardContentBackendResult> stageResults = new Queue<CardContentBackendResult>();
        private readonly Queue<CardContentBackendResult> activateResults = new Queue<CardContentBackendResult>();
        private readonly Dictionary<string, bool> cachedByName = new Dictionary<string, bool>(StringComparer.Ordinal);

        public void EnqueueLoadActiveCatalog(CardContentBackendResult result)
        {
            loadResults.Enqueue(result);
        }

        public void EnqueueManifest(CardContentBackendResult<CardContentManifest> result)
        {
            manifestResults.Enqueue(result);
        }

        public void EnqueueCached(CardBundleRecord record, bool isCached)
        {
            cachedByName[record.Name] = isCached;
        }

        public void EnqueueStage(CardContentBackendResult result)
        {
            stageResults.Enqueue(result);
        }

        public void EnqueueActivate(CardContentBackendResult result)
        {
            activateResults.Enqueue(result);
        }

        public Task<CardContentBackendResult> LoadActiveCatalogAsync(ActiveContentVersion version, CancellationToken cancellationToken)
        {
            return Task.FromResult(loadResults.Dequeue());
        }

        public Task<CardContentBackendResult<CardContentManifest>> FetchManifestAsync(Uri uri, CancellationToken cancellationToken)
        {
            return Task.FromResult(manifestResults.Dequeue());
        }

        public bool IsBundleCached(CardBundleRecord record)
        {
            bool isCached;
            return record != null && cachedByName.TryGetValue(record.Name, out isCached) && isCached;
        }

        public Task<CardContentBackendResult> StageBundleAsync(CardBundleRecord record, IProgress<CardDownloadProgress> progress, CancellationToken cancellationToken)
        {
            return Task.FromResult(stageResults.Dequeue());
        }

        public Task<CardContentBackendResult> ActivateCatalogAsync(CardContentManifest manifest, CancellationToken cancellationToken)
        {
            return Task.FromResult(activateResults.Dequeue());
        }

        public void Dispose()
        {
        }
    }
}
