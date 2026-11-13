using System;
using System.IO;
using UnityEngine;

namespace FYP.CardContent
{
    internal interface ICardContentCacheSelector
    {
        void SelectForWriting(string cachePath);
    }

    internal sealed class UnityCardContentCacheSelector : ICardContentCacheSelector
    {
        public void SelectForWriting(string cachePath)
        {
            string fullPath = Path.GetFullPath(cachePath);
            Cache cache = Caching.GetCacheByPath(fullPath);
            if (!cache.valid) cache = Caching.AddCache(fullPath);
            if (!cache.valid)
            {
                throw new InvalidOperationException("Unity rejected the card content cache.");
            }

            if (!string.Equals(Caching.currentCacheForWriting.path, cache.path,
                    StringComparison.OrdinalIgnoreCase))
            {
                Caching.currentCacheForWriting = cache;
            }
        }
    }

    internal sealed class CardContentStorageInitializer
    {
        private readonly ICardContentCacheSelector selector;

        internal CardContentStorageInitializer(ICardContentCacheSelector selector = null)
        {
            this.selector = selector ?? new UnityCardContentCacheSelector();
        }

        internal void Initialize(CardContentPaths paths)
        {
            if (paths == null) throw new ArgumentNullException(nameof(paths));

            try
            {
                Directory.CreateDirectory(paths.RootPath);
                Directory.CreateDirectory(paths.StagingPath);
                Directory.CreateDirectory(paths.CatalogsPath);
                if (!paths.UsesPortableWindowsCache) return;

                Directory.CreateDirectory(paths.CachePath);
                selector.SelectForWriting(paths.CachePath);
            }
            catch (Exception exception) when (exception is IOException ||
                exception is UnauthorizedAccessException ||
                exception is ArgumentException || exception is InvalidOperationException)
            {
                throw new InvalidOperationException(
                    "Card content storage initialization failed at '" +
                    paths.RootPath + "': " + exception.Message, exception);
            }
        }
    }
}
