using System.Linq;
using FYP.CardContent.Editor;
using FYP.UA.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.UA.EditorTests
{
    public sealed class UABattleStyleBuilderTests
    {
        [TearDown]
        public void Close() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

        [Test]
        public void WebBlueprintHasLeftStatusCentralFieldAndRightDetail()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            UAApplicationStyleBuilder.ApplyToScene(scene);
            RectTransform board = Find(scene, "Modern Battle Board");
            RectTransform status = Find(scene, "Modern Opponent Summary");
            RectTransform detail = Find(scene, "Left_Detail_Panel");
            Assert.That(board, Is.Not.Null, "Battle still uses the old geometry.");
            Assert.That(status, Is.Not.Null);
            Assert.That(status.anchoredPosition.x, Is.LessThan(board.anchoredPosition.x));
            Assert.That(detail.anchoredPosition.x, Is.GreaterThan(board.anchoredPosition.x));
            RectTransform[] rows = board.GetComponentsInChildren<RectTransform>(true)
                .Where(item => item.name == "EnergyLine Panel" || item.name == "FrontLine Panel")
                .OrderByDescending(item => item.anchoredPosition.y).ToArray();
            Assert.That(rows.Select(row => row.name), Is.EqualTo(new[] {
                "EnergyLine Panel", "FrontLine Panel", "FrontLine Panel", "EnergyLine Panel" }));
            Assert.That(rows.Length, Is.EqualTo(4));
            Assert.That(rows.All(row => row.childCount >= 4), Is.True);
        }

        [Test]
        public void FieldRowsReserveSpaceAndBpStaysWithinEachSlot()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            UAApplicationStyleBuilder.ApplyToScene(scene);
            RectTransform[] rows = Find(scene, "Modern Battle Board").GetComponentsInChildren<RectTransform>(true)
                .Where(item => item.name == "EnergyLine Panel" || item.name == "FrontLine Panel")
                .OrderByDescending(item => item.anchoredPosition.y).ToArray();
            for (int index = 1; index < rows.Length; index++)
                Assert.That(rows[index - 1].anchoredPosition.y - rows[index].anchoredPosition.y, Is.GreaterThanOrEqualTo(170));
            foreach (RectTransform row in rows)
            for (int index = 0; index < 4; index++)
            {
                RectTransform slot = (RectTransform)row.GetChild(index);
                var badge = UABoardBpBadge.Ensure(slot).GetComponent<RectTransform>();
                Assert.That(badge.anchoredPosition.y, Is.GreaterThanOrEqualTo(0), "BP must remain inside its slot.");
                Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(slot, badge);
                Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(slot.rect.yMin));
                new GameObject("Card visual", typeof(RectTransform)).transform.SetParent(slot, false);
                badge.GetComponent<UABoardBpBadge>().Apply(4000, 4500);
                Assert.That(badge.GetSiblingIndex(), Is.EqualTo(slot.childCount - 1), "Card art must not cover current BP.");
            }
        }

        [Test]
        public void SidebarUsesCountOnlyZonesAndHistoryHasVerticalScrollbar()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            UAApplicationStyleBuilder.ApplyToScene(scene);
            UABattlePresenter presenter = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UABattlePresenter>(true)).Single();
            SerializedProperty previews = new SerializedObject(presenter).FindProperty("showPublicZonePreviews");
            Assert.That(previews, Is.Not.Null);
            Assert.That(previews.boolValue, Is.False);
            ScrollRect history = Find(scene, "Modern Battle Log").GetComponentInChildren<ScrollRect>(true);
            Assert.That(history, Is.Not.Null);
            Assert.That(history.vertical && !history.horizontal, Is.True);
            Assert.That(history.verticalScrollbar, Is.Not.Null);
            Assert.That(history.viewport.GetComponent<RectMask2D>(), Is.Not.Null);
            Assert.That(history.content.GetComponent<ContentSizeFitter>().verticalFit, Is.EqualTo(ContentSizeFitter.FitMode.PreferredSize));
            var bindings = new SerializedObject(presenter);
            foreach (var row in new[] { ("localActionPointsText", "Modern Player Summary"), ("localEnergyText", "Modern Player Summary"), ("opponentActionPointsText", "Modern Opponent Summary") })
            {
                var rect = (RectTransform)((Component)bindings.FindProperty(row.Item1).objectReferenceValue).transform;
                Assert.That(rect.parent.name, Is.EqualTo(row.Item2));
                Assert.That(rect.anchoredPosition.y, Is.EqualTo(-53));
            }
            Assert.That(Find(scene, "Modern Opponent Energy").anchoredPosition.y, Is.EqualTo(-53));
        }

        [Test]
        public void BlueprintKeepsControllerBindingsAndIsRepeatable()
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.BattleScenePath);
            UABattlePresenter presenter = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UABattlePresenter>(true)).Single();
            string bindings = ReferenceBindings(presenter);
            UAApplicationStyleBuilder.ApplyToScene(scene);
            int count = scene.GetRootGameObjects().Sum(root => root.GetComponentsInChildren<Transform>(true).Length);
            UAApplicationStyleBuilder.ApplyToScene(scene);
            Assert.That(ReferenceBindings(presenter), Is.EqualTo(bindings));
            Assert.That(scene.GetRootGameObjects().Sum(root => root.GetComponentsInChildren<Transform>(true).Length), Is.EqualTo(count));
            Assert.That(scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<UAAuthoritativeZonePanelUI>(true)).Count(), Is.EqualTo(2));
        }

        private static RectTransform Find(Scene scene, string name) => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<RectTransform>(true)).SingleOrDefault(item => item.name == name);

        private static string ReferenceBindings(UABattlePresenter presenter)
        {
            SerializedProperty field = new SerializedObject(presenter).GetIterator();
            var bindings = new System.Collections.Generic.List<string>();
            while (field.NextVisible(true))
                if (field.propertyType == SerializedPropertyType.ObjectReference)
                    bindings.Add(field.propertyPath + ":" + field.objectReferenceInstanceIDValue);
            return string.Join("|", bindings);
        }
    }
}
