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
        private Cache originalCacheForWriting;
        private Cache testCache;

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
            Caching.currentCacheForWriting = originalCacheForWriting;
            if (testCache.valid) Caching.RemoveCache(testCache);
            if (Directory.Exists(temporaryRoot)) Directory.Delete(temporaryRoot, true);
        }

        [UnityTest]
        public IEnumerator SelectForWritingRegistersExactPathAndIsIdempotent()
        {
            string cachePath = Path.Combine(temporaryRoot, "Cards", "cache");
            Directory.CreateDirectory(cachePath);
            var selector = new UnityCardContentCacheSelector();

            selector.SelectForWriting(cachePath);
            Cache first = Caching.currentCacheForWriting;
            testCache = first;
            selector.SelectForWriting(cachePath);
            Cache second = Caching.currentCacheForWriting;

            Assert.That(first.valid, Is.True);
            Assert.That(Path.GetFullPath(first.path), Is.EqualTo(Path.GetFullPath(cachePath)));
            Assert.That(Path.GetFullPath(second.path),
                Is.EqualTo(Path.GetFullPath(first.path)));
            Assert.That(Caching.GetCacheByPath(cachePath).valid, Is.True);
            yield return null;
        }
    }
}
