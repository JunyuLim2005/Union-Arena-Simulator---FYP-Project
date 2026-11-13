using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace FYP.CardContent
{
    public sealed class CardSpriteProvider : IDisposable
    {
        private readonly object gate = new object();
        private readonly Dictionary<string, CacheEntry> entries =
            new Dictionary<string, CacheEntry>(StringComparer.Ordinal);
        private readonly IAddressableSpriteLoader loader;
        private readonly int idleCapacity;
        private readonly Func<long> cacheVersion;
        private readonly LinkedList<CacheEntry> idleEntries =
            new LinkedList<CacheEntry>();
        private long observedCacheVersion;
        private bool disposed;

        internal const int DefaultIdleCapacity = 128;

        public CardSpriteProvider()
            : this(new AddressableSpriteLoader(), DefaultIdleCapacity)
        {
        }

        internal CardSpriteProvider(IAddressableSpriteLoader loader)
            : this(loader, 0)
        {
        }

        internal CardSpriteProvider(
            IAddressableSpriteLoader loader,
            int idleCapacity,
            Func<long> cacheVersion = null)
        {
            this.loader = loader ?? throw new ArgumentNullException(nameof(loader));
            if (idleCapacity < 0)
                throw new ArgumentOutOfRangeException(nameof(idleCapacity));
            this.idleCapacity = idleCapacity;
            this.cacheVersion = cacheVersion ?? (() =>
                (loader as AddressableSpriteLoader)?.CacheVersion ?? 0);
            observedCacheVersion = this.cacheVersion();
        }

        public async Task<CardSpriteLease> AcquireAsync(string address, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                throw new ArgumentException("A sprite address is required.", nameof(address));
            }

            cancellationToken.ThrowIfCancellationRequested();

            CacheEntry entry;
            List<SpriteHandle> invalidated = null;
            try
            {
                lock (gate)
                {
                    if (disposed)
                        throw new ObjectDisposedException(
                            nameof(CardSpriteProvider));
                    invalidated = InvalidateIfVersionChangedLocked();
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
                    else
                    {
                        RemoveFromIdleLocked(entry);
                    }

                    entry.ReferenceCount++;
                }
            }
            catch
            {
                ReleaseHandles(invalidated);
                throw;
            }
            ReleaseHandles(invalidated);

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

        public void Dispose()
        {
            List<SpriteHandle> handles;
            lock (gate)
            {
                if (disposed)
                    return;
                disposed = true;
                handles = DrainIdleLocked();
                entries.Clear();
            }
            ReleaseHandles(handles);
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
            List<SpriteHandle> handlesToRelease;
            lock (gate)
            {
                handlesToRelease = InvalidateIfVersionChangedLocked();
                entry.ReferenceCount--;
                if (entry.ReferenceCount == 0)
                {
                    if (IsCurrent(entry) && idleCapacity > 0 &&
                        entry.LoadTask.Status == TaskStatus.RanToCompletion)
                    {
                        entry.IdleNode = idleEntries.AddLast(entry);
                        while (idleEntries.Count > idleCapacity)
                        {
                            CacheEntry evicted = idleEntries.First.Value;
                            idleEntries.RemoveFirst();
                            evicted.IdleNode = null;
                            RemoveIfCurrent(evicted);
                            if (evicted.LoadTask.Result != null)
                            {
                                if (handlesToRelease == null)
                                    handlesToRelease = new List<SpriteHandle>();
                                handlesToRelease.Add(evicted.LoadTask.Result);
                            }
                        }
                    }
                    else
                    {
                        RemoveIfCurrent(entry);
                        releaseHandle = true;
                    }
                }
            }

            ReleaseHandles(handlesToRelease);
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

        private bool IsCurrent(CacheEntry entry)
        {
            return entries.TryGetValue(
                       entry.Address,
                       out CacheEntry current) &&
                   ReferenceEquals(current, entry);
        }

        private void RemoveFromIdleLocked(CacheEntry entry)
        {
            if (entry.IdleNode == null)
                return;
            idleEntries.Remove(entry.IdleNode);
            entry.IdleNode = null;
        }

        private List<SpriteHandle> InvalidateIfVersionChangedLocked()
        {
            if (disposed)
                return null;
            long current = cacheVersion();
            if (current == observedCacheVersion)
                return null;

            observedCacheVersion = current;
            List<SpriteHandle> handles = DrainIdleLocked();
            entries.Clear();
            return handles;
        }

        private List<SpriteHandle> DrainIdleLocked()
        {
            List<SpriteHandle> handles = null;
            foreach (CacheEntry idle in idleEntries)
            {
                SpriteHandle handle = idle.LoadTask.Result;
                if (handle != null)
                {
                    if (handles == null)
                        handles = new List<SpriteHandle>();
                    handles.Add(handle);
                }
                idle.IdleNode = null;
            }
            idleEntries.Clear();
            return handles;
        }

        private void ReleaseHandles(IEnumerable<SpriteHandle> handles)
        {
            if (handles == null)
                return;
            foreach (SpriteHandle handle in handles)
            {
                loader.Release(handle);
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

            internal LinkedListNode<CacheEntry> IdleNode { get; set; }
        }
    }
}
