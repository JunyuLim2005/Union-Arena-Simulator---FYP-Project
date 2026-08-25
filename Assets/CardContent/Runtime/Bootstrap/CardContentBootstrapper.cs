using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Events;

namespace FYP.CardContent
{
    public sealed class CardContentBootstrapper : MonoBehaviour
    {
        [SerializeField] private UnityEvent<CardContentProgress> progressChanged = new UnityEvent<CardContentProgress>();
        [SerializeField] private UnityEvent<CardContentResult> completed = new UnityEvent<CardContentResult>();

        private ICardContentBackend backend;
        private CardContentCoordinator coordinator;
        private Func<CardContentCoordinator> coordinatorFactory;
        private IOperationCancellation operationCancellation;
        private Func<IOperationCancellation> cancellationFactory = () => new OperationCancellation();
        private Task runningOperation = Task.CompletedTask;
        private int requestedGeneration;
        private int activeGeneration;
        private int awaitingMobileConsentGeneration = -1;
        private bool destroyed;
        private bool mobileDataConfirmed;

        public UnityEvent<CardContentProgress> ProgressChanged { get { return progressChanged; } }
        public UnityEvent<CardContentResult> Completed { get { return completed; } }

        internal Task CurrentOperation { get; private set; }

        private void Start()
        {
            Retry();
        }

        public void ConfirmMobileData()
        {
            if (awaitingMobileConsentGeneration != activeGeneration) return;
            awaitingMobileConsentGeneration = -1;
            mobileDataConfirmed = true;
            Retry();
        }

        public void Retry()
        {
            if (destroyed) return;
            int generation = ++requestedGeneration;
            CurrentOperation = StartGenerationAsync(generation);
        }

        private async Task StartGenerationAsync(int generation)
        {
            IOperationCancellation previous = operationCancellation;
            if (previous != null) previous.Cancel();
            await runningOperation;
            if (destroyed || generation != requestedGeneration) return;

            operationCancellation = cancellationFactory();
            activeGeneration = generation;
            runningOperation = RunAsync(generation, operationCancellation);
            await runningOperation;
        }

        private async Task RunAsync(int generation, IOperationCancellation source)
        {
            try
            {
                CardContentResult result = await GetCoordinator().EnsureReadyAsync(
                    new CardContentRequest { MobileDataConfirmed = mobileDataConfirmed },
                    new UnityProgress(progressChanged, () => generation == activeGeneration && !destroyed && !source.IsCancellationRequested),
                    source.Token);
                if (generation == activeGeneration && !destroyed && !source.IsCancellationRequested)
                {
                    if (result.State == CardContentState.AwaitingMobileConsent) awaitingMobileConsentGeneration = generation;
                    completed.Invoke(result);
                }
            }
            catch (Exception exception)
            {
                if (generation == activeGeneration && !destroyed && !source.IsCancellationRequested)
                {
                    completed.Invoke(new CardContentResult(CardContentState.RetryableFailure, errorMessage: exception.Message));
                }
            }
            finally
            {
                source.Dispose();
                if (source == operationCancellation) operationCancellation = null;
            }
        }

        private CardContentCoordinator GetCoordinator()
        {
            if (coordinator == null) coordinator = (coordinatorFactory ?? CreateRuntimeCoordinator)();
            return coordinator;
        }

        private CardContentCoordinator CreateRuntimeCoordinator()
        {
            CardContentPaths paths = CardContentPaths.Resolve(
                Application.platform, Application.dataPath, Application.persistentDataPath);
            new CardContentStorageInitializer().Initialize(paths);
            backend = new AddressablesCardContentBackend(
                paths.StagingPath,
                UnityRuntimeEnvironment.NormalizePlatform(Application.platform),
                new AddressablesCatalogLoader(),
                null,
                new ActiveCatalogArtifactStore(paths.CatalogsPath),
                new UnityCatalogBytesDownloader());
            return new CardContentCoordinator(
                backend,
                new ActiveContentStore(paths.ActiveVersionPath),
                new ActiveManifestStore(paths.ActiveManifestPath),
                new UnityRuntimeEnvironment(paths.RootPath));
        }

        internal void ConfigureForTests(CardContentCoordinator replacement, Func<IOperationCancellation> replacementCancellationFactory = null, ICardContentBackend ownedBackend = null)
        {
            coordinator = replacement ?? throw new ArgumentNullException(nameof(replacement));
            coordinatorFactory = null;
            cancellationFactory = replacementCancellationFactory ?? (() => new OperationCancellation());
            backend = ownedBackend;
        }

        internal void ConfigureFactoryForTests(Func<CardContentCoordinator> factory)
        {
            coordinatorFactory = factory ?? throw new ArgumentNullException(nameof(factory));
            coordinator = null;
        }

        private void OnDestroy()
        {
            destroyed = true;
            operationCancellation?.Cancel();
            backend?.Dispose();
            backend = null;
        }

        private sealed class UnityProgress : IProgress<CardContentProgress>
        {
            private readonly UnityEvent<CardContentProgress> target;
            private readonly Func<bool> isCurrent;
            public UnityProgress(UnityEvent<CardContentProgress> target, Func<bool> isCurrent) { this.target = target; this.isCurrent = isCurrent; }
            public void Report(CardContentProgress value) { if (isCurrent()) target.Invoke(value); }
        }
    }

    internal interface IOperationCancellation : IDisposable
    {
        CancellationToken Token { get; }
        bool IsCancellationRequested { get; }
        void Cancel();
    }

    internal sealed class OperationCancellation : IOperationCancellation
    {
        private readonly CancellationTokenSource source = new CancellationTokenSource();
        public CancellationToken Token { get { return source.Token; } }
        public bool IsCancellationRequested { get { return source.IsCancellationRequested; } }
        public void Cancel() { source.Cancel(); }
        public void Dispose() { source.Dispose(); }
    }
}
