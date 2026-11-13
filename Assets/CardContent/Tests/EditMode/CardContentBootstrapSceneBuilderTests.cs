using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentBootstrapSceneBuilderTests
    {
        private const string BattleScenePath =
            "Assets/Scenes/UA/UA Battle Zone.unity";

        [Test]
        public void SharedBuildSceneOrderMatchesIndependentExpectedContract()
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
            }, FYP.CardContent.Editor.CardContentBuildSceneOrder.Paths);
        }

        [Test]
        public void BuiltBootstrapUsesNineEnabledScenes()
        {
            FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.Build();
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

            Assert.That(scenes, Has.Length.EqualTo(9));
            Assert.That(scenes.All(scene => scene.enabled), Is.True);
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
            }, scenes.Select(scene => scene.path));
        }

        [Test]
        public void BuiltBootstrapSceneUsesEnglishUiCopy()
        {
            FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.Build();
            Scene scene = EditorSceneManager.OpenScene(
                FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.ScenePath,
                OpenSceneMode.Single);
            GameObject[] roots = scene.GetRootGameObjects();
            string[] copy = roots.SelectMany(root =>
                    root.GetComponentsInChildren<TMP_Text>(true))
                .Select(text => text.text)
                .Concat(roots.SelectMany(root =>
                    root.GetComponentsInChildren<Text>(true))
                    .Select(text => text.text))
                .ToArray();

            Assert.That(copy, Does.Contain("Checking card image resources..."));
            Assert.That(copy, Does.Contain("Confirm download"));
            Assert.That(copy, Does.Contain("Retry"));
            Assert.That(copy, Does.Contain("Exit"));
            foreach (string value in copy.Where(value =>
                         !string.IsNullOrWhiteSpace(value)))
                Assert.That(value, Does.Not.Match(
                    "[\\p{IsCJKUnifiedIdeographs}\\p{IsHiragana}\\p{IsKatakana}]"),
                    value);
        }

        [Test]
        public void BuilderRunsTwiceWithoutChangingBattleSceneAndWritesExactOrder()
        {
            byte[] battleBefore = File.ReadAllBytes(BattleScenePath);
            byte[] comparisonBefore = File.ReadAllBytes(
                FYP.CardContent.Editor.CardContentBuildSceneOrder
                    .CardContentComparisonScenePath);

            FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.Build();
            byte[] firstScene = File.ReadAllBytes(
                FYP.CardContent.Editor.CardContentBootstrapSceneBuilder
                    .ScenePath);
            FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.Build();
            byte[] secondScene = File.ReadAllBytes(
                FYP.CardContent.Editor.CardContentBootstrapSceneBuilder
                    .ScenePath);

            CollectionAssert.AreEqual(battleBefore,
                File.ReadAllBytes(BattleScenePath));
            CollectionAssert.AreEqual(comparisonBefore, File.ReadAllBytes(
                FYP.CardContent.Editor.CardContentBuildSceneOrder
                    .CardContentComparisonScenePath),
                "The comparison scene must remain byte-identical.");
            CollectionAssert.AreEqual(firstScene, secondScene,
                "Repeated builds must serialize byte-identical scene YAML.");
            FYP.CardContent.Editor.CardContentBootstrapSceneBuilder
                .BuildTwiceAndValidate();
            CollectionAssert.AreEqual(new[]
            {
                "Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity",
                "Assets/Scenes/UA/UA Main Menu.unity",
                "Assets/Scenes/UA/UA Settings.unity",
                "Assets/Scenes/UA/UA Tutorial Bootstrap.unity",
                "Assets/Scenes/UA/UA Network Bootstrap.unity",
                "Assets/Scenes/UA/UA Online Lobby.unity",
                "Assets/Scenes/UA/UA Battle Zone.unity",
                "Assets/Scenes/UA/UA Deck Builder Scene.unity"
            }, EditorBuildSettings.scenes.Select(scene => scene.path));
        }
    }
}
