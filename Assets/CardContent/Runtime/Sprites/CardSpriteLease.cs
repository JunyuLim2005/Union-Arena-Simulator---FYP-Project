using System;
using System.Threading;
using UnityEngine;

namespace FYP.CardContent
{
    public sealed class CardSpriteLease : IDisposable
    {
        private Action release;

        internal CardSpriteLease(Sprite sprite, Action release)
        {
            Sprite = sprite;
            this.release = release ?? throw new ArgumentNullException(nameof(release));
        }

        public Sprite Sprite { get; }

        public void Dispose()
        {
            Interlocked.Exchange(ref release, null)?.Invoke();
        }
    }
}
