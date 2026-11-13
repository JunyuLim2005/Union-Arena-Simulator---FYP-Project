using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using FYP.CardContent.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.TestTools;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentPublisherTests
    {
        private const string TempRoot = "Assets/__CardContentPublisherTests";

        [TestCase("WindowsPlayer")]
        [TestCase("Android")]
        public void ValidateBuiltDataCatalogRejectsMissingEnglishForBothPlatforms(string platform)
        {
            Directory.CreateDirectory(TempRoot);
            string path = Path.Combine(TempRoot, "catalog.json");
            var entries = new List<UnityEngine.AddressableAssets.ResourceLocators.ContentCatalogDataEntry>
            {
                new UnityEngine.AddressableAssets.ResourceLocators.ContentCatalogDataEntry(
                    typeof(TextAsset), "main.json", "provider", new object[] { "data/ua_cards_unity" })
            };
            void Write() => File.WriteAllText(path, JsonUtility.ToJson(
                new UnityEngine.AddressableAssets.ResourceLocators.ContentCatalogData(entries, "test")));
            void Validate(bool expected)
            {
                try
                {
                    typeof(CardContentPublisher).GetMethod("ValidateBuiltDataCatalog", BindingFlags.Static | BindingFlags.NonPublic)
                        .Invoke(null, new object[] { path, expected, platform });
                }
                catch (TargetInvocationException exception) { throw exception.InnerException; }
            }
            Write();
            Assert.DoesNotThrow(() => Validate(false));
            Assert.That(() => Validate(true),
                Throws.InvalidOperationException.With.Message.Contains("data/ua_card_text_en"));
            entries.Add(new UnityEngine.AddressableAssets.ResourceLocators.ContentCatalogDataEntry(
                typeof(TextAsset), "english.json", "provider", new object[] { "data/ua_card_text_en" }));
            Write();
            Assert.DoesNotThrow(() => Validate(true));
            entries.RemoveAt(0);
            Write();
            Assert.That(() => Validate(true),
                Throws.InvalidOperationException.With.Message.Contains("data/ua_cards_unity"));
        }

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
            Assert.That(
                settings.profileSettings.GetValueByName(
                    settings.activeProfileId,
                    "CardContent.CatalogLineageLoadPath"),
                Is.EqualTo(
                    "https://github.com/JunyuLim2005/FYP-CardContent/releases/download/STEIN_GATE/"));
            Assert.That(
                settings.RemoteCatalogLoadPath.GetName(settings),
                Is.EqualTo("CardContent.CatalogLineageLoadPath"));
        }

        [TestCase(1, "WindowsPlayer", true, false, null)]
        [TestCase(1, "Android", true, false, null)]
        [TestCase(2, "WindowsPlayer", false, true,
            "addressables-content-state-windows.bin")]
        [TestCase(2, "Android", false, true,
            "addressables-content-state-android.bin")]
        public void BuildAddressablesContent_SelectsFullMigrationOrContentUpdate(
            int schemaVersion,
            string platform,
            bool expectedFullBuild,
            bool expectedUpdateBuild,
            string expectedStateName)
        {
            Directory.CreateDirectory(TempRoot);
            AddressableAssetSettings settings =
                AddressableAssetSettings.Create(TempRoot, "Settings", false, true);
            string baselineRoot = Path.Combine(TempRoot, "baseline");
            Directory.CreateDirectory(baselineRoot);
            if (expectedStateName != null)
                File.WriteAllText(Path.Combine(baselineRoot, expectedStateName), "state");
            var previous = new CardContentManifest
            {
                SchemaVersion = schemaVersion,
                ContentVersion = schemaVersion == 1 ? "STEIN_GATE" : "cards-v2",
                Platform = platform
            };
            bool fullBuild = false;
            bool updateBuild = false;
            string observedStatePath = null;
            Func<AddressableAssetSettings, AddressablesPlayerBuildResult> full = _ =>
            {
                fullBuild = true;
                return new AddressablesPlayerBuildResult();
            };
            Func<AddressableAssetSettings, string, AddressablesPlayerBuildResult> update =
                (_, statePath) =>
                {
                    updateBuild = true;
                    observedStatePath = statePath;
                    return new AddressablesPlayerBuildResult();
                };
            MethodInfo selectBuild = typeof(CardContentPublisher).GetMethod(
                "BuildAddressablesContent",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.That(selectBuild, Is.Not.Null);
            selectBuild.Invoke(
                null,
                new object[]
                {
                    settings,
                    previous,
                    baselineRoot,
                    platform,
                    full,
                    update
                });

            Assert.That(fullBuild, Is.EqualTo(expectedFullBuild));
            Assert.That(updateBuild, Is.EqualTo(expectedUpdateBuild));
            Assert.That(
                observedStatePath,
                expectedStateName == null
                    ? Is.Null
                    : Is.EqualTo(Path.Combine(baselineRoot, expectedStateName)));
        }

        [Test]
        public void BuildAddressablesContent_RejectsMissingPlatformStateBeforeUpdate()
        {
            Directory.CreateDirectory(TempRoot);
            AddressableAssetSettings settings =
                AddressableAssetSettings.Create(TempRoot, "Settings", false, true);
            string baselineRoot = Path.Combine(TempRoot, "baseline");
            Directory.CreateDirectory(baselineRoot);
            var previous = new CardContentManifest
            {
                SchemaVersion = 2,
                ContentVersion = "cards-v2",
                Platform = "Android"
            };
            bool buildInvoked = false;
            Func<AddressableAssetSettings, AddressablesPlayerBuildResult> full = _ =>
            {
                buildInvoked = true;
                return new AddressablesPlayerBuildResult();
            };
            Func<AddressableAssetSettings, string, AddressablesPlayerBuildResult> update =
                (_, __) =>
                {
                    buildInvoked = true;
                    return new AddressablesPlayerBuildResult();
                };
            MethodInfo selectBuild = typeof(CardContentPublisher).GetMethod(
                "BuildAddressablesContent",
                BindingFlags.NonPublic | BindingFlags.Static);

            Assert.That(selectBuild, Is.Not.Null);
            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                () => selectBuild.Invoke(
                    null,
                    new object[]
                    {
                        settings,
                        previous,
                        baselineRoot,
                        "Android",
                        full,
                        update
                    }));

            Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(
                exception.InnerException.Message,
                Does.Contain("addressables-content-state-android.bin"));
            Assert.That(buildInvoked, Is.False);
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
                    typeof(Action),
                    typeof(Action)
                },
                null);
            Action validateCardData = () => { };
            Action failingBuild = () => throw new InvalidOperationException("expected build failure");

            Assert.That(buildAll, Is.Not.Null);
            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                () => buildAll.Invoke(
                    null,
                    new object[] { settings, true, getSymbols, validateCardData, failingBuild }));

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
            bool validationInvoked = false;
            Func<NamedBuildTarget, string[]> getSymbols = target =>
                target == NamedBuildTarget.Standalone
                    ? (standaloneHasSymbol ? new[] { "ENABLE_JSON_CATALOG" } : Array.Empty<string>())
                    : (androidHasSymbol ? new[] { "ENABLE_JSON_CATALOG" } : Array.Empty<string>());
            Action build = () => buildInvoked = true;
            Action validateCardData = () => validationInvoked = true;
            MethodInfo buildAll = typeof(CardContentPublisher).GetMethod(
                "BuildAll",
                BindingFlags.NonPublic | BindingFlags.Static,
                null,
                new[]
                {
                    typeof(AddressableAssetSettings),
                    typeof(bool),
                    typeof(Func<NamedBuildTarget, string[]>),
                    typeof(Action),
                    typeof(Action)
                },
                null);

            Assert.That(buildAll, Is.Not.Null);
            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                () => buildAll.Invoke(
                    null,
                    new object[]
                    {
                        settings,
                        jsonCatalogCompiled,
                        getSymbols,
                        validateCardData,
                        build
                    }));

            Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(exception.InnerException.Message, Does.Contain(expectedMessage));
            Assert.That(validationInvoked, Is.False);
            Assert.That(buildInvoked, Is.False);
        }

        [Test]
        public void BuildAll_WhenCardDataValidationFails_RejectsBeforeBuild()
        {
            Directory.CreateDirectory(TempRoot);
            AddressableAssetSettings settings =
                AddressableAssetSettings.Create(TempRoot, "Settings", false, true);
            settings.EnableJsonCatalog = true;
            settings.BuildRemoteCatalog = false;
            bool buildInvoked = false;
            Action validateCardData = () =>
                throw new InvalidOperationException("card conflict");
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
                    typeof(Action),
                    typeof(Action)
                },
                null);

            Assert.That(buildAll, Is.Not.Null);
            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                () => buildAll.Invoke(
                    null,
                    new object[]
                    {
                        settings,
                        true,
                        new Func<NamedBuildTarget, string[]>(
                            target => new[] { "ENABLE_JSON_CATALOG" }),
                        validateCardData,
                        build
                    }));

            Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(exception.InnerException.Message, Is.EqualTo("card conflict"));
            Assert.That(buildInvoked, Is.False);
            Assert.That(settings.BuildRemoteCatalog, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ValidateProductionCatalogs_RejectsMissingOrDifferentMirrorBeforePython(
            bool writeDifferent)
        {
            string projectRoot = Path.GetFullPath(TempRoot);
            string resources = Path.Combine(
                projectRoot,
                "Assets",
                "Resources",
                "UA-Cards");
            string remote = Path.Combine(
                projectRoot,
                "Assets",
                "RemoteContent",
                "UA-Cards",
                "data");
            Directory.CreateDirectory(resources);
            Directory.CreateDirectory(remote);
            File.WriteAllText(
                Path.Combine(resources, "ua_cards_unity.json"),
                "[{\"CardId\":\"UA01BT/TST-1-001C\"}]");
            if (writeDifferent)
            {
                File.WriteAllText(
                    Path.Combine(remote, "ua_cards_unity.json"),
                    "[{\"CardId\":\"different\"}]");
            }

            Type gate = typeof(CardContentPublisher).Assembly.GetType(
                "FYP.CardContent.Editor.CardIdentityPublishGate");
            MethodInfo validate = gate?.GetMethod(
                "ValidateProductionCatalogs",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(validate, Is.Not.Null);
            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                () => validate.Invoke(null, new object[] { projectRoot }));
            Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(
                exception.InnerException.Message,
                Does.Contain("Remote card data mirror"));
        }

        [Test]
        public void BuildAll_ValidatesCardDataBeforeConfiguringAndBuilding()
        {
            Directory.CreateDirectory(TempRoot);
            AddressableAssetSettings settings =
                AddressableAssetSettings.Create(TempRoot, "Settings", false, true);
            settings.EnableJsonCatalog = true;
            settings.BuildRemoteCatalog = false;
            var calls = new List<string>();
            Action validateCardData = () =>
            {
                calls.Add("validate");
                Assert.That(settings.BuildRemoteCatalog, Is.False);
            };
            Action build = () =>
            {
                calls.Add("build");
                Assert.That(settings.BuildRemoteCatalog, Is.True);
            };
            MethodInfo buildAll = typeof(CardContentPublisher).GetMethod(
                "BuildAll",
                BindingFlags.NonPublic | BindingFlags.Static,
                null,
                new[]
                {
                    typeof(AddressableAssetSettings),
                    typeof(bool),
                    typeof(Func<NamedBuildTarget, string[]>),
                    typeof(Action),
                    typeof(Action)
                },
                null);

            Assert.That(buildAll, Is.Not.Null);
            buildAll.Invoke(
                null,
                new object[]
                {
                    settings,
                    true,
                    new Func<NamedBuildTarget, string[]>(
                        target => new[] { "ENABLE_JSON_CATALOG" }),
                    validateCardData,
                    build
                });

            Assert.That(calls, Is.EqualTo(new[] { "validate", "build" }));
            Assert.That(settings.BuildRemoteCatalog, Is.False);
        }

        [Test]
        public void RunPlatformBuilds_LogsAndRunsWindowsBeforeAndroid()
        {
            MethodInfo run = typeof(CardContentPublisher).GetMethod(
                "RunPlatformBuilds",
                BindingFlags.NonPublic | BindingFlags.Static);
            var calls = new List<string>();

            Assert.That(run, Is.Not.Null);
            LogAssert.Expect(
                LogType.Log,
                "[CardContentProgress] [4/7] Building Windows Addressables...");
            LogAssert.Expect(
                LogType.Log,
                "[CardContentProgress] [4/7] Windows Addressables build complete.");
            LogAssert.Expect(
                LogType.Log,
                "[CardContentProgress] [5/7] Building Android Addressables...");
            LogAssert.Expect(
                LogType.Log,
                "[CardContentProgress] [5/7] Android Addressables build complete.");
            run.Invoke(null, new object[]
            {
                new Action(() => calls.Add("Windows")),
                new Action(() => calls.Add("Android"))
            });

            Assert.That(calls, Is.EqualTo(new[] { "Windows", "Android" }));
        }

        [Test]
        public void RunPlatformBuilds_WhenWindowsFails_DoesNotRunAndroid()
        {
            MethodInfo run = typeof(CardContentPublisher).GetMethod(
                "RunPlatformBuilds",
                BindingFlags.NonPublic | BindingFlags.Static);
            bool androidRan = false;

            Assert.That(run, Is.Not.Null);
            LogAssert.Expect(
                LogType.Log,
                "[CardContentProgress] [4/7] Building Windows Addressables...");
            TargetInvocationException exception =
                Assert.Throws<TargetInvocationException>(() => run.Invoke(
                    null,
                    new object[]
                    {
                        new Action(() => throw new InvalidOperationException("Windows failed")),
                        new Action(() => androidRan = true)
                    }));

            Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(exception.InnerException.Message, Is.EqualTo("Windows failed"));
            Assert.That(androidRan, Is.False);
        }

        [Test]
        public void BuildAddressablesContent_UpdateCatalogUsesBaselineVersionFromCurrentBuildInsteadOfCurrentPlayerVersion()
        {
            AddressableAssetSettings settings = CreateRemoteCatalogSettings(out string remoteBuildRoot);
            settings.OverridePlayerVersion = "current-player";
            string baselineRoot = Path.Combine(TempRoot, "baseline");
            Directory.CreateDirectory(baselineRoot);
            string statePath = Path.Combine(baselineRoot, "addressables-content-state-windows.bin");
            using (var stream = File.Create(statePath))
                new System.Runtime.Serialization.Formatters.Binary.BinaryFormatter().Serialize(
                    stream, new AddressablesContentState { playerVersion = "baseline-player" });
            File.WriteAllText(Path.Combine(remoteBuildRoot, "catalog_current-player.json"), "stale current version");
            File.WriteAllText(Path.Combine(remoteBuildRoot, "catalog_another-old-player.json"), "stale other version");
            var previous = new CardContentManifest { SchemaVersion = 2, Platform = "WindowsPlayer" };
            Func<AddressableAssetSettings, AddressablesPlayerBuildResult> full = _ =>
                throw new AssertionException("An update must not run a full build.");
            Func<AddressableAssetSettings, string, AddressablesPlayerBuildResult> update = (_, selectedState) =>
            {
                Assert.That(selectedState, Is.EqualTo(statePath));
                AddressablesContentState state = ContentUpdateScript.LoadContentState(selectedState);
                Assert.That(state.playerVersion, Is.Not.EqualTo(settings.PlayerBuildVersion));
                string output = Path.Combine(remoteBuildRoot, "catalog_" + state.playerVersion + ".json");
                File.WriteAllText(output, "current update catalog");
                var built = new AddressablesPlayerBuildResult { IsUpdateContentBuild = true, FileRegistry = new FileRegistry() };
                built.FileRegistry.AddFile(output);
                return built;
            };
            MethodInfo selectBuild = typeof(CardContentPublisher).GetMethod(
                "BuildAddressablesContent", BindingFlags.NonPublic | BindingFlags.Static);
            var result = (AddressablesPlayerBuildResult)selectBuild.Invoke(
                null, new object[] { settings, previous, baselineRoot, "WindowsPlayer", full, update });

            string catalog = RequireCatalog(settings, result);

            Assert.That(Path.GetFullPath(catalog), Is.EqualTo(Path.Combine(remoteBuildRoot, "catalog_baseline-player.json")));
            Assert.That(File.ReadAllText(catalog), Is.EqualTo("current update catalog"));
        }

        [TestCase("missing-registry")]
        [TestCase("unregistered")]
        [TestCase("binary")]
        [TestCase("missing-file")]
        [TestCase("outside-root")]
        [TestCase("local-catalog")]
        [TestCase("ambiguous")]
        public void RequireRemoteCatalogJsonPath_RejectsOutputNotProvenByThisBuild(string invalidOutput)
        {
            AddressableAssetSettings settings = CreateRemoteCatalogSettings(out string remoteBuildRoot);
            string stalePath = Path.Combine(remoteBuildRoot, "catalog_0.1.0.json");
            File.WriteAllText(stalePath, "stale catalog must not be selected");
            var result = new AddressablesPlayerBuildResult { FileRegistry = new FileRegistry() };
            if (invalidOutput == "missing-registry") result.FileRegistry = null;
            else if (invalidOutput != "unregistered")
            {
                string candidate = invalidOutput == "binary" ? Path.ChangeExtension(stalePath, ".bin")
                    : invalidOutput == "outside-root" ? Path.GetFullPath(Path.Combine(TempRoot, "catalog_outside.json"))
                    : invalidOutput == "local-catalog" ? Path.Combine(remoteBuildRoot, "catalog.json")
                    : Path.Combine(remoteBuildRoot, "catalog_baseline-player.json");
                if (invalidOutput != "missing-file") File.WriteAllText(candidate, "candidate");
                result.FileRegistry.AddFile(candidate);
                if (invalidOutput == "ambiguous") result.FileRegistry.AddFile(stalePath);
            }

            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                () => RequireCatalog(settings, result));

            Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(exception.InnerException.Message, Does.Contain("JSON remote catalog"));
        }

        [Test]
        public void RequireRemoteCatalogJsonPath_RejectsBinaryFallbackAndReturnsExpectedJson()
        {
            AddressableAssetSettings settings = CreateRemoteCatalogSettings(out string remoteBuildRoot);
            string binaryPath = Path.Combine(remoteBuildRoot, "catalog_0.1.0.bin");
            string expectedJsonPath = Path.Combine(remoteBuildRoot, "catalog_0.1.0.json");
            File.WriteAllText(binaryPath, "binary fallback must not be accepted");
            var result = new AddressablesPlayerBuildResult { FileRegistry = new FileRegistry() };
            result.FileRegistry.AddFile(binaryPath);

            TargetInvocationException missingJson = Assert.Throws<TargetInvocationException>(
                () => RequireCatalog(settings, result));
            Assert.That(missingJson.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(missingJson.InnerException.Message, Does.Contain("JSON remote catalog"));

            File.WriteAllText(expectedJsonPath, "{}");
            result.FileRegistry.AddFile(expectedJsonPath);
            string resolvedPath = RequireCatalog(settings, result);

            Assert.That(Path.GetFullPath(resolvedPath), Is.EqualTo(Path.GetFullPath(expectedJsonPath)));
        }

        private static AddressableAssetSettings CreateRemoteCatalogSettings(out string remoteBuildRoot)
        {
            Directory.CreateDirectory(TempRoot);
            AddressableAssetSettings settings = AddressableAssetSettings.Create(TempRoot, "Settings", false, true);
            settings.OverridePlayerVersion = "0.1.0";
            remoteBuildRoot = Path.GetFullPath(Path.Combine(TempRoot, "ServerData"));
            Directory.CreateDirectory(remoteBuildRoot);
            settings.profileSettings.SetValue(
                settings.activeProfileId, AddressableAssetSettings.kRemoteBuildPath, remoteBuildRoot);
            settings.RemoteCatalogBuildPath = new ProfileValueReference();
            settings.RemoteCatalogBuildPath.SetVariableByName(settings, AddressableAssetSettings.kRemoteBuildPath);
            return settings;
        }

        private static string RequireCatalog(AddressableAssetSettings settings, AddressablesPlayerBuildResult result)
        {
            MethodInfo requireCatalog = typeof(CardContentPublisher).GetMethod(
                "RequireRemoteCatalogJsonPath", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(requireCatalog, Is.Not.Null);
            return (string)requireCatalog.Invoke(null, new object[] { settings, result });
        }

        [Test]
        public void MoveDirectoryAtomicallyWithRetry_RetriesIoExceptionsThenMoves()
        {
            string source = CreateMoveSource();
            string destination = Path.Combine(TempRoot, "published");
            int moveAttempts = 0;
            var delays = new List<int>();
            Action<string, string> move = (from, to) =>
            {
                moveAttempts++;
                if (moveAttempts < 3) throw new IOException("temporarily locked");
                Directory.Move(from, to);
            };

            InvokeMoveWithRetry(source, destination, move, delays.Add, new[] { 10, 20, 40 });

            Assert.That(moveAttempts, Is.EqualTo(3));
            Assert.That(delays, Is.EqualTo(new[] { 10, 20 }));
            Assert.That(Directory.Exists(source), Is.False);
            Assert.That(File.ReadAllText(Path.Combine(destination, "payload.txt")), Is.EqualTo("payload"));
        }

        [Test]
        public void MoveDirectoryAtomicallyWithRetry_WhenDestinationAppears_NeverOverwrites()
        {
            string source = CreateMoveSource();
            string destination = Path.Combine(TempRoot, "published");
            int moveAttempts = 0;
            int delayCount = 0;
            Action<string, string> move = (from, to) =>
            {
                moveAttempts++;
                Directory.CreateDirectory(to);
                File.WriteAllText(Path.Combine(to, "owner.txt"), "existing immutable release");
                throw new IOException("destination appeared while source was locked");
            };

            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                () => InvokeMoveWithRetry(
                    source,
                    destination,
                    move,
                    _ => delayCount++,
                    new[] { 10, 20 }));

            Assert.That(exception.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(exception.InnerException.Message, Does.Contain("immutable publish root"));
            Assert.That(moveAttempts, Is.EqualTo(1));
            Assert.That(delayCount, Is.Zero);
            Assert.That(Directory.Exists(source), Is.True);
            Assert.That(File.ReadAllText(Path.Combine(destination, "owner.txt")),
                Is.EqualTo("existing immutable release"));
        }

        [Test]
        public void MoveDirectoryAtomicallyWithRetry_NonIoFailureIsNotRetried()
        {
            string source = CreateMoveSource();
            string destination = Path.Combine(TempRoot, "published");
            int moveAttempts = 0;
            int delayCount = 0;
            Action<string, string> move = (_, __) =>
            {
                moveAttempts++;
                throw new UnauthorizedAccessException("permanent denial");
            };

            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                () => InvokeMoveWithRetry(
                    source,
                    destination,
                    move,
                    _ => delayCount++,
                    new[] { 10, 20 }));

            Assert.That(exception.InnerException, Is.TypeOf<UnauthorizedAccessException>());
            Assert.That(exception.InnerException.Message, Is.EqualTo("permanent denial"));
            Assert.That(moveAttempts, Is.EqualTo(1));
            Assert.That(delayCount, Is.Zero);
            Assert.That(Directory.Exists(source), Is.True);
            Assert.That(Directory.Exists(destination), Is.False);
        }

        [Test]
        public void MoveDirectoryAtomicallyWithRetry_WhenRetriesExhausted_PreservesSource()
        {
            string source = CreateMoveSource();
            string destination = Path.Combine(TempRoot, "published");
            int moveAttempts = 0;
            var delays = new List<int>();
            Action<string, string> move = (_, __) =>
            {
                moveAttempts++;
                throw new IOException("still locked");
            };

            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                () => InvokeMoveWithRetry(
                    source,
                    destination,
                    move,
                    delays.Add,
                    new[] { 10, 20 }));

            Assert.That(exception.InnerException, Is.TypeOf<IOException>());
            Assert.That(exception.InnerException.Message, Does.Contain("3 attempts"));
            Assert.That(moveAttempts, Is.EqualTo(3));
            Assert.That(delays, Is.EqualTo(new[] { 10, 20 }));
            Assert.That(Directory.Exists(source), Is.True);
            Assert.That(Directory.Exists(destination), Is.False);
        }

        private static string CreateMoveSource()
        {
            string source = Path.Combine(TempRoot, "release");
            Directory.CreateDirectory(source);
            File.WriteAllText(Path.Combine(source, "payload.txt"), "payload");
            AssetDatabase.Refresh();
            return source;
        }

        private static void InvokeMoveWithRetry(
            string source,
            string destination,
            Action<string, string> move,
            Action<int> delay,
            int[] backoffMilliseconds)
        {
            MethodInfo moveWithRetry = typeof(CardContentPublisher).GetMethod(
                "MoveDirectoryAtomicallyWithRetry",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(moveWithRetry, Is.Not.Null);
            moveWithRetry.Invoke(
                null,
                new object[] { source, destination, move, delay, backoffMilliseconds });
        }
    }
}
