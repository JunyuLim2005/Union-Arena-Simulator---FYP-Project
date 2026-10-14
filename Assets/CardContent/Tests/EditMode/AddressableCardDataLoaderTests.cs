using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.ResourceManagement.ResourceLocations;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentDataTests
    {
        private const string ValidJson =
            "[{\"CardId\":\"UA01BT/TST-1-001C\",\"ImageUrl\":\"images/UA01BT_TST-1-001C\",\"EffectText1\":\"Draw 1\"}]";

        [SetUp]
        public void SetUp() => CardContentData.Clear();

        [TearDown]
        public void TearDown() => CardContentData.Clear();

        [Test]
        public void SetValidated_StoresValidJsonExactly()
        {
            CardContentData.SetValidated(ValidJson);

            Assert.That(CardContentData.TryGetJson(out string active), Is.True);
            Assert.That(active, Is.EqualTo(ValidJson));
        }

        [TestCase("not json")]
        [TestCase("{}")]
        [TestCase("[]")]
        [TestCase("[{}]")]
        [TestCase("[{\"CardId\":\" \",\"ImageUrl\":\"images/a\"}]")]
        [TestCase("[{\"CardId\":\"A\",\"ImageUrl\":\"images/a\"},{\"CardId\":\"A\",\"ImageUrl\":\"images/b\"}]")]
        [TestCase("[{\"CardId\":\"A\",\"ImageUrl\":\"https://example.test/a.png\"}]")]
        public void SetValidated_InvalidJsonDoesNotReplaceActiveValue(string invalid)
        {
            CardContentData.SetValidated(ValidJson);

            Assert.That(
                () => CardContentData.SetValidated(invalid),
                Throws.TypeOf<CardContentDataException>());
            Assert.That(CardContentData.TryGetJson(out string active), Is.True);
            Assert.That(active, Is.EqualTo(ValidJson));
        }
    }

    public sealed class AddressableCardDataLoaderTests
    {
        [Test]
        public async Task LoadAsync_ZeroLocationsReturnsContentNotFoundAndReleasesHandle()
        {
            int releases = 0;
            var loader = new AddressableCardDataLoader(
                (address, type) => new CardDataLocationsOperation(
                    Task.FromResult<IList<IResourceLocation>>(new List<IResourceLocation>()),
                    () => true,
                    () => null,
                    () => releases++),
                address => throw new AssertionException("Asset load must not start."));

            CardContentBackendResult<string> result =
                await loader.LoadAsync(CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.ContentNotFound));
            Assert.That(releases, Is.EqualTo(1));
        }

        [Test]
        public async Task LoadAsync_SuccessReturnsExactTextAndReleasesBothHandles()
        {
            int locationReleases = 0;
            int assetReleases = 0;
            var text = new TextAsset("[{\"CardId\":\"A\"}]");
            var loader = new AddressableCardDataLoader(
                (address, type) => new CardDataLocationsOperation(
                    Task.FromResult<IList<IResourceLocation>>(
                        new List<IResourceLocation> { null }),
                    () => true,
                    () => null,
                    () => locationReleases++),
                address => new CardDataAssetOperation(
                    Task.FromResult(text),
                    () => true,
                    () => null,
                    () => assetReleases++));

            CardContentBackendResult<string> result =
                await loader.LoadAsync(CancellationToken.None);

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value, Is.EqualTo(text.text));
            Assert.That(locationReleases, Is.EqualTo(1));
            Assert.That(assetReleases, Is.EqualTo(1));
        }

        [Test]
        public async Task LoadAsync_FailedLocationOrNullAssetReturnsCatalogFailure()
        {
            var failedLocations = new AddressableCardDataLoader(
                (address, type) => new CardDataLocationsOperation(
                    Task.FromResult<IList<IResourceLocation>>(null),
                    () => false,
                    () => new InvalidOperationException("locations failed"),
                    () => { }),
                address => throw new AssertionException("Asset load must not start."));
            var nullAsset = new AddressableCardDataLoader(
                (address, type) => new CardDataLocationsOperation(
                    Task.FromResult<IList<IResourceLocation>>(
                        new List<IResourceLocation> { null }),
                    () => true,
                    () => null,
                    () => { }),
                address => new CardDataAssetOperation(
                    Task.FromResult<TextAsset>(null),
                    () => true,
                    () => null,
                    () => { }));

            Assert.That(
                (await failedLocations.LoadAsync(CancellationToken.None)).Status,
                Is.EqualTo(CardContentBackendStatus.CatalogFailure));
            Assert.That(
                (await nullAsset.LoadAsync(CancellationToken.None)).Status,
                Is.EqualTo(CardContentBackendStatus.CatalogFailure));
        }

        [Test]
        public async Task LoadAsync_CancellationAfterAssetCompletesNeverReturnsItsTextAndReleasesHandles()
        {
            int releases = 0;
            var completion = new TaskCompletionSource<TextAsset>();
            var cancellation = new CancellationTokenSource();
            var loader = new AddressableCardDataLoader(
                (address, type) => new CardDataLocationsOperation(
                    Task.FromResult<IList<IResourceLocation>>(
                        new List<IResourceLocation> { null }),
                    () => true,
                    () => null,
                    () => releases++),
                address => new CardDataAssetOperation(
                    completion.Task,
                    () => true,
                    () => null,
                    () => releases++));

            Task<CardContentBackendResult<string>> pending =
                loader.LoadAsync(cancellation.Token);
            cancellation.Cancel();
            completion.SetResult(new TextAsset("late"));
            CardContentBackendResult<string> result = await pending;

            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.Cancelled));
            Assert.That(result.Value, Is.Null);
            Assert.That(releases, Is.EqualTo(2));
        }
    }
}
