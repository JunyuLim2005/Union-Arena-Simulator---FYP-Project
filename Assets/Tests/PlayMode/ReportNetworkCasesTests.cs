using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using FYP.UA.MatchCore;
using FYP.UA.Networking;
using FYP.UA.Presentation;
using NUnit.Framework;
using Newtonsoft.Json;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using TMPro;
using Property = NUnit.Framework.PropertyAttribute;

namespace FYP.UA.Networking.Tests
{
    // Actual NGO named-message transport on loopback; no injected message channel.
    public sealed class ReportNetworkCasesTests
    {
        private readonly List<GameObject> objects = new();
        private readonly List<string> trace = new();
        private readonly List<RejectReason> rejections = new();
        private UALanConnectionService hostService, clientService;
        private UANetworkCoordinator host, client;
        private NetworkManager hostManager, clientManager;
        private PlayerSnapshot hostView, clientView;
        private MatchState state;
        private EvaRedDeckDefinition deck;
        private string lastClientWire;
        private int serial;
        private UANetworkBattleBinding binding;
        private UABattlePresenter scenePresenter;
        private readonly UAInputCommandAdapter[] inputBySeat = new UAInputCommandAdapter[2];
        private readonly int[] participantSends = new int[2];
        private int participantASeat;
        private bool useParticipantInputs;

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            TestContext.Out.WriteLine(string.Join("\n", trace));
            binding?.Dispose(); binding = null;
            client?.Dispose(); host?.Dispose();
            clientService?.Dispose(); hostService?.Dispose();
            clientManager?.Shutdown(); hostManager?.Shutdown();
            yield return null;
            foreach (GameObject item in objects)
                if (item != null) UnityEngine.Object.DestroyImmediate(item);
            objects.Clear(); trace.Clear(); rejections.Clear();
            hostView = clientView = null; lastClientWire = null; serial = 0;
            useParticipantInputs = false; inputBySeat[0] = inputBySeat[1] = null;
            participantSends[0] = participantSends[1] = 0;
        }

        [UnityTest, Property("ReportCaseId", "UA_NET_001")]
        public IEnumerator ProductionNgoConnectsAndAssignsBothPlayerViews()
        {
            yield return Connect();
            Assert.That(hostManager.IsHost, Is.True);
            Assert.That(clientManager.IsConnectedClient, Is.True);
            Assert.That(hostManager.ConnectedClientsIds.Count, Is.EqualTo(2));
            Assert.That(hostView.Players[0].Hand.Cards.Count, Is.EqualTo(7));
            Assert.That(clientView.Players[1].Hand.Cards.Count, Is.EqualTo(7));
            Assert.That(clientView.Players[0].Hand.Cards.All(c => c.InstanceId == null && c.DefinitionId == null), Is.True);
            Assert.That(hostView.Players[1].Hand.Cards.All(c => c.InstanceId == null && c.DefinitionId == null), Is.True);
        }

        [UnityTest, Property("ReportCaseId", "UA_NET_002")]
        public IEnumerator InvalidConnectionReportsFailureAndCanRetry()
        {
            yield return Prepare();
            Assert.That(client.StartClient("not-an-ip", 0), Is.False);
            Assert.That(clientManager.IsConnectedClient, Is.False);
            Assert.That(clientView, Is.Null);
            // Bootstrap feedback is separately required in the report manifest.
            yield return StartPeers();
            Assert.That(clientManager.IsConnectedClient, Is.True);
            Assert.That(client.ConnectionStatus, Does.Contain("host").IgnoreCase);
        }

