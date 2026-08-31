using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace FYP.CardContent.Editor
{
    public static class CardContentBuildSceneOrder
    {
        public const string CardContentBootstrapScenePath =
            "Assets/Scenes/UA/Card Content Download Bootstrap.unity";
        public const string NetworkBootstrapScenePath =
            "Assets/Scenes/UA/UA Network Bootstrap.unity";
        public const string BattleScenePath =
            "Assets/Scenes/UA/UA Battle Zone.unity";
        public const string DeckBuilderScenePath =
            "Assets/Scenes/UA/UA Deck Builder Scene.unity";

        private static readonly ReadOnlyCollection<string> ScenePaths =
            Array.AsReadOnly(new[]
            {
                CardContentBootstrapScenePath,
                NetworkBootstrapScenePath,
                BattleScenePath,
                DeckBuilderScenePath
            });

        public static IReadOnlyList<string> Paths => ScenePaths;
    }
}
