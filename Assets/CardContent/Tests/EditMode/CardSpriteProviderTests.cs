using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardSpriteProviderTests
    {
        [Test]
        public async Task AcquireAsync_for_the_same_address_shares_load_and_releases_after_the_last_lease()
        {
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);

            Task<CardSpriteLease> firstAcquire = provider.AcquireAsync("cards/alpha", CancellationToken.None);
            Task<CardSpriteLease> secondAcquire = provider.AcquireAsync("cards/alpha", CancellationToken.None);

            Assert.That(loader.LoadCount("cards/alpha"), Is.EqualTo(1));
            loader.Succeed("cards/alpha");

            CardSpriteLease first = await firstAcquire;
            CardSpriteLease second = await secondAcquire;
            first.Dispose();
            Assert.That(loader.ReleaseCount, Is.Zero);

            second.Dispose();
            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task AcquireAsync_after_load_failure_starts_a_fresh_load()
        {
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);

            Task<CardSpriteLease> failedAcquire = provider.AcquireAsync("cards/alpha", CancellationToken.None);
            loader.Fail("cards/alpha", new InvalidOperationException("missing sprite"));

            InvalidOperationException failure = await CaptureExceptionAsync<InvalidOperationException>(failedAcquire);
            Assert.That(failure.Message, Is.EqualTo("missing sprite"));

            Task<CardSpriteLease> retry = provider.AcquireAsync("cards/alpha", CancellationToken.None);
            Assert.That(loader.LoadCount("cards/alpha"), Is.EqualTo(2));
            loader.Succeed("cards/alpha");

            CardSpriteLease lease = await retry;
            lease.Dispose();
            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task AcquireAsync_immediately_after_load_fault_starts_a_fresh_load_before_old_waiter_resumes()
        {
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);

            Task<CardSpriteLease> failedAcquire = provider.AcquireAsync("cards/alpha", CancellationToken.None);
            loader.Fail("cards/alpha", new InvalidOperationException("missing sprite"));
            Task<CardSpriteLease> retry = provider.AcquireAsync("cards/alpha", CancellationToken.None);

            Assert.That(loader.LoadCount("cards/alpha"), Is.EqualTo(2));
            loader.Succeed("cards/alpha", loadIndex: 1);

            CardSpriteLease lease = await retry;
            await CaptureExceptionAsync<InvalidOperationException>(failedAcquire);
            lease.Dispose();
            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task AcquireAsync_immediately_after_loader_cancellation_starts_a_fresh_load_before_old_waiter_resumes()
        {
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);

            Task<CardSpriteLease> cancelledAcquire = provider.AcquireAsync("cards/alpha", CancellationToken.None);
            loader.Cancel("cards/alpha");
            Task<CardSpriteLease> retry = provider.AcquireAsync("cards/alpha", CancellationToken.None);

            Assert.That(loader.LoadCount("cards/alpha"), Is.EqualTo(2));
            loader.Succeed("cards/alpha", loadIndex: 1);

            CardSpriteLease lease = await retry;
            await CaptureExceptionAsync<OperationCanceledException>(cancelledAcquire);
            lease.Dispose();
            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task AcquireAsync_when_all_waiters_cancel_removes_entry_and_releases_late_success()
        {
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);
            var firstCancellation = new CancellationTokenSource();
            var secondCancellation = new CancellationTokenSource();

            Task<CardSpriteLease> firstAcquire = provider.AcquireAsync("cards/alpha", firstCancellation.Token);
            Task<CardSpriteLease> secondAcquire = provider.AcquireAsync("cards/alpha", secondCancellation.Token);
            firstCancellation.Cancel();
            secondCancellation.Cancel();

            await CaptureExceptionAsync<OperationCanceledException>(firstAcquire);
            await CaptureExceptionAsync<OperationCanceledException>(secondAcquire);

            Task<CardSpriteLease> replacement = provider.AcquireAsync("cards/alpha", CancellationToken.None);
            Assert.That(loader.LoadCount("cards/alpha"), Is.EqualTo(2));

            loader.Succeed("cards/alpha", loadIndex: 0);
            await WaitUntilAsync(() => loader.ReleaseCount == 1);
            loader.Succeed("cards/alpha", loadIndex: 1);

            CardSpriteLease lease = await replacement;
            lease.Dispose();
            Assert.That(loader.ReleaseCount, Is.EqualTo(2));
        }

        [Test]
        public async Task CardSpriteLease_dispose_is_idempotent()
        {
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader);
            Task<CardSpriteLease> acquire = provider.AcquireAsync("cards/alpha", CancellationToken.None);
            loader.Succeed("cards/alpha");
            CardSpriteLease lease = await acquire;

            lease.Dispose();
            lease.Dispose();

            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task AcquireAsync_reuses_a_recently_released_idle_entry()
        {
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader, idleCapacity: 2);

            Task<CardSpriteLease> firstAcquire = provider.AcquireAsync(
                "cards/alpha", CancellationToken.None);
            loader.Succeed("cards/alpha");
            CardSpriteLease first = await firstAcquire;
            first.Dispose();

            CardSpriteLease second = await provider.AcquireAsync(
                "cards/alpha", CancellationToken.None);
            second.Dispose();

            Assert.That(loader.LoadCount("cards/alpha"), Is.EqualTo(1));
            Assert.That(loader.ReleaseCount, Is.Zero);
        }

        [Test]
        public async Task Idle_cache_evicts_the_least_recently_used_entry()
        {
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader, idleCapacity: 2);

            await LoadAndReleaseAsync(provider, loader, "cards/alpha");
            await LoadAndReleaseAsync(provider, loader, "cards/beta");
            CardSpriteLease reusedAlpha = await provider.AcquireAsync(
                "cards/alpha", CancellationToken.None);
            reusedAlpha.Dispose();
            await LoadAndReleaseAsync(provider, loader, "cards/gamma");

            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
            Task<CardSpriteLease> betaReload = provider.AcquireAsync(
                "cards/beta", CancellationToken.None);
            Assert.That(loader.LoadCount("cards/beta"), Is.EqualTo(2));
            loader.Succeed("cards/beta");
            (await betaReload).Dispose();
        }

        [Test]
        public async Task Catalog_generation_change_releases_idle_entries_before_loading_again()
        {
            var loader = new DeferredSpriteLoader();
            long generation = 0;
            var provider = new CardSpriteProvider(
                loader,
                idleCapacity: 2,
                cacheVersion: () => generation);
            await LoadAndReleaseAsync(provider, loader, "cards/alpha");

            generation++;
            Task<CardSpriteLease> replacement = provider.AcquireAsync(
                "cards/alpha", CancellationToken.None);

            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
            Assert.That(loader.LoadCount("cards/alpha"), Is.EqualTo(2));
            loader.Succeed("cards/alpha");
            (await replacement).Dispose();
        }

        [Test]
        public async Task Dispose_releases_idle_entries_and_rejects_new_acquires()
        {
            var loader = new DeferredSpriteLoader();
            var provider = new CardSpriteProvider(loader, idleCapacity: 2);
            await LoadAndReleaseAsync(provider, loader, "cards/alpha");

            provider.Dispose();
            provider.Dispose();

            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
            Assert.That(
                async () => await provider.AcquireAsync(
                    "cards/beta", CancellationToken.None),
                Throws.TypeOf<ObjectDisposedException>());
        }

        [Test]
        public async Task Generation_invalidation_releases_idle_entries_when_replacement_load_throws()
        {
            var loader = new DeferredSpriteLoader();
            long generation = 0;
            var provider = new CardSpriteProvider(
                loader,
                idleCapacity: 2,
                cacheVersion: () => generation);
            await LoadAndReleaseAsync(provider, loader, "cards/alpha");
            generation++;
            loader.ThrowOnLoadAddress = "cards/beta";

            Assert.That(
                async () => await provider.AcquireAsync(
                    "cards/beta", CancellationToken.None),
                Throws.TypeOf<InvalidOperationException>());
            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
        }

        private static async Task LoadAndReleaseAsync(
            CardSpriteProvider provider,
            DeferredSpriteLoader loader,
            string address)
        {
            Task<CardSpriteLease> acquire = provider.AcquireAsync(
                address, CancellationToken.None);
            loader.Succeed(address);
            (await acquire).Dispose();
        }

        private static async Task WaitUntilAsync(Func<bool> condition)
        {
            for (int attempt = 0; attempt < 100 && !condition(); attempt++)
            {
                await Task.Yield();
            }

            Assert.That(condition(), Is.True);
        }

        private static async Task<TException> CaptureExceptionAsync<TException>(Task task)
            where TException : Exception
        {
            TException captured = null;
            try
            {
                await task;
            }
            catch (TException exception)
            {
                captured = exception;
            }

            Assert.That(captured, Is.Not.Null);
            return captured;
        }

        private sealed class DeferredSpriteLoader : IAddressableSpriteLoader
        {
            private readonly Dictionary<string, List<TaskCompletionSource<SpriteHandle>>> loads =
                new Dictionary<string, List<TaskCompletionSource<SpriteHandle>>>(StringComparer.Ordinal);

            public int ReleaseCount { get; private set; }

            public string ThrowOnLoadAddress { get; set; }

            public Task<SpriteHandle> LoadAsync(string address)
            {
                if (string.Equals(
                        address,
                        ThrowOnLoadAddress,
                        StringComparison.Ordinal))
                    throw new InvalidOperationException("load failed");
                if (!loads.TryGetValue(address, out List<TaskCompletionSource<SpriteHandle>> addressLoads))
                {
                    addressLoads = new List<TaskCompletionSource<SpriteHandle>>();
                    loads.Add(address, addressLoads);
                }

                var completion = new TaskCompletionSource<SpriteHandle>(TaskCreationOptions.RunContinuationsAsynchronously);
                addressLoads.Add(completion);
                return completion.Task;
            }

            public void Release(SpriteHandle handle)
            {
                ReleaseCount++;
            }

            public int LoadCount(string address)
            {
                return loads.TryGetValue(address, out List<TaskCompletionSource<SpriteHandle>> addressLoads)
                    ? addressLoads.Count
                    : 0;
            }

            public void Succeed(string address, int loadIndex = -1)
            {
                List<TaskCompletionSource<SpriteHandle>> addressLoads = loads[address];
                int index = loadIndex < 0 ? addressLoads.Count - 1 : loadIndex;
                addressLoads[index].TrySetResult(new SpriteHandle(null));
            }

            public void Fail(string address, Exception exception)
            {
                loads[address][loads[address].Count - 1].TrySetException(exception);
            }

            public void Cancel(string address)
            {
                loads[address][loads[address].Count - 1].TrySetCanceled();
            }
        }
    }
}
