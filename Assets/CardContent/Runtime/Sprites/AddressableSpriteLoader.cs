using System;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace FYP.CardContent
{
    internal sealed class AddressableSpriteLoader : IAddressableSpriteLoader
    {
        public async Task<SpriteHandle> LoadAsync(string address)
        {
            bool addressExists = Addressables.ResourceLocators.Any(locator =>
                locator.Locate(address, typeof(Sprite), out _));
            if (!addressExists)
            {
                throw new InvalidOperationException(
                    $"No active card content catalog contains '{address}'.");
            }

            AsyncOperationHandle<Sprite> operation = Addressables.LoadAssetAsync<Sprite>(address);
            try
            {
                Sprite sprite = await operation.Task;
                if (operation.Status != AsyncOperationStatus.Succeeded || sprite == null)
                {
                    throw operation.OperationException ??
                          new InvalidOperationException("Addressables returned no sprite for '" + address + "'.");
                }

                return new SpriteHandle(sprite, () =>
                {
                    if (operation.IsValid())
                    {
                        Addressables.Release(operation);
                    }
                });
            }
            catch
            {
                if (operation.IsValid())
                {
                    Addressables.Release(operation);
                }

                throw;
            }
        }

        public void Release(SpriteHandle handle)
        {
            if (handle == null)
            {
                throw new ArgumentNullException(nameof(handle));
            }

            handle.Release();
        }
    }
}
