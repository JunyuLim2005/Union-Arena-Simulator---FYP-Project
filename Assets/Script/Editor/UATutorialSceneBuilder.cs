using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using FYP.CardContent.Editor;
using FYP.CardContent;
using FYP.UA.MatchCore;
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
    public static class UATutorialSceneBuilder
    {
        private static readonly Color PanelColor = new Color(.063f, .094f, .153f, 1);
        private static TMP_FontAsset Font => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset") ??
            throw new InvalidOperationException("Tutorial UI font is missing.");

        [MenuItem("FYP/UA/Build Tutorial Scene")]
        public static void Build()
        {
            // Reuse the menu authoring contract, including its six navigation bindings.
            Scene menuScene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.MainMenuScenePath);
            UAMainMenuUI menu = Single<UAMainMenuUI>(menuScene);
            if (new SerializedObject(menu).FindProperty("tutorialButton").objectReferenceValue == null)
                UAMainMenuSceneBuilder.Build();
            BuildBootstrap();
            BuildBattleOverlay();
            // Unity can resolve a formerly missing scene in memory while retaining a zero GUID on disk.
            EditorBuildSettings.scenes = Array.Empty<EditorBuildSettingsScene>();
            EditorBuildSettings.scenes = CardContentBuildSceneOrder.Paths
                .Select(path => new EditorBuildSettingsScene(path, true)).ToArray();
            AssetDatabase.SaveAssets();
        }

        public static void BuildTwiceAndValidate()
        {
            Build();
            string[] paths = { CardContentBuildSceneOrder.TutorialBootstrapScenePath,
                CardContentBuildSceneOrder.MainMenuScenePath, CardContentBuildSceneOrder.BattleScenePath,
                "ProjectSettings/EditorBuildSettings.asset" };
            byte[][] first = paths.Select(File.ReadAllBytes).ToArray();
            Build();
            for (int i = 0; i < paths.Length; i++)
            {
                byte[] second = File.ReadAllBytes(paths[i]);
                using (SHA256 sha = SHA256.Create())
                    Debug.Log("Tutorial build SHA256 " + paths[i] + " first=" +
                        BitConverter.ToString(sha.ComputeHash(first[i])).Replace("-", "") + " second=" +
                        BitConverter.ToString(sha.ComputeHash(second)).Replace("-", ""));
                if (!first[i].SequenceEqual(second))
                    throw new InvalidOperationException("Repeated Tutorial build changed YAML: " + paths[i]);
            }
            UANetworkBuildVerifier.ValidateBuildScenePaths(EditorBuildSettings.scenes.Select(scene => scene.path));
            UANetworkBuildVerifier.ValidateTutorialBootstrapRoots(EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.TutorialBootstrapScenePath).GetRootGameObjects());
            UANetworkBuildVerifier.ValidateTutorialBattleRoots(EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.BattleScenePath).GetRootGameObjects());
            Debug.Log("UA Tutorial repeated build and validation passed.");
        }

        private static void BuildBootstrap()
        {
            string path = CardContentBuildSceneOrder.TutorialBootstrapScenePath;
            Scene scene = File.Exists(path) ? EditorSceneManager.OpenScene(path) :
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject canvasObject = Root(scene, "Canvas", typeof(RectTransform));
            Canvas canvas = Get<Canvas>(canvasObject);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Get<GraphicRaycaster>(canvasObject);
            CanvasScaler scaler = Get<CanvasScaler>(canvasObject);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;
            RectTransform background = Panel(canvas.transform, "Background", new Color(.035f, .051f, .086f, 1), Vector2.zero, Vector2.zero);
            Stretch(background);
            RectTransform panel = Panel(background, "Tutorial panel", PanelColor, Vector2.zero, new Vector2(920, 460));
            TMP_Text title = Label(panel, "Title", UATutorialBootstrapUI.PreparingTitle, 42, new Vector2(0, 115), new Vector2(800, 70));
            TMP_Text message = Label(panel, "Message", UATutorialBootstrapUI.PreparingMessage, 24, new Vector2(0, 15), new Vector2(800, 100));
            Button back = Button(panel, "Back", UATutorialBootstrapUI.BackLabel, new Vector2(0, -135), new Vector2(300, 58));
            UATutorialBootstrapUI ui = Get<UATutorialBootstrapUI>(canvasObject);
            Bind(ui, "titleText", title, "messageText", message, "backButton", back,
                "backLabel", back.GetComponentInChildren<TMP_Text>(true));
            UACardDatabase database = Get<UACardDatabase>(Root(scene, "UA Card Database"));
            UATutorialBootstrapRuntimeOwner owner = Get<UATutorialBootstrapRuntimeOwner>(Root(scene, "UA Tutorial Runtime"));
            Bind(owner, "evaRedDeckJson", AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Decks/UA/Eva Red.json"),
                "restrictionSnapshot", AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Resources/UA-Rules/card_usage_restrictions_jp.json"),
                "cardDatabase", database, "bootstrapUI", ui);
            Get<StandaloneInputModule>(Root(scene, "EventSystem", typeof(EventSystem)));
            Save(scene, path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        private static void BuildBattleOverlay()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            Canvas canvas = Single<Canvas>(scene);
            UABattlePresenter presenter = Single<UABattlePresenter>(scene);
            RectTransform root = Rect(canvas.transform, "Tutorial Overlay", Vector2.zero, Vector2.zero);
            root.gameObject.SetActive(false);
            Stretch(root);
            root.SetAsLastSibling();
            var spotlight = Get<UATutorialSpotlight>(root.gameObject);
            var overlay = Get<UATutorialOverlayUI>(root.gameObject);
            var resolver = Get<UATutorialTargetResolver>(root.gameObject);
            RectTransform anatomyCard = Panel(root, "Card anatomy", Color.white, new Vector2(260, 0), new Vector2(430, 600));
            anatomyCard.SetAsFirstSibling();
            Image anatomyImage = anatomyCard.GetComponent<Image>();
            anatomyImage.preserveAspect = true;
            Get<CardArtBinder>(anatomyCard.gameObject);
            anatomyCard.gameObject.SetActive(false);
            // Normalized regions follow the printed layout of EVA-1-084C (600 x 838).
            string[] partNames = { "Required energy", "AP cost", "Card name", "Card effect", "Trigger" };
            Rect[] regions = {
                new Rect(.055f, .88f, .12f, .075f), new Rect(.05f, .845f, .135f, .045f),
                new Rect(.18f, .885f, .75f, .065f), new Rect(.065f, .18f, .87f, .23f),
                new Rect(.065f, .105f, .87f, .04f)
            };
            var anatomyParts = new RectTransform[partNames.Length];
            for (int i = 0; i < partNames.Length; i++)
            {
                RectTransform part = Rect(anatomyCard, partNames[i], Vector2.zero, Vector2.zero);
                part.anchorMin = regions[i].min;
                part.anchorMax = regions[i].max;
                part.offsetMin = part.offsetMax = Vector2.zero;
                anatomyParts[i] = part;
            }
            var blockers = new RectTransform[4];
            string[] sides = { "Left", "Right", "Top", "Bottom" };
            for (int i = 0; i < blockers.Length; i++)
            {
                blockers[i] = Panel(root, sides[i] + " blocker", new Color(0, 0, 0, .72f), Vector2.zero, Vector2.zero);
                blockers[i].GetComponent<Image>().raycastTarget = true;
                Get<Button>(blockers[i].gameObject).transition = Selectable.Transition.None;
            }
            RectTransform border = Panel(root, "Focus border", Color.clear, Vector2.zero, new Vector2(200, 100));
            for (int i = 0; i < sides.Length; i++)
            {
                RectTransform edge = Panel(border, sides[i], new Color(.96f, .73f, .25f, 1), Vector2.zero, Vector2.zero);
                edge.anchorMin = i == 1 ? Vector2.right : i == 2 ? Vector2.up : Vector2.zero;
                edge.anchorMax = i == 0 ? Vector2.up : i == 3 ? Vector2.right : Vector2.one;
                edge.sizeDelta = i < 2 ? new Vector2(3, 0) : new Vector2(0, 3);
            }
            border.gameObject.SetActive(false);
            RectTransform coach = Panel(root, "Coach card", PanelColor, new Vector2(-680, 180), new Vector2(500, 620));
            var initial = new UATutorialDirector().View;
            TMP_Text progress = Label(coach, "Progress", "Card basics 1 / 5", 20, new Vector2(0, 270), new Vector2(440, 35));
            TMP_Text title = Label(coach, "Title", initial.Title, 30, new Vector2(0, 220), new Vector2(440, 60));
            TMP_Text body = Label(coach, "Body", initial.Body, 18, Vector2.zero, new Vector2(440, 370));
            body.alignment = TextAlignmentOptions.TopLeft;
            TMP_Text hint = Label(coach, "Hint", initial.Hint, 19, new Vector2(0, -185), new Vector2(440, 40));
            TMP_Text feedback = Label(coach, "Feedback", "", 19, new Vector2(0, -220), new Vector2(440, 30));
            RectTransform triggerCards = Rect(coach, "Trigger cards", new Vector2(0, -65), new Vector2(440, 200));
            RectTransform source = Rect(triggerCards, "Trigger source", new Vector2(-110, 0), new Vector2(210, 200));
            Image sourceImage = Panel(source, "Card art", Color.white, new Vector2(0, 20), new Vector2(100, 140)).GetComponent<Image>();
            sourceImage.preserveAspect = true;
            Get<CardArtBinder>(sourceImage.gameObject);
            Label(source, "Caption", "Source · Misato Katsuragi\nUA44BT/EVA-1-084C\n[Draw] Draw 1 card.", 14, new Vector2(0, -83), new Vector2(210, 66));
            RectTransform drawn = Rect(triggerCards, "Drawn card", new Vector2(110, 0), new Vector2(210, 200));
            Image drawnImage = Panel(drawn, "Card art", Color.white, new Vector2(0, 20), new Vector2(100, 140)).GetComponent<Image>();
            drawnImage.preserveAspect = true;
            Get<CardArtBinder>(drawnImage.gameObject);
            Label(drawn, "Caption", "Drawn card\nUA44BT/EVA-1-074U", 14, new Vector2(0, -83), new Vector2(210, 66));
            triggerCards.gameObject.SetActive(false);
            hint.gameObject.SetActive(false);
            Button next = Button(coach, "Continue", "Continue", new Vector2(0, -275), new Vector2(440, 48));
            RectTransform pause = Rect(coach, "Pause modal", Vector2.zero, coach.sizeDelta);
            RectTransform recovery = Rect(coach, "Recovery controls", Vector2.zero, coach.sizeDelta);
            RectTransform summary = Rect(coach, "Summary modal", Vector2.zero, coach.sizeDelta);
            RectTransform actions = Rect(coach, "Modal actions", Vector2.zero, coach.sizeDelta);
            Button resume = Button(pause, "Resume", "Resume", new Vector2(-112, -232), new Vector2(216, 44));
            Button retry = Button(recovery, "Retry Step", "Retry Step", new Vector2(-112, -232), new Vector2(216, 44));
            Button playAgain = Button(summary, "Play Again", "Play Again", new Vector2(0, -232), new Vector2(440, 44));
            Button restart = Button(actions, "Restart Tutorial", "Restart Tutorial", new Vector2(112, -232), new Vector2(216, 44));
            Button exit = Button(actions, "Exit to Main Menu", "Exit to Main Menu", new Vector2(0, -282), new Vector2(440, 44));
            foreach (Button button in new[] { resume, retry, playAgain, restart, exit }) button.gameObject.SetActive(false);
            Bind(overlay, "spotlight", spotlight, "coach", coach, "progress", progress,
                "title", title, "body", body, "hint", hint, "feedback", feedback,
                "continueButton", next, "resume", resume, "retry", retry, "restart", restart, "exit", exit, "playAgain", playAgain);
            Bind(overlay, "triggerCards", triggerCards, "triggerSourceImage", sourceImage,
                "drawnCardImage", drawnImage, "anatomyCardImage", anatomyImage, "definitionArtResolverProvider",
                new SerializedObject(presenter).FindProperty("definitionArtResolverProvider").objectReferenceValue);
            Bind(spotlight, "border", border);
            var state = new SerializedObject(spotlight);
            SerializedProperty array = state.FindProperty("blockers");
            array.arraySize = 4;
            for (int i = 0; i < 4; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = blockers[i];
            state.ApplyModifiedPropertiesWithoutUndo();
            Bind(resolver, "anatomyCard", anatomyCard);
            var resolverState = new SerializedObject(resolver);
            SerializedProperty parts = resolverState.FindProperty("anatomyParts");
            parts.arraySize = anatomyParts.Length;
            for (int i = 0; i < anatomyParts.Length; i++) parts.GetArrayElementAtIndex(i).objectReferenceValue = anatomyParts[i];
            resolverState.ApplyModifiedPropertiesWithoutUndo();
            Transform[] transforms = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<Transform>(true)).ToArray();
            var presenterState = new SerializedObject(presenter);
            Bind(resolver, "continueButton", next.transform, "phaseBar", transforms.Single(item => item.name == "Phase Section"),
                "energyLine", presenterState.FindProperty("playerEnergyLine").objectReferenceValue,
                "frontLine", presenterState.FindProperty("playerFrontLine").objectReferenceValue,
                "nextPhaseButton", transforms.Single(item => item.name == "Switch Phase Button"),
                "opponentLife", presenterState.FindProperty("opponentLife").objectReferenceValue,
                "localLife", presenterState.FindProperty("playerLife").objectReferenceValue,
                "handArea", presenterState.FindProperty("playerHand").objectReferenceValue,
                "actionPoints", ((Component)presenterState.FindProperty("localActionPointsText").objectReferenceValue).transform,
                "passBlockButton", ((Button)presenterState.FindProperty("passBlockButton").objectReferenceValue).transform);
            var selectionAdapter = new SerializedObject(Single<UAAuthoritativeSelectionViewAdapter>(scene));
            var selectionModal = (UACardSelectionModalUI)selectionAdapter.FindProperty("modalUI").objectReferenceValue;
            Bind(resolver, "effectCardPanel", selectionModal.GetComponent<UACollapsiblePanel>().ContentRect,
                "effectOptionPanel", Single<UAOptionSelectionModalUI>(scene).GetComponent<UACollapsiblePanel>().ContentRect);
            Save(scene, CardContentBuildSceneOrder.BattleScenePath);
        }

        private static T Single<T>(Scene scene) where T : Component => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

        private static GameObject Root(Scene scene, string name, params Type[] components) =>
            scene.GetRootGameObjects().SingleOrDefault(root => root.name == name) ?? new GameObject(name, components);

        private static T Get<T>(GameObject target) where T : Component
        {
            T component = target.GetComponent<T>();
            return component != null ? component : target.AddComponent<T>();
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            Transform existing = parent.Find(name);
            RectTransform rect = existing != null ? (RectTransform)existing :
                (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static RectTransform Panel(Transform parent, string name, Color color, Vector2 position, Vector2 size)
        {
            RectTransform rect = Rect(parent, name, position, size);
            Image image = Get<Image>(rect.gameObject);
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static TMP_Text Label(Transform parent, string name, string text, float size, Vector2 position, Vector2 dimensions)
        {
            TMP_Text label = Get<TextMeshProUGUI>(Rect(parent, name, position, dimensions).gameObject);
            label.font = Font;
            label.fontSize = size;
            label.text = text;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.characterSpacing = 0;
            label.wordSpacing = 0;
            label.raycastTarget = false;
            return label;
        }

        private static Button Button(Transform parent, string name, string text, Vector2 position, Vector2 size)
        {
            RectTransform rect = Panel(parent, name, new Color(.09f, .15f, .25f, 1), position, size);
            rect.GetComponent<Image>().raycastTarget = true;
            Button button = Get<Button>(rect.gameObject);
            button.targetGraphic = rect.GetComponent<Image>();
            Label(rect, "Label", text, 20, Vector2.zero, size);
            return button;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Bind(UnityEngine.Object target, params object[] pairs)
        {
            var state = new SerializedObject(target);
            for (int i = 0; i < pairs.Length; i += 2)
                state.FindProperty((string)pairs[i]).objectReferenceValue = (UnityEngine.Object)pairs[i + 1];
            state.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Save(Scene scene, string path)
        {
            UAApplicationStyleBuilder.ApplyToScene(scene);
            if (!EditorSceneManager.SaveScene(scene, path))
                throw new InvalidOperationException("Failed to save Tutorial authoring: " + path);
        }
    }
}
