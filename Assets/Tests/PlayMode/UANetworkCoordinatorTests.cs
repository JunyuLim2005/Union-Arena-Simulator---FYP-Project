using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using FYP.UA.MatchCore;
using FYP.UA.Networking;
using NUnit.Framework;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FYP.UA.Networking.Tests
{
    public sealed class UANetworkCoordinatorTests
    {
        private readonly List<GameObject> objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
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
            EventInfo snapshot = typeof(IUALanTransport).GetEvent(
                "SnapshotReceived");
            EventInfo rejection = typeof(IUALanTransport).GetEvent(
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
            var transport = (IUALanTransport)service;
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
            var transport = (IUALanTransport)service;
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
            var hostTransport = (IUALanTransport)host;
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
            var clientTransport = (IUALanTransport)client;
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

        internal sealed class FakeNetworkStarter : IUANetworkStarter
        {
            public bool StartHost() => true;
            public bool StartClient() => true;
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

        internal sealed class FakeLanTransport : IUALanTransport
        {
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
