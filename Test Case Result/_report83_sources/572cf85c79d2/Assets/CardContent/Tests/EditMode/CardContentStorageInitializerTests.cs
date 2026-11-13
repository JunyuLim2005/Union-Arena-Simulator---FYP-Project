using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentStorageInitializerTests
    {
        private string temporaryRoot;

        [SetUp]
        public void SetUp()
        {
            temporaryRoot = Path.Combine(Path.GetTempPath(), "FYP-CardContentStorage-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(temporaryRoot)) Directory.Delete(temporaryRoot, true);
        }

        [Test]
        public void WindowsStorageCreatesAndSelectsExactCache()
        {
            CardContentPaths paths = WindowsPaths();
            var selector = new RecordingCacheSelector();
            var initializer = new CardContentStorageInitializer(selector);

            initializer.Initialize(paths);
            initializer.Initialize(paths);

            Assert.That(Directory.Exists(paths.RootPath), Is.True);
            Assert.That(Directory.Exists(paths.StagingPath), Is.True);
            Assert.That(Directory.Exists(paths.CatalogsPath), Is.True);
            Assert.That(Directory.Exists(paths.CachePath), Is.True);
            Assert.That(selector.SelectedPaths,
                Is.EqualTo(new[] { paths.CachePath, paths.CachePath }));
        }

        [Test]
        public void CacheFailureNamesPortablePathWithoutFallback()
        {
            CardContentPaths paths = WindowsPaths();
            var selector = new ThrowingCacheSelector(new IOException("denied"));

            InvalidOperationException error = Assert.Throws<InvalidOperationException>(
                () => new CardContentStorageInitializer(selector).Initialize(paths));

            Assert.That(error.Message, Does.Contain(paths.RootPath));
            Assert.That(error.Message, Does.Contain("denied"));
            Assert.That(selector.Attempts, Is.EqualTo(1));
        }

        [TestCase(RuntimePlatform.WindowsEditor)]
        [TestCase(RuntimePlatform.Android)]
        public void NonPortableStorageCreatesRootWithoutSelectingCache(RuntimePlatform platform)
        {
            CardContentPaths paths = CardContentPaths.Resolve(
                platform,
                Path.Combine(temporaryRoot, "FYP_Data"),
                Path.Combine(temporaryRoot, "persistent"));
            var selector = new RecordingCacheSelector();

            new CardContentStorageInitializer(selector).Initialize(paths);

            Assert.That(Directory.Exists(paths.RootPath), Is.True);
            Assert.That(Directory.Exists(paths.StagingPath), Is.True);
            Assert.That(Directory.Exists(paths.CatalogsPath), Is.True);
            Assert.That(Directory.Exists(paths.CachePath), Is.False);
            Assert.That(selector.SelectedPaths, Is.Empty);
        }

        [Test]
        public void StorageRootPath_preserves_the_injected_cards_directory()
        {
            string cardsPath = Path.GetFullPath(Path.Combine(temporaryRoot, "Cards"));

            var environment = new UnityRuntimeEnvironment(cardsPath);

            Assert.That(environment.StorageRootPath, Is.EqualTo(cardsPath));
        }

        private CardContentPaths WindowsPaths()
        {
            return CardContentPaths.Resolve(
                RuntimePlatform.WindowsPlayer,
                Path.Combine(temporaryRoot, "FYP_Data"),
                Path.Combine(temporaryRoot, "persistent"));
        }

        private sealed class RecordingCacheSelector : ICardContentCacheSelector
        {
            public readonly List<string> SelectedPaths = new List<string>();
            public void SelectForWriting(string cachePath) { SelectedPaths.Add(cachePath); }
        }

        private sealed class ThrowingCacheSelector : ICardContentCacheSelector
        {
            private readonly Exception exception;
            public int Attempts { get; private set; }
            public ThrowingCacheSelector(Exception exception) { this.exception = exception; }
            public void SelectForWriting(string cachePath)
            {
                Attempts++;
                throw exception;
            }
        }
    }
}
