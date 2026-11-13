using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FYP.CardContent.Editor;
using FYP.UA.Presentation;
using FYP.UA.Networking;
using FYP.UA.MatchCore;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

namespace FYP.UA.Editor
{
    public static class UAApplicationStyleBuilder
    {
        private const string ResourceFolder = "Assets/Resources/UA-UI";
        private static bool resourcesReady;

        [MenuItem("FYP/UA/Apply Modern Application UI")]
        public static void ApplyAll()
        {
            EnsureResources();
            foreach (string path in CardContentBuildSceneOrder.Paths)
            {
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                ApplyToScene(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Could not save styled scene " + path);
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.MainMenuScenePath);
            Debug.Log("UA_MODERN_UI_APPLIED scenes=" + CardContentBuildSceneOrder.Paths.Count);
        }

        public static void ApplyToScene(Scene scene)
        {
            EnsureResources();
            if (scene.name == "UA My Decks") return;
            foreach (GameObject root in scene.GetRootGameObjects())
                UAModernTheme.ApplyHierarchy(root);
            Font inputFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/SimHei.ttf");
            foreach (InputField input in All<InputField>(scene))
            {
                foreach (Text text in input.GetComponentsInChildren<Text>(true)) text.font = inputFont;
                foreach (Text text in input.GetComponentsInChildren<Text>(true).Where(text => text.transform.parent == input.transform))
                    Stretch(text.rectTransform, new Vector2(12, 6), new Vector2(-12, -6));
            }
            foreach (TMP_Dropdown dropdown in All<TMP_Dropdown>(scene))
            {
                Transform arrow = dropdown.transform.Find("Arrow");
                if (arrow != null && arrow.TryGetComponent(out Image graphic))
                    graphic.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd");
                if (dropdown.captionText != null && string.IsNullOrWhiteSpace(dropdown.captionText.text))
                    dropdown.captionText.text = dropdown.name.IndexOf("Deck", StringComparison.OrdinalIgnoreCase) >= 0 ? "Select a deck" : "All";
            }
            foreach (Camera camera in All<Camera>(scene)) camera.backgroundColor = UAModernTheme.Background;
            foreach (CanvasScaler scaler in All<CanvasScaler>(scene))
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = .5f;
            }
            Canvas canvas = All<Canvas>(scene).FirstOrDefault(item => item.isRootCanvas);
            if (canvas == null) return;
            string sceneName = All<UAMainMenuUI>(scene).Any() ? "UA Main Menu" :
                All<UANetworkBootstrapUI>(scene).Any() ? "UA Network Bootstrap" : scene.name;
            switch (sceneName)
            {
                case "UA Main Menu": MainMenu(scene, canvas); break;
                case "UA Deck Builder Scene": DeckBuilder(scene, canvas); break;
                case "UA My Decks": break;
                case "UA Network Bootstrap": LanLobby(scene, canvas); break;
                case "UA Online Lobby": OnlineLobby(scene, canvas); break;
                case "UA Battle Zone": Battle(scene); break;
                case "UA Settings": Header(canvas, "SETTINGS", "MAKE IT YOURS"); break;
                case "UA Tutorial Bootstrap": Header(canvas, "LEARN TO PLAY", "ONE DECISION AT A TIME"); break;
                default: Header(canvas, "CARD CONTENT", "PREPARING YOUR ARENA"); break;
            }
        }

        public static void EnsureResources()
        {
            if (resourcesReady) return;
            if (!Directory.Exists(ResourceFolder)) throw new InvalidOperationException("Modern UI font resources are missing.");
            AssetDatabase.Refresh();
            CreateFont("Barlow-Regular");
            CreateFont("BarlowCondensed-Bold");
            string roundedPath = ResourceFolder + "/Modern-Rounded.png";
            if (!File.Exists(roundedPath))
            {
                const int size = 32;
                const float radius = 8f;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Max(radius - x - .5f, x + .5f - (size - radius), 0f);
                        float dy = Mathf.Max(radius - y - .5f, y + .5f - (size - radius), 0f);
                        pixels[y * size + x] = new Color(1, 1, 1, Mathf.Clamp01(radius + .5f - Mathf.Sqrt(dx * dx + dy * dy)));
                    }
                texture.SetPixels(pixels);
                texture.Apply();
                File.WriteAllBytes(roundedPath, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(roundedPath);
            }
            ImportSprite(roundedPath, new Vector4(10, 10, 10, 10));
            foreach (string number in new[] { "079", "080", "081" })
                ImportSprite(ResourceFolder + "/Hero-" + number + ".png", Vector4.zero);
            AssetDatabase.SaveAssets();
            resourcesReady = true;
        }

