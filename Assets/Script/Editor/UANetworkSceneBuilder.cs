using System;
using System.Linq;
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
        private static readonly string[] BuildScenePaths =
        {
            "Assets/Scenes/UA/UA Network Bootstrap.unity",
            "Assets/Scenes/UA/UA Battle Zone.unity",
            "Assets/Scenes/UA/UA Deck Builder Scene.unity"
        };
        private const string UiFontPath =
            "Assets/TextMesh Pro/Fonts/SimHei.ttf";
        private const string UiTmpFontPath =
            "Assets/TextMesh Pro/Fonts/SimHei SDF.asset";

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
            Text title = CreateText(canvas.transform, "Title",
                "Union Arena EVA Red LAN", font, 28,
                new Vector2(0f, 210f), new Vector2(620f, 50f));
            title.alignment = TextAnchor.MiddleCenter;
            InputField address = CreateInput(canvas.transform, "IP",
                "127.0.0.1", "IP / 主机名", font,
                new Vector2(-130f, 110f));
            InputField port = CreateInput(canvas.transform, "Port", "7777",
                "端口", font, new Vector2(150f, 110f));
            port.contentType = InputField.ContentType.IntegerNumber;
            Button host = CreateButton(canvas.transform, "Host", "建立 Host",
                font, new Vector2(-190f, 30f));
            Button join = CreateButton(canvas.transform, "Join", "加入",
                font, new Vector2(0f, 30f));
            Button ready = CreateButton(canvas.transform, "Ready", "准备",
                font, new Vector2(190f, 30f));
            ready.interactable = false;
            TMP_Text status = CreateTmpText(canvas.transform, "Status",
                "未连接", tmpFont, 20f, new Vector2(0f, -70f),
                new Vector2(700f, 120f));
            status.alignment = TextAlignmentOptions.Top;

            UANetworkBootstrapUI ui = canvas.gameObject
                .AddComponent<UANetworkBootstrapUI>();
            BindUi(ui, host, join, ready, address, port, status);
            TextAsset deck = AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/Decks/UA/Eva Red.json");
            if (deck == null)
                throw new InvalidOperationException(
                    "Production Eva Red.json was not found.");
            BindOwner(owner, manager, transport, ui, deck, database);

            new GameObject("EventSystem", typeof(EventSystem),
                typeof(StandaloneInputModule));

            if (!EditorSceneManager.SaveScene(scene, BuildScenePaths[0]))
                throw new InvalidOperationException(
                    "Failed to save UA Network Bootstrap scene.");
            EditorBuildSettings.scenes = BuildScenePaths.Select(path =>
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
            if (!actualPaths.SequenceEqual(BuildScenePaths))
                throw new InvalidOperationException(
                    "Build Settings are not in the required exact order.");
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
            Scene scene = EditorSceneManager.OpenScene(BuildScenePaths[0],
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
            if (!EditorSceneManager.SaveScene(scene, BuildScenePaths[0]))
                throw new InvalidOperationException(
                    "Failed to save Bootstrap legacy fonts.");
            AssetDatabase.SaveAssets();
            Debug.Log($"UA Bootstrap legacy fonts wired ({changed}).");
        }

        [MenuItem("FYP/UA/Ensure Bootstrap Status Font")]
        public static void EnsureBootstrapStatusFont()
        {
            Scene scene = EditorSceneManager.OpenScene(BuildScenePaths[0],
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
            if (!EditorSceneManager.SaveScene(scene, BuildScenePaths[0]))
                throw new InvalidOperationException(
                    "Failed to save Bootstrap status font.");
            AssetDatabase.SaveAssets();
            Debug.Log("UA Bootstrap status font wired.");
        }

        [MenuItem("FYP/UA/Ensure Battle Pass Block Button")]
        public static void EnsureBattlePassBlockButton()
        {
            Scene scene = EditorSceneManager.OpenScene(BuildScenePaths[1],
                OpenSceneMode.Single);
            GameObject[] roots = scene.GetRootGameObjects();
            UABattlePresenter presenter = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UABattlePresenter>(true))
                .Single();
            Canvas canvas = roots.SelectMany(root =>
                    root.GetComponentsInChildren<Canvas>(true))
                .First();
            Transform existing = roots.SelectMany(root =>
                    root.GetComponentsInChildren<Transform>(true))
                .SingleOrDefault(transform =>
                    transform.name == "Pass Block Button");
            Transform existingDraw = roots.SelectMany(root =>
                    root.GetComponentsInChildren<Transform>(true))
                .SingleOrDefault(transform =>
                    transform.name == "AP Draw Button");
            Font font = AssetDatabase.LoadAssetAtPath<Font>(UiFontPath);
            TMP_FontAsset tmpFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                UiTmpFontPath);
            if (font == null || tmpFont == null)
                throw new InvalidOperationException(
                    "NotoSansJP UI fonts were not found.");
            Button button = existing != null
                ? existing.GetComponent<Button>()
                : CreateButton(canvas.transform, "Pass Block Button",
                    "跳过阻挡", font, Vector2.zero);
            if (button == null)
                throw new InvalidOperationException(
                    "Pass Block Button is missing its Button component.");
            Button drawButton = existingDraw != null
                ? existingDraw.GetComponent<Button>()
                : CreateButton(canvas.transform, "AP Draw Button",
                    "AP 抽卡", font, Vector2.zero);
            if (drawButton == null)
                throw new InvalidOperationException(
                    "AP Draw Button is missing its Button component.");
            Transform phaseSection = roots.SelectMany(root =>
                    root.GetComponentsInChildren<Transform>(true))
                .Single(transform => transform.name == "Phase Section");
            button.transform.SetParent(phaseSection, false);
            button.transform.SetAsLastSibling();
            drawButton.transform.SetParent(phaseSection, false);
            drawButton.transform.SetAsLastSibling();
            RectTransform phaseRect = (RectTransform)phaseSection;
            phaseRect.sizeDelta = new Vector2(phaseRect.sizeDelta.x,
                Mathf.Max(phaseRect.sizeDelta.y, 203f));
            Text buttonLabel = button.GetComponentInChildren<Text>(true);
            if (buttonLabel != null)
                buttonLabel.font = font;
            Transform nextPhase = roots.SelectMany(root =>
                    root.GetComponentsInChildren<Transform>(true))
                .Single(transform => transform.name == "Switch Phase Button");
            TextMeshProUGUI nextPhaseLabel =
                nextPhase.GetComponentInChildren<TextMeshProUGUI>(true);
            if (nextPhaseLabel != null)
                nextPhaseLabel.text = "Next Phase";
            Text legacyNextPhaseLabel =
                nextPhase.GetComponentInChildren<Text>(true);
            if (legacyNextPhaseLabel != null)
                legacyNextPhaseLabel.text = "Next Phase";
            Text drawLabel = drawButton.GetComponentInChildren<Text>(true);
            if (drawLabel != null)
                drawLabel.font = font;
            SerializedObject serialized = new SerializedObject(presenter);
            serialized.FindProperty("passBlockButton").objectReferenceValue =
                button;
            serialized.FindProperty("apDrawCardButton").objectReferenceValue =
                drawButton;
            TMP_Text opponentAp = serialized.FindProperty(
                "opponentActionPointsText").objectReferenceValue as TMP_Text;
            if (opponentAp == null)
                throw new InvalidOperationException(
                    "Opponent AP text is missing.");
            Transform battleField = roots.SelectMany(root =>
                    root.GetComponentsInChildren<Transform>(true))
                .Single(transform => transform.name == "Right_Battle_Field");
            opponentAp.transform.SetParent(battleField, false);
            RectTransform opponentRect = opponentAp.rectTransform;
            opponentRect.anchorMin = new Vector2(0.5f, 0.5f);
            opponentRect.anchorMax = new Vector2(0.5f, 0.5f);
            opponentRect.pivot = new Vector2(0.5f, 0.5f);
            opponentRect.anchoredPosition = new Vector2(-380f, -275f);
            opponentRect.sizeDelta = new Vector2(280f, 52f);
            opponentAp.alignment = TextAlignmentOptions.Center;
            opponentAp.font = tmpFont;
            opponentAp.fontSize = 28f;
            opponentAp.text = "对手 AP 0/0";
            Transform playerHand = roots.SelectMany(root =>
                    root.GetComponentsInChildren<Transform>(true))
                .Single(transform => transform.name == "Player_Hand_Area");
            RectTransform handRect = (RectTransform)playerHand;
            handRect.anchoredPosition = new Vector2(
                handRect.anchoredPosition.x, -760f);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (!EditorSceneManager.SaveScene(scene, BuildScenePaths[1]))
                throw new InvalidOperationException(
                    "Failed to save Battle pass-block wiring.");
            AssetDatabase.SaveAssets();
            Debug.Log("UA Battle pass-block button wired.");
        }

        private static Canvas CreateCanvas()
        {
            GameObject gameObject = new GameObject("Canvas",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            Canvas canvas = gameObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = gameObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            return canvas;
        }

        private static Button CreateButton(Transform parent, string name,
            string caption, Font font, Vector2 position)
        {
            GameObject gameObject = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(Button));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(170f, 52f);
            rect.anchoredPosition = position;
            Image image = gameObject.GetComponent<Image>();
            image.color = new Color(0.18f, 0.28f, 0.42f, 1f);
            Text label = CreateText(gameObject.transform, "Label", caption,
                font, 20, Vector2.zero, rect.sizeDelta);
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return gameObject.GetComponent<Button>();
        }

        private static InputField CreateInput(Transform parent, string name,
            string value, string placeholderValue, Font font,
            Vector2 position)
        {
            GameObject gameObject = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(InputField));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.sizeDelta = name == "Port"
                ? new Vector2(180f, 48f)
                : new Vector2(350f, 48f);
            rect.anchoredPosition = position;
            gameObject.GetComponent<Image>().color =
                new Color(0.94f, 0.94f, 0.94f, 1f);
            Text text = CreateText(gameObject.transform, "Text", value, font,
                18, Vector2.zero, rect.sizeDelta - new Vector2(24f, 8f));
            text.color = Color.black;
            text.alignment = TextAnchor.MiddleLeft;
            Text placeholder = CreateText(gameObject.transform, "Placeholder",
                placeholderValue, font, 18, Vector2.zero,
                rect.sizeDelta - new Vector2(24f, 8f));
            placeholder.color = new Color(0.35f, 0.35f, 0.35f, 0.7f);
            placeholder.fontStyle = FontStyle.Italic;
            placeholder.alignment = TextAnchor.MiddleLeft;
            InputField input = gameObject.GetComponent<InputField>();
            input.textComponent = text;
            input.placeholder = placeholder;
            input.text = value;
            return input;
        }

        private static Text CreateText(Transform parent, string name,
            string value, Font font, int size, Vector2 position,
            Vector2 dimensions)
        {
            GameObject gameObject = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.sizeDelta = dimensions;
            rect.anchoredPosition = position;
            Text text = gameObject.GetComponent<Text>();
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
            GameObject gameObject = new GameObject(name,
                typeof(RectTransform), typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.sizeDelta = dimensions;
            rect.anchoredPosition = position;
            TextMeshProUGUI text = gameObject.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.text = value;
            text.color = Color.white;
            return text;
        }

        private static void BindUi(UANetworkBootstrapUI ui, Button host,
            Button join, Button ready, InputField address, InputField port,
            UnityEngine.Object status)
        {
            SerializedObject serialized = new SerializedObject(ui);
            serialized.FindProperty("hostButton").objectReferenceValue = host;
            serialized.FindProperty("joinButton").objectReferenceValue = join;
            serialized.FindProperty("readyButton").objectReferenceValue = ready;
            serialized.FindProperty("addressInput").objectReferenceValue =
                address;
            serialized.FindProperty("portInput").objectReferenceValue = port;
            serialized.FindProperty("statusText").objectReferenceValue = status;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindOwner(UANetworkBootstrapRuntimeOwner owner,
            NetworkManager manager, UnityTransport transport,
            UANetworkBootstrapUI ui, TextAsset deck, UACardDatabase database)
        {
            SerializedObject serialized = new SerializedObject(owner);
            serialized.FindProperty("networkManager").objectReferenceValue =
                manager;
            serialized.FindProperty("unityTransport").objectReferenceValue =
                transport;
            serialized.FindProperty("bootstrapUI").objectReferenceValue = ui;
            serialized.FindProperty("evaRedDeckJson").objectReferenceValue =
                deck;
            serialized.FindProperty("cardDatabase").objectReferenceValue =
                database;
            serialized.ApplyModifiedPropertiesWithoutUndo();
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
