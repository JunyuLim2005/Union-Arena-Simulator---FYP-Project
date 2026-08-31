using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FYP.CardContent
{
    public sealed class CardSpriteProvider
    {
        private readonly object gate = new object();
        private readonly Dictionary<string, CacheEntry> entries =
            new Dictionary<string, CacheEntry>(StringComparer.Ordinal);
        private readonly IAddressableSpriteLoader loader;

        public CardSpriteProvider()
            : this(new AddressableSpriteLoader())
        {
        }

        internal CardSpriteProvider(IAddressableSpriteLoader loader)
        {
            this.loader = loader ?? throw new ArgumentNullException(nameof(loader));
        }

        public async Task<CardSpriteLease> AcquireAsync(string address, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                throw new ArgumentException("A sprite address is required.", nameof(address));
            }

            cancellationToken.ThrowIfCancellationRequested();

            CacheEntry entry;
            lock (gate)
            {
                if (!entries.TryGetValue(address, out entry) ||
                    entry.LoadTask.IsFaulted ||
                    entry.LoadTask.IsCanceled)
                {
                    Task<SpriteHandle> loadTask = loader.LoadAsync(address);
                    if (loadTask == null)
                    {
                        throw new InvalidOperationException("The sprite loader returned no task.");
                    }

                    entry = new CacheEntry(address, loadTask);
                    entries[address] = entry;
                }

                entry.ReferenceCount++;
            }

            SpriteHandle handle;
            try
            {
                handle = await WaitWithCancellationAsync(entry.LoadTask, cancellationToken);
                if (handle == null)
                {
                    throw new InvalidOperationException("The sprite loader returned no handle.");
                }
            }
            catch
            {
                AbandonAcquire(entry);
                throw;
            }

            return new CardSpriteLease(handle.Sprite, () => ReleaseLease(entry, handle));
        }

        private void AbandonAcquire(CacheEntry entry)
        {
            SpriteHandle completedHandle = null;
            bool releaseWhenComplete = false;

            lock (gate)
            {
                entry.ReferenceCount--;

                if (entry.LoadTask.IsFaulted || entry.LoadTask.IsCanceled)
                {
                    RemoveIfCurrent(entry);
                }

                if (entry.ReferenceCount == 0)
                {
                    RemoveIfCurrent(entry);
                    if (entry.LoadTask.Status == TaskStatus.RanToCompletion)
                    {
                        completedHandle = entry.LoadTask.Result;
                    }
                    else if (!entry.LoadTask.IsFaulted && !entry.LoadTask.IsCanceled)
                    {
                        releaseWhenComplete = true;
                    }
                }
            }

            if (completedHandle != null)
            {
                loader.Release(completedHandle);
            }
            else if (releaseWhenComplete)
            {
                _ = ReleaseWhenCompletedAsync(entry.LoadTask);
            }
        }

        private void ReleaseLease(CacheEntry entry, SpriteHandle handle)
        {
            bool releaseHandle = false;
            lock (gate)
            {
                entry.ReferenceCount--;
                if (entry.ReferenceCount == 0)
                {
                    RemoveIfCurrent(entry);
                    releaseHandle = true;
                }
            }

            if (releaseHandle)
            {
                loader.Release(handle);
            }
        }

        private async Task ReleaseWhenCompletedAsync(Task<SpriteHandle> loadTask)
        {
            SpriteHandle handle;
            try
            {
                handle = await loadTask;
            }
            catch
            {
                return;
            }

            if (handle != null)
            {
                loader.Release(handle);
            }
        }

        private void RemoveIfCurrent(CacheEntry entry)
        {
            if (entries.TryGetValue(entry.Address, out CacheEntry current) && ReferenceEquals(current, entry))
            {
                entries.Remove(entry.Address);
            }
        }

        private static async Task<T> WaitWithCancellationAsync<T>(Task<T> task, CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled)
            {
                return await task;
            }

            cancellationToken.ThrowIfCancellationRequested();
            var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellationToken.Register(state =>
                   ((TaskCompletionSource<bool>)state).TrySetResult(true), cancelled))
            {
                if (task != await Task.WhenAny(task, cancelled.Task))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            return await task;
        }

        private sealed class CacheEntry
        {
            internal CacheEntry(string address, Task<SpriteHandle> loadTask)
            {
                Address = address;
                LoadTask = loadTask;
            }

            internal string Address { get; }

            internal Task<SpriteHandle> LoadTask { get; }

            internal int ReferenceCount { get; set; }
        }
    }
}
