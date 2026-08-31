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

            public Task<SpriteHandle> LoadAsync(string address)
            {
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
