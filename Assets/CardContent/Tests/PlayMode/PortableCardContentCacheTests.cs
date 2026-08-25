using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FYP.CardContent.Tests.PlayMode
{
    public sealed class PortableCardContentCacheTests
    {
        private string temporaryRoot;
        private string expectedCachePath;
        private Cache originalCacheForWriting;

        [SetUp]
        public void SetUp()
        {
            originalCacheForWriting = Caching.currentCacheForWriting;
            temporaryRoot = Path.Combine(Path.GetTempPath(), "FYP-PortableCardCache-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporaryRoot);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                Caching.currentCacheForWriting = originalCacheForWriting;
            }
            finally
            {
                try
                {
                    if (!string.IsNullOrEmpty(expectedCachePath))
                    {
                        Cache registered = Caching.GetCacheByPath(expectedCachePath);
                        if (registered.valid && !string.Equals(registered.path,
                                originalCacheForWriting.path,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            Caching.RemoveCache(registered);
                        }
                    }
                }
                finally
                {
                    if (Directory.Exists(temporaryRoot)) Directory.Delete(temporaryRoot, true);
                }
            }
        }

        [UnityTest]
        public IEnumerator SelectForWritingRegistersExactPathAndIsIdempotent()
        {
            string cachePath = Path.Combine(temporaryRoot, "Cards", "cache");
            Directory.CreateDirectory(cachePath);
            expectedCachePath = Path.GetFullPath(cachePath);
            var selector = new UnityCardContentCacheSelector();

            selector.SelectForWriting(cachePath);
            Cache first = Caching.currentCacheForWriting;
            selector.SelectForWriting(cachePath);
            Cache second = Caching.currentCacheForWriting;

            Assert.That(first.valid, Is.True);
            Assert.That(Path.GetFullPath(first.path), Is.EqualTo(expectedCachePath));
            Assert.That(Path.GetFullPath(second.path),
                Is.EqualTo(Path.GetFullPath(first.path)));
            Assert.That(Caching.GetCacheByPath(cachePath).valid, Is.True);
            yield return null;
        }
    }
}
