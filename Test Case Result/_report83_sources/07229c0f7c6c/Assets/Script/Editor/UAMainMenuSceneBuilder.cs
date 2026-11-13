using System;
using System.Linq;
using FYP.CardContent;
using FYP.CardContent.Editor;
using FYP.UA.Presentation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.UA.Editor
{
    public static class UAMainMenuSceneBuilder
    {
        public const string ScenePath = CardContentBuildSceneOrder.MainMenuScenePath;

        private const string FontPath =
            "Assets/TextMesh Pro/Fonts/SimHei.ttf";
        private const string TmpFontPath =
            "Assets/TextMesh Pro/Fonts/SimHei SDF.asset";

        [MenuItem("FYP/UA/Build Main Menu Scene")]
        public static void Build()
        {
            Font font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            TMP_FontAsset tmpFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                TmpFontPath);
            if (font == null || tmpFont == null)
                throw new InvalidOperationException("UA UI fonts are required.");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                NewSceneMode.Single);
            Canvas canvas = CreateCanvas();
            Image backdrop = CreatePanel(canvas.transform, "Background",
                new Color(0.035f, 0.055f, 0.09f, 1f), Vector2.zero,
                new Vector2(1920f, 1080f));
            RectTransform backdropRect = backdrop.rectTransform;
            backdropRect.anchorMin = Vector2.zero;
            backdropRect.anchorMax = Vector2.one;
            backdropRect.sizeDelta = Vector2.zero;

            Image identity = CreatePanel(backdrop.transform, "Identity",
                new Color(0.06f, 0.1f, 0.17f, 1f), new Vector2(-470f, 0f),
                new Vector2(760f, 1080f));
            Text title = CreateText(identity.transform, "Title", "Union Arena",
                font, 68, new Vector2(0f, 75f), new Vector2(650f, 100f));
            title.alignment = TextAnchor.MiddleCenter;
            TMP_Text subtitle = CreateTmpText(identity.transform, "Subtitle",
                "LAN TCG simulator", tmpFont, 25f, new Vector2(0f, -20f),
                new Vector2(600f, 55f));
            subtitle.alignment = TextAlignmentOptions.Center;
            subtitle.color = new Color(0.58f, 0.68f, 0.8f, 1f);

            Image actions = CreatePanel(backdrop.transform, "Actions",
                new Color(0.06f, 0.09f, 0.15f, 1f), new Vector2(410f, 0f),
                new Vector2(680f, 780f));
            Text actionTitle = CreateText(actions.transform, "Menu title",
                "Union Arena", font, 34, new Vector2(0f, 285f),
                new Vector2(520f, 55f));
            actionTitle.alignment = TextAnchor.MiddleCenter;
            Button play = CreateButton(actions.transform, "LAN Battle", "LAN Battle",
                font, new Vector2(0f, 230f));
            Button tutorial = CreateButton(actions.transform, "Tutorial", "Tutorial",
                font, new Vector2(0f, 150f));
            Button online = CreateButton(actions.transform, "Online Battle Button",
                "Online battle", font, new Vector2(0f, 70f));
            Button deckBuilder = CreateButton(actions.transform,
                "Deck builder", "Deck builder", font,
                new Vector2(0f, -10f));
            Button settings = CreateButton(actions.transform, "Settings",
                "Settings", font, new Vector2(0f, -90f));
            Button exit = CreateButton(actions.transform, "Exit", "Exit",
                font, new Vector2(0f, -170f));
            TMP_Text status = CreateTmpText(actions.transform, "Status", "",
                tmpFont, 20f, new Vector2(0f, -245f), new Vector2(540f, 48f));
            status.alignment = TextAlignmentOptions.Center;
            status.color = new Color(0.58f, 0.68f, 0.8f, 1f);

            UAMainMenuUI menu = canvas.gameObject.AddComponent<UAMainMenuUI>();
            BindMenu(menu, play, tutorial, online, deckBuilder, settings, exit, status);
            new GameObject("EventSystem", typeof(EventSystem),
                typeof(StandaloneInputModule));
            Save(scene, ScenePath, "Failed to save UA Main Menu scene.");
            PatchDeckBuilderBackButton(font);
            PatchCardContentNextScene();
            WriteBuildSettings();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("UA Main Menu scene and Build Settings built.");
        }

        public static void BuildTwiceAndValidate()
        {
            Build();
            Build();
            GameObject[] menuRoots = SceneManager.GetActiveScene()
                .GetRootGameObjects();
            RequireSingle<Canvas>(menuRoots, "Main menu Canvas");
            RequireSingle<EventSystem>(menuRoots, "Main menu EventSystem");
            RequireSingle<UAMainMenuUI>(menuRoots, "Main menu controller");
            if (menuRoots.SelectMany(root => root.GetComponentsInChildren<
                    Button>(true)).Count() != 6 ||
                menuRoots.SelectMany(root => root.GetComponentsInChildren<Button>(true))
                    .Count(button => button.name == "Online Battle Button") != 1)
                throw new InvalidOperationException(
                    "Main menu requires six buttons and exactly one Online Battle Button.");

            Scene deckScene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.DeckBuilderScenePath,
                OpenSceneMode.Single);
            GameObject[] deckRoots = deckScene.GetRootGameObjects();
            RequireSingle<UASceneBackButton>(deckRoots, "Deck builder Back");
            if (deckRoots.SelectMany(root => root.GetComponentsInChildren<
                    Button>(true)).Count(button => button.name == "Back") != 1)
                throw new InvalidOperationException(
                    "Deck builder requires exactly one Back button.");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        private static void PatchDeckBuilderBackButton(Font font)
        {
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.DeckBuilderScenePath,
                OpenSceneMode.Single);
            GameObject[] roots = scene.GetRootGameObjects();
            Canvas canvas = roots.SelectMany(root => root
                .GetComponentsInChildren<Canvas>(true)).Single();
            UASceneBackButton[] controllers = roots.SelectMany(root => root
                .GetComponentsInChildren<UASceneBackButton>(true)).ToArray();
            if (controllers.Length > 1)
                throw new InvalidOperationException(
                    "Deck builder contains duplicate Back controllers.");
            Button button;
            UASceneBackButton controller;
            if (controllers.Length == 1)
            {
                controller = controllers[0];
                button = controller.GetComponent<Button>();
                if (button == null)
                    throw new InvalidOperationException(
                        "Deck builder Back controller requires a Button.");
            }
            else
            {
                button = CreateButton(canvas.transform, "Back", "Back", font,
                    new Vector2(-830f, 485f), new Vector2(170f, 58f));
                controller = button.gameObject.AddComponent<UASceneBackButton>();
            }
            BindBack(controller, button);
            Save(scene, CardContentBuildSceneOrder.DeckBuilderScenePath,
                "Failed to save Deck Builder Back button.");
        }

        private static void PatchCardContentNextScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(
                    CardContentBuildSceneOrder.CardContentBootstrapScenePath) ==
                null)
                CardContentBootstrapSceneBuilder.Build();
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.CardContentBootstrapScenePath,
                OpenSceneMode.Single);
            CardDownloadView view = scene.GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren<CardDownloadView>(true)).Single();
            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("nextScene").stringValue =
                CardDownloadView.NextSceneName;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Save(scene, CardContentBuildSceneOrder.CardContentBootstrapScenePath,
                "Failed to save Card Content Bootstrap navigation.");
        }

        private static void WriteBuildSettings()
        {
            EditorBuildSettings.scenes = CardContentBuildSceneOrder.Paths.Select(
                path => new EditorBuildSettingsScene(path, true)).ToArray();
        }

        private static Canvas CreateCanvas()
        {
            var gameObject = new GameObject("Canvas", typeof(RectTransform),
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = gameObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = gameObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        private static Image CreatePanel(Transform parent, string name,
            Color color, Vector2 position, Vector2 dimensions)
        {
            var gameObject = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            Image image = gameObject.GetComponent<Image>();
            image.color = color;
            return image;
        }

        private static Button CreateButton(Transform parent, string name,
            string caption, Font font, Vector2 position,
            Vector2? dimensions = null)
        {
            var gameObject = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(Button));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions ?? new Vector2(440f, 70f);
            gameObject.GetComponent<Image>().color =
                new Color(0.12f, 0.2f, 0.33f, 1f);
            Text label = CreateText(gameObject.transform, "Label", caption,
                font, 23, Vector2.zero, rect.sizeDelta);
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return gameObject.GetComponent<Button>();
        }

        private static Text CreateText(Transform parent, string name,
            string value, Font font, int size, Vector2 position,
            Vector2 dimensions)
        {
            var gameObject = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Text));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            Text text = gameObject.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.text = value;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        private static TMP_Text CreateTmpText(Transform parent, string name,
            string value, TMP_FontAsset font, float size, Vector2 position,
            Vector2 dimensions)
        {
            var gameObject = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            TextMeshProUGUI text = gameObject.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.text = value;
            text.raycastTarget = false;
            return text;
        }

        private static void BindMenu(UAMainMenuUI menu, Button play,
            Button tutorial, Button online,
            Button deckBuilder, Button settings, Button exit, TMP_Text status)
        {
            SerializedObject serialized = new SerializedObject(menu);
            serialized.FindProperty("playButton").objectReferenceValue = play;
            serialized.FindProperty("onlineBattleButton").objectReferenceValue = online;
            serialized.FindProperty("onlineLobbySceneName").stringValue = "UA Online Lobby";
            serialized.FindProperty("tutorialButton").objectReferenceValue = tutorial;
            serialized.FindProperty("deckBuilderButton").objectReferenceValue =
                deckBuilder;
            serialized.FindProperty("settingsButton").objectReferenceValue =
                settings;
            serialized.FindProperty("exitButton").objectReferenceValue = exit;
            serialized.FindProperty("statusText").objectReferenceValue = status;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindBack(UASceneBackButton controller,
            Button button)
        {
            SerializedObject serialized = new SerializedObject(controller);
            serialized.FindProperty("backButton").objectReferenceValue = button;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Save(Scene scene, string path, string error)
        {
            UAApplicationStyleBuilder.ApplyToScene(scene);
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException(error);
        }

        private static void RequireSingle<T>(GameObject[] roots,
            string description) where T : Component
        {
            int count = roots.SelectMany(root => root
                .GetComponentsInChildren<T>(true)).Count();
            if (count != 1)
                throw new InvalidOperationException(
                    $"Expected one {description}, found {count}.");
        }
    }
}
