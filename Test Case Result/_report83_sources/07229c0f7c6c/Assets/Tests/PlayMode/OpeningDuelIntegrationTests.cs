using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Reflection;
using FYP.UA.MatchCore;
using FYP.UA.Presentation;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace FYP.UA.Networking.Tests
{
    public sealed class OpeningDuelIntegrationTests
    {
        [Test]
        public void PrivateOpeningAndChosenFirstPlayerSurviveWireRoundTrip()
        {
            MatchState state = CreateState();
            Send(state, 0, new SubmitRpsChoiceCommand(1, RpsChoice.Rock));
            for (int viewer = 0; viewer < 2; viewer++)
            {
                PlayerSnapshot decoded = RoundTrip(state, viewer);
                Assert.That(decoded.OpeningDuel.OwnChoice, Is.EqualTo(viewer == 0 ? RpsChoice.Rock : (RpsChoice?)null));
                Assert.That(decoded.OpeningDuel.RevealedZero, Is.Null);
                Assert.That(decoded.Players.All(player => player.Hand.Count == 0), Is.True);
            }
            Send(state, 1, new SubmitRpsChoiceCommand(1, RpsChoice.Paper));
            Assert.That(RoundTrip(state, 0).OpeningDuel.Winner.Value.Value, Is.EqualTo(1));
            Send(state, 1, new ChooseTurnOrderCommand(true));
            Assert.That(RoundTrip(state, 0).FirstPlayer.Value, Is.EqualTo(1));
            Assert.That(RoundTrip(state, 1).PendingDecision.Player.Value, Is.EqualTo(1));
        }

        [Test]
        public void WireRejectsInvalidThrowsRoundsAndPrematureReveal()
        {
            var command = new MatchCommandEnvelope("opening-wire", "choice", 0, new SubmitRpsChoiceCommand(1, RpsChoice.Rock));
            JObject json = JObject.Parse(Encoding.UTF8.GetString(NetworkDtoMapper.SerializeCommand(command)));
            json["payload"]["rpsChoice"] = 7;
            Assert.That(NetworkDtoMapper.TryDeserializeCommand(Encoding.UTF8.GetBytes(json.ToString()), out _), Is.False);
            json["payload"]["rpsChoice"] = 0;
            json["payload"]["round"] = 0;
            Assert.That(NetworkDtoMapper.TryDeserializeCommand(Encoding.UTF8.GetBytes(json.ToString()), out _), Is.False);
            MatchState state = CreateState();
            json = JObject.Parse(Encoding.UTF8.GetString(NetworkDtoMapper.SerializeSnapshot(
                PlayerSnapshotBuilder.Build(state, new PlayerId(1)), new PlayerId(1), Array.Empty<MatchEvent>())));
            json["snapshot"]["openingDuel"]["revealedZero"] = 0;
            json["snapshot"]["openingDuel"]["revealedOne"] = 0;
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(Encoding.UTF8.GetBytes(json.ToString()), out _, out _), Is.False);
            json["snapshot"]["openingDuel"]["revealedZero"] = null;
            json["snapshot"]["openingDuel"]["revealedOne"] = null;
            json["snapshot"]["openingDuel"]["ownChoice"] = 0;
            json["snapshot"]["openingDuel"]["opponentLocked"] = true;
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(Encoding.UTF8.GetBytes(json.ToString()), out _, out _), Is.False,
                "Both locked choices cannot remain unresolved.");
        }

        [TestCase(false)] [TestCase(true)]
        public void RecoveryUnlocksLostChoiceOrOrderSubmission(bool order)
        {
            var root = new GameObject("opening-recovery-ui", typeof(RectTransform), typeof(Canvas));
            try
            {
                var adapter = root.AddComponent<UAInputCommandAdapter>();
                var panel = root.AddComponent<UAOpeningDuelPanel>();
                adapter.Configure(_ => { }, 0); // Simulate a send lost before the Host accepts it.
                MatchState state = CreateState();
                if (order)
                {
                    Send(state, 0, new SubmitRpsChoiceCommand(1, RpsChoice.Rock));
                    Send(state, 1, new SubmitRpsChoiceCommand(1, RpsChoice.Scissors));
                }
                PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(state, new PlayerId(0));
                panel.Render(snapshot, 0, adapter);
                Button button(string name) => root.GetComponentsInChildren<Button>(true).Single(item => item.name == name);
                if (!order) button("Rock").onClick.Invoke();
                Button submit = button(order ? "Go First" : "Confirm choice");
                submit.onClick.Invoke();
                Assert.That(submit.interactable, Is.False);
                var recover = typeof(UAOpeningDuelPanel).GetMethod("RenderRecovery");
                Assert.That(recover, Is.Not.Null, "Recovery must discard an unaccepted pending UI submission.");
                recover.Invoke(panel, new object[] { snapshot, 0, adapter });
                Assert.That(submit.interactable, Is.True);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void HiddenPanelStaysHiddenWhenInputStateChanges()
        {
            var root = new GameObject("opening-hidden-ui", typeof(RectTransform), typeof(Canvas));
            try
            {
                var adapter = root.AddComponent<UAInputCommandAdapter>();
                adapter.Configure(_ => { }, 0);
                var panel = root.AddComponent<UAOpeningDuelPanel>();
                PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(CreateState(), new PlayerId(0));
                panel.Render(snapshot, 0, adapter);
                panel.Hide();
                adapter.SetInputEnabled(false);
                adapter.SetInputEnabled(true);
                Assert.That(root.transform.Find("Opening Duel Overlay").gameObject.activeSelf, Is.False);
                panel.Render(snapshot, 0, adapter);
                Assert.That(root.transform.Find("Opening Duel Overlay").gameObject.activeSelf, Is.True);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void DisabledBattlePresenterKeepsDuelHiddenAcrossControllerReactivation()
        {
            var canvas = new GameObject("opening-authored-canvas", typeof(RectTransform), typeof(Canvas));
            var controller = new GameObject("opening-scene-root-controller");
            try
            {
                var adapter = controller.AddComponent<UAInputCommandAdapter>();
                adapter.Configure(_ => { }, 0);
                var presenter = controller.AddComponent<UABattlePresenter>();
                var label = new GameObject("status", typeof(RectTransform), typeof(TextMeshProUGUI));
                label.transform.SetParent(canvas.transform, false);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(UABattlePresenter).GetField("matchStatusText", flags).SetValue(presenter, label.GetComponent<TMP_Text>());
                typeof(UABattlePresenter).GetField("inputAdapter", flags).SetValue(presenter, adapter);
                PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(CreateState(), new PlayerId(0));
                void render() => typeof(UABattlePresenter).GetMethod("UpdateMulliganDialog", flags)
                    .Invoke(presenter, new object[] { snapshot, false });
                render();
                Transform overlay = canvas.transform.Find("Opening Duel Overlay");
                Assert.That(overlay, Is.Not.Null);
                Assert.That(overlay.gameObject.activeSelf, Is.True);
                presenter.enabled = false;
                controller.SetActive(false);
                controller.SetActive(true);
                adapter.SetInputEnabled(true);
                Assert.That(overlay.gameObject.activeSelf, Is.False);
                presenter.enabled = true;
                render();
                Assert.That(overlay.gameObject.activeSelf, Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(controller);
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void OpeningPanelLocksChoiceAndOnlyWinnerChoosesOrder()
        {
            Type panelType = Type.GetType("FYP.UA.Presentation.UAOpeningDuelPanel, FYP.UA.Presentation");
            Assert.That(panelType, Is.Not.Null, "Battle needs an opening duel panel.");
            var root = new GameObject("opening-ui-test", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            try
            {
                root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var adapter = root.AddComponent<UAInputCommandAdapter>();
                Component panel = root.AddComponent(panelType);
                MatchState state = CreateState();
                var emitted = new List<MatchCommand>();
                adapter.Configure(command => { emitted.Add(command); Send(state, adapter.LocalPlayer.Value, command); }, 0);
                void render(int viewer)
                {
                    PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(state, new PlayerId(viewer));
                    adapter.ApplySnapshot(snapshot);
                    panelType.GetMethod("Render").Invoke(panel, new object[] { snapshot, viewer, adapter });
                }
                Button button(string name) => root.GetComponentsInChildren<Button>(true).Single(item => item.name == name);
                render(0);
                adapter.RequestAdvancePhase();
                Assert.That(emitted, Is.Empty, "Gameplay inputs are blocked during the opening duel.");
                Assert.That(button("Confirm choice").interactable, Is.False);
                button("Rock").onClick.Invoke();
                button("Confirm choice").onClick.Invoke();
                render(0);
                Assert.That(emitted.Single(), Is.TypeOf<SubmitRpsChoiceCommand>());
                Assert.That(button("Paper").interactable, Is.False);
                Assert.That(button("Confirm choice").interactable, Is.False);
                Send(state, 1, new SubmitRpsChoiceCommand(1, RpsChoice.Paper));
                render(0);
                Assert.That(button("Go First").interactable, Is.False);
                Assert.That(button("Go Second").interactable, Is.False);
                adapter.Configure(command => { emitted.Add(command); Send(state, 1, command); }, 1);
                render(1);
                Assert.That(button("Go First").interactable, Is.True);
                adapter.SetInputEnabled(false);
                Assert.That(button("Go First").interactable, Is.False);
                adapter.SetInputEnabled(true);
                root.SetActive(false);
                root.SetActive(true);
                Assert.That(button("Go First").interactable, Is.True);
                button("Go First").onClick.Invoke();
                render(1);
                Assert.That(state.FirstPlayer.Value, Is.EqualTo(1));
                Assert.That(root.transform.Find("Opening Duel Overlay").gameObject.activeSelf, Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        internal static MatchState CreateState()
        {
            var definition = new CardDefinition("UA44BT/EVA-1-001C", CardType.Character, 3000, 0,
                EnergyRequirement.None, EnergyRequirement.None, "-", "-", TriggerKind.Draw,
                string.Empty, new[] { Keyword.Step }, "Opening test", null, 0, 1);
            var deck = new EvaRedDeckDefinition(Enumerable.Repeat(definition.CardId, 30).ToArray(),
                new Dictionary<string, CardDefinition> { [definition.CardId] = definition }, "opening-test");
            return MatchSetupEngine.CreateForNetwork("opening-wire", deck, deck, 1313);
        }
        private static void Send(MatchState state, int actor, MatchCommand command)
        {
            var result = new MatchCommandProcessor().Process(state, new PlayerId(actor), new MatchCommandEnvelope(
                state.MatchId, Guid.NewGuid().ToString("N"), state.Revision, command));
            Assert.That(result.Accepted, Is.True, result.Reason.ToString());
        }
        private static PlayerSnapshot RoundTrip(MatchState state, int viewer)
        {
            byte[] wire = NetworkDtoMapper.SerializeSnapshot(PlayerSnapshotBuilder.Build(state, new PlayerId(viewer)),
                new PlayerId(viewer), Array.Empty<MatchEvent>());
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(wire, out PlayerSnapshot snapshot, out _), Is.True);
            Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state, new PlayerId(viewer)), Is.Empty);
            return snapshot;
        }
    }
}
