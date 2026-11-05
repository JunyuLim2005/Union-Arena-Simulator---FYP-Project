using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FYP.CardContent.Editor;
using FYP.UA.Presentation;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace FYP.UA.Editor
{
    public static class UANetworkSceneBuilder
    {
        private const string UiFontPath =
            "Assets/TextMesh Pro/Fonts/SimHei.ttf";
        private const string UiTmpFontPath =
            "Assets/TextMesh Pro/Fonts/SimHei SDF.asset";
        private static readonly Color Background = Hex("#090D16");
        private static readonly Color Panel = Hex("#101827");
        private static readonly Color Control = Hex("#172033");
        private static readonly Color Accent = Hex("#C93636");
        private static readonly Color PrimaryText = Hex("#F8FAFC");
        private static readonly Color SecondaryText = Hex("#94A3B8");

        [MenuItem("FYP/UA/Build Online Lobby Scene")]
        public static void BuildOnlineLobby()
        {
            string path = CardContentBuildSceneOrder.OnlineLobbyScenePath;
            Font font = AssetDatabase.LoadAssetAtPath<Font>(UiFontPath);
            TMP_FontAsset tmpFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(UiTmpFontPath);
            TextAsset restrictions = AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/Resources/UA-Rules/card_usage_restrictions_jp.json");
            if (font == null || tmpFont == null || restrictions == null)
                throw new InvalidOperationException("Online lobby fonts and restriction snapshot are required.");
            Scene scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null
                ? EditorSceneManager.OpenScene(path, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject runtime = FindOrCreateRoot("UA Online Runtime");
            UnityTransport transport = GetOrAdd<UnityTransport>(runtime);
            NetworkManager manager = GetOrAdd<NetworkManager>(runtime);
            manager.NetworkConfig ??= new NetworkConfig();
            manager.NetworkConfig.NetworkTransport = transport;
            UAOnlineBootstrapRuntimeOwner owner = GetOrAdd<UAOnlineBootstrapRuntimeOwner>(runtime);
            UACardDatabase database = GetOrAdd<UACardDatabase>(FindOrCreateRoot("UA Card Database"));
            Canvas canvas = CreateCanvas();
            Image background = CreatePanel(canvas.transform, "Background", Background,
                Vector2.zero, new Vector2(1920f, 1080f));
            Image lobby = CreatePanel(background.transform, "Lobby panel", Panel,
                Vector2.zero, new Vector2(1480f, 960f));
            Text title = CreateText(lobby.transform, "Title", "Online lobby", font, 42,
                new Vector2(0f, 420f), new Vector2(1300f, 60f));
            title.alignment = TextAnchor.MiddleCenter;
            Image browse = CreatePanel(lobby.transform, "Browsing panel", Panel,
                new Vector2(0f, 40f), new Vector2(1400f, 680f));
            browse.gameObject.SetActive(true);
            Image waiting = CreatePanel(lobby.transform, "Waiting panel", Panel,
                new Vector2(0f, 40f), new Vector2(1400f, 680f));
            var references = new Dictionary<string, UnityEngine.Object>
            {
                ["browsingPanel"] = browse.gameObject,
                ["inRoomPanel"] = waiting.gameObject
            };
            CreateFieldLabel(browse.transform, "Player name label", "Player name", font,
                new Vector2(-460f, 270f), new Vector2(380f, 32f));
            references["playerNameInput"] = CreateInput(browse.transform, "Player name", "",
                "Player name", font, new Vector2(-460f, 220f), new Vector2(380f, 54f));
            CreateFieldLabel(browse.transform, "Deck label", "Deck", font,
                new Vector2(-460f, 140f), new Vector2(380f, 32f));
            TMP_Dropdown deck = CreateDropdown(browse.transform, tmpFont,
                new Vector2(-460f, 90f), new Vector2(380f, 54f));
            foreach (TMP_Text text in deck.GetComponentsInChildren<TMP_Text>(true))
                text.text = "Select a deck";
            deck.RefreshShownValue();
            references["deckDropdown"] = deck;
            CreateFieldLabel(browse.transform, "Room name label", "Room name", font,
                new Vector2(-460f, 10f), new Vector2(380f, 32f));
            references["roomNameInput"] = CreateInput(browse.transform, "Room name", "",
                "My room", font, new Vector2(-460f, -40f), new Vector2(380f, 54f));
            references["createButton"] = CreateButton(browse.transform, "Create room", "Create room",
                font, new Vector2(-460f, -140f), Accent, new Vector2(380f, 58f));
            CreateFieldLabel(browse.transform, "Rooms title", "Public rooms", font,
                new Vector2(100f, 270f), new Vector2(500f, 40f));
            Image refreshImage = CreatePanel(browse.transform, "Refresh", Control,
                new Vector2(540f, 270f), new Vector2(200f, 58f));
            Button refresh = GetOrAdd<Button>(refreshImage.gameObject);
            // The runtime UI updates this label through TMP_Text.
            TMP_Text refreshLabel = CreateTmpText(refresh.transform, "Label", "Refresh", tmpFont,
                20f, Vector2.zero, new Vector2(200f, 58f));
            refreshLabel.alignment = TextAlignmentOptions.Center;
            refreshLabel.raycastTarget = false;
            references["refreshButton"] = refresh;

            Image viewport = CreatePanel(browse.transform, "Room list viewport", Control,
                new Vector2(240f, -60f), new Vector2(850f, 410f));
            GetOrAdd<Mask>(viewport.gameObject).showMaskGraphic = true;
            ScrollRect scroll = GetOrAdd<ScrollRect>(viewport.gameObject);
            scroll.viewport = viewport.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            RectTransform list = FindOrCreateRect(viewport.transform, "Room list");
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1f);
            list.sizeDelta = Vector2.zero;
            list.anchoredPosition = Vector2.zero;
            VerticalLayoutGroup layout = GetOrAdd<VerticalLayoutGroup>(list.gameObject);
            layout.spacing = 8f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            GetOrAdd<ContentSizeFitter>(list.gameObject).verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = list;
            references["roomListRoot"] = list;
            references["emptyListText"] = CreateTmpText(viewport.transform, "Empty list", "No rooms available",
                tmpFont, 24f, Vector2.zero, new Vector2(600f, 50f));

            Image row = CreatePanel(lobby.transform, "Room row template", Control,
                Vector2.zero, new Vector2(850f, 64f));
            GetOrAdd<Button>(row.gameObject);
            GetOrAdd<LayoutElement>(row.gameObject).preferredHeight = 64f;
            string[] columns = { "Room Name", "Host Name", "Players", "Status", "Region" };
            string[] captions = { "Room name", "Host", "Players", "Status", "Region" };
            float[] positions = { -300f, -110f, 35f, 185f, 340f };
            float[] widths = { 220f, 150f, 80f, 190f, 110f };
            for (int index = 0; index < columns.Length; index++)
            {
                TMP_Text cell = CreateTmpText(row.transform, columns[index], captions[index],
                    tmpFont, 18f, new Vector2(positions[index], 0f), new Vector2(widths[index], 60f));
                cell.alignment = TextAlignmentOptions.Center;
                cell.richText = false;
                cell.raycastTarget = false;
                TMP_Text heading = CreateTmpText(browse.transform, columns[index] + " heading",
                    captions[index], tmpFont, 18f, new Vector2(240f + positions[index], 185f),
                    new Vector2(widths[index], 40f));
                heading.alignment = TextAlignmentOptions.Center;
                heading.color = SecondaryText;
            }
            row.gameObject.SetActive(false);
            references["rowTemplate"] = row.gameObject;

            references["roomNameText"] = CreateTmpText(waiting.transform, "Room name", "Waiting room",
                tmpFont, 36f, new Vector2(0f, 260f), new Vector2(1100f, 70f));
            CreateFieldLabel(waiting.transform, "Region label", "Region", font,
                new Vector2(0f, 180f), new Vector2(1000f, 32f));
            references["regionText"] = CreateTmpText(waiting.transform, "Region", "Automatic",
                tmpFont, 22f, new Vector2(0f, 130f), new Vector2(1000f, 50f));
            CreateFieldLabel(waiting.transform, "Players label", "Room players", font,
                new Vector2(0f, 60f), new Vector2(1000f, 32f));
            references["playerNamesText"] = CreateTmpText(waiting.transform, "Player names", "Waiting for player",
                tmpFont, 24f, new Vector2(0f, -20f), new Vector2(1000f, 110f));
            references["readyStatusText"] = CreateTmpText(waiting.transform, "Ready status", "Waiting for ready",
                tmpFont, 22f, new Vector2(0f, -140f), new Vector2(1000f, 70f));
            Button ready = CreateButton(waiting.transform, "Ready", "Ready", font,
                new Vector2(-220f, -250f), Accent, new Vector2(400f, 58f));
            ready.interactable = false;
            references["readyButton"] = ready;
            references["leaveButton"] = CreateButton(waiting.transform, "Leave room", "Leave room",
                font, new Vector2(220f, -250f), Control, new Vector2(400f, 58f));
            references["statusText"] = CreateTmpText(lobby.transform, "Status", "Connecting to online services",
                tmpFont, 20f, new Vector2(0f, -355f), new Vector2(1300f, 60f));
            references["backButton"] = CreateButton(lobby.transform, "Back", "Back", font,
                new Vector2(0f, -420f), Control, new Vector2(400f, 58f));
            Image creatingOverlay = CreatePanel(canvas.transform,
                "Creating room overlay", new Color(0.02f, 0.04f, 0.08f, 0.78f),
                Vector2.zero, Vector2.zero);
            StretchToParent(creatingOverlay.rectTransform);
            creatingOverlay.raycastTarget = true;
            Image modal = CreatePanel(creatingOverlay.transform, "Modal",
                Hex("#F8FAFC"), Vector2.zero, new Vector2(640f, 330f));
            TMP_Text progress = CreateTmpText(modal.transform, "Progress", "...",
                tmpFont, 32f, new Vector2(0f, 82f), new Vector2(180f, 48f));
            progress.alignment = TextAlignmentOptions.Center;
            progress.color = Hex("#2563EB");
            TMP_Text creatingTitle = CreateTmpText(modal.transform, "Title",
                "Creating room", tmpFont, 30f, new Vector2(0f, 25f),
                new Vector2(540f, 54f));
            creatingTitle.alignment = TextAlignmentOptions.Center;
            creatingTitle.color = Hex("#0F172A");
            TMP_Text creatingMessage = CreateTmpText(modal.transform, "Message",
                "Setting up the online session and Relay connection.\n" +
                "Please wait. Do not close the game.", tmpFont, 19f,
                new Vector2(0f, -65f), new Vector2(550f, 95f));
            creatingMessage.alignment = TextAlignmentOptions.Center;
            creatingMessage.color = Hex("#475569");
            references["creatingRoomOverlay"] = creatingOverlay.gameObject;
            references["creatingRoomTitleText"] = creatingTitle;
            references["creatingRoomMessageText"] = creatingMessage;
            references["creatingProgressText"] = progress;
            creatingOverlay.gameObject.SetActive(false);
            creatingOverlay.transform.SetAsLastSibling();
            waiting.gameObject.SetActive(false);
            UAOnlineLobbyUI ui = GetOrAdd<UAOnlineLobbyUI>(canvas.gameObject);
            foreach (var reference in references)
                SetSerializedReference(ui, reference.Key, reference.Value);
            SetSerializedReference(owner, "networkManager", manager);
            SetSerializedReference(owner, "restrictionSnapshot", restrictions);
            SetSerializedReference(owner, "cardDatabase", database);
            SetSerializedReference(owner, "lobbyUI", ui);
            GameObject eventSystem = FindOrCreateRoot("EventSystem");
            GetOrAdd<EventSystem>(eventSystem);
            GetOrAdd<StandaloneInputModule>(eventSystem);
            UAApplicationStyleBuilder.ApplyToScene(scene);
            UANetworkBuildVerifier.ValidateOnlineLobbyRoots(scene.GetRootGameObjects());
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException("Failed to save UA Online Lobby scene.");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            WriteOnlineBuildSettings();
            Debug.Log("UA Online Lobby scene and Build Settings built.");
        }

        private static void WriteOnlineBuildSettings()
        {
            // Unity retains a zero scene GUID when the path list is unchanged
            // after a newly created scene is imported. Reinsert it to persist its GUID.
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(item =>
                item.path != CardContentBuildSceneOrder.OnlineLobbyScenePath).ToArray();
            EditorBuildSettings.scenes = CardContentBuildSceneOrder.Paths
                .Select(item => new EditorBuildSettingsScene(item, true)).ToArray();
        }

        public static void BuildOnlineLobbyTwiceAndValidate()
        {
            BuildOnlineLobby();
            byte[] first = File.ReadAllBytes(CardContentBuildSceneOrder.OnlineLobbyScenePath);
            BuildOnlineLobby();
            byte[] second = File.ReadAllBytes(CardContentBuildSceneOrder.OnlineLobbyScenePath);
            if (!first.SequenceEqual(second))
                throw new InvalidOperationException("Repeated Online lobby builds must serialize byte-identical scene YAML.");
            UANetworkBuildVerifier.ValidateOnlineLobbyRoots(SceneManager.GetActiveScene().GetRootGameObjects());
            if (!EditorBuildSettings.scenes.All(item => item.enabled) ||
                !EditorBuildSettings.scenes.Select(item => item.path).SequenceEqual(CardContentBuildSceneOrder.Paths))
                throw new InvalidOperationException("Build Settings are not in the required exact order.");
            Debug.Log("UA Online Lobby repeated build and validation passed.");
        }

        [MenuItem("FYP/UA/Ensure Battle Audio")]
        public static void EnsureBattleAudio()
        {
            const string bgmPath =
                "Assets/Audio/UA/Battle/Slow Stride Loop.ogg";
            const string drawPath = "Assets/Audio/UA/SFX/draw.wav";
            const string playPath = "Assets/Audio/UA/SFX/playcard.wav";
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.BattleScenePath, OpenSceneMode.Single);
            UABattlePresenter presenter = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<
                    UABattlePresenter>(true)).Single();
            UABattleAudioController audio = presenter.GetComponent<
                UABattleAudioController>() ??
                presenter.gameObject.AddComponent<UABattleAudioController>();
            AudioClip music = AssetDatabase.LoadAssetAtPath<AudioClip>(bgmPath);
            AudioClip draw = AssetDatabase.LoadAssetAtPath<AudioClip>(drawPath);
            AudioClip play = AssetDatabase.LoadAssetAtPath<AudioClip>(playPath);
            if (music == null || draw == null || play == null)
                throw new InvalidOperationException(
                    "UA battle audio assets are missing from Assets/Audio/UA.");

            var state = new SerializedObject(audio);
            state.FindProperty("battleMusic").objectReferenceValue = music;
            state.FindProperty("drawCardSound").objectReferenceValue = draw;
            state.FindProperty("playCardSound").objectReferenceValue = play;
            state.FindProperty("bgmVolume").floatValue = 0.25f;
            state.FindProperty("sfxVolume").floatValue = 0.8f;
            state.ApplyModifiedPropertiesWithoutUndo();
            if (!EditorSceneManager.SaveScene(scene,
                    CardContentBuildSceneOrder.BattleScenePath))
                throw new InvalidOperationException(
                    "Failed to save UA battle audio wiring.");
            AssetDatabase.SaveAssets();
        }

        [MenuItem("FYP/UA/Build Network Bootstrap Scene")]
        public static void Build()
        {
            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Font font = AssetDatabase.LoadAssetAtPath<Font>(UiFontPath);
            if (font == null)
                throw new InvalidOperationException(
                    "NotoSansJP UI font was not found.");
            TMP_FontAsset tmpFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                UiTmpFontPath);
            if (tmpFont == null)
                throw new InvalidOperationException(
                    "NotoSansJP TMP font was not found.");

            GameObject networkObject = new GameObject("UA Network Runtime");
            UnityTransport transport =
                networkObject.AddComponent<UnityTransport>();
            NetworkManager manager =
                networkObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport
            };
            UANetworkBootstrapRuntimeOwner owner = networkObject
                .AddComponent<UANetworkBootstrapRuntimeOwner>();

            GameObject databaseObject = new GameObject("UA Card Database");
            UACardDatabase database =
                databaseObject.AddComponent<UACardDatabase>();

            Canvas canvas = CreateCanvas();
            Image background = CreatePanel(canvas.transform, "Background",
                Background, Vector2.zero, new Vector2(1920f, 1080f));
            Image lobby = CreatePanel(background.transform, "Lobby panel",
                Panel, Vector2.zero, new Vector2(920f, 820f));
            Text title = CreateText(lobby.transform, "Title",
                "Network lobby", font, 42, new Vector2(0f, 340f),
                new Vector2(760f, 58f));
            title.alignment = TextAnchor.MiddleCenter;
            title.color = PrimaryText;
            Text subtitle = CreateText(lobby.transform, "Subtitle",
                "Choose deck · connect · ready", font, 21,
                new Vector2(0f, 290f), new Vector2(760f, 40f));
            subtitle.alignment = TextAnchor.MiddleCenter;
            subtitle.color = SecondaryText;

            CreateFieldLabel(lobby.transform, "Deck label", "Deck", font,
                new Vector2(0f, 225f), new Vector2(720f, 32f));
            TMP_Dropdown deckDropdown = CreateDropdown(lobby.transform,
                tmpFont, new Vector2(0f, 175f), new Vector2(720f, 54f));

            CreateFieldLabel(lobby.transform, "IP label", "IP address", font,
                new Vector2(-195f, 100f), new Vector2(330f, 32f));
            CreateFieldLabel(lobby.transform, "Port label", "Port", font,
                new Vector2(250f, 100f), new Vector2(180f, 32f));
            InputField address = CreateInput(lobby.transform, "IP address",
                "127.0.0.1", "IP address", font,
                new Vector2(-195f, 52f), new Vector2(330f, 54f));
            InputField port = CreateInput(lobby.transform, "Port", "7777",
                "Port", font, new Vector2(250f, 52f),
                new Vector2(180f, 54f));
            port.contentType = InputField.ContentType.IntegerNumber;
            Button host = CreateButton(lobby.transform, "Host", "Host",
                font, new Vector2(-185f, -40f), Accent,
                new Vector2(350f, 58f));
            Button join = CreateButton(lobby.transform, "Join", "Join",
                font, new Vector2(185f, -40f), Accent,
                new Vector2(350f, 58f));
            CreateFieldLabel(lobby.transform, "Room status label",
                "Room status", font, new Vector2(0f, -125f),
                new Vector2(720f, 32f));
            TMP_Text status = CreateTmpText(lobby.transform, "Status",
                "Not connected", tmpFont, 20f, new Vector2(0f, -190f),
                new Vector2(720f, 80f));
            status.color = SecondaryText;
            status.alignment = TextAlignmentOptions.TopLeft;
            Button ready = CreateButton(lobby.transform, "Ready", "Ready",
                font, new Vector2(-185f, -300f), Accent,
                new Vector2(350f, 58f));
            ready.interactable = false;
            Button back = CreateButton(lobby.transform, "Back", "Back",
                font, new Vector2(185f, -300f), Control,
                new Vector2(350f, 58f));

            UANetworkBootstrapUI ui = canvas.gameObject
                .AddComponent<UANetworkBootstrapUI>();
            BindUi(ui, host, join, ready, back, deckDropdown, address, port,
                status);
            TextAsset restrictions = AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/Resources/UA-Rules/card_usage_restrictions_jp.json");
            TextAsset legacyDeck = AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/Decks/UA/Eva Red.json");
            if (restrictions == null || legacyDeck == null)
                throw new InvalidOperationException(
                    "Production deck or restriction snapshot was not found.");
            BindOwner(owner, manager, transport, ui, legacyDeck, restrictions,
                database);

            new GameObject("EventSystem", typeof(EventSystem),
                typeof(StandaloneInputModule));

            UAApplicationStyleBuilder.ApplyToScene(scene);
            if (!EditorSceneManager.SaveScene(scene,
                    CardContentBuildSceneOrder.NetworkBootstrapScenePath))
                throw new InvalidOperationException(
                    "Failed to save UA Network Bootstrap scene.");
            EditorBuildSettings.scenes = CardContentBuildSceneOrder.Paths
                .Select(path =>
                new EditorBuildSettingsScene(path, true)).ToArray();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("UA Network Bootstrap scene and Build Settings built.");
        }

        public static void BuildTwiceAndValidate()
        {
            Build();
            Build();
            Scene scene = SceneManager.GetActiveScene();
            GameObject[] roots = scene.GetRootGameObjects();
            RequireSingle<NetworkManager>(roots, "NetworkManager");
            RequireSingle<UnityTransport>(roots, "UnityTransport");
            RequireSingle<UANetworkBootstrapRuntimeOwner>(roots,
                "bootstrap runtime owner");
            RequireSingle<Canvas>(roots, "Canvas");
            RequireSingle<EventSystem>(roots, "EventSystem");
            RequireSingle<UANetworkBootstrapUI>(roots,
                "bootstrap UI");
            string[] actualPaths = EditorBuildSettings.scenes
                .Select(item => item.path).ToArray();
            if (!actualPaths.SequenceEqual(CardContentBuildSceneOrder.Paths))
                throw new InvalidOperationException(
                    "Build Settings are not in the required exact order.");
        }

        public static void EnsureBattlePanelsTwiceAndValidate()
        {
            EnsureBattlePassBlockButton();
            EnsureBattlePassBlockButton();
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.BattleScenePath, OpenSceneMode.Single);
            GameObject[] roots = scene.GetRootGameObjects();
            if (roots.SelectMany(root => root.GetComponentsInChildren<
                    UACardSelectionModalUI>(true)).Count(modal =>
                    modal.name == "SelectionModalUI") != 1 ||
                roots.SelectMany(root => root.GetComponentsInChildren<
                    UAOptionSelectionModalUI>(true)).Count() != 1 ||
                roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                    .Count(item => item.name == "Effect Session Root") != 1 ||
                roots.SelectMany(root => root.GetComponentsInChildren<
                    UACollapsiblePanel>(true)).Count() != 4 ||
                roots.SelectMany(root => root.GetComponentsInChildren<
                    UAMatchResultDialog>(true)).Count() != 1 ||
                roots.SelectMany(root => root.GetComponentsInChildren<
                    UAReadOnlyCardInspector>(true)).Count() != 1)
            {
                throw new InvalidOperationException(
                    "Battle collapsible panels are not idempotent.");
            }
            UANetworkBuildVerifier.ValidateCollapsibleBattlePanels(roots);
        }

        [MenuItem("FYP/UA/Create SimHei Font Asset")]
        public static void CreateSimHeiFontAsset()
        {
            Font font = AssetDatabase.LoadAssetAtPath<Font>(UiFontPath);
            if (font == null)
                throw new InvalidOperationException(
                    "SimHei font was not found.");
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(UiTmpFontPath) !=
                null)
                AssetDatabase.DeleteAsset(UiTmpFontPath);
            TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(font);
            asset.name = "SimHei SDF";
            AssetDatabase.CreateAsset(asset, UiTmpFontPath);
            if (asset.material != null)
                AssetDatabase.AddObjectToAsset(asset.material, asset);
            if (asset.atlasTextures != null)
                foreach (Texture2D texture in asset.atlasTextures)
                    if (texture != null)
                        AssetDatabase.AddObjectToAsset(texture, asset);
            AssetDatabase.SaveAssets();
            Debug.Log("SimHei SDF font asset created.");
        }

        [MenuItem("FYP/UA/Ensure Bootstrap Legacy Fonts")]
        public static void EnsureBootstrapLegacyFonts()
        {
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.NetworkBootstrapScenePath,
                OpenSceneMode.Single);
            Font font = AssetDatabase.LoadAssetAtPath<Font>(UiFontPath);
            if (font == null)
                throw new InvalidOperationException(
                    "SimHei font is missing.");
            Text[] texts = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Text>(true))
                .ToArray();
            int changed = 0;
            foreach (Text text in texts)
            {
                if (text.font == font)
                    continue;
                text.font = font;
                changed++;
            }
            if (changed == 0)
                throw new InvalidOperationException(
                    "No legacy text found to convert.");
            if (!EditorSceneManager.SaveScene(scene,
                    CardContentBuildSceneOrder.NetworkBootstrapScenePath))
                throw new InvalidOperationException(
                    "Failed to save Bootstrap legacy fonts.");
            AssetDatabase.SaveAssets();
            Debug.Log($"UA Bootstrap legacy fonts wired ({changed}).");
        }

        [MenuItem("FYP/UA/Ensure Bootstrap Status Font")]
        public static void EnsureBootstrapStatusFont()
        {
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.NetworkBootstrapScenePath,
                OpenSceneMode.Single);
            UANetworkBootstrapUI ui = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<
                    UANetworkBootstrapUI>(true)).Single();
            SerializedObject serialized = new SerializedObject(ui);
            SerializedProperty statusProperty = serialized.FindProperty(
                "statusText");
            TMP_FontAsset tmpFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                UiTmpFontPath);
            if (tmpFont == null)
                throw new InvalidOperationException(
                    "NotoSansJP TMP font is missing.");
            TMP_Text status = statusProperty.objectReferenceValue as TMP_Text;
            if (status == null)
            {
                Text legacyStatus = statusProperty.objectReferenceValue as Text;
                if (legacyStatus == null)
                    throw new InvalidOperationException(
                        "Bootstrap status text is missing.");
                GameObject statusObject = legacyStatus.gameObject;
                string text = legacyStatus.text;
                Color color = legacyStatus.color;
                float fontSize = legacyStatus.fontSize;
                UnityEngine.Object.DestroyImmediate(legacyStatus);
                status = statusObject.AddComponent<TextMeshProUGUI>();
                status.text = text;
                status.color = color;
                status.fontSize = fontSize;
                status.alignment = TextAlignmentOptions.Top;
                statusProperty.objectReferenceValue = status;
            }
            status.font = tmpFont;
            status.raycastTarget = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (!EditorSceneManager.SaveScene(scene,
                    CardContentBuildSceneOrder.NetworkBootstrapScenePath))
                throw new InvalidOperationException(
                    "Failed to save Bootstrap status font.");
            AssetDatabase.SaveAssets();
            Debug.Log("UA Bootstrap status font wired.");
        }

        [MenuItem("FYP/UA/Ensure Battle Pass Block Button")]
        public static void EnsureBattlePassBlockButton()
        {
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.BattleScenePath,
                OpenSceneMode.Single);
            GameObject[] roots = scene.GetRootGameObjects();
            UABattlePresenter presenter = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UABattlePresenter>(true))
                .Single();
            Button button = roots.SelectMany(root =>
                    root.GetComponentsInChildren<Button>(true))
                .SingleOrDefault(control => control.name == "Pass Block Button");
            Button drawButton = roots.SelectMany(root =>
                    root.GetComponentsInChildren<Button>(true))
                .SingleOrDefault(control => control.name == "AP Draw Button");
            if (button == null || drawButton == null)
                throw new InvalidOperationException(
                    "Authored Battle buttons or Button components are missing.");
            Text buttonLabel = button.GetComponentInChildren<Text>(true);
            Text drawLabel = drawButton.GetComponentInChildren<Text>(true);
            if (buttonLabel == null || drawLabel == null)
                throw new InvalidOperationException(
                    "Authored Battle button labels are missing.");
            buttonLabel.text = "Skip block";
            drawLabel.text = "AP draw";
            Transform nextPhase = roots.SelectMany(root =>
                    root.GetComponentsInChildren<Transform>(true))
                .Single(transform => transform.name == "Switch Phase Button");
            TMP_Text nextPhaseLabel =
                nextPhase.GetComponentInChildren<TMP_Text>(true);
            if (nextPhaseLabel == null)
                throw new InvalidOperationException(
                    "Authored next-phase label is missing.");
            nextPhaseLabel.text = "Next phase";
            SerializedObject serialized = new SerializedObject(presenter);
            serialized.FindProperty("passBlockButton").objectReferenceValue =
                button;
            serialized.FindProperty("apDrawCardButton").objectReferenceValue =
                drawButton;
            UABattleInfoUI info = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UABattleInfoUI>(true))
                .Single();
            serialized.FindProperty("localEnergyText").objectReferenceValue =
                info.energyText;
            info.energyText.text = "Energy: ";
            TMP_Text opponentAp = serialized.FindProperty(
                "opponentActionPointsText").objectReferenceValue as TMP_Text;
            if (opponentAp == null)
                throw new InvalidOperationException(
                    "Opponent AP text is missing.");
            opponentAp.text = "Opponent AP 0/0";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            UACardSelectionModalUI selectionModal = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UACardSelectionModalUI>(true))
                .Single(modal => modal.name == "SelectionModalUI");
            UAOptionSelectionModalUI optionModal = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UAOptionSelectionModalUI>(true))
                .Single();
            EnsureAuthoritativeSelectionAdapter(presenter, selectionModal,
                optionModal);
            BindExistingZonePanelInputs(roots);
            EnsureCollapsibleBattlePanels(roots, presenter, selectionModal,
                optionModal);
            EnsureMatchResultDialog(roots, presenter);
            UAApplicationStyleBuilder.ApplyToScene(scene);
            if (!EditorSceneManager.SaveScene(scene,
                    CardContentBuildSceneOrder.BattleScenePath))
                throw new InvalidOperationException(
                    "Failed to save Battle pass-block wiring.");
            AssetDatabase.SaveAssets();
            Debug.Log("UA Battle pass-block button wired.");
        }

        private static void EnsureCollapsibleBattlePanels(GameObject[] roots,
            UABattlePresenter presenter, UACardSelectionModalUI selectionModal,
            UAOptionSelectionModalUI optionModal)
        {
            Transform parent = selectionModal.transform.parent;
            RectTransform inspectorRoot = FindOrCreateRect(parent,
                "Read Only Card Inspector");
            StretchToParent(inspectorRoot);
            UACardSelectionModalUI viewer = inspectorRoot
                .GetComponentInChildren<UACardSelectionModalUI>(true);
            if (viewer == null)
            {
                GameObject copy = UnityEngine.Object.Instantiate(
                    selectionModal.gameObject, inspectorRoot, false);
                copy.name = "Inspector Selection Modal";
                viewer = copy.GetComponent<UACardSelectionModalUI>();
                Transform candidates = copy.transform.Find("AuthoritativeCandidates");
                if (candidates != null)
                    UnityEngine.Object.DestroyImmediate(candidates.gameObject);
                Transform grid = new SerializedObject(viewer)
                    .FindProperty("cardGridContent").objectReferenceValue as Transform;
                if (grid != null)
                    foreach (Transform child in grid.Cast<Transform>().ToArray())
                        UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
            foreach (Transform control in inspectorRoot
                         .GetComponentsInChildren<Transform>(true)
                         .Where(item => item.name == "Collapse Button" ||
                             item.name == "Collapsed Status Bar").ToArray())
                UnityEngine.Object.DestroyImmediate(control.gameObject);
            foreach (UACollapsiblePanel extra in inspectorRoot
                         .GetComponentsInChildren<UACollapsiblePanel>(true))
                UnityEngine.Object.DestroyImmediate(extra);
            foreach (UAAuthoritativeSelectionViewAdapter extra in inspectorRoot
                         .GetComponentsInChildren<UAAuthoritativeSelectionViewAdapter>(true))
                UnityEngine.Object.DestroyImmediate(extra);
            foreach (UAInputCommandAdapter extra in inspectorRoot
                         .GetComponentsInChildren<UAInputCommandAdapter>(true))
                UnityEngine.Object.DestroyImmediate(extra);
            UAReadOnlyCardInspector inspector =
                GetOrAdd<UAReadOnlyCardInspector>(inspectorRoot.gameObject);
            SetSerializedReference(inspector, "viewerModal", viewer);
            SetSerializedReference(inspector, "detailPresenterProvider",
                new SerializedObject(presenter).FindProperty(
                    "cardDetailPresenterProvider").objectReferenceValue);
            SetSerializedReference(presenter, "readOnlyInspectorProvider",
                inspector);
            foreach (UAAuthoritativeZonePanelUI zone in roots.SelectMany(root =>
                         root.GetComponentsInChildren<UAAuthoritativeZonePanelUI>(true)))
            {
                SetSerializedReference(zone, "readOnlyInspectorProvider",
                    inspector);
                SetSerializedReference(zone, "battlePresenter", presenter);
            }

            UACollapsiblePanel selectionPanel = AttachAuthoredPanel(selectionModal);
            UACollapsiblePanel optionPanel = AttachAuthoredPanel(optionModal);
            SetSerializedReference(selectionModal, "collapsiblePanel", selectionPanel);
            SetSerializedReference(optionModal, "collapsiblePanel", optionPanel);

            UAEffectSessionPresenter effect = presenter.GetComponent<
                UAEffectSessionPresenter>();
            RectTransform session = FindOrCreateRect(parent, "Effect Session Root");
            StretchToParent(session);
            session.gameObject.layer = 5;
            RectTransform shade = FindOrCreateRect(session, "BackgroundBlocker");
            StretchToParent(shade);
            Image backdrop = GetOrAdd<Image>(shade.gameObject);
            backdrop.color = new Color(0f, 0f, 0f, 0.7f);
            GetOrAdd<CanvasGroup>(shade.gameObject);
            RectTransform frame = FindOrCreateRect(session, "MainFrame");
            frame.anchorMin = frame.anchorMax = frame.pivot =
                new Vector2(0.5f, 0.5f);
            frame.sizeDelta = new Vector2(800f, 560f);
            frame.anchoredPosition = Vector2.zero;
            GetOrAdd<Image>(frame.gameObject).color = Panel;
            GetOrAdd<CanvasGroup>(frame.gameObject);
            TMP_FontAsset font = new SerializedObject(selectionModal)
                .FindProperty("titleText").objectReferenceValue is TMP_Text title
                ? title.font : null;
            if (font == null)
                throw new InvalidOperationException("Battle modal font is missing.");
            TMP_Text summary = FindOrCreateTmpText(frame, "Summary", font);
            summary.text = "Choose an effect";
            summary.fontSize = 28f;
            summary.alignment = TextAlignmentOptions.Center;
            summary.rectTransform.anchorMin = new Vector2(0f, 1f);
            summary.rectTransform.anchorMax = Vector2.one;
            summary.rectTransform.pivot = new Vector2(0.5f, 1f);
            summary.rectTransform.sizeDelta = new Vector2(-40f, 56f);
            summary.rectTransform.anchoredPosition = new Vector2(0f, -24f);
            RectTransform candidatesRoot = FindOrCreateRect(frame, "Candidates");
            candidatesRoot.anchorMin = new Vector2(0f, 0f);
            candidatesRoot.anchorMax = new Vector2(1f, 1f);
            candidatesRoot.offsetMin = new Vector2(48f, 92f);
            candidatesRoot.offsetMax = new Vector2(-48f, -96f);
            Font legacyFont = AssetDatabase.LoadAssetAtPath<Font>(UiFontPath);
            if (legacyFont == null)
                throw new InvalidOperationException("Battle legacy UI font is missing.");
            Button submit = EnsureSessionButton(frame, "Submit", "Confirm",
                legacyFont, new Vector2(-110f, -230f));
            Button cancel = EnsureSessionButton(frame, "Cancel", "Cancel",
                legacyFont, new Vector2(110f, -230f));
            UACollapsiblePanel effectPanel = UACollapsiblePanel.Attach(
                session.gameObject, frame.gameObject, backdrop);
            SetSerializedReference(effect, "sessionRoot", session.gameObject);
            SetSerializedReference(effect, "inlineCollapsiblePanel", effectPanel);
            SetSerializedReference(effect, "sessionSummaryText", summary);
            SetSerializedReference(effect, "candidateRoot", candidatesRoot);
            SetSerializedReference(effect, "submitButton", submit);
            SetSerializedReference(effect, "cancelButton", cancel);
            session.gameObject.SetActive(false);
        }

        private static void EnsureMatchResultDialog(GameObject[] roots,
            UABattlePresenter presenter)
        {
            Canvas canvas = roots.SelectMany(root =>
                    root.GetComponentsInChildren<Canvas>(true))
                .Single();
            Transform parent = canvas.transform;
            Transform[] existing = parent.Cast<Transform>()
                .Where(item => item.name == "Match Result Modal").ToArray();
            RectTransform root = existing.FirstOrDefault() as RectTransform;
            if (root == null)
            {
                foreach (Transform stale in existing)
                    UnityEngine.Object.DestroyImmediate(stale.gameObject);
                root = FindOrCreateRect(parent, "Match Result Modal");
            }
            else
            {
                foreach (Transform duplicate in existing.Skip(1))
                    UnityEngine.Object.DestroyImmediate(duplicate.gameObject);
            }

            root.gameObject.layer = 5;
            StretchToParent(root);
            RectTransform shade = FindOrCreateRect(root,
                "BackgroundBlocker");
            StretchToParent(shade);
            Image backdrop = GetOrAdd<Image>(shade.gameObject);
            backdrop.color = new Color(0f, 0f, 0f, 0.62f);
            backdrop.raycastTarget = true;
            GetOrAdd<CanvasGroup>(shade.gameObject);
            shade.SetAsFirstSibling();

            RectTransform frame = FindOrCreateRect(root, "MainFrame");
            frame.anchorMin = frame.anchorMax = frame.pivot =
                new Vector2(0.5f, 0.5f);
            frame.anchoredPosition = Vector2.zero;
            frame.sizeDelta = new Vector2(620f, 390f);
            GetOrAdd<Image>(frame.gameObject).color = Hex("#F8FAFC");
            GetOrAdd<CanvasGroup>(frame.gameObject);

            TMP_FontAsset font = new SerializedObject(presenter)
                .FindProperty("matchStatusText").objectReferenceValue is
                TMP_Text status ? status.font : null;
            if (font == null)
                throw new InvalidOperationException(
                    "Battle match result font is missing.");

            RectTransform accentRect = FindOrCreateRect(frame, "Accent");
            accentRect.anchorMin = new Vector2(0f, 1f);
            accentRect.anchorMax = new Vector2(1f, 1f);
            accentRect.pivot = new Vector2(0.5f, 1f);
            accentRect.anchoredPosition = Vector2.zero;
            accentRect.sizeDelta = new Vector2(0f, 8f);
            Image accent = GetOrAdd<Image>(accentRect.gameObject);
            accent.color = Hex("#198754");
            accent.raycastTarget = false;

            TMP_Text title = FindOrCreateTmpText(frame, "Title", font);
            ConfigureMatchResultText(title, "VICTORY", 52f,
                Hex("#111827"), new Vector2(0f, 106f),
                new Vector2(560f, 72f));
            TMP_Text description = FindOrCreateTmpText(frame,
                "Description", font);
            ConfigureMatchResultText(description, "You won the match.", 28f,
                Hex("#475569"), new Vector2(0f, 42f),
                new Vector2(560f, 48f));
            TMP_Text feedback = FindOrCreateTmpText(frame, "Feedback", font);
            ConfigureMatchResultText(feedback, string.Empty, 20f,
                Hex("#B42318"), new Vector2(0f, -10f),
                new Vector2(560f, 40f));

            Button returnButton = EnsureMatchResultButton(frame,
                "Return to Lobby", "Return to Lobby", font,
                new Vector2(-140f, -112f), Hex("#0D6EFD"), Color.white,
                false);
            Button viewButton = EnsureMatchResultButton(frame,
                "Collapse Button", "View Battlefield", font,
                new Vector2(140f, -112f), Hex("#F8FAFC"),
                Hex("#0D6EFD"), true);

            foreach (UAMatchResultDialog extra in root.GetComponents<
                         UAMatchResultDialog>().Skip(1).ToArray())
                UnityEngine.Object.DestroyImmediate(extra);
            UAMatchResultDialog dialog = GetOrAdd<UAMatchResultDialog>(
                root.gameObject);
            UACollapsiblePanel collapsible = UACollapsiblePanel.Attach(
                root.gameObject, frame.gameObject, backdrop);
            SetSerializedReference(dialog, "fullContent", frame.gameObject);
            SetSerializedReference(dialog, "backdrop", backdrop);
            SetSerializedReference(dialog, "accent", accent);
            SetSerializedReference(dialog, "titleText", title);
            SetSerializedReference(dialog, "descriptionText", description);
            SetSerializedReference(dialog, "feedbackText", feedback);
            SetSerializedReference(dialog, "returnToLobbyButton",
                returnButton);
            SetSerializedReference(dialog, "viewBattlefieldButton",
                viewButton);
            SetSerializedReference(dialog, "collapsiblePanel", collapsible);
            SetSerializedReference(presenter, "matchResultDialog", dialog);
            root.SetAsLastSibling();
            root.gameObject.SetActive(false);
        }

        private static void ConfigureMatchResultText(TMP_Text text,
            string value, float size, Color color, Vector2 position,
            Vector2 dimensions)
        {
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.anchorMin = text.rectTransform.anchorMax =
                text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            text.rectTransform.anchoredPosition = position;
            text.rectTransform.sizeDelta = dimensions;
        }

        private static Button EnsureMatchResultButton(Transform parent,
            string name, string caption, TMP_FontAsset font,
            Vector2 position, Color background, Color foreground,
            bool outlined)
        {
            RectTransform rect = FindOrCreateRect(parent, name);
            rect.anchorMin = rect.anchorMax = rect.pivot =
                new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(250f, 58f);
            Image image = GetOrAdd<Image>(rect.gameObject);
            image.color = background;
            Button button = GetOrAdd<Button>(rect.gameObject);
            TMP_Text label = FindOrCreateTmpText(rect, "Label", font);
            label.text = caption;
            label.fontSize = 22f;
            label.color = foreground;
            label.alignment = TextAlignmentOptions.Center;
            StretchToParent(label.rectTransform);
            Outline outline = rect.GetComponent<Outline>();
            if (outlined)
            {
                outline ??= rect.gameObject.AddComponent<Outline>();
                outline.effectColor = Hex("#0D6EFD");
                outline.effectDistance = new Vector2(2f, -2f);
                outline.useGraphicAlpha = true;
            }
            else if (outline != null)
            {
                UnityEngine.Object.DestroyImmediate(outline);
            }
            return button;
        }

        private static UACollapsiblePanel AttachAuthoredPanel(Component modal)
        {
            Transform frame = modal.transform.Find("MainFrame");
            Image backdrop = modal.transform.Find("BackgroundBlocker")
                ?.GetComponent<Image>();
            if (frame == null || backdrop == null)
                throw new InvalidOperationException(
                    modal.name + " content or backdrop is missing.");
            GetOrAdd<CanvasGroup>(frame.gameObject);
            GetOrAdd<CanvasGroup>(backdrop.gameObject);
            return UACollapsiblePanel.Attach(modal.gameObject,
                frame.gameObject, backdrop);
        }

        private static Button EnsureSessionButton(Transform parent, string name,
            string caption, Font font, Vector2 position)
        {
            Transform existing = parent.Find(name);
            return existing != null
                ? existing.GetComponent<Button>()
                : CreateButton(parent, name, caption, font, position,
                    Accent, new Vector2(180f, 48f));
        }

        private static void BindExistingZonePanelInputs(GameObject[] roots)
        {
            UAInputCommandAdapter inputAdapter = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UAInputCommandAdapter>(true))
                .Single();
            foreach (UAAuthoritativeZonePanelUI panel in roots.SelectMany(root =>
                         root.GetComponentsInChildren<
                             UAAuthoritativeZonePanelUI>(true)))
            {
                var state = new SerializedObject(panel);
                state.FindProperty("inputAdapter").objectReferenceValue =
                    state.FindProperty("panelKey").stringValue == "Player"
                        ? inputAdapter
                        : null;
                state.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void EnsureAuthoritativeSelectionAdapter(
            UABattlePresenter presenter, UACardSelectionModalUI selectionModal,
            UAOptionSelectionModalUI optionModal)
        {
            GameObject runtime = presenter.gameObject;
            UACardDefinitionArtResolverAdapter detailAdapter =
                runtime.GetComponent<UACardDefinitionArtResolverAdapter>() ??
                runtime.AddComponent<UACardDefinitionArtResolverAdapter>();
            SetSerializedReference(presenter, "definitionArtResolverProvider",
                detailAdapter);
            SetSerializedReference(presenter, "cardDetailPresenterProvider",
                detailAdapter);

            UAAuthoritativeSelectionViewAdapter selectionAdapter =
                GetOrAdd<UAAuthoritativeSelectionViewAdapter>(runtime);
            SetSerializedReference(selectionAdapter, "modalUI", selectionModal);
            UAEffectSessionPresenter effectPresenter =
                runtime.GetComponent<UAEffectSessionPresenter>();
            if (effectPresenter == null)
                throw new InvalidOperationException(
                    "Battle runtime is missing UAEffectSessionPresenter.");
            SetSerializedReference(effectPresenter,
                "cardSelectionViewProvider", selectionAdapter);
            SetSerializedReference(effectPresenter,
                "optionSelectionViewProvider", optionModal);
        }

        private static void EnsureAuthoritativeZonePanels(
            UABattlePresenter presenter, UACardSelectionModalUI selectionModal,
            TMP_FontAsset font, RectTransform battleField, GameObject[] roots)
        {
            UAInputCommandAdapter inputAdapter = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UAInputCommandAdapter>(true))
                .Single();
            UABattleZonePanelUI legacy = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UABattleZonePanelUI>(true))
                .Single();
            var legacyState = new SerializedObject(legacy);
            TMP_Text localDeck = legacyState.FindProperty("deckCountText")
                .objectReferenceValue as TMP_Text;
            TMP_Text localGraveyard = legacyState.FindProperty(
                "graveyardCountText").objectReferenceValue as TMP_Text;
            TMP_Text localRemoved = legacyState.FindProperty(
                "removeAreaCountText").objectReferenceValue as TMP_Text;
            Button localGraveyardButton = legacyState.FindProperty(
                "graveyardButton").objectReferenceValue as Button;
            Button localRemovedButton = legacyState.FindProperty(
                "removeAreaButton").objectReferenceValue as Button;
            UAAuthoritativeZonePanelUI existingPlayerPanel = legacy.GetComponent<
                UAAuthoritativeZonePanelUI>();
            if (existingPlayerPanel != null)
            {
                var playerState = new SerializedObject(existingPlayerPanel);
                localDeck = playerState.FindProperty("deckCountText")
                    .objectReferenceValue as TMP_Text;
                localGraveyard = playerState.FindProperty("graveyardCountText")
                    .objectReferenceValue as TMP_Text;
                localRemoved = playerState.FindProperty("removeAreaCountText")
                    .objectReferenceValue as TMP_Text;
                localGraveyardButton = playerState.FindProperty(
                    "graveyardButton").objectReferenceValue as Button;
                localRemovedButton = playerState.FindProperty("removeAreaButton")
                    .objectReferenceValue as Button;
            }
            if (localDeck == null || localGraveyard == null ||
                localRemoved == null || localGraveyardButton == null ||
                localRemovedButton == null)
            {
                throw new InvalidOperationException(
                    "Legacy player zone controls are incomplete.");
            }

            RectTransform playerRoot = legacy.transform as RectTransform;
            playerRoot.SetParent(battleField, false);
            StretchToParent(playerRoot);
            RectTransform localDeckRect =
                localDeck.rectTransform.parent as RectTransform;
            RectTransform localGraveyardRect =
                localGraveyard.rectTransform.parent as RectTransform;
            RectTransform localRemovedRect =
                localRemoved.rectTransform.parent as RectTransform;
            SetZoneAnchor(localDeckRect, new Vector2(0.75f, 0.48f));
            SetZoneAnchor(localGraveyardRect, new Vector2(0.75f, 0.30f));
            SetZoneAnchor(localRemovedRect, new Vector2(0.25f, 0.30f));
            TMP_Text playerDeck = EnsureZoneTile(localDeckRect, "Deck", font,
                false, out _);
            TMP_Text playerGraveyard = EnsureZoneTile(localGraveyardRect,
                "Graveyard", font, true, out Button playerGraveyardButton);
            TMP_Text playerRemoved = EnsureZoneTile(localRemovedRect, "Remove",
                font, true, out Button playerRemovedButton);
            UAAuthoritativeZonePanelUI playerPanel =
                GetOrAdd<UAAuthoritativeZonePanelUI>(legacy.gameObject);
            BindZonePanel(playerPanel, "Player", selectionModal, playerDeck,
                playerGraveyard, playerRemoved, playerGraveyardButton,
                playerRemovedButton, inputAdapter);
            legacy.enabled = false;

            RectTransform opponentRoot = FindOrCreateRect(battleField,
                "Opponent Zone Panel");
            StretchToParent(opponentRoot);
            RectTransform opponentDeckRect = MirrorZoneRect(
                localDeckRect,
                opponentRoot, "Opponent Deck Zone");
            RectTransform opponentGraveyardRect = MirrorZoneRect(
                localGraveyardRect,
                opponentRoot, "Opponent Graveyard Zone");
            RectTransform opponentRemovedRect = MirrorZoneRect(
                localRemovedRect,
                opponentRoot, "Opponent Remove Zone");
            TMP_Text opponentDeck = EnsureZoneTile(opponentDeckRect, "Deck",
                font, false, out _);
            TMP_Text opponentGraveyard = EnsureZoneTile(
                opponentGraveyardRect, "Graveyard", font, true,
                out Button opponentGraveyardButton);
            TMP_Text opponentRemoved = EnsureZoneTile(opponentRemovedRect,
                "Remove", font, true, out Button opponentRemovedButton);

            UAAuthoritativeZonePanelUI opponentPanel =
                GetOrAdd<UAAuthoritativeZonePanelUI>(opponentRoot.gameObject);
            BindZonePanel(opponentPanel, "Opponent", selectionModal,
                opponentDeck, opponentGraveyard, opponentRemoved,
                opponentGraveyardButton, opponentRemovedButton, null);
            SetSerializedReference(presenter, "localZonePanelProvider",
                playerPanel);
            SetSerializedReference(presenter, "opponentZonePanelProvider",
                opponentPanel);
            SetSerializedReference(presenter, "playerDeck", localDeckRect);
            SetSerializedReference(presenter, "playerOutside",
                localGraveyardRect);
            SetSerializedReference(presenter, "playerRemoved", localRemovedRect);
            SetSerializedReference(presenter, "opponentDeck", opponentDeckRect);
            SetSerializedReference(presenter, "opponentOutside",
                opponentGraveyardRect);
            SetSerializedReference(presenter, "opponentRemoved",
                opponentRemovedRect);
        }

        private static void BindZonePanel(UAAuthoritativeZonePanelUI panel,
            string key, UACardSelectionModalUI modal, TMP_Text deck,
            TMP_Text graveyard, TMP_Text removed, Button graveyardButton,
            Button removedButton, UAInputCommandAdapter inputAdapter)
        {
            var state = new SerializedObject(panel);
            state.FindProperty("panelKey").stringValue = key;
            state.FindProperty("modalUI").objectReferenceValue = modal;
            state.FindProperty("deckCountText").objectReferenceValue = deck;
            state.FindProperty("graveyardCountText").objectReferenceValue =
                graveyard;
            state.FindProperty("removeAreaCountText").objectReferenceValue =
                removed;
            state.FindProperty("graveyardButton").objectReferenceValue =
                graveyardButton;
            state.FindProperty("removeAreaButton").objectReferenceValue =
                removedButton;
            state.FindProperty("inputAdapter").objectReferenceValue =
                inputAdapter;
            state.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void RemoveLegacyZoneChildren(RectTransform rect)
        {
            foreach (Transform child in rect.Cast<Transform>().ToArray())
            {
                if (child.name != "Label" && child.name != "Count")
                    UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        private static TMP_Text EnsureZoneTile(RectTransform rect,
            string title, TMP_FontAsset font, bool interactive,
            out Button button)
        {
            RemoveLegacyZoneChildren(rect);
            rect.gameObject.layer = 5;
            Image image = GetOrAdd<Image>(rect.gameObject);
            image.color = new Color(0.12f, 0.17f, 0.24f, 0.9f);
            Button existingButton = rect.GetComponent<Button>();
            if (!interactive && existingButton != null)
                UnityEngine.Object.DestroyImmediate(existingButton);
            button = interactive ? GetOrAdd<Button>(rect.gameObject) : null;
            TMP_Text label = FindOrCreateTmpText(rect, "Label", font);
            label.text = title;
            label.fontSize = 18f;
            label.alignment = TextAlignmentOptions.Top;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(4f, 24f);
            label.rectTransform.offsetMax = new Vector2(-4f, -4f);
            TMP_Text count = FindOrCreateTmpText(rect, "Count", font);
            count.text = "0";
            count.fontSize = 24f;
            count.alignment = TextAlignmentOptions.Bottom;
            count.rectTransform.anchorMin = Vector2.zero;
            count.rectTransform.anchorMax = Vector2.one;
            count.rectTransform.offsetMin = new Vector2(4f, 4f);
            count.rectTransform.offsetMax = new Vector2(-4f, -24f);
            return count;
        }

        private static TMP_Text FindOrCreateTmpText(Transform parent,
            string name, TMP_FontAsset font)
        {
            Transform existing = parent.Find(name);
            TextMeshProUGUI text;
            if (existing == null)
            {
                var created = new GameObject(name, typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                created.transform.SetParent(parent, false);
                created.layer = 5;
                text = created.GetComponent<TextMeshProUGUI>();
            }
            else
            {
                text = existing.GetComponent<TextMeshProUGUI>() ??
                    existing.gameObject.AddComponent<TextMeshProUGUI>();
            }
            text.font = font;
            text.fontSharedMaterial = font.material;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            T component = target.GetComponent<T>();
            return component != null ? component : target.AddComponent<T>();
        }

        private static GameObject FindOrCreateRoot(string name, params Type[] components)
        {
            return SceneManager.GetActiveScene().GetRootGameObjects()
                .SingleOrDefault(root => root.name == name) ?? new GameObject(name, components);
        }

        private static void SetSerializedReference(UnityEngine.Object target,
            string propertyName, UnityEngine.Object value)
        {
            var state = new SerializedObject(target);
            SerializedProperty property = state.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException(
                    $"{target.GetType().Name}.{propertyName} is missing.");
            }
            property.objectReferenceValue = value;
            state.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RectTransform FindOrCreateRect(Transform parent,
            string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                return existing as RectTransform ??
                    throw new InvalidOperationException(name + " is not UI.");
            }
            var created = new GameObject(name, typeof(RectTransform));
            created.transform.SetParent(parent, false);
            created.layer = 5;
            return created.GetComponent<RectTransform>();
        }

        private static RectTransform MirrorZoneRect(RectTransform local,
            Transform opponentRoot, string name)
        {
            if (local == null)
                throw new InvalidOperationException(name + " source is missing.");
            RectTransform target = FindOrCreateRect(opponentRoot, name);
            target.anchorMin = new Vector2(local.anchorMin.x,
                1f - local.anchorMin.y);
            target.anchorMax = new Vector2(local.anchorMax.x,
                1f - local.anchorMax.y);
            target.pivot = local.pivot;
            target.sizeDelta = local.sizeDelta;
            target.anchoredPosition = new Vector2(
                local.anchoredPosition.x, -local.anchoredPosition.y);
            return target;
        }

        private static void SetZoneAnchor(RectTransform target,
            Vector2 anchor)
        {
            if (target == null)
                throw new InvalidOperationException(
                    "Player zone RectTransform is missing.");
            target.anchorMin = target.anchorMax = anchor;
            target.anchoredPosition = Vector2.zero;
            target.sizeDelta = new Vector2(100f, 140f);
            target.pivot = new Vector2(0.5f, 0.5f);
        }

        private static void StretchToParent(RectTransform target)
        {
            target.anchorMin = Vector2.zero;
            target.anchorMax = Vector2.one;
            target.offsetMin = Vector2.zero;
            target.offsetMax = Vector2.zero;
            target.pivot = new Vector2(0.5f, 0.5f);
        }

        private static void EnsureReferenceBattleUi(GameObject[] roots,
            TMP_FontAsset font)
        {
            Transform phase = roots.SelectMany(root =>
                root.GetComponentsInChildren<Transform>(true)).Single(transform =>
                transform.name == "Phase Section");
            ((RectTransform)phase).anchoredPosition =
                new Vector2(627.8f, -170f);
            Transform opponent = roots.SelectMany(root =>
                root.GetComponentsInChildren<Transform>(true)).Single(transform =>
                transform.name == "Opponent Zone Panel");
            ((RectTransform)opponent).anchoredPosition = Vector2.zero;
            foreach (TMP_Text text in roots.SelectMany(root =>
                root.GetComponentsInChildren<TMP_Text>(true)))
            {
                if (text.font == font)
                    text.fontSharedMaterial = font.material;
            }
        }

        private static Canvas CreateCanvas()
        {
            GameObject gameObject = FindOrCreateRoot("Canvas", typeof(RectTransform));
            Canvas canvas = GetOrAdd<Canvas>(gameObject);
            GetOrAdd<GraphicRaycaster>(gameObject);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = GetOrAdd<CanvasScaler>(gameObject);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode =
                CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        private static Button CreateButton(Transform parent, string name,
            string caption, Font font, Vector2 position,
            Color? background = null, Vector2? dimensions = null)
        {
            RectTransform rect = FindOrCreateRect(parent, name);
            GameObject gameObject = rect.gameObject;
            rect.sizeDelta = dimensions ?? new Vector2(170f, 52f);
            rect.anchoredPosition = position;
            Image image = GetOrAdd<Image>(gameObject);
            image.color = background ??
                new Color(0.18f, 0.28f, 0.42f, 1f);
            Button button = GetOrAdd<Button>(gameObject);
            Text label = CreateText(gameObject.transform, "Label", caption,
                font, 20, Vector2.zero, rect.sizeDelta);
            label.alignment = TextAnchor.MiddleCenter;
            label.color = PrimaryText;
            label.raycastTarget = false;
            return button;
        }

        private static InputField CreateInput(Transform parent, string name,
            string value, string placeholderValue, Font font,
            Vector2 position, Vector2? dimensions = null)
        {
            RectTransform rect = FindOrCreateRect(parent, name);
            GameObject gameObject = rect.gameObject;
            rect.sizeDelta = dimensions ?? (name == "Port"
                ? new Vector2(180f, 48f)
                : new Vector2(350f, 48f));
            rect.anchoredPosition = position;
            GetOrAdd<Image>(gameObject).color = Control;
            InputField input = GetOrAdd<InputField>(gameObject);
            Text text = CreateText(gameObject.transform, "Text", value, font,
                18, Vector2.zero, rect.sizeDelta - new Vector2(24f, 8f));
            text.color = PrimaryText;
            text.alignment = TextAnchor.MiddleLeft;
            Text placeholder = CreateText(gameObject.transform, "Placeholder",
                placeholderValue, font, 18, Vector2.zero,
                rect.sizeDelta - new Vector2(24f, 8f));
            placeholder.color = SecondaryText;
            placeholder.fontStyle = FontStyle.Italic;
            placeholder.alignment = TextAnchor.MiddleLeft;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.text = value;
            return input;
        }

        private static Image CreatePanel(Transform parent, string name,
            Color color, Vector2 position, Vector2 dimensions)
        {
            RectTransform rect = FindOrCreateRect(parent, name);
            rect.sizeDelta = dimensions;
            rect.anchoredPosition = position;
            Image image = GetOrAdd<Image>(rect.gameObject);
            image.color = color;
            return image;
        }

        private static Text CreateFieldLabel(Transform parent, string name,
            string value, Font font, Vector2 position, Vector2 dimensions)
        {
            Text label = CreateText(parent, name, value, font, 19, position,
                dimensions);
            label.alignment = TextAnchor.MiddleLeft;
            label.color = SecondaryText;
            return label;
        }

        private static TMP_Dropdown CreateDropdown(Transform parent,
            TMP_FontAsset font, Vector2 position, Vector2 dimensions)
        {
            GameObject gameObject = parent.Find("Deck dropdown")?.gameObject;
            if (gameObject == null)
            {
                gameObject = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
                gameObject.name = "Deck dropdown";
                gameObject.transform.SetParent(parent, false);
            }
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.sizeDelta = dimensions;
            rect.anchoredPosition = position;
            TMP_Dropdown dropdown = gameObject.GetComponent<TMP_Dropdown>();
            gameObject.GetComponent<Image>().color = Control;
            foreach (TMP_Text text in gameObject.GetComponentsInChildren<
                TMP_Text>(true))
            {
                text.font = font;
                text.color = PrimaryText;
                text.fontSize = 19f;
            }
            Image template = dropdown.template.GetComponent<Image>();
            if (template != null)
                template.color = Panel;
            dropdown.ClearOptions();
            return dropdown;
        }

        private static Text CreateText(Transform parent, string name,
            string value, Font font, int size, Vector2 position,
            Vector2 dimensions)
        {
            RectTransform rect = FindOrCreateRect(parent, name);
            rect.sizeDelta = dimensions;
            rect.anchoredPosition = position;
            Text text = GetOrAdd<Text>(rect.gameObject);
            text.font = font;
            text.fontSize = size;
            text.text = value;
            text.color = Color.white;
            return text;
        }

        private static TextMeshProUGUI CreateTmpText(Transform parent,
            string name, string value, TMP_FontAsset font, float size,
            Vector2 position, Vector2 dimensions)
        {
            RectTransform rect = FindOrCreateRect(parent, name);
            rect.sizeDelta = dimensions;
            rect.anchoredPosition = position;
            TextMeshProUGUI text = GetOrAdd<TextMeshProUGUI>(rect.gameObject);
            text.font = font;
            text.fontSize = size;
            text.text = value;
            text.color = Color.white;
            return text;
        }

        private static void BindUi(UANetworkBootstrapUI ui, Button host,
            Button join, Button ready, Button back, TMP_Dropdown deckDropdown,
            InputField address, InputField port, UnityEngine.Object status)
        {
            SerializedObject serialized = new SerializedObject(ui);
            serialized.FindProperty("hostButton").objectReferenceValue = host;
            serialized.FindProperty("joinButton").objectReferenceValue = join;
            serialized.FindProperty("readyButton").objectReferenceValue = ready;
            serialized.FindProperty("backButton").objectReferenceValue = back;
            serialized.FindProperty("deckDropdown").objectReferenceValue =
                deckDropdown;
            serialized.FindProperty("addressInput").objectReferenceValue =
                address;
            serialized.FindProperty("portInput").objectReferenceValue = port;
            serialized.FindProperty("statusText").objectReferenceValue = status;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindOwner(UANetworkBootstrapRuntimeOwner owner,
            NetworkManager manager, UnityTransport transport,
            UANetworkBootstrapUI ui, TextAsset legacyDeck,
            TextAsset restrictionSnapshot, UACardDatabase database)
        {
            SerializedObject serialized = new SerializedObject(owner);
            serialized.FindProperty("networkManager").objectReferenceValue =
                manager;
            serialized.FindProperty("unityTransport").objectReferenceValue =
                transport;
            serialized.FindProperty("bootstrapUI").objectReferenceValue = ui;
            serialized.FindProperty("evaRedDeckJson").objectReferenceValue =
                legacyDeck;
            serialized.FindProperty("restrictionSnapshot").objectReferenceValue =
                restrictionSnapshot;
            serialized.FindProperty("cardDatabase").objectReferenceValue =
                database;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Color Hex(string value)
        {
            if (!ColorUtility.TryParseHtmlString(value, out Color color))
                throw new ArgumentException("Invalid UI color.", nameof(value));
            return color;
        }

        private static void RequireSingle<T>(GameObject[] roots,
            string description) where T : Component
        {
            int count = roots.SelectMany(root =>
                root.GetComponentsInChildren<T>(true)).Count();
            if (count != 1)
                throw new InvalidOperationException(
                    $"Expected one {description}, found {count}.");
        }
    }
}
