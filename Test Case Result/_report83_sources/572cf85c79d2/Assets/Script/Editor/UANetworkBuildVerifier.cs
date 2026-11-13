using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using FYP.CardContent;
using FYP.CardContent.Editor;
using FYP.UA.MatchCore;
using FYP.UA.Network.Adapters;
using FYP.UA.Networking;
using FYP.UA.Presentation;
using Newtonsoft.Json.Linq;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.UA.Editor
{
    public static class UANetworkBuildVerifier
    {
        private const string RequiredUnityVersion = "6000.3.9f1";
        private const int RequiredMaximumPayloadBytes = 256 * 1024;
        private const string SuccessMarker = "UA_NETWORK_BUILD_VERIFY_OK";

        private static readonly IReadOnlyDictionary<string, string>
            RequiredPackages = new Dictionary<string, string>
            {
                ["com.unity.netcode.gameobjects"] = "2.7.0",
                ["com.unity.services.multiplayer"] = "2.4.1",
                ["com.unity.transport"] = "2.7.4",
                ["com.unity.multiplayer.playmode"] = "1.6.3",
                ["com.unity.multiplayer.tools"] = "2.2.6"
            };


        private static readonly string[] RequiredStrictTests =
        {
            "RoomCodecRejectsEveryAmbiguousOrUnsupportedWireShape",
            "ReconnectCodecRejectsMalformedShapeMatrixForEveryKind",
            "MalformedMissingInvalidTrailingAndOversizedCommandsReject",
            "SnapshotRejectsTrailingOversizedAndInvalidViewerInput",
            "EverySupportedCommandRoundTrips",
            "AllowedInjectedSocketSeamCompletesFaultedLanMatch",
            "RealNgoHostDropDuringMatchEndsClientWithoutMigration"
        };

        private static readonly string[] RequiredVerifierTests =
        {
            "OfficialSnapshotLoadsExpectedLimitsAndReleasedCard",
            "DuplicateRestrictionCardNumberIsRejected",
            "ProductionRestrictionSnapshotPassesStrictVerification",
            "InvalidSnapshotMetadataIsRejected",
            "WrongUnityVersionFailsClosed",
            "WrongManifestOrResolvedPackageFailsClosed",
            "WrongMultiplayerServicesVersionFailsClosed",
            "OnlinePlatformAdapterImplementsContract",
            "WrongBuildSceneOrderFailsClosed",
            "MissingOrDuplicateRequiredComponentFailsClosed",
            "MissingSerializedReferenceFailsClosed",
            "WrongDeckCountOrExactRuleCoverageFailsClosed",
            "AnyPrivacyViolationFailsClosed",
            "ForbiddenWireObjectAndPublicRawBytesFailClosed",
            "PublicNgoClientIdSeamFailsClosed",
            "HostPersistedRawReconnectTokenFailsClosed",
            "MissingCommandOrDiscriminatorFailsClosed",
            "WrongProtocolVersionPayloadOrStrictTestDiscoveryFailsClosed",
            "CommentedFakeDoesNotSatisfyAssemblyTestDiscovery",
            "ActualCollectorIncludesMatchCorePublicSnapshotGraph",
            "ExecutedCommandRoundTripCorpusCoversEveryConcreteCommand",
            "NameValidationRejectsEmptyRichTextAndControls",
            "RoomIsJoinableOnlyWhileCompatibleWaitingAndNotFull",
            "JoinRevalidatesAndCleansPartialMembershipOnAttachFailure",
            "MembershipOperationsSerializeAndLeaveIsIdempotent",
            "AcceptedDeckRefreshesReconnectGrantAfterLateHandlerAttach",
            "ClientDisconnectReconnectsSessionThenReattachesNgo",
            "OnlineLobbyContainsNoIpOrPortControls"
        };

        public static void Verify()
        {
            try
            {
                VerifyProject();
                Debug.Log(SuccessMarker);
            }
            catch (Exception exception)
            {
                Debug.LogError("UA_NETWORK_BUILD_VERIFY_FAILED: " +
                    exception.Message);
                throw;
            }
        }

        internal static void VerifyProject()
        {
            ValidateUnityVersion(Application.unityVersion);
            string projectRoot = Directory.GetParent(Application.dataPath)
                ?.FullName ?? throw new InvalidOperationException(
                    "Unity project root is unavailable.");
            ValidateProjectPackages(projectRoot);
            ValidateBuildSettingsAndScenes();
            LoadProductionRestrictions();

            EvaRedDeckDefinition deck = LoadProductionDeck();
            EvaRedRuleRegistry rules = EvaRedRuleRegistry.Create();
            ValidateDeckAndRuleCoverage(deck.CardIds.Count,
                deck.CardIds.Distinct(StringComparer.Ordinal), rules.CardIds);
            ValidateProductionSnapshots(deck);

            Assembly networkingAssembly = typeof(UANetworkCoordinator).Assembly;
            Type[] wireTypes = networkingAssembly.GetTypes().Where(type =>
                    type.Namespace == "FYP.UA.Networking" &&
                    (type.Name.EndsWith("Dto", StringComparison.Ordinal) ||
                     type.Name == "UARoomMessage" ||
                     type.Name == "UAReconnectMessage"))
                .Concat(typeof(PlayerSnapshot).Assembly.GetTypes().Where(
                    type => type.IsPublic &&
                        (type.Name.EndsWith("Snapshot",
                             StringComparison.Ordinal) ||
                         type == typeof(PlayerSnapshotEvent) ||
                         type == typeof(MatchEvent))))
                .Distinct().ToArray();
            ValidateWireSurface(wireTypes);
            ValidatePublicNetworkSurface(CollectPublicSurfaceTypes());
            ValidatePublicOnlineModels(CollectPublicOnlineModelTypes());
            ValidateReconnectPersistence(networkingAssembly.GetType(
                "FYP.UA.Networking.UAReconnectService", true));

            string[] commandTypes = typeof(MatchCommand).Assembly.GetTypes()
                .Where(type => type.IsPublic && !type.IsAbstract &&
                    type.IsSubclassOf(typeof(MatchCommand)))
                .Select(type => type.Name).ToArray();
            Type discriminatorType = networkingAssembly.GetType(
                "FYP.UA.Networking.MatchCommandWireType", true);
            ValidateCommandCoverage(commandTypes,
                Enum.GetNames(discriminatorType));

            Type roomType = networkingAssembly.GetType(
                "FYP.UA.Networking.UARoomMessage", true);
            Type reconnectType = networkingAssembly.GetType(
                "FYP.UA.Networking.UAReconnectMessage", true);
            Type mapperType = networkingAssembly.GetType(
                "FYP.UA.Networking.NetworkDtoMapper", true);
            int roomVersion = ReadDefaultVersion(roomType);
            int reconnectVersion = ReadDefaultVersion(reconnectType);
            int maximumPayload = (int)mapperType.GetField(
                "MaximumPayloadBytes", BindingFlags.Public |
                BindingFlags.Static).GetRawConstantValue();
            string[] discoveredTests = DiscoverTestNames(projectRoot,
                RequiredStrictTests.Concat(RequiredVerifierTests));
            ValidateProtocolContract(roomVersion, reconnectVersion,
                maximumPayload, discoveredTests);
            ValidateVerifierTestDiscovery(discoveredTests);
            ReadExecutedCommandRoundTripEvidence(projectRoot,
                commandTypes.Length);
        }

        internal static void ValidateUnityVersion(string actual)
        {
            if (actual == null || !actual.StartsWith(RequiredUnityVersion,
                    StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"Unity version must start with {RequiredUnityVersion}; " +
                    $"actual '{actual ?? "<null>"}'.");
        }

        internal static void ValidatePackageVersions(
            IDictionary<string, string> manifest,
            IDictionary<string, string> resolved)
        {
            foreach (KeyValuePair<string, string> required in RequiredPackages)
            {
                ValidatePackageSource("manifest", manifest, required);
                ValidatePackageSource("resolved package info", resolved,
                    required);
            }
        }

        internal static void ValidateBuildScenePaths(
            IEnumerable<string> scenePaths)
        {
            string[] actual = scenePaths?.ToArray() ?? Array.Empty<string>();
            if (!actual.SequenceEqual(CardContentBuildSceneOrder.Paths,
                    StringComparer.Ordinal))
                throw new InvalidOperationException(
                    "Build Settings do not contain only the exact enabled " +
                    "order required for the UA network build.");
        }

        internal static void ValidateRequiredComponentCounts(
            IDictionary<string, int> componentCounts, string context)
        {
            if (componentCounts == null)
                throw new InvalidOperationException(
                    $"{context} component counts are unavailable.");
            foreach (KeyValuePair<string, int> component in componentCounts)
            {
                if (component.Value != 1)
                    throw new InvalidOperationException(
                        $"{context} requires exactly one {component.Key}; " +
                        $"found {component.Value}.");
            }
        }

        internal static void ValidateSerializedReferences(
            IDictionary<string, bool> references, string context)
        {
            if (references == null)
                throw new InvalidOperationException(
                    $"{context} serialized references are unavailable.");
            foreach (KeyValuePair<string, bool> reference in references)
            {
                if (!reference.Value)
                    throw new InvalidOperationException(
                        $"{context} serialized reference is missing: " +
                        reference.Key + ".");
            }
        }

        internal static void ValidateDeckAndRuleCoverage(int totalCards,
            IEnumerable<string> distinctDefinitions,
            IEnumerable<string> coveredDefinitions)
        {
            if (totalCards != 50)
                throw new InvalidOperationException(
                    $"Production Eva Red deck must contain 50 cards; " +
                    $"found {totalCards}.");
            string[] distinct = (distinctDefinitions ?? Array.Empty<string>())
                .Distinct(StringComparer.Ordinal).ToArray();
            if (distinct.Length != 14)
                throw new InvalidOperationException(
                    "Production Eva Red deck must contain 14 distinct " +
                    $"definitions; found {distinct.Length}.");
            var covered = new HashSet<string>(coveredDefinitions ??
                Array.Empty<string>(), StringComparer.Ordinal);
            string[] missing = distinct.Where(id => !covered.Contains(id))
                .OrderBy(id => id, StringComparer.Ordinal).ToArray();
            if (missing.Length != 0)
                throw new InvalidOperationException(
                    "Production exact typed rule coverage is missing: " +
                    string.Join(", ", missing) + ".");
        }

        internal static void ValidatePrivacyViolationCounts(
            IEnumerable<int> violationCounts)
        {
            int[] counts = violationCounts?.ToArray() ?? Array.Empty<int>();
            if (counts.Length == 0 || counts.Any(count => count != 0))
                throw new InvalidOperationException(
                    "Snapshot privacy violation count must be zero for every " +
                    "viewer and pending EffectSession sample.");
        }

        internal static void ValidateWireSurface(IEnumerable<Type> rootTypes)
        {
            foreach (Type type in rootTypes ?? Array.Empty<Type>())
            {
                foreach (MemberInfo member in SerializableMembers(type))
                {
                    Type memberType = MemberType(member);
                    if (ContainsType(memberType, typeof(object)))
                        throw new InvalidOperationException(
                            $"Forbidden System.Object wire member: " +
                            $"{type.FullName}.{member.Name}.");
                    if (IsMutableDomainState(memberType))
                        throw new InvalidOperationException(
                            $"Mutable domain state is forbidden on the wire: " +
                            $"{type.FullName}.{member.Name}.");
                    if (member.Name.IndexOf("DeckOrder",
                            StringComparison.OrdinalIgnoreCase) >= 0 ||
                        member.Name.Equals("CardIds",
                            StringComparison.OrdinalIgnoreCase) &&
                        type != typeof(UANetworkCoordinator).Assembly.GetType(
                            "FYP.UA.Networking.UARoomMessage"))
                        throw new InvalidOperationException(
                            $"Deck order or full deck identity is forbidden: " +
                            $"{type.FullName}.{member.Name}.");
                }
            }
        }

        internal static void ValidatePublicNetworkSurface(
            IEnumerable<Type> exportedTypes)
        {
            foreach (Type type in exportedTypes ?? Array.Empty<Type>())
            {
                foreach (MemberInfo member in type.GetMembers(
                    BindingFlags.Instance | BindingFlags.Static |
                    BindingFlags.Public | BindingFlags.DeclaredOnly))
                {
                    Type memberType = MemberType(member);
                    if (memberType == typeof(byte[]) ||
                        member is MethodInfo method &&
                        (method.ReturnType == typeof(byte[]) ||
                         method.GetParameters().Any(parameter =>
                             parameter.ParameterType == typeof(byte[]))))
                        throw new InvalidOperationException(
                            $"Public raw Byte[] surface is forbidden: " +
                            $"{type.FullName}.{member.Name}.");
                    if (member.Name.IndexOf("ClientId",
                            StringComparison.OrdinalIgnoreCase) >= 0 &&
                        (memberType == typeof(ulong) ||
                         member is MethodInfo clientMethod &&
                         clientMethod.GetParameters().Any(parameter =>
                             parameter.ParameterType == typeof(ulong))))
                        throw new InvalidOperationException(
                            $"Public NGO ClientId seam is forbidden: " +
                            $"{type.FullName}.{member.Name}.");
                }
            }
        }

        internal static void ValidateReconnectPersistence(Type serviceType)
        {
            if (serviceType == null)
                throw new InvalidOperationException(
                    "Reconnect persistence type is unavailable.");
            FieldInfo forbidden = serviceType.GetFields(
                    BindingFlags.Instance | BindingFlags.Static |
                    BindingFlags.Public | BindingFlags.NonPublic)
                .FirstOrDefault(field =>
                    field.FieldType == typeof(string) &&
                    field.Name.IndexOf("token",
                        StringComparison.OrdinalIgnoreCase) >= 0 ||
                    field.FieldType.Name.IndexOf("ReconnectGrant",
                        StringComparison.Ordinal) >= 0);
            if (forbidden != null)
                throw new InvalidOperationException(
                    $"Host-side raw reconnect token field is forbidden: " +
                    $"{serviceType.FullName}.{forbidden.Name}.");
        }

        internal static Type[] CollectPublicOnlineModelTypes()
        {
            return typeof(UAOnlineRoomInfo).Assembly.GetExportedTypes()
                .Where(type => type.IsClass && !type.IsAbstract &&
                    type != typeof(UAOnlineSession) &&
                    !typeof(IUAOnlinePlatform).IsAssignableFrom(type) &&
                    !typeof(Exception).IsAssignableFrom(type)).ToArray();
        }

        internal static void ValidatePublicOnlineModels(IEnumerable<Type> modelTypes)
        {
            foreach (Type type in modelTypes ?? Array.Empty<Type>())
                foreach (MemberInfo member in SerializableMembers(type))
                {
                    if (ContainsType(MemberType(member), typeof(byte[])))
                        throw new InvalidOperationException($"Online public model Byte[] is forbidden: {type.FullName}.{member.Name}.");
                    string name = member.Name;
                    if (name.IndexOf("token", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("relay", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf("port", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        ContainsType(MemberType(member), typeof(System.Net.IPAddress)) ||
                        typeof(System.Net.EndPoint).IsAssignableFrom(MemberType(member)) ||
                        Regex.IsMatch(name, @"(?i)(^|[<_])ip(address)?([>_]|$)|ipaddress") ||
                        name.EndsWith("Ip", StringComparison.Ordinal) ||
                        name.EndsWith("IP", StringComparison.Ordinal))
                        throw new InvalidOperationException($"Online public model transport/secret field is forbidden: {type.FullName}.{member.Name}.");
                }
        }

        internal static void ValidateCommandCoverage(
            IEnumerable<string> commandTypes,
            IEnumerable<string> discriminators)
        {
            string[] commands = NormalizeNames(commandTypes);
            string[] wire = NormalizeNames(discriminators);
            string[] missingDiscriminators = commands.Except(wire,
                StringComparer.Ordinal).ToArray();
            string[] missingCommands = wire.Except(commands,
                StringComparer.Ordinal).ToArray();
            if (commands.Length != 25 || wire.Length != 25 ||
                missingDiscriminators.Length != 0 ||
                missingCommands.Length != 0)
                throw new InvalidOperationException(
                    "MatchCommand/DTO discriminator coverage must be exact " +
                    "and contain 25 entries. Missing discriminator: " +
                    string.Join(", ", missingDiscriminators) +
                    "; missing command: " +
                    string.Join(", ", missingCommands) + ".");
        }

        internal static void ValidateProtocolContract(int roomVersion,
            int reconnectVersion, int maximumPayloadBytes,
            IEnumerable<string> discoveredTestNames)
        {
            if (roomVersion != 1)
                throw new InvalidOperationException(
                    $"Room codec version must be 1; found {roomVersion}.");
            if (reconnectVersion != 1)
                throw new InvalidOperationException(
                    "Reconnect codec version must be 1; found " +
                    reconnectVersion + ".");
            if (maximumPayloadBytes != RequiredMaximumPayloadBytes)
                throw new InvalidOperationException(
                    "Network maximum payload must be " +
                    RequiredMaximumPayloadBytes + "; found " +
                    maximumPayloadBytes + ".");
            var discovered = new HashSet<string>(discoveredTestNames ??
                Array.Empty<string>(), StringComparer.Ordinal);
            string[] missing = RequiredStrictTests.Where(test =>
                !discovered.Contains(test)).ToArray();
            if (missing.Length != 0)
                throw new InvalidOperationException(
                    "Strict codec shape tests are not discoverable: " +
                    string.Join(", ", missing) + ".");
        }

        internal static void ValidateVerifierTestDiscovery(
            IEnumerable<string> discoveredTestNames)
        {
            var discovered = new HashSet<string>(discoveredTestNames ??
                Array.Empty<string>(), StringComparer.Ordinal);
            string[] missing = RequiredVerifierTests.Where(test =>
                !discovered.Contains(test)).ToArray();
            if (missing.Length != 0)
                throw new InvalidOperationException(
                    "Verifier failure-proof tests are not discoverable: " +
                    string.Join(", ", missing) + ".");
        }

        internal static Type[] CollectPublicSurfaceTypes()
        {
            return typeof(UANetworkCoordinator).Assembly.GetExportedTypes()
                .Concat(typeof(PlayerSnapshot).Assembly.GetExportedTypes()
                    .Where(type => type.Name.EndsWith("Snapshot",
                        StringComparison.Ordinal) ||
                        type == typeof(PlayerSnapshotEvent) ||
                        type == typeof(MatchEvent)))
                .Distinct().ToArray();
        }

        internal static void ValidateExecutedCommandRoundTripEvidence(
            int concreteCommandCount, int discoveredCases,
            int executedPassedCases)
        {
            if (concreteCommandCount != 25 || discoveredCases != 25 ||
                executedPassedCases != 25)
                throw new InvalidOperationException(
                    "Every one of the 25 concrete commands must have an " +
                    "executed, passed full-field mapper round-trip case.");
        }

        private static void ValidateProjectPackages(string projectRoot)
        {
            JObject manifest = JObject.Parse(File.ReadAllText(Path.Combine(
                projectRoot, "Packages", "manifest.json")));
            JObject packageLock = JObject.Parse(File.ReadAllText(Path.Combine(
                projectRoot, "Packages", "packages-lock.json")));
            ValidatePackageVersions(
                ReadPackageVersions(manifest["dependencies"] as JObject),
                ReadPackageVersions(packageLock["dependencies"] as JObject,
                    nestedVersion: true));
        }

        private static Dictionary<string, string> ReadPackageVersions(
            JObject dependencies, bool nestedVersion = false)
        {
            if (dependencies == null)
                return new Dictionary<string, string>();
            return dependencies.Properties().ToDictionary(
                property => property.Name,
                property => nestedVersion
                    ? (string)property.Value["version"]
                    : (string)property.Value,
                StringComparer.Ordinal);
        }

        private static void ValidateBuildSettingsAndScenes()
        {
            EditorBuildSettingsScene[] settings = EditorBuildSettings.scenes;
            if (settings.Any(scene => !scene.enabled))
                throw new InvalidOperationException(
                    "Build Settings contain a disabled scene; only the eight " +
                    "required enabled scenes are allowed.");
            ValidateBuildScenePaths(settings.Select(scene => scene.path));
            foreach (string path in CardContentBuildSceneOrder.Paths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
                    throw new InvalidOperationException(
                        "Required scene asset is missing: " + path + ".");
            }

            SceneSetup[] previousSetup = EditorSceneManager
                .GetSceneManagerSetup();
            try
            {
                ValidateCardContentScene();
                ValidateMainMenuScene();
                ValidateSettingsScene();
                ValidateBootstrapScene();
                ValidateOnlineLobbyScene();
                Scene tutorial = OpenScene(CardContentBuildSceneOrder.TutorialBootstrapScenePath);
                ValidateMissingScripts(tutorial, CardContentBuildSceneOrder.TutorialBootstrapScenePath);
                ValidateTutorialBootstrapRoots(tutorial.GetRootGameObjects());
                ValidateBattleScene();
                ValidateMissingScripts(
                    CardContentBuildSceneOrder.DeckBuilderScenePath);
            }
            finally
            {
                if (previousSetup.Any(item => item.isLoaded))
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                else
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                        NewSceneMode.Single);
            }
        }

        private static void ValidateCardContentScene()
        {
            Scene scene = OpenScene(CardContentBuildSceneOrder.Paths[0]);
            GameObject[] roots = scene.GetRootGameObjects();
            ValidateMissingScripts(scene,
                CardContentBuildSceneOrder.Paths[0]);
            ValidateRequiredComponentCounts(new Dictionary<string, int>
            {
                [nameof(CardContentBootstrapper)] =
                    Count<CardContentBootstrapper>(roots),
                [nameof(CardDownloadView)] = Count<CardDownloadView>(roots),
                [nameof(Canvas)] = Count<Canvas>(roots),
                [nameof(EventSystem)] = Count<EventSystem>(roots),
                [nameof(Slider)] = Count<Slider>(roots)
            }, "Card Content Bootstrap scene");

            CardDownloadView view = FindSingle<CardDownloadView>(roots);
            var references = new Dictionary<string, bool>();
            AddSerializedReferences(references, view,
                "bootstrapper", "statusText", "bundleText", "bytesText",
                "speedText", "progressSlider", "mobileConsentPanel",
                "confirmButton", "retryButton", "exitButton");
            SerializedProperty nextScene = new SerializedObject(view)
                .FindProperty("nextScene");
            references["CardDownloadView.nextScene"] = nextScene != null &&
                nextScene.stringValue == CardDownloadView.NextSceneName;
            ValidateSerializedReferences(references,
                "Card Content Bootstrap scene");
        }

        private static void ValidateMainMenuScene()
        {
            Scene scene = OpenScene(CardContentBuildSceneOrder.MainMenuScenePath);
            GameObject[] roots = scene.GetRootGameObjects();
            ValidateMissingScripts(scene,
                CardContentBuildSceneOrder.MainMenuScenePath);
            ValidateRequiredComponentCounts(new Dictionary<string, int>
            {
                [nameof(UAMainMenuUI)] = Count<UAMainMenuUI>(roots),
                [nameof(Canvas)] = Count<Canvas>(roots),
                [nameof(EventSystem)] = Count<EventSystem>(roots)
            }, "Main menu scene");

            UAMainMenuUI menu = FindSingle<UAMainMenuUI>(roots);
            var references = new Dictionary<string, bool>();
            AddSerializedReferences(references, menu, "playButton",
                "onlineBattleButton", "tutorialButton",
                "deckBuilderButton", "settingsButton", "exitButton",
                "statusText");
            ValidateSerializedReferences(references, "Main menu scene");
            if (Count<Button>(roots) != 6 || roots.SelectMany(root =>
                    root.GetComponentsInChildren<Button>(true)).Count(button =>
                    button.name == "Online Battle Button") != 1 ||
                roots.SelectMany(root => root.GetComponentsInChildren<Button>(true)).Count(button => button.name == "Tutorial") != 1 ||
                new SerializedObject(menu).FindProperty("onlineLobbySceneName")?.stringValue != "UA Online Lobby")
                throw new InvalidOperationException("Main menu requires six buttons, one Tutorial entry and one Online Battle Button with the Online lobby destination.");
        }

        private static void ValidateSettingsScene()
        {
            Scene scene = OpenScene(CardContentBuildSceneOrder.SettingsScenePath);
            ValidateMissingScripts(scene, CardContentBuildSceneOrder.SettingsScenePath);
            ValidateSettingsRoots(scene.GetRootGameObjects());
        }

        internal static void ValidateSettingsRoots(GameObject[] roots)
        {
            ValidateRequiredComponentCounts(new Dictionary<string, int>
            {
                [nameof(UASettingsUI)] = Count<UASettingsUI>(roots),
                [nameof(Canvas)] = Count<Canvas>(roots),
                [nameof(AudioListener)] = Count<AudioListener>(roots),
                [nameof(EventSystem)] = Count<EventSystem>(roots)
            }, "Settings scene");
            AudioListener listener = FindSingle<AudioListener>(roots);
            if (!listener.enabled || !listener.gameObject.activeInHierarchy)
                throw new InvalidOperationException("Settings scene requires an active and enabled audio listener.");
            if (Count<Slider>(roots) != 2 || Count<TMP_Dropdown>(roots) != 3 ||
                Count<AudioSource>(roots) != 2)
                throw new InvalidOperationException(
                    "Settings scene requires two sliders, three dropdowns and two audio sources.");
            string[] buttonNames = roots.SelectMany(root => root.GetComponentsInChildren<Button>(true))
                .Select(button => button.name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
            if (!buttonNames.SequenceEqual(new[] { "Apply", "Back", "Keep changes", "Revert", "Test SFX" }))
                throw new InvalidOperationException(
                    "Settings scene requires exactly the five canonical buttons: Test SFX, Back, Apply, Keep changes and Revert.");
            UASettingsUI ui = FindSingle<UASettingsUI>(roots);
            var references = new Dictionary<string, bool>();
            AddSerializedReferences(references, ui,
                "bgmSlider", "bgmValueText", "sfxSlider", "sfxValueText",
                "testSfxButton", "displayModeDropdown", "resolutionDropdown",
                "cardLanguageDropdown",
                "backButton", "applyButton", "errorText", "confirmationOverlay",
                "countdownText", "keepButton", "revertButton", "battleMusic",
                "testSfx", "bgmSource", "sfxSource");
            ValidateSerializedReferences(references, "Settings scene");
            GameObject overlay = (GameObject)ReadObjectReference(ui, "confirmationOverlay");
            if (overlay.activeSelf || overlay.GetComponent<Image>()?.raycastTarget != true ||
                overlay.transform.GetSiblingIndex() != overlay.transform.parent.childCount - 1)
                throw new InvalidOperationException(
                    "Settings confirmation overlay must be inactive, topmost and raycast-blocking.");
        }

        private static void ValidateOnlineLobbyScene()
        {
            Scene scene = OpenScene(CardContentBuildSceneOrder.OnlineLobbyScenePath);
            ValidateOnlineLobbyRoots(scene.GetRootGameObjects());
        }

        internal static void ValidateOnlineLobbyRoots(GameObject[] roots)
        {
            if (roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Any(item => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject) != 0))
                throw new InvalidOperationException("Online lobby contains Missing Script references.");
            ValidateRequiredComponentCounts(new Dictionary<string, int>
            {
                [nameof(NetworkManager)] = Count<NetworkManager>(roots),
                [nameof(UnityTransport)] = Count<UnityTransport>(roots),
                [nameof(UAOnlineBootstrapRuntimeOwner)] = Count<UAOnlineBootstrapRuntimeOwner>(roots),
                [nameof(UAOnlineLobbyUI)] = Count<UAOnlineLobbyUI>(roots),
                [nameof(UACardDatabase)] = Count<UACardDatabase>(roots),
                [nameof(Canvas)] = Count<Canvas>(roots),
                [nameof(EventSystem)] = Count<EventSystem>(roots)
            }, "Online lobby");
            UAOnlineBootstrapRuntimeOwner owner = FindSingle<UAOnlineBootstrapRuntimeOwner>(roots);
            UAOnlineLobbyUI ui = FindSingle<UAOnlineLobbyUI>(roots);
            NetworkManager manager = FindSingle<NetworkManager>(roots);
            UnityTransport transport = FindSingle<UnityTransport>(roots);
            var references = new Dictionary<string, bool>();
            AddSerializedReferences(references, owner, "networkManager", "restrictionSnapshot", "cardDatabase", "lobbyUI");
            string[] uiFields =
            {
                "browsingPanel", "inRoomPanel", "playerNameInput", "roomNameInput",
                "deckDropdown", "createButton", "refreshButton", "backButton", "readyButton", "leaveButton",
                "roomListRoot", "rowTemplate", "emptyListText", "statusText", "roomNameText",
                "regionText", "playerNamesText", "readyStatusText",
                "creatingRoomOverlay", "creatingRoomTitleText",
                "creatingRoomMessageText", "creatingProgressText"
            };
            AddSerializedReferences(references, ui, uiFields);
            references["NetworkManager.NetworkTransport"] = manager.NetworkConfig?.NetworkTransport == transport;
            references["owner.networkManager"] = ReadObjectReference(owner, "networkManager") == manager;
            references["owner.cardDatabase"] = ReadObjectReference(owner, "cardDatabase") == FindSingle<UACardDatabase>(roots);
            references["owner.lobbyUI"] = ReadObjectReference(owner, "lobbyUI") == ui;
            ValidateSerializedReferences(references, "Online lobby");
            foreach (string field in uiFields)
            {
                UnityEngine.Object value = ReadObjectReference(ui, field);
                GameObject target = value is Component component ? component.gameObject : value as GameObject;
                if (target == null || target.scene != ui.gameObject.scene)
                    throw new InvalidOperationException("Online lobby reference must belong to its scene: " + field);
            }
            GameObject creatingOverlay =
                (GameObject)ReadObjectReference(ui, "creatingRoomOverlay");
            Transform[] transforms = roots.SelectMany(root =>
                root.GetComponentsInChildren<Transform>(true)).ToArray();
            if (transforms.Count(item => item.name == "Creating room overlay") != 1 ||
                transforms.Any(item => item.name == "Joining room overlay"))
                throw new InvalidOperationException(
                    "Online lobby requires one shared room-entry overlay and no Joining room overlay.");
            TMP_Text creatingTitle =
                (TMP_Text)ReadObjectReference(ui, "creatingRoomTitleText");
            TMP_Text creatingMessage =
                (TMP_Text)ReadObjectReference(ui, "creatingRoomMessageText");
            if (creatingTitle.transform != creatingOverlay.transform.Find("Modal/Title") ||
                creatingMessage.transform != creatingOverlay.transform.Find("Modal/Message"))
                throw new InvalidOperationException(
                    "Room-entry overlay title and message references must target the shared overlay.");
            if (creatingTitle.text != "Creating room" ||
                creatingMessage.text !=
                    "Setting up the online session and Relay connection.\n" +
                    "Please wait. Do not close the game.")
                throw new InvalidOperationException(
                    "Room-entry overlay requires the exact default English copy.");
            if (creatingOverlay.activeSelf ||
                creatingOverlay.transform.parent != ui.transform ||
                creatingOverlay.transform.GetSiblingIndex() !=
                    ui.transform.childCount - 1 ||
                creatingOverlay.GetComponent<Image>()?.raycastTarget != true ||
                creatingOverlay.GetComponentsInChildren<Button>(true).Length != 0)
                throw new InvalidOperationException(
                    "Creating-room overlay must be inactive, topmost, raycast-blocking and non-cancelable.");
            RectTransform creatingOverlayRect = (RectTransform)creatingOverlay.transform;
            if (creatingOverlayRect.anchorMin != Vector2.zero ||
                creatingOverlayRect.anchorMax != Vector2.one ||
                creatingOverlayRect.offsetMin != Vector2.zero ||
                creatingOverlayRect.offsetMax != Vector2.zero)
                throw new InvalidOperationException(
                    "Creating-room overlay must stretch to fill its Canvas with zero offsets.");
            GameObject template = (GameObject)ReadObjectReference(ui, "rowTemplate");
            Transform list = (Transform)ReadObjectReference(ui, "roomListRoot");
            if (template.activeSelf || template.transform.IsChildOf(list) || list.childCount != 0 ||
                template.GetComponent<Button>() == null)
                throw new InvalidOperationException("Online room template must be an independent inactive Button outside the empty room list.");
            foreach (string column in new[] { "Room Name", "Host Name", "Players", "Status", "Region" })
                if (template.transform.Find(column)?.GetComponent<TMP_Text>() == null)
                    throw new InvalidOperationException("Online room template column is missing: " + column);
            InputField[] inputs = roots.SelectMany(root => root.GetComponentsInChildren<InputField>(true)).ToArray();
            if (inputs.Length != 2 || Count<TMP_InputField>(roots) != 0 ||
                !inputs.Contains(ReadObjectReference(ui, "playerNameInput") as InputField) ||
                !inputs.Contains(ReadObjectReference(ui, "roomNameInput") as InputField))
                throw new InvalidOperationException("Online lobby permits only player and room name inputs; no IP or port controls.");
            var forbidden = new Regex(@"(?i)\b(IP|port)\b|127\.0\.0\.1|7777");
            string[] copy = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).Select(item => item.name)
                .Concat(roots.SelectMany(root => root.GetComponentsInChildren<Text>(true)).Select(item => item.text))
                .Concat(roots.SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true)).Select(item => item.text)).ToArray();
            if (copy.Any(value => forbidden.IsMatch(value ?? string.Empty)))
                throw new InvalidOperationException("Online lobby must contain no IP or port controls or labels.");
            TMP_Dropdown deck = (TMP_Dropdown)ReadObjectReference(ui, "deckDropdown");
            if (deck.captionText == null || deck.itemText == null || deck.template == null ||
                inputs.Any(input => input.textComponent == null || input.placeholder == null) ||
                ((Button)ReadObjectReference(ui, "refreshButton")).GetComponentInChildren<TMP_Text>(true) == null)
                throw new InvalidOperationException("Online lobby input, dropdown or refresh label references are incomplete.");
        }

        private static void ValidateBootstrapScene()
        {
            Scene scene = OpenScene(
                CardContentBuildSceneOrder.NetworkBootstrapScenePath);
            GameObject[] roots = scene.GetRootGameObjects();
            ValidateMissingScripts(scene,
                CardContentBuildSceneOrder.NetworkBootstrapScenePath);
            ValidateRequiredComponentCounts(new Dictionary<string, int>
            {
                [nameof(NetworkManager)] = Count<NetworkManager>(roots),
                [nameof(UnityTransport)] = Count<UnityTransport>(roots),
                [nameof(UANetworkBootstrapRuntimeOwner)] =
                    Count<UANetworkBootstrapRuntimeOwner>(roots),
                [nameof(UANetworkBootstrapUI)] =
                    Count<UANetworkBootstrapUI>(roots),
                [nameof(UACardDatabase)] = Count<UACardDatabase>(roots),
                [nameof(Canvas)] = Count<Canvas>(roots),
                [nameof(EventSystem)] = Count<EventSystem>(roots)
            }, "Bootstrap scene");

            UANetworkBootstrapRuntimeOwner owner =
                FindSingle<UANetworkBootstrapRuntimeOwner>(roots);
            UANetworkBootstrapUI ui = FindSingle<UANetworkBootstrapUI>(roots);
            NetworkManager manager = FindSingle<NetworkManager>(roots);
            UnityTransport transport = FindSingle<UnityTransport>(roots);
            var references = new Dictionary<string, bool>();
            AddSerializedReferences(references, owner,
                "networkManager", "unityTransport", "bootstrapUI",
                "evaRedDeckJson", "cardDatabase");
            AddSerializedReferences(references, ui,
                "hostButton", "joinButton", "readyButton", "backButton",
                "addressInput", "portInput", "statusText");
            references["NetworkManager.NetworkTransport"] =
                manager.NetworkConfig?.NetworkTransport == transport;
            ValidateSerializedReferences(references, "Bootstrap scene");

            Type ownerType = typeof(UANetworkBootstrapRuntimeOwner);
            if (ownerType.GetField("battleBinding", BindingFlags.Instance |
                    BindingFlags.NonPublic)?.FieldType !=
                    typeof(UANetworkBattleBinding) ||
                ownerType.GetMethod("HandleSceneLoaded",
                    BindingFlags.Instance | BindingFlags.NonPublic) == null)
                throw new InvalidOperationException(
                    "Bootstrap runtime owner network battle binding seam is " +
                    "missing.");
        }

        private static void ValidateBattleScene()
        {
            Scene scene = OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            GameObject[] roots = scene.GetRootGameObjects();
            ValidateMissingScripts(scene,
                CardContentBuildSceneOrder.BattleScenePath);
            ValidateRequiredComponentCounts(new Dictionary<string, int>
            {
                [nameof(UABattlePresenter)] = Count<UABattlePresenter>(roots),
                [nameof(UAInputCommandAdapter)] =
                    Count<UAInputCommandAdapter>(roots),
                [nameof(UAEffectSessionPresenter)] =
                    Count<UAEffectSessionPresenter>(roots),
                [nameof(UAMatchResultDialog)] =
                    Count<UAMatchResultDialog>(roots),
                [nameof(UAAuthoritativeSelectionViewAdapter)] =
                    Count<UAAuthoritativeSelectionViewAdapter>(roots),
                [nameof(UAInMemoryMatchHost)] =
                    Count<UAInMemoryMatchHost>(roots)
            }, "Battle Zone scene");
            int zonePanelCount = Count<UAAuthoritativeZonePanelUI>(roots);
            if (zonePanelCount != 2)
            {
                throw new InvalidOperationException(
                    "Battle Zone scene requires exactly two " +
                    $"{nameof(UAAuthoritativeZonePanelUI)} components; " +
                    $"found {zonePanelCount}.");
            }

            UABattlePresenter presenter = FindSingle<UABattlePresenter>(roots);
            UAInputCommandAdapter input =
                FindSingle<UAInputCommandAdapter>(roots);
            UAEffectSessionPresenter effect =
                FindSingle<UAEffectSessionPresenter>(roots);
            UAAuthoritativeSelectionViewAdapter selection =
                FindSingle<UAAuthoritativeSelectionViewAdapter>(roots);
            UAAuthoritativeZonePanelUI[] zonePanels = roots.SelectMany(root =>
                    root.GetComponentsInChildren<
                        UAAuthoritativeZonePanelUI>(true))
                .ToArray();
            UAInMemoryMatchHost inMemory =
                FindSingle<UAInMemoryMatchHost>(roots);
            var references = new Dictionary<string, bool>();
            AddSerializedReferences(references, presenter,
                "inputAdapter", "effectSessionPresenter", "cardPrefab",
                "definitionArtResolverProvider", "cardDetailPresenterProvider",
                "localZonePanelProvider", "opponentZonePanelProvider",
                "playerHand", "playerLife",
                "playerRevealedLife", "playerFrontLine", "playerEnergyLine",
                "playerDeck", "playerOutside", "playerRemoved", "opponentHand",
                "opponentLife", "opponentRevealedLife", "opponentFrontLine",
                "opponentEnergyLine", "opponentDeck", "opponentOutside",
                "opponentRemoved",
                "localActionPointsText", "opponentActionPointsText",
                "matchStatusText", "eventLogText", "passBlockButton",
                "matchResultDialog");
            AddSerializedReferences(references, input,
                "localCardTypeResolverProvider");
            AddSerializedReferences(references, effect,
                "sessionRoot", "sessionSummaryText", "inputAdapter",
                "candidateRoot", "submitButton", "cancelButton",
                "cardSelectionViewProvider", "optionSelectionViewProvider");
            AddSerializedReferences(references, selection, "modalUI");
            foreach (UAAuthoritativeZonePanelUI panel in zonePanels)
            {
                SerializedObject panelState = new SerializedObject(panel);
                string panelKey = panelState.FindProperty("panelKey")
                    ?.stringValue;
                foreach (string fieldName in new[]
                {
                    "modalUI", "deckCountText", "graveyardCountText",
                    "removeAreaCountText", "graveyardButton",
                    "removeAreaButton"
                })
                {
                    references[$"ZonePanel[{panelKey}].{fieldName}"] =
                        panelState.FindProperty(fieldName)
                            ?.objectReferenceValue != null;
                }
            }
            AddSerializedReferences(references, inMemory,
                "inputAdapter", "battlePresenter", "effectSessionPresenter");
            SerializedObject hostSerialized = new SerializedObject(inMemory);
            references["UAInMemoryMatchHost.disabled"] = !inMemory.enabled;
            references["UAInMemoryMatchHost.allowInMemoryAuthority=false"] =
                !hostSerialized.FindProperty("allowInMemoryAuthority").boolValue;
            references["Presenter.inputAdapter exact"] =
                ReadObjectReference(presenter, "inputAdapter") == input;
            references["Presenter.effectSessionPresenter exact"] =
                ReadObjectReference(presenter, "effectSessionPresenter") ==
                effect;
            references["Effect.inputAdapter exact"] =
                ReadObjectReference(effect, "inputAdapter") == input;
            ValidateSerializedReferences(references, "Battle Zone scene");
            ValidateCollapsibleBattlePanels(roots);
            ValidateTutorialBattleRoots(roots);
        }

        internal static void ValidateTutorialBootstrapRoots(GameObject[] roots)
        {
            const string context = "Tutorial Bootstrap scene";
            ValidateRequiredComponentCounts(new Dictionary<string, int>
            {
                [nameof(UATutorialBootstrapRuntimeOwner)] = Count<UATutorialBootstrapRuntimeOwner>(roots),
                [nameof(UATutorialBootstrapUI)] = Count<UATutorialBootstrapUI>(roots),
                [nameof(UACardDatabase)] = Count<UACardDatabase>(roots),
                [nameof(Canvas)] = Count<Canvas>(roots),
                [nameof(EventSystem)] = Count<EventSystem>(roots)
            }, context);
            var owner = FindSingle<UATutorialBootstrapRuntimeOwner>(roots);
            var ui = FindSingle<UATutorialBootstrapUI>(roots);
            var references = new Dictionary<string, bool>();
            AddSerializedReferences(references, owner, "evaRedDeckJson", "restrictionSnapshot", "cardDatabase", "bootstrapUI");
            AddSerializedReferences(references, ui, "titleText", "messageText", "backButton", "backLabel");
            references["owner.bootstrapUI exact"] = ReadObjectReference(owner, "bootstrapUI") == ui;
            references["owner.cardDatabase exact"] = ReadObjectReference(owner, "cardDatabase") == FindSingle<UACardDatabase>(roots);
            references["owner.evaRedDeckJson exact"] = ReadObjectReference(owner, "evaRedDeckJson") == AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Decks/UA/Eva Red.json");
            references["owner.restrictionSnapshot exact"] = ReadObjectReference(owner, "restrictionSnapshot") == AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/UA-Rules/card_usage_restrictions_jp.json");
            ValidateSerializedReferences(references, context);
            RequireTutorialText(ui, "titleText", UATutorialBootstrapUI.PreparingTitle);
            RequireTutorialText(ui, "messageText", UATutorialBootstrapUI.PreparingMessage);
            RequireTutorialText(ui, "backLabel", UATutorialBootstrapUI.BackLabel);
            if (!ui.gameObject.activeInHierarchy || !owner.gameObject.activeInHierarchy ||
                !((Button)ReadObjectReference(ui, "backButton")).gameObject.activeInHierarchy)
                throw new InvalidOperationException("Tutorial Bootstrap must initially be preparing with Back available.");
        }

        internal static void ValidateTutorialBattleRoots(GameObject[] roots)
        {
            const string context = "Battle Tutorial overlay";
            ValidateRequiredComponentCounts(new Dictionary<string, int>
            {
                [nameof(UATutorialOverlayUI)] = Count<UATutorialOverlayUI>(roots),
                [nameof(UATutorialSpotlight)] = Count<UATutorialSpotlight>(roots),
                [nameof(UATutorialTargetResolver)] = Count<UATutorialTargetResolver>(roots),
                [nameof(Canvas)] = Count<Canvas>(roots),
                [nameof(UABattlePresenter)] = Count<UABattlePresenter>(roots)
            }, context);
            var ui = FindSingle<UATutorialOverlayUI>(roots);
            var spotlight = FindSingle<UATutorialSpotlight>(roots);
            var resolver = FindSingle<UATutorialTargetResolver>(roots);
            Canvas canvas = FindSingle<Canvas>(roots);
            if (ui.gameObject.activeSelf || ui.name != "Tutorial Overlay" ||
                ui.transform.parent != canvas.transform || ui.transform.GetSiblingIndex() != canvas.transform.childCount - 1 ||
                spotlight.gameObject != ui.gameObject || resolver.gameObject != ui.gameObject)
                throw new InvalidOperationException("Battle requires one inactive Tutorial Overlay last on its Canvas.");
            var references = new Dictionary<string, bool>();
            AddSerializedReferences(references, ui, "spotlight", "coach", "progress", "title", "body", "hint", "feedback",
                "continueButton", "resume", "retry", "restart", "exit", "playAgain");
            AddSerializedReferences(references, spotlight, "border");
            AddSerializedReferences(references, resolver, "continueButton", "phaseBar", "energyLine", "frontLine", "nextPhaseButton", "opponentLife", "passBlockButton",
                "localLife", "handArea", "actionPoints");
            ValidateSerializedReferences(references, context);
            RectTransform coach = (RectTransform)ReadObjectReference(ui, "coach");
            RectTransform border = (RectTransform)ReadObjectReference(spotlight, "border");
            SerializedProperty blockers = new SerializedObject(spotlight).FindProperty("blockers");
            if (blockers == null || blockers.arraySize != 4)
                throw new InvalidOperationException("Tutorial requires four blocker Images.");
            var distinct = new HashSet<RectTransform>();
            var raycastGraphics = new HashSet<Graphic>();
            string[] sides = { "Left", "Right", "Top", "Bottom" };
            for (int i = 0; i < 4; i++)
            {
                RectTransform blocker = blockers.GetArrayElementAtIndex(i).objectReferenceValue as RectTransform;
                if (blocker == null || !distinct.Add(blocker) || blocker.parent != ui.transform ||
                    blocker.name != sides[i] + " blocker" || blocker.GetComponent<Image>() == null ||
                    !blocker.GetComponent<Image>().enabled || !blocker.GetComponent<Image>().raycastTarget || blocker.GetComponent<Button>() == null)
                    throw new InvalidOperationException("Tutorial requires four distinct raycast blocker Images with Buttons.");
                raycastGraphics.Add(blocker.GetComponent<Image>());
            }
            if (ui.transform.childCount != 7 || ReadObjectReference(ui, "spotlight") != spotlight || coach.parent != ui.transform || coach.name != "Coach card" ||
                border.parent != ui.transform || border.name != "Focus border" ||
                border.GetComponent<Image>() == null || border.gameObject.activeSelf ||
                border.GetComponentsInChildren<Graphic>(true).Any(graphic => graphic.raycastTarget) ||
                coach.GetComponents<Graphic>().Any(graphic => graphic.raycastTarget))
                throw new InvalidOperationException("Tutorial coach and decorative focus border must be direct children without raycast interception.");
            string[] modalNames = { "Pause modal", "Recovery controls", "Summary modal", "Modal actions" };
            foreach (string name in modalNames)
            {
                Transform[] matches = ui.GetComponentsInChildren<Transform>(true).Where(item => item.name == name).ToArray();
                if (matches.Length != 1 || matches[0].parent != coach || !matches[0].gameObject.activeSelf ||
                    matches[0].GetComponents<Graphic>().Any())
                    throw new InvalidOperationException("Tutorial requires one non-blocking semantic container: " + name);
            }
            string[] fields = { "continueButton", "resume", "retry", "restart", "exit", "playAgain" };
            string[] captions = { "Continue", "Resume", "Retry Step", "Restart Tutorial", "Exit to Main Menu", "Play Again" };
            string[] parents = { "Coach card", "Pause modal", "Recovery controls", "Modal actions", "Modal actions", "Summary modal" };
            var buttons = new HashSet<Button>();
            for (int i = 0; i < fields.Length; i++)
            {
                Button button = ReadObjectReference(ui, fields[i]) as Button;
                TMP_Text[] labels = button.GetComponentsInChildren<TMP_Text>(true);
                Graphic interaction = button.targetGraphic;
                if (!buttons.Add(button) || button.transform.parent.name != parents[i] || !button.transform.IsChildOf(coach) ||
                    labels.Length != 1 || labels[0].text != captions[i] || labels[0].raycastTarget ||
                    button.gameObject.activeSelf != (i == 0) || interaction == null || !interaction.enabled ||
                    !interaction.raycastTarget || interaction.GetComponentInParent<Button>(true) != button)
                    throw new InvalidOperationException("Tutorial control requires exact English copy, hierarchy and initial visibility: " + fields[i]);
                raycastGraphics.Add(interaction);
            }
            if (ui.GetComponentsInChildren<Graphic>(true).Any(graphic => graphic.raycastTarget && !raycastGraphics.Contains(graphic)))
                throw new InvalidOperationException("Only Tutorial blockers and control targetGraphics may intercept raycasts.");
            if (ui.GetComponentsInChildren<Button>(true).Length != 10)
                throw new InvalidOperationException("Tutorial requires exactly four blocker and six control Buttons.");
            foreach (string field in new[] { "progress", "title", "body", "hint", "feedback" })
                if (!((TMP_Text)ReadObjectReference(ui, field)).transform.IsChildOf(coach) ||
                    ((TMP_Text)ReadObjectReference(ui, field)).raycastTarget)
                    throw new InvalidOperationException("Tutorial text must belong to coach without intercepting input: " + field);
            var initial = new UATutorialDirector().View;
            RequireTutorialText(ui, "progress", "Card basics 1 / 5");
            RequireTutorialText(ui, "title", initial.Title);
            RequireTutorialText(ui, "body", initial.Body);
            RequireTutorialText(ui, "hint", initial.Hint);
            RequireTutorialText(ui, "feedback", "");
            var presenter = FindSingle<UABattlePresenter>(roots);
            references.Clear();
            references["resolver.continueButton exact"] = ReadObjectReference(resolver, "continueButton") == ui.ContinueButtonRect;
            foreach (var pair in new[] { ("energyLine", "playerEnergyLine"), ("frontLine", "playerFrontLine"), ("opponentLife", "opponentLife"),
                ("localLife", "playerLife"), ("handArea", "playerHand") })
                references["resolver." + pair.Item1 + " exact"] = ReadObjectReference(resolver, pair.Item1) == ReadObjectReference(presenter, pair.Item2);
            references["resolver.actionPoints exact"] = ReadObjectReference(resolver, "actionPoints") ==
                ((Component)ReadObjectReference(presenter, "localActionPointsText")).transform;
            references["resolver.passBlockButton exact"] = ReadObjectReference(resolver, "passBlockButton") == ((Button)ReadObjectReference(presenter, "passBlockButton")).transform;
            foreach (var pair in new[]
            {
                ("phaseBar", "Root_Horizontal_Layout/Right_Battle_Field/Phase Section"),
                ("nextPhaseButton", "Root_Horizontal_Layout/Right_Battle_Field/Phase Section/Switch Phase Button")
            })
            {
                RectTransform canonical = canvas.transform.Find(pair.Item2) as RectTransform;
                Transform[] matches = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .Where(target => target.name == pair.Item2.Split('/').Last()).ToArray();
                references["resolver." + pair.Item1 + " exact"] = canonical != null &&
                    canonical.gameObject.scene.IsValid() && canonical.gameObject.scene == canvas.gameObject.scene &&
                    matches.Length == 1 && matches[0] == canonical && ReadObjectReference(resolver, pair.Item1) == canonical;
            }
            ValidateSerializedReferences(references, context);
        }

        private static void RequireTutorialText(UnityEngine.Object owner, string field, string expected)
        {
            if (!(ReadObjectReference(owner, field) is TMP_Text text) || text.text != expected)
                throw new InvalidOperationException("Tutorial default English copy is incorrect: " + field);
        }

        internal static void ValidateCollapsibleBattlePanels(GameObject[] roots)
        {
            UACardSelectionModalUI[] selections = roots.SelectMany(root =>
                root.GetComponentsInChildren<UACardSelectionModalUI>(true))
                .Where(modal => modal.name == "SelectionModalUI").ToArray();
            UAOptionSelectionModalUI[] options = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAOptionSelectionModalUI>(true))
                .ToArray();
            UAMatchResultDialog[] results = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAMatchResultDialog>(true))
                .ToArray();
            UAEffectSessionPresenter effect = FindSingle<UAEffectSessionPresenter>(roots);
            GameObject session = ReadObjectReference(effect, "sessionRoot") as GameObject;
            if (selections.Length != 1 || options.Length != 1 ||
                session == null || session.name != "Effect Session Root" ||
                session == selections[0].gameObject ||
                session == options[0].gameObject)
                throw new InvalidOperationException(
                    "Battle collapsible panel targets are invalid.");
            if (results.Length != 1 ||
                results[0].name != "Match Result Modal")
                throw new InvalidOperationException(
                    "Battle match result dialog is invalid.");
            GameObject[] targets =
            {
                selections[0].gameObject, options[0].gameObject, session,
                results[0].gameObject
            };
            UACollapsiblePanel[] panels = new UACollapsiblePanel[4];
            for (int index = 0; index < targets.Length; index++)
            {
                GameObject target = targets[index];
                panels[index] = target.GetComponent<UACollapsiblePanel>();
                if (target.GetComponents<UACollapsiblePanel>().Length != 1)
                    throw new InvalidOperationException(
                        target.name + " requires one collapsible panel.");
                GameObject content = ReadObjectReference(panels[index],
                    "fullContent") as GameObject;
                if (content == null || content == target ||
                    !content.transform.IsChildOf(target.transform))
                    throw new InvalidOperationException(target.name +
                        " collapsible content is invalid.");
                Graphic backdrop = ReadObjectReference(panels[index],
                    "backdrop") as Graphic;
                Graphic expectedBackdrop = target.transform
                    .Find("BackgroundBlocker")?.GetComponent<Graphic>();
                if (backdrop == null || backdrop != expectedBackdrop)
                    throw new InvalidOperationException(target.name +
                        " collapsible backdrop is invalid.");
                if (content.GetComponentsInChildren<Transform>(true)
                        .Count(item => item.name == "Collapse Button") != 1 ||
                    target.transform.Cast<Transform>().Count(item =>
                        item.name == "Collapsed Status Bar") != 1)
                    throw new InvalidOperationException(target.name +
                        " collapsible controls are invalid.");
            }
            if (ReadObjectReference(selections[0], "collapsiblePanel") != panels[0] ||
                ReadObjectReference(options[0], "collapsiblePanel") != panels[1] ||
                ReadObjectReference(effect, "inlineCollapsiblePanel") != panels[2] ||
                ReadObjectReference(effect, "candidateRoot") is not Transform candidates ||
                !candidates.IsChildOf(session.transform) ||
                ReadObjectReference(effect, "sessionSummaryText") is not Component summary ||
                !summary.transform.IsChildOf(session.transform))
                throw new InvalidOperationException(
                    "Battle collapsible content references are invalid.");
            UABattlePresenter presenter = FindSingle<UABattlePresenter>(roots);
            foreach (string buttonField in new[] { "submitButton", "cancelButton" })
            {
                if (ReadObjectReference(effect, buttonField) is not Button button ||
                    !button.transform.IsChildOf(session.transform))
                    throw new InvalidOperationException(
                        "Effect session " + buttonField + " is invalid.");
            }

            UAReadOnlyCardInspector[] inspectors = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAReadOnlyCardInspector>(true))
                .ToArray();
            if (inspectors.Length != 1)
                throw new InvalidOperationException(
                    "Battle scene requires exactly one read-only inspector.");
            UAReadOnlyCardInspector inspector = inspectors[0];
            UACardSelectionModalUI viewer = ReadObjectReference(inspector,
                "viewerModal") as UACardSelectionModalUI;
            if (viewer == null || viewer == selections[0] ||
                !viewer.transform.IsChildOf(inspector.transform) ||
                inspector.transform.IsChildOf(selections[0].transform) ||
                inspector.GetComponentsInChildren<UACollapsiblePanel>(true).Length != 0 ||
                inspector.GetComponentsInChildren<UAInputCommandAdapter>(true).Length != 0 ||
                inspector.GetComponentsInChildren<
                    UAAuthoritativeSelectionViewAdapter>(true).Length != 0 ||
                inspector.GetComponentsInChildren<Transform>(true).Any(item =>
                    item.name == "Collapse Button" ||
                    item.name == "Collapsed Status Bar"))
                throw new InvalidOperationException(
                    "Battle read-only inspector is not independent.");
            if (roots.SelectMany(root => root.GetComponentsInChildren<
                    UACollapsiblePanel>(true)).Count() != 4)
                throw new InvalidOperationException(
                    "Battle scene requires exactly four collapsible panels.");
            if (ReadObjectReference(inspector, "detailPresenterProvider") !=
                    ReadObjectReference(presenter, "cardDetailPresenterProvider") ||
                ReadObjectReference(presenter, "readOnlyInspectorProvider") != inspector)
                throw new InvalidOperationException(
                    "Battle presenter inspector provider is invalid.");
            UAAuthoritativeZonePanelUI[] zones = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAAuthoritativeZonePanelUI>(true))
                .ToArray();
            if (zones.Length != 2 || zones.Any(zone =>
                    ReadObjectReference(zone, "readOnlyInspectorProvider") != inspector))
                throw new InvalidOperationException(
                    "Battle zone inspector provider is invalid.");
            ValidateMatchResultDialog(results[0], presenter, panels[3]);

            UABattleInfoUI info = FindSingle<UABattleInfoUI>(roots);
            var hud = new List<Component> { info.apText, info.energyText };
            foreach (string field in new[]
            {
                "localActionPointsText", "opponentActionPointsText",
                "localEnergyText", "matchStatusText"
            })
                hud.Add(ReadObjectReference(presenter, field) as Component);
            foreach (UAAuthoritativeZonePanelUI zone in zones)
                foreach (string field in new[]
                {
                    "deckCountText", "graveyardCountText", "removeAreaCountText"
                })
                    hud.Add(ReadObjectReference(zone, field) as Component);
            if (hud.Any(item => item == null ||
                    item.GetComponentsInParent<UACollapsiblePanel>(true).Length != 0 ||
                    item.GetComponentsInChildren<UACollapsiblePanel>(true).Length != 0))
                throw new InvalidOperationException(
                    "Permanent battle HUD contains a collapsible panel.");
        }

        private static void ValidateMatchResultDialog(
            UAMatchResultDialog dialog, UABattlePresenter presenter,
            UACollapsiblePanel panel)
        {
            Transform root = dialog.transform;
            Transform frame = root.Find("MainFrame");
            Image backdrop = root.Find("BackgroundBlocker")
                ?.GetComponent<Image>();
            Image accent = root.Find("MainFrame/Accent")
                ?.GetComponent<Image>();
            TMP_Text title = root.Find("MainFrame/Title")
                ?.GetComponent<TMP_Text>();
            TMP_Text description = root.Find("MainFrame/Description")
                ?.GetComponent<TMP_Text>();
            TMP_Text feedback = root.Find("MainFrame/Feedback")
                ?.GetComponent<TMP_Text>();
            Button returnButton = root.Find("MainFrame/Return to Lobby")
                ?.GetComponent<Button>();
            Button collapseButton = root.Find("MainFrame/Collapse Button")
                ?.GetComponent<Button>();
            bool last = root.parent != null && root.GetSiblingIndex() == root.parent.childCount - 1;
            if (!last && root.parent != null && root.GetSiblingIndex() == root.parent.childCount - 2)
            {
                Transform trailing = root.parent.GetChild(root.parent.childCount - 1);
                if (trailing.GetComponent<UATutorialOverlayUI>() != null && !trailing.gameObject.activeSelf)
                {
                    ValidateTutorialBattleRoots(root.gameObject.scene.GetRootGameObjects());
                    last = true;
                }
            }
            bool canonical = root.parent != null &&
                root.parent.GetComponent<Canvas>() != null &&
                root.name == "Match Result Modal" &&
                !dialog.gameObject.activeSelf &&
                last &&
                dialog.GetComponents<UAMatchResultDialog>().Length == 1 &&
                panel != null &&
                ReadObjectReference(presenter, "matchResultDialog") == dialog &&
                ReadObjectReference(dialog, "fullContent") ==
                    frame?.gameObject &&
                ReadObjectReference(dialog, "backdrop") == backdrop &&
                ReadObjectReference(dialog, "accent") == accent &&
                ReadObjectReference(dialog, "titleText") == title &&
                ReadObjectReference(dialog, "descriptionText") == description &&
                ReadObjectReference(dialog, "feedbackText") == feedback &&
                ReadObjectReference(dialog, "returnToLobbyButton") ==
                    returnButton &&
                ReadObjectReference(dialog, "viewBattlefieldButton") ==
                    collapseButton &&
                ReadObjectReference(dialog, "collapsiblePanel") == panel &&
                ReadObjectReference(panel, "fullContent") ==
                    frame?.gameObject &&
                ReadObjectReference(panel, "backdrop") == backdrop &&
                backdrop != null && backdrop.raycastTarget &&
                returnButton != null && collapseButton != null &&
                returnButton.GetComponentInChildren<TMP_Text>(true)?.text ==
                    "Return to Lobby" &&
                collapseButton.GetComponentInChildren<TMP_Text>(true)?.text ==
                    "View Battlefield";
            if (!canonical)
                throw new InvalidOperationException(
                    "Battle match result dialog wiring is invalid.");
        }

        private static EvaRedDeckDefinition LoadProductionDeck()
        {
            TextAsset deckJson = AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/Decks/UA/Eva Red.json");
            if (deckJson == null)
                throw new InvalidOperationException(
                    "Production Eva Red.json is missing.");
            GameObject databaseObject = new GameObject(
                "UA build verifier card database");
            try
            {
                UACardDatabase database =
                    databaseObject.AddComponent<UACardDatabase>();
                MethodInfo awake = typeof(UACardDatabase).GetMethod("Awake",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                awake?.Invoke(database, null);
                if (database.Templates == null || database.Templates.Count == 0)
                    throw new InvalidOperationException(
                        "Production UACardDatabase loaded no templates.");
                return EvaRedDeckLoader.Load(deckJson, database);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(databaseObject);
            }
        }

        private static CardUsageRestrictionPolicy LoadProductionRestrictions()
        {
            TextAsset snapshot = Resources.Load<TextAsset>(
                "UA-Rules/card_usage_restrictions_jp");
            if (snapshot == null)
                throw new InvalidOperationException(
                    "Production card restriction snapshot is missing.");
            return EvaRedDeckLoader.LoadRestrictions(snapshot);
        }

        private static void ValidateProductionSnapshots(
            EvaRedDeckDefinition deck)
        {
            MatchState state = MatchSetupEngine.Create(
                "ua-build-verifier", deck, deck, 16016);
            var counts = new List<int>();
            for (int viewer = 0; viewer < 2; viewer++)
            {
                PlayerId player = new PlayerId(viewer);
                PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                    state, player);
                counts.Add(SnapshotPrivacyScanner.Scan(snapshot, state,
                    player).Count);
            }

            CardState candidate = state.Player(0).Hand.First();
            var pending = new EffectSessionState(
                "ua-build-verifier-session", new PlayerId(0), 1,
                new[] { candidate.TopInstanceId });
            typeof(MatchState).GetProperty(nameof(MatchState
                    .PendingEffectSession))?.SetValue(state, pending);
            PlayerSnapshot owner = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            PlayerSnapshot nonOwner = PlayerSnapshotBuilder.Build(
                state, new PlayerId(1));
            if (owner.PendingEffectSession == null ||
                nonOwner.PendingEffectSession != null)
                throw new InvalidOperationException(
                    "Pending EffectSession owner/non-owner visibility is " +
                    "incorrect.");
            counts.Add(SnapshotPrivacyScanner.Scan(owner, state,
                new PlayerId(0)).Count);
            counts.Add(SnapshotPrivacyScanner.Scan(nonOwner, state,
                new PlayerId(1)).Count);
            ValidatePrivacyViolationCounts(counts);
        }

        private static Scene OpenScene(string path)
        {
            Scene scene = EditorSceneManager.OpenScene(path,
                OpenSceneMode.Single);
            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException(
                    "Failed to load required scene: " + path + ".");
            return scene;
        }

        private static void ValidateMissingScripts(string path)
        {
            ValidateMissingScripts(OpenScene(path), path);
        }

        private static void ValidateMissingScripts(Scene scene, string path)
        {
            int missing = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<Transform>(true))
                .Sum(transform => GameObjectUtility
                    .GetMonoBehavioursWithMissingScriptCount(
                        transform.gameObject));
            if (missing != 0)
                throw new InvalidOperationException(
                    $"Scene {path} contains {missing} Missing Script " +
                    "reference(s).");
        }

        private static int Count<T>(IEnumerable<GameObject> roots)
            where T : Component
        {
            return roots.SelectMany(root =>
                root.GetComponentsInChildren<T>(true)).Count();
        }

        private static T FindSingle<T>(IEnumerable<GameObject> roots)
            where T : Component
        {
            return roots.SelectMany(root =>
                root.GetComponentsInChildren<T>(true)).Single();
        }

        private static void AddSerializedReferences(
            IDictionary<string, bool> references, UnityEngine.Object target,
            params string[] propertyNames)
        {
            SerializedObject serialized = new SerializedObject(target);
            foreach (string name in propertyNames)
            {
                SerializedProperty property = serialized.FindProperty(name);
                references[target.GetType().Name + "." + name] =
                    property != null && property.objectReferenceValue != null;
            }
        }

        private static UnityEngine.Object ReadObjectReference(
            UnityEngine.Object target, string propertyName)
        {
            return new SerializedObject(target).FindProperty(propertyName)
                ?.objectReferenceValue;
        }

        private static int ReadDefaultVersion(Type messageType)
        {
            object instance = Activator.CreateInstance(messageType, true);
            return (int)messageType.GetProperty("Version",
                BindingFlags.Instance | BindingFlags.Public)
                .GetValue(instance);
        }

        private static string[] DiscoverTestNames(string projectRoot,
            IEnumerable<string> names)
        {
            var assemblies = new List<Assembly>(AppDomain.CurrentDomain
                .GetAssemblies());
            foreach (string path in Directory.GetFiles(Path.Combine(
                         projectRoot, "Library", "ScriptAssemblies"),
                         "*.Tests.dll", SearchOption.TopDirectoryOnly))
            {
                if (assemblies.Any(item => string.Equals(item.Location, path,
                        StringComparison.OrdinalIgnoreCase)))
                    continue;
                try
                {
                    assemblies.Add(Assembly.Load(File.ReadAllBytes(path)));
                }
                catch (BadImageFormatException)
                {
                }
                catch (FileLoadException)
                {
                }
            }
            return DiscoverAttributedTestNames(assemblies, names);
        }

        internal static string[] DiscoverAttributedTestNames(
            IEnumerable<Assembly> assemblies, IEnumerable<string> names)
        {
            var discovered = new HashSet<string>(StringComparer.Ordinal);
            foreach (Assembly assembly in assemblies ?? Array.Empty<Assembly>())
            {
                foreach (Type type in SafeGetTypes(assembly))
                foreach (MethodInfo method in type.GetMethods(
                    BindingFlags.Instance | BindingFlags.Static |
                    BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (method.CustomAttributes.Any(attribute =>
                        attribute.AttributeType.FullName ==
                            "NUnit.Framework.TestAttribute" ||
                        attribute.AttributeType.FullName ==
                            "NUnit.Framework.TestCaseAttribute" ||
                        attribute.AttributeType.FullName ==
                            "NUnit.Framework.TestCaseSourceAttribute" ||
                        attribute.AttributeType.FullName ==
                            "UnityEngine.TestTools.UnityTestAttribute"))
                        discovered.Add(method.Name);
                }
            }
            return (names ?? Array.Empty<string>())
                .Distinct(StringComparer.Ordinal)
                .Where(name => discovered.Contains(name))
                .ToArray();
        }

        private static Type[] SafeGetTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                return exception.Types.Where(type => type != null).ToArray();
            }
        }

        private static void ReadExecutedCommandRoundTripEvidence(
            string projectRoot, int commandCount)
        {
            string resultPath = Path.Combine(projectRoot,
                "TestResults-PlayMode.xml");
            if (!File.Exists(resultPath))
                throw new InvalidOperationException(
                    "Fresh PlayMode execution evidence is missing.");
            var document = new System.Xml.XmlDocument();
            document.Load(resultPath);
            System.Xml.XmlNode[] cases = document.SelectNodes(
                    "//test-case[contains(@fullname," +
                    "'EverySupportedCommandRoundTrips')]")
                ?.Cast<System.Xml.XmlNode>().ToArray() ??
                Array.Empty<System.Xml.XmlNode>();
            int passed = cases.Count(node => node.Attributes?["result"]
                ?.Value == "Passed");
            ValidateExecutedCommandRoundTripEvidence(commandCount,
                cases.Length, passed);
        }

        private static void ValidatePackageSource(string source,
            IDictionary<string, string> actual,
            KeyValuePair<string, string> required)
        {
            string version = null;
            if (actual == null || !actual.TryGetValue(required.Key,
                    out version) || !string.Equals(version,
                    required.Value, StringComparison.Ordinal))
                throw new InvalidOperationException(
                    $"{source} package {required.Key} must be " +
                    $"{required.Value}; found '{version ?? "<missing>"}'.");
        }

        private static IEnumerable<MemberInfo> SerializableMembers(Type type)
        {
            return type.GetMembers(BindingFlags.Instance |
                    BindingFlags.Public | BindingFlags.NonPublic)
                .Where(member => member is FieldInfo ||
                    member is PropertyInfo);
        }

        private static Type MemberType(MemberInfo member)
        {
            return member is FieldInfo field ? field.FieldType :
                member is PropertyInfo property ? property.PropertyType : null;
        }

        private static bool ContainsType(Type candidate, Type forbidden)
        {
            if (candidate == null)
                return false;
            if (candidate == forbidden)
                return true;
            return candidate.IsArray
                ? ContainsType(candidate.GetElementType(), forbidden)
                : candidate.IsGenericType && candidate.GetGenericArguments()
                    .Any(argument => ContainsType(argument, forbidden));
        }

        private static bool IsMutableDomainState(Type candidate)
        {
            if (candidate == null)
                return false;
            if (candidate.IsArray)
                return IsMutableDomainState(candidate.GetElementType());
            if (candidate.IsGenericType && candidate.GetGenericArguments()
                .Any(IsMutableDomainState))
                return true;
            return candidate.Namespace == "FYP.UA.MatchCore" &&
                candidate.Name.EndsWith("State", StringComparison.Ordinal);
        }

        private static string[] NormalizeNames(IEnumerable<string> names)
        {
            return (names ?? Array.Empty<string>())
                .Select(name => name != null &&
                        name.EndsWith("Command", StringComparison.Ordinal)
                    ? name.Substring(0, name.Length - "Command".Length)
                    : name)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
        }
    }
}
