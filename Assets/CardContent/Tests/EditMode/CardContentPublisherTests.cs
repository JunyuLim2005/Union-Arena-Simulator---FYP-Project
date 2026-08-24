using System.IO;
using System.Reflection;
using FYP.CardContent.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentPublisherTests
    {
        private const string TempRoot = "Assets/__CardContentPublisherTests";

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(TempRoot);
            AssetDatabase.Refresh();
        }

        [Test]
        public void ConfigureRemoteCatalog_EnablesRemoteJsonCatalog()
        {
            Directory.CreateDirectory(TempRoot);
            AddressableAssetSettings settings =
                AddressableAssetSettings.Create(TempRoot, "Settings", false, true);
            settings.BuildRemoteCatalog = false;
            settings.EnableJsonCatalog = false;

            MethodInfo configure = typeof(CardContentPublisher).GetMethod(
                "ConfigureRemoteCatalog",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.That(configure, Is.Not.Null);
            configure.Invoke(null, new object[] { settings });

            Assert.That(settings.BuildRemoteCatalog, Is.True);
            Assert.That(settings.EnableJsonCatalog, Is.True);
        }

        [Test]
        public void RestoreCatalogOutputSettings_RestoresBothCatalogFlags()
        {
            Directory.CreateDirectory(TempRoot);
            AddressableAssetSettings settings =
                AddressableAssetSettings.Create(TempRoot, "Settings", false, true);
            settings.BuildRemoteCatalog = true;
            settings.EnableJsonCatalog = true;

            MethodInfo restore = typeof(CardContentPublisher).GetMethod(
                "RestoreCatalogOutputSettings",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.That(restore, Is.Not.Null);
            restore.Invoke(null, new object[] { settings, false, false });

            Assert.That(settings.BuildRemoteCatalog, Is.False);
            Assert.That(settings.EnableJsonCatalog, Is.False);
        }
    }
}
