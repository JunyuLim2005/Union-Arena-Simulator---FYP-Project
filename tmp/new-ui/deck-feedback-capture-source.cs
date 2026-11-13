using System.IO;
using System.Linq;
using System.Reflection;
using FYP.CardContent.Editor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;

namespace FYP.UA.Editor
{
    public static class UADeckFeedbackCapture
    {
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.DeckBuilderScenePath);
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            typeof(UAApplicationStyleBuilder).GetMethod("PopulatePreviewContent", flags).Invoke(null, new object[] { scene });
            var builder = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UADeckBuilderUI>(true)).Single();
            MethodInfo show = typeof(UADeckBuilderUI).GetMethod("ShowDeckMessage", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo render = typeof(UAApplicationStyleBuilder).GetMethod("Render", flags);
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "tmp/new-ui/deck-feedback");
            Directory.CreateDirectory(folder);
            foreach (var sample in new[] {
                ("card-limit", "Card not added", "Your deck already contains 50 cards. Remove a card before adding another."),
                ("restrictions", "Deck not saved", "Deck violates the official card restriction list: card number UA01BT/CGH-1-083 has 2 copies; cap is 1.") })
            {
                show.Invoke(builder, new object[] { sample.Item2, sample.Item3, true });
                var popup = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UAYesNoConfirmationDialog>(true)).Single();
                foreach (int width in new[] { 1920, 1280 })
                {
                    render.Invoke(null, new object[] { scene, width, width * 9 / 16, Path.Combine(folder, sample.Item1 + "-" + width + ".png") });
                    TMP_Text body = popup.transform.Find("Panel/Description").GetComponent<TMP_Text>();
                    body.ForceMeshUpdate();
                    if (body.isTextOverflowing) throw new System.Exception("Popup text overflows at " + width);
                }
            }
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.DeckBuilderScenePath);
            Debug.Log("UA_DECK_FEEDBACK_PREVIEWS " + folder);
        }
    }
}
