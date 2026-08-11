using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FYP.UA.MatchCore;
using FYP.UA.Networking;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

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
        public void DisconnectCannotAuthorizeAnotherConnectionForThatSeat()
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

            Assert.That(transport.DisconnectedClients,
                Does.Contain(3UL));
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

            transport.ReceiveSnapshot(NetworkDtoMapper.SerializeSnapshot(
                expected, new PlayerId(1), Array.Empty<MatchEvent>()));
            transport.ReceiveRejection(NetworkDtoMapper.SerializeRejection(
                RejectReason.StaleRevision));

            Assert.That(received?.MatchId, Is.EqualTo(state.MatchId));
            Assert.That(rejection, Is.EqualTo(RejectReason.StaleRevision));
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
            using var service = new UALanConnectionService(manager,
                unityTransport, starter);

            Assert.That(service.StartHost(8123), Is.True);
            Assert.That(manager.NetworkConfig.NetworkTransport,
                Is.SameAs(unityTransport));
            Assert.That(unityTransport.ConnectionData.Address,
                Is.EqualTo("127.0.0.1"));
            Assert.That(unityTransport.ConnectionData.ServerListenAddress,
                Is.EqualTo("0.0.0.0"));
            Assert.That(unityTransport.ConnectionData.Port, Is.EqualTo(8123));
            Assert.That(service.StartClient("192.168.1.42", 9000), Is.True);
            Assert.That(unityTransport.ConnectionData.Address,
                Is.EqualTo("192.168.1.42"));
            Assert.That(unityTransport.ConnectionData.Port, Is.EqualTo(9000));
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
            public event Action<byte[]> SnapshotReceived;
            public event Action<byte[]> RejectionReceived;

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

            public void DisconnectClient(ulong clientId) =>
                DisconnectedClients.Add(clientId);

            public void Connect(ulong clientId) =>
                ClientConnected?.Invoke(clientId);

            public void Disconnect(ulong clientId) =>
                ClientDisconnected?.Invoke(clientId);

            public void ReceiveCommand(ulong clientId, byte[] payload) =>
                CommandReceived?.Invoke(clientId, payload);

            public void ReceiveSnapshot(byte[] payload) =>
                SnapshotReceived?.Invoke(payload);

            public void ReceiveRejection(byte[] payload) =>
                RejectionReceived?.Invoke(payload);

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
