using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace FYP.CardContent.Editor
{
    public static class CardContentBuildSceneOrder
    {
        public const string CardContentComparisonScenePath =
            "Assets/Scenes/UA/Card Content Download Bootstrap.unity";
        public const string CardContentBootstrapScenePath =
            "Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity";
        public const string MainMenuScenePath =
            "Assets/Scenes/UA/UA Main Menu.unity";
        public const string SettingsScenePath =
            "Assets/Scenes/UA/UA Settings.unity";
        public const string TutorialBootstrapScenePath =
            "Assets/Scenes/UA/UA Tutorial Bootstrap.unity";
        public const string NetworkBootstrapScenePath =
            "Assets/Scenes/UA/UA Network Bootstrap.unity";
        public const string OnlineLobbyScenePath =
            "Assets/Scenes/UA/UA Online Lobby.unity";
        public const string BattleScenePath =
            "Assets/Scenes/UA/UA Battle Zone.unity";
        public const string DeckBuilderScenePath =
            "Assets/Scenes/UA/UA Deck Builder Scene.unity";
        public const string MyDecksScenePath =
            "Assets/Scenes/UA/UA My Decks.unity";

        private static readonly ReadOnlyCollection<string> ScenePaths =
            Array.AsReadOnly(new[]
            {
                CardContentBootstrapScenePath,
                MainMenuScenePath,
                SettingsScenePath,
                TutorialBootstrapScenePath,
                NetworkBootstrapScenePath,
                OnlineLobbyScenePath,
                BattleScenePath,
                MyDecksScenePath,
                DeckBuilderScenePath
            });

        public static IReadOnlyList<string> Paths => ScenePaths;
    }
}
