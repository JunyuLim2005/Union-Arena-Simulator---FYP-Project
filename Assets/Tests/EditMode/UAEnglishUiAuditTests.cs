using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using FYP.CardContent.Editor;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.UA.Tests.EditMode
{
    public sealed class UAEnglishUiAuditTests
    {
        private const string BattleEffectBodyPath =
            "Canvas/Root_Horizontal_Layout/Left_Detail_Panel/Scroll View/Viewport/Content/CardEffectText";
        private const string DeckEffectBodyPath =
            "Canvas/CardDetailPanel/Scroll View/Viewport/Content/CardEffectText";

        [TestCase("Canvas/Background/Actions/LAN Battle/Label", "LAN Battle")]
        [TestCase("Canvas/Background/Actions/Online Battle Button/Label", "Online Battle")]
        public void RequestedMainMenuNamesStayExactAndOnlyTheirOwnLabelsAreExempt(string hierarchyPath, string copy)
        {
            Scene scene = EditorSceneManager.OpenScene(CardContentBuildSceneOrder.MainMenuScenePath,
                OpenSceneMode.Single);
            Assert.That(UiStrings(scene).Single(value => value.Path == hierarchyPath).Value, Is.EqualTo(copy));
            Assert.That(IsApprovedMainMenuDisplayCopy(CardContentBuildSceneOrder.MainMenuScenePath,
                new UiString(hierarchyPath, copy)), Is.True);
            Assert.That(IsApprovedMainMenuDisplayCopy(CardContentBuildSceneOrder.MainMenuScenePath,
                new UiString(hierarchyPath, copy + " Now")), Is.False);
            Assert.That(IsApprovedMainMenuDisplayCopy(CardContentBuildSceneOrder.MainMenuScenePath,
                new UiString(hierarchyPath + "/Injected", copy)), Is.False);
            Assert.That(IsApprovedMainMenuDisplayCopy(CardContentBuildSceneOrder.BattleScenePath,
                new UiString(hierarchyPath, copy)), Is.False);
        }

        [TestCase(CardContentBuildSceneOrder.TutorialBootstrapScenePath, "Canvas/Background/Tutorial panel/Title", "Preparing Tutorial")]
        [TestCase(CardContentBuildSceneOrder.TutorialBootstrapScenePath, "Canvas/Background/Tutorial panel/Message", "Loading the fixed EVA lesson…")]
        [TestCase(CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Title", "Read a Card")]
        [TestCase(CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Body", "Required energy\nLook at the number and color at the top left. Misato Katsuragi requires 0 energy, so you can play her without any Energy Line cards. Energy is a requirement and is not spent when playing a card.")]
        [TestCase(CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Recovery controls/Retry Step/Label", "Retry Step")]
        [TestCase(CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Modal actions/Restart Tutorial/Label", "Restart Tutorial")]
        [TestCase(CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Modal actions/Exit to Main Menu/Label", "Exit to Main Menu")]
        [TestCase(CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Summary modal/Play Again/Label", "Play Again")]
        [TestCase(CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Trigger cards/Trigger source/Caption", "Source · Misato Katsuragi\nUA44BT/EVA-1-084C\n[Draw] Draw 1 card.")]
        [TestCase(CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Trigger cards/Drawn card/Caption", "Drawn card\nUA44BT/EVA-1-074U")]
        public void TutorialExactCopyExceptionRejectsNearbyCopyAndOtherLocations(string scenePath, string hierarchyPath, string copy)
        {
            MethodInfo approved = typeof(UAEnglishUiAuditTests).GetMethod("IsApprovedTutorialDisplayCopy", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(approved, Is.Not.Null);
            Assert.That(approved.Invoke(null, new object[] { scenePath, new UiString(hierarchyPath, copy) }), Is.True);
            Assert.That(approved.Invoke(null, new object[] { scenePath, new UiString(hierarchyPath, copy + " Now") }), Is.False);
            Assert.That(approved.Invoke(null, new object[] { scenePath, new UiString(hierarchyPath + "/Injected", copy) }), Is.False);
            Assert.That(approved.Invoke(null, new object[] { CardContentBuildSceneOrder.MainMenuScenePath, new UiString(hierarchyPath, copy) }), Is.False);
        }

        [Test]
        public void AllRuntimeSceneUiCopyIsEnglishExceptCardEffectBodies()
        {
            foreach (string path in CardContentBuildSceneOrder.Paths)
            {
                Scene scene = EditorSceneManager.OpenScene(path,
                    OpenSceneMode.Single);
                foreach (UiString uiString in UiStrings(scene))
                    Assert.That(uiString.Value, Does.Not.Match(
                        "[\\p{IsCJKUnifiedIdeographs}\\p{IsHiragana}\\p{IsKatakana}]"),
                        path + ": " + uiString.Path + ": " + uiString.Value);
            }
        }

        [Test]
        public void EveryActualSceneOwnedUiStringUsesSentenceCase()
        {
            var violations = new List<string>();
            foreach (string path in CardContentBuildSceneOrder.Paths)
            {
                Scene scene = EditorSceneManager.OpenScene(path,
                    OpenSceneMode.Single);
                foreach (UiString uiString in UiStrings(scene))
                    if (!IsApprovedMatchResultDisplayCopy(uiString) &&
                        !IsApprovedMainMenuDisplayCopy(path, uiString) &&
                        !IsApprovedTutorialDisplayCopy(path, uiString) &&
                        !IsApprovedModernDisplayCopy(path, uiString) &&
                        !SceneCopyIsSentenceCase(uiString.Value))
                        violations.Add(path + ": " + uiString.Path + ": " +
                            uiString.Value);
            }
            Assert.That(violations, Is.Empty, string.Join("\n", violations));
        }

        [Test]
        public void OnlineLobbyUsesRequiredEnglishCopy()
        {
            const string onlinePath = "Assets/Scenes/UA/UA Online Lobby.unity";
            Scene scene = EditorSceneManager.OpenScene(onlinePath, OpenSceneMode.Single);
            string[] copy = UiStrings(scene).Select(item => item.Value).ToArray();
            foreach (string label in new[]
            {
                "Online lobby", "Player name", "Room name", "Create room",
                "Public rooms", "Refresh", "Back", "Ready", "Leave room",
                "No rooms available", "Creating room"
            })
                Assert.That(copy, Does.Contain(label), label);
            foreach (string value in copy.Where(value =>
                         !string.IsNullOrWhiteSpace(value)))
                Assert.That(value, Does.Not.Match(
                    "[\\p{IsCJKUnifiedIdeographs}\\p{IsHiragana}\\p{IsKatakana}]"),
                    value);
        }

        [Test]
        public void ProductionSelectionCopyNeverUsesConfirmSelection()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)
                .FullName;
            foreach (string path in new[]
            {
                "Assets/Script/Battle/UA/UAActionExecutor.cs",
                "Assets/Script/Network/Presentation/" +
                    "UAEffectSessionPresenter.cs"
            })
            {
                Assert.That(File.ReadAllText(Path.Combine(projectRoot, path)),
                    Does.Not.Contain("\"Confirm selection\""), path);
            }
        }

        [Test]
        public void ProductionSelectionCopyNeverHumanizesLegacyStepIds()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)
                .FullName;
            string effectPresenter = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Script/Network/Presentation/" +
                "UAEffectSessionPresenter.cs"));
            string battlePresenter = File.ReadAllText(Path.Combine(projectRoot,
                "Assets/Script/Network/Presentation/UABattlePresenter.cs"));

            Assert.That(effectPresenter, Does.Not.Contain(
                "$\"{currentSession.StepId} \""));
            Assert.That(battlePresenter, Does.Not.Contain(
                "HumanizeStatusToken(snapshot.PendingEffectSession.StepId)"));
        }

        [TestCase("Network Lobby")]
        [TestCase("Deck Builder")]
        [TestCase("DRAW PHASE")]
        [TestCase("deck builder")]
        public void InjectedTitleCaseUiStringFailsSentenceCaseAudit(
            string injectedValue)
        {
            var injected = new UiString("Canvas/Injected", injectedValue);
            Assert.Throws<AssertionException>(() => Assert.That(
                SceneCopyIsSentenceCase(injected.Value), Is.True,
                injected.Path + ": " + injected.Value));
        }

        [TestCase(CardContentBuildSceneOrder.BattleScenePath,
            BattleEffectBodyPath, "UABattleDetailPanel", "effectText")]
        [TestCase(CardContentBuildSceneOrder.DeckBuilderScenePath,
            DeckEffectBodyPath, "UADeckBuilderUI", "cardEffectText")]
        public void JapaneseEffectCopyIsBoundToExactDetailBodyOnly(
            string scenePath, string bodyPath, string ownerType,
            string fieldName)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath,
                OpenSceneMode.Single);
            Transform[] transforms = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .ToArray();
            TMP_Text[] bodies = transforms
                .Where(item => UiHierarchyPath(item) == bodyPath)
                .Select(item => item.GetComponent<TMP_Text>())
                .Where(item => item != null)
                .ToArray();
            Assert.That(bodies, Has.Length.EqualTo(1), scenePath);
            MonoBehaviour[] owners = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .Where(item => item != null && item.GetType().Name == ownerType)
                .ToArray();
            Assert.That(owners, Has.Length.EqualTo(1), scenePath);
            FieldInfo field = owners[0].GetType().GetField(fieldName,
                BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            Assert.That(field.GetValue(owners[0]), Is.SameAs(bodies[0]));
            Assert.That(bodyPath, Does.Not.Contain("Selection"));
            Assert.That(bodyPath, Does.Not.Contain("Status"));
        }

        [TestCase("Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity", "Confirm download")]
        [TestCase("Assets/Scenes/UA/Card Content Download Bootstrap UI Link.unity", "Checking card image resources...")]
        [TestCase("Assets/Scenes/UA/UA Main Menu.unity", "Deck builder")]
        [TestCase("Assets/Scenes/UA/UA Main Menu.unity", "Build your deck. Find your opponent.\nBring your favorite characters to the arena.")]
        [TestCase(CardContentBuildSceneOrder.SettingsScenePath, "Settings")]
        [TestCase(CardContentBuildSceneOrder.SettingsScenePath, "BGM volume")]
        [TestCase(CardContentBuildSceneOrder.SettingsScenePath, "SFX volume")]
        [TestCase(CardContentBuildSceneOrder.SettingsScenePath, "Display mode")]
        [TestCase(CardContentBuildSceneOrder.SettingsScenePath, "Keep display changes?")]
        [TestCase(CardContentBuildSceneOrder.SettingsScenePath, "Keep changes")]
        [TestCase("Assets/Scenes/UA/UA Network Bootstrap.unity", "Network lobby")]
        [TestCase("Assets/Scenes/UA/UA Network Bootstrap.unity", "Choose deck · connect · ready")]
        [TestCase("Assets/Scenes/UA/UA Battle Zone.unity", "AP draw")]
        [TestCase("Assets/Scenes/UA/UA Battle Zone.unity", "Skip block")]
        [TestCase("Assets/Scenes/UA/UA Battle Zone.unity", "AP 0/0")]
        [TestCase("Assets/Scenes/UA/UA Battle Zone.unity", "Next phase")]
        [TestCase("Assets/Scenes/UA/UA Battle Zone.unity", "Choose an effect")]
        [TestCase("Assets/Scenes/UA/UA Deck Builder Scene.unity", "Deck count:")]
        [TestCase("Assets/Scenes/UA/UA Deck Builder Scene.unity", "Deck name")]
        [TestCase("Assets/Scenes/UA/UA Deck Builder Scene.unity", "Card type")]
        [TestCase("Assets/Scenes/UA/UA Deck Builder Scene.unity", "Search...")]
        public void FixedSceneOwnedCopyExistsInSentenceCase(string path,
            string label)
        {
            Scene scene = EditorSceneManager.OpenScene(path,
                OpenSceneMode.Single);
            Assert.That(UiStrings(scene).Select(item => item.Value),
                Does.Contain(label), path);
            Assert.That(StartsWithUppercaseLetter(label), Is.True, label);
            Assert.That(HasOrdinarySecondCapital(label), Is.False, label);
        }

        [TestCase("Network Lobby", true)]
        [TestCase("Deck Builder", true)]
        [TestCase("Card Type", true)]
        [TestCase("Current Bundle", true)]
        [TestCase("UA room code", false)]
        [TestCase("LAN TCG simulator", false)]
        [TestCase("Opponent AP", false)]
        public void SceneOwnedLabelsUseEnglishSentenceCase(string label,
            bool hasOrdinarySecondCapital)
        {
            Assert.That(HasOrdinarySecondCapital(label),
                Is.EqualTo(hasOrdinarySecondCapital), label);
        }

        [TestCase("Union Arena")]
        [TestCase("IP draw")]
        [TestCase("LAN TCG simulator")]
        [TestCase("Opponent AP")]
        [TestCase("Opponent BP")]
        [TestCase("UA room code")]
        [TestCase("BGM volume")]
        [TestCase("SFX volume")]
        [TestCase("Test SFX")]
        [TestCase("Setting up the online session and Relay connection.")]
        public void SentenceCaseAuditPreservesProperNounsAndAcronyms(string label)
        {
            Assert.That(SceneCopyIsSentenceCase(label), Is.True, label);
        }

        private static IEnumerable<UiString> UiStrings(Scene scene)
        {
            foreach (Transform transform in scene.GetRootGameObjects()
                         .SelectMany(root => root.GetComponentsInChildren<
                             Transform>(true)))
            {
                string path = UiHierarchyPath(transform);
                if (scene.path == CardContentBuildSceneOrder.BattleScenePath &&
                        path == BattleEffectBodyPath ||
                    scene.path == CardContentBuildSceneOrder.DeckBuilderScenePath &&
                        path == DeckEffectBodyPath)
                    continue;
                TMP_Text tmp = transform.GetComponent<TMP_Text>();
                if (tmp != null)
                    yield return new UiString(path, tmp.text);
                Text text = transform.GetComponent<Text>();
                if (text != null)
                    yield return new UiString(path, text.text);
                InputField input = transform.GetComponent<InputField>();
                if (input?.placeholder is Text placeholder)
                    yield return new UiString(path + "/Placeholder",
                        placeholder.text);
                TMP_InputField tmpInput =
                    transform.GetComponent<TMP_InputField>();
                if (tmpInput?.placeholder is TMP_Text tmpPlaceholder)
                    yield return new UiString(path + "/Placeholder",
                        tmpPlaceholder.text);
                TMP_Dropdown dropdown = transform.GetComponent<TMP_Dropdown>();
                if (dropdown != null)
                    foreach (TMP_Dropdown.OptionData option in dropdown.options)
                        yield return new UiString(path + "/Option",
                            option.text);
            }
        }

        private static bool HasOrdinarySecondCapital(string value)
        {
            foreach (string sentence in Regex.Split(value ?? string.Empty,
                         "[.!?\\r\\n]+"))
            {
                string text = Regex.Replace(sentence,
                    "\\bUnion Arena\\b", "Union arena");
                if (Regex.Matches(text, "\\b[A-Z][a-z]+\\b").Count > 1)
                    return true;
            }
            return false;
        }

        internal static bool SceneCopyIsSentenceCase(string value)
        {
            foreach (string sentence in Regex.Split(value ?? string.Empty,
                         "[.!?\\r\\n]+"))
            {
                MatchCollection words = Regex.Matches(sentence, "\\b[A-Za-z]+\\b");
                if (words.Count == 0)
                    continue;

                if (!char.IsUpper(words[0].Value[0]) ||
                    IsOrdinaryAllCaps(words[0].Value))
                    return false;

                for (int i = 1; i < words.Count; i++)
                {
                    string word = words[i].Value;
                    string previous = words[i - 1].Value;
                    bool properNoun = previous == "Union" && word == "Arena" ||
                        word == "Relay";
                    if (properNoun || IsAllowedAcronym(word))
                        continue;

                    if (IsOrdinaryAllCaps(word) ||
                        char.IsUpper(word[0]) && word.Skip(1).Any(char.IsLower))
                        return false;
                }
            }

            return true;
        }

        private static bool IsAllowedAcronym(string word) =>
            word is "IP" or "LAN" or "AP" or "BP" or "UA" or "TCG" or "BGM" or "SFX";

        private static bool IsApprovedMatchResultDisplayCopy(UiString value) =>
            value.Path.Contains("Match Result Modal") && value.Value is
                "VICTORY" or "DEFEAT" or "Return to Lobby" or
                "View Battlefield";

        // Preserve the user's exact button names at their existing scene locations.
        private static bool IsApprovedModernDisplayCopy(string scenePath, UiString value)
        {
            if (scenePath == CardContentBuildSceneOrder.BattleScenePath &&
                (value.Path == "Canvas/Modern Battle Header/Modern Brand" && value.Value == "UNION ARENA" ||
                 value.Path == "Canvas/Modern Battle Header/Modern Arena Title" && value.Value == "THE ARENA" ||
                 value.Path == "Canvas/Modern Battle Board/Modern Divider" && value.Value == "UNION ARENA     /     BATTLE FIELD")) return true;
            string header = scenePath == CardContentBuildSceneOrder.CardContentBootstrapScenePath
                ? "Card Content Canvas/Modern Header/" : "Canvas/Modern Header/";
            if (value.Path == header + "Modern Brand") return value.Value == "UNION ARENA";
            if (value.Path == header + "Modern Page")
                return value.Value is "MAIN MENU" or "DECK BUILDER" or "LAN BATTLE" or "ONLINE BATTLE" or
                    "SETTINGS" or "LEARN TO PLAY" or "CARD CONTENT";
            if (value.Path == header + "Modern Caption")
                return value.Value is "YOUR CARDS. YOUR STRATEGY." or "BUILD YOUR ADVANTAGE" or
                    "SAME NETWORK. REAL COMPETITION." or "FIND YOUR NEXT OPPONENT" or "MAKE IT YOURS" or
                    "ONE DECISION AT A TIME" or "PREPARING YOUR ARENA";
            if (scenePath == CardContentBuildSceneOrder.MainMenuScenePath)
                return value.Path == "Canvas/Background/Identity/Title" && value.Value == "EVERY CARD.\nA NEW POSSIBILITY." ||
                    value.Path == "Canvas/Background/Actions/Menu title" && value.Value == "CHOOSE YOUR NEXT MOVE";
            if (scenePath == CardContentBuildSceneOrder.NetworkBootstrapScenePath)
                return value.Path == "Canvas/Background/Lobby panel/Title" && value.Value == "LOCAL NETWORK PLAY" ||
                    value.Path == "Canvas/Background/Lobby panel/Modern Host Title" && value.Value == "HOST A MATCH" ||
                    value.Path == "Canvas/Background/Lobby panel/Modern Join Title" && value.Value == "JOIN A MATCH";
            return scenePath == CardContentBuildSceneOrder.OnlineLobbyScenePath &&
                value.Path == "Canvas/Background/Lobby panel/Title" && value.Value == "FIND YOUR NEXT OPPONENT";
        }

        private static bool IsApprovedMainMenuDisplayCopy(string scenePath, UiString value) =>
            scenePath == CardContentBuildSceneOrder.MainMenuScenePath &&
            ((value.Path == "Canvas/Background/Actions/LAN Battle/Label" && value.Value == "LAN Battle") ||
             (value.Path == "Canvas/Background/Actions/Online Battle Button/Label" && value.Value == "Online Battle"));

        // Tutorial specifications require these exact captions; location and copy are both exact.
        private static bool IsApprovedTutorialDisplayCopy(string scenePath, UiString value) =>
            (scenePath, value.Path, value.Value) switch
            {
                (CardContentBuildSceneOrder.TutorialBootstrapScenePath, "Canvas/Background/Tutorial panel/Title", "Preparing Tutorial") => true,
                (CardContentBuildSceneOrder.TutorialBootstrapScenePath, "Canvas/Background/Tutorial panel/Message", "Loading the fixed EVA lesson…") => true,
                (CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Title", "Read a Card") => true,
                (CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Body", "Required energy\nLook at the number and color at the top left. Misato Katsuragi requires 0 energy, so you can play her without any Energy Line cards. Energy is a requirement and is not spent when playing a card.") => true,
                (CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Recovery controls/Retry Step/Label", "Retry Step") => true,
                (CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Modal actions/Restart Tutorial/Label", "Restart Tutorial") => true,
                (CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Modal actions/Exit to Main Menu/Label", "Exit to Main Menu") => true,
                (CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Summary modal/Play Again/Label", "Play Again") => true,
                (CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Trigger cards/Trigger source/Caption", "Source · Misato Katsuragi\nUA44BT/EVA-1-084C\n[Draw] Draw 1 card.") => true,
                (CardContentBuildSceneOrder.BattleScenePath, "Canvas/Tutorial Overlay/Coach card/Trigger cards/Drawn card/Caption", "Drawn card\nUA44BT/EVA-1-074U") => true,
                _ => false
            };

        private static bool IsOrdinaryAllCaps(string word) =>
            word.Length > 1 && word.All(character =>
                !char.IsLetter(character) || !char.IsLower(character)) &&
            word.Any(char.IsLetter) && !IsAllowedAcronym(word);

        private static bool StartsWithUppercaseLetter(string value)
        {
            Match first = Regex.Match(value ?? string.Empty, "[A-Za-z]");
            return first.Success && char.IsUpper(first.Value[0]);
        }

        private static string UiHierarchyPath(Transform transform)
        {
            var parts = new Stack<string>();
            for (Transform current = transform; current != null;
                 current = current.parent)
                parts.Push(current.name);
            return string.Join("/", parts);
        }

        private readonly struct UiString
        {
            public UiString(string path, string value)
            {
                Path = path;
                Value = value;
            }

            public string Path { get; }
            public string Value { get; }
        }
    }
}
