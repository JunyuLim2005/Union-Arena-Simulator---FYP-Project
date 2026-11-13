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
        private readonly Queue<StageOutcome> stageResults = new Queue<StageOutcome>();
        private readonly Queue<CardContentBackendResult> activateResults = new Queue<CardContentBackendResult>();
        private readonly Queue<CardContentBackendResult<string>> dataResults = new Queue<CardContentBackendResult<string>>();
        private readonly Dictionary<string, bool> cachedByName = new Dictionary<string, bool>(StringComparer.Ordinal);

        public int FetchManifestCallCount { get; private set; }
        public int ActivateCallCount { get; private set; }
        public int DisposeCallCount { get; private set; }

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

        public void EnqueueStage(CardContentBackendResult result, params CardDownloadProgress[] progress)
        {
            stageResults.Enqueue(new StageOutcome(result, progress));
        }

        public void EnqueueActivate(CardContentBackendResult result)
        {
            activateResults.Enqueue(result);
        }

        public void EnqueueCardData(CardContentBackendResult<string> result)
        {
            dataResults.Enqueue(result);
        }

        public Task<CardContentBackendResult> LoadActiveCatalogAsync(ActiveContentVersion version, CancellationToken cancellationToken)
        {
            return Task.FromResult(loadResults.Dequeue());
        }

        public Task<CardContentBackendResult<CardContentManifest>> FetchManifestAsync(Uri uri, CancellationToken cancellationToken)
        {
            FetchManifestCallCount++;
            return Task.FromResult(manifestResults.Dequeue());
        }

        public Task<CardContentBackendResult<CardContentPayload>> LoadCardDataAsync(
            CancellationToken cancellationToken)
        {
            CardContentBackendResult<string> result = dataResults.Count == 0
                ? CardContentBackendResult<string>.Success(
                    "[{\"CardId\":\"TEST/DEFAULT-001C\",\"ImageUrl\":\"images/TEST_DEFAULT-001C\"}]")
                : dataResults.Dequeue();
            return Task.FromResult(result.IsSuccess
                ? CardContentBackendResult<CardContentPayload>.Success(new CardContentPayload(result.Value))
                : CardContentBackendResult<CardContentPayload>.Failure(result.Status, result.ErrorMessage, result.Exception));
        }

        public bool IsBundleCached(CardBundleRecord record)
        {
            bool isCached;
            return record != null && cachedByName.TryGetValue(record.Name, out isCached) && isCached;
        }

        public Task<CardContentBackendResult> StageBundleAsync(CardBundleRecord record, IProgress<CardDownloadProgress> progress, CancellationToken cancellationToken)
        {
            StageOutcome outcome = stageResults.Dequeue();
            foreach (CardDownloadProgress value in outcome.Progress)
            {
                progress?.Report(value);
            }
            return Task.FromResult(outcome.Result);
        }

        public Task<CardContentBackendResult> ActivateCatalogAsync(CardContentManifest manifest, CancellationToken cancellationToken)
        {
            ActivateCallCount++;
            return Task.FromResult(activateResults.Dequeue());
        }

        public void Dispose()
        {
            DisposeCallCount++;
        }

        private sealed class StageOutcome
        {
            public StageOutcome(CardContentBackendResult result, CardDownloadProgress[] progress)
            {
                Result = result;
                Progress = progress ?? Array.Empty<CardDownloadProgress>();
            }

            public CardContentBackendResult Result { get; private set; }
            public CardDownloadProgress[] Progress { get; private set; }
        }
    }
}
