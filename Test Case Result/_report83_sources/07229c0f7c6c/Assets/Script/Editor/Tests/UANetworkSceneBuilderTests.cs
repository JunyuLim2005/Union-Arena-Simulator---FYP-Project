using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using FYP.CardContent.Editor;
using FYP.UA.Networking;
using FYP.UA.Presentation;
using NUnit.Framework;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FYP.UA.EditorTests
{
    public sealed class UANetworkSceneBuilderTests
    {
        private const string OnlineScenePath = "Assets/Scenes/UA/UA Online Lobby.unity";

        [TestCase("UA online bootstrap failed", LogType.Error)]
        [TestCase("Saved deck validation failed", LogType.Warning)]
        [TestCase("UA online leave failed on destroy", LogType.Error)]
        public void OnlineOwnerErrorLogOmitsExceptionDetails(
            string operation, LogType level)
        {
            MethodInfo logFailure = typeof(UAOnlineBootstrapRuntimeOwner)
                .GetMethod("LogSafeFailure", BindingFlags.NonPublic |
                    BindingFlags.Static);
            Assert.That(logFailure, Is.Not.Null);

            var inner = new Exception("relay-token-fake cardId-fake");
            var error = new InvalidOperationException(
                "192.0.2.45 Bearer fake-secret " +
                "aaaaaaaaaaaaaaaaaaaa.bbbbbbbbbbbbbbbbbbbb.cccccccccccccccccccc",
                inner);
            LogAssert.Expect(level,
                operation + ": InvalidOperationException");
            logFailure.Invoke(null, new object[] { operation, error, level });
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void OnlineLobbyBuilderRestoresAuthoredTitleInExistingScene()
        {
            FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobby();
            Scene scene = SceneManager.GetActiveScene();
            Text title = scene.GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren<Text>(true)).Single(item => item.name == "Title");
            try
            {
                title.text = "Changed title";
                title.rectTransform.anchoredPosition = Vector2.zero;
                Assert.That(EditorSceneManager.SaveScene(scene, OnlineScenePath), Is.True);
                FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobby();
                Text rebuilt = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<Text>(true)).Single(item => item.name == "Title");
                Assert.That(rebuilt.text, Is.EqualTo("Online lobby"));
                Assert.That(rebuilt.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(0f, 380f)));
            }
            finally
            {
                // Keep the authored scene intact even during the expected RED run.
                Text restored = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<Text>(true)).Single(item => item.name == "Title");
                restored.text = "Online lobby";
                restored.rectTransform.anchoredPosition = new Vector2(0f, 380f);
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), OnlineScenePath);
                FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobby();
            }
        }

        [Test]
        public void OnlineLobbyDeckCaptionShowsSelectedDeckAfterBind()
        {
            FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobby();
            UAOnlineLobbyUI ui = SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<UAOnlineLobbyUI>(true)).Single();
            // Construction does not initialize UGS or make any service calls.
            using var session = new UAOnlineSession(new UgsOnlinePlatformAdapter(),
                new UAOnlineCompatibility("test", 1, "rules", "cards"),
                _ => throw new AssertionException("Room creation is not used by this UI check."));
            try
            {
                Assert.That(ui.DeckDropdown.options, Is.Empty);
                Assert.That(ui.DeckDropdown.captionText.text, Is.Empty);
                ui.Bind(session, new[] { "牌组甲", "牌组乙" },
                    _ => DeckSelectionResult.Valid("有效"));
                Assert.That(ui.DeckDropdown.captionText.text, Is.EqualTo("牌组甲"));
                ui.DeckDropdown.value = 1;
                Assert.That(ui.DeckDropdown.captionText.text, Is.EqualTo("牌组乙"));
            }
            finally
            {
                EditorSceneManager.OpenScene(OnlineScenePath, OpenSceneMode.Single);
            }
        }

        [Test]
        public void OnlineLobbyContainsNoIpOrPortControls()
        {
            MethodInfo build = typeof(FYP.UA.Editor.UANetworkSceneBuilder)
                .GetMethod("BuildOnlineLobbyTwiceAndValidate");
            Assert.That(build, Is.Not.Null, "Online lobby builder is required.");
            build.Invoke(null, null);
            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(OnlineScenePath));
            AssertSingle<NetworkManager>(roots);
            AssertSingle<UnityTransport>(roots);
            AssertSingle<UAOnlineBootstrapRuntimeOwner>(roots);
            AssertSingle<UAOnlineLobbyUI>(roots);
            AssertSingle<Canvas>(roots);
            AssertSingle<EventSystem>(roots);
            AssertSingle<UACardDatabase>(roots);
            Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Sum(item => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject)), Is.Zero);
            InputField[] inputs = roots.SelectMany(root => root.GetComponentsInChildren<InputField>(true)).ToArray();
            Assert.That(inputs.Select(input => input.name), Is.EquivalentTo(new[] { "Player name", "Room name" }));
            foreach (string text in roots.SelectMany(root => root.GetComponentsInChildren<Text>(true))
                .Select(item => item.text).Concat(roots.SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true)).Select(item => item.text)))
                Assert.That(text, Does.Not.Match("(?i)\\b(IP|port)\\b|127\\.0\\.0\\.1|7777"));
            var ui = new SerializedObject(roots.SelectMany(root => root.GetComponentsInChildren<UAOnlineLobbyUI>(true)).Single());
            GameObject overlay = (GameObject)ui.FindProperty(
                "creatingRoomOverlay")?.objectReferenceValue;
            TMP_Text progress = (TMP_Text)ui.FindProperty(
                "creatingProgressText")?.objectReferenceValue;
            TMP_Text title = (TMP_Text)ui.FindProperty(
                "creatingRoomTitleText")?.objectReferenceValue;
            TMP_Text message = (TMP_Text)ui.FindProperty(
                "creatingRoomMessageText")?.objectReferenceValue;
            Assert.That(overlay, Is.Not.Null);
            Assert.That(overlay.activeSelf, Is.False);
            RectTransform overlayRect = overlay.GetComponent<RectTransform>();
            Assert.That(overlayRect.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(overlayRect.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(overlayRect.offsetMin, Is.EqualTo(Vector2.zero));
            Assert.That(overlayRect.offsetMax, Is.EqualTo(Vector2.zero));
            Assert.That(progress, Is.Not.Null);
            Assert.That(progress.transform.IsChildOf(overlay.transform), Is.True);
            Assert.That(overlay.transform.parent, Is.EqualTo(ui.targetObject is Component component
                ? component.transform : null));
            Assert.That(overlay.GetComponent<Image>().raycastTarget, Is.True);
            Assert.That(overlay.transform.GetSiblingIndex(),
                Is.EqualTo(overlay.transform.parent.childCount - 1));
            Assert.That(overlay.GetComponentsInChildren<Button>(true), Is.Empty);
            Assert.That(roots.SelectMany(root =>
                root.GetComponentsInChildren<Transform>(true)).Count(item =>
                    item.name == "Creating room overlay"), Is.EqualTo(1));
            Assert.That(roots.SelectMany(root =>
                root.GetComponentsInChildren<Transform>(true)).Count(item =>
                    item.name == "Joining room overlay"), Is.Zero);
            Assert.That(title, Is.Not.Null);
            Assert.That(message, Is.Not.Null);
            Assert.That(title.transform, Is.EqualTo(overlay.transform.Find("Modal/Title")));
            Assert.That(message.transform, Is.EqualTo(overlay.transform.Find("Modal/Message")));
            Assert.That(title.text, Is.EqualTo("Creating room"));
            Assert.That(message.text,
                Is.EqualTo("Setting up the online session and Relay connection.\n" +
                    "Please wait. Do not close the game."));
            foreach (FieldInfo field in typeof(UAOnlineLobbyUI).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Where(field => field.IsDefined(typeof(SerializeField), false)))
                Assert.That(ui.FindProperty(field.Name).objectReferenceValue, Is.Not.Null, field.Name);
            Transform list = ((Transform)ui.FindProperty("roomListRoot").objectReferenceValue);
            GameObject template = (GameObject)ui.FindProperty("rowTemplate").objectReferenceValue;
            Assert.That(template.activeSelf, Is.False);
            Assert.That(template.transform.IsChildOf(list), Is.False);
            Assert.That(list.childCount, Is.Zero);
            Assert.That(template.GetComponent<Button>(), Is.Not.Null);
            foreach (string column in new[] { "Room Name", "Host Name", "Players", "Status", "Region" })
                Assert.That(template.transform.Find(column)?.GetComponent<TMP_Text>(), Is.Not.Null, column);
            var owner = new SerializedObject(roots.SelectMany(root => root.GetComponentsInChildren<UAOnlineBootstrapRuntimeOwner>(true)).Single());
            foreach (string reference in new[] { "networkManager", "restrictionSnapshot", "cardDatabase", "lobbyUI" })
                Assert.That(owner.FindProperty(reference).objectReferenceValue, Is.Not.Null, reference);
        }

        [TestCase("anchorMin")]
        [TestCase("anchorMax")]
        [TestCase("offsetMin")]
        [TestCase("offsetMax")]
        public void CreatingOverlayVerifierRejectsIncompleteCanvasStretch(string fault)
        {
            FYP.UA.Editor.UANetworkSceneBuilder.BuildOnlineLobby();
            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
            UAOnlineLobbyUI ui = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAOnlineLobbyUI>(true)).Single();
            var state = new SerializedObject(ui);
            RectTransform overlay = ((GameObject)state.FindProperty(
                "creatingRoomOverlay").objectReferenceValue).GetComponent<RectTransform>();
            try
            {
                overlay.anchorMin = Vector2.zero;
                overlay.anchorMax = Vector2.one;
                overlay.offsetMin = Vector2.zero;
                overlay.offsetMax = Vector2.zero;
                switch (fault)
                {
                    case "anchorMin": overlay.anchorMin = new Vector2(0.1f, 0f); break;
                    case "anchorMax": overlay.anchorMax = new Vector2(0.9f, 1f); break;
                    case "offsetMin": overlay.offsetMin = Vector2.one; break;
                    case "offsetMax": overlay.offsetMax = -Vector2.one; break;
                }
                InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
                    FYP.UA.Editor.UANetworkBuildVerifier.ValidateOnlineLobbyRoots(roots));
                Assert.That(error.Message, Does.Contain("stretch"));
            }
            finally
            {
                EditorSceneManager.OpenScene(OnlineScenePath, OpenSceneMode.Single);
            }
        }

        [UnityTest]
        public System.Collections.IEnumerator OnlineLobbyBuildSettingsRetainTheSceneAssetGuid()
        {
            MethodInfo build = typeof(FYP.UA.Editor.UANetworkSceneBuilder).GetMethod("BuildOnlineLobby");
            Assert.That(build, Is.Not.Null);
            build.Invoke(null, null);
            yield return null; // Build Settings persist on the following Editor update.
            var online = EditorBuildSettings.scenes.Single(item => item.path == OnlineScenePath);
            string guid = AssetDatabase.AssetPathToGUID(OnlineScenePath);
            Assert.That(online.guid.ToString(), Is.EqualTo(guid));
            Assert.That(File.ReadAllText("ProjectSettings/EditorBuildSettings.asset"),
                Does.Match(Regex.Escape("path: " + OnlineScenePath) + @"\r?\n\s+guid: " + guid));
        }

        [Test]
        public void OnlineLobbyReusesLanVisualsAndSerializesIdentically()
        {
            MethodInfo build = typeof(FYP.UA.Editor.UANetworkSceneBuilder).GetMethod("BuildOnlineLobby");
            Assert.That(build, Is.Not.Null);
            build.Invoke(null, null);
            byte[] first = File.ReadAllBytes(OnlineScenePath);
            build.Invoke(null, null);
            CollectionAssert.AreEqual(first, File.ReadAllBytes(OnlineScenePath));
            GameObject[] online = SceneManager.GetActiveScene().GetRootGameObjects();
            Image background = online.SelectMany(root => root.GetComponentsInChildren<Image>(true)).Single(item => item.name == "Background");
            Color backgroundColor = background.color;
            Sprite panelSprite = online.SelectMany(root => root.GetComponentsInChildren<Image>(true)).Single(item => item.name == "Lobby panel").sprite;
            Font font = online.SelectMany(root => root.GetComponentsInChildren<Text>(true)).First().font;
            TMP_FontAsset tmpFont = online.SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true)).First().font;
            ColorBlock colors = online.SelectMany(root => root.GetComponentsInChildren<Button>(true)).First().colors;
            GameObject[] lan = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.NetworkBootstrapScenePath, OpenSceneMode.Single).GetRootGameObjects();
            Assert.That(backgroundColor, Is.EqualTo(lan.SelectMany(root => root.GetComponentsInChildren<Image>(true)).Single(item => item.name == "Background").color));
            Assert.That(panelSprite, Is.EqualTo(lan.SelectMany(root => root.GetComponentsInChildren<Image>(true)).Single(item => item.name == "Lobby panel").sprite));
            Assert.That(font, Is.EqualTo(lan.SelectMany(root => root.GetComponentsInChildren<Text>(true)).First().font));
            Assert.That(tmpFont, Is.EqualTo(lan.SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true)).First().font));
            Assert.That(colors, Is.EqualTo(lan.SelectMany(root => root.GetComponentsInChildren<Button>(true)).First().colors));
        }
        [Test]
        public void BattleAudioBuilderRunsTwiceWithoutDuplicates()
        {
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattleAudio();
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattleAudio();
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.BattleScenePath, OpenSceneMode.Single);
            UABattlePresenter presenter = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<
                    UABattlePresenter>(true)).Single();
            UABattleAudioController[] controllers = presenter.GetComponents<
                UABattleAudioController>();
            Assert.That(controllers, Has.Length.EqualTo(1));

            var state = new SerializedObject(controllers[0]);
            Assert.That(AssetDatabase.GetAssetPath(state.FindProperty(
                "battleMusic").objectReferenceValue),
                Is.EqualTo("Assets/Audio/UA/Battle/Slow Stride Loop.ogg"));
            Assert.That(AssetDatabase.GetAssetPath(state.FindProperty(
                "drawCardSound").objectReferenceValue),
                Is.EqualTo("Assets/Audio/UA/SFX/draw.wav"));
            Assert.That(AssetDatabase.GetAssetPath(state.FindProperty(
                "playCardSound").objectReferenceValue),
                Is.EqualTo("Assets/Audio/UA/SFX/playcard.wav"));
            Assert.That(state.FindProperty("bgmVolume").floatValue,
                Is.EqualTo(0.25f));
            Assert.That(state.FindProperty("sfxVolume").floatValue,
                Is.EqualTo(0.8f));
        }

        [Test]
        public void BattleAudioAssetsUseRuntimeAppropriateImportModes()
        {
            const string bgmPath =
                "Assets/Audio/UA/Battle/Slow Stride Loop.ogg";
            const string drawPath = "Assets/Audio/UA/SFX/draw.wav";
            const string playPath = "Assets/Audio/UA/SFX/playcard.wav";

            Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(bgmPath), Is.Not.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(drawPath), Is.Not.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<AudioClip>(playPath), Is.Not.Null);

            var bgmImporter = (AudioImporter)AssetImporter.GetAtPath(bgmPath);
            Assert.That(bgmImporter.defaultSampleSettings.loadType,
                Is.EqualTo(AudioClipLoadType.Streaming));
            foreach (string path in new[] { drawPath, playPath })
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.defaultSampleSettings.loadType,
                    Is.EqualTo(AudioClipLoadType.DecompressOnLoad));
            }
        }

        [Test]
        public void AuthoritativeSelectionBridgeContractExists()
        {
            Type adapterType = Type.GetType(
                "UAAuthoritativeSelectionViewAdapter, Assembly-CSharp");
            Type modalType = Type.GetType(
                "UACardSelectionModalUI, Assembly-CSharp");
            Assert.That(adapterType, Is.Not.Null);
            Assert.That(modalType, Is.Not.Null);
            Assert.That(typeof(IUAEffectCardSelectionView)
                .IsAssignableFrom(adapterType), Is.True);
            Assert.That(modalType.GetMethod("OpenAuthoritative"), Is.Not.Null);
            Assert.That(modalType.GetMethod(
                "SetAuthoritativeInteractionEnabled"), Is.Not.Null);
            Assert.That(modalType.GetMethod("CloseAuthoritative"), Is.Not.Null);
            Assert.That(modalType.GetMethod("OpenDefinitionViewer"), Is.Not.Null);
            Assert.That(modalType.GetMethod("OpenDefinitionSelectionViewer"),
                Is.Not.Null);
        }

        [Test]
        public void BuilderRunsTwiceWithoutDuplicatesAndWritesExactSettings()
        {
            FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate();
            GameObject[] roots = SceneManager.GetActiveScene()
                .GetRootGameObjects();

            AssertSingle<NetworkManager>(roots);
            AssertSingle<UnityTransport>(roots);
            AssertSingle<UANetworkBootstrapRuntimeOwner>(roots);
            AssertSingle<Canvas>(roots);
            AssertSingle<EventSystem>(roots);
            AssertSingle<UANetworkBootstrapUI>(roots);
            AssertSingle<TMP_Dropdown>(roots);
            Assert.That(roots.SelectMany(root =>
                    root.GetComponentsInChildren<Button>(true))
                .Count(button => button.name == "Back"), Is.EqualTo(1));
            CanvasScaler scaler = roots.SelectMany(root =>
                    root.GetComponentsInChildren<CanvasScaler>(true))
                .Single();
            Assert.That(scaler.uiScaleMode,
                Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(scaler.referenceResolution,
                Is.EqualTo(new Vector2(1920f, 1080f)));
            string[] copy = roots.SelectMany(root =>
                    root.GetComponentsInChildren<TMP_Text>(true))
                .Select(text => text.text).Concat(roots.SelectMany(root =>
                    root.GetComponentsInChildren<Text>(true))
                .Select(text => text.text)).ToArray();
            foreach (string expected in new[]
            {
                "Network lobby", "Choose deck · connect · ready", "Deck",
                "IP address", "Port", "Create local room", "Connect to host", "Room status",
                "Ready up", "Back"
            })
                Assert.That(copy, Does.Contain(expected), expected);
            UANetworkBootstrapUI ui = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UANetworkBootstrapUI>(true))
                .Single();
            SerializedObject uiState = new SerializedObject(ui);
            Assert.That(uiState.FindProperty("deckDropdown")
                .objectReferenceValue, Is.Not.Null);
            Assert.That(uiState.FindProperty("backButton")
                .objectReferenceValue, Is.Not.Null);
            UANetworkBootstrapRuntimeOwner owner = roots.SelectMany(root =>
                    root.GetComponentsInChildren<
                        UANetworkBootstrapRuntimeOwner>(true)).Single();
            Assert.That(new SerializedObject(owner).FindProperty(
                "restrictionSnapshot").objectReferenceValue, Is.Not.Null);
            CollectionAssert.AreEqual(new[]
            {
                "Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity",
                "Assets/Scenes/UA/UA Main Menu.unity",
                "Assets/Scenes/UA/UA Settings.unity",
                "Assets/Scenes/UA/UA Tutorial Bootstrap.unity",
                "Assets/Scenes/UA/UA Network Bootstrap.unity",
                "Assets/Scenes/UA/UA Online Lobby.unity",
                "Assets/Scenes/UA/UA Battle Zone.unity",
                "Assets/Scenes/UA/UA Deck Builder Scene.unity"
            }, EditorBuildSettings.scenes.Select(item => item.path));
        }

        [Test]
        public void BattleSceneUsesOnlyAuthoredRectTransformPositions()
        {
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.BattleScenePath, OpenSceneMode.Single);
            Type layoutType = Type.GetType(
                "UABattleRelativeLayout, Assembly-CSharp");

            Assert.That(layoutType, Is.Not.Null);
            Assert.That(scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren(layoutType, true)),
                Is.Empty,
                "Battle UI positions must come only from scene components.");
        }

        [Test]
        public void DeckBuilderAndBattleUseMainMenuThemeBackground()
        {
            Color expected = UAModernTheme.Background;
            Scene mainMenu = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.MainMenuScenePath,
                OpenSceneMode.Single);
            Image background = mainMenu.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Image>(true))
                .Single(image => image.name == "Background");
            Assert.That(background.color, Is.EqualTo(expected));

            foreach (string path in new[]
            {
                CardContentBuildSceneOrder.DeckBuilderScenePath,
                CardContentBuildSceneOrder.BattleScenePath
            })
            {
                Scene scene = EditorSceneManager.OpenScene(path,
                    OpenSceneMode.Single);
                Camera camera = scene.GetRootGameObjects()
                    .SelectMany(root =>
                        root.GetComponentsInChildren<Camera>(true))
                    .Single(item => item.name == "Main Camera");
                Assert.That(camera.backgroundColor, Is.EqualTo(expected),
                    path);
            }
        }

        [Test]
        public void LeftDetailPanelContainsVisibleScrollableEffectText()
        {
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.BattleScenePath, OpenSceneMode.Single);
            Transform leftPanel = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<Transform>(true))
                .Single(item => item.name == "Left_Detail_Panel");
            ScrollRect scrollRect = leftPanel.GetComponentInChildren<ScrollRect>(
                true);

            Assert.That(scrollRect, Is.Not.Null);
            Assert.That(scrollRect.viewport, Is.Not.Null);
            Assert.That(scrollRect.content, Is.Not.Null);
            Assert.That(leftPanel.GetComponent<LayoutElement>().preferredWidth,
                Is.GreaterThan(0f));
            Assert.That(scrollRect.GetComponent<RectTransform>().sizeDelta.x,
                Is.GreaterThan(0f));
            Assert.That(scrollRect.GetComponent<RectTransform>().sizeDelta.y,
                Is.GreaterThan(0f));
            Assert.That(scrollRect.viewport.GetComponent<Mask>(), Is.Not.Null);
            Assert.That(scrollRect.content.GetComponentInChildren<TMP_Text>(true),
                Is.Not.Null);
        }

        [Test]
        public void BattleSceneMatchesApprovedWebBlueprint()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            RectTransform[] rects = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<RectTransform>(true)).ToArray();
            RectTransform board = rects.Single(rect => rect.name == "Modern Battle Board");
            RectTransform detail = rects.Single(rect => rect.name == "Left_Detail_Panel");
            RectTransform summary = rects.Single(rect => rect.name == "Modern Player Summary");
            Assert.That(summary.anchoredPosition.x, Is.LessThan(board.anchoredPosition.x));
            Assert.That(detail.anchoredPosition.x, Is.GreaterThan(board.anchoredPosition.x));
            Assert.That(board.sizeDelta.x, Is.GreaterThan(1000));
        }

        [Test]
        public void BattleSceneHasAccurateEnglishDefaultsWithoutPlaceholders()
        {
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.BattleScenePath, OpenSceneMode.Single);
            string[] copy = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<TMP_Text>(true))
                .Select(text => text.text)
                .Concat(scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<Text>(true)).Select(text => text.text))
                .ToArray();

            Assert.That(copy, Does.Contain("AP draw"));
            Assert.That(copy, Does.Contain("Skip block"));
            Assert.That(copy, Does.Contain("AP 0/0"));
            Assert.That(copy, Does.Contain("Current phase"));
            Assert.That(copy, Does.Contain("Next phase"));
            Assert.That(copy, Does.Contain("Choose an effect"));
            Assert.That(copy, Does.Not.Contain("New Text"));
            Assert.That(copy, Does.Not.Contain("New text"));
            Assert.That(copy, Does.Not.Contain("Choose 1 effect"));
        }

        [Test]
        public void BattleWiringPassPreservesAuthoredWebBlueprint()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string scenePath = CardContentBuildSceneOrder.BattleScenePath;
            string before = File.ReadAllText(Path.Combine(projectRoot, scenePath));

            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();

            string after = File.ReadAllText(Path.Combine(projectRoot, scenePath));
            Assert.That(after, Is.EqualTo(before),
                "Repeated Battle wiring must not change the scene file.");
            BattleSceneMatchesApprovedWebBlueprint();
        }

        [Test]
        public void BattleButtonBuilderRunsTwiceWithoutDuplicates()
        {
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath,
                OpenSceneMode.Single);

            GameObject[] roots = SceneManager.GetActiveScene()
                .GetRootGameObjects();
            Transform[] allTransforms = roots.SelectMany(root =>
                root.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform[] passBlocks = allTransforms
                .Where(item => item.name == "Pass Block Button").ToArray();
            Transform[] drawButtons = allTransforms
                .Where(item => item.name == "AP Draw Button").ToArray();
            Assert.That(passBlocks, Has.Length.EqualTo(1));
            Assert.That(drawButtons, Has.Length.EqualTo(1));
            Assert.That(passBlocks[0].GetComponent<Button>(), Is.Not.Null);
            Assert.That(drawButtons[0].GetComponent<Button>(), Is.Not.Null);
            Assert.That(passBlocks[0].GetComponentInChildren<Text>(true).text,
                Is.EqualTo("Skip block"));
            Assert.That(drawButtons[0].GetComponentInChildren<Text>(true).text,
                Is.EqualTo("AP draw"));

            UABattlePresenter presenter = roots.SelectMany(root =>
                root.GetComponentsInChildren<UABattlePresenter>(true))
                .Single();
            SerializedObject serialized = new SerializedObject(presenter);
            Assert.That(serialized.FindProperty("passBlockButton")
                .objectReferenceValue, Is.EqualTo(
                passBlocks[0].GetComponent<Button>()));
            Assert.That(serialized.FindProperty("apDrawCardButton")
                .objectReferenceValue, Is.EqualTo(
                drawButtons[0].GetComponent<Button>()));
            TMP_Text opponentAp = serialized.FindProperty(
                "opponentActionPointsText").objectReferenceValue as TMP_Text;
            Assert.That(opponentAp, Is.Not.Null);
            UABattleInfoUI info = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UABattleInfoUI>(true))
                .Single();
            Assert.That(serialized.FindProperty("localEnergyText")
                .objectReferenceValue, Is.SameAs(info.energyText));
            Type layoutType = Type.GetType(
                "UABattleRelativeLayout, Assembly-CSharp");
            Assert.That(layoutType, Is.Not.Null);
            Assert.That(allTransforms.Select(item =>
                    item.GetComponent(layoutType))
                .Where(item => item != null), Is.Empty);

            UAAuthoritativeZonePanelUI[] zonePanels = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAAuthoritativeZonePanelUI>(true))
                .ToArray();
            Assert.That(zonePanels, Has.Length.EqualTo(2));
            Assert.That(roots.SelectMany(root =>
                root.GetComponentsInChildren<UAReadOnlyCardInspector>(true)).Count(),
                Is.EqualTo(1));
            Assert.That(allTransforms.Count(item =>
                item.name == "Read Only Card Inspector"), Is.EqualTo(1));
            Assert.That(allTransforms.Count(item =>
                item.name == "Collapsed Status Bar"), Is.EqualTo(4));
            Assert.That(allTransforms.Count(item =>
                item.name == "Collapse Button"), Is.EqualTo(4));
            UAReadOnlyCardInspector inspector = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAReadOnlyCardInspector>(true)).Single();
            Assert.That(inspector.GetComponentsInChildren<UACollapsiblePanel>(true),
                Is.Empty);
            Assert.That(inspector.GetComponentsInChildren<UAInputCommandAdapter>(true),
                Is.Empty);
            Assert.That(inspector.GetComponentsInChildren<UAAuthoritativeSelectionViewAdapter>(true),
                Is.Empty);
            var inspectorState = new SerializedObject(inspector);
            UACardSelectionModalUI viewer = inspectorState.FindProperty("viewerModal")
                .objectReferenceValue as UACardSelectionModalUI;
            Assert.That(viewer, Is.Not.Null);
            Assert.That(viewer.transform.IsChildOf(inspector.transform), Is.True);
            Assert.That(inspectorState.FindProperty("detailPresenterProvider")
                .objectReferenceValue, Is.EqualTo(serialized.FindProperty(
                    "cardDetailPresenterProvider").objectReferenceValue));
            Assert.That(serialized.FindProperty("readOnlyInspectorProvider")
                .objectReferenceValue, Is.SameAs(inspector));
            UAAuthoritativeSelectionViewAdapter selection = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAAuthoritativeSelectionViewAdapter>(true)).Single();
            var selectionModal = (UACardSelectionModalUI)new SerializedObject(selection)
                .FindProperty("modalUI").objectReferenceValue;
            Assert.That(viewer, Is.Not.SameAs(selectionModal));
            UAOptionSelectionModalUI optionModal = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAOptionSelectionModalUI>(true)).Single();
            UAEffectSessionPresenter effect = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAEffectSessionPresenter>(true)).Single();
            var effectState = new SerializedObject(effect);
            var effectRoot = (GameObject)effectState.FindProperty("sessionRoot")
                .objectReferenceValue;
            Assert.That(effectRoot.name, Is.EqualTo("Effect Session Root"));
            Assert.That(allTransforms.Count(item => item.name == "Effect Session Root"),
                Is.EqualTo(1));
            Assert.That(roots.SelectMany(root =>
                root.GetComponentsInChildren<UACollapsiblePanel>(true)).Count(),
                Is.EqualTo(4));
            foreach (GameObject target in new[]
                { selectionModal.gameObject, optionModal.gameObject, effectRoot })
            {
                UACollapsiblePanel collapsible = target.GetComponent<UACollapsiblePanel>();
                Assert.That(collapsible, Is.Not.Null, target.name);
                var panelState = new SerializedObject(collapsible);
                Assert.That(panelState.FindProperty("fullContent"), Is.Not.Null);
                var content = panelState.FindProperty("fullContent")
                    .objectReferenceValue as GameObject;
                Assert.That(content, Is.Not.Null, target.name);
                Assert.That(content, Is.Not.SameAs(target));
                Assert.That(content.transform.IsChildOf(target.transform), Is.True);
                Assert.That(panelState.FindProperty("backdrop").objectReferenceValue,
                    Is.Not.Null, target.name);
            }
            Assert.That(new SerializedObject(selectionModal).FindProperty("collapsiblePanel")
                .objectReferenceValue, Is.EqualTo(selectionModal.GetComponent<UACollapsiblePanel>()));
            Assert.That(new SerializedObject(optionModal).FindProperty("collapsiblePanel")
                .objectReferenceValue, Is.EqualTo(optionModal.GetComponent<UACollapsiblePanel>()));
            Assert.That(effectState.FindProperty("inlineCollapsiblePanel")
                .objectReferenceValue, Is.EqualTo(effectRoot.GetComponent<UACollapsiblePanel>()));
            UAMatchResultDialog[] results = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAMatchResultDialog>(true))
                .ToArray();
            Assert.That(results, Has.Length.EqualTo(1));
            UAMatchResultDialog result = results[0];
            Assert.That(result.name, Is.EqualTo("Match Result Modal"));
            Assert.That(result.gameObject.activeSelf, Is.False);
            Assert.That(result.transform.GetSiblingIndex(),
                Is.EqualTo(result.transform.parent.childCount - 2));
            Transform tutorial = result.transform.parent.GetChild(result.transform.parent.childCount - 1);
            Assert.That(tutorial.GetComponent<UATutorialOverlayUI>(), Is.Not.Null);
            Assert.That(tutorial.gameObject.activeSelf, Is.False);
            Assert.That(result.GetComponents<UACollapsiblePanel>(),
                Has.Length.EqualTo(1));
            Assert.That(result.transform.Find("BackgroundBlocker"),
                Is.Not.Null);
            Assert.That(result.transform.Find("MainFrame/Accent"),
                Is.Not.Null);
            Assert.That(result.transform.Find("MainFrame/Collapse Button")
                .GetComponentInChildren<TMP_Text>(true).text,
                Is.EqualTo("View Battlefield"));
            Assert.That(result.transform.Find("MainFrame/Return to Lobby")
                .GetComponentInChildren<TMP_Text>(true).text,
                Is.EqualTo("Return to Lobby"));
            Assert.That(serialized.FindProperty("matchResultDialog")
                .objectReferenceValue, Is.SameAs(result));
            var panelsByKey = zonePanels.ToDictionary(panel =>
                new SerializedObject(panel).FindProperty("panelKey")
                    .stringValue);
            Assert.That(panelsByKey.Keys,
                Is.EquivalentTo(new[] { "Player", "Opponent" }));
            foreach (UAAuthoritativeZonePanelUI panel in zonePanels)
            {
                var panelState = new SerializedObject(panel);
                Assert.That(panelState.FindProperty("readOnlyInspectorProvider")
                    .objectReferenceValue, Is.SameAs(inspector));
                foreach (string fieldName in new[]
                {
                    "modalUI", "deckCountText", "graveyardCountText",
                    "removeAreaCountText", "graveyardButton",
                    "removeAreaButton"
                })
                {
                    Assert.That(panelState.FindProperty(fieldName)
                        .objectReferenceValue, Is.Not.Null,
                        $"{panel.name}.{fieldName}");
                }
            }
            Transform nextPhase = allTransforms.Single(item =>
                item.name == "Switch Phase Button");
            Assert.That(nextPhase.GetComponentInChildren<TextMeshProUGUI>(
                true).text, Is.EqualTo("Next phase"));
        }

        [Test]
        public void RebuildingInspectorDoesNotCloneCollapseControls()
        {
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.BattleScenePath, OpenSceneMode.Single);
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                UAReadOnlyCardInspector oldInspector = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UAReadOnlyCardInspector>(true)).Single();
                UACardSelectionModalUI selection = roots.SelectMany(root =>
                        root.GetComponentsInChildren<UACardSelectionModalUI>(true))
                    .Single(modal => modal.name == "SelectionModalUI");
                Assert.That(selection.transform.GetComponentsInChildren<Transform>(true)
                    .Count(item => item.name == "Collapse Button"), Is.EqualTo(1));
                Assert.That(selection.transform.GetComponentsInChildren<Transform>(true)
                    .Count(item => item.name == "Collapsed Status Bar"), Is.EqualTo(1));
                UnityEngine.Object.DestroyImmediate(oldInspector.gameObject);
                UABattlePresenter presenter = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UABattlePresenter>(true)).Single();
                UAOptionSelectionModalUI option = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UAOptionSelectionModalUI>(true)).Single();
                MethodInfo rebuild = typeof(FYP.UA.Editor.UANetworkSceneBuilder)
                    .GetMethod("EnsureCollapsibleBattlePanels",
                        BindingFlags.NonPublic | BindingFlags.Static);
                Assert.That(rebuild, Is.Not.Null);
                object[] arguments = { roots, presenter, selection, option };
                rebuild.Invoke(null, arguments);
                UAReadOnlyCardInspector inspector = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UAReadOnlyCardInspector>(true)).Single();
                UACardSelectionModalUI viewer = new SerializedObject(inspector)
                    .FindProperty("viewerModal").objectReferenceValue as
                    UACardSelectionModalUI;
                selection = roots.SelectMany(root =>
                        root.GetComponentsInChildren<UACardSelectionModalUI>(true))
                    .Single(modal => modal.name == "SelectionModalUI");
                Assert.That(viewer, Is.Not.Null);
                Assert.That(viewer, Is.Not.SameAs(selection));
                Assert.That(viewer.transform.IsChildOf(inspector.transform), Is.True);
                Assert.That(inspector.GetComponentsInChildren<Transform>(true)
                    .Count(item => item.name == "Collapse Button"), Is.Zero);
                Assert.That(inspector.GetComponentsInChildren<Transform>(true)
                    .Count(item => item.name == "Collapsed Status Bar"), Is.Zero);
                Assert.That(inspector.GetComponentsInChildren<UACollapsiblePanel>(true),
                    Is.Empty);
                Assert.That(inspector.GetComponentsInChildren<UAInputCommandAdapter>(true),
                    Is.Empty);
                Assert.That(inspector.GetComponentsInChildren<
                    UAAuthoritativeSelectionViewAdapter>(true), Is.Empty);
                Assert.That(selection.transform.GetComponentsInChildren<Transform>(true)
                    .Count(item => item.name == "Collapse Button"), Is.EqualTo(1));
                Assert.That(selection.transform.GetComponentsInChildren<Transform>(true)
                    .Count(item => item.name == "Collapsed Status Bar"), Is.EqualTo(1));

                rebuild.Invoke(null, arguments);
                Assert.That(inspector.GetComponentsInChildren<Transform>(true)
                    .Count(item => item.name == "Collapse Button" ||
                        item.name == "Collapsed Status Bar"), Is.Zero);
                Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<
                    UAReadOnlyCardInspector>(true)).Count(), Is.EqualTo(1));
            }
            finally
            {
                EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath,
                    OpenSceneMode.Single);
            }
        }

        [Test]
        public void BattleZonePanelsRetainRuntimeReferences()
        {
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();

            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
            UAAuthoritativeZonePanelUI[] panels = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAAuthoritativeZonePanelUI>(true))
                .ToArray();
            var byKey = panels.ToDictionary(panel => new SerializedObject(panel)
                .FindProperty("panelKey").stringValue);
            Assert.That(byKey.Keys, Is.EquivalentTo(new[] { "Player", "Opponent" }));
            UAAuthoritativeZonePanelUI player = byKey["Player"];
            UAAuthoritativeZonePanelUI opponent = byKey["Opponent"];
            UAInputCommandAdapter inputAdapter = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UAInputCommandAdapter>(true))
                .Single();

            Assert.That((player.GetComponent<UABattleZonePanelUI>()).enabled,
                Is.False);
            Assert.That(new SerializedObject(player).FindProperty(
                "inputAdapter").objectReferenceValue,
                Is.SameAs(inputAdapter));
            Assert.That(new SerializedObject(opponent).FindProperty(
                "inputAdapter").objectReferenceValue, Is.Null);
            UABattlePresenter presenter = roots.SelectMany(root =>
                root.GetComponentsInChildren<UABattlePresenter>(true)).Single();
            SerializedObject presenterState = new SerializedObject(presenter);
            Assert.That(presenterState.FindProperty("localZonePanelProvider")
                .objectReferenceValue, Is.EqualTo(player));
            Assert.That(presenterState.FindProperty("opponentZonePanelProvider")
                .objectReferenceValue, Is.EqualTo(opponent));
            Assert.That(presenterState.FindProperty("playerDeck")
                .objectReferenceValue,
                Is.EqualTo(GetZoneTileRect(player, "deckCountText")));
            Assert.That(presenterState.FindProperty("playerOutside")
                .objectReferenceValue,
                Is.EqualTo(GetZoneTileRect(player, "graveyardButton")));
            Assert.That(presenterState.FindProperty("playerRemoved")
                .objectReferenceValue,
                Is.EqualTo(GetZoneTileRect(player, "removeAreaButton")));
            Assert.That(presenterState.FindProperty("opponentDeck")
                .objectReferenceValue,
                Is.EqualTo(GetZoneTileRect(opponent, "deckCountText")));
            Assert.That(presenterState.FindProperty("opponentOutside")
                .objectReferenceValue,
                Is.EqualTo(GetZoneTileRect(opponent, "graveyardButton")));
            Assert.That(presenterState.FindProperty("opponentRemoved")
                .objectReferenceValue,
                Is.EqualTo(GetZoneTileRect(opponent, "removeAreaButton")));
            UAAuthoritativeSelectionViewAdapter adapter = roots.SelectMany(
                root => root.GetComponentsInChildren<
                    UAAuthoritativeSelectionViewAdapter>(true)).Single();
            Assert.That(new SerializedObject(adapter).FindProperty("modalUI")
                .objectReferenceValue, Is.Not.Null);
            UAEffectSessionPresenter effectPresenter = roots.SelectMany(
                root => root.GetComponentsInChildren<
                    UAEffectSessionPresenter>(true)).Single();
            SerializedObject effectState = new SerializedObject(effectPresenter);
            Assert.That(effectState.FindProperty("cardSelectionViewProvider")
                .objectReferenceValue, Is.EqualTo(adapter));
            Assert.That(effectState.FindProperty("optionSelectionViewProvider")
                .objectReferenceValue, Is.Not.Null);
        }

        private static RectTransform GetZoneTileRect(
            UAAuthoritativeZonePanelUI panel, string fieldName)
        {
            Component control = new SerializedObject(panel).FindProperty(fieldName)
                .objectReferenceValue as Component;
            Assert.That(control, Is.Not.Null, fieldName);
            return fieldName == "deckCountText"
                ? control.transform.parent as RectTransform
                : control.transform as RectTransform;
        }

        private static void AssertSingle<T>(GameObject[] roots)
            where T : Component
        {
            Assert.That(roots.SelectMany(root =>
                root.GetComponentsInChildren<T>(true)).Count(), Is.EqualTo(1));
        }

        private static string ReadLocalMainBattleScene(string projectRoot,
            string scenePath)
        {
            var start = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = $"show \"main:{scenePath.Replace('\\', '/')}\"",
                WorkingDirectory = projectRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (Process process = Process.Start(start))
            {
                string output = process.StandardOutput.ReadToEnd();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.That(process.ExitCode, Is.Zero,
                    "Unable to read local main Battle Scene: " + error);
                return output;
            }
        }

        private static string AuthoredUiGeometry(string scene, string baseline)
        {
            const string blocks =
                @"(?ms)^--- !u!224 &(\d+)\r?\nRectTransform:\r?\n.*?(?=^--- !u!|\z)";
            var actual = Regex.Matches(scene, blocks).Cast<Match>()
                .ToDictionary(match => match.Groups[1].Value,
                    match => match.Value);
            var result = new StringBuilder();
            foreach (Match authored in Regex.Matches(baseline, blocks)
                         .Cast<Match>().Where(match =>
                             match.Value.Contains("m_AnchorMin:")))
            {
                string id = authored.Groups[1].Value;
                Assert.That(actual.TryGetValue(id, out string block), Is.True,
                    "Missing authored RectTransform " + id);
                result.Append(id);
                foreach (Match property in Regex.Matches(block,
                             @"(?m)^  m_(LocalRotation|LocalPosition|LocalScale|Father|AnchorMin|AnchorMax|AnchoredPosition|SizeDelta|Pivot):.*$"))
                    result.Append('|').Append(property.Value.TrimEnd());
                result.AppendLine();
            }
            return result.ToString();
        }

        private static string WithoutUiTextOrThemeBackground(string yaml)
        {
            yaml = yaml.Replace("\r\n", "\n").Replace('\r', '\n');
            // Audio wiring is validated separately; it does not alter authored UI.
            foreach (string block in yaml.Split(new[] { "--- !u!" },
                         StringSplitOptions.None).Where(block => block.Contains(
                         "guid: d6548669c6abb3f4283e82888ee39fe5")))
            {
                string fileId = block.Split('\n')[0].Split('&')[1];
                yaml = yaml.Replace("--- !u!" + block, string.Empty)
                    .Replace("  - component: {fileID: " + fileId + "}\n",
                        string.Empty);
            }
            string[] lines = yaml.Split('\n');
            var result = new StringBuilder(yaml.Length);
            int themeBackgroundCount = 0;
            for (int index = 0; index < lines.Length; index++)
            {
                string line = lines[index];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("inputAdapter:",
                        StringComparison.Ordinal) &&
                    IsZonePanelBlock(lines, index))
                    continue;
                const string backgroundProperty = "m_BackGroundColor:";
                if (trimmed.StartsWith(backgroundProperty,
                        StringComparison.Ordinal))
                {
                    themeBackgroundCount++;
                    result.Append(line.Substring(0, line.IndexOf(
                            backgroundProperty, StringComparison.Ordinal)))
                        .AppendLine("<theme-background>");
                    continue;
                }
                string property = trimmed.StartsWith("m_text:",
                        StringComparison.Ordinal)
                    ? "m_text:"
                    : trimmed.StartsWith("m_Text:", StringComparison.Ordinal)
                        ? "m_Text:"
                        : null;
                if (property == null)
                {
                    result.AppendLine(line);
                    continue;
                }

                int propertyOffset = line.IndexOf(property, StringComparison.Ordinal);
                string scalar = trimmed.Substring(property.Length).TrimStart();
                result.Append(line.Substring(0, propertyOffset))
                    .AppendLine("<ui-text>");
                if (!scalar.StartsWith("'", StringComparison.Ordinal) ||
                    scalar.Length > 1 && scalar.EndsWith("'", StringComparison.Ordinal))
                    continue;

                while (index + 1 < lines.Length)
                {
                    index++;
                    if (lines[index].EndsWith("'", StringComparison.Ordinal))
                        break;
                }
            }
            Assert.That(themeBackgroundCount, Is.EqualTo(1),
                "Battle YAML must contain exactly one Camera background " +
                "scalar.");
            return result.ToString();
        }

        private static bool IsZonePanelBlock(string[] lines, int index)
        {
            for (int current = index - 1; current >= 0; current--)
            {
                if (lines[current].StartsWith("--- !u!",
                        StringComparison.Ordinal))
                    return false;
                string trimmed = lines[current].TrimStart();
                if (trimmed == "panelKey: Player" ||
                    trimmed == "panelKey: Opponent")
                    return true;
            }
            return false;
        }
    }
}
