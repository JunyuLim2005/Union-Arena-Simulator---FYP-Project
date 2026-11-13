using System;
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
        public async Task LoadAsync_CancellationDuringEnglishLoadCancelsAndReleasesBothAssets()
        {
            IResourceLocation main = Location();
            var english = new ResourceLocationBase("english", "en.bundle", "provider", typeof(TextAsset));
            var pendingEnglish = new TaskCompletionSource<TextAsset>();
            var cancellation = new CancellationTokenSource();
            int releases = 0;
            var loader = new AddressableCardDataLoader(new FixedLocationResolver(main, english),
                location => new CardDataAssetOperation(location == main
                    ? Task.FromResult(new TextAsset("[{\"CardId\":\"A\"}]")) : pendingEnglish.Task,
                    () => true, () => null, () => releases++));
            var pending = loader.LoadAsync(cancellation.Token);
            cancellation.Cancel();
            pendingEnglish.SetResult(new TextAsset("English"));
            var result = await pending;
            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.Cancelled));
            Assert.That(result.Value, Is.Null);
            Assert.That(releases, Is.EqualTo(2));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task LoadAsync_EnglishIsOptionalAndBothHandlesAreReleased(bool hasEnglish, bool englishFails)
        {
            IResourceLocation main = Location();
            var english = new ResourceLocationBase("english", "en.bundle", "provider", typeof(TextAsset));
            int releases = 0;
            var loader = new AddressableCardDataLoader(new FixedLocationResolver(main, hasEnglish ? english : null),
                location => new CardDataAssetOperation(
                    Task.FromResult(location == main ? new TextAsset("[{\"CardId\":\"A\"}]") :
                        englishFails ? null : new TextAsset("English JSON")),
                    () => location == main || !englishFails, () => null, () => releases++));
            CardContentBackendResult<CardContentPayload> result = await loader.LoadAsync(CancellationToken.None);
            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value.CardJson, Is.EqualTo("[{\"CardId\":\"A\"}]"));
            Assert.That(result.Value.EnglishTextJson, Is.EqualTo(hasEnglish && !englishFails ? "English JSON" : null));
            Assert.That(releases, Is.EqualTo(hasEnglish ? 2 : 1));
            CardContentData.SetValidated(result.Value);
            Assert.That(CardContentData.TryGetEnglishTextJson(out string text), Is.EqualTo(hasEnglish && !englishFails));
            CardContentData.Clear();
            Assert.That(CardContentData.TryGetEnglishTextJson(out _), Is.False);
        }

        [Test]
        public async Task LoadAsync_loads_the_exact_active_catalog_location()
        {
            var location = new ResourceLocationBase(
                "remote-data",
                "https://content.example.test/cards-data.bundle",
                "provider",
                typeof(TextAsset));
            var resolver = new FixedLocationResolver(location);
            IResourceLocation loadedLocation = null;
            var text = new TextAsset("[{\"CardId\":\"A\"}]");
            var loader = new AddressableCardDataLoader(
                resolver,
                candidate =>
                {
                    loadedLocation = candidate;
                    return new CardDataAssetOperation(
                        Task.FromResult(text),
                        () => true,
                        () => null,
                        () => { });
                });

            CardContentBackendResult<CardContentPayload> result =
                await loader.LoadAsync(CancellationToken.None);

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(loadedLocation, Is.SameAs(location));
            Assert.That(resolver.Key, Is.EqualTo(CardContentData.Address));
            Assert.That(resolver.Type, Is.EqualTo(typeof(TextAsset)));
        }

        [Test]
        public async Task LoadAsync_MissingLocationReturnsContentNotFound()
        {
            var loader = new AddressableCardDataLoader(
                new FixedLocationResolver(null),
                location => throw new AssertionException(
                    "Asset load must not start."));

            CardContentBackendResult<CardContentPayload> result =
                await loader.LoadAsync(CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.ContentNotFound));
        }

        [Test]
        public async Task LoadAsync_SuccessReturnsExactTextAndReleasesHandle()
        {
            int assetReleases = 0;
            var text = new TextAsset("[{\"CardId\":\"A\"}]");
            var loader = new AddressableCardDataLoader(
                new FixedLocationResolver(Location()),
                location => new CardDataAssetOperation(
                    Task.FromResult(text),
                    () => true,
                    () => null,
                    () => assetReleases++));

            CardContentBackendResult<CardContentPayload> result =
                await loader.LoadAsync(CancellationToken.None);

            Assert.That(result.IsSuccess, Is.True);
            Assert.That(result.Value.CardJson, Is.EqualTo(text.text));
            Assert.That(assetReleases, Is.EqualTo(1));
        }

        [Test]
        public async Task LoadAsync_FailedLocationOrNullAssetReturnsCatalogFailure()
        {
            var failedLocations = new AddressableCardDataLoader(
                new ThrowingLocationResolver(),
                location => throw new AssertionException(
                    "Asset load must not start."));
            var nullAsset = new AddressableCardDataLoader(
                new FixedLocationResolver(Location()),
                location => new CardDataAssetOperation(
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
                new FixedLocationResolver(Location()),
                location => new CardDataAssetOperation(
                    completion.Task,
                    () => true,
                    () => null,
                    () => releases++));

            Task<CardContentBackendResult<CardContentPayload>> pending =
                loader.LoadAsync(cancellation.Token);
            cancellation.Cancel();
            completion.SetResult(new TextAsset("late"));
            CardContentBackendResult<CardContentPayload> result = await pending;

            Assert.That(result.Status, Is.EqualTo(CardContentBackendStatus.Cancelled));
            Assert.That(result.Value, Is.Null);
            Assert.That(releases, Is.EqualTo(1));
        }

        private static IResourceLocation Location()
        {
            return new ResourceLocationBase(
                "remote-data",
                "https://content.example.test/cards-data.bundle",
                "provider",
                typeof(TextAsset));
        }

        private sealed class FixedLocationResolver :
            IActiveCatalogLocationResolver
        {
            private readonly IResourceLocation location;
            private readonly IResourceLocation english;

            public FixedLocationResolver(IResourceLocation location, IResourceLocation english = null)
            {
                this.location = location;
                this.english = english;
            }

            public object Key { get; private set; }
            public Type Type { get; private set; }

            public void Activate(
                UnityEngine.AddressableAssets.ResourceLocators.IResourceLocator locator)
            {
            }

            public void Deactivate(
                UnityEngine.AddressableAssets.ResourceLocators.IResourceLocator locator)
            {
            }

            public bool TryLocate(object key, Type type,
                out IResourceLocation resolved)
            {
                if (Equals(key, "data/ua_card_text_en"))
                {
                    resolved = english;
                    return english != null;
                }
                Key = key;
                Type = type;
                resolved = location;
                return location != null;
            }
        }

        private sealed class ThrowingLocationResolver :
            IActiveCatalogLocationResolver
        {
            public void Activate(
                UnityEngine.AddressableAssets.ResourceLocators.IResourceLocator locator)
            {
            }

            public void Deactivate(
                UnityEngine.AddressableAssets.ResourceLocators.IResourceLocator locator)
            {
            }

            public bool TryLocate(object key, Type type,
                out IResourceLocation resolved)
            {
                resolved = null;
                throw new InvalidOperationException("locations failed");
            }
        }
    }
}
