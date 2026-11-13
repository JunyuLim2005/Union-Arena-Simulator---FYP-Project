using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentPathsTests
    {
        [Test]
        public void WindowsPlayerUsesCardsBesideExecutable()
        {
            CardContentPaths paths = CardContentPaths.Resolve(
                RuntimePlatform.WindowsPlayer, @"D:\Games\FYP\FYP_Data",
                @"C:\Users\Player\AppData\LocalLow\DefaultCompany\FYP");
            Assert.That(paths.RootPath,
                Is.EqualTo(Path.GetFullPath(@"D:\Games\FYP\Cards")));
            Assert.That(paths.StagingPath, Is.EqualTo(Path.Combine(paths.RootPath, "staging")));
            Assert.That(paths.CatalogsPath, Is.EqualTo(Path.Combine(paths.RootPath, "catalogs")));
            Assert.That(paths.CachePath, Is.EqualTo(Path.Combine(paths.RootPath, "cache")));
            Assert.That(paths.ActiveVersionPath, Is.EqualTo(Path.Combine(paths.RootPath, "active-version.json")));
            Assert.That(paths.ActiveManifestPath, Is.EqualTo(Path.Combine(paths.RootPath, "active-manifest.json")));
            Assert.That(paths.UsesPortableWindowsCache, Is.True);
        }

        [TestCase(RuntimePlatform.WindowsEditor)]
        [TestCase(RuntimePlatform.Android)]
        public void NonWindowsPlayerUsesPersistentCardContent(RuntimePlatform platform)
        {
            string persistent = Path.GetFullPath(Path.Combine("Temp", "PlayerData"));
            CardContentPaths paths = CardContentPaths.Resolve(
                platform, Path.GetFullPath("Assets"), persistent);
            Assert.That(paths.RootPath,
                Is.EqualTo(Path.Combine(persistent, "CardContent")));
            Assert.That(paths.UsesPortableWindowsCache, Is.False);
        }
    }
}
