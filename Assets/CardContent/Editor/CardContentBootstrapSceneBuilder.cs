using System;
using System.IO;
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
            EnsureModifiableSceneExists();
            Scene scene = EditorSceneManager.OpenScene(ScenePath,
                OpenSceneMode.Single);
            CardDownloadView view = scene.GetRootGameObjects().SelectMany(root =>
                root.GetComponentsInChildren<CardDownloadView>(true)).Single();
            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("nextScene").stringValue =
                CardDownloadView.NextSceneName;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            ApplyEnglishCopy(scene);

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

        private static void ApplyEnglishCopy(Scene scene)
        {
            foreach (TMP_Text text in scene.GetRootGameObjects()
                         .SelectMany(root => root.GetComponentsInChildren<
                             TMP_Text>(true)))
            {
                string translated = TranslateBootstrapCopy(text.text);
                if (translated != null)
                    text.text = translated;
            }
            foreach (Text text in scene.GetRootGameObjects()
                         .SelectMany(root => root.GetComponentsInChildren<Text>(
                             true)))
            {
                string translated = TranslateBootstrapCopy(text.text);
                if (translated != null)
                    text.text = translated;
            }
        }

        private static string TranslateBootstrapCopy(string value)
        {
            switch (value)
            {
                case "Checking Card Image Resources...":
                    return "Checking card image resources...";
                case "Content Preparing":
                    return "Content preparing";
                case "退出":
                    return "Exit";
                case "重试":
                    return "Retry";
                case "确认下载":
                    return "Confirm download";
                case "检测到移动网络，是否继续下载卡图？":
                    return "Mobile data detected. Continue downloading card content?";
                default:
                    return null;
            }
        }

        public static void BuildTwiceAndValidate()
        {
            byte[] comparisonBefore = File.ReadAllBytes(
                CardContentBuildSceneOrder.CardContentComparisonScenePath);
            Build();
            Build();
            if (!comparisonBefore.SequenceEqual(File.ReadAllBytes(
                    CardContentBuildSceneOrder.CardContentComparisonScenePath)))
                throw new InvalidOperationException(
                    "Comparison Bootstrap scene was modified by the builder.");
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

        private static void EnsureModifiableSceneExists()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
                return;
            if (!AssetDatabase.CopyAsset(
                    CardContentBuildSceneOrder.CardContentComparisonScenePath,
                    ScenePath))
                throw new InvalidOperationException(
                    "Failed to copy the comparison Bootstrap scene.");
            AssetDatabase.Refresh();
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
                    "CardDownloadView next scene is not the main menu.");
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
