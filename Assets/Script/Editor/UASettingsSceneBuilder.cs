using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    public static class UASettingsSceneBuilder
    {
        private static readonly Color Background = Hex("#090D16");
        private static readonly Color Panel = Hex("#101827");
        private static readonly Color Control = Hex("#172033");
        private static readonly Color Accent = Hex("#C93636");
        private static readonly Color PrimaryText = Hex("#F8FAFC");
        private static readonly Color SecondaryText = Hex("#94A3B8");

        [MenuItem("FYP/UA/Build Settings Scene")]
        public static void Build()
        {
            Font font = Required<Font>("Assets/TextMesh Pro/Fonts/SimHei.ttf");
            TMP_FontAsset tmpFont = Required<TMP_FontAsset>("Assets/TextMesh Pro/Fonts/SimHei SDF.asset");
            AudioClip music = Required<AudioClip>("Assets/Audio/UA/Battle/Slow Stride Loop.ogg");
            AudioClip testClip = Required<AudioClip>("Assets/Audio/UA/SFX/draw.wav");
            // Reuse saved objects so Unity preserves their serialized local IDs.
            Scene scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(CardContentBuildSceneOrder.SettingsScenePath) == null
                ? EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single)
                : EditorSceneManager.OpenScene(CardContentBuildSceneOrder.SettingsScenePath, OpenSceneMode.Single);
            Reconcile(scene.GetRootGameObjects().Select(root => root.transform), "Canvas", "EventSystem");
            GameObject canvasObject = scene.GetRootGameObjects().SingleOrDefault(root => root.name == "Canvas") ??
                new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            Image background = CreatePanel(canvasObject.transform, "Background", Background, Vector2.zero, Vector2.zero);
            Stretch(background.rectTransform);
            Transform card = CreatePanel(background.transform, "Settings card", Panel, Vector2.zero, new Vector2(1180, 960)).transform;
            CreateText(card, "Title", "Settings", font, 48, new Vector2(-40, 345), new Vector2(1000, 70));
            CreateText(card, "Audio title", "Audio", font, 30, new Vector2(-40, 245), new Vector2(1000, 50));
            CreateText(card, "BGM volume label", "BGM volume", font, 24, new Vector2(-390, 155), new Vector2(300, 50));
            Slider bgm = CreateSlider(card, "BGM slider", new Vector2(20, 155), 0.25f);
            TMP_Text bgmValue = CreateTmpText(card, "BGM value", "25%", tmpFont, new Vector2(435, 155), new Vector2(130, 50));
            CreateText(card, "SFX volume label", "SFX volume", font, 24, new Vector2(-390, 65), new Vector2(300, 50));
            Slider sfx = CreateSlider(card, "SFX slider", new Vector2(20, 65), 0.8f);
            TMP_Text sfxValue = CreateTmpText(card, "SFX value", "80%", tmpFont, new Vector2(435, 65), new Vector2(130, 50));
            Button test = CreateButton(card, "Test SFX", font, new Vector2(420, -10), new Vector2(200, 55));
            CreateText(card, "Display title", "Display", font, 30, new Vector2(-40, -35), new Vector2(1000, 50));
            CreateText(card, "Display mode label", "Display mode", font, 24, new Vector2(-390, -120), new Vector2(300, 50));
            TMP_Dropdown mode = CreateDropdown(card, "Display mode dropdown", tmpFont, new Vector2(210, -120),
                new[] { "Windowed", "Borderless" }, 1);
            CreateText(card, "Resolution label", "Resolution", font, 24, new Vector2(-390, -205), new Vector2(300, 50));
            TMP_Dropdown resolution = CreateDropdown(card, "Resolution dropdown", tmpFont, new Vector2(210, -205),
                new[] { "1280 × 720", "1600 × 900", "1920 × 1080" }, 2);
            CreateText(card, "Card language label", "Card language", font, 24, new Vector2(-390, -285), new Vector2(300, 50));
            TMP_Dropdown language = CreateDropdown(card, "Card language dropdown", tmpFont, new Vector2(210, -285),
                new[] { "Japanese", "English" }, 0);
            TMP_Text error = CreateTmpText(card, "Error", "", tmpFont, new Vector2(0, -350), new Vector2(1040, 50));
            error.color = Accent;
            Button back = CreateButton(card, "Back", font, new Vector2(-395, -415), new Vector2(250, 64));
            Button apply = CreateButton(card, "Apply", font, new Vector2(395, -415), new Vector2(250, 64));
            apply.image.color = Accent;
            apply.interactable = false;

            Image overlay = CreatePanel(canvasObject.transform, "Display confirmation overlay",
                new Color(0, 0, 0, 0.8f), Vector2.zero, Vector2.zero);
            Stretch(overlay.rectTransform);
            overlay.transform.SetAsLastSibling();
            overlay.raycastTarget = true;
            Transform modal = CreatePanel(overlay.transform, "Modal", Panel, Vector2.zero, new Vector2(680, 340)).transform;
            CreateText(modal, "Title", "Keep display changes?", font, 32, new Vector2(0, 100), new Vector2(600, 60));
            TMP_Text countdown = CreateTmpText(modal, "Countdown", "Reverting in 10 seconds.", tmpFont,
                new Vector2(0, 15), new Vector2(600, 60));
            Button keep = CreateButton(modal, "Keep changes", font, new Vector2(-155, -100), new Vector2(270, 64));
            keep.image.color = Accent;
            Button revert = CreateButton(modal, "Revert", font, new Vector2(155, -100), new Vector2(270, 64));
            overlay.gameObject.SetActive(false);

            AudioSource[] sources = canvasObject.GetComponents<AudioSource>();
            AudioSource bgmSource = sources.Length > 0 ? sources[0] : canvasObject.AddComponent<AudioSource>();
            AudioSource sfxSource = sources.Length > 1 ? sources[1] : canvasObject.AddComponent<AudioSource>();
            foreach (AudioSource source in new[] { bgmSource, sfxSource })
            {
                source.playOnAwake = false;
                source.spatialBlend = 0;
            }
            bgmSource.loop = true;
            bgmSource.clip = music;
            sfxSource.loop = false;
            sfxSource.clip = testClip;
            AudioListener listener = canvasObject.GetComponent<AudioListener>();
            if (listener == null)
                listener = canvasObject.AddComponent<AudioListener>();
            listener.enabled = true;
            UASettingsUI ui = canvasObject.GetComponent<UASettingsUI>() ?? canvasObject.AddComponent<UASettingsUI>();
            var state = new SerializedObject(ui);
            var references = new Dictionary<string, UnityEngine.Object>
            {
                ["bgmSlider"] = bgm, ["bgmValueText"] = bgmValue,
                ["sfxSlider"] = sfx, ["sfxValueText"] = sfxValue,
                ["testSfxButton"] = test, ["displayModeDropdown"] = mode,
                ["resolutionDropdown"] = resolution, ["backButton"] = back,
                ["cardLanguageDropdown"] = language,
                ["applyButton"] = apply, ["errorText"] = error,
                ["confirmationOverlay"] = overlay.gameObject, ["countdownText"] = countdown,
                ["keepButton"] = keep, ["revertButton"] = revert,
                ["battleMusic"] = music, ["testSfx"] = testClip,
                ["bgmSource"] = bgmSource, ["sfxSource"] = sfxSource
            };
            foreach (var reference in references)
                state.FindProperty(reference.Key).objectReferenceValue = reference.Value;
            state.ApplyModifiedPropertiesWithoutUndo();
            if (!scene.GetRootGameObjects().Any(root => root.name == "EventSystem"))
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            ReconcileChildren(canvasObject.transform, "Background", "Display confirmation overlay", "Modern Header");
            ReconcileChildren(background.transform, "Settings card");
            ReconcileChildren(card,
                "Title", "Audio title", "BGM volume label", "BGM slider", "BGM value",
                "SFX volume label", "SFX slider", "SFX value", "Test SFX", "Display title",
                "Display mode label", "Display mode dropdown", "Resolution label", "Resolution dropdown",
                "Card language label", "Card language dropdown",
                "Error", "Back", "Apply");
            ReconcileChildren(overlay.transform, "Modal");
            ReconcileChildren(modal, "Title", "Countdown", "Keep changes", "Revert");
            ReconcileChildren(scene.GetRootGameObjects().Single(root => root.name == "EventSystem").transform);
            var hidden = new HashSet<GameObject>
            {
                overlay.gameObject, mode.template.gameObject, resolution.template.gameObject, language.template.gameObject
            };
            foreach (Transform item in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)))
                item.gameObject.SetActive(!hidden.Contains(item.gameObject));
            UAApplicationStyleBuilder.ApplyToScene(scene);
            if (!EditorSceneManager.SaveScene(scene, CardContentBuildSceneOrder.SettingsScenePath))
                throw new InvalidOperationException("Failed to save UA Settings scene.");
            SaveBattleOverlay(canvasObject);
            EditorBuildSettings.scenes = CardContentBuildSceneOrder.Paths.Select(path =>
                new EditorBuildSettingsScene(path, true)).ToArray();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.SettingsScenePath, OpenSceneMode.Single);
        }

        [MenuItem("FYP/UA/Export Battle Settings Overlay")]
        public static void ExportBattleOverlay()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.SettingsScenePath);
            SaveBattleOverlay(scene.GetRootGameObjects().Single(root => root.GetComponent<UASettingsUI>() != null));
            AssetDatabase.SaveAssets();
        }

        private static void SaveBattleOverlay(GameObject settingsCanvas)
        {
            GameObject copy = UnityEngine.Object.Instantiate(settingsCanvas);
            try
            {
                copy.name = "Battle Settings Overlay";
                copy.SetActive(false);
                foreach (AudioListener listener in copy.GetComponentsInChildren<AudioListener>(true))
                    UnityEngine.Object.DestroyImmediate(listener);
                var state = new SerializedObject(copy.GetComponent<UASettingsUI>());
                foreach (string field in new[] { "displayModeDropdown", "resolutionDropdown", "cardLanguageDropdown" })
                {
                    SerializedProperty reference = state.FindProperty(field);
                    var original = (TMP_Dropdown)reference.objectReferenceValue;
                    GameObject control = original.gameObject;
                    string configuration = JsonUtility.ToJson(original);
                    UnityEngine.Object.DestroyImmediate(original);
                    var dropdown = control.AddComponent<UASettingsDropdown>();
                    JsonUtility.FromJsonOverwrite(configuration, dropdown);
                    reference.objectReferenceValue = dropdown;
                }
                state.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(copy,
                    "Assets/Resources/" + UASettingsUI.BattleOverlayResourcePath + ".prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }

        public static void BuildTwiceAndValidate()
        {
            Build();
            byte[] first = File.ReadAllBytes(CardContentBuildSceneOrder.SettingsScenePath);
            Build();
            if (!first.SequenceEqual(File.ReadAllBytes(CardContentBuildSceneOrder.SettingsScenePath)))
                throw new InvalidOperationException("Settings repeat builds must serialize byte-identical scene YAML.");
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            if (scenes.Any(scene => !scene.enabled) || !scenes.Select(scene => scene.path).SequenceEqual(CardContentBuildSceneOrder.Paths))
                throw new InvalidOperationException("Settings builder requires exactly the seven enabled build scenes in order.");
            UANetworkBuildVerifier.ValidateSettingsRoots(SceneManager.GetActiveScene().GetRootGameObjects());
            Debug.Log("UA Settings repeat-build validation passed.");
        }

        private static T Required<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Settings requires asset: " + path);

        private static void ReconcileChildren(Transform parent, params string[] names) =>
            Reconcile(parent.Cast<Transform>(), names);

        private static void Reconcile(IEnumerable<Transform> objects, params string[] names)
        {
            var retained = new Dictionary<string, Transform>();
            foreach (Transform item in objects.ToArray())
            {
                if (!names.Contains(item.name) || retained.ContainsKey(item.name))
                    UnityEngine.Object.DestroyImmediate(item.gameObject);
                else
                    retained.Add(item.name, item);
            }
            for (int index = 0; index < names.Length; index++)
                if (retained.TryGetValue(names[index], out Transform item))
                    item.SetSiblingIndex(index);
        }

        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString(value, out Color color);
            return color;
        }

        private static void Position(RectTransform rect, Transform parent, Vector2 position, Vector2 size)
        {
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
        }

        private static Image CreatePanel(Transform parent, string name, Color color, Vector2 position, Vector2 size)
        {
            GameObject go = parent.Find(name)?.gameObject ??
                new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Image image = go.GetComponent<Image>();
            Position(image.rectTransform, parent, position, size);
            image.color = color;
            return image;
        }

        private static Text CreateText(Transform parent, string name, string caption, Font font, int size, Vector2 position, Vector2 dimensions)
        {
            GameObject go = parent.Find(name)?.gameObject ??
                new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            Text text = go.GetComponent<Text>();
            Position(text.rectTransform, parent, position, dimensions);
            text.font = font;
            text.fontSize = size;
            text.text = caption;
            text.color = PrimaryText;
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            ReconcileChildren(go.transform);
            return text;
        }

        private static TMP_Text CreateTmpText(Transform parent, string name, string caption, TMP_FontAsset font, Vector2 position, Vector2 size)
        {
            GameObject go = parent.Find(name)?.gameObject ??
                new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            var text = go.GetComponent<TextMeshProUGUI>();
            Position(text.rectTransform, parent, position, size);
            text.font = font;
            text.fontSize = 24;
            text.text = caption;
            text.color = SecondaryText;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            ReconcileChildren(go.transform);
            return text;
        }

        private static Button CreateButton(Transform parent, string name, Font font, Vector2 position, Vector2 size)
        {
            Image image = CreatePanel(parent, name, Control, position, size);
            Button button = image.GetComponent<Button>() ?? image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Text label = CreateText(image.transform, "Label", name, font, 24, Vector2.zero, size);
            label.alignment = TextAnchor.MiddleCenter;
            ReconcileChildren(image.transform, "Label");
            return button;
        }

        private static Slider CreateSlider(Transform parent, string name, Vector2 position, float value)
        {
            GameObject go = parent.Find(name)?.gameObject ?? DefaultControls.CreateSlider(new DefaultControls.Resources());
            go.name = name;
            Position((RectTransform)go.transform, parent, position, new Vector2(620, 45));
            Slider slider = go.GetComponent<Slider>();
            slider.minValue = 0;
            slider.maxValue = 1;
            slider.wholeNumbers = false;
            slider.value = value;
            ReconcileChildren(go.transform, "Background", "Fill Area", "Handle Slide Area");
            ReconcileChildren(go.transform.Find("Background"));
            ReconcileChildren(go.transform.Find("Fill Area"), "Fill");
            ReconcileChildren(go.transform.Find("Fill Area/Fill"));
            ReconcileChildren(go.transform.Find("Handle Slide Area"), "Handle");
            ReconcileChildren(go.transform.Find("Handle Slide Area/Handle"));
            go.transform.Find("Background").GetComponent<Image>().color = Control;
            go.transform.Find("Fill Area/Fill").GetComponent<Image>().color = Accent;
            go.transform.Find("Handle Slide Area/Handle").GetComponent<Image>().color = PrimaryText;
            return slider;
        }

        private static TMP_Dropdown CreateDropdown(Transform parent, string name, TMP_FontAsset font, Vector2 position, string[] options, int value)
        {
            GameObject go = parent.Find(name)?.gameObject ?? TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
            go.name = name;
            Position((RectTransform)go.transform, parent, position, new Vector2(620, 56));
            foreach (TMP_Text text in go.GetComponentsInChildren<TMP_Text>(true))
            {
                text.font = font;
                text.fontSize = 24;
                text.color = PrimaryText;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.overflowMode = TextOverflowModes.Ellipsis;
            }
            go.GetComponent<Image>().color = Control;
            go.transform.Find("Template").GetComponent<Image>().color = Control;
            ReconcileChildren(go.transform, "Label", "Arrow", "Template");
            ReconcileChildren(go.transform.Find("Label"));
            ReconcileChildren(go.transform.Find("Arrow"));
            Transform template = go.transform.Find("Template");
            ReconcileChildren(template, "Viewport", "Scrollbar");
            ReconcileChildren(template.Find("Viewport"), "Content");
            ReconcileChildren(template.Find("Viewport/Content"), "Item");
            Transform item = template.Find("Viewport/Content/Item");
            const float rowHeight = 48;
            RectTransform templateRect = (RectTransform)template;
            templateRect.anchoredPosition = new Vector2(0, -6);
            templateRect.sizeDelta = new Vector2(0, Mathf.Min(248, options.Length * rowHeight + 8));
            ScrollRect optionsScroll = template.GetComponent<ScrollRect>();
            optionsScroll.horizontal = false;
            optionsScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            optionsScroll.scrollSensitivity = 24;
            ((RectTransform)item.parent).sizeDelta = new Vector2(0, rowHeight + 8);
            ((RectTransform)item).sizeDelta = new Vector2(0, rowHeight);
            RectTransform itemLabel = (RectTransform)item.Find("Item Label");
            itemLabel.offsetMin = new Vector2(40, 6);
            itemLabel.offsetMax = new Vector2(-12, -6);
            itemLabel.GetComponent<TMP_Text>().alignment = TextAlignmentOptions.MidlineLeft;
            RectTransform checkmark = (RectTransform)item.Find("Item Checkmark");
            checkmark.anchoredPosition = new Vector2(20, 0);
            checkmark.sizeDelta = new Vector2(20, 20);
            checkmark.GetComponent<Image>().sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd");
            ReconcileChildren(item, "Item Background", "Item Checkmark", "Item Label");
            foreach (Transform child in item)
                ReconcileChildren(child);
            ReconcileChildren(template.Find("Scrollbar"), "Sliding Area");
            ReconcileChildren(template.Find("Scrollbar/Sliding Area"), "Handle");
            ReconcileChildren(template.Find("Scrollbar/Sliding Area/Handle"));
            Toggle toggle = item.GetComponent<Toggle>();
            toggle.targetGraphic.color = Control;
            toggle.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = toggle.colors;
            colors.normalColor = Control;
            colors.highlightedColor = Panel;
            colors.selectedColor = Panel;
            colors.pressedColor = Background;
            colors.disabledColor = Background;
            colors.colorMultiplier = 1;
            toggle.colors = colors;
            TMP_Dropdown dropdown = go.GetComponent<TMP_Dropdown>();
            dropdown.ClearOptions();
            dropdown.AddOptions(options.ToList());
            dropdown.value = value;
            dropdown.RefreshShownValue();
            return dropdown;
        }
    }
}
