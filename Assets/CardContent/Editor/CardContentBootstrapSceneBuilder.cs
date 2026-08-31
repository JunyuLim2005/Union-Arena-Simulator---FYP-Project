using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.CardContent.Editor
{
    public static class CardContentBootstrapSceneBuilder
    {
        public const string ScenePath =
            CardContentBuildSceneOrder.CardContentBootstrapScenePath;
        private const string TmpFontPath =
            "Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset";

        [MenuItem("Tools/Card Content/Build Bootstrap Scene")]
        public static void Build()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                TmpFontPath);
            if (font == null)
                throw new InvalidOperationException(
                    "NotoSansJP TMP font asset is required for the card-content UI.");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                NewSceneMode.Single);
            var bootstrapObject = new GameObject("Card Content Runtime");
            CardContentBootstrapper bootstrapper =
                bootstrapObject.AddComponent<CardContentBootstrapper>();

            Canvas canvas = CreateCanvas();
            Image backdrop = CreateImage(canvas.transform, "Backdrop",
                new Color(0.035f, 0.055f, 0.09f, 1f), Vector2.zero,
                new Vector2(1920, 1080));
            backdrop.rectTransform.anchorMin = Vector2.zero;
            backdrop.rectTransform.anchorMax = Vector2.one;
            backdrop.rectTransform.sizeDelta = Vector2.zero;

            TMP_Text title = CreateText(canvas.transform, "Title",
                "卡图内容准备", font, 42, new Vector2(0, 260),
                new Vector2(900, 70));
            title.alignment = TextAlignmentOptions.Center;
            TMP_Text status = CreateText(canvas.transform, "Status",
                "正在检查卡图内容…", font, 28, new Vector2(0, 155),
                new Vector2(1000, 80));
            status.alignment = TextAlignmentOptions.Center;
            TMP_Text bundle = CreateText(canvas.transform, "Current Bundle",
                string.Empty, font, 22, new Vector2(0, 85),
                new Vector2(1000, 55));
            bundle.alignment = TextAlignmentOptions.Center;
            Slider slider = CreateSlider(canvas.transform,
                new Vector2(0, 15), new Vector2(900, 34));
            TMP_Text bytes = CreateText(canvas.transform, "Bytes",
                "0 B / 0 B", font, 20, new Vector2(-225, -42),
                new Vector2(450, 45));
            bytes.alignment = TextAlignmentOptions.Left;
            TMP_Text speed = CreateText(canvas.transform, "Speed",
                "0.00 MiB/s", font, 20, new Vector2(300, -42),
                new Vector2(300, 45));
            speed.alignment = TextAlignmentOptions.Right;

            GameObject consentPanel = CreatePanel(canvas.transform,
                "Mobile Data Confirmation", new Vector2(0, -135),
                new Vector2(900, 125));
            TMP_Text consentText = CreateText(consentPanel.transform,
                "Message", "检测到移动网络，是否继续下载卡图？", font, 22,
                new Vector2(-105, 20), new Vector2(620, 55));
            consentText.alignment = TextAlignmentOptions.Center;
            Button confirm = CreateButton(consentPanel.transform, "Confirm",
                "确认下载", font, new Vector2(315, 0), new Vector2(190, 58));

            Button retry = CreateButton(canvas.transform, "Retry", "重试",
                font, new Vector2(-115, -250), new Vector2(190, 62));
            Button exit = CreateButton(canvas.transform, "Exit", "退出",
                font, new Vector2(115, -250), new Vector2(190, 62));

            CardDownloadView view = canvas.gameObject
                .AddComponent<CardDownloadView>();
            BindView(view, bootstrapper, status, bundle, bytes, speed, slider,
                consentPanel, confirm, retry, exit);

            new GameObject("EventSystem", typeof(EventSystem),
                typeof(StandaloneInputModule));
            consentPanel.SetActive(false);
            retry.gameObject.SetActive(false);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException(
                    "Failed to save the card-content bootstrap scene.");
            EditorBuildSettings.scenes = CardContentBuildSceneOrder.Paths
                .Select(path =>
                new EditorBuildSettingsScene(path, true)).ToArray();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Card Content Bootstrap scene and Build Settings built.");
        }

        public static void BuildTwiceAndValidate()
        {
            Build();
            Build();
            GameObject[] roots = SceneManager.GetActiveScene()
                .GetRootGameObjects();
            RequireSingle<CardContentBootstrapper>(roots);
            CardDownloadView view = RequireSingle<CardDownloadView>(roots);
            RequireSingle<Canvas>(roots);
            RequireSingle<EventSystem>(roots);
            RequireSingle<Slider>(roots);
            ValidateViewReferences(view);
            ValidateNoMissingScripts(roots);
            string[] actual = EditorBuildSettings.scenes
                .Select(scene => scene.path).ToArray();
            if (!actual.SequenceEqual(CardContentBuildSceneOrder.Paths,
                    StringComparer.Ordinal))
                throw new InvalidOperationException(
                    "Build Settings are not in the required exact order.");
        }

        private static Canvas CreateCanvas()
        {
            var gameObject = new GameObject("Card Content Canvas",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            Canvas canvas = gameObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = gameObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode =
                CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        private static Slider CreateSlider(Transform parent, Vector2 position,
            Vector2 size)
        {
            var root = new GameObject("Progress", typeof(RectTransform),
                typeof(Slider));
            root.transform.SetParent(parent, false);
            RectTransform rect = root.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image background = CreateImage(root.transform, "Background",
                new Color(0.13f, 0.17f, 0.24f, 1), Vector2.zero, size);
            background.rectTransform.anchorMin = Vector2.zero;
            background.rectTransform.anchorMax = Vector2.one;
            background.rectTransform.sizeDelta = Vector2.zero;
            Image fill = CreateImage(root.transform, "Fill",
                new Color(0.18f, 0.72f, 0.9f, 1), Vector2.zero, size);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.sizeDelta = new Vector2(-8, -8);
            Slider slider = root.GetComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.targetGraphic = fill;
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.value = 0;
            slider.interactable = false;
            return slider;
        }

        private static GameObject CreatePanel(Transform parent, string name,
            Vector2 position, Vector2 size)
        {
            Image image = CreateImage(parent, name,
                new Color(0.09f, 0.12f, 0.18f, 0.98f), position, size);
            return image.gameObject;
        }

        private static Button CreateButton(Transform parent, string name,
            string label, TMP_FontAsset font, Vector2 position, Vector2 size)
        {
            Image image = CreateImage(parent, name,
                new Color(0.14f, 0.4f, 0.58f, 1), position, size);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            TMP_Text text = CreateText(button.transform, "Label", label, font,
                22, Vector2.zero, size);
            text.alignment = TextAlignmentOptions.Center;
            return button;
        }

        private static Image CreateImage(Transform parent, string name,
            Color color, Vector2 position, Vector2 size)
        {
            var gameObject = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = gameObject.GetComponent<Image>();
            image.color = color;
            return image;
        }

        private static TMP_Text CreateText(Transform parent, string name,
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
            text.color = Color.white;
            return text;
        }

        private static void BindView(CardDownloadView view,
            CardContentBootstrapper bootstrapper, TMP_Text status,
            TMP_Text bundle, TMP_Text bytes, TMP_Text speed, Slider slider,
            GameObject consentPanel, Button confirm, Button retry, Button exit)
        {
            var serialized = new SerializedObject(view);
            serialized.FindProperty("bootstrapper").objectReferenceValue =
                bootstrapper;
            serialized.FindProperty("statusText").objectReferenceValue = status;
            serialized.FindProperty("bundleText").objectReferenceValue = bundle;
            serialized.FindProperty("bytesText").objectReferenceValue = bytes;
            serialized.FindProperty("speedText").objectReferenceValue = speed;
            serialized.FindProperty("progressSlider").objectReferenceValue =
                slider;
            serialized.FindProperty("mobileConsentPanel").objectReferenceValue =
                consentPanel;
            serialized.FindProperty("confirmButton").objectReferenceValue =
                confirm;
            serialized.FindProperty("retryButton").objectReferenceValue = retry;
            serialized.FindProperty("exitButton").objectReferenceValue = exit;
            serialized.FindProperty("nextScene").stringValue =
                CardDownloadView.NextSceneName;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T RequireSingle<T>(GameObject[] roots)
            where T : Component
        {
            T[] values = roots.SelectMany(root =>
                root.GetComponentsInChildren<T>(true)).ToArray();
            if (values.Length != 1)
                throw new InvalidOperationException(
                    $"Expected exactly one {typeof(T).Name}; found " +
                    values.Length + ".");
            return values[0];
        }

        private static void ValidateViewReferences(CardDownloadView view)
        {
            var serialized = new SerializedObject(view);
            foreach (string field in new[]
            {
                "bootstrapper", "statusText", "bundleText", "bytesText",
                "speedText", "progressSlider", "mobileConsentPanel",
                "confirmButton", "retryButton", "exitButton"
            })
            {
                if (serialized.FindProperty(field).objectReferenceValue == null)
                    throw new InvalidOperationException(
                        "CardDownloadView reference is missing: " + field + ".");
            }
            if (serialized.FindProperty("nextScene").stringValue !=
                CardDownloadView.NextSceneName)
                throw new InvalidOperationException(
                    "CardDownloadView next scene is not the network bootstrap.");
        }

        private static void ValidateNoMissingScripts(GameObject[] roots)
        {
            int missing = roots.Sum(root =>
                GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(root));
            if (missing != 0)
                throw new InvalidOperationException(
                    "Card Content Bootstrap has missing scripts: " + missing +
                    ".");
        }
    }
}
