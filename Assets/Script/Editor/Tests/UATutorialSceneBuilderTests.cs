using FYP.UA.Editor;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FYP.CardContent.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FYP.UA.EditorTests
{
    public sealed class UATutorialSceneBuilderTests
    {
        internal static void Build()
        {
            Type builder = typeof(UAMainMenuSceneBuilder).Assembly.GetType(
                "FYP.UA.Editor.UATutorialSceneBuilder");
            Assert.That(builder, Is.Not.Null, "Tutorial scene builder is required.");
            builder.GetMethod("Build").Invoke(null, null);
        }

        internal static GameObject[] Open(string path) =>
            EditorSceneManager.OpenScene(path).GetRootGameObjects();

        internal static void Validate(string method, GameObject[] roots)
        {
            MethodInfo validate = typeof(UANetworkBuildVerifier).GetMethod(method,
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(validate, Is.Not.Null, method);
            validate.Invoke(null, new object[] { roots });
        }

        [Test]
        public void AuthoredBootstrapHasPreparingCopyAndCompleteReferences()
        {
            Build();
            Validate("ValidateTutorialBootstrapRoots",
                Open(CardContentBuildSceneOrder.TutorialBootstrapScenePath));
        }

        [Test]
        public void AuthoredBattleHasOneInactiveCompleteTutorialOverlay()
        {
            Build();
            Validate("ValidateTutorialBattleRoots",
                Open(CardContentBuildSceneOrder.BattleScenePath));
        }

        [Test]
        public void BuildSettingsPersistRealSceneGuids()
        {
            Build();
            string settings = File.ReadAllText("ProjectSettings/EditorBuildSettings.asset");
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                string guid = AssetDatabase.AssetPathToGUID(scene.path);
                Assert.That(guid, Is.Not.Empty, scene.path);
                Assert.That(scene.guid.ToString(), Is.EqualTo(guid), scene.path);
                Assert.That(settings, Does.Contain("guid: " + guid), scene.path);
            }
        }

        [Test]
        public void RepeatedBuildPreservesExactYamlAndEightEnabledScenes()
        {
            Build();
            string[] paths = { CardContentBuildSceneOrder.TutorialBootstrapScenePath,
                CardContentBuildSceneOrder.MainMenuScenePath, CardContentBuildSceneOrder.BattleScenePath,
                "ProjectSettings/EditorBuildSettings.asset" };
            byte[][] first = paths.Select(File.ReadAllBytes).ToArray();
            Build();
            for (int i = 0; i < paths.Length; i++)
                CollectionAssert.AreEqual(first[i], File.ReadAllBytes(paths[i]), paths[i]);
            Assert.That(EditorBuildSettings.scenes.Length, Is.EqualTo(8));
            Assert.That(EditorBuildSettings.scenes.All(scene => scene.enabled), Is.True);
            CollectionAssert.AreEqual(CardContentBuildSceneOrder.Paths,
                EditorBuildSettings.scenes.Select(scene => scene.path));
        }
    }
}
