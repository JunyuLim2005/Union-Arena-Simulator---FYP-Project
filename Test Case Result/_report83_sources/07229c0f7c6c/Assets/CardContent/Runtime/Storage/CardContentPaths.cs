using System;
using System.IO;
using UnityEngine;

namespace FYP.CardContent
{
    internal sealed class CardContentPaths
    {
        private CardContentPaths(string rootPath, bool portable)
        {
            RootPath = Path.GetFullPath(rootPath);
            UsesPortableWindowsCache = portable;
            StagingPath = Path.Combine(RootPath, "staging");
            CatalogsPath = Path.Combine(RootPath, "catalogs");
            CachePath = Path.Combine(RootPath, "cache");
            ActiveVersionPath = Path.Combine(RootPath, "active-version.json");
            ActiveManifestPath = Path.Combine(RootPath, "active-manifest.json");
        }

        internal string RootPath { get; }
        internal string StagingPath { get; }
        internal string CatalogsPath { get; }
        internal string CachePath { get; }
        internal string ActiveVersionPath { get; }
        internal string ActiveManifestPath { get; }
        internal bool UsesPortableWindowsCache { get; }

        internal static CardContentPaths Resolve(RuntimePlatform platform,
            string dataPath, string persistentDataPath)
        {
            if (string.IsNullOrWhiteSpace(persistentDataPath))
                throw new ArgumentException("A persistent data path is required.", nameof(persistentDataPath));
            if (platform != RuntimePlatform.WindowsPlayer)
                return new CardContentPaths(Path.Combine(persistentDataPath, "CardContent"), false);
            if (string.IsNullOrWhiteSpace(dataPath))
                throw new ArgumentException("A Windows Player data path is required.", nameof(dataPath));
            DirectoryInfo executableDirectory = Directory.GetParent(Path.GetFullPath(dataPath));
            if (executableDirectory == null)
                throw new ArgumentException("The Windows Player data path has no executable directory.", nameof(dataPath));
            return new CardContentPaths(Path.Combine(executableDirectory.FullName, "Cards"), true);
        }
    }
}
