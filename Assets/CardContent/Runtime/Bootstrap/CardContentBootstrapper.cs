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
        private CancellationTokenSource operationCancellation;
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
            CancellationTokenSource previous = operationCancellation;
            if (previous != null) previous.Cancel();
            await runningOperation;
            if (destroyed || generation != requestedGeneration) return;

            operationCancellation = new CancellationTokenSource();
            activeGeneration = generation;
            runningOperation = RunAsync(generation, operationCancellation);
            await runningOperation;
        }

        private async Task RunAsync(int generation, CancellationTokenSource source)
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
            if (coordinator == null)
            {
                backend = new AddressablesCardContentBackend();
                coordinator = new CardContentCoordinator(backend, new ActiveContentStore(), new ActiveManifestStore(), new UnityRuntimeEnvironment());
            }
            return coordinator;
        }

        internal void ConfigureForTests(CardContentCoordinator replacement)
        {
            coordinator = replacement ?? throw new ArgumentNullException(nameof(replacement));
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
}
