using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using FYP.UA.MatchCore;
using FYP.UA.Networking;
using FYP.UA.Presentation;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace FYP.UA.Networking.Tests
{
    public sealed class UANetworkCoordinatorTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();
        private readonly List<Action> restorations = new List<Action>();

        [Test]
        public void ExternalReconnectHandlerOwnsOnlineRestart()
        {
            var gameObject = NewObject("external-reconnect");
            UnityTransport unityTransport = gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            var starter = new FakeNetworkStarter();
            var channel = new RecordingNamedMessageChannel();
            using var service = new UALanConnectionService(manager, unityTransport,
                starter, channel);
            bool requested = false;
            service.SetExternalReconnectHandler(() => requested = true);
            using var coordinator = new UANetworkCoordinator(service, null);
            Assert.That(coordinator.StartClient("127.0.0.1", 7777), Is.True);
            channel.Deliver("fyp.ua.reconnect.v1", 0,
                UAReconnectMessageCodec.Serialize(UAReconnectMessage.Grant(
                    new string('a', 32))));
            typeof(UALanConnectionService).GetMethod("OnClientDisconnected",
                BindingFlags.Instance | BindingFlags.NonPublic).Invoke(service,
                    new object[] { 0UL });
            Assert.That(requested, Is.True);
            Assert.That(coordinator.IsMatchEndedSafely, Is.False);
            Assert.That(coordinator.IsMatchPaused, Is.True);
        }

        [Test]
        public void AttachRequiresExistingNgoRoleAndDoesNotStartLan()
        {
            var gameObject = NewObject("attach-offline");
            UnityTransport unityTransport = gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            var starter = new FakeNetworkStarter();
            using var service = new UALanConnectionService(manager, unityTransport,
                starter, new RecordingNamedMessageChannel());
            Assert.That(service.AttachHost(), Is.False);
            Assert.That(service.AttachClient(), Is.False);
        }

        [UnityTest]
        public IEnumerator AttachedHostDisposalPreservesNgoAndHooksOnlyOnce()
        {
            var gameObject = NewObject("existing-ngo-host");
            UnityTransport unityTransport = gameObject.AddComponent<UnityTransport>();
            unityTransport.SetConnectionData("127.0.0.1", 0, "127.0.0.1");
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig { NetworkTransport = unityTransport,
                EnableSceneManagement = false };
            Assert.That(manager.StartHost(), Is.True);
            var channel = new RecordingNamedMessageChannel();
            using var service = new UALanConnectionService(manager, unityTransport,
                new FakeNetworkStarter(), channel);
            using var coordinator = new UANetworkCoordinator(service, null);
            Assert.That(coordinator.AttachHost(), Is.True);
            Assert.That(coordinator.AttachHost(), Is.True);
            Assert.That(channel.RegisteredNames, Has.Count.EqualTo(5));
            Assert.That(coordinator.TryGetSeat(0, out PlayerId host), Is.True);
            Assert.That(host.Value, Is.Zero);
            service.Dispose();
            Assert.That(manager.IsListening, Is.True);
            Assert.That(manager.ShutdownInProgress, Is.False);
            Assert.That(channel.UnregisteredNames, Has.Count.EqualTo(5));
            manager.Shutdown();
            yield return null;
        }

        [Test]
        public void ReturnToDeckPresentationPayloadReachesBothViewersWithoutIdentity()
        {
            MatchState state = CreateState();
            state.PendingDecision = null;
            state.Phase = UAPhase.Main;
            PlayerMatchState owner = state.Player(0);
            owner.MaximumActionPoints = owner.AvailableActionPoints = 3;
            var definition = new CardDefinition("UAPR/EVA-1-070U", CardType.Character,
                1000, 0, EnergyRequirement.None, EnergyRequirement.None, "-", "-",
                TriggerKind.None, string.Empty, Array.Empty<Keyword>(), "Return probe");
            owner.Hand.Add(new CardState("return-source", definition, owner.Id, CardZone.Hand));
            string[] returnedIds = owner.Deck.Take(3).Select(card => card.TopInstanceId).ToArray();
            var transport = new FakeLanTransport();
            using var coordinator = new UANetworkCoordinator(transport, state);
            Assert.That(coordinator.StartHost(7777), Is.True);
            transport.Connect(1);
            Assert.That(coordinator.Submit(new PlayCharacterCommand("return-source",
                CardZone.EnergyLine)), Is.True);
            Assert.That(coordinator.Submit(new ChooseCardsCommand(state.PendingEffectSession.Id,
                Array.Empty<string>())), Is.True);
            EffectSessionState order = state.PendingEffectSession;
            transport.Snapshots.Clear();
            Assert.That(coordinator.Submit(new OrderCardsCommand(order.Id,
                order.CandidateTokens.Reverse())), Is.True);
            Assert.That(transport.Snapshots.Select(sent => sent.ClientId),
                Is.EqualTo(new[] { 0UL, 1UL }));
            foreach (SentPayload sent in transport.Snapshots)
            {
                Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(sent.Payload,
                    out _, out IReadOnlyList<MatchEvent> events), Is.True);
                MatchEvent animation = events.SingleOrDefault(item =>
                    item.EventType.ToString() == "CardsReturnedToDeck");
                Assert.That(animation, Is.Not.Null);
                Assert.That(animation.Payload, Is.EqualTo(
                    "owner=0;items=EffectSelection:2:Top:0,EffectSelection:1:Top:1,EffectSelection:0:Top:2"));
                Assert.That(order.CandidateTokens.Concat(returnedIds).All(value =>
                    !animation.Payload.Contains(value, StringComparison.Ordinal)), Is.True);
                Assert.That(animation.Payload, Does.Not.Contain(owner.Deck[0].DefinitionId));
            }
        }

        [Test]
        public void RemoteTriggerActivationPresentationReachesBothViewers()
        {
            MatchState state = CreateState();
            Assert.That(MatchSetupEngine.DecideMulligan(state, new PlayerId(0), false).Accepted, Is.True);
            Assert.That(MatchSetupEngine.DecideMulligan(state, new PlayerId(1), false).Accepted, Is.True);
            state.PendingDecision = null;
            state.Phase = UAPhase.Attack;
            state.AttackStep = AttackStep.TriggerCheck;
            CardState attacker = state.Player(0).Hand[0];
            state.Player(0).Hand.RemoveAt(0);
            attacker.Zone = CardZone.FrontLine;
            attacker.Slot = 0;
            state.Player(0).FrontLine.Add(attacker);
            CardState trigger = state.Player(1).Life[0];
            state.Player(1).Life.RemoveAt(0);
            trigger.Zone = CardZone.RevealedLife;
            trigger.Slot = -1;
            state.Player(1).RevealedLife.Add(trigger);
            state.PendingAttack = new PendingAttackState(new PlayerId(0), new PlayerId(1), attacker.TopInstanceId);
            state.PendingTriggerCheck = new TriggerCheckState(new PlayerId(0), new PlayerId(1), new[] { trigger.TopInstanceId });
            UATriggerEngine.BeginTriggerCheck(state);
            MatchStateInvariantValidator.AssertValid(state);
            var transport = new FakeLanTransport();
            using var coordinator = new UANetworkCoordinator(transport, state);
            Assert.That(coordinator.StartHost(7777), Is.True);
            transport.Connect(1);
            EffectSessionState choose = state.PendingEffectSession;
            transport.ReceiveCommand(1, Command(state, "choose-trigger", new ChooseCardsCommand(choose.Id,
                choose.CandidateTokens)));
            Assert.That(transport.Rejections, Is.Empty);
            EffectSessionState confirm = state.PendingEffectSession;
            Assert.That(confirm.RuleId, Is.EqualTo(UATriggerEngine.LifeTriggerActivationRuleId));
            transport.Snapshots.Clear();
            transport.ReceiveCommand(1, Command(state, "activate-trigger",
                new ChooseOptionCommand(confirm.Id, confirm.CandidateTokens.Single())));
            Assert.That(transport.Rejections, Is.Empty);
            Assert.That(transport.Snapshots.Select(sent => sent.ClientId), Is.EqualTo(new[] { 0UL, 1UL }));
            foreach (SentPayload sent in transport.Snapshots)
            {
                Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(sent.Payload,
                    out _, out IReadOnlyList<MatchEvent> events), Is.True);
                MatchEvent activated = events.Single(item => item.EventType == MatchEventType.TriggerActivated);
                Assert.That(PublicCardPresentationPayload.TryDecode(activated.Payload,
                    out int owner, out string definition), Is.True);
                Assert.That(owner, Is.EqualTo(1));
                Assert.That(definition, Is.EqualTo(trigger.TopDefinition.CardId));
                Assert.That(activated.Payload, Does.Not.Contain(confirm.Id));
                Assert.That(activated.Payload, Does.Not.Contain(trigger.TopInstanceId));
            }
        }

        [Test]
        public void HostStartsWithoutStateAndInitializesExactlyOnce()
        {
            var transport = new FakeLanTransport();
            using var coordinator = new UANetworkCoordinator(transport, null);
            MatchState state = CreateState();
            Assert.That(coordinator.InitializeHostState(state), Is.False);
            Assert.That(coordinator.StartHost(7777), Is.True);
            Assert.That(coordinator.TryGetSeat(0, out _), Is.True);
            Assert.That(coordinator.Submit(new MatchCommandEnvelope(state.MatchId,
                "early", 0, new DecideMulliganCommand(false))), Is.False);
            transport.ReceiveCommand(0, Command(state, "early-remote",
                new DecideMulliganCommand(false)));
            Assert.That(Rejection(transport.Rejections.Single().Payload),
                Is.EqualTo(RejectReason.InvalidState));
            Assert.That(coordinator.InitializeHostState(null), Is.False);
            Assert.That(coordinator.InitializeHostState(state), Is.True);
            Assert.That(coordinator.InitializeHostState(CreateState()), Is.False);
            Assert.That(coordinator.Submit(new DecideMulliganCommand(false)), Is.True);
            Assert.That(state.Revision, Is.EqualTo(1));
            coordinator.Dispose();
            Assert.That(coordinator.InitializeHostState(CreateState()), Is.False);
        }

        [Test]
        public void OpeningDuelAuthenticatesBothSeatsAndPublishesPrivateChoices()
        {
            MatchState state = OpeningDuelIntegrationTests.CreateState();
            var transport = new FakeLanTransport();
            using var coordinator = new UANetworkCoordinator(transport, state);
            coordinator.StartHost(7777);
            transport.Connect(1);
            transport.ReceiveCommand(1, Command(state, "client-choice", new SubmitRpsChoiceCommand(1, RpsChoice.Paper)));
            Assert.That(state.Revision, Is.EqualTo(1));
            var hostDelivery = transport.Snapshots.Last(item => item.ClientId == 0);
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(hostDelivery.Payload, out var hostView, out _), Is.True);
            Assert.That(hostView.OpeningDuel.OwnChoice, Is.Null);
            Assert.That(hostView.OpeningDuel.OpponentLocked, Is.True);
            Assert.That(hostView.OpeningDuel.RevealedOne, Is.Null);
            transport.ReceiveCommand(0, NetworkDtoMapper.SerializeCommand(new MatchCommandEnvelope(
                state.MatchId, "host-choice", 0, new SubmitRpsChoiceCommand(1, RpsChoice.Rock))));
            Assert.That(state.OpeningDuel.Winner, Is.EqualTo(new PlayerId(1)));
            transport.ReceiveCommand(0, Command(state, "loser-tries-order", new ChooseTurnOrderCommand(true)));
            Assert.That(state.Player(0).Hand, Is.Empty);
            transport.ReceiveCommand(1, Command(state, "winner-order", new ChooseTurnOrderCommand(true)));
            Assert.That(state.FirstPlayer.Value, Is.EqualTo(1));
            Assert.That(state.Player(1).Hand, Has.Count.EqualTo(7));
            foreach (var sent in transport.Snapshots.TakeLast(2))
            {
                Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(sent.Payload, out var snapshot, out _), Is.True);
                Assert.That(snapshot.FirstPlayer.Value, Is.EqualTo(1));
                Assert.That(snapshot.PendingDecision.Player.Value, Is.EqualTo(1));
                Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state, new PlayerId((int)sent.ClientId)), Is.Empty);
            }
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Action restore in restorations)
                restore();
            restorations.Clear();
            foreach (GameObject item in objects)
            {
                if (item != null)
                    UnityEngine.Object.DestroyImmediate(item);
            }
            objects.Clear();
        }

        [Test]
        public void HostAndFirstClientMapToSeatsAndThirdConnectionIsRejected()
        {
            MatchState state = CreateState();
            var transport = new FakeLanTransport();
            using var coordinator = new UANetworkCoordinator(
                transport, state);

            Assert.That(coordinator.StartHost(7777), Is.True);
            transport.Connect(1);
            transport.Connect(2);

            Assert.That(coordinator.TryGetSeat(0, out PlayerId hostSeat),
                Is.True);
            Assert.That(hostSeat, Is.EqualTo(new PlayerId(0)));
            Assert.That(coordinator.TryGetSeat(1, out PlayerId clientSeat),
                Is.True);
            Assert.That(clientSeat, Is.EqualTo(new PlayerId(1)));
            Assert.That(transport.DisconnectedClients,
                Is.EqualTo(new[] { 2UL }));
        }

        [Test]
        public void DisconnectLeavesReplacementUnboundUntilReconnectRequest()
        {
            MatchState state = CreateState();
            var transport = new FakeLanTransport();
            using var coordinator = new UANetworkCoordinator(
                transport, state);
            coordinator.StartHost(7777);
            transport.Connect(1);
            transport.Disconnect(1);
            transport.Connect(3);

            long revision = state.Revision;
            transport.ReceiveCommand(3, Command(state, "unauthorized",
                new DecideMulliganCommand(false)));

            Assert.That(coordinator.TryGetSeat(3, out _), Is.False);
            Assert.That(coordinator.IsMatchPaused, Is.True);
            Assert.That(state.Revision, Is.EqualTo(revision));
            Assert.That(transport.Rejections.Any(item => item.ClientId == 3),
                Is.True);
        }

        [Test]
        public void AcceptedCommandAuthenticatesSenderAndDispatchesPerViewerData()
        {
            MatchState state = CreateState();
            var transport = new FakeLanTransport();
            using var coordinator = new UANetworkCoordinator(
                transport, state);
            coordinator.StartHost(7777);
            transport.Connect(1);

            transport.ReceiveCommand(0, Command(state, "mulligan-0",
                new DecideMulliganCommand(false)));

            Assert.That(state.Revision, Is.EqualTo(1));
            Assert.That(transport.Snapshots.Select(item => item.ClientId),
                Is.EqualTo(new[] { 0UL, 1UL }));
            foreach (SentPayload sent in transport.Snapshots)
            {
                Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                    sent.Payload, out PlayerSnapshot snapshot,
                    out IReadOnlyList<MatchEvent> events), Is.True);
                int viewer = (int)sent.ClientId;
                Assert.That(snapshot.Players[viewer].Hand.Cards.All(card =>
                    card.InstanceId != null && card.DefinitionId != null &&
                    card.BackToken == null), Is.True);
                Assert.That(snapshot.Players[1 - viewer].Hand.Cards.All(card =>
                    card.InstanceId == null && card.DefinitionId == null &&
                    card.BackToken != null), Is.True);
                Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state,
                    new PlayerId(viewer)), Is.Empty);
                Assert.That(events.Select(item =>
                    (item.Revision, item.EventIndex)),
                    Is.EqualTo(new[] { (1L, 0), (1L, 1) }));
            }
            Assert.That(transport.Rejections, Is.Empty);
        }

        [Test]
        public void RedrawMulliganKeepsOtherSeatHandCountInEveryViewerSnapshot()
        {
            MatchState state = CreateState();
            var transport = new FakeLanTransport();
            using var coordinator = new UANetworkCoordinator(
                transport, state);
            coordinator.StartHost(7777);
            transport.Connect(1);

            transport.ReceiveCommand(0, Command(state, "host-redraw",
                new DecideMulliganCommand(true)));

            Assert.That(transport.Snapshots, Has.Count.EqualTo(2));
            AssertBothViewersHaveSevenHandCards(transport.Snapshots, state);

            transport.ClearDeliveries();
            transport.ReceiveCommand(1, Command(state, "client-redraw",
                new DecideMulliganCommand(true)));

            Assert.That(transport.Snapshots, Has.Count.EqualTo(2));
            AssertBothViewersHaveSevenHandCards(transport.Snapshots, state);
        }

        [Test]
        public void RejectedOrMalformedCommandDoesNotMutateOrPolluteBroadcasts()
        {
            MatchState state = CreateState();
            var transport = new FakeLanTransport();
            using var coordinator = new UANetworkCoordinator(
                transport, state);
            coordinator.StartHost(7777);
            transport.Connect(1);

            transport.ReceiveCommand(1, Command(state, "wrong-seat",
                new DecideMulliganCommand(false)));
            transport.ReceiveCommand(0, Encoding.UTF8.GetBytes("{"));

            Assert.That(state.Revision, Is.Zero);
            Assert.That(transport.Snapshots, Is.Empty);
            Assert.That(transport.Rejections, Has.Count.EqualTo(2));
            Assert.That(Rejection(transport.Rejections[0].Payload),
                Is.EqualTo(RejectReason.WrongPlayer));
            Assert.That(Rejection(transport.Rejections[1].Payload),
                Is.EqualTo(RejectReason.InvalidCommand));
        }

        [Test]
        public void DuplicateStaleAndFutureRevisionKeepCoreSemanticsAndRefreshSender()
        {
            MatchState state = CreateState();
            var transport = new FakeLanTransport();
            using var coordinator = new UANetworkCoordinator(
                transport, state);
            coordinator.StartHost(7777);
            transport.Connect(1);
            transport.ReceiveCommand(0, Command(state, "first",
                new DecideMulliganCommand(false)));
            transport.ClearDeliveries();

            transport.ReceiveCommand(1, NetworkDtoMapper.SerializeCommand(
                new MatchCommandEnvelope(state.MatchId, "first",
                    state.Revision, new DecideMulliganCommand(false))));
            transport.ReceiveCommand(1, NetworkDtoMapper.SerializeCommand(
                new MatchCommandEnvelope(state.MatchId, "stale", 0,
                    new DecideMulliganCommand(false))));
            transport.ReceiveCommand(1, NetworkDtoMapper.SerializeCommand(
                new MatchCommandEnvelope(state.MatchId, "future", 9,
                    new DecideMulliganCommand(false))));

            Assert.That(state.Revision, Is.EqualTo(1));
            Assert.That(transport.Rejections.Select(item =>
                Rejection(item.Payload)), Is.EqualTo(new[]
            {
                RejectReason.DuplicateAction,
                RejectReason.StaleRevision,
                RejectReason.FutureRevision
            }));
            Assert.That(transport.Snapshots.Select(item => item.ClientId),
                Is.EqualTo(new[] { 1UL, 1UL, 1UL }));
            foreach (SentPayload refresh in transport.Snapshots)
            {
                Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                    refresh.Payload, out PlayerSnapshot snapshot, out _),
                    Is.True);
                Assert.That(snapshot.Players[0].Hand.Cards.All(card =>
                    card.DefinitionId == null && card.InstanceId == null),
                    Is.True);
                Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state,
                    new PlayerId(1)), Is.Empty);
            }
        }

        [Test]
        public void ClientSubmitSendsIntentWithoutAuthenticatedPlayerField()
        {
            var transport = new FakeLanTransport();
            using var coordinator = new UANetworkCoordinator(transport, null);
            Assert.That(coordinator.StartClient("192.168.1.20", 7777),
                Is.True);
            var envelope = new MatchCommandEnvelope("match", "action", 4,
                new AdvancePhaseCommand());

            Assert.That(coordinator.Submit(envelope), Is.True);
            Assert.That(transport.ClientCommands, Has.Count.EqualTo(1));
            Assert.That(NetworkDtoMapper.TryDeserializeCommand(
                transport.ClientCommands.Single(),
                out MatchCommandEnvelope decoded), Is.True);
            Assert.That(decoded.ActionId, Is.EqualTo("action"));
        }

        [Test]
        public void ReceivedSnapshotAndRejectionRaiseSafeExternalEvents()
        {
            MatchState state = CreateState();
            PlayerSnapshot expected = PlayerSnapshotBuilder.Build(state,
                new PlayerId(1));
            var transport = new FakeLanTransport();
            using var coordinator = new UANetworkCoordinator(transport, null);
            PlayerSnapshot received = null;
            RejectReason? rejection = null;
            coordinator.SnapshotReceived += (snapshot, _) =>
                received = snapshot;
            coordinator.CommandRejected += reason => rejection = reason;

            transport.ReceiveSnapshot(0, NetworkDtoMapper.SerializeSnapshot(
                expected, new PlayerId(1), Array.Empty<MatchEvent>()));
            transport.ReceiveRejection(0, NetworkDtoMapper.SerializeRejection(
                RejectReason.StaleRevision));

            Assert.That(received?.MatchId, Is.EqualTo(state.MatchId));
            Assert.That(rejection, Is.EqualTo(RejectReason.StaleRevision));
        }

        [Test]
        public void LanServiceDoesNotExposeRawTransportSurface()
        {
            string[] forbidden =
            {
                "ServerClientId", "IsHost", "IsClient", "ClientConnected",
                "ClientDisconnected", "CommandReceived", "SnapshotReceived",
                "RejectionReceived", "SendCommandToServer", "SendSnapshot",
                "SendRejection", "DisconnectClient"
            };
            string[] publicMembers = typeof(UALanConnectionService)
                .GetMembers(BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.DeclaredOnly)
                .Select(item => item.Name)
                .ToArray();

            Assert.That(publicMembers.Intersect(forbidden), Is.Empty);
        }

        [Test]
        public void ResultTransportEventsCarryNgoSenderIdentity()
        {
            EventInfo snapshot = typeof(IUANetworkTransport).GetEvent(
                "SnapshotReceived");
            EventInfo rejection = typeof(IUANetworkTransport).GetEvent(
                "RejectionReceived");

            Assert.That(snapshot.EventHandlerType,
                Is.EqualTo(typeof(Action<ulong, byte[]>)));
            Assert.That(rejection.EventHandlerType,
                Is.EqualTo(typeof(Action<ulong, byte[]>)));
        }

        [Test]
        public void LanServiceDefinesInternalNamedMessageLifecycleSeam()
        {
            Type seam = typeof(UALanConnectionService).Assembly.GetType(
                "FYP.UA.Networking.IUANamedMessageChannel", false);

            Assert.That(seam, Is.Not.Null);
            Assert.That(seam.IsPublic, Is.False);
        }

        [Test]
        public void LanServiceAcceptsNamedMessageChannelForLifecycleTesting()
        {
            ConstructorInfo seamConstructor = typeof(UALanConnectionService)
                .GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[]
                    {
                        typeof(NetworkManager), typeof(UnityTransport),
                        typeof(IUANetworkStarter),
                        typeof(IUANamedMessageChannel)
                    }, null);

            Assert.That(seamConstructor, Is.Not.Null);
        }

        [Test]
        public void LanServiceRegistersAndUnregistersAllNgoNamedHandlers()
        {
            var gameObject = NewObject("handler-lifecycle");
            UnityTransport unityTransport =
                gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            var channel = new RecordingNamedMessageChannel();
            var service = new UALanConnectionService(manager, unityTransport,
                new FakeNetworkStarter(), channel);

            Assert.That(service.StartHost(8123), Is.True);
            Assert.That(channel.RegisteredNames, Is.EquivalentTo(new[]
            {
                "fyp.ua.command.v1", "fyp.ua.snapshot.v1",
                "fyp.ua.rejection.v1", "fyp.ua.room.v1",
                "fyp.ua.reconnect.v1"
            }));

            service.Dispose();

            Assert.That(channel.UnregisteredNames, Is.EquivalentTo(new[]
            {
                "fyp.ua.command.v1", "fyp.ua.snapshot.v1",
                "fyp.ua.rejection.v1", "fyp.ua.room.v1",
                "fyp.ua.reconnect.v1"
            }));
        }

        [Test]
        public void HostNamedHandlersRejectSpoofedResultsAndClientDirection()
        {
            var gameObject = NewObject("host-handler-direction");
            UnityTransport unityTransport =
                gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            var channel = new RecordingNamedMessageChannel();
            using var service = new UALanConnectionService(manager,
                unityTransport, new FakeNetworkStarter(), channel);
            var transport = (IUANetworkTransport)service;
            int commands = 0;
            int snapshots = 0;
            int rejections = 0;
            transport.CommandReceived += (_, __) => commands++;
            transport.SnapshotReceived += (_, __) => snapshots++;
            transport.RejectionReceived += (_, __) => rejections++;
            Assert.That(service.StartHost(8123), Is.True);

            channel.Deliver("fyp.ua.command.v1", 7, new byte[] { 1 });
            channel.Deliver("fyp.ua.snapshot.v1", 7, new byte[] { 1 });
            channel.Deliver("fyp.ua.rejection.v1", 7, new byte[] { 1 });
            channel.Deliver("fyp.ua.snapshot.v1", 0, new byte[] { 1 });
            channel.Deliver("fyp.ua.rejection.v1", 0, new byte[] { 1 });

            Assert.That(commands, Is.EqualTo(1));
            Assert.That(snapshots, Is.EqualTo(1));
            Assert.That(rejections, Is.EqualTo(1));
            Assert.That(transport.SendCommandToServer(new byte[] { 1 }),
                Is.False);
            transport.SendSnapshot(7, new byte[] { 1 });
            transport.SendRejection(7, new byte[] { 1 });
            Assert.That(channel.SentNames, Is.EqualTo(new[]
            {
                "fyp.ua.snapshot.v1", "fyp.ua.rejection.v1"
            }));
        }

        [Test]
        public void LargeSnapshotUsesNgoFragmentedReliableDelivery()
        {
            var gameObject = NewObject("large-snapshot-delivery");
            UnityTransport unityTransport =
                gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            var channel = new RecordingNamedMessageChannel();
            using var service = new UALanConnectionService(manager,
                unityTransport, new FakeNetworkStarter(), channel);
            var transport = (IUANetworkTransport)service;
            Assert.That(service.StartHost(8123), Is.True);
            byte[] snapshot = Enumerable.Range(0, 5139)
                .Select(index => (byte)(index % 251)).ToArray();

            transport.SendSnapshot(7, snapshot);

            NamedDelivery sent = channel.Take("fyp.ua.snapshot.v1", 7);
            Assert.That(sent.Delivery,
                Is.EqualTo(NetworkDelivery.ReliableFragmentedSequenced));
            CollectionAssert.AreEqual(snapshot, sent.Payload);
        }

        [Test]
        public void ClientNamedHandlersAcceptOnlyServerResultsAndSendOnlyCommands()
        {
            var gameObject = NewObject("client-handler-direction");
            UnityTransport unityTransport =
                gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            var channel = new RecordingNamedMessageChannel();
            using var service = new UALanConnectionService(manager,
                unityTransport, new FakeNetworkStarter(), channel);
            var transport = (IUANetworkTransport)service;
            int commands = 0;
            int snapshots = 0;
            int rejections = 0;
            transport.CommandReceived += (_, __) => commands++;
            transport.SnapshotReceived += (_, __) => snapshots++;
            transport.RejectionReceived += (_, __) => rejections++;
            Assert.That(service.StartClient("127.0.0.1", 8123), Is.True);

            channel.Deliver("fyp.ua.command.v1", 0, new byte[] { 1 });
            channel.Deliver("fyp.ua.snapshot.v1", 9, new byte[] { 1 });
            channel.Deliver("fyp.ua.rejection.v1", 9, new byte[] { 1 });
            channel.Deliver("fyp.ua.snapshot.v1", 0, new byte[] { 1 });
            channel.Deliver("fyp.ua.rejection.v1", 0, new byte[] { 1 });

            Assert.That(commands, Is.Zero);
            Assert.That(snapshots, Is.EqualTo(1));
            Assert.That(rejections, Is.EqualTo(1));
            Assert.That(transport.SendCommandToServer(new byte[] { 1 }),
                Is.True);
            transport.SendSnapshot(7, new byte[] { 1 });
            transport.SendRejection(7, new byte[] { 1 });
            Assert.That(channel.SentNames,
                Is.EqualTo(new[] { "fyp.ua.command.v1" }));
        }

        [Test]
        public void ReconnectNamedHandlerEnforcesTypedRoleSenderAndDirection()
        {
            var hostObject = NewObject("host-reconnect-direction");
            UnityTransport hostUnity = hostObject.AddComponent<UnityTransport>();
            NetworkManager hostManager = hostObject.AddComponent<NetworkManager>();
            hostManager.NetworkConfig = new NetworkConfig();
            var hostChannel = new RecordingNamedMessageChannel();
            using var host = new UALanConnectionService(hostManager, hostUnity,
                new FakeNetworkStarter(), hostChannel);
            var hostTransport = (IUANetworkTransport)host;
            var hostReceived = new List<UAReconnectMessage>();
            hostTransport.ReconnectMessageReceived += (_, message) =>
                hostReceived.Add(message);
            Assert.That(host.StartHost(8123), Is.True);
            string token = new string('a', 32);

            hostChannel.Deliver("fyp.ua.reconnect.v1", 7,
                UAReconnectMessageCodec.Serialize(
                    UAReconnectMessage.Request(token, 0)));
            hostChannel.Deliver("fyp.ua.reconnect.v1", 7,
                UAReconnectMessageCodec.Serialize(
                    UAReconnectMessage.Grant(token)));
            hostChannel.Deliver("fyp.ua.reconnect.v1", 7,
                new byte[] { 0x7b, 0xc3, 0x28, 0x7d });

            Assert.That(hostReceived, Has.Count.EqualTo(2));
            Assert.That(hostReceived[0].Kind,
                Is.EqualTo(UAReconnectMessageKind.Request));
            Assert.That(hostReceived[1], Is.Null,
                "Malformed Host input must reach the coordinator for reject.");
            Assert.That(hostTransport.SendReconnectToServer(
                UAReconnectMessage.Request(token, 0)), Is.False);
            Assert.That(hostTransport.SendReconnect(7,
                UAReconnectMessage.Request(token, 0)), Is.False);
            Assert.That(hostTransport.SendReconnect(7,
                UAReconnectMessage.Grant(token)), Is.True);

            var clientObject = NewObject("client-reconnect-direction");
            UnityTransport clientUnity =
                clientObject.AddComponent<UnityTransport>();
            NetworkManager clientManager =
                clientObject.AddComponent<NetworkManager>();
            clientManager.NetworkConfig = new NetworkConfig();
            var clientChannel = new RecordingNamedMessageChannel();
            using var client = new UALanConnectionService(clientManager,
                clientUnity, new FakeNetworkStarter(), clientChannel);
            var clientTransport = (IUANetworkTransport)client;
            var clientKinds = new List<UAReconnectMessageKind>();
            clientTransport.ReconnectMessageReceived += (_, message) =>
                clientKinds.Add(message.Kind);
            Assert.That(client.StartClient("127.0.0.1", 8123), Is.True);

            byte[] grant = UAReconnectMessageCodec.Serialize(
                UAReconnectMessage.Grant(token));
            clientChannel.Deliver("fyp.ua.reconnect.v1", 9, grant);
            clientChannel.Deliver("fyp.ua.reconnect.v1", 0, grant);
            clientChannel.Deliver("fyp.ua.reconnect.v1", 0,
                UAReconnectMessageCodec.Serialize(
                    UAReconnectMessage.Request(token, 0)));

            Assert.That(clientKinds,
                Is.EqualTo(new[] { UAReconnectMessageKind.Grant }));
            Assert.That(clientTransport.SendReconnectToServer(
                UAReconnectMessage.Grant(token)), Is.False);
            Assert.That(clientTransport.SendReconnectToServer(
                UAReconnectMessage.Request(token, 0)), Is.True);
            Assert.That(clientTransport.SendReconnect(7,
                UAReconnectMessage.Grant(token)), Is.False);
        }

        [Test]
        public void LanServiceConfiguresAddressAndPortWithoutOpeningSocket()
        {
            var gameObject = NewObject("lan-service");
            UnityTransport unityTransport =
                gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            var starter = new FakeNetworkStarter();
            var channel = new RecordingNamedMessageChannel();
            using var service = new UALanConnectionService(manager,
                unityTransport, starter, channel);

            Assert.That(service.StartHost(8123), Is.True);
            Assert.That(manager.NetworkConfig.NetworkTransport,
                Is.SameAs(unityTransport));
            Assert.That(unityTransport.ConnectionData.Address,
                Is.EqualTo("127.0.0.1"));
            Assert.That(unityTransport.ConnectionData.ServerListenAddress,
                Is.EqualTo("0.0.0.0"));
            Assert.That(unityTransport.ConnectionData.Port, Is.EqualTo(8123));
            Assert.That(service.StartClient("192.168.1.42", 9000), Is.False);

            var clientObject = NewObject("lan-client-service");
            UnityTransport clientTransport =
                clientObject.AddComponent<UnityTransport>();
            NetworkManager clientManager =
                clientObject.AddComponent<NetworkManager>();
            clientManager.NetworkConfig = new NetworkConfig();
            using var clientService = new UALanConnectionService(clientManager,
                clientTransport, new FakeNetworkStarter(),
                new RecordingNamedMessageChannel());
            Assert.That(clientService.StartClient("192.168.1.42", 9000),
                Is.True);
            Assert.That(clientTransport.ConnectionData.Address,
                Is.EqualTo("192.168.1.42"));
            Assert.That(clientTransport.ConnectionData.Port, Is.EqualTo(9000));
        }

        [Test]
        public void LanServiceRestartReopensClientRehooksAndIgnoresCallbackAfterDispose()
        {
            var gameObject = NewObject("lan-client-restart");
            UnityTransport unityTransport =
                gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            var starter = new FakeNetworkStarter();
            var channel = new RecordingNamedMessageChannel();
            var service = new UALanConnectionService(manager, unityTransport,
                starter, channel);
            var transport = (IUANetworkTransport)service;
            Assert.That(service.StartClient("192.168.1.42", 9000), Is.True);

            Assert.That(transport.RestartClient(), Is.True);

            Assert.That(starter.ShutdownCalls, Is.EqualTo(1));
            Assert.That(starter.StartClientCalls, Is.EqualTo(2));
            Assert.That(channel.UnregisteredNames, Has.Count.EqualTo(5));
            Assert.That(channel.RegisteredNames, Has.Count.EqualTo(5));
            Assert.That(unityTransport.ConnectionData.Address,
                Is.EqualTo("192.168.1.42"));
            Assert.That(unityTransport.ConnectionData.Port, Is.EqualTo(9000));

            starter.AutoCompleteShutdown = false;
            Assert.That(transport.RestartClient(), Is.True);
            service.Dispose();
            starter.CompleteClientStop();
            Assert.That(starter.StartClientCalls, Is.EqualTo(2),
                "A stopped callback after disposal must not restart NGO.");
            Assert.That(starter.DisposeCalls, Is.EqualTo(1));
        }

        [Test]
        public void ProductionServiceRestartFailureCanRetryWithinGrace()
        {
            var clock = new FakeReconnectClock();
            var gameObject = NewObject("failed-client-restart");
            UnityTransport unityTransport =
                gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            var starter = new FakeNetworkStarter();
            var channel = new RecordingNamedMessageChannel();
            using var service = new UALanConnectionService(manager,
                unityTransport, starter, channel);
            using var coordinator = new UANetworkCoordinator(service, null,
                new UAReconnectService(clock));
            Assert.That(coordinator.StartClient("127.0.0.1", 8123), Is.True);
            channel.Deliver("fyp.ua.reconnect.v1", 0,
                UAReconnectMessageCodec.Serialize(UAReconnectMessage.Grant(
                    new string('a', 32))));
            starter.FailNextClientStart = true;

            RaiseConnection(service, false, 0);

            Assert.That(coordinator.IsMatchEndedSafely, Is.False);
            Assert.That(coordinator.IsMatchPaused, Is.True);
            clock.UtcNow += TimeSpan.FromSeconds(1);
            coordinator.Tick();
            Assert.That(starter.StartClientCalls, Is.EqualTo(3),
                "A failed NGO start must retain enough client state for the next attempt.");
            RaiseConnection(service, true, 0);
            MatchState state = CreateState();
            channel.Deliver("fyp.ua.reconnect.v1", 0,
                UAReconnectMessageCodec.Serialize(UAReconnectMessage.Recovery(
                    NetworkDtoMapper.SerializeSnapshot(PlayerSnapshotBuilder.Build(
                        state, new PlayerId(1)), new PlayerId(1), Array.Empty<MatchEvent>()))));
            Assert.That(coordinator.IsMatchPaused, Is.False);
        }

        [Test]
        public void ReopenedClientConnectionFailureKeepsOriginalGraceDeadline()
        {
            var clock = new FakeReconnectClock();
            var gameObject = NewObject("reopened-client-failure");
            UnityTransport unityTransport =
                gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            var channel = new RecordingNamedMessageChannel();
            using var service = new UALanConnectionService(manager,
                unityTransport, new FakeNetworkStarter(), channel);
            using var coordinator = new UANetworkCoordinator(service, null,
                new UAReconnectService(clock));
            coordinator.StartClient("127.0.0.1", 8123);
            channel.Deliver("fyp.ua.reconnect.v1", 0,
                UAReconnectMessageCodec.Serialize(UAReconnectMessage.Grant(
                    new string('a', 32))));
            RaiseConnection(service, false, 0);

            RaiseConnection(service, false, 0);

            Assert.That(coordinator.IsMatchEndedSafely, Is.False);
            clock.UtcNow += TimeSpan.FromSeconds(31);
            coordinator.Tick();
            Assert.That(coordinator.IsMatchEndedSafely, Is.True);
            Assert.That(coordinator.ConnectionStatus,
                Does.Contain("Host disconnected").And.Contain("match ended"));
        }

        [UnityTest]
        public IEnumerator StoppedNetworkManagerStillCompletesRestartShutdown()
        {
            var gameObject = NewObject("already-stopped-ngo");
            gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            using var service = new UALanConnectionService(manager);
            var starter = (IUAClientRestartStarter)typeof(UALanConnectionService)
                .GetField("starter", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(service);
            bool stopped = false;
            starter.ClientStopped += () => stopped = true;
            Assert.That(manager.IsClient || manager.IsServer, Is.False);

            starter.Shutdown();
            yield return null;

            Assert.That(stopped, Is.True,
                "Shutdown on an inactive NGO manager must still release the pending restart.");
        }

        [UnityTest]
        public IEnumerator ProductionNetworkManagerStarterDefersUntilNgoCleanup()
        {
            var gameObject = NewObject("ngo-deferred-restart");
            UnityTransport unityTransport =
                gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = unityTransport
            };
            using var service = new UALanConnectionService(manager);
            object starter = typeof(UALanConnectionService).GetField("starter",
                BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(service);
            Assert.That(starter, Is.InstanceOf<IUAClientRestartStarter>());
            bool notified = false;
            ((IUAClientRestartStarter)starter).ClientStopped += () =>
                notified = true;
            MethodInfo callback = starter.GetType().GetMethod(
                "HandleClientStopped",
                BindingFlags.Instance | BindingFlags.NonPublic);

            callback.Invoke(starter, new object[] { false });

            Assert.That(notified, Is.False,
                "StartClient inside NGO OnClientStopped is reset afterward.");
            yield return null;
            Assert.That(notified, Is.True);
        }

        [UnityTest]
        public IEnumerator ProductionServicesRoomClientCoordinatorAndRuntimeOwnerRecover()
        {
            yield return SceneManager.LoadSceneAsync(
                UANetworkRoomSession.BattleSceneName, LoadSceneMode.Single);
            ReplaceSceneCatalogArtWithDash("UA44BT/EVA-1-001C");
            var hostObject = NewObject("production-reconnect-host");
            var clientObject = NewObject("production-reconnect-client");
            NetworkManager hostManager = hostObject.AddComponent<NetworkManager>();
            UnityTransport hostUnity = hostObject.AddComponent<UnityTransport>();
            hostManager.NetworkConfig = new NetworkConfig();
            NetworkManager clientManager =
                clientObject.AddComponent<NetworkManager>();
            UnityTransport clientUnity =
                clientObject.AddComponent<UnityTransport>();
            clientManager.NetworkConfig = new NetworkConfig();
            var hostChannel = new RecordingNamedMessageChannel();
            var clientChannel = new RecordingNamedMessageChannel();
            var sceneAdapter = new RecordingNgoSceneAdapter
            {
                Result = SceneEventProgressStatus.Started
            };
            var hostService = new UALanConnectionService(hostManager, hostUnity,
                new FakeNetworkStarter(), hostChannel, sceneAdapter);
            var clientService = new UALanConnectionService(clientManager,
                clientUnity, new FakeNetworkStarter(), clientChannel,
                new RecordingNgoSceneAdapter());
            MatchState state = CreateState();
            CardDefinition definition = state.Player(0).Deck[0].Definition;
            var deck = new EvaRedDeckDefinition(Enumerable.Repeat(definition.CardId, 50),
                new Dictionary<string, CardDefinition> { [definition.CardId] = definition },
                new string('a', 64));
            using var hostRoom = new UANetworkRoomSession(hostService, deck,
                ids => deck, (host, client) => state, () => new UAReconnectService());
            using var clientRoom = new UANetworkRoomSession(clientService,
                deck, ids => null, (host, client) => null, () => new UAReconnectService());
            Assert.That(hostRoom.StartHost(8123), Is.True);
            Assert.That(clientRoom.StartClient("127.0.0.1", 8123), Is.True);

            RaiseConnection(hostService, true, 1);
            Deliver(hostChannel.Take("fyp.ua.reconnect.v1"), clientChannel, 0);
            RaiseConnection(clientService, true, 41);
            Deliver(clientChannel.Take("fyp.ua.room.v1"), hostChannel, 1);
            Deliver(hostChannel.Take("fyp.ua.reconnect.v1"), clientChannel, 0);
            Deliver(hostChannel.Take("fyp.ua.room.v1"), clientChannel, 0);
            Assert.That(clientRoom.SetReady(), Is.True);
            Deliver(clientChannel.Take("fyp.ua.room.v1"), hostChannel, 1);
            Assert.That(hostRoom.SetReady(), Is.True);
            Deliver(hostChannel.Take("fyp.ua.room.v1"), clientChannel, 0);
            Assert.That(hostRoom.Coordinator.Submit(
                new DecideMulliganCommand(false)), Is.True);
            hostRoom.Coordinator.PublishCurrentSnapshots();
            Deliver(hostChannel.Take("fyp.ua.snapshot.v1", 1), clientChannel, 0);

            RaiseConnection(hostService, false, 1);
            RaiseConnection(clientService, false, 41);
            hostChannel.ClearSent();
            clientChannel.ClearSent();
            RaiseConnection(hostService, true, 2);
            RaiseConnection(clientService, true, 52);
            Assert.That(clientChannel.SentNames,
                Is.EqualTo(new[] { "fyp.ua.reconnect.v1" }),
                "A started room reconnect must remain unbound and send no deck.");
            Deliver(clientChannel.Take("fyp.ua.reconnect.v1"), hostChannel, 2);
            Deliver(hostChannel.Take("fyp.ua.reconnect.v1"), clientChannel, 0);
            Deliver(hostChannel.Take("fyp.ua.reconnect.v1"), clientChannel, 0);
            Assert.That(clientRoom.Coordinator.IsMatchPaused, Is.False);
            Assert.That(clientRoom.Coordinator.ConnectionStatus,
                Does.Contain("Reconnected"));

            GameObject runtimeObject = NewObject("runtime-owner-smoke");
            runtimeObject.SetActive(false);
            UANetworkBootstrapUI ui =
                runtimeObject.AddComponent<UANetworkBootstrapUI>();
            Type ownerType = Type.GetType(
                "UANetworkBootstrapRuntimeOwner, Assembly-CSharp");
            Component runtimeOwner = runtimeObject.AddComponent(ownerType);
            SetField(runtimeOwner, "roomSession", clientRoom);
            SetField(runtimeOwner, "bootstrapUI", ui);
            MethodInfo bindScene = ownerType.GetMethod("HandleSceneLoaded",
                BindingFlags.Instance | BindingFlags.NonPublic);
            bindScene.Invoke(runtimeOwner, new object[]
            {
                SceneManager.GetActiveScene(), LoadSceneMode.Single
            });
            Component sceneArtResolver = GameObject
                .Find("UABattleManager")?.GetComponent(
                    "UACardDefinitionArtResolverAdapter");
            Assert.That(sceneArtResolver, Is.Not.Null);
            Assert.That(sceneArtResolver.GetType().GetMethod("Resolve")
                ?.Invoke(sceneArtResolver, new object[]
                {
                    "UA44BT/EVA-1-001C"
                }),
                Is.EqualTo("-"),
                "The production scene resolver must use this test's isolated catalog entry.");
            UAInputCommandAdapter input = UnityEngine.Object
                .FindFirstObjectByType<UAInputCommandAdapter>();
            Assert.That(input.InputEnabled, Is.True);
            input.RequestInitialization();
            Deliver(clientChannel.Take("fyp.ua.command.v1"), hostChannel, 2);
            Assert.That(state.Revision, Is.EqualTo(2),
                "Recovered Client must continue through the Host processor.");

            hostRoom.Dispose();
            Deliver(hostChannel.Take("fyp.ua.reconnect.v1", 2),
                clientChannel, 0);
            Assert.That(clientRoom.Coordinator.IsMatchEndedSafely, Is.True);
            Assert.That(clientRoom.Coordinator.ConnectionStatus,
                Does.Contain("Host ended the match"));
            Assert.That(input.InputEnabled, Is.False);
        }

        [Test]
        public void LanServiceHostUsesExactNgoSceneRequestAndOnlyStartedSucceeds()
        {
            var gameObject = NewObject("host-scene-adapter");
            UnityTransport unityTransport =
                gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            var sceneAdapter = new RecordingNgoSceneAdapter();
            using var service = new UALanConnectionService(manager,
                unityTransport, new FakeNetworkStarter(),
                new RecordingNamedMessageChannel(), sceneAdapter);
            var roomTransport = (IUARoomTransport)service;
            Assert.That(service.StartHost(8123), Is.True);

            Assert.That(roomTransport.TryLoadScene("wrong scene"), Is.False);
            Assert.That(sceneAdapter.Requests, Is.Empty);
            sceneAdapter.Result = SceneEventProgressStatus.Started;
            Assert.That(roomTransport.TryLoadScene(
                UANetworkRoomSession.BattleSceneName), Is.True);
            Assert.That(sceneAdapter.Requests.Single(), Is.EqualTo(
                (UANetworkRoomSession.BattleSceneName,
                    LoadSceneMode.Single)));

            sceneAdapter.Result = SceneEventProgressStatus.SceneEventInProgress;
            Assert.That(roomTransport.TryLoadScene(
                UANetworkRoomSession.BattleSceneName), Is.False);
        }

        [Test]
        public void LanServiceClientCannotSendHostRoomMessageOrLoadNgoScene()
        {
            var gameObject = NewObject("client-room-adapter");
            UnityTransport unityTransport =
                gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            var channel = new RecordingNamedMessageChannel();
            var sceneAdapter = new RecordingNgoSceneAdapter
            {
                Result = SceneEventProgressStatus.Started
            };
            using var service = new UALanConnectionService(manager,
                unityTransport, new FakeNetworkStarter(), channel,
                sceneAdapter);
            var roomTransport = (IUARoomTransport)service;
            Assert.That(service.StartClient("127.0.0.1", 8123), Is.True);

            Assert.That(roomTransport.SendRoomMessage(7,
                UARoomMessage.Ready(1)), Is.False);
            Assert.That(roomTransport.TryLoadScene(
                UANetworkRoomSession.BattleSceneName), Is.False);
            Assert.That(sceneAdapter.Requests, Is.Empty);
            Assert.That(channel.SentNames, Is.Empty);
        }

        [Test]
        public void LanServiceHostRoomSendReportsNamedMessageInitiation()
        {
            var gameObject = NewObject("host-room-send");
            UnityTransport unityTransport =
                gameObject.AddComponent<UnityTransport>();
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            var channel = new RecordingNamedMessageChannel();
            using var service = new UALanConnectionService(manager,
                unityTransport, new FakeNetworkStarter(), channel,
                new RecordingNgoSceneAdapter());
            var roomTransport = (IUARoomTransport)service;
            Assert.That(service.StartHost(8123), Is.True);

            Assert.That(roomTransport.SendRoomMessage(7,
                UARoomMessage.Ready(1)), Is.True);
            Assert.That(channel.SentNames,
                Is.EqualTo(new[] { "fyp.ua.room.v1" }));
        }

        [Test]
        public void LanServiceFailsCleanlyForInvalidOrMissingConfiguration()
        {
            using var missing = new UALanConnectionService(null);
            Assert.That(missing.StartHost(7777), Is.False);
            Assert.That(missing.StartClient("127.0.0.1", 7777), Is.False);

            var gameObject = NewObject("invalid-lan-service");
            NetworkManager manager = gameObject.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig();
            using var noTransport = new UALanConnectionService(manager);
            Assert.That(noTransport.StartHost(7777), Is.False);

            UnityTransport unityTransport =
                gameObject.AddComponent<UnityTransport>();
            manager.NetworkConfig.NetworkTransport = unityTransport;
            using var service = new UALanConnectionService(manager,
                unityTransport, new FakeNetworkStarter());
            Assert.That(service.StartHost(0), Is.False);
            Assert.That(service.StartClient("not an address !", 7777),
                Is.False);
            Assert.That(service.StartClient("127.0.0.1", 0), Is.False);
        }

        private GameObject NewObject(string name)
        {
            var item = new GameObject(name);
            objects.Add(item);
            return item;
        }

        private static void RaiseConnection(UALanConnectionService service,
            bool connected, ulong clientId)
        {
            MethodInfo callback = typeof(UALanConnectionService).GetMethod(
                connected ? "OnClientConnected" : "OnClientDisconnected",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(callback, Is.Not.Null);
            callback.Invoke(service, new object[] { clientId });
        }

        private static void Deliver(NamedDelivery delivery,
            RecordingNamedMessageChannel destination, ulong sender) =>
            destination.Deliver(delivery.Name, sender, delivery.Payload);

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            field.SetValue(target, value);
        }

        private static byte[] Command(MatchState state, string actionId,
            MatchCommand command)
        {
            return NetworkDtoMapper.SerializeCommand(
                new MatchCommandEnvelope(state.MatchId, actionId,
                    state.Revision, command));
        }

        private static RejectReason Rejection(byte[] payload)
        {
            Assert.That(NetworkDtoMapper.TryDeserializeRejection(payload,
                out RejectReason reason), Is.True);
            return reason;
        }

        private static void AssertBothViewersHaveSevenHandCards(
            IEnumerable<SentPayload> snapshots, MatchState state)
        {
            foreach (SentPayload sent in snapshots)
            {
                Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                    sent.Payload, out PlayerSnapshot snapshot, out _),
                    Is.True);
                Assert.That(snapshot.Players[0].Hand.Cards,
                    Has.Count.EqualTo(7));
                Assert.That(snapshot.Players[1].Hand.Cards,
                    Has.Count.EqualTo(7));
                Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state,
                    new PlayerId((int)sent.ClientId)), Is.Empty);
            }
        }

        private static MatchState CreateState()
        {
            var definition = new CardDefinition("UA44BT/EVA-1-001C",
                CardType.Character, 3000, 0, EnergyRequirement.None,
                EnergyRequirement.None, "-", "-", TriggerKind.Draw,
                string.Empty, new[] { Keyword.Step }, "Network test", null,
                0, 1);
            string[] ids = Enumerable.Repeat(definition.CardId, 30).ToArray();
            var deck = new EvaRedDeckDefinition(ids,
                new Dictionary<string, CardDefinition>
                {
                    [definition.CardId] = definition
                }, "network-test");
            return MatchSetupEngine.Create("network-match", deck, deck, 1313);
        }

        private void ReplaceSceneCatalogArtWithDash(string definitionId)
        {
            Component database = GameObject.Find("UACardDatabase")
                ?.GetComponent("UACardDatabase");
            Assert.That(database, Is.Not.Null,
                "Battle scene must provide the production card catalog.");
            FieldInfo templatesField = database.GetType().BaseType?.GetField(
                "Templates", BindingFlags.Instance | BindingFlags.Public);
            Assert.That(templatesField, Is.Not.Null);
            var templates = templatesField.GetValue(database) as IDictionary;
            Assert.That(templates, Is.Not.Null);
            object original = templates[definitionId];
            Assert.That(original, Is.Not.Null,
                "The test deck definition must be present in the scene catalog.");
            Type templateType = original.GetType();
            object isolated = Activator.CreateInstance(templateType);
            for (Type current = templateType; current != null;
                 current = current.BaseType)
            {
                foreach (FieldInfo field in current.GetFields(
                    BindingFlags.DeclaredOnly | BindingFlags.Instance |
                    BindingFlags.Public))
                    field.SetValue(isolated, field.GetValue(original));
            }
            FieldInfo imageUrl = templateType.GetField("ImageUrl",
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(imageUrl, Is.Not.Null);
            imageUrl.SetValue(isolated, "-");
            templates[definitionId] = isolated;
            restorations.Add(() =>
            {
                if (database != null)
                    templates[definitionId] = original;
            });
        }

        internal sealed class FakeReconnectClock : IUAReconnectClock
        {
            public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow;
        }

        internal sealed class FakeNetworkStarter : IUANetworkStarter,
            IUAClientRestartStarter
        {
            public event Action ClientStopped;
            public bool AutoCompleteShutdown { get; set; } = true;
            public bool FailNextClientStart { get; set; }
            public int StartClientCalls { get; private set; }
            public int ShutdownCalls { get; private set; }
            public int DisposeCalls { get; private set; }
            public bool StartHost() => true;
            public bool StartClient()
            {
                StartClientCalls++;
                if (FailNextClientStart)
                {
                    FailNextClientStart = false;
                    return false;
                }
                return true;
            }

            public void Shutdown()
            {
                ShutdownCalls++;
                if (AutoCompleteShutdown)
                    CompleteClientStop();
            }

            public void CompleteClientStop() => ClientStopped?.Invoke();
            public void Dispose() => DisposeCalls++;
        }

        internal sealed class RecordingNgoSceneAdapter : IUANgoSceneAdapter
        {
            public SceneEventProgressStatus Result { get; set; }
            public List<(string SceneName, LoadSceneMode Mode)> Requests
                { get; } = new List<(string, LoadSceneMode)>();

            public SceneEventProgressStatus LoadScene(string sceneName,
                LoadSceneMode mode)
            {
                Requests.Add((sceneName, mode));
                return Result;
            }
        }

        internal sealed class RecordingNamedMessageChannel :
            IUANamedMessageChannel
        {
            private readonly Dictionary<string,
                CustomMessagingManager.HandleNamedMessageDelegate> handlers =
                new Dictionary<string,
                    CustomMessagingManager.HandleNamedMessageDelegate>();

            public IReadOnlyCollection<string> RegisteredNames => handlers.Keys;
            public List<string> UnregisteredNames { get; } = new List<string>();
            public List<string> SentNames { get; } = new List<string>();
            public List<NamedDelivery> Sent { get; } =
                new List<NamedDelivery>();

            public void Register(string name,
                CustomMessagingManager.HandleNamedMessageDelegate handler)
            {
                handlers.Add(name, handler);
            }

            public void Unregister(string name)
            {
                handlers.Remove(name);
                UnregisteredNames.Add(name);
            }

            public void Send(string name, ulong clientId,
                FastBufferWriter writer, NetworkDelivery delivery)
            {
                SentNames.Add(name);
                Sent.Add(new NamedDelivery(name, clientId, writer.ToArray(),
                    delivery));
            }

            public NamedDelivery Take(string name, ulong? clientId = null)
            {
                int index = Sent.FindIndex(item => item.Name == name &&
                    (!clientId.HasValue || item.ClientId == clientId.Value));
                Assert.That(index, Is.GreaterThanOrEqualTo(0), name);
                NamedDelivery result = Sent[index];
                Sent.RemoveAt(index);
                SentNames.Remove(name);
                return result;
            }

            public void ClearSent()
            {
                Sent.Clear();
                SentNames.Clear();
            }

            public void Deliver(string name, ulong senderClientId,
                byte[] payload)
            {
                Assert.That(handlers.TryGetValue(name,
                    out CustomMessagingManager.HandleNamedMessageDelegate
                        handler), Is.True, "Handler was not registered: " + name);
                using var reader = new FastBufferReader(payload, Allocator.Temp);
                handler(senderClientId, reader);
            }
        }

        internal readonly struct NamedDelivery
        {
            public NamedDelivery(string name, ulong clientId, byte[] payload,
                NetworkDelivery delivery)
            {
                Name = name;
                ClientId = clientId;
                Payload = payload;
                Delivery = delivery;
            }

            public string Name { get; }
            public ulong ClientId { get; }
            public byte[] Payload { get; }
            public NetworkDelivery Delivery { get; }
        }

        internal sealed class FakeLanTransport : IUANetworkTransport
        {
            public bool AttachHost() => IsHost;
            public bool AttachClient() => IsClient;
            public void SetExternalReconnectHandler(Func<bool> handler) { }
            public ulong ServerClientId => 0;
            public bool IsHost { get; private set; }
            public bool IsClient { get; private set; }
            public List<ulong> DisconnectedClients { get; } = new List<ulong>();
            public List<SentPayload> Snapshots { get; } =
                new List<SentPayload>();
            public List<SentPayload> Rejections { get; } =
                new List<SentPayload>();
            public List<byte[]> ClientCommands { get; } = new List<byte[]>();

            public event Action<ulong> ClientConnected;
            public event Action<ulong> ClientDisconnected;
            public event Action<ulong, byte[]> CommandReceived;
            public event Action<ulong, byte[]> SnapshotReceived;
            public event Action<ulong, byte[]> RejectionReceived;
            public event Action<ulong, UAReconnectMessage>
                ReconnectMessageReceived;

            public bool StartHost(ushort port)
            {
                if (port == 0)
                    return false;
                IsHost = true;
                IsClient = true;
                return true;
            }

            public bool StartClient(string address, ushort port)
            {
                if (string.IsNullOrWhiteSpace(address) || port == 0)
                    return false;
                IsClient = true;
                return true;
            }

            public bool SendCommandToServer(byte[] payload)
            {
                ClientCommands.Add(payload);
                return true;
            }

            public void SendSnapshot(ulong clientId, byte[] payload) =>
                Snapshots.Add(new SentPayload(clientId, payload));

            public void SendRejection(ulong clientId, byte[] payload) =>
                Rejections.Add(new SentPayload(clientId, payload));

            public bool SendReconnectToServer(UAReconnectMessage message) =>
                true;

            public bool SendReconnect(ulong clientId,
                UAReconnectMessage message) => true;

            public bool RestartClient() => false;

            public void DisconnectClient(ulong clientId) =>
                DisconnectedClients.Add(clientId);

            public void Connect(ulong clientId) =>
                ClientConnected?.Invoke(clientId);

            public void Disconnect(ulong clientId) =>
                ClientDisconnected?.Invoke(clientId);

            public void ReceiveCommand(ulong clientId, byte[] payload) =>
                CommandReceived?.Invoke(clientId, payload);

            public void ReceiveSnapshot(ulong senderClientId, byte[] payload) =>
                SnapshotReceived?.Invoke(senderClientId, payload);

            public void ReceiveRejection(ulong senderClientId,
                byte[] payload) =>
                RejectionReceived?.Invoke(senderClientId, payload);

            public void ClearDeliveries()
            {
                Snapshots.Clear();
                Rejections.Clear();
            }

            public void Dispose()
            {
            }
        }

        internal readonly struct SentPayload
        {
            public SentPayload(ulong clientId, byte[] payload)
            {
                ClientId = clientId;
                Payload = payload;
            }

            public ulong ClientId { get; }
            public byte[] Payload { get; }
        }
    }
}
