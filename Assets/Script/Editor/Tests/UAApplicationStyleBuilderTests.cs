using System;
using System.Linq;
using System.Reflection;
using FYP.CardContent.Editor;
using FYP.UA.Presentation;
using FYP.UA.MatchCore;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.UA.EditorTests
{
    public sealed class UAApplicationStyleBuilderTests
    {
        [TearDown]
        public void CloseTestScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test]
        public void MainMenuUsesModernPaletteAndPreservesNavigationBindings()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.MainMenuScenePath);
            UAMainMenuUI menu = All<UAMainMenuUI>(scene).Single();
            string bindings = JsonUtility.ToJson(menu);
            Apply(scene);

            Assert.That(JsonUtility.ToJson(menu), Is.EqualTo(bindings));
            Assert.That(All<Button>(scene).Count(), Is.EqualTo(6));
            Image background = All<Image>(scene).Single(image => image.name == "Background");
            Assert.That(background.color, Is.EqualTo(Hex("#0B1016")));
            Button online = All<Button>(scene).Single(button => button.name == "Online Battle Button");
            Assert.That(online.image.color, Is.EqualTo(Hex("#8CE6DB")));
            Assert.That(online.GetComponentInChildren<Text>(true).font.name, Does.StartWith("Barlow"));
        }

        [Test]
        public void DeckBuilderUsesSeparateLibraryAndDeckColumnsWithoutReplacingBindings()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.DeckBuilderScenePath);
            UADeckBuilderUI builder = All<UADeckBuilderUI>(scene).Single();
            string bindings = JsonUtility.ToJson(builder);
            Apply(scene);

            Assert.That(JsonUtility.ToJson(builder), Is.EqualTo(bindings));
            RectTransform library = All<RectTransform>(scene).Single(rect => rect.name == "UA Database Scroll View");
            RectTransform deck = All<RectTransform>(scene).Single(rect => rect.name == "UA Deck Scroll View");
            Assert.That(library.anchoredPosition.x, Is.LessThan(deck.anchoredPosition.x));
            Assert.That(library.sizeDelta.x, Is.GreaterThan(700f));
            Assert.That(deck.sizeDelta.x, Is.LessThan(450f));
            Assert.That(deck.sizeDelta.y, Is.GreaterThanOrEqualTo(480f));
        }

        [Test]
        public void OnlineRoomsShareTableEdgesColumnWidthsAndCenteredEmptyState()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.OnlineLobbyScenePath);
            UAOnlineLobbyUI lobby = All<UAOnlineLobbyUI>(scene).Single();
            string bindings = EditorJsonUtility.ToJson(lobby);
            Apply(scene);
            RectTransform title = All<RectTransform>(scene).Single(rect => rect.name == "Rooms title");
            RectTransform viewport = All<RectTransform>(scene).Single(rect => rect.name == "Room list viewport");
            RectTransform refresh = All<RectTransform>(scene).Single(rect => rect.name == "Refresh");
            Assert.That(title.anchoredPosition.x - title.sizeDelta.x / 2,
                Is.EqualTo(viewport.anchoredPosition.x - viewport.sizeDelta.x / 2));
            Assert.That(refresh.anchoredPosition.x + refresh.sizeDelta.x / 2,
                Is.EqualTo(viewport.anchoredPosition.x + viewport.sizeDelta.x / 2));
            Transform template = All<RectTransform>(scene).Single(rect => rect.name == "Room row template");
            foreach (string column in new[] { "Room Name", "Host Name", "Players", "Status", "Region" })
            {
                RectTransform heading = All<RectTransform>(scene).Single(rect => rect.name == column + " heading");
                RectTransform cell = (RectTransform)template.Find(column);
                Assert.That(heading.anchoredPosition.y + heading.sizeDelta.y / 2,
                    Is.LessThan(refresh.anchoredPosition.y - refresh.sizeDelta.y / 2));
                Assert.That(heading.anchoredPosition.x - viewport.anchoredPosition.x, Is.EqualTo(cell.anchoredPosition.x));
                Assert.That(heading.sizeDelta.x, Is.EqualTo(cell.sizeDelta.x));
            }
            TMP_Text empty = viewport.Find("Empty list").GetComponent<TMP_Text>();
            Assert.That(empty.alignment, Is.EqualTo(TextAlignmentOptions.Center));
            Assert.That(empty.rectTransform.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(empty.rectTransform.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(EditorJsonUtility.ToJson(lobby), Is.EqualTo(bindings));
        }

        [Test]
        public void StylingPreservesNonVisualModalInputBlockers()
        {
            var root = new GameObject("BackgroundBlocker", typeof(RectTransform), typeof(Image), typeof(Button));
            try
            {
                Image image = root.GetComponent<Image>();
                image.color = UAModernTheme.Shade;
                Button button = root.GetComponent<Button>();
                button.targetGraphic = image;
                button.transition = Selectable.Transition.None;

                UAModernTheme.ApplyHierarchy(root);

                Assert.That(image.color, Is.EqualTo(UAModernTheme.Shade));
                Assert.That(button.transition, Is.EqualTo(Selectable.Transition.None));
                Assert.That(image.raycastTarget, Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AuthoredBattleControllerOpensDuelOnItsUiCanvas()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            UABattlePresenter presenter = All<UABattlePresenter>(scene).Single();
            Canvas canvas = All<Canvas>(scene).Single(item => item.isRootCanvas);
            Assert.That(presenter.GetComponentInParent<Canvas>(), Is.Null,
                "The authored Battle controller is a scene root outside the UI Canvas.");
            var definition = new CardDefinition("opening-canvas-test", CardType.Character, 3000, 0,
                EnergyRequirement.None, EnergyRequirement.None, "-", "-", TriggerKind.Draw,
                string.Empty, Array.Empty<Keyword>(), "Opening canvas test", null, 0, 1);
            var deck = new EvaRedDeckDefinition(Enumerable.Repeat(definition.CardId, 30).ToArray(),
                new System.Collections.Generic.Dictionary<string, CardDefinition> { [definition.CardId] = definition }, "opening-canvas");
            MatchState state = MatchSetupEngine.CreateForNetwork("opening-canvas", deck, deck, 1);
            typeof(UABattlePresenter).GetMethod("UpdateMulliganDialog", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(presenter, new object[] { PlayerSnapshotBuilder.Build(state, new PlayerId(0)), false });
            Transform overlay = canvas.transform.Find("Opening Duel Overlay");
            Assert.That(overlay, Is.Not.Null, "The opening modal must use the authored UI Canvas, not its scene-root controller.");
            Assert.That(overlay.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void ReapplyingStyleKeepsObjectCountsAndOriginalCardArt()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.MainMenuScenePath);
            Apply(scene);
            int count = All<Transform>(scene).Count();
            string buttons = string.Join("|", All<Button>(scene).Select(button => button.name).OrderBy(name => name));
            Apply(scene);

            Assert.That(All<Transform>(scene).Count(), Is.EqualTo(count));
            Assert.That(string.Join("|", All<Button>(scene).Select(button => button.name).OrderBy(name => name)), Is.EqualTo(buttons));
            Assert.That(All<Image>(scene).Single(image => image.name == "Modern Hero Card Center").color, Is.EqualTo(Color.white));
            Assert.That(All<Image>(scene).Single(image => image.name == "Modern Hero Card Center").sprite, Is.Not.Null);
        }

        private static void Apply(Scene scene)
        {
            Type type = typeof(FYP.UA.Editor.UAMainMenuSceneBuilder).Assembly.GetType("FYP.UA.Editor.UAApplicationStyleBuilder");
            Assert.That(type, Is.Not.Null, "The approved modern application style authoring pass is missing.");
            MethodInfo apply = type.GetMethod("ApplyToScene", BindingFlags.Public | BindingFlags.Static);
            Assert.That(apply, Is.Not.Null);
            apply.Invoke(null, new object[] { scene });
        }

        private static System.Collections.Generic.IEnumerable<T> All<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));

        private static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString(value, out Color color);
            return color;
        }
    }
}
