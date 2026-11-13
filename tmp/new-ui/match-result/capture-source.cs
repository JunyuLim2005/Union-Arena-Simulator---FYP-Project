using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FYP.CardContent.Editor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FYP.UA.Editor
{
    public static class UAMatchResultPreviewCapture
    {
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            UABattleStyleBuilder.PopulatePreview(scene);
            var result = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UAMatchResultDialog>(true)).Single();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(UACollapsiblePanel).GetMethod("Awake", flags).Invoke(result.CollapsiblePanel, null);
            MethodInfo render = typeof(UAApplicationStyleBuilder).GetMethod("Render", BindingFlags.Static | BindingFlags.NonPublic);
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "tmp/new-ui/match-result");
            Directory.CreateDirectory(folder);
            void capture(string name)
            {
                foreach (int width in new[] { 1920, 1280 })
                    render.Invoke(null, new object[] { scene, width, width * 9 / 16, Path.Combine(folder, name + "-" + width + ".png") });
            }
            result.Show("preview-victory", UAMatchResultKind.Victory, () => Task.CompletedTask);
            capture("victory");
            result.HideForLifecycle();
            result.Show("preview-defeat", UAMatchResultKind.Defeat, () => Task.CompletedTask);
            capture("defeat");
            typeof(UACollapsiblePanel).GetMethod("SetCollapsed", flags).Invoke(result.CollapsiblePanel, new object[] { true, false });
            capture("minimized");
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            Debug.Log("UA_MATCH_RESULT_PREVIEWS " + folder);
        }
    }
}
