using System;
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

        [TestCase(false, true)]
        [TestCase(true, false)]
        public void BuildAll_WhenBuildThrows_RestoresOriginalCatalogFlags(
            bool originalBuildRemoteCatalog,
            bool originalEnableJsonCatalog)
        {
            Directory.CreateDirectory(TempRoot);
            AddressableAssetSettings settings =
                AddressableAssetSettings.Create(TempRoot, "Settings", false, true);
            settings.BuildRemoteCatalog = originalBuildRemoteCatalog;
            settings.EnableJsonCatalog = originalEnableJsonCatalog;

            MethodInfo buildAll = typeof(CardContentPublisher).GetMethod(
                "BuildAll",
                BindingFlags.NonPublic | BindingFlags.Static,
                null,
                new[] { typeof(AddressableAssetSettings), typeof(Action) },
                null);
            Action failingBuild = () => throw new InvalidOperationException("expected build failure");

            Assert.That(buildAll, Is.Not.Null);
            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                () => buildAll.Invoke(null, new object[] { settings, failingBuild }));

            Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(exception.InnerException.Message, Is.EqualTo("expected build failure"));
            Assert.That(settings.BuildRemoteCatalog, Is.EqualTo(originalBuildRemoteCatalog));
            Assert.That(settings.EnableJsonCatalog, Is.EqualTo(originalEnableJsonCatalog));
        }
    }
}
