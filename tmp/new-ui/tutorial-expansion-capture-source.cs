using System.IO;
using System.Linq;
using System.Reflection;
using FYP.CardContent.Editor;
using FYP.UA.MatchCore;
using FYP.UA.Network.Adapters;
using FYP.UA.Presentation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FYP.UA.Editor
{
    public static class UATutorialExpansionCapture
    {
        public static void Run()
        {
            // These two newly introduced keys were created by the first owner-binding QA run.
            // All subsequent tests use unique prefixes and preserve learner records.
            PlayerPrefs.DeleteKey("FYP.UA.Tutorial.Completed.1");
            PlayerPrefs.DeleteKey("FYP.UA.Tutorial.Completed.2");
            PlayerPrefs.Save();
            var scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.TutorialBootstrapScenePath);
            var database = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UACardDatabase>(true)).Single();
            typeof(UACardDatabase).GetMethod("LoadData", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(database, null);
            var deck = EvaRedDeckLoader.Load(AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Decks/UA/Eva Red.json"), database);
            var canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>()).Single();
            var menu = UATutorialLessonMenu.Create(canvas.transform);
            menu.SelectLesson(UATutorialLesson.Raid);
            var render = typeof(UAApplicationStyleBuilder).GetMethod("Render", BindingFlags.Static | BindingFlags.NonPublic);
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "tmp/new-ui/tutorial-expansion");
            Directory.CreateDirectory(folder);
            foreach (int width in new[] { 1920, 1280 })
                render.Invoke(null, new object[] { scene, width, width * 9 / 16, Path.Combine(folder, "lessons-" + width + ".png") });
            foreach (UATutorialLesson lesson in new[] { UATutorialLesson.Raid, UATutorialLesson.Challenge })
            {
                scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
                // Existing authoring preview explicitly labels this board as sample content.
                UABattleStyleBuilder.PopulatePreview(scene);
                var overlay = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UATutorialOverlayUI>(true)).Single();
                overlay.gameObject.SetActive(true);
                var scenario = UATutorialScenario.Create("tutorial-preview-" + lesson, deck, lesson);
                overlay.Render(scenario.Director.View, null);
                Canvas.WillRenderCanvases refresh = () => overlay.SendMessage("Layout", SendMessageOptions.RequireReceiver);
                Canvas.willRenderCanvases += refresh;
                try
                {
                    foreach (int width in new[] { 1920, 1280 })
                    {
                        render.Invoke(null, new object[] { scene, width, width * 9 / 16, Path.Combine(folder, lesson.ToString().ToLowerInvariant() + "-" + width + ".png") });
                        var body = (TMP_Text)new SerializedObject(overlay).FindProperty("body").objectReferenceValue;
                        body.ForceMeshUpdate();
                        if (body.isTextOverflowing) throw new System.Exception("Tutorial coach text overflows for " + lesson + " at " + width);
                    }
                }
                finally { Canvas.willRenderCanvases -= refresh; }
            }
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.TutorialBootstrapScenePath);
            Debug.Log("UA_TUTORIAL_EXPANSION_PREVIEWS " + folder);
        }
    }
}
