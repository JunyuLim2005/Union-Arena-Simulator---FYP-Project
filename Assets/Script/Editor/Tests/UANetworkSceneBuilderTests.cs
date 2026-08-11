using System.Linq;
using FYP.UA.Presentation;
using NUnit.Framework;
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

        private static void AssertSingle<T>(GameObject[] roots)
            where T : Component
        {
            Assert.That(roots.SelectMany(root =>
                root.GetComponentsInChildren<T>(true)).Count(), Is.EqualTo(1));
        }
    }
}
