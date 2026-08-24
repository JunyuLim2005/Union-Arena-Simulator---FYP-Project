using System;
using System.IO;
using System.Reflection;
using FYP.CardContent.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;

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

        [TestCase(false)]
        [TestCase(true)]
        public void ConfigureRemoteCatalog_EnablesRemoteCatalogWithoutChangingJsonFormat(
            bool enableJsonCatalog)
        {
            Directory.CreateDirectory(TempRoot);
            AddressableAssetSettings settings =
                AddressableAssetSettings.Create(TempRoot, "Settings", false, true);
            settings.BuildRemoteCatalog = false;
            settings.EnableJsonCatalog = enableJsonCatalog;

            MethodInfo configure = typeof(CardContentPublisher).GetMethod(
                "ConfigureRemoteCatalog",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.That(configure, Is.Not.Null);
            configure.Invoke(null, new object[] { settings });

            Assert.That(settings.BuildRemoteCatalog, Is.True);
            Assert.That(settings.EnableJsonCatalog, Is.EqualTo(enableJsonCatalog));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BuildAll_WhenBuildThrows_RestoresOnlyTemporaryRemoteCatalogFlag(
            bool originalBuildRemoteCatalog)
        {
            Directory.CreateDirectory(TempRoot);
            AddressableAssetSettings settings =
                AddressableAssetSettings.Create(TempRoot, "Settings", false, true);
            settings.BuildRemoteCatalog = originalBuildRemoteCatalog;
            settings.EnableJsonCatalog = true;
            Func<NamedBuildTarget, string[]> getSymbols =
                target => new[] { "ENABLE_JSON_CATALOG" };

            MethodInfo buildAll = typeof(CardContentPublisher).GetMethod(
                "BuildAll",
                BindingFlags.NonPublic | BindingFlags.Static,
                null,
                new[]
                {
                    typeof(AddressableAssetSettings),
                    typeof(bool),
                    typeof(Func<NamedBuildTarget, string[]>),
                    typeof(Action)
                },
                null);
            Action failingBuild = () => throw new InvalidOperationException("expected build failure");

            Assert.That(buildAll, Is.Not.Null);
            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                () => buildAll.Invoke(null, new object[] { settings, true, getSymbols, failingBuild }));

            Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(exception.InnerException.Message, Is.EqualTo("expected build failure"));
            Assert.That(settings.BuildRemoteCatalog, Is.EqualTo(originalBuildRemoteCatalog));
            Assert.That(settings.EnableJsonCatalog, Is.True);
        }

        [TestCase(false, true, true, true, "EnableJsonCatalog")]
        [TestCase(true, false, true, true, "current Editor assembly")]
        [TestCase(true, true, false, true, "Standalone")]
        [TestCase(true, true, true, false, "Android")]
        public void BuildAll_WhenJsonCatalogContractIsMissing_RejectsBeforeBuild(
            bool enableJsonCatalog,
            bool jsonCatalogCompiled,
            bool standaloneHasSymbol,
            bool androidHasSymbol,
            string expectedMessage)
        {
            Directory.CreateDirectory(TempRoot);
            AddressableAssetSettings settings =
                AddressableAssetSettings.Create(TempRoot, "Settings", false, true);
            settings.EnableJsonCatalog = enableJsonCatalog;
            bool buildInvoked = false;
            Func<NamedBuildTarget, string[]> getSymbols = target =>
                target == NamedBuildTarget.Standalone
                    ? (standaloneHasSymbol ? new[] { "ENABLE_JSON_CATALOG" } : Array.Empty<string>())
                    : (androidHasSymbol ? new[] { "ENABLE_JSON_CATALOG" } : Array.Empty<string>());
            Action build = () => buildInvoked = true;
            MethodInfo buildAll = typeof(CardContentPublisher).GetMethod(
                "BuildAll",
                BindingFlags.NonPublic | BindingFlags.Static,
                null,
                new[]
                {
                    typeof(AddressableAssetSettings),
                    typeof(bool),
                    typeof(Func<NamedBuildTarget, string[]>),
                    typeof(Action)
                },
                null);

            Assert.That(buildAll, Is.Not.Null);
            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                () => buildAll.Invoke(
                    null,
                    new object[] { settings, jsonCatalogCompiled, getSymbols, build }));

            Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(exception.InnerException.Message, Does.Contain(expectedMessage));
            Assert.That(buildInvoked, Is.False);
        }

        [Test]
        public void RequireRemoteCatalogJsonPath_RejectsBinaryFallbackAndReturnsExpectedJson()
        {
            Directory.CreateDirectory(TempRoot);
            AddressableAssetSettings settings =
                AddressableAssetSettings.Create(TempRoot, "Settings", false, true);
            string remoteBuildRoot = Path.GetFullPath(Path.Combine(TempRoot, "ServerData"));
            Directory.CreateDirectory(remoteBuildRoot);
            settings.profileSettings.SetValue(
                settings.activeProfileId,
                AddressableAssetSettings.kRemoteBuildPath,
                remoteBuildRoot);
            settings.RemoteCatalogBuildPath = new ProfileValueReference();
            settings.RemoteCatalogBuildPath.SetVariableByName(
                settings,
                AddressableAssetSettings.kRemoteBuildPath);
            string binaryPath = Path.Combine(remoteBuildRoot, "catalog_0.1.0.bin");
            string expectedJsonPath = Path.Combine(remoteBuildRoot, "catalog_0.1.0.json");
            File.WriteAllText(binaryPath, "binary fallback must not be accepted");
            MethodInfo requireCatalog = typeof(CardContentPublisher).GetMethod(
                "RequireRemoteCatalogJsonPath",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.That(requireCatalog, Is.Not.Null);
            TargetInvocationException missingJson = Assert.Throws<TargetInvocationException>(
                () => requireCatalog.Invoke(null, new object[] { settings, "0.1.0" }));
            Assert.That(missingJson.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(missingJson.InnerException.Message, Does.Contain(expectedJsonPath));

            File.WriteAllText(expectedJsonPath, "{}");
            string resolvedPath = (string)requireCatalog.Invoke(
                null,
                new object[] { settings, "0.1.0" });

            Assert.That(Path.GetFullPath(resolvedPath), Is.EqualTo(Path.GetFullPath(expectedJsonPath)));
        }
    }
}
