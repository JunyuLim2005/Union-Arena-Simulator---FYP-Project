using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEditor;

namespace FYP.CardContent.Tests.EditMode
{
    public sealed class CardContentBootstrapSceneBuilderTests
    {
        private const string BattleScenePath =
            "Assets/Scenes/UA/UA Battle Zone.unity";

        [Test]
        public void SharedBuildSceneOrderMatchesIndependentExpectedContract()
        {
            CollectionAssert.AreEqual(new[]
            {
                "Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity",
                "Assets/Scenes/UA/UA Main Menu.unity",
                "Assets/Scenes/UA/UA Network Bootstrap.unity",
                "Assets/Scenes/UA/UA Online Lobby.unity",
                "Assets/Scenes/UA/UA Battle Zone.unity",
                "Assets/Scenes/UA/UA Deck Builder Scene.unity"
            }, FYP.CardContent.Editor.CardContentBuildSceneOrder.Paths);
        }

        [Test]
        public void CurrentBuildSettingsContainOnlySixEnabledScenes()
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;

            Assert.That(scenes, Has.Length.EqualTo(6));
            Assert.That(scenes.All(scene => scene.enabled), Is.True);
            CollectionAssert.AreEqual(new[]
            {
                "Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity",
                "Assets/Scenes/UA/UA Main Menu.unity",
                "Assets/Scenes/UA/UA Network Bootstrap.unity",
                "Assets/Scenes/UA/UA Online Lobby.unity",
                "Assets/Scenes/UA/UA Battle Zone.unity",
                "Assets/Scenes/UA/UA Deck Builder Scene.unity"
            }, scenes.Select(scene => scene.path));
        }

        [Test]
        public void CardContentChineseUiTextIsCoveredByTheConfiguredFont()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Fonts/NotoSansJP-VariableFont_wght SDF.asset");

            Assert.That(font, Is.Not.Null);
            Assert.That(font.atlasPopulationMode,
                Is.EqualTo(AtlasPopulationMode.Dynamic));
            Assert.That(font.sourceFontFile, Is.Not.Null);
            const string text =
                "卡图内容准备正在检查检测到移动网络确认后开始下载是否继续重试退出当前资源包验证已就绪更新失败使用安装的版本存储空间不足无法首次必须完成";
            foreach (char character in text.Distinct())
                Assert.That(font.sourceFontFile.HasCharacter(character),
                    Is.True, "Missing glyph: " + character);
        }

        [Test]
        public void BuilderRunsTwiceWithoutChangingBattleSceneAndWritesExactOrder()
        {
            byte[] battleBefore = File.ReadAllBytes(BattleScenePath);
            byte[] comparisonBefore = File.ReadAllBytes(
                FYP.CardContent.Editor.CardContentBuildSceneOrder
                    .CardContentComparisonScenePath);

            FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.Build();
            byte[] firstScene = File.ReadAllBytes(
                FYP.CardContent.Editor.CardContentBootstrapSceneBuilder
                    .ScenePath);
            FYP.CardContent.Editor.CardContentBootstrapSceneBuilder.Build();
            byte[] secondScene = File.ReadAllBytes(
                FYP.CardContent.Editor.CardContentBootstrapSceneBuilder
                    .ScenePath);

            CollectionAssert.AreEqual(battleBefore,
                File.ReadAllBytes(BattleScenePath));
            CollectionAssert.AreEqual(comparisonBefore, File.ReadAllBytes(
                FYP.CardContent.Editor.CardContentBuildSceneOrder
                    .CardContentComparisonScenePath),
                "The comparison scene must remain byte-identical.");
            CollectionAssert.AreEqual(firstScene, secondScene,
                "Repeated builds must serialize byte-identical scene YAML.");
            FYP.CardContent.Editor.CardContentBootstrapSceneBuilder
                .BuildTwiceAndValidate();
            CollectionAssert.AreEqual(new[]
            {
                "Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity",
                "Assets/Scenes/UA/UA Main Menu.unity",
                "Assets/Scenes/UA/UA Network Bootstrap.unity",
                "Assets/Scenes/UA/UA Online Lobby.unity",
                "Assets/Scenes/UA/UA Battle Zone.unity",
                "Assets/Scenes/UA/UA Deck Builder Scene.unity"
            }, EditorBuildSettings.scenes.Select(scene => scene.path));
        }
    }
}