        [UnityTest, Property("ReportCaseId", "UA_NET_002")]
        public IEnumerator UnavailableEndpointShowsFailureAndReenablesConnectionControls()
        {
            deck = LoadDeck();
            clientManager = Peer("report-unavailable-client");
            UnityTransport transport = clientManager.GetComponent<UnityTransport>();
            transport.MaxConnectAttempts = 2;
            transport.ConnectTimeoutMS = 150;
            clientService = new UALanConnectionService(clientManager);
            using var room = new UANetworkRoomSession(clientService, deck);
            var root = new GameObject("Report Bootstrap UI"); objects.Add(root);
            var ui = root.AddComponent<UANetworkBootstrapUI>();
            Button join = Widget<Button>(root, "Join");
            InputField address = Widget<InputField>(root, "Address");
            InputField port = Widget<InputField>(root, "Port");
            Text label = Widget<Text>(root, "Status");
            Set(ui, "joinButton", join); Set(ui, "hostButton", Widget<Button>(root, "Host"));
            Set(ui, "readyButton", Widget<Button>(root, "Ready"));
            Set(ui, "deckDropdown", Widget<TMP_Dropdown>(root, "Deck"));
            Set(ui, "addressInput", address); Set(ui, "portInput", port); Set(ui, "statusText", label);
            ui.Bind(room);
            ui.ConfigureDecks(new[] { "Eva Red" }, _ => DeckSelectionResult.Valid("Valid test deck", "Eva Red"));
            address.text = "bad host";
            join.onClick.Invoke();
            Assert.That(label.text, Does.Contain("valid"));
            Assert.That(clientManager.IsClient, Is.False);
            address.text = "127.0.0.1"; port.text = "0";
            join.onClick.Invoke();
            Assert.That(label.text, Does.Contain("Port"));
            port.text = "29999";
            LogAssert.Expect(LogType.Error, "Failed to connect to server.");
            join.onClick.Invoke();
            yield return Until(() => label.text.IndexOf("disconnected", StringComparison.OrdinalIgnoreCase) >= 0,
                "visible unavailable-host feedback", 8f);
            Assert.That(room.Phase, Is.EqualTo(UARoomPhase.NotConnected));
            Assert.That(room.Coordinator, Is.Not.Null);
            Assert.That(clientManager.IsConnectedClient, Is.False);
            Assert.That(join.interactable && address.interactable && port.interactable, Is.True,
                "After connection failure the user must be able to change settings and retry.");
            yield return Until(() => !clientManager.IsListening && !clientManager.ShutdownInProgress,
                "failed NGO connection cleanup", 5f);
            hostManager = Peer("report-retry-host");
            hostService = new UALanConnectionService(hostManager);
            using var availableRoom = new UANetworkRoomSession(hostService, deck,
                ids => ids.SequenceEqual(deck.CardIds) ? deck : null);
            Assert.That(availableRoom.StartHost(27779), Is.True);
            port.text = "27779";
            join.onClick.Invoke();
            yield return Until(() => room.IsConnected && room.CanReady,
                "retry after unavailable endpoint", 8f);
            Assert.That(clientManager.IsConnectedClient, Is.True);
        }

