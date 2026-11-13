using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FYP.CardContent.Editor;
using FYP.UA.MatchCore;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FYP.UA.Editor
{
    public static class UACardDragPreviewCapture
    {
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            UABattleStyleBuilder.PopulatePreview(scene);
            var presenter = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UABattlePresenter>(true)).Single();
            var state = new SerializedObject(presenter);
            var hand = (Transform)state.FindProperty("playerHand").objectReferenceValue;
            var input = (UAInputCommandAdapter)state.FindProperty("inputAdapter").objectReferenceValue;
            input.Configure(_ => { throw new Exception("Capture must not emit gameplay commands."); }, 0);
            Type tests = Assembly.Load("FYP.UA.Networking.Tests").GetType("FYP.UA.Networking.Tests.UACardDragPreviewTests", true);
            var snapshot = (PlayerSnapshot)tests.GetMethod("Snapshot", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { FYP.UA.MatchCore.UAPhase.Main, 0, FYP.UA.MatchCore.CardZone.Hand, MatchOutcome.InProgress });
            input.ApplySnapshot(snapshot);
            MethodInfo render = typeof(UAApplicationStyleBuilder).GetMethod("Render", BindingFlags.Static | BindingFlags.NonPublic);
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "tmp/new-ui/card-drag");
            Directory.CreateDirectory(folder);
            foreach (int width in new[] { 1920, 1280 })
            {
                render.Invoke(null, new object[] { scene, width, width * 9 / 16, Path.Combine(folder, "before-" + width + ".png") });
                var card = hand.GetComponentsInChildren<UABattleCardUI>().First();
                // The prefab's runtime Awake normally creates this group.
                if (card.GetComponent<CanvasGroup>() == null) card.gameObject.AddComponent<CanvasGroup>();
                var relay = card.GetComponent<UAPresentedCardIntentRelay>() ?? card.gameObject.AddComponent<UAPresentedCardIntentRelay>();
                relay.Bind(input, "instance:own-hand");
                relay.BindDetail(null, "DEF/OWN", true);
                relay.OnPointerEnter(new PointerEventData(null));
                var point = RectTransformUtility.WorldToScreenPoint(null, card.cardImage.rectTransform.TransformPoint(card.cardImage.rectTransform.rect.center));
                var pointer = new PointerEventData(null) { pointerId = -1, pointerDrag = card.gameObject,
                    position = point, pressPosition = point, button = PointerEventData.InputButton.Left };
                relay.OnBeginDrag(pointer);
                pointer.position += new Vector2(width * .25f, width * .17f);
                relay.OnDrag(pointer);
                render.Invoke(null, new object[] { scene, width, width * 9 / 16, Path.Combine(folder, "dragging-" + width + ".png") });
                relay.OnEndDrag(pointer);
            }
            EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            Debug.Log("UA_CARD_DRAG_PREVIEWS " + folder);
        }
    }
}
