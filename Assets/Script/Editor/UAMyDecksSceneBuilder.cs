using System;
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
    public static class UAMyDecksSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/UA/UA My Decks.unity";

        [MenuItem("FYP/UA/Build My Decks Scene")]
        public static void Build()
        {
            UAApplicationStyleBuilder.EnsureResources();
            Scene source = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.DeckBuilderScenePath);
            UADeckBuilderUI builder = Find<UADeckBuilderUI>(source);
            StyleDeckBuilder(source);
            EditorSceneManager.SaveScene(source);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            UAMyDecksUI ui = canvasObject.AddComponent<UAMyDecksUI>();

            Image background = Panel(canvas.transform, "Background", Vector2.zero, new Vector2(1920, 1080), UAModernTheme.Background);
            Stretch(background.rectTransform);
            Panel(canvas.transform, "Navigation rail", new Vector2(-910, 0), new Vector2(100, 1080), UAModernTheme.Panel);
            TMP_Text mark = Label(canvas.transform, "Brand mark", "UA", new Vector2(-910, 470), new Vector2(70, 60), 38, UAModernTheme.Accent);
            mark.alignment = TextAlignmentOptions.Center;
            ui.backButton = Button(canvas.transform, "Back", "Home", new Vector2(-910, 345), new Vector2(82, 55));
            Button current = Button(canvas.transform, "My decks navigation", "Decks", new Vector2(-910, 265), new Vector2(82, 55), true);
            Label(canvas.transform, "Brand", "UNION ARENA", new Vector2(-565, 480), new Vector2(480, 50), 34, UAModernTheme.PrimaryText);
            Label(canvas.transform, "Breadcrumb", "Home  /  My decks", new Vector2(5, 480), new Vector2(440, 36), 20, UAModernTheme.SecondaryText);
            Label(canvas.transform, "Collection label", "YOUR COLLECTION", new Vector2(-560, 385), new Vector2(480, 30), 20, UAModernTheme.Accent);
            Label(canvas.transform, "Title", "MY DECKS.", new Vector2(-560, 320), new Vector2(480, 100), 76, UAModernTheme.PrimaryText);
            ui.totalText = Label(canvas.transform, "Total", "00  SAVED DECKS", new Vector2(320, 330), new Vector2(260, 50), 24, UAModernTheme.SecondaryText);
            ui.createButton = Button(canvas.transform, "Create new deck", "+  CREATE NEW DECK", new Vector2(680, 330), new Vector2(340, 72), true);

            Panel(canvas.transform, "Filters", new Vector2(35, 220), new Vector2(1640, 80), UAModernTheme.Panel);
            ui.searchInput = UnityEngine.Object.Instantiate(builder.deckNameInput, canvas.transform);
            ui.searchInput.name = "Search decks";
            Place(ui.searchInput.GetComponent<RectTransform>(), new Vector2(-470, 220), new Vector2(600, 54));
            ui.searchInput.SetTextWithoutNotify("");
            ui.searchInput.characterLimit = 0;
            ui.searchInput.textComponent.fontSize = 23;
            ui.searchInput.onValueChanged = new TMP_InputField.OnChangeEvent();
            ui.searchInput.onEndEdit = new TMP_InputField.SubmitEvent();
            if (ui.searchInput.placeholder is TMP_Text placeholder)
            {
                placeholder.text = "Search deck names...";
                placeholder.fontSize = 23;
            }
            ui.seriesFilter = Dropdown(builder.seriesDropdown, canvas.transform, "Series filter", new[] { "All series" }, new Vector2(-45, 220), 210);
            ui.statusFilter = Dropdown(builder.seriesDropdown, canvas.transform, "Status filter", new[] { "All decks", "Complete", "Incomplete" }, new Vector2(200, 220), 240);
            ui.sortDropdown = Dropdown(builder.seriesDropdown, canvas.transform, "Sort decks", new[] { "Recently updated", "Deck name" }, new Vector2(520, 220), 330);
            ui.refreshButton = Button(canvas.transform, "Refresh", "Refresh", new Vector2(780, 220), new Vector2(120, 54));
            ui.resultText = Label(canvas.transform, "Results", "Your saved decks", new Vector2(-470, 145), new Vector2(600, 32), 20, UAModernTheme.SecondaryText);

            RectTransform scrollRoot = Rect(canvas.transform, "Deck gallery", new Vector2(35, -180), new Vector2(1640, 590));
            Image scrollImage = scrollRoot.gameObject.AddComponent<Image>();
            scrollImage.color = UAModernTheme.Background;
            ScrollRect scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            RectTransform viewport = Rect(scrollRoot, "Viewport", Vector2.zero, Vector2.zero);
            Stretch(viewport);
            viewport.offsetMax = new Vector2(-18, 0);
            viewport.gameObject.AddComponent<RectMask2D>();
            ui.grid = Rect(viewport, "Deck grid", Vector2.zero, Vector2.zero);
            ui.grid.anchorMin = new Vector2(0, 1);
            ui.grid.anchorMax = Vector2.one;
            ui.grid.pivot = new Vector2(.5f, 1);
            ui.grid.sizeDelta = Vector2.zero;
            GridLayoutGroup layout = ui.grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(520, 350);
            layout.spacing = new Vector2(28, 28);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 3;
            layout.padding = new RectOffset(2, 2, 2, 2);
            ContentSizeFitter fitter = ui.grid.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = ui.grid;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 35;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            RectTransform track = Rect(scrollRoot, "Scrollbar Vertical", new Vector2(814, 0), new Vector2(8, 590));
            track.gameObject.AddComponent<Image>().color = UAModernTheme.Panel;
            Scrollbar scrollbar = track.gameObject.AddComponent<Scrollbar>();
            RectTransform handle = Rect(track, "Handle", Vector2.zero, Vector2.zero);
            Stretch(handle);
            handle.gameObject.AddComponent<Image>().color = UAModernTheme.Border;
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handle.GetComponent<Image>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar;
            ui.emptyText = Label(viewport, "Empty state", "Your next deck starts here.\nSelect CREATE NEW DECK to begin.", Vector2.zero, new Vector2(1000, 180), 30, UAModernTheme.SecondaryText);
            ui.emptyText.alignment = TextAlignmentOptions.Center;
            ui.tileTemplate = BuildTile(canvas.transform);
            ui.tileTemplate.gameObject.SetActive(false);
            BuildManagement(ui, canvas.transform);

            new GameObject("Card database", typeof(UACardDatabase));
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            var cameraObject = new GameObject("Main Camera", typeof(Camera));
            cameraObject.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
            cameraObject.GetComponent<Camera>().backgroundColor = UAModernTheme.Background;
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save My Decks scene.");
            EditorSceneManager.CloseScene(source, true);
            Scene menu = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.MainMenuScenePath);
            UAApplicationStyleBuilder.ApplyToScene(menu);
            EditorSceneManager.SaveScene(menu);
            EditorBuildSettings.scenes = CardContentBuildSceneOrder.Paths.Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log("UA_MY_DECKS_BUILT");
        }

        [MenuItem("FYP/UA/Render My Decks Previews")]
        public static void RenderPreviews()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath);
            UAMyDecksUI ui = Find<UAMyDecksUI>(scene);
            UACardDatabase database = Find<UACardDatabase>(scene);
            // Editor rendering uses bundled cover images and never modifies saved decks.
            typeof(UACardDatabase).GetMethod("LoadData", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(database, null);
            typeof(UACardDatabase).GetProperty("Instance").GetSetMethod(true).Invoke(null, new object[] { database });
            ui.Reload();
            foreach (Transform tile in ui.grid)
            {
                Image art = tile.Find("Art frame/Art").GetComponent<Image>();
                art.gameObject.SetActive(true);
                art.sprite = Resources.Load<Sprite>("UA-UI/Hero-079");
            }
            string output = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "tmp/new-ui/my-decks");
            Directory.CreateDirectory(output);
            foreach (int width in new[] { 1920, 1280 })
                UAApplicationStyleBuilder.Render(scene, width, width * 9 / 16, Path.Combine(output, "collection-" + width + ".png"));
            string first = UADeckFileStore.GetAllDeckNames().FirstOrDefault();
            if (first != null)
            {
                ui.OpenDeck(first);
                ui.managementArt.gameObject.SetActive(true);
                ui.managementArt.sprite = Resources.Load<Sprite>("UA-UI/Hero-079");
                UAApplicationStyleBuilder.Render(scene, 1920, 1080, Path.Combine(output, "manage-1920.png"));
            }
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.DeckBuilderScenePath);
            UAApplicationStyleBuilder.Render(SceneManager.GetActiveScene(), 1920, 1080, Path.Combine(output, "builder-1920.png"));
            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log("UA_MY_DECKS_PREVIEWS " + output);
        }

        public static void BuildAndRender()
        {
            Build();
            RenderPreviews();
        }

        public static void StyleDeckBuilder(Scene scene)
        {
            UADeckBuilderUI ui = Find<UADeckBuilderUI>(scene);
            ui.savedDecksDropdown.gameObject.SetActive(false);
            ui.deleteDeckButton.gameObject.SetActive(false);
            Place(ui.deckNameInput.GetComponent<RectTransform>(), new Vector2(710, 280), new Vector2(410, 48));
            Place(ui.saveDeckButton.GetComponent<RectTransform>(), new Vector2(710, -418), new Vector2(410, 48));
            TMP_Text title = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<TMP_Text>(true))
                .FirstOrDefault(text => text.name == "Modern Details Title");
            if (title != null) Place(title.rectTransform, new Vector2(-75, 355), new Vector2(150, 32));
            if (ui.useCoverButton == null)
                ui.useCoverButton = Button(ui.bigCardImage.transform.parent, "Use cover", "Use as cover", new Vector2(85, 355), new Vector2(140, 34));
            UASceneBackButton back = Find<UASceneBackButton>(scene);
            Text label = back.GetComponentInChildren<Text>(true);
            if (label != null) label.text = "< My decks";
            EditorUtility.SetDirty(ui);
        }

        private static Button BuildTile(Transform parent)
        {
            Button tile = Button(parent, "Deck tile template", "", Vector2.zero, new Vector2(520, 350));
            UnityEngine.Object.DestroyImmediate(tile.transform.Find("Label").gameObject);
            Image frame = Panel(tile.transform, "Art frame", new Vector2(0, 52), new Vector2(516, 242), UAModernTheme.Raised);
            frame.gameObject.AddComponent<RectMask2D>();
            TMP_Text fallback = Label(frame.transform, "Fallback", "UNION ARENA", Vector2.zero, new Vector2(450, 100), 58, UAModernTheme.Border);
            fallback.alignment = TextAlignmentOptions.Center;
            Image art = Panel(frame.transform, "Art", new Vector2(0, -373), new Vector2(516, 746), Color.white);
            art.rectTransform.anchorMin = art.rectTransform.anchorMax = new Vector2(.5f, 1);
            art.rectTransform.anchoredPosition = new Vector2(0, -250);
            Label(tile.transform, "Series", "EVA", new Vector2(-160, 145), new Vector2(160, 30), 18, UAModernTheme.PrimaryText);
            TMP_Text title = Label(tile.transform, "Title", "Deck name", new Vector2(0, -84), new Vector2(468, 48), 28, UAModernTheme.PrimaryText);
            title.overflowMode = TextOverflowModes.Ellipsis;
            title.richText = false;
            Label(tile.transform, "Status", "COMPLETE", new Vector2(-160, -139), new Vector2(150, 28), 17, UAModernTheme.Accent);
            Label(tile.transform, "Count", "50 / 50 cards", new Vector2(20, -139), new Vector2(160, 28), 18, UAModernTheme.SecondaryText);
            Label(tile.transform, "Updated", "13 Nov 2026", new Vector2(176, -139), new Vector2(145, 28), 17, UAModernTheme.SecondaryText);
            return tile;
        }

        private static void BuildManagement(UAMyDecksUI ui, Transform parent)
        {
            Image shade = Panel(parent, "Deck management", Vector2.zero, new Vector2(1920, 1080), UAModernTheme.Shade);
            Stretch(shade.rectTransform);
            shade.raycastTarget = true;
            ui.managementPanel = shade.gameObject;
            Image panel = Panel(shade.transform, "Panel", Vector2.zero, new Vector2(1080, 650), UAModernTheme.Panel);
            UAModernTheme.Surface(panel, UAModernTheme.Panel);
            Label(panel.transform, "Fallback", "UNION\nARENA", new Vector2(-300, 0), new Vector2(360, 220), 76, UAModernTheme.Border);
            ui.managementArt = Panel(panel.transform, "Cover", new Vector2(-310, 0), new Vector2(380, 540), Color.white);
            ui.managementArt.preserveAspect = true;
            Label(panel.transform, "Kicker", "MY DECKS / MANAGE DECK", new Vector2(225, 250), new Vector2(500, 36), 20, UAModernTheme.Accent);
            ui.managementTitle = Label(panel.transform, "Deck title", "Deck name", new Vector2(225, 165), new Vector2(500, 130), 48, UAModernTheme.PrimaryText);
            ui.managementTitle.textWrappingMode = TextWrappingModes.Normal;
            ui.managementTitle.richText = false;
            ui.managementDetails = Label(panel.transform, "Deck details", "", new Vector2(225, -30), new Vector2(500, 230), 25, UAModernTheme.SecondaryText);
            ui.managementDetails.textWrappingMode = TextWrappingModes.Normal;
            ui.managementDetails.richText = false;
            ui.editButton = Button(panel.transform, "Edit deck", "EDIT DECK", new Vector2(100, -230), new Vector2(240, 64), true);
            ui.deleteButton = Button(panel.transform, "Delete deck", "DELETE DECK", new Vector2(360, -230), new Vector2(240, 64));
            ui.closeButton = Button(panel.transform, "Close management", "X", new Vector2(495, 280), new Vector2(44, 44));
            ui.managementPanel.SetActive(false);
        }

        private static TMP_Dropdown Dropdown(TMP_Dropdown template, Transform parent, string name, string[] options, Vector2 position, float width)
        {
            TMP_Dropdown dropdown = UnityEngine.Object.Instantiate(template, parent);
            dropdown.name = name;
            dropdown.gameObject.SetActive(true);
            foreach (TMP_Text text in dropdown.GetComponentsInChildren<TMP_Text>(true))
                if (text.transform.parent == dropdown.transform && text != dropdown.captionText)
                    UnityEngine.Object.DestroyImmediate(text.gameObject);
            dropdown.onValueChanged = new TMP_Dropdown.DropdownEvent();
            dropdown.ClearOptions();
            dropdown.AddOptions(options.ToList());
            dropdown.SetValueWithoutNotify(0);
            dropdown.RefreshShownValue();
            dropdown.captionText.fontSize = 23;
            dropdown.itemText.fontSize = 23;
            Toggle item = dropdown.template.GetComponentInChildren<Toggle>(true);
            if (item != null)
            {
                RectTransform itemRect = item.GetComponent<RectTransform>();
                itemRect.sizeDelta = new Vector2(itemRect.sizeDelta.x, 44);
            }
            Place(dropdown.GetComponent<RectTransform>(), position, new Vector2(width, 54));
            return dropdown;
        }

        private static Button Button(Transform parent, string name, string caption, Vector2 position, Vector2 size, bool primary = false)
        {
            Image image = Panel(parent, name, position, size, primary ? UAModernTheme.Accent : UAModernTheme.Raised);
            image.raycastTarget = true;
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            TMP_Text text = Label(image.transform, "Label", caption, Vector2.zero, size - new Vector2(16, 4), 23, UAModernTheme.PrimaryText);
            text.alignment = TextAlignmentOptions.Center;
            UAModernTheme.Button(button, primary);
            return button;
        }

        private static Image Panel(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            RectTransform rect = Rect(parent, name, position, size);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text Label(Transform parent, string name, string copy, Vector2 position, Vector2 size, float fontSize, Color color)
        {
            RectTransform rect = Rect(parent, name, position, size);
            TMP_Text label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = copy;
            label.font = fontSize >= 30 ? UAModernTheme.HeadingFont : UAModernTheme.BodyFont;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = TextAlignmentOptions.Left;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var item = new GameObject(name, typeof(RectTransform));
            item.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)item.transform;
            Place(rect, position, size);
            return rect;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static T Find<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();
    }
}
