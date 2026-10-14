using System;
using System.Collections.Generic;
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
        Task<CardContentBackendResult<string>> LoadAsync(
            CancellationToken cancellationToken);
    }

    internal sealed class AddressableCardDataLoader : ICardDataLoader
    {
        private readonly Func<string, Type, CardDataLocationsOperation>
            locationsFactory;
        private readonly Func<string, CardDataAssetOperation> assetFactory;

        internal AddressableCardDataLoader()
            : this(CreateLocationsOperation, CreateAssetOperation)
        {
        }

        internal AddressableCardDataLoader(
            Func<string, Type, CardDataLocationsOperation> locationsFactory,
            Func<string, CardDataAssetOperation> assetFactory)
        {
            this.locationsFactory = locationsFactory ??
                throw new ArgumentNullException(nameof(locationsFactory));
            this.assetFactory = assetFactory ??
                throw new ArgumentNullException(nameof(assetFactory));
        }

        public async Task<CardContentBackendResult<string>> LoadAsync(
            CancellationToken cancellationToken)
        {
            CardDataLocationsOperation locations = null;
            CardDataAssetOperation asset = null;
            try
            {
                locations = locationsFactory(
                    CardContentData.Address,
                    typeof(TextAsset));
                Exception locationAwaitError = null;
                try { await locations.Task; }
                catch (Exception exception) { locationAwaitError = exception; }
                if (cancellationToken.IsCancellationRequested)
                    return Cancelled();
                if (!locations.Succeeded)
                    return Failure(
                        locations.OperationException ?? locationAwaitError,
                        "Card data location lookup failed.");
                IList<IResourceLocation> result = locations.Task.Result;
                if (result == null || result.Count == 0)
                {
                    return CardContentBackendResult<string>.Failure(
                        CardContentBackendStatus.ContentNotFound,
                        "The active catalog has no card-data address.");
                }

                asset = assetFactory(CardContentData.Address);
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
                locations?.Release();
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

        private static CardDataLocationsOperation CreateLocationsOperation(
            string address,
            Type type)
        {
            AsyncOperationHandle<IList<IResourceLocation>> operation =
                Addressables.LoadResourceLocationsAsync(address, type);
            return new CardDataLocationsOperation(
                operation.Task,
                () => operation.Status == AsyncOperationStatus.Succeeded,
                () => operation.OperationException,
                () =>
                {
                    if (operation.IsValid()) Addressables.Release(operation);
                });
        }

        private static CardDataAssetOperation CreateAssetOperation(string address)
        {
            AsyncOperationHandle<TextAsset> operation =
                Addressables.LoadAssetAsync<TextAsset>(address);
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

    internal sealed class CardDataLocationsOperation
    {
        private Action release;
        private readonly Func<bool> succeeded;
        private readonly Func<Exception> error;

        internal CardDataLocationsOperation(
            Task<IList<IResourceLocation>> task,
            Func<bool> succeeded,
            Func<Exception> error,
            Action release)
        {
            Task = task ?? throw new ArgumentNullException(nameof(task));
            this.succeeded = succeeded ?? throw new ArgumentNullException(nameof(succeeded));
            this.error = error ?? throw new ArgumentNullException(nameof(error));
            this.release = release ?? throw new ArgumentNullException(nameof(release));
        }

        internal Task<IList<IResourceLocation>> Task { get; }
        internal bool Succeeded => succeeded();
        internal Exception OperationException => error();
        internal void Release() => Interlocked.Exchange(ref release, null)?.Invoke();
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