        private static void CreateFont(string name)
        {
            string path = ResourceFolder + "/" + name + " SDF.asset";
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path) != null) return;
            Font source = AssetDatabase.LoadAssetAtPath<Font>(ResourceFolder + "/" + name + ".ttf");
            if (source == null) throw new InvalidOperationException("Missing UI font " + name);
            TMP_FontAsset font = TMP_FontAsset.CreateFontAsset(source, 48, 6, GlyphRenderMode.SDFAA,
                1024, 1024, AtlasPopulationMode.Dynamic, true);
            font.name = name + " SDF";
            TMP_FontAsset fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset");
            font.fallbackFontAssetTable = new List<TMP_FontAsset>();
            if (fallback != null) font.fallbackFontAssetTable.Add(fallback);
            font.TryAddCharacters(string.Concat(Enumerable.Range(32, 95).Select(value => (char)value)));
            AssetDatabase.CreateAsset(font, path);
            AssetDatabase.AddObjectToAsset(font.material, font);
            foreach (Texture2D atlas in font.atlasTextures) AssetDatabase.AddObjectToAsset(atlas, font);
            EditorUtility.SetDirty(font);
        }

        private static void ImportSprite(string path, Vector4 border)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing UI image " + path);
            if (importer.textureType == TextureImporterType.Sprite && importer.spriteBorder == border && !importer.mipmapEnabled) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = border;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        private static void MainMenu(Scene scene, Canvas canvas)
        {
            Header(canvas, "MAIN MENU", "YOUR CARDS. YOUR STRATEGY.");
            RectTransform hero = Find(scene, "Identity");
            Place(hero, Vector2.zero + new Vector2(0, 140), new Vector2(1760, 480));
            UAModernTheme.Surface(hero.GetComponent<Image>(), new Color32(17, 28, 36, 255));
            Text title = hero.Find("Title").GetComponent<Text>();
            title.text = "EVERY CARD.\nA NEW POSSIBILITY.";
            title.font = UAModernTheme.HeadingLegacyFont;
            title.fontSize = 78;
            title.alignment = TextAnchor.MiddleLeft;
            Place(title.rectTransform, new Vector2(-330, 55), new Vector2(960, 210));
            TMP_Text subtitle = hero.Find("Subtitle").GetComponent<TMP_Text>();
            subtitle.text = "Build your deck. Find your opponent.\nBring your favorite characters to the arena.";
            subtitle.fontSize = 25;
            subtitle.alignment = TextAlignmentOptions.Left;
            subtitle.color = UAModernTheme.SecondaryText;
            Place(subtitle.rectTransform, new Vector2(-330, -100), new Vector2(960, 95));
            HeroCard(hero, "Modern Hero Card Left", "080", new Vector2(410, 0), 13);
            HeroCard(hero, "Modern Hero Card Right", "081", new Vector2(680, 0), -13);
            HeroCard(hero, "Modern Hero Card Center", "079", new Vector2(550, 15), 2);

            RectTransform actions = Find(scene, "Actions");
            Place(actions, new Vector2(0, -285), new Vector2(1760, 325));
            UAModernTheme.Surface(actions.GetComponent<Image>(), UAModernTheme.Background);
            Text actionTitle = actions.Find("Menu title").GetComponent<Text>();
            actionTitle.text = "CHOOSE YOUR NEXT MOVE";
            actionTitle.alignment = TextAnchor.MiddleLeft;
            actionTitle.font = UAModernTheme.HeadingLegacyFont;
            actionTitle.fontSize = 30;
            Place(actionTitle.rectTransform, new Vector2(0, 125), new Vector2(1680, 45));
            MenuTile(scene, "Online Battle Button", "Online Battle", "Find your next opponent", -575, true);
            MenuTile(scene, "Deck builder", "My decks", "Manage and build your decks", 0, false);
            MenuTile(scene, "Play", "LAN Battle", "Connect on your local network", 575, false);
            PositionButton(scene, "Tutorial", new Vector2(-590, -120), new Vector2(340, 50), "Learn to play");
            PositionButton(scene, "Settings", new Vector2(0, -120), new Vector2(240, 50), "Settings");
            PositionButton(scene, "Exit", new Vector2(660, -120), new Vector2(180, 50), "Exit");
            RectTransform status = Find(scene, "Status");
            Place(status, new Vector2(0, -175), new Vector2(1500, 36));
        }

        private static void MenuTile(Scene scene, string name, string title, string copy, float x, bool primary)
        {
            RectTransform rect = Find(scene, name) ?? (name == "Play" ? Find(scene, "LAN Battle") : null);
            Button button = rect.GetComponent<Button>();
            Place((RectTransform)button.transform, new Vector2(x, 10), new Vector2(540, 160));
            UAModernTheme.Button(button, primary);
            Text label = button.GetComponentInChildren<Text>(true);
            label.text = title;
            label.font = UAModernTheme.HeadingLegacyFont;
            label.fontSize = 34;
            label.alignment = TextAnchor.MiddleLeft;
            Place(label.rectTransform, new Vector2(0, 19), new Vector2(484, 49));
            TMP_Text description = Label(button.transform, "Modern Description", copy, new Vector2(0, -26), new Vector2(484, 35), 21);
            description.color = primary ? UAModernTheme.Ink : UAModernTheme.SecondaryText;
        }

        private static void HeroCard(Transform parent, string name, string number, Vector2 position, float rotation)
        {
            RectTransform rect = Element(parent, name);
            Place(rect, position, new Vector2(205, 287));
            rect.localRotation = Quaternion.Euler(0, 0, rotation);
            Image image = Get<Image>(rect.gameObject);
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ResourceFolder + "/Hero-" + number + ".png");
            image.color = Color.white;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        private static void DeckBuilder(Scene scene, Canvas canvas)
        {
            foreach (Camera camera in All<Camera>(scene)) camera.clearFlags = CameraClearFlags.SolidColor;
            Header(canvas, "DECK BUILDER", "BUILD YOUR ADVANTAGE");
            Panel(canvas.transform, "Modern Filters", new Vector2(0, 385), new Vector2(1840, 110));
            Panel(canvas.transform, "Modern Library", new Vector2(-50, -70), new Vector2(1000, 780));
            Panel(canvas.transform, "Modern Deck", new Vector2(710, -70), new Vector2(440, 780));
            string[] filters = { "Series DropDown", "CardType DropDown", "Color DropDown", "Energy DropDown", "AP DropDown", "Trigger DropDown", "Traits DropDown" };
            for (int index = 0; index < filters.Length; index++)
            {
                RectTransform rect = Find(scene, filters[index]);
                Place(rect, new Vector2(-786 + index * 262, 365), new Vector2(245, 39));
                foreach (TMP_Text text in rect.GetComponentsInChildren<TMP_Text>(true).Where(text => text.transform.parent == rect && text.name.StartsWith("Text (TMP)", StringComparison.Ordinal)))
                {
                    Place(text.rectTransform, new Vector2(0, 34), new Vector2(245, 26));
                    text.fontSize = 17;
                    text.color = UAModernTheme.SecondaryText;
                    text.alignment = TextAlignmentOptions.Left;
                }
            }
            Place(Find(scene, "SearchInputField"), new Vector2(-135, 280), new Vector2(755, 48));
            PositionButton(scene, "SearchButton", new Vector2(355, 280), new Vector2(135, 48), "Search");
            RectTransform library = Find(scene, "UA Database Scroll View");
            Place(library, new Vector2(-50, -115), new Vector2(950, 680));
            ScrollRect libraryScroll = library.GetComponent<ScrollRect>();
            ConfigureGrid(libraryScroll, 5, new Vector2(158, 222));
            RectTransform deck = Find(scene, "UA Deck Scroll View");
            Place(Find(scene, "SaveDeck DropDown List"), new Vector2(710, 280), new Vector2(410, 48));
            Place(Find(scene, "DeckName"), new Vector2(710, 215), new Vector2(410, 45));
            Place(Find(scene, "Deck Count"), new Vector2(635, 160), new Vector2(240, 38));
            Place(Find(scene, "Deck Count Num"), new Vector2(860, 160), new Vector2(95, 38));
            PositionButton(scene, "Save Button", new Vector2(620, -418), new Vector2(215, 48), "Save deck");
            PositionButton(scene, "DeleteButton", new Vector2(830, -418), new Vector2(145, 48), "Delete");
            RectTransform detail = Find(scene, "CardDetailPanel");
            Place(detail, new Vector2(-750, -70), new Vector2(340, 780));
            Label(detail, "Modern Details Title", "Card details", new Vector2(0, 355), new Vector2(300, 32), 26);
            Image cardArt = detail.Find("BigCardImage").GetComponent<Image>();
            Place(cardArt.rectTransform, new Vector2(0, 130), new Vector2(288, 403));
            cardArt.preserveAspect = true;
            ScrollRect detailScroll = detail.GetComponentsInChildren<ScrollRect>(true).First();
            RectTransform description = detailScroll.GetComponent<RectTransform>();
            Place(description, new Vector2(0, -230), new Vector2(300, 280));
            detailScroll.horizontal = false;
            detailScroll.vertical = true;
            detailScroll.scrollSensitivity = 24;
            VerticalLayoutGroup detailLayout = detailScroll.content.GetComponent<VerticalLayoutGroup>();
            if (detailLayout != null)
            {
                detailLayout.childControlWidth = true;
                detailLayout.childForceExpandWidth = true;
            }
            foreach (TMP_Text text in description.GetComponentsInChildren<TMP_Text>(true))
            {
                text.fontSize = 22;
                text.enableAutoSizing = false;
                text.textWrappingMode = TextWrappingModes.Normal;
                text.margin = new Vector4(10, 8, 10, 8);
            }
            MoveBack(scene);
            UAMyDecksSceneBuilder.StyleDeckBuilder(scene);
            ConfigureDeckList(scene, canvas, deck);
        }

        private static void ConfigureDeckList(Scene scene, Canvas canvas, RectTransform rect)
        {
            UADeckBuilderUI ui = All<UADeckBuilderUI>(scene).Single();
            Place(rect, new Vector2(710, -95), new Vector2(410, 480));
            ScrollRect scroll = rect.GetComponent<ScrollRect>();
            UAModernTheme.Surface(rect.GetComponent<Image>(), UAModernTheme.Panel);
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 30;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            if (scroll.horizontalScrollbar != null) scroll.horizontalScrollbar.gameObject.SetActive(false);
            Stretch(scroll.viewport, Vector2.zero, new Vector2(-16, 0));
            if (scroll.verticalScrollbar != null)
            {
                RectTransform bar = scroll.verticalScrollbar.GetComponent<RectTransform>();
                bar.anchorMin = new Vector2(1, 0);
                bar.anchorMax = Vector2.one;
                bar.pivot = new Vector2(1, .5f);
                bar.anchoredPosition = new Vector2(-2, 0);
                bar.sizeDelta = new Vector2(8, -12);
                scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            }
            GridLayoutGroup oldGrid = scroll.content.GetComponent<GridLayoutGroup>();
            if (oldGrid != null) UnityEngine.Object.DestroyImmediate(oldGrid);
            VerticalLayoutGroup layout = Get<VerticalLayoutGroup>(scroll.content.gameObject);
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.spacing = 8;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            scroll.content.anchorMin = new Vector2(0, 1);
            scroll.content.anchorMax = Vector2.one;
            scroll.content.pivot = new Vector2(.5f, 1);
            scroll.content.anchoredPosition = Vector2.zero;
            scroll.content.sizeDelta = Vector2.zero;
            ContentSizeFitter fitter = Get<ContentSizeFitter>(scroll.content.gameObject);
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform title = Find(scene, "Deck Count");
            Place(title, new Vector2(635, 225), new Vector2(240, 38));
            SetText(title, "Your deck", 26);
            Place(ui.deckCountText.rectTransform, new Vector2(850, 225), new Vector2(120, 38));
            ui.deckCountText.fontSize = 25;
            ui.deckCountText.alignment = TextAlignmentOptions.Right;
            RectTransform track = Element(canvas.transform, "Your deck progress");
            Place(track, new Vector2(710, 192), new Vector2(390, 4));
            Get<Image>(track.gameObject).color = UAModernTheme.Border;
            RectTransform fill = Element(track, "Fill");
            Stretch(fill, Vector2.zero, Vector2.zero);
            fill.anchorMax = new Vector2(0, 1);
            ui.deckProgressFill = Get<Image>(fill.gameObject);
            ui.deckProgressFill.color = UAModernTheme.Accent;
            ui.deckProgressFill.raycastTarget = false;
            ui.deckCompletionText = Label(canvas.transform, "Your deck completion", "Add 50 more cards to complete your deck",
                new Vector2(710, 168), new Vector2(390, 28), 19, true);
            ui.deckBreakdownText = Label(canvas.transform, "Your deck breakdown", "0 Characters  ·  0 Events  ·  0 Fields\nUp to 4 copies of each card.",
                new Vector2(710, -365), new Vector2(390, 44), 18, true);
            ui.deckBreakdownText.textWrappingMode = TextWrappingModes.Normal;
            ui.deckEmptyText = Label(scroll.viewport, "Empty deck", "A blank canvas.\nAdd cards from the library to begin.",
                Vector2.zero, new Vector2(350, 120), 24, true);
            ui.deckEmptyText.alignment = TextAlignmentOptions.Center;
            EditorUtility.SetDirty(ui);
        }

        private static void BuildDeckRowPrefab()
        {
            const string path = "Assets/Prefab/Deck CardPrefab.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                RectTransform rect = root.GetComponent<RectTransform>();
                Place(rect, Vector2.zero, new Vector2(378, 72));
                LayoutElement layout = Get<LayoutElement>(root);
                layout.minHeight = layout.preferredHeight = 72;
                Image background = root.GetComponent<Image>();
                Button button = root.GetComponent<Button>();
                UAModernTheme.Button(button);
                UAModernTheme.Surface(background, UAModernTheme.Panel);
                background.preserveAspect = false;
                RectTransform artRect = Element(root.transform, "Card art");
                Place(artRect, new Vector2(-155, 0), new Vector2(42, 60));
                Image art = Get<Image>(artRect.gameObject);
                art.color = Color.white;
                art.preserveAspect = true;
                art.raycastTarget = false;
                UADeckEntryUI entry = root.GetComponent<UADeckEntryUI>();
                entry.cardImage = art;
                entry.cardNameText = (TextMeshProUGUI)Label(root.transform, "Card name", "Card name", new Vector2(-27, 12), new Vector2(184, 30), 20);
                entry.cardNameText.overflowMode = TextOverflowModes.Ellipsis;
                entry.cardNameText.richText = false;
                entry.cardNumberText = Label(root.transform, "Card number", "EVA-1-079", new Vector2(-27, -15), new Vector2(184, 23), 16, true);
                entry.cardCountText = (TextMeshProUGUI)Label(root.transform, "Quantity", "0", new Vector2(121, 0), new Vector2(28, 34), 22);
                entry.cardCountText.alignment = TextAlignmentOptions.Center;
                entry.decreaseButton = DeckQuantityButton(root.transform, "Decrease quantity", "-", 91);
                entry.increaseButton = DeckQuantityButton(root.transform, "Increase quantity", "+", 151);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Button DeckQuantityButton(Transform parent, string name, string caption, float x)
        {
            RectTransform rect = Element(parent, name);
            Place(rect, new Vector2(x, 0), new Vector2(26, 30));
            Image image = Get<Image>(rect.gameObject);
            Button button = Get<Button>(rect.gameObject);
            button.targetGraphic = image;
            TMP_Text label = Label(rect, "Label", caption, Vector2.zero, new Vector2(26, 30), 22);
            label.alignment = TextAlignmentOptions.Center;
            UAModernTheme.Button(button);
            return button;
        }

        [MenuItem("FYP/UA/Build Your Deck List")]
        public static void BuildDeckList()
        {
            EnsureResources();
            BuildDeckRowPrefab();
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.DeckBuilderScenePath);
            ApplyToScene(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the deck-list layout.");
            AssetDatabase.SaveAssets();
            Debug.Log("UA_DECK_LIST_BUILT");
        }

        public static void BuildDeckListAndRenderPreviews()
        {
            BuildDeckList();
            Scene scene = SceneManager.GetActiveScene();
            PopulatePreviewContent(scene);
            string output = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "tmp/new-ui/deck-list");
            Directory.CreateDirectory(output);
            foreach (int width in new[] { 1920, 1280 })
                Render(scene, width, width * 9 / 16, Path.Combine(output, "your-deck-" + width + ".png"));
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.DeckBuilderScenePath);
            Debug.Log("UA_DECK_LIST_PREVIEWS " + output);
        }

        private static void ConfigureGrid(ScrollRect scroll, int columns, Vector2 cell)
        {
            if (scroll == null || scroll.content == null) return;
            UAModernTheme.Surface(scroll.GetComponent<Image>(), UAModernTheme.Panel);
            scroll.horizontal = false;
            scroll.vertical = true;
            GridLayoutGroup grid = scroll.content.GetComponent<GridLayoutGroup>();
            if (grid != null)
            {
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = columns;
                grid.cellSize = cell;
                grid.spacing = new Vector2(16, 22);
                grid.padding = new RectOffset(12, 12, 12, 12);
                grid.childAlignment = TextAnchor.UpperLeft;
            }
            if (scroll.verticalScrollbar != null)
            {
                RectTransform bar = scroll.verticalScrollbar.GetComponent<RectTransform>();
                bar.anchorMin = new Vector2(1, 0);
                bar.anchorMax = Vector2.one;
                bar.pivot = new Vector2(1, .5f);
                bar.anchoredPosition = new Vector2(-2, 0);
                bar.sizeDelta = new Vector2(8, -12);
            }
        }

        private static void LanLobby(Scene scene, Canvas canvas)
        {
            Header(canvas, "LAN BATTLE", "SAME NETWORK. REAL COMPETITION.");
            RectTransform lobby = Find(scene, "Lobby panel");
            Place(lobby, new Vector2(0, -15), new Vector2(1520, 875));
            SetText(lobby.Find("Title"), "Network lobby", 46);
            Place((RectTransform)lobby.Find("Title"), new Vector2(0, 355), new Vector2(1400, 70));
            Place((RectTransform)lobby.Find("Subtitle"), new Vector2(0, 290), new Vector2(1400, 45));
            Panel(lobby, "Modern Host", new Vector2(-345, -10), new Vector2(620, 470));
            Panel(lobby, "Modern Join", new Vector2(345, -10), new Vector2(620, 470));
            Label(lobby, "Modern Host Title", "HOST A MATCH", new Vector2(-345, 175), new Vector2(550, 45), 32);
            Label(lobby, "Modern Join Title", "JOIN A MATCH", new Vector2(345, 175), new Vector2(550, 45), 32);
            Place(Find(scene, "Deck label"), new Vector2(-350, 85), new Vector2(520, 30));
            Place(All<TMP_Dropdown>(scene).Single().GetComponent<RectTransform>(), new Vector2(-345, 35), new Vector2(520, 55));
            PositionButton(scene, "Host", new Vector2(-345, -105), new Vector2(520, 58), "Create local room");
            Place(Find(scene, "IP label"), new Vector2(280, 85), new Vector2(350, 30));
            Place(Find(scene, "Port label"), new Vector2(540, 85), new Vector2(110, 30));
            Place(Find(scene, "IP address"), new Vector2(265, 35), new Vector2(350, 55));
            Place(Find(scene, "Port"), new Vector2(540, 35), new Vector2(135, 55));
            PositionButton(scene, "Join", new Vector2(345, -105), new Vector2(520, 58), "Connect to host");
            Label(lobby, "Modern Lan Hint", "Choose a saved deck before connecting. Both players use the same room port.", new Vector2(0, -270), new Vector2(1300, 35), 20, true);
            Place(Find(scene, "Room status label"), new Vector2(0, -320), new Vector2(1300, 30));
            Place(Find(scene, "Status"), new Vector2(0, -355), new Vector2(1300, 40));
            PositionButton(scene, "Ready", new Vector2(-160, -410), new Vector2(280, 52), "Ready up");
            PositionButton(scene, "Back", new Vector2(160, -410), new Vector2(280, 52), "Back");
        }

        private static void OnlineLobby(Scene scene, Canvas canvas)
        {
            Header(canvas, "ONLINE BATTLE", "FIND YOUR NEXT OPPONENT");
            RectTransform lobby = Find(scene, "Lobby panel");
            Place(lobby, new Vector2(0, -15), new Vector2(1760, 890));
            Place((RectTransform)lobby.Find("Title"), new Vector2(0, 380), new Vector2(1640, 65));
            SetText(lobby.Find("Title"), "Online lobby", 46);
            RectTransform browsing = Find(scene, "Browsing panel");
            Place(browsing, new Vector2(0, 10), new Vector2(1660, 660));
            Panel(browsing, "Modern Filters", new Vector2(-565, 0), new Vector2(450, 640));
            foreach (string name in new[] { "Player name label", "Deck label", "Room name label" })
            {
                RectTransform rect = Find(scene, name);
                Place(rect, new Vector2(-565, rect.anchoredPosition.y), new Vector2(380, 32));
            }
            foreach (string name in new[] { "Player name", "Room name", "Create room" })
            {
                RectTransform rect = Find(scene, name);
                Place(rect, new Vector2(-565, rect.anchoredPosition.y), new Vector2(380, 54));
            }
            TMP_Dropdown deck = browsing.GetComponentInChildren<TMP_Dropdown>(true);
            Place(deck.GetComponent<RectTransform>(), new Vector2(-565, 90), new Vector2(380, 54));
            RectTransform roomsTitle = Find(scene, "Rooms title");
            Place(roomsTitle, new Vector2(80, 278), new Vector2(740, 48));
            Text title = roomsTitle.GetComponent<Text>();
            title.font = UAModernTheme.LegacyFont; title.fontSize = 24; title.alignment = TextAnchor.MiddleLeft;
            RectTransform viewport = Find(scene, "Room list viewport");
            Place(viewport, new Vector2(250, -20), new Vector2(1080, 428));
            RectTransform tableHeader = Panel(browsing, "Modern Room Table Header", new Vector2(250, 218), new Vector2(1080, 48));
            UAModernTheme.Surface(tableHeader.GetComponent<Image>(), UAModernTheme.Raised);
            Transform template = Find(scene, "Room row template");
            Place((RectTransform)template, Vector2.zero, new Vector2(1080, 64));
            string[] columns = { "Room Name", "Host Name", "Players", "Status", "Region" };
            float[] widths = { 310, 190, 120, 250, 162 };
            float columnLeft = -516;
            for (int index = 0; index < columns.Length; index++)
            {
                RectTransform heading = Find(scene, columns[index] + " heading");
                float center = columnLeft + widths[index] / 2;
                Place(heading, new Vector2(250 + center, 218), new Vector2(widths[index], 40));
                TMP_Text cell = template.Find(columns[index]).GetComponent<TMP_Text>();
                Place(cell.rectTransform, new Vector2(center, 0), new Vector2(widths[index], 40));
                foreach (TMP_Text label in new[] { heading.GetComponent<TMP_Text>(), cell })
                {
                    label.font = UAModernTheme.BodyFont; label.fontSize = 18;
                    label.alignment = index == 2 ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
                    label.margin = new Vector4(0, 0, 16, 0);
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    label.overflowMode = TextOverflowModes.Ellipsis;
                }
                heading.GetComponent<TMP_Text>().color = UAModernTheme.SecondaryText;
                columnLeft += widths[index];
            }
            VerticalLayoutGroup rows = viewport.Find("Room list").GetComponent<VerticalLayoutGroup>();
            rows.padding = new RectOffset(0, 0, 8, 0); rows.spacing = 8;
            TMP_Text empty = viewport.Find("Empty list").GetComponent<TMP_Text>();
            Stretch(empty.rectTransform, new Vector2(24, 24), new Vector2(-24, -24));
            empty.font = UAModernTheme.BodyFont; empty.fontSize = 22; empty.margin = Vector4.zero;
            empty.alignment = TextAlignmentOptions.Center; empty.color = UAModernTheme.SecondaryText;
            RectTransform refresh = Find(scene, "Refresh");
            Place(refresh, new Vector2(705, 278), new Vector2(170, 48));
            TMP_Text refreshLabel = refresh.GetComponentInChildren<TMP_Text>(true);
            Stretch(refreshLabel.rectTransform, new Vector2(12, 6), new Vector2(-12, -6));
            refreshLabel.fontSize = 20; refreshLabel.margin = Vector4.zero;
            MoveBack(scene);
        }

        private static void Battle(Scene scene)
        {
            // Preserve the existing controllers while adapting geometry to the approved web blueprint.
            foreach (UATutorialSpotlight spotlight in All<UATutorialSpotlight>(scene))
            {
                SerializedProperty blockers = new SerializedObject(spotlight).FindProperty("blockers");
                for (int index = 0; index < blockers.arraySize; index++)
                {
                    var blocker = (RectTransform)blockers.GetArrayElementAtIndex(index).objectReferenceValue;
                    Image image = blocker.GetComponent<Image>();
                    image.color = new Color(0, 0, 0, .72f);
                    image.sprite = null;
                    image.type = Image.Type.Simple;
                    blocker.GetComponent<Button>().transition = Selectable.Transition.None;
                    Outline outline = blocker.GetComponent<Outline>();
                    if (outline != null) UnityEngine.Object.DestroyImmediate(outline);
                }
            }
            RectTransform detail = Find(scene, "Left_Detail_Panel");
            if (detail != null)
            {
                Image surface = Get<Image>(detail.gameObject);
                UAModernTheme.Surface(surface, UAModernTheme.Panel);
                surface.raycastTarget = false;
            }
            Sprite cardBack = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/UA-Cards/sleeve/Screenshot 2026-06-08 155226.png");
            foreach (Image slot in All<Image>(scene).Where(image =>
                image.transform.parent != null &&
                (image.transform.parent.name == "FrontLine Panel" || image.transform.parent.name == "EnergyLine Panel")))
                UAModernTheme.Surface(slot, UAModernTheme.Panel);
            foreach (UABattleCardUI card in All<UABattleCardUI>(scene))
                if (card.cardImage != null && card.cardImage.sprite == null)
                {
                    card.cardImage.sprite = cardBack;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(card.cardImage);
                }
            foreach (UABattleDetailPanel info in All<UABattleDetailPanel>(scene))
                if (info.bigCardImage != null && info.bigCardImage.sprite == null) info.bigCardImage.sprite = cardBack;
            foreach (UAAuthoritativeZonePanelUI zone in All<UAAuthoritativeZonePanelUI>(scene))
            {
                foreach (Button button in zone.GetComponentsInChildren<Button>(true)) UAModernTheme.Button(button);
                var bindings = new SerializedObject(zone);
                var removed = (Button)bindings.FindProperty("removeAreaButton").objectReferenceValue;
                TMP_Text label = removed.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(text => text.name == "Label");
                if (label != null)
                {
                    label.text = "Remove area";
                    label.enableAutoSizing = true;
                    label.fontSizeMin = 12;
                    label.fontSizeMax = 20;
                }
            }
            foreach (TMP_Text text in All<TMP_Text>(scene).Where(text => text.name == "Count"))
                text.color = UAModernTheme.Accent;
            foreach (UACollapsiblePanel collapsible in All<UACollapsiblePanel>(scene))
            {
                Transform bar = collapsible.transform.Find("Collapsed Status Bar");
                if (bar != null)
                {
                    UAModernTheme.ApplyHierarchy(bar.gameObject);
                    Transform expand = bar.Find("Expand Button");
                    if (expand != null) expand.GetComponentInChildren<TMP_Text>(true).text = "Restore";
                }
            }
            UABattleStyleBuilder.Apply(scene);
        }

        private static void Header(Canvas canvas, string title, string caption)
        {
            RectTransform header = Panel(canvas.transform, "Modern Header", new Vector2(0, 488), new Vector2(1840, 72));
            header.SetAsLastSibling();
            Label(header, "Modern Brand", "UNION ARENA", new Vector2(-675, 0), new Vector2(420, 45), 32);
            Label(header, "Modern Page", title, new Vector2(0, 0), new Vector2(650, 40), 24);
            Label(header, "Modern Caption", caption, new Vector2(625, 0), new Vector2(490, 40), 17, true);
            foreach (string overlayName in new[] { "Display confirmation overlay", "Creating room overlay" })
            {
                Transform overlay = canvas.transform.Find(overlayName);
                if (overlay != null) overlay.SetAsLastSibling();
            }
        }

        private static void MoveBack(Scene scene)
        {
            RectTransform back = Find(scene, "Back");
            if (back != null && back.GetComponentInParent<Canvas>() != null)
                Place(back, new Vector2(-820, -490), new Vector2(160, 42));
        }

        private static void PositionButton(Scene scene, string name, Vector2 position, Vector2 size, string caption)
        {
            RectTransform rect = Find(scene, name);
            Place(rect, position, size);
            Text legacy = rect.GetComponentInChildren<Text>(true);
            if (legacy != null)
            {
                legacy.text = caption;
                Stretch(legacy.rectTransform, new Vector2(12, 5), new Vector2(-12, -5));
            }
            TMP_Text text = rect.GetComponentInChildren<TMP_Text>(true);
            if (text != null) text.text = caption;
        }

        private static RectTransform Panel(Transform parent, string name, Vector2 position, Vector2 size)
        {
            RectTransform rect = Element(parent, name);
            Place(rect, position, size);
            Image image = Get<Image>(rect.gameObject);
            UAModernTheme.Surface(image, UAModernTheme.Panel);
            image.raycastTarget = false;
            rect.SetAsFirstSibling();
            return rect;
        }

        private static TMP_Text Label(Transform parent, string name, string copy, Vector2 position, Vector2 size, float fontSize, bool muted = false)
        {
            RectTransform rect = Element(parent, name);
            Place(rect, position, size);
            TMP_Text label = Get<TextMeshProUGUI>(rect.gameObject);
            label.font = fontSize >= 30 ? UAModernTheme.HeadingFont : UAModernTheme.BodyFont;
            label.fontSize = fontSize;
            label.text = copy;
            label.color = muted ? UAModernTheme.SecondaryText : UAModernTheme.PrimaryText;
            label.alignment = TextAlignmentOptions.Left;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return label;
        }

        private static void SetText(Transform transform, string copy, int size)
        {
            if (transform.TryGetComponent(out Text text)) { text.text = copy; text.fontSize = size; }
            if (transform.TryGetComponent(out TMP_Text tmp)) { tmp.text = copy; tmp.fontSize = size; }
        }

        private static RectTransform Element(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return (RectTransform)existing;
            var item = new GameObject(name, typeof(RectTransform));
            item.transform.SetParent(parent, false);
            return (RectTransform)item.transform;
        }

        private static RectTransform Find(Scene scene, string name) => All<RectTransform>(scene).FirstOrDefault(rect => rect.name == name);
        private static IEnumerable<T> All<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
        private static T Get<T>(GameObject root) where T : Component => root.GetComponent<T>() ?? root.AddComponent<T>();

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            if (rect == null) throw new InvalidOperationException("A required authored UI object is missing.");
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = min;
            rect.offsetMax = max;
        }

        [MenuItem("FYP/UA/Render Modern UI Previews")]
        public static void RenderPreviews()
        {
            string output = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "tmp/new-ui/previews");
            Directory.CreateDirectory(output);
            foreach (string path in CardContentBuildSceneOrder.Paths)
            {
                Scene scene = EditorSceneManager.OpenScene(path);
                PopulatePreviewContent(scene);
                Render(scene, 1920, 1080, Path.Combine(output, scene.name + "-1920.png"));
                Render(scene, 1280, 720, Path.Combine(output, scene.name + "-1280.png"));
            }
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.MainMenuScenePath);
            Debug.Log("UA_MODERN_UI_PREVIEWS " + output);
        }

        private static void PopulatePreviewContent(Scene scene)
        {
            UADeckBuilderUI deck = All<UADeckBuilderUI>(scene).FirstOrDefault();
            if (deck != null)
            {
                for (int index = 0; index < 15; index++)
                {
                    GameObject item = UnityEngine.Object.Instantiate(deck.cardPrefab, deck.libraryContentParent);
                    UACardUI card = item.GetComponent<UACardUI>();
                    card.CardArtImage.sprite = PreviewArt(index);
                    card.CardArtImage.color = Color.white;
                }
                var templates = Newtonsoft.Json.JsonConvert.DeserializeObject<List<UACardTemplate>>(
                    Resources.Load<TextAsset>("UA-Cards/ua_cards_unity").text);
                UACardTranslationCatalog.Reload(templates);
                var byId = templates.GroupBy(card => card.CardId).ToDictionary(group => group.Key, group => group.First());
                var sample = Newtonsoft.Json.JsonConvert.DeserializeObject<DeckSaveData>(Resources.Load<TextAsset>("ReportEvaRedDeck").text);
                sample.CardIds.RemoveRange(sample.CardIds.Count - 3, 3);
                int rowIndex = 0;
                foreach (var copies in sample.CardIds.GroupBy(id => id))
                {
                    GameObject item = UnityEngine.Object.Instantiate(deck.deckCardPrefab, deck.deckContentParent);
                    UADeckEntryUI card = item.GetComponent<UADeckEntryUI>();
                    Image art = card.cardImage;
                    card.cardImage = null;
                    card.Setup(byId[copies.Key], copies.Count(), deck);
                    card.cardImage = art;
                    art.sprite = PreviewArt(rowIndex++);
                    art.color = Color.white;
                }
                deck.deckNameInput.SetTextWithoutNotify("EVA Red");
                deck.deckCountText.text = "47 / 50";
                deck.deckCountText.color = new Color32(225, 195, 123, 255);
                if (deck.deckProgressFill != null) deck.deckProgressFill.rectTransform.anchorMax = new Vector2(.94f, 1);
                if (deck.deckCompletionText != null) deck.deckCompletionText.text = "Add 3 more cards to complete your deck";
                if (deck.deckBreakdownText != null)
                {
                    int characters = sample.CardIds.Count(id => byId[id].CardType == "キャラクター");
                    int events = sample.CardIds.Count(id => byId[id].CardType == "イベント");
                    int fields = sample.CardIds.Count(id => byId[id].CardType == "フィールド");
                    deck.deckBreakdownText.text = $"{characters} Characters  ·  {events} Events  ·  {fields} Fields\nUp to 4 copies of each card.";
                }
                if (deck.deckEmptyText != null) deck.deckEmptyText.gameObject.SetActive(false);
                deck.cardEffectText.text = "<b>Card details</b>\nSelect a card to inspect its artwork, energy requirements, battle points, and complete effects. Long effect text wraps within this panel and can be scrolled.";
                deck.bigCardImage.sprite = PreviewArt(0);
                deck.bigCardImage.color = Color.white;
            }
            UAOnlineLobbyUI lobby = All<UAOnlineLobbyUI>(scene).FirstOrDefault();
            if (lobby != null)
                lobby.RenderRooms(new[]
                {
                    new UAOnlineRoomInfo("preview-1", "Casual games", "Shinji", 1, 2, UAOnlineRoomStatus.WaitingForPlayer, "Asia", null, DateTimeOffset.UtcNow),
                    new UAOnlineRoomInfo("preview-2", "EVA deck testing", "Asuka", 1, 2, UAOnlineRoomStatus.WaitingForPlayer, "Asia", null, DateTimeOffset.UtcNow),
                    new UAOnlineRoomInfo("preview-3", "One more match", "Rei", 2, 2, UAOnlineRoomStatus.InMatch, "Asia", null, DateTimeOffset.UtcNow)
                });
        }

        private static Sprite PreviewArt(int index) => AssetDatabase.LoadAssetAtPath<Sprite>(ResourceFolder + "/Hero-" + new[] { "079", "080", "081" }[index % 3] + ".png");

        public static void ApplyAndRenderPreviews()
        {
            ApplyAll();
            RenderPreviews();
        }

        [MenuItem("FYP/UA/Render Opening Duel Previews")]
        public static void RenderOpeningDuelPreviews()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            Canvas canvas = All<Canvas>(scene).First(item => item.isRootCanvas);
            UABattlePresenter presenter = All<UABattlePresenter>(scene).Single();
            typeof(UABattlePresenter).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(presenter, null);
            UAInputCommandAdapter adapter = All<UAInputCommandAdapter>(scene).First();
            adapter.Configure(_ => { }, 0);
            adapter.SetInputEnabled(true);
            var definition = new CardDefinition("preview-rps", CardType.Character, 3000, 0,
                EnergyRequirement.None, EnergyRequirement.None, "-", "-", TriggerKind.Draw,
                string.Empty, Array.Empty<Keyword>(), "Opening preview", null, 0, 1);
            var deck = new EvaRedDeckDefinition(Enumerable.Repeat(definition.CardId, 50).ToArray(),
                new Dictionary<string, CardDefinition> { [definition.CardId] = definition }, "opening-preview");
            MatchState state = MatchSetupEngine.CreateForNetwork("opening-preview", deck, deck, 77);
            string output = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "tmp/new-ui/opening-duel");
            Directory.CreateDirectory(output);
            void capture(string name, int seat = 0)
            {
                PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(state, new PlayerId(seat));
                presenter.ConfigureLocalPlayer(new PlayerId(seat));
                presenter.ApplyRecoverySnapshot(snapshot);
                foreach (int width in new[] { 1920, 1280 })
                    Render(scene, width, width * 9 / 16, Path.Combine(output, name + "-" + width + ".png"));
            }
            void submit(int seat, MatchCommand command)
            {
                CommandResult result = new MatchCommandProcessor().Process(state, new PlayerId(seat),
                    new MatchCommandEnvelope(state.MatchId, Guid.NewGuid().ToString("N"), state.Revision, command));
                if (!result.Accepted) throw new InvalidOperationException("Opening preview command failed: " + result.Reason);
            }
            capture("choose");
            submit(0, new SubmitRpsChoiceCommand(1, RpsChoice.Rock));
            capture("locked");
            submit(1, new SubmitRpsChoiceCommand(1, RpsChoice.Rock));
            capture("tie");
            submit(0, new SubmitRpsChoiceCommand(2, RpsChoice.Rock));
            submit(1, new SubmitRpsChoiceCommand(2, RpsChoice.Scissors));
            capture("winner");
            capture("loser", 1);
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            Debug.Log("UA_OPENING_DUEL_PREVIEWS " + output);
        }

        [MenuItem("FYP/UA/Render Settings Dropdown Previews")]
        public static void RenderSettingsDropdownPreviews()
        {
            UASettingsSceneBuilder.Build();
            string output = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "tmp/new-ui/settings-dropdowns");
            Directory.CreateDirectory(output);
            foreach (string name in new[] { "Card language dropdown", "Display mode dropdown", "Resolution dropdown" })
                foreach (int width in new[] { 1920, 1280 })
                {
                    Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.SettingsScenePath);
                    TMP_Dropdown dropdown = All<TMP_Dropdown>(scene).Single(item => item.name == name);
                    dropdown.SetValueWithoutNotify(dropdown.options.Count - 1);
                    // Initialize TMP's tween runner before opening the actual popup outside Play Mode.
                    dropdown.SendMessage("Start");
                    Canvas.ForceUpdateCanvases();
                    dropdown.Show();
                    Transform popup = dropdown.transform.Find("Dropdown List");
                    if (popup == null) throw new InvalidOperationException("Settings dropdown did not open: " + name);
                    popup.GetComponent<CanvasGroup>().alpha = 1;
                    Render(scene, width, width * 9 / 16, Path.Combine(output, name.Replace(" dropdown", "").Replace(' ', '-') + "-" + width + ".png"));
                    Toggle[] rows = popup.GetComponentsInChildren<Toggle>().Where(row => row.gameObject.activeInHierarchy).ToArray();
                    if (rows.Length != dropdown.options.Count)
                        throw new InvalidOperationException("Settings dropdown is missing options: " + name);
                    foreach (Toggle row in rows)
                    {
                        TMP_Text text = row.GetComponentInChildren<TMP_Text>();
                        if (text.rectTransform.rect.height < text.preferredHeight)
                            throw new InvalidOperationException("Settings option text exceeds its row: " + name);
                    }
                    UnityEngine.Object.DestroyImmediate(popup.gameObject);
                    Transform blocker = dropdown.GetComponentInParent<Canvas>().rootCanvas.transform.Find("Blocker");
                    if (blocker != null) UnityEngine.Object.DestroyImmediate(blocker.gameObject);
                }
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.SettingsScenePath);
            Debug.Log("UA_SETTINGS_DROPDOWN_PREVIEWS " + output);
        }

        [MenuItem("FYP/UA/Render Deck Builder Previews")]
        public static void RenderDeckBuilderPreviews()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.DeckBuilderScenePath);
            ApplyToScene(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Deck Builder layout.");
            string output = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "tmp/new-ui/deck-readability");
            Directory.CreateDirectory(output);
            PopulatePreviewContent(scene);
            UADeckBuilderUI deck = All<UADeckBuilderUI>(scene).Single();
            deck.cardEffectText.text = "<b>Evangelion Unit-01</b>\nBP: 4000\nEnergy Requirement: 4 Red\nAP Cost: 1\n\n"
                + "<b>[Effect]</b>\nWhen played, choose one of your characters. That character gains BP +1000 until the end of this turn.\n\n"
                + "You may move this character to the front line. If you do, draw one card, then place one card from your hand into your sideline.\n\n"
                + "<b>[Trigger]</b>\nChoose one character from your sideline and return it to your hand.";
            ScrollRect details = deck.cardEffectText.GetComponentInParent<ScrollRect>();
            foreach (int width in new[] { 1920, 1280 })
            {
                details.verticalNormalizedPosition = 1;
                Render(scene, width, width * 9 / 16, Path.Combine(output, "deck-" + width + ".png"));
                details.verticalNormalizedPosition = 0;
                Render(scene, width, width * 9 / 16, Path.Combine(output, "deck-scrolled-" + width + ".png"));
            }
            if (details.content.rect.height <= details.viewport.rect.height)
                throw new InvalidOperationException("Long card details must overflow into the vertical scroll area.");
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.DeckBuilderScenePath);
            Debug.Log("UA_DECK_READABILITY_PREVIEWS " + output);
        }

        [MenuItem("FYP/UA/Render Online Lobby Previews")]
        public static void RenderOnlineLobbyPreviews()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.OnlineLobbyScenePath);
            ApplyToScene(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Online Lobby layout.");
            string output = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "tmp/new-ui/online-layout");
            Directory.CreateDirectory(output);
            All<UAOnlineLobbyUI>(scene).Single().RenderRooms(Array.Empty<UAOnlineRoomInfo>());
            foreach (int width in new[] { 1920, 1280 })
                Render(scene, width, width * 9 / 16, Path.Combine(output, "online-empty-" + width + ".png"));
            PopulatePreviewContent(scene);
            foreach (int width in new[] { 1920, 1280 })
                Render(scene, width, width * 9 / 16, Path.Combine(output, "online-rooms-" + width + ".png"));
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.OnlineLobbyScenePath);
            Debug.Log("UA_ONLINE_LAYOUT_PREVIEWS " + output);
        }

        [MenuItem("FYP/UA/Render Web Battle Previews")]
        public static void RenderBattlePreviews()
        {
            UABattleStyleBuilder.ApplyBattleOnly();
            Scene scene = SceneManager.GetActiveScene();
            string output = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "tmp/new-ui/battle-blueprint");
            Directory.CreateDirectory(output);
            UABattleStyleBuilder.PopulatePreview(scene);
            foreach (int width in new[] { 1920, 1280 })
                Render(scene, width, width * 9 / 16, Path.Combine(output, "battle-" + width + ".png"));
            UACardSelectionModalUI modal = All<UACardSelectionModalUI>(scene).Single(item => item.name == "SelectionModalUI");
            modal.OpenAuthoritative(new UAEffectCardSelectionRequest("preview", "Choose cards", 2, 2, true, true,
                Enumerable.Range(0, 6).Select(index => new UAEffectCardCandidate("preview-" + index, null, "Preview card")),
                "Select two cards. Minimize to inspect the field, then restore to continue."), _ => { }, () => { });
            int cardIndex = 0;
            foreach (UACardSelectionOptionUI option in modal.GetComponentsInChildren<UACardSelectionOptionUI>(true))
            {
                Image art = (Image)new SerializedObject(option).FindProperty("cardImage").objectReferenceValue;
                art.sprite = PreviewArt(cardIndex++); art.color = Color.white;
            }
            modal.GetComponentsInChildren<UACardSelectionOptionUI>(true).First().GetComponent<Button>().onClick.Invoke();
            foreach (int width in new[] { 1920, 1280 })
                Render(scene, width, width * 9 / 16, Path.Combine(output, "selection-" + width + ".png"));
            modal.GetComponent<UACollapsiblePanel>().Collapse();
            foreach (int width in new[] { 1920, 1280 })
                Render(scene, width, width * 9 / 16, Path.Combine(output, "minimized-" + width + ".png"));
            modal.GetComponent<UACollapsiblePanel>().EndOperation();
            modal.gameObject.SetActive(false);
            UAOptionSelectionModalUI options = All<UAOptionSelectionModalUI>(scene).Single();
            options.Open(new UAEffectOptionSelectionRequest("Resolve an effect", new[] {
                new UAEffectOptionSelectionItem("buff", "Give one of your characters BP +1000 this turn."),
                new UAEffectOptionSelectionItem("move", "Move one of your characters to another line.") }, true), _ => { }, () => { });
            foreach (int width in new[] { 1920, 1280 })
                Render(scene, width, width * 9 / 16, Path.Combine(output, "effect-" + width + ".png"));
            options.GetComponent<UACollapsiblePanel>().EndOperation();
            options.gameObject.SetActive(false);
            UAReadOnlyCardInspector inspector = All<UAReadOnlyCardInspector>(scene).Single();
            inspector.OpenDefinitions("preview-opponent-sideline", "Opponent sideline", new[] { "preview-1", "preview-2", "preview-3" });
            var viewer = (UACardSelectionModalUI)new SerializedObject(inspector).FindProperty("viewerModal").objectReferenceValue;
            cardIndex = 0;
            foreach (UACardSelectionOptionUI option in viewer.GetComponentsInChildren<UACardSelectionOptionUI>(true))
            {
                Image art = (Image)new SerializedObject(option).FindProperty("cardImage").objectReferenceValue;
                art.sprite = PreviewArt(cardIndex++); art.color = Color.white;
            }
            foreach (int width in new[] { 1920, 1280 })
                Render(scene, width, width * 9 / 16, Path.Combine(output, "public-zone-" + width + ".png"));
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            Debug.Log("UA_WEB_BATTLE_PREVIEWS " + output);
        }

        internal static void Render(Scene scene, int width, int height, string output)
        {
            var cameraRoot = new GameObject("Modern UI preview camera", typeof(Camera));
            Camera camera = cameraRoot.GetComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5;
            camera.transform.position = new Vector3(0, 0, -20);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = UAModernTheme.Background;
            camera.aspect = (float)width / height;
            var target = new RenderTexture(width, height, 24);
            camera.targetTexture = target;
            Canvas[] canvases = All<Canvas>(scene).Where(canvas => canvas.isRootCanvas).ToArray();
            var modes = canvases.Select(canvas => canvas.renderMode).ToArray();
            var cameras = canvases.Select(canvas => canvas.worldCamera).ToArray();
            for (int i = 0; i < canvases.Length; i++)
            {
                canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                canvases[i].worldCamera = camera;
                canvases[i].planeDistance = 10;
            }
            Canvas.ForceUpdateCanvases();
            foreach (Canvas canvas in canvases)
            {
                CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
                if (scaler != null) scaler.SendMessage("Update", SendMessageOptions.DontRequireReceiver);
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
            }
            foreach (TMP_Text text in All<TMP_Text>(scene).Where(text => text.gameObject.activeInHierarchy)) text.ForceMeshUpdate();
            Canvas.ForceUpdateCanvases();
            foreach (ScrollRect scroll in All<ScrollRect>(scene).Where(scroll => scroll.gameObject.activeInHierarchy))
            {
                if (scroll.content != null) LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                scroll.Rebuild(CanvasUpdate.PostLayout);
            }
            Canvas.ForceUpdateCanvases();
            var request = new RenderPipeline.StandardRequest { destination = target };
            if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
            else camera.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(output, image.EncodeToPNG());
            RenderTexture.active = previous;
            for (int i = 0; i < canvases.Length; i++)
            {
                canvases[i].renderMode = modes[i];
                canvases[i].worldCamera = cameras[i];
            }
            camera.targetTexture = null;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(image);
            UnityEngine.Object.DestroyImmediate(cameraRoot);
        }
    }
}
