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
using TMPro;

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
        public void AuthoredBoardTourTargetsBindToLocalBattleAreas()
        {
            Build();
            GameObject[] roots = Open(CardContentBuildSceneOrder.BattleScenePath);
            var resolver = roots.SelectMany(root => root.GetComponentsInChildren<UATutorialTargetResolver>(true)).Single();
            var presenter = roots.SelectMany(root => root.GetComponentsInChildren<UABattlePresenter>(true)).Single();
            var state = new SerializedObject(resolver);
            var battle = new SerializedObject(presenter);
            foreach (var pair in new[] { ("localLife", "playerLife"), ("handArea", "playerHand"), ("actionPoints", "localActionPointsText") })
            {
                SerializedProperty reference = state.FindProperty(pair.Item1);
                Assert.That(reference, Is.Not.Null, pair.Item1);
                UnityEngine.Object expected = battle.FindProperty(pair.Item2).objectReferenceValue;
                if (expected is Component component) expected = component.transform;
                Assert.That(reference.objectReferenceValue, Is.SameAs(expected), pair.Item1);
            }
        }

        [Test]
        public void AuthoredCoachHasReadableSpaceForEightSummaryItems()
        {
            Build();
            var ui = Open(CardContentBuildSceneOrder.BattleScenePath)
                .SelectMany(root => root.GetComponentsInChildren<UATutorialOverlayUI>(true)).Single();
            var state = new SerializedObject(ui);
            var body = (TMP_Text)state.FindProperty("body").objectReferenceValue;
            Assert.That(body.rectTransform.rect.height, Is.GreaterThanOrEqualTo(300));
            Assert.That(body.fontSize, Is.InRange(18, 20));
            Assert.That(((RectTransform)state.FindProperty("coach").objectReferenceValue).rect.height, Is.GreaterThanOrEqualTo(620));
        }

        [Test]
        public void AuthoredCoachBodyUsesReadableProportionalWrappedText()
        {
            Build();
            var ui = Open(CardContentBuildSceneOrder.BattleScenePath)
                .SelectMany(root => root.GetComponentsInChildren<UATutorialOverlayUI>(true)).Single();
            var body = (TMP_Text)new SerializedObject(ui).FindProperty("body").objectReferenceValue;

            Assert.That(AssetDatabase.GetAssetPath(body.font),
                Is.EqualTo("Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset"));
            Assert.That(body.textWrappingMode, Is.EqualTo(TextWrappingModes.Normal));
            Assert.That(body.characterSpacing, Is.Zero);
            Assert.That(body.wordSpacing, Is.Zero);
            Assert.That(body.alignment, Is.EqualTo(TextAlignmentOptions.TopLeft));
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

        [Test]
        public void TriggerSourceAndResultHaveBoundCardArtAndRealSelectionPanels()
        {
            Build();
            GameObject[] roots = Open(CardContentBuildSceneOrder.BattleScenePath);
            var overlay = roots.SelectMany(root => root.GetComponentsInChildren<UATutorialOverlayUI>(true)).Single();
            var serialized = new SerializedObject(overlay);
            foreach (string field in new[] { "triggerSourceImage", "drawnCardImage" })
            {
                var image = (UnityEngine.UI.Image)serialized.FindProperty(field).objectReferenceValue;
                Assert.That(image, Is.Not.Null, field);
                Assert.That(image.GetComponent<FYP.CardContent.CardArtBinder>(), Is.Not.Null, field);
            }
            Assert.That(serialized.FindProperty("definitionArtResolverProvider").objectReferenceValue, Is.Not.Null);
            var resolver = roots.SelectMany(root => root.GetComponentsInChildren<UATutorialTargetResolver>(true)).Single();
            foreach (string field in new[] { "effectCardPanel", "effectOptionPanel" })
                Assert.That(new SerializedObject(resolver).FindProperty(field).objectReferenceValue, Is.Not.Null, field);
        }

        [Test]
        public void CardIntroductionBindsFiveRegionsToTheRealCardArt()
        {
            Build();
            GameObject[] roots = Open(CardContentBuildSceneOrder.BattleScenePath);
            var overlay = roots.SelectMany(root => root.GetComponentsInChildren<UATutorialOverlayUI>(true)).Single();
            var resolver = roots.SelectMany(root => root.GetComponentsInChildren<UATutorialTargetResolver>(true)).Single();
            var image = (UnityEngine.UI.Image)new SerializedObject(overlay).FindProperty("anatomyCardImage").objectReferenceValue;
            Assert.That(image.GetComponent<FYP.CardContent.CardArtBinder>(), Is.Not.Null);
            Assert.That(image.preserveAspect, Is.True);
            var state = new SerializedObject(resolver);
            Assert.That(state.FindProperty("anatomyCard").objectReferenceValue, Is.SameAs(image.transform));
            SerializedProperty parts = state.FindProperty("anatomyParts");
            Assert.That(parts.arraySize, Is.EqualTo(5));
            for (int i = 0; i < parts.arraySize; i++)
            {
                var part = (RectTransform)parts.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.That(part.parent, Is.SameAs(image.transform));
                Assert.That(part.anchorMin.x, Is.InRange(0, 1));
                Assert.That(part.anchorMax.y, Is.InRange(0, 1));
                Assert.That(part.anchorMax.x, Is.GreaterThan(part.anchorMin.x));
                Assert.That(part.anchorMax.y, Is.GreaterThan(part.anchorMin.y));
            }
        }
    }
}
