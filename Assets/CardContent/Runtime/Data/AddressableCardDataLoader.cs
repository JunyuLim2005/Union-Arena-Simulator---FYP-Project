using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace FYP.CardContent
{
    internal interface ICardDataLoader
    {
        Task<CardContentBackendResult<CardContentPayload>> LoadAsync(
            CancellationToken cancellationToken);
    }

    internal sealed class AddressableCardDataLoader : ICardDataLoader
    {
        private readonly IActiveCatalogLocationResolver resolver;
        private readonly Func<IResourceLocation, CardDataAssetOperation>
            assetFactory;

        internal AddressableCardDataLoader()
            : this(new ActiveCatalogLocationResolver(), CreateAssetOperation)
        {
        }

        internal AddressableCardDataLoader(
            IActiveCatalogLocationResolver resolver)
            : this(resolver, CreateAssetOperation)
        {
        }

        internal AddressableCardDataLoader(
            IActiveCatalogLocationResolver resolver,
            Func<IResourceLocation, CardDataAssetOperation> assetFactory)
        {
            this.resolver = resolver ??
                throw new ArgumentNullException(nameof(resolver));
            this.assetFactory = assetFactory ??
                throw new ArgumentNullException(nameof(assetFactory));
        }

        public async Task<CardContentBackendResult<CardContentPayload>> LoadAsync(
            CancellationToken cancellationToken)
        {
            CardContentBackendResult<string> main = await LoadTextAsync(CardContentData.Address, cancellationToken);
            if (!main.IsSuccess)
                return CardContentBackendResult<CardContentPayload>.Failure(main.Status, main.ErrorMessage, main.Exception);
            CardContentBackendResult<string> english = await LoadTextAsync(CardContentData.EnglishTextAddress, cancellationToken);
            if (english.Status == CardContentBackendStatus.Cancelled)
                return CardContentBackendResult<CardContentPayload>.Failure(english.Status, english.ErrorMessage, english.Exception);
            return CardContentBackendResult<CardContentPayload>.Success(new CardContentPayload(
                main.Value, english.IsSuccess ? english.Value : null, english.IsSuccess ? null : english.ErrorMessage));
        }

        private async Task<CardContentBackendResult<string>> LoadTextAsync(string address,
            CancellationToken cancellationToken)
        {
            CardDataAssetOperation asset = null;
            try
            {
                if (cancellationToken.IsCancellationRequested)
                    return Cancelled();
                if (!resolver.TryLocate(
                        address,
                        typeof(TextAsset),
                        out IResourceLocation location))
                {
                    return CardContentBackendResult<string>.Failure(
                        CardContentBackendStatus.ContentNotFound,
                        "The active catalog has no card-data address.");
                }

                asset = assetFactory(location);
                Exception assetAwaitError = null;
                try { await asset.Task; }
                catch (Exception exception) { assetAwaitError = exception; }
                if (cancellationToken.IsCancellationRequested)
                    return Cancelled();
                TextAsset textAsset = asset.Succeeded ? asset.Task.Result : null;
                if (textAsset == null)
                    return Failure(
                        asset.OperationException ?? assetAwaitError,
                        "Card data asset load failed.");
                return CardContentBackendResult<string>.Success(textAsset.text);
            }
            catch (Exception exception)
            {
                return cancellationToken.IsCancellationRequested
                    ? Cancelled()
                    : Failure(exception, "Card data load failed.");
            }
            finally
            {
                asset?.Release();
            }
        }

        private static CardContentBackendResult<string> Cancelled()
        {
            return CardContentBackendResult<string>.Failure(
                CardContentBackendStatus.Cancelled,
                "Card data load was cancelled.");
        }

        private static CardContentBackendResult<string> Failure(
            Exception exception,
            string fallback)
        {
            return CardContentBackendResult<string>.Failure(
                CardContentBackendStatus.CatalogFailure,
                exception?.Message ?? fallback,
                exception);
        }

        private static CardDataAssetOperation CreateAssetOperation(
            IResourceLocation location)
        {
            AsyncOperationHandle<TextAsset> operation =
                Addressables.LoadAssetAsync<TextAsset>(location);
            return new CardDataAssetOperation(
                operation.Task,
                () => operation.Status == AsyncOperationStatus.Succeeded,
                () => operation.OperationException,
                () =>
                {
                    if (operation.IsValid()) Addressables.Release(operation);
                });
        }
    }

    internal sealed class CardDataAssetOperation
    {
        private Action release;
        private readonly Func<bool> succeeded;
        private readonly Func<Exception> error;

        internal CardDataAssetOperation(
            Task<TextAsset> task,
            Func<bool> succeeded,
            Func<Exception> error,
            Action release)
        {
            Task = task ?? throw new ArgumentNullException(nameof(task));
            this.succeeded = succeeded ?? throw new ArgumentNullException(nameof(succeeded));
            this.error = error ?? throw new ArgumentNullException(nameof(error));
            this.release = release ?? throw new ArgumentNullException(nameof(release));
        }

        internal Task<TextAsset> Task { get; }
        internal bool Succeeded => succeeded();
        internal Exception OperationException => error();
        internal void Release() => Interlocked.Exchange(ref release, null)?.Invoke();
    }
}
