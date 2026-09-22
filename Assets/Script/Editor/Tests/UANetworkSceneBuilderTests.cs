using System;
using System.Linq;
using FYP.CardContent.Editor;
using FYP.UA.Presentation;
using NUnit.Framework;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.UA.EditorTests
{
    public sealed class UANetworkSceneBuilderTests
    {
        [Test]
        public void AuthoritativeSelectionBridgeContractExists()
        {
            Type adapterType = Type.GetType(
                "UAAuthoritativeSelectionViewAdapter, Assembly-CSharp");
            Type modalType = Type.GetType(
                "UACardSelectionModalUI, Assembly-CSharp");
            Assert.That(adapterType, Is.Not.Null);
            Assert.That(modalType, Is.Not.Null);
            Assert.That(typeof(IUAEffectCardSelectionView)
                .IsAssignableFrom(adapterType), Is.True);
            Assert.That(modalType.GetMethod("OpenAuthoritative"), Is.Not.Null);
            Assert.That(modalType.GetMethod(
                "SetAuthoritativeInteractionEnabled"), Is.Not.Null);
            Assert.That(modalType.GetMethod("CloseAuthoritative"), Is.Not.Null);
            Assert.That(modalType.GetMethod("OpenDefinitionViewer"), Is.Not.Null);
        }

        [Test]
        public void BuilderRunsTwiceWithoutDuplicatesAndWritesExactSettings()
        {
            FYP.UA.Editor.UANetworkSceneBuilder.BuildTwiceAndValidate();
            GameObject[] roots = SceneManager.GetActiveScene()
                .GetRootGameObjects();

            AssertSingle<NetworkManager>(roots);
            AssertSingle<UnityTransport>(roots);
            AssertSingle<UANetworkBootstrapRuntimeOwner>(roots);
            AssertSingle<Canvas>(roots);
            AssertSingle<EventSystem>(roots);
            AssertSingle<UANetworkBootstrapUI>(roots);
            AssertSingle<TMP_Dropdown>(roots);
            Assert.That(roots.SelectMany(root =>
                    root.GetComponentsInChildren<Button>(true))
                .Count(button => button.name == "Back"), Is.EqualTo(1));
            CanvasScaler scaler = roots.SelectMany(root =>
                    root.GetComponentsInChildren<CanvasScaler>(true))
                .Single();
            Assert.That(scaler.uiScaleMode,
                Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(scaler.referenceResolution,
                Is.EqualTo(new Vector2(1920f, 1080f)));
            string[] copy = roots.SelectMany(root =>
                    root.GetComponentsInChildren<TMP_Text>(true))
                .Select(text => text.text).Concat(roots.SelectMany(root =>
                    root.GetComponentsInChildren<Text>(true))
                .Select(text => text.text)).ToArray();
            foreach (string expected in new[]
            {
                "Network lobby", "Choose deck · connect · ready", "Deck",
                "IP address", "Port", "Host", "Join", "Room status",
                "Ready", "Back"
            })
                Assert.That(copy, Does.Contain(expected), expected);
            UANetworkBootstrapUI ui = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UANetworkBootstrapUI>(true))
                .Single();
            SerializedObject uiState = new SerializedObject(ui);
            Assert.That(uiState.FindProperty("deckDropdown")
                .objectReferenceValue, Is.Not.Null);
            Assert.That(uiState.FindProperty("backButton")
                .objectReferenceValue, Is.Not.Null);
            UANetworkBootstrapRuntimeOwner owner = roots.SelectMany(root =>
                    root.GetComponentsInChildren<
                        UANetworkBootstrapRuntimeOwner>(true)).Single();
            Assert.That(new SerializedObject(owner).FindProperty(
                "restrictionSnapshot").objectReferenceValue, Is.Not.Null);
            CollectionAssert.AreEqual(new[]
            {
                "Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity",
                "Assets/Scenes/UA/UA Main Menu.unity",
                "Assets/Scenes/UA/UA Network Bootstrap.unity",
                "Assets/Scenes/UA/UA Battle Zone.unity",
                "Assets/Scenes/UA/UA Deck Builder Scene.unity"
            }, EditorBuildSettings.scenes.Select(item => item.path));
        }

        [Test]
        public void BattleSceneUsesOnlyAuthoredRectTransformPositions()
        {
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.BattleScenePath, OpenSceneMode.Single);
            Type layoutType = Type.GetType(
                "UABattleRelativeLayout, Assembly-CSharp");

            Assert.That(layoutType, Is.Not.Null);
            Assert.That(scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren(layoutType, true)),
                Is.Empty,
                "Battle UI positions must come only from scene components.");
        }

        [Test]
        public void LeftDetailPanelContainsVisibleScrollableEffectText()
        {
            Scene scene = EditorSceneManager.OpenScene(
                CardContentBuildSceneOrder.BattleScenePath, OpenSceneMode.Single);
            Transform leftPanel = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<Transform>(true))
                .Single(item => item.name == "Left_Detail_Panel");
            ScrollRect scrollRect = leftPanel.GetComponentInChildren<ScrollRect>(
                true);

            Assert.That(scrollRect, Is.Not.Null);
            Assert.That(scrollRect.viewport, Is.Not.Null);
            Assert.That(scrollRect.content, Is.Not.Null);
            Assert.That(scrollRect.GetComponent<RectTransform>().rect.width,
                Is.GreaterThan(0f));
            Assert.That(scrollRect.GetComponent<RectTransform>().rect.height,
                Is.GreaterThan(0f));
            Assert.That(scrollRect.viewport.rect.width, Is.GreaterThan(0f));
            Assert.That(scrollRect.viewport.rect.height, Is.GreaterThan(0f));
            Assert.That(scrollRect.content.GetComponentInChildren<TMP_Text>(true),
                Is.Not.Null);
        }

        [Test]
        public void BattleButtonBuilderRunsTwiceWithoutDuplicates()
        {
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();

            GameObject[] roots = SceneManager.GetActiveScene()
                .GetRootGameObjects();
            Transform[] allTransforms = roots.SelectMany(root =>
                root.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform[] passBlocks = allTransforms
                .Where(item => item.name == "Pass Block Button").ToArray();
            Transform[] drawButtons = allTransforms
                .Where(item => item.name == "AP Draw Button").ToArray();
            Assert.That(passBlocks, Has.Length.EqualTo(1));
            Assert.That(drawButtons, Has.Length.EqualTo(1));
            CanvasScaler canvasScaler = roots.SelectMany(root =>
                    root.GetComponentsInChildren<CanvasScaler>(true))
                .Single();
            Assert.That(canvasScaler.uiScaleMode,
                Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(canvasScaler.referenceResolution,
                Is.EqualTo(new Vector2(1920f, 1080f)));
            Assert.That(canvasScaler.screenMatchMode, Is.EqualTo(
                CanvasScaler.ScreenMatchMode.MatchWidthOrHeight));
            Assert.That(canvasScaler.matchWidthOrHeight,
                Is.EqualTo(0.5f).Within(0.001f));

            Transform phaseSection = allTransforms.Single(item =>
                item.name == "Phase Section");
            Assert.That(passBlocks[0].parent, Is.EqualTo(phaseSection));
            Assert.That(drawButtons[0].parent, Is.EqualTo(phaseSection));
            Assert.That(drawButtons[0].GetSiblingIndex(),
                Is.GreaterThan(passBlocks[0].GetSiblingIndex()));
            Assert.That(((RectTransform)phaseSection).sizeDelta.y,
                Is.GreaterThanOrEqualTo(203f));

            UABattlePresenter presenter = roots.SelectMany(root =>
                root.GetComponentsInChildren<UABattlePresenter>(true))
                .Single();
            SerializedObject serialized = new SerializedObject(presenter);
            Assert.That(serialized.FindProperty("apDrawCardButton")
                .objectReferenceValue, Is.EqualTo(
                drawButtons[0].GetComponent<Button>()));
            TMP_Text opponentAp = serialized.FindProperty(
                "opponentActionPointsText").objectReferenceValue as TMP_Text;
            Assert.That(opponentAp, Is.Not.Null);
            UABattleInfoUI info = roots.SelectMany(root =>
                    root.GetComponentsInChildren<UABattleInfoUI>(true))
                .Single();
            Assert.That(serialized.FindProperty("localEnergyText")
                .objectReferenceValue, Is.SameAs(info.energyText));
            Type layoutType = Type.GetType(
                "UABattleRelativeLayout, Assembly-CSharp");
            Assert.That(layoutType, Is.Not.Null);
            Assert.That(allTransforms.Select(item =>
                    item.GetComponent(layoutType))
                .Where(item => item != null), Is.Empty);

            RectTransform battleField = allTransforms.Single(item =>
                item.name == "Right_Battle_Field") as RectTransform;

            UAAuthoritativeZonePanelUI[] zonePanels = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAAuthoritativeZonePanelUI>(true))
                .ToArray();
            Assert.That(zonePanels, Has.Length.EqualTo(2));
            var panelsByKey = zonePanels.ToDictionary(panel =>
                new SerializedObject(panel).FindProperty("panelKey")
                    .stringValue);
            Assert.That(panelsByKey.Keys,
                Is.EquivalentTo(new[] { "Player", "Opponent" }));
            foreach (UAAuthoritativeZonePanelUI panel in zonePanels)
            {
                var panelState = new SerializedObject(panel);
                foreach (string fieldName in new[]
                {
                    "modalUI", "deckCountText", "graveyardCountText",
                    "removeAreaCountText", "graveyardButton",
                    "removeAreaButton"
                })
                {
                    Assert.That(panelState.FindProperty(fieldName)
                        .objectReferenceValue, Is.Not.Null,
                        $"{panel.name}.{fieldName}");
                }
            }
            AssertMirroredZoneCenters(battleField,
                panelsByKey["Player"], panelsByKey["Opponent"]);
            Assert.That(drawButtons[0].GetSiblingIndex(),
                Is.EqualTo(passBlocks[0].GetSiblingIndex() + 1));
            Transform nextPhase = allTransforms.Single(item =>
                item.name == "Switch Phase Button");
            Assert.That(nextPhase.GetComponentInChildren<TextMeshProUGUI>(
                true).text, Is.EqualTo("Next phase"));
        }

        [Test]
        public void BattleZoneTilesMatchReferenceUiAtAuthoredPlayerPositions()
        {
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();
            FYP.UA.Editor.UANetworkSceneBuilder.EnsureBattlePassBlockButton();

            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
            UAAuthoritativeZonePanelUI[] panels = roots.SelectMany(root =>
                root.GetComponentsInChildren<UAAuthoritativeZonePanelUI>(true))
                .ToArray();
            var byKey = panels.ToDictionary(panel => new SerializedObject(panel)
                .FindProperty("panelKey").stringValue);
            Assert.That(byKey.Keys, Is.EquivalentTo(new[] { "Player", "Opponent" }));
            UAAuthoritativeZonePanelUI player = byKey["Player"];
            UAAuthoritativeZonePanelUI opponent = byKey["Opponent"];

            Assert.That(GetZoneTileRect(player, "deckCountText").anchorMin,
                Is.EqualTo(new Vector2(0.75f, 0.48f)));
            Assert.That(GetZoneTileRect(player, "graveyardButton").anchorMin,
                Is.EqualTo(new Vector2(0.75f, 0.30f)));
            Assert.That(GetZoneTileRect(player, "removeAreaButton").anchorMin,
                Is.EqualTo(new Vector2(0.25f, 0.30f)));
            foreach (string fieldName in new[]
            {
                "deckCountText", "graveyardButton", "removeAreaButton"
            })
            {
                Assert.That(GetZoneTileRect(player, fieldName).sizeDelta,
                    Is.EqualTo(new Vector2(100f, 140f)), fieldName);
            }

            AssertZoneTile(GetZoneTileRect(player, "deckCountText"),
                GetZoneTileRect(opponent, "deckCountText"), "Deck", false);
            AssertZoneTile(GetZoneTileRect(player, "graveyardButton"),
                GetZoneTileRect(opponent, "graveyardButton"), "Graveyard", true);
            AssertZoneTile(GetZoneTileRect(player, "removeAreaButton"),
                GetZoneTileRect(opponent, "removeAreaButton"), "Remove", true);

            Assert.That((player.GetComponent<UABattleZonePanelUI>()).enabled,
                Is.False);
            UABattlePresenter presenter = roots.SelectMany(root =>
                root.GetComponentsInChildren<UABattlePresenter>(true)).Single();
            SerializedObject presenterState = new SerializedObject(presenter);
            Assert.That(presenterState.FindProperty("localZonePanelProvider")
                .objectReferenceValue, Is.EqualTo(player));
            Assert.That(presenterState.FindProperty("opponentZonePanelProvider")
                .objectReferenceValue, Is.EqualTo(opponent));
            Assert.That(presenterState.FindProperty("playerDeck")
                .objectReferenceValue,
                Is.EqualTo(GetZoneTileRect(player, "deckCountText")));
            Assert.That(presenterState.FindProperty("playerOutside")
                .objectReferenceValue,
                Is.EqualTo(GetZoneTileRect(player, "graveyardButton")));
            Assert.That(presenterState.FindProperty("playerRemoved")
                .objectReferenceValue,
                Is.EqualTo(GetZoneTileRect(player, "removeAreaButton")));
            Assert.That(presenterState.FindProperty("opponentDeck")
                .objectReferenceValue,
                Is.EqualTo(GetZoneTileRect(opponent, "deckCountText")));
            Assert.That(presenterState.FindProperty("opponentOutside")
                .objectReferenceValue,
                Is.EqualTo(GetZoneTileRect(opponent, "graveyardButton")));
            Assert.That(presenterState.FindProperty("opponentRemoved")
                .objectReferenceValue,
                Is.EqualTo(GetZoneTileRect(opponent, "removeAreaButton")));

            Transform phase = roots.SelectMany(root =>
                root.GetComponentsInChildren<Transform>(true)).Single(item =>
                item.name == "Phase Section");
            Assert.That(((RectTransform)phase).anchoredPosition,
                Is.EqualTo(new Vector2(627.8f, -170f)));
            Assert.That(((RectTransform)opponent.transform).anchoredPosition,
                Is.EqualTo(Vector2.zero));
            TMP_FontAsset simHei = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Fonts/SimHei SDF.asset");
            Assert.That(simHei, Is.Not.Null);
            foreach (TMP_Text text in roots.SelectMany(root =>
                root.GetComponentsInChildren<TMP_Text>(true)))
            {
                if (text.font == simHei)
                    Assert.That(text.fontSharedMaterial,
                        Is.EqualTo(simHei.material), text.name);
            }
        }

        private static RectTransform GetZoneTileRect(
            UAAuthoritativeZonePanelUI panel, string fieldName)
        {
            Component control = new SerializedObject(panel).FindProperty(fieldName)
                .objectReferenceValue as Component;
            Assert.That(control, Is.Not.Null, fieldName);
            return fieldName == "deckCountText"
                ? control.transform.parent as RectTransform
                : control.transform as RectTransform;
        }

        private static void AssertZoneTile(RectTransform player,
            RectTransform opponent, string title, bool interactive)
        {
            foreach (RectTransform tile in new[] { player, opponent })
            {
                Image background = tile.GetComponent<Image>();
                Assert.That(background, Is.Not.Null, title);
                Assert.That(background.color, Is.EqualTo(
                    new Color(0.12f, 0.17f, 0.24f, 0.9f)), title);
                TMP_Text label = tile.Find("Label").GetComponent<TMP_Text>();
                TMP_Text count = tile.Find("Count").GetComponent<TMP_Text>();
                Assert.That(label.text, Is.EqualTo(title));
                Assert.That(count, Is.Not.Null);
                Assert.That(tile.GetComponents<Button>(), interactive
                    ? Has.Length.EqualTo(1) : Is.Empty, title);
                Assert.That(tile.childCount, Is.EqualTo(2), title);
            }
        }

        private static void AssertSingle<T>(GameObject[] roots)
            where T : Component
        {
            Assert.That(roots.SelectMany(root =>
                root.GetComponentsInChildren<T>(true)).Count(), Is.EqualTo(1));
        }

        private static void AssertMirroredZoneCenters(RectTransform battleField,
            UAAuthoritativeZonePanelUI player,
            UAAuthoritativeZonePanelUI opponent)
        {
            var playerState = new SerializedObject(player);
            var opponentState = new SerializedObject(opponent);
            foreach (string fieldName in new[]
            {
                "deckCountText", "graveyardButton", "removeAreaButton"
            })
            {
                Component playerControl = playerState.FindProperty(fieldName)
                    .objectReferenceValue as Component;
                Component opponentControl = opponentState.FindProperty(fieldName)
                    .objectReferenceValue as Component;
                RectTransform playerRect = fieldName == "deckCountText"
                    ? playerControl.transform.parent as RectTransform
                    : playerControl.transform as RectTransform;
                RectTransform opponentRect = fieldName == "deckCountText"
                    ? opponentControl.transform.parent as RectTransform
                    : opponentControl.transform as RectTransform;
                Vector3 playerCenter = battleField.InverseTransformPoint(
                    playerRect.TransformPoint(playerRect.rect.center));
                Vector3 opponentCenter = battleField.InverseTransformPoint(
                    opponentRect.TransformPoint(opponentRect.rect.center));
                Assert.That(opponentCenter.x,
                    Is.EqualTo(playerCenter.x).Within(0.5f), fieldName);
                Assert.That(opponentCenter.y,
                    Is.EqualTo(-playerCenter.y).Within(0.5f), fieldName);
            }
        }
    }
}
