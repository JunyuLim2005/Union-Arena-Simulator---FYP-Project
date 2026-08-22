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
            mobileDataConfirmed = true;
            Retry();
        }

        public void Retry()
        {
            operationCancellation?.Cancel();
            operationCancellation = new CancellationTokenSource();
            CurrentOperation = RunAsync(operationCancellation);
        }

        private async Task RunAsync(CancellationTokenSource source)
        {
            try
            {
                CardContentResult result = await GetCoordinator().EnsureReadyAsync(
                    new CardContentRequest { MobileDataConfirmed = mobileDataConfirmed },
                    new UnityProgress(progressChanged),
                    source.Token);
                if (source == operationCancellation && !source.IsCancellationRequested)
                {
                    completed.Invoke(result);
                }
            }
            catch (Exception exception)
            {
                if (source == operationCancellation && !source.IsCancellationRequested)
                {
                    completed.Invoke(new CardContentResult(CardContentState.RetryableFailure, errorMessage: exception.Message));
                }
            }
        }

        private CardContentCoordinator GetCoordinator()
        {
            if (coordinator == null)
            {
                backend = new AddressablesCardContentBackend();
                coordinator = new CardContentCoordinator(backend, new ActiveContentStore(), new UnityRuntimeEnvironment());
            }
            return coordinator;
        }

        internal void ConfigureForTests(CardContentCoordinator replacement)
        {
            coordinator = replacement ?? throw new ArgumentNullException(nameof(replacement));
        }

        private void OnDestroy()
        {
            operationCancellation?.Cancel();
            operationCancellation?.Dispose();
            operationCancellation = null;
            backend?.Dispose();
            backend = null;
        }

        private sealed class UnityProgress : IProgress<CardContentProgress>
        {
            private readonly UnityEvent<CardContentProgress> target;
            public UnityProgress(UnityEvent<CardContentProgress> target) { this.target = target; }
            public void Report(CardContentProgress value) { target.Invoke(value); }
        }
    }
}
