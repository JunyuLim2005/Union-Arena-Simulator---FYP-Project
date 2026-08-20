using System;
using System.Linq;
using FYP.UA.Presentation;
using NUnit.Framework;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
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
            CollectionAssert.AreEqual(new[]
            {
                "Assets/Scenes/UA/UA Network Bootstrap.unity",
                "Assets/Scenes/UA/UA Battle Zone.unity",
                "Assets/Scenes/UA/UA Deck Builder Scene.unity"
            }, EditorBuildSettings.scenes.Select(item => item.path));
        }

        [Test]
        public void BattleButtonAndLayoutBuilderRunsTwiceWithoutDuplicates()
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
            Assert.That(opponentAp.transform.parent.name,
                Is.EqualTo("Right_Battle_Field"));
            Assert.That(opponentAp.rectTransform.anchoredPosition,
                Is.EqualTo(new Vector2(-380f, -275f)));
            Transform playerHand = allTransforms.Single(item =>
                item.name == "Player_Hand_Area");
            Assert.That(((RectTransform)playerHand).anchoredPosition.y,
                Is.EqualTo(-760f));
            Assert.That(drawButtons[0].GetSiblingIndex(),
                Is.EqualTo(passBlocks[0].GetSiblingIndex() + 1));
            Transform nextPhase = allTransforms.Single(item =>
                item.name == "Switch Phase Button");
            Assert.That(nextPhase.GetComponentInChildren<TextMeshProUGUI>(
                true).text, Is.EqualTo("Next Phase"));
        }

        private static void AssertSingle<T>(GameObject[] roots)
            where T : Component
        {
            Assert.That(roots.SelectMany(root =>
                root.GetComponentsInChildren<T>(true)).Count(), Is.EqualTo(1));
        }
    }
}
