using System;
using System.Collections;
using System.Linq;
using FYP.CardContent.Editor;
using FYP.UA.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FYP.UA.EditorTests
{
    public sealed class UAMainMenuSceneBuilderTests
    {
        [Test]
        public void BuildOrderIncludesMainMenuBeforeNetworkLobby()
        {
            CollectionAssert.AreEqual(new[]
            {
                "Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity",
                "Assets/Scenes/UA/UA Main Menu.unity",
                "Assets/Scenes/UA/UA Settings.unity",
                "Assets/Scenes/UA/UA Tutorial Bootstrap.unity",
                "Assets/Scenes/UA/UA Network Bootstrap.unity",
                "Assets/Scenes/UA/UA Online Lobby.unity",
                "Assets/Scenes/UA/UA Battle Zone.unity",
                "Assets/Scenes/UA/UA My Decks.unity",
                "Assets/Scenes/UA/UA Deck Builder Scene.unity"
            }, CardContentBuildSceneOrder.Paths);
        }

        [UnityTest]
        public IEnumerator SettingsLoadsSettingsScene()
        {
            FYP.UA.Editor.UAMainMenuSceneBuilder.BuildTwiceAndValidate();
            UAMainMenuUI menu = SceneManager.GetActiveScene()
                .GetRootGameObjects().SelectMany(root => root
                    .GetComponentsInChildren<UAMainMenuUI>(true)).Single();
            SerializedObject state = new SerializedObject(menu);
            Button settingsButton = state.FindProperty("settingsButton")
                .objectReferenceValue as Button;
            string loaded = null;
            menu.ConfigureForTests(scene => loaded = scene, () => { });
            settingsButton.onClick.Invoke();

            Assert.That(loaded, Is.EqualTo(UAMainMenuUI.SettingsSceneName));
            Assert.That(UAMainMenuUI.SettingsSceneName, Is.EqualTo("UA Settings"));
            yield break;
        }

        [Test]
        public void MainMenuButtonsUseInjectedNavigationAndQuitDelegates()
        {
            var root = new GameObject("Main menu test", typeof(RectTransform));
            try
            {
                UAMainMenuUI menu = root.AddComponent<UAMainMenuUI>();
                Button play = CreateButton(root.transform, "Play");
                Button online = CreateButton(root.transform, "Online Battle Button");
                Button tutorial = CreateButton(root.transform, "Tutorial");
                Button deckBuilder = CreateButton(root.transform, "Deck builder");
                Button settings = CreateButton(root.transform, "Settings");
                Button exit = CreateButton(root.transform, "Exit");
                TMP_Text status = CreateText(root.transform, "Status");
                Bind(menu, play, deckBuilder, settings, exit, status);
                var state = new SerializedObject(menu);
                Assert.That(state.FindProperty("onlineBattleButton"), Is.Not.Null);
                state.FindProperty("onlineBattleButton").objectReferenceValue = online;
                state.FindProperty("tutorialButton").objectReferenceValue = tutorial;
                state.ApplyModifiedPropertiesWithoutUndo();
                string loaded = null;
                int quits = 0;
                menu.ConfigureForTests(scene => loaded = scene, () => quits++);

                play.onClick.Invoke();
                Assert.That(loaded, Is.EqualTo(UAMainMenuUI.NetworkSceneName));
                online.onClick.Invoke();
                Assert.That(loaded, Is.EqualTo("UA Online Lobby"));
                tutorial.onClick.Invoke();
                Assert.That(loaded, Is.EqualTo(UAMainMenuUI.TutorialSceneName));
                deckBuilder.onClick.Invoke();
                Assert.That(loaded,
                    Is.EqualTo("UA My Decks"));
                settings.onClick.Invoke();
                Assert.That(loaded, Is.EqualTo(UAMainMenuUI.SettingsSceneName));
                exit.onClick.Invoke();
                Assert.That(quits, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MainMenuHasExactlyOneOnlineBattleEntryAndPreservesExistingButtons()
        {
            FYP.UA.Editor.UAMainMenuSceneBuilder.BuildTwiceAndValidate();
            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
            Button[] buttons = roots.SelectMany(root => root.GetComponentsInChildren<Button>(true)).ToArray();
            Assert.That(buttons.Select(button => button.name), Is.EquivalentTo(new[]
            { "LAN Battle", "Tutorial", "Online Battle Button", "Deck builder", "Settings", "Exit" }));
            UAMainMenuUI menu = roots.SelectMany(root => root.GetComponentsInChildren<UAMainMenuUI>(true)).Single();
            var state = new SerializedObject(menu);
            Assert.That(state.FindProperty("onlineBattleButton")?.objectReferenceValue,
                Is.SameAs(buttons.Single(button => button.name == "Online Battle Button")));
            Assert.That(state.FindProperty("onlineLobbySceneName")?.stringValue, Is.EqualTo("UA Online Lobby"));
        }

        [Test]
        public void TutorialButtonLoadsTutorialBootstrap()
        {
            var root = new GameObject("Main menu tutorial test", typeof(RectTransform));
            try
            {
                UAMainMenuUI menu = root.AddComponent<UAMainMenuUI>();
                Button play = CreateButton(root.transform, "Play");
                Button online = CreateButton(root.transform, "Online Battle Button");
                Button tutorial = CreateButton(root.transform, "Tutorial");
                Button deckBuilder = CreateButton(root.transform, "Deck builder");
                Button settings = CreateButton(root.transform, "Settings");
                Button exit = CreateButton(root.transform, "Exit");
                TMP_Text status = CreateText(root.transform, "Status");
                Bind(menu, play, deckBuilder, settings, exit, status);
                var state = new SerializedObject(menu);
                state.FindProperty("onlineBattleButton").objectReferenceValue = online;
                state.FindProperty("tutorialButton").objectReferenceValue = tutorial;
                state.ApplyModifiedPropertiesWithoutUndo();
                string loaded = null;
                menu.ConfigureForTests(scene => loaded = scene, () => { });

                tutorial.onClick.Invoke();

                Assert.That(loaded, Is.EqualTo("UA Tutorial Bootstrap"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DeckBuilderBackLoadsMainMenu()
        {
            FYP.UA.Editor.UAMainMenuSceneBuilder.Build();
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.DeckBuilderScenePath,
                OpenSceneMode.Single);
            UASceneBackButton back = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<
                    UASceneBackButton>(true)).Single();
            string loaded = null;
            back.ConfigureForTests(sceneName => loaded = sceneName);

            back.GoBack();

            Assert.That(loaded, Is.EqualTo(UAMainMenuUI.SceneName));
        }

        private static Button CreateButton(Transform parent, string name)
        {
            var objectForButton = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(Button));
            objectForButton.transform.SetParent(parent, false);
            return objectForButton.GetComponent<Button>();
        }

        private static TMP_Text CreateText(Transform parent, string name)
        {
            var objectForText = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            objectForText.transform.SetParent(parent, false);
            return objectForText.GetComponent<TMP_Text>();
        }

        private static void Bind(UAMainMenuUI menu, Button play,
            Button deckBuilder, Button settings, Button exit, TMP_Text status)
        {
            SerializedObject state = new SerializedObject(menu);
            state.FindProperty("playButton").objectReferenceValue = play;
            state.FindProperty("deckBuilderButton").objectReferenceValue =
                deckBuilder;
            state.FindProperty("settingsButton").objectReferenceValue =
                settings;
            state.FindProperty("exitButton").objectReferenceValue = exit;
            state.FindProperty("statusText").objectReferenceValue = status;
            state.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
