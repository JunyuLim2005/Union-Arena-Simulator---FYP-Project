using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore;
using FYP.UA.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace FYP.UA.Networking.Tests
{
    public sealed class UATutorialBootstrapRuntimeOwnerTests
    {
        private readonly List<GameObject> cleanup = new();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Scene testScene = SceneManager.CreateScene("Tutorial owner tests " + Guid.NewGuid().ToString("N"));
            SceneManager.SetActiveScene(testScene);
            Scene[] previousScenes = Enumerable.Range(0, SceneManager.sceneCount)
                .Select(SceneManager.GetSceneAt).Where(scene => scene.handle != testScene.handle &&
                    (scene.name == "UA Battle Zone" ||
                     scene.name.StartsWith("Tutorial owner tests ", StringComparison.Ordinal))).ToArray();
            foreach (Scene scene in previousScenes)
                if (scene.IsValid() && scene.isLoaded)
                    yield return SceneManager.UnloadSceneAsync(scene);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject item in cleanup)
                if (item != null) UnityEngine.Object.DestroyImmediate(item);
            cleanup.Clear();
        }

        [UnityTest]
        public IEnumerator ValidDeckCreatesOrderedStartedMatchAndLoadsBattle()
        {
            var loads = new List<string>();
            MatchState created = null;
            Component owner = CreateOwner();
            Configure(owner, Deck, Restrictions, loads.Add, state => created = state);

            Begin(owner);

            Assert.That(loads, Is.EqualTo(new[] { "UA Battle Zone" }));
            Assert.That(created, Is.Not.Null);
            Assert.That(created.Revision, Is.EqualTo(3));
            Assert.That(created.PendingDecision, Is.Null);
            Assert.That(created.Player(0).Hand.Count, Is.EqualTo(7));
            Assert.That(created.Player(0).Hand.Select(card => card.DefinitionId),
                Is.EqualTo(new[] { UATutorialDeckOrder.Eva069, UATutorialDeckOrder.Eva069,
                    UATutorialDeckOrder.Eva071, UATutorialDeckOrder.Eva074,
                    UATutorialDeckOrder.Eva080, UATutorialDeckOrder.Eva094,
                    UATutorialDeckOrder.Eva100 }));
            Assert.That(created.Player(1).Life[0].DefinitionId, Is.EqualTo(UATutorialDeckOrder.Eva069));
            yield break;
        }

        [UnityTest]
        public IEnumerator MissingDeckDoesNotLoadBattle()
        {
            var loads = new List<string>();
            Component owner = CreateOwner();
            var titleObject = Track(new GameObject("Title", typeof(TextMeshProUGUI)));
            var messageObject = Track(new GameObject("Message", typeof(TextMeshProUGUI)));
            Component ui = Track(new GameObject("Tutorial UI")).AddComponent(
                Type.GetType("FYP.UA.Presentation.UATutorialBootstrapUI, FYP.UA.Presentation", true));
            SetField(ui, "titleText", titleObject.GetComponent<TMP_Text>());
            SetField(ui, "messageText", messageObject.GetComponent<TMP_Text>());
            SetField(owner, "bootstrapUI", ui);
            Configure(owner, () => null, Restrictions, loads.Add, _ => { });

            Begin(owner);

            Assert.That(loads, Is.Empty);
            Assert.That(titleObject.GetComponent<TMP_Text>().text, Is.EqualTo("Preparing Tutorial"));
            Assert.That(messageObject.GetComponent<TMP_Text>().text,
                Is.EqualTo("Tutorial could not be prepared."));
            yield break;
        }

        [UnityTest]
        public IEnumerator InvalidDeckDoesNotLoadBattle()
        {
            var loads = new List<string>();
            EvaRedDeckDefinition source = Deck();
            Component owner = CreateOwner();
            Configure(owner, () => new EvaRedDeckDefinition(
                Enumerable.Repeat(source.CardIds[0], 50), source.Catalog,
                "invalid-tutorial-test"), Restrictions, loads.Add, _ => { });

            Begin(owner);

            Assert.That(loads, Is.Empty);
            yield break;
        }

        [UnityTest]
        public IEnumerator RestartCreatesNewMatchAndReloadsBattle()
        {
            var loads = new List<string>();
            var states = new List<MatchState>();
            Component owner = CreateOwner();
            Configure(owner, Deck, Restrictions, loads.Add, states.Add);
            Begin(owner);
            Invoke(owner, "RestartTutorial");

            Assert.That(loads, Is.EqualTo(new[] { "UA Battle Zone", "UA Battle Zone" }));
            Assert.That(states, Has.Count.EqualTo(2));
            Assert.That(states[1], Is.Not.SameAs(states[0]));
            Assert.That(states[1].MatchId, Is.Not.EqualTo(states[0].MatchId));
            Assert.That(states[1].Revision, Is.EqualTo(3));
            Assert.That(states[1].Player(0).Hand.Select(card => card.Definition.CardId),
                Is.EqualTo(states[0].Player(0).Hand.Select(card => card.Definition.CardId)));
            yield break;
        }

        [Test]
        public void RestartUsesValidatedProductionDeckAfterBootstrapDatabaseIsDestroyed()
        {
            var loads = new List<string>();
            var states = new List<MatchState>();
            Component owner = CreateOwner();
            var databaseObject = Track(new GameObject("Bootstrap production database"));
            Component database = databaseObject.AddComponent(
                Type.GetType("UACardDatabase, Assembly-CSharp", true));
            var deckJson = new TextAsset(File.ReadAllText(Path.Combine(
                Application.dataPath, "Decks/UA/Eva Red.json")));
            try
            {
                SetField(owner, "evaRedDeckJson", deckJson);
                SetField(owner, "restrictionSnapshot", Resources.Load<TextAsset>(
                    "UA-Rules/card_usage_restrictions_jp"));
                SetField(owner, "cardDatabase", database);
                Configure(owner, null, null, loads.Add, states.Add);
                Begin(owner);
                Assert.That(states, Has.Count.EqualTo(1), "Production resources must prepare successfully.");
                UnityEngine.Object.DestroyImmediate(databaseObject);

                Invoke(owner, "RestartTutorial");

                Assert.That(loads, Is.EqualTo(new[] { "UA Battle Zone", "UA Battle Zone" }));
                Assert.That(states, Has.Count.EqualTo(2));
                Assert.That(states[1], Is.Not.SameAs(states[0]));
                Assert.That(states[1].MatchId, Is.Not.EqualTo(states[0].MatchId));
                Assert.That(states[1].Revision, Is.EqualTo(3));
                Assert.That(states[1].Player(0).Hand.Select(card => card.DefinitionId),
                    Is.EqualTo(states[0].Player(0).Hand.Select(card => card.DefinitionId)));
                Assert.That(states[1].Player(0).Life.Select(card => card.DefinitionId),
                    Is.EqualTo(states[0].Player(0).Life.Select(card => card.DefinitionId)));
                Assert.That(states[1].Player(0).Deck[0].DefinitionId, Is.EqualTo(UATutorialDeckOrder.Eva085));
            }
            finally { UnityEngine.Object.DestroyImmediate(deckJson); }
        }

        [UnityTest]
        public IEnumerator ExitLoadsMainMenuAndDisposesOwner()
        {
            var loads = new List<string>();
            Component owner = CreateOwner();
            Configure(owner, Deck, Restrictions, loads.Add, _ => { });

            Invoke(owner, "ExitToMainMenu");
            yield return null;

            Assert.That(loads, Is.EqualTo(new[] { "UA Main Menu" }));
            Assert.That(owner == null, Is.True);
        }

        [Test]
        public void StartAfterExitDoesNotPrepareOrLoadBattle()
        {
            var loads = new List<string>();
            Component owner = CreateOwner();
            Configure(owner, Deck, Restrictions, loads.Add, _ => { });
            Invoke(owner, "ExitToMainMenu");
            Begin(owner);
            Invoke(owner, "RestartTutorial");
            Assert.That(loads, Is.EqualTo(new[] { "UA Main Menu" }));
        }

        [Test]
        public void RestartFailureClearsPreviousSetupAndHost()
        {
            var loads = new List<string>();
            Component owner = CreateOwner();
            bool valid = true;
            Configure(owner, () => valid ? Deck() : null, Restrictions, loads.Add, _ => { });
            Begin(owner);
            valid = false;
            Invoke(owner, "RestartTutorial");
            Assert.That(loads, Is.EqualTo(new[] { "UA Battle Zone" }));
            Assert.That(GetField(owner, "state"), Is.Null);
            Assert.That(GetField(owner, "host"), Is.Null);
        }

        [UnityTest]
        public IEnumerator BattleLoadReplacesAuthorityAndRestartDisposesHost()
        {
            var loads = new List<string>();
            Component owner = CreateOwner();
            Configure(owner, Deck, Restrictions, loads.Add, _ => { });
            Begin(owner);
            var root = Track(new GameObject("Tutorial battle binding"));
            AddTutorialOverlay(root);
            var input = root.AddComponent<UAInputCommandAdapter>();
            var effects = root.AddComponent<UAEffectSessionPresenter>();
            root.AddComponent<UABattlePresenter>();
            var inMemory = root.AddComponent<UAInMemoryMatchHost>();
            Scene battle = SceneManager.CreateScene("UA Battle Zone");
            AsyncOperation unload = null;
            try
            {
                Invoke(owner, "HandleSceneLoaded", battle, LoadSceneMode.Single);
                var host = (UATutorialMatchHost)GetField(owner, "host");
                Assert.That(host, Is.Not.Null);
                Assert.That(inMemory.enabled, Is.False);
                Assert.That(input.LocalPlayer, Is.EqualTo(new PlayerId(0)));
                Assert.That(input.CurrentSnapshot, Is.SameAs(host.LastSnapshot));
                for (int i = 0; i < 11; i++) host.ContinueLesson();
                Assert.That(input.InputEnabled, Is.True);
                Invoke(owner, "RestartTutorial");
                Assert.That(GetField(owner, "host"), Is.Null);
                Assert.That(input.InputEnabled, Is.False);
                Assert.That(effects.InteractionEnabled, Is.False);
                Assert.That(loads, Is.EqualTo(new[] { "UA Battle Zone", "UA Battle Zone" }));
                Invoke(owner, "HandleSceneLoaded", battle, LoadSceneMode.Single);
                Assert.That(GetField(owner, "host"), Is.Not.Null);
                Invoke(owner, "ExitToMainMenu");
                Invoke(owner, "ExitToMainMenu");
                Assert.That(GetField(owner, "host"), Is.Null);
                Assert.That(input.InputEnabled, Is.False);
                Assert.That(effects.InteractionEnabled, Is.False);
                Assert.That(loads, Is.EqualTo(new[] { "UA Battle Zone", "UA Battle Zone", "UA Main Menu" }));
            }
            finally { unload = SceneManager.UnloadSceneAsync(battle); }
            yield return unload;
        }

        [UnityTest]
        public IEnumerator MissingBattlePresentersDisableAuthorityAndClearDisposedHost()
        {
            Component owner = CreateOwner();
            Configure(owner, Deck, Restrictions, _ => { }, _ => { });
            Begin(owner);
            var root = Track(new GameObject("Incomplete tutorial battle"));
            AddTutorialOverlay(root);
            var input = root.AddComponent<UAInputCommandAdapter>();
            var effects = root.AddComponent<UAEffectSessionPresenter>();
            var presenter = root.AddComponent<UABattlePresenter>();
            var inMemory = root.AddComponent<UAInMemoryMatchHost>();
            Scene battle = SceneManager.CreateScene("UA Battle Zone");
            AsyncOperation unload = null;
            try
            {
                Invoke(owner, "HandleSceneLoaded", battle, LoadSceneMode.Single);
                Assert.That(GetField(owner, "host"), Is.Not.Null);
                UnityEngine.Object.DestroyImmediate(presenter);
                UnityEngine.Object.DestroyImmediate(input);
                UnityEngine.Object.DestroyImmediate(effects);
                inMemory.enabled = true;
                Invoke(owner, "HandleSceneLoaded", battle, LoadSceneMode.Single);
                Assert.That(GetField(owner, "host"), Is.Null);
                Assert.That(inMemory.enabled, Is.False);
            }
            finally { unload = SceneManager.UnloadSceneAsync(battle); }
            yield return unload;
        }

        private static void AddTutorialOverlay(GameObject root)
        {
            var overlay = UATutorialOverlayUITests.CreateOverlay(root);
            GameObject ui = overlay.gameObject;
            var resolver = ui.AddComponent<UATutorialTargetResolver>();
            foreach (string field in new[] { "phaseBar", "energyLine", "frontLine",
                "nextPhaseButton", "opponentLife", "passBlockButton", "localLife", "handArea", "actionPoints" })
                SetField(resolver, field, (RectTransform)ui.transform);
            ui.SetActive(false);
        }

        [Test]
        public void BootstrapShowsExactPreparingCopyAndBindsBackOnce()
        {
            var root = Track(new GameObject("Tutorial bootstrap UI"));
            var ui = root.AddComponent<UATutorialBootstrapUI>();
            var title = Track(new GameObject("Title", typeof(TextMeshProUGUI))).GetComponent<TMP_Text>();
            var message = Track(new GameObject("Message", typeof(TextMeshProUGUI))).GetComponent<TMP_Text>();
            var label = Track(new GameObject("Back label", typeof(TextMeshProUGUI))).GetComponent<TMP_Text>();
            var back = Track(new GameObject("Back", typeof(RectTransform), typeof(Button))).GetComponent<Button>();
            SetField(ui, "titleText", title);
            SetField(ui, "messageText", message);
            SetField(ui, "backLabel", label);
            SetField(ui, "backButton", back);
            int clicks = 0;
            ui.BindBack(() => clicks += 10);
            ui.BindBack(() => clicks++);
            ui.ShowPreparing();
            Assert.That(title.text, Is.EqualTo("Preparing Tutorial"));
            Assert.That(message.text, Is.EqualTo("Loading the fixed EVA lesson…"));
            Assert.That(label.text, Is.EqualTo("Back"));
            back.onClick.Invoke();
            Assert.That(clicks, Is.EqualTo(1));
            ui.ShowFailure(null);
            Assert.That(message.text, Is.EqualTo("Tutorial could not be prepared."));
        }

        private static void Begin(Component owner)
        {
            Invoke(owner, "Start");
            Invoke(owner, "StartLesson", UATutorialLesson.FullBasics);
        }
        private Component CreateOwner()
        {
            var owner = (MonoBehaviour)Track(new GameObject("Tutorial owner")).AddComponent(
                Type.GetType("UATutorialBootstrapRuntimeOwner, Assembly-CSharp", true));
            owner.enabled = false;
            return owner;
        }

        private static object GetField(object target, string name) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(target);

        private static void Configure(Component owner,
            Func<EvaRedDeckDefinition> deck,
            Func<CardUsageRestrictionPolicy> restrictions,
            Action<string> loadScene, Action<MatchState> stateSink)
        {
            Invoke(owner, "ConfigureForTests", deck, restrictions, loadScene, stateSink);
        }

        private static object Invoke(Component owner, string name, params object[] args)
        {
            MethodInfo method = owner.GetType().GetMethod(name,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Assert.That(method, Is.Not.Null, name);
            return method.Invoke(owner, args);
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            field.SetValue(target, value);
        }

        private GameObject Track(GameObject value)
        {
            cleanup.Add(value);
            return value;
        }

        private static CardUsageRestrictionPolicy Restrictions() =>
            new(new Dictionary<string, int>());

        private static EvaRedDeckDefinition Deck()
        {
            var ids = new List<string>();
            var catalog = new Dictionary<string, CardDefinition>();
            string[] tutorialCards =
            {
                UATutorialDeckOrder.Eva069, UATutorialDeckOrder.Eva069,
                UATutorialDeckOrder.Eva071, UATutorialDeckOrder.Eva074,
                UATutorialDeckOrder.Eva080, UATutorialDeckOrder.Eva094,
                UATutorialDeckOrder.Eva100, UATutorialDeckOrder.Eva084,
                UATutorialDeckOrder.Eva075, UATutorialDeckOrder.Eva071,
                UATutorialDeckOrder.Eva080, UATutorialDeckOrder.Eva094,
                UATutorialDeckOrder.Eva105, UATutorialDeckOrder.Eva105, UATutorialDeckOrder.Eva070Promo,
                UATutorialDeckOrder.Eva085, UATutorialDeckOrder.Eva074
            };
            foreach (string id in tutorialCards)
            {
                ids.Add(id);
                catalog[id] = new CardDefinition(id, CardType.Character, 3000,
                    0, EnergyRequirement.None, EnergyRequirement.None, "-", "-",
                    TriggerKind.Draw, string.Empty, Array.Empty<Keyword>(), "Test",
                    null, 0, 1);
            }
            for (int number = 1; ids.Count < 50; number++)
            {
                string id = $"UA44BT/EVA-1-{number:000}C";
                if (catalog.ContainsKey(id)) continue;
                ids.AddRange(Enumerable.Repeat(id, Math.Min(2, 50 - ids.Count)));
                catalog[id] = new CardDefinition(id, CardType.Character, 3000,
                    0, EnergyRequirement.None, EnergyRequirement.None, "-", "-",
                    TriggerKind.Draw, string.Empty, Array.Empty<Keyword>(), "Test",
                    null, 0, 1);
            }
            return new EvaRedDeckDefinition(ids, catalog, "tutorial-test");
        }
    }
}