        private static T Widget<T>(GameObject root, string name) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(T));
            go.transform.SetParent(root.transform, false);
            return go.GetComponent<T>();
        }

        private static void Set(object target, string name, object value) => target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        [UnityTest, Property("ReportCaseId", "UA_NET_003"),
         Property("ReportCaseId", "UA_NET_005")]
        public IEnumerator AcceptedSetupCommandsSynchronisePublicStateWithoutPrivatePayloads()
        {
            yield return Connect();
            yield return Send(0, new DecideMulliganCommand(true));
            yield return Send(1, new DecideMulliganCommand(false));
            yield return Send(0, new DecideExtraDrawCommand(false));
            yield return Send(0, new AdvancePhaseCommand());
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Main));
            AssertViews();
            AssertWirePrivacy();
        }

        [UnityTest, Property("ReportCaseId", "UA_NET_004")]
        public IEnumerator HostRejectsWrongSeatAndStaleClientRequestsAtomically()
        {
            yield return Connect();
            string before = StateFingerprint();
            Assert.That(client.Submit(new MatchCommandEnvelope(state.MatchId,
                "wrong-seat", state.Revision, new DecideMulliganCommand(false))), Is.True);
            yield return Until(() => rejections.Count > 0, "wrong-seat rejection");
            Assert.That(rejections.Last(), Is.EqualTo(RejectReason.WrongPlayer));
            Assert.That(StateFingerprint(), Is.EqualTo(before));
            yield return Send(0, new DecideMulliganCommand(false));
            before = StateFingerprint();
            int count = rejections.Count;
            Assert.That(client.Submit(new MatchCommandEnvelope(state.MatchId,
                "stale-client", state.Revision - 1, new DecideMulliganCommand(false))), Is.True);
            yield return Until(() => rejections.Count > count, "stale rejection");
            Assert.That(rejections.Last(), Is.EqualTo(RejectReason.StaleRevision));
            Assert.That(StateFingerprint(), Is.EqualTo(before));
        }

        [UnityTest, Property("ReportCaseId", "UA_NET_006")]
        public IEnumerator DisconnectionPausesCommandsAndRestoresPrivateState()
        {
            yield return Connect();
            PlayerSnapshot recovered = null;
            client.RecoverySnapshotReceived += snapshot => recovered = snapshot;
            long revision = state.Revision;
            hostManager.DisconnectClient(clientManager.LocalClientId);
            yield return Until(() => host.IsMatchPaused, "host pause after disconnect");
            Assert.That(host.ConnectionStatus, Does.Contain("disconnect").IgnoreCase);
            Assert.That(host.Submit(new DecideMulliganCommand(false)), Is.False);
            Assert.That(state.Revision, Is.EqualTo(revision));
            yield return Until(() => recovered != null, "automatic client recovery", 12f);
            Assert.That(recovered.Revision, Is.EqualTo(revision));
            Assert.That(client.IsMatchPaused, Is.False);
            Assert.That(SnapshotPrivacyScanner.Scan(recovered, state, new PlayerId(1)), Is.Empty);
            AssertViews();
        }

        [UnityTest, Property("ReportCaseId", "UA_MATCH_001")]
        public IEnumerator ParticipantAHostsCompleteProductionDeckMatch()
        {
            yield return CompleteMatch(0);
        }

        [UnityTest, Property("ReportCaseId", "UA_MATCH_002")]
        public IEnumerator ParticipantBHostsAfterRolesAreReversed()
        {
            yield return CompleteMatch(1);
        }

        [UnityTest, Property("ReportCaseId", "UA_NFR_004")]
        public IEnumerator Windows64StandaloneCompletesPlayableMatch()
        {
            if (Application.isEditor) Assert.Ignore("Requires the Windows standalone test player.");
            Assert.That(Application.platform, Is.EqualTo(RuntimePlatform.WindowsPlayer));
            Assert.That(Environment.Is64BitProcess, Is.True);
            Assert.That(SystemInfo.operatingSystem, Does.Contain("Windows"));
            Assert.That(Environment.OSVersion.Version.Build, Is.GreaterThanOrEqualTo(22000),
                "Windows 11 build 22000 or later is required.");
            TestContext.Out.WriteLine($"Target: {SystemInfo.operatingSystem}; RAM={SystemInfo.systemMemorySize}MB; " +
                $"CPU={SystemInfo.processorType}; graphics={SystemInfo.graphicsDeviceName}; screen={Screen.width}x{Screen.height}");
            yield return CompleteMatch(0);
        }

        private IEnumerator CompleteMatch(int participantASeat)
        {
            this.participantASeat = participantASeat;
            trace.Add($"Roles: participant A seat={participantASeat}, participant B seat={1-participantASeat}; " +
                "host seat=0, client seat=1; actual NGO loopback; production 50-card decks.");
            yield return SceneManager.LoadSceneAsync("UA Battle Zone", LoadSceneMode.Single);
            yield return null;
            scenePresenter = UnityEngine.Object.FindFirstObjectByType<UABattlePresenter>();
            Assert.That(scenePresenter, Is.Not.Null, "The real gameplay scene must load in the tested player.");
            yield return Connect(true);
            UAInputCommandAdapter sceneInput = UnityEngine.Object.FindFirstObjectByType<UAInputCommandAdapter>();
            UAEffectSessionPresenter effect = UnityEngine.Object.FindFirstObjectByType<UAEffectSessionPresenter>();
            Assert.That(sceneInput, Is.Not.Null); Assert.That(effect, Is.Not.Null);
            var participantB = new GameObject("Participant B controls"); objects.Add(participantB);
            UAInputCommandAdapter otherInput = participantB.AddComponent<UAInputCommandAdapter>();
            int otherSeat = 1 - participantASeat;
            otherInput.Configure(command => Assert.That((otherSeat == 0 ? host : client).Submit(command), Is.True), otherSeat);
            otherInput.ApplySnapshot(otherSeat == 0 ? hostView : clientView);
            inputBySeat[participantASeat] = sceneInput;
            inputBySeat[otherSeat] = otherInput;
            binding = new UANetworkBattleBinding(participantASeat == 0 ? host : client,
                new PlayerId(participantASeat), scenePresenter, sceneInput, effect,
                UnityEngine.Object.FindFirstObjectByType<UAInMemoryMatchHost>(), _ => { });
            useParticipantInputs = true;
            int attacks = 0;
            for (int step = 0; step < 650 && state.Outcome == MatchOutcome.InProgress; step++)
            {
                (int seat, MatchCommand command) = NextAction();
                Assert.That(command, Is.Not.Null, $"No legal scripted action at {state.Phase}/{state.AttackStep}");
                if (command is DeclareAttackCommand) attacks++;
                yield return Send(seat, command);
            }
            Assert.That(attacks, Is.GreaterThan(0));
            Assert.That(state.Outcome, Is.Not.EqualTo(MatchOutcome.InProgress), "650-action scenario did not finish.");
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(state.PendingDecision, Is.Null);
            AssertViews();
            Assert.That(participantSends, Is.All.GreaterThan(0), "Both distinct participants must use their assigned input adapters.");
            UAMatchResultDialog resultDialog = (UAMatchResultDialog)typeof(UABattlePresenter)
                .GetField("matchResultDialog", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(scenePresenter);
            yield return Until(() => resultDialog != null && resultDialog.IsShowing, "visible final result", 12f);
            Assert.That(sceneInput.InputEnabled, Is.False, "The actual presentation must disable play after victory.");
            long finalRevision = state.Revision;
            int before = rejections.Count;
            Assert.That(client.Submit(new AdvancePhaseCommand()), Is.True);
            yield return Until(() => rejections.Count > before, "post-victory rejection");
            Assert.That(state.Revision, Is.EqualTo(finalRevision));
            trace.Add($"Completed after {serial} actions, {attacks} attacks, outcome={state.Outcome}, revision={state.Revision}.");
        }

        private (int, MatchCommand) NextAction()
        {
            if (state.OpeningDuel?.IsActive == true)
            {
                if (state.OpeningDuel.Phase == OpeningDuelPhase.ChoosingTurnOrder)
                    return (state.OpeningDuel.Winner.Value.Value,
                        new ChooseTurnOrderCommand(state.OpeningDuel.Winner.Value.Value == participantASeat));
                int chooser = state.OpeningDuel.Choice(new PlayerId(0)).HasValue ? 1 : 0;
                return (chooser, new SubmitRpsChoiceCommand(state.OpeningDuel.Round,
                    chooser == 0 ? RpsChoice.Rock : RpsChoice.Scissors));
            }
            if (state.PendingDecision != null)
                return (state.PendingDecision.Player.Value, state.PendingDecision.Kind == DecisionKind.Mulligan
                    ? new DecideMulliganCommand(false) : new DecideExtraDrawCommand(false));
            if (state.PendingEffectSession != null)
            {
                int owner = state.PendingEffectSession.Owner.Value;
                EffectSessionSnapshot session = PlayerSnapshotBuilder.Build(state, new PlayerId(owner)).PendingEffectSession;
                string[] tokens = session.Candidates.Select(c => c.Token).ToArray();
                var choices = new List<MatchCommand>();
                if (session.IsOptional) choices.Add(new CancelOptionalChoiceCommand(session.Id));
                if (session.ChoiceKind == EffectChoiceKind.OrderCards)
                    choices.Add(new OrderCardsCommand(session.Id, tokens));
                if (session.ChoiceKind == EffectChoiceKind.Option)
                    choices.AddRange(tokens.Select(token => new ChooseOptionCommand(session.Id, token)));
                int n = session.MinimumSelections;
                choices.Add(new SelectLifeCardsCommand(session.Id, tokens.Take(session.MaximumSelections)));
                choices.Add(new ResolveHandLimitCommand(session.Id, tokens.Take(n)));
                choices.Add(new ChooseCardsCommand(session.Id, tokens.Take(n)));
                choices.Add(new ChooseCardsCommand(session.Id, tokens.Take(session.MaximumSelections)));
                return (owner, choices.FirstOrDefault(c => Legal(owner, c)));
            }
            if (state.PendingAttack != null)
            {
                int defender = state.PendingAttack.DefendingPlayer.Value;
                MatchCommand pass = new PassBlockCommand();
                if (Legal(defender, pass)) return (defender, pass);
            }
            int seat = state.ActivePlayer.Value;
            PlayerMatchState player = state.Player(seat);
            if (state.Phase == UAPhase.Main)
            {
                // Deterministic policy: establish energy, then fill the front; effects use legal optional declines.
                CardZone[] zones = player.EnergyLine.Count < 3 && player.EnergyLine.Count <= player.FrontLine.Count + 1
                    ? new[] { CardZone.EnergyLine, CardZone.FrontLine }
                    : new[] { CardZone.FrontLine, CardZone.EnergyLine };
                foreach (CardZone zone in zones)
                foreach (CardState card in player.Hand.OrderBy(c => c.TopDefinition.EnergyRequirement.Total))
                {
                    if (card.TopDefinition.CardType != CardType.Character) continue;
                    if (zone == CardZone.EnergyLine && player.EnergyLine.Count >= 4) continue;
                    if (zone == CardZone.FrontLine && player.FrontLine.Count >= 4) continue;
                    var play = new PlayCharacterCommand(card.TopInstanceId, zone);
                    if (Legal(seat, play)) return (seat, play);
                }
            }
            if (state.Phase == UAPhase.Attack)
                foreach (CardState attacker in player.FrontLine)
                {
                    var attack = new DeclareAttackCommand(attacker.TopInstanceId);
                    if (Legal(seat, attack)) return (seat, attack);
                }
            MatchCommand advance = new AdvancePhaseCommand();
            return (seat, Legal(seat, advance) ? advance : null);
        }

        private bool Legal(int seat, MatchCommand command)
        {
            MatchState copy = state.DeepClone();
            return new MatchCommandProcessor().Process(copy, new PlayerId(seat),
                new MatchCommandEnvelope(copy.MatchId, "probe-" + serial, copy.Revision, command)).Accepted;
        }

        private string StateFingerprint() => JsonConvert.SerializeObject(state,
            new JsonSerializerSettings { ReferenceLoopHandling = ReferenceLoopHandling.Ignore });

        private IEnumerator Connect(bool openingDuel = false)
        {
            yield return Prepare(openingDuel);
            yield return StartPeers();
        }

        private IEnumerator Prepare(bool openingDuel = false)
        {
            deck = LoadDeck();
            Assert.That(deck.CardIds.Count, Is.EqualTo(50));
            string matchId = "report-" + Guid.NewGuid().ToString("N");
            state = openingDuel ? MatchSetupEngine.CreateForNetwork(matchId, deck, deck, 4)
                : MatchSetupEngine.Create(matchId, deck, deck, 4);
            hostManager = Peer("report-host"); clientManager = Peer("report-client");
            hostService = new UALanConnectionService(hostManager);
            clientService = new UALanConnectionService(clientManager);
            host = new UANetworkCoordinator(hostService, state);
            client = new UANetworkCoordinator(clientService, null);
            host.SnapshotReceived += (snapshot, _) => { hostView = snapshot; UpdateOtherInput(0, snapshot); };
            client.SnapshotReceived += (snapshot, _) => { clientView = snapshot; UpdateOtherInput(1, snapshot); };
            client.CommandRejected += reason => rejections.Add(reason);
            ((IUANetworkTransport)clientService).SnapshotReceived += (_, bytes) => lastClientWire = Encoding.UTF8.GetString(bytes);
            yield return null;
        }

        private IEnumerator StartPeers()
        {
            ushort port = (ushort)UnityEngine.Random.Range(22000, 29000);
            Assert.That(host.StartHost(port), Is.True);
            Assert.That(client.StartClient("127.0.0.1", port), Is.True);
            yield return Until(() => clientManager.IsConnectedClient && hostManager.ConnectedClientsIds.Count == 2,
                "actual NGO host/client connection");
            host.PublishCurrentSnapshots();
            yield return Until(() => hostView != null && clientView != null, "initial snapshots");
            AssertViews();
            trace.Add($"Connected 127.0.0.1:{port}; revision={state.Revision}");
        }

        private NetworkManager Peer(string name)
        {
            var go = new GameObject(name); objects.Add(go);
            UnityTransport transport = go.AddComponent<UnityTransport>();
            var manager = go.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, EnableSceneManagement = false };
            return manager;
        }

        private IEnumerator Send(int seat, MatchCommand command)
        {
            long before = state.Revision;
            var envelope = new MatchCommandEnvelope(state.MatchId, "report-action-" + (++serial), before, command);
            if (useParticipantInputs)
            {
                UAInputCommandAdapter input = inputBySeat[seat];
                yield return Until(() => input.InputEnabled, "participant input enabled", 12f);
                Dispatch(input, command);
                participantSends[seat == participantASeat ? 0 : 1]++;
            }
            else Assert.That((seat == 0 ? host : client).Submit(envelope), Is.True);
            yield return Until(() => state.Revision == before + 1 && clientView?.Revision == state.Revision &&
                hostView?.Revision == state.Revision, $"seat{seat} {command.CommandType} commit");
            AssertViews(); AssertWirePrivacy();
            trace.Add($"{serial}: seat={seat}, {command.CommandType}, revision={state.Revision}, " +
                $"turn={state.TurnNumber}, phase={state.Phase}, attack={state.AttackStep}, outcome={state.Outcome}");
            if (useParticipantInputs)
            {
                UACombatAnimationController animation = UnityEngine.Object.FindFirstObjectByType<UACombatAnimationController>();
                yield return Until(() => animation == null || !animation.IsPlaying, "presentation settled before next interaction", 15f);
                PlayerSnapshot presented = (PlayerSnapshot)typeof(UABattlePresenter)
                    .GetField("latestAcceptedSnapshot", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(scenePresenter);
                Assert.That(presented.Revision, Is.EqualTo(state.Revision));
            }
        }

        private void UpdateOtherInput(int seat, PlayerSnapshot snapshot)
        {
            if (useParticipantInputs && seat != participantASeat && inputBySeat[seat] != null)
            {
                inputBySeat[seat].ApplySnapshot(snapshot);
                inputBySeat[seat].SetInputEnabled(snapshot.Outcome == MatchOutcome.InProgress);
            }
        }

        private static void Dispatch(UAInputCommandAdapter input, MatchCommand command)
        {
            switch (command)
            {
                case SubmitRpsChoiceCommand c: input.RequestRpsChoice(c.Round, c.Choice); break;
                case ChooseTurnOrderCommand c: input.RequestTurnOrder(c.GoFirst); break;
                case DecideMulliganCommand c: input.RequestInitialization(c.Redraw); break;
                case DecideExtraDrawCommand c: input.RequestExtraDraw(c.Draw); break;
                case AdvancePhaseCommand _: input.RequestAdvancePhase(); break;
                case PlayCharacterCommand c: input.RequestPlayCharacter(c.HandInstanceId, c.TargetZone); break;
                case DeclareAttackCommand c: input.RequestAttack(c.AttackerInstanceId); break;
                case PassBlockCommand _: input.RequestPassBlock(); break;
                case SelectLifeCardsCommand c: input.RequestSelectLifeCards(c.EffectSessionId, c.CandidateTokens); break;
                case ResolveHandLimitCommand c: input.RequestResolveHandLimit(c.EffectSessionId, c.CandidateTokens); break;
                case ChooseCardsCommand c: input.RequestEffectCards(c.EffectSessionId, c.CandidateTokens); break;
                case ChooseOptionCommand c: input.RequestEffectOption(c.EffectSessionId, c.OptionToken); break;
                case OrderCardsCommand c: input.RequestEffectOrder(c.EffectSessionId, c.CandidateTokens); break;
                case CancelOptionalChoiceCommand c: input.RequestCancelOptionalEffect(c.EffectSessionId); break;
                default: Assert.Fail("No participant input route for " + command.CommandType); break;
            }
        }

        private void AssertViews()
        {
            Assert.That(hostView.Revision, Is.EqualTo(state.Revision));
            Assert.That(clientView.Revision, Is.EqualTo(state.Revision));
            Assert.That(PublicFingerprint(hostView), Is.EqualTo(PublicFingerprint(clientView)));
            Assert.That(SnapshotPrivacyScanner.Scan(hostView, state, new PlayerId(0)), Is.Empty);
            Assert.That(SnapshotPrivacyScanner.Scan(clientView, state, new PlayerId(1)), Is.Empty);
        }

        private static string PublicFingerprint(PlayerSnapshot view) =>
            $"{view.Revision}/{view.Phase}/{view.AttackStep}/{view.ActivePlayer.Value}/{view.Outcome}/" +
            string.Join("|", view.Players.Select(p => $"{p.AvailableActionPoints},{p.GeneratedEnergyTotal}," +
                $"{p.Deck.Count},{p.Hand.Count},{p.Life.Count}," +
                string.Join(",", p.FrontLine.Cards.Concat(p.EnergyLine.Cards).Select(c => c.InstanceId + ":" + c.DefinitionId))));

        private void AssertWirePrivacy()
        {
            Assert.That(lastClientWire, Is.Not.Null);
            foreach (CardState card in state.Player(0).Hand.Concat(state.Player(0).Deck).Concat(state.Player(0).Life))
            {
                // Public reveals use opaque identity tokens, never raw hidden instance IDs.
                Assert.That(lastClientWire, Does.Not.Contain("\"" + card.TopInstanceId + "\""));
            }
            Assert.That(lastClientWire, Does.Not.Contain("\"reconnectToken\""));
        }

        private static IEnumerator Until(Func<bool> ready, string stage, float seconds = 6f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!ready() && Time.realtimeSinceStartup < end) yield return null;
            Assert.That(ready(), Is.True, "Timed out: " + stage);
        }

        private EvaRedDeckDefinition LoadDeck()
        {
            Type databaseType = Type.GetType("UACardDatabase, Assembly-CSharp", true);
            Component database = UnityEngine.Object.FindFirstObjectByType(databaseType) as Component;
            if (database == null)
            {
                var go = new GameObject("report-database"); objects.Add(go);
                database = go.AddComponent(databaseType);
            }
            TextAsset json = Resources.Load<TextAsset>("ReportEvaRedDeck");
            Assert.That(json, Is.Not.Null, "Missing production deck test resource.");
            Type loader = Type.GetType("FYP.UA.Network.Adapters.EvaRedDeckLoader, Assembly-CSharp", true);
            return (EvaRedDeckDefinition)loader.GetMethod("Load", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, new object[] { json, database });
        }
    }
}
