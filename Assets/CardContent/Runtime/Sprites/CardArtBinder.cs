using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace FYP.CardContent
{
    public sealed class CardArtBinder : MonoBehaviour
    {
        [SerializeField] private Sprite placeholder;

        private CardSpriteLease currentLease;
        private CancellationTokenSource bindCancellation;
        private Sprite effectivePlaceholder;
        private bool placeholderInitialized;
        private Image boundImage;
        private string boundAddress;
        private bool destroyed;
        private CardSpriteProvider provider;
        private int requestVersion;

        public bool IsLoading => bindCancellation != null;

        public void Bind(Image image, string address)
        {
            if (image == null)
            {
                throw new ArgumentNullException(nameof(image));
            }

            if (ReferenceEquals(boundImage, image) &&
                string.Equals(boundAddress, address, StringComparison.Ordinal) &&
                (currentLease != null || bindCancellation != null))
            {
                return;
            }

            boundImage = image;
            boundAddress = address;
            if (!placeholderInitialized)
            {
                effectivePlaceholder = placeholder != null
                    ? placeholder
                    : image.sprite;
                placeholderInitialized = true;
            }
            image.sprite = effectivePlaceholder;
            int version = unchecked(++requestVersion);
            CancelPendingRequest();
            ReleaseCurrentLease();

            if (string.IsNullOrWhiteSpace(address) || address == "-")
            {
                return;
            }

            var cancellation = new CancellationTokenSource();
            bindCancellation = cancellation;
            _ = BindLoadedSpriteAsync(image, address, version, cancellation);
        }

        private async Task BindLoadedSpriteAsync(
            Image image,
            string address,
            int version,
            CancellationTokenSource cancellation)
        {
            CardSpriteLease lease = null;
            try
            {
                CardSpriteProvider effectiveProvider = provider ??
                    CardContentRuntimeOwner.GetOrCreate().SpriteProvider;
                lease = await effectiveProvider.AcquireAsync(
                    address, cancellation.Token);
                if (cancellation.IsCancellationRequested || version != requestVersion || image == null || this == null)
                {
                    return;
                }

                currentLease?.Dispose();
                currentLease = lease;
                image.sprite = lease.Sprite;
                lease = null;
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
            }
            catch (Exception exception)
            {
                Debug.LogWarning(
                    $"Failed to load card art '{address}': {exception.Message}",
                    this);
            }
            finally
            {
                lease?.Dispose();
                if (ReferenceEquals(bindCancellation, cancellation))
                {
                    bindCancellation = null;
                    cancellation.Dispose();
                }
            }
        }

        private void OnDisable()
        {
            CancelAndRelease();
        }

        private void OnEnable()
        {
            if (!destroyed && boundImage != null &&
                !string.IsNullOrWhiteSpace(boundAddress) &&
                boundAddress != "-")
            {
                Bind(boundImage, boundAddress);
            }
        }

        private void OnDestroy()
        {
            destroyed = true;
            CancelAndRelease();
        }

        private void CancelAndRelease()
        {
            unchecked
            {
                requestVersion++;
            }

            CancelPendingRequest();
            ReleaseCurrentLease();
        }

        private void CancelPendingRequest()
        {
            CancellationTokenSource cancellation = bindCancellation;
            bindCancellation = null;
            if (cancellation == null)
            {
                return;
            }

            cancellation.Cancel();
            cancellation.Dispose();
        }

        private void ReleaseCurrentLease()
        {
            CardSpriteLease lease = currentLease;
            currentLease = null;
            lease?.Dispose();
        }
    }
}
