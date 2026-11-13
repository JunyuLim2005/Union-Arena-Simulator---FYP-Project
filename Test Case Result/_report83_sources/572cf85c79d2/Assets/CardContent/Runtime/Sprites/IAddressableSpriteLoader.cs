using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace FYP.CardContent
{
    internal interface IAddressableSpriteLoader
    {
        Task<SpriteHandle> LoadAsync(string address);

        void Release(SpriteHandle handle);
    }

    internal sealed class SpriteHandle
    {
        private Action release;

        internal SpriteHandle(Sprite sprite)
            : this(sprite, () => { })
        {
        }

        internal SpriteHandle(Sprite sprite, Action release)
        {
            Sprite = sprite;
            this.release = release ?? throw new ArgumentNullException(nameof(release));
        }

        internal Sprite Sprite { get; }

        internal void Release()
        {
            Interlocked.Exchange(ref release, null)?.Invoke();
        }
    }
}
