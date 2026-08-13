using System;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Collections.Generic;
using FYP.UA.MatchCore;
using NUnit.Framework;
using UnityEngine;

namespace FYP.UA.Networking.Tests
{
    public sealed class UAReconnectTests
    {
        private readonly List<GameObject> cleanup = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject item in cleanup)
            {
                if (item != null)
                    UnityEngine.Object.DestroyImmediate(item);
            }
            cleanup.Clear();
        }
        [Test]
        public void GrantsUseDistinctStrict128BitTokensWithoutRetainingRawToken()
        {
            var clock = new FakeClock();
            var service = new UAReconnectService(clock);

            ReconnectGrant first = service.Issue(new PlayerId(1),
                TimeSpan.FromSeconds(30));
            ReconnectGrant second = service.Issue(new PlayerId(1),
                TimeSpan.FromSeconds(30));

            Assert.That(first.Token, Does.Match("^[0-9a-f]{32}$"));
            Assert.That(second.Token, Does.Match("^[0-9a-f]{32}$"));
            Assert.That(second.Token, Is.Not.EqualTo(first.Token));
            Type[] storageTypes = typeof(UAReconnectService)
                .GetNestedTypes(BindingFlags.NonPublic)
                .Append(typeof(UAReconnectService)).ToArray();
            Assert.That(storageTypes.SelectMany(type => type.GetFields(
                    BindingFlags.Instance | BindingFlags.NonPublic |
                    BindingFlags.Public))
                .Where(field => field.FieldType == typeof(string)), Is.Empty,
                "Host token records must contain only verification material.");
        }

        [Test]
        public void GraceStartsAtDisconnectAndIncludesExactThirtySecondBoundary()
        {
            var clock = new FakeClock();
            var service = new UAReconnectService(clock);
            ReconnectGrant grant = service.Issue(new PlayerId(1),
                TimeSpan.FromSeconds(30));

            clock.Advance(TimeSpan.FromMinutes(8));
            Assert.That(service.TryRebind(grant.Token, 7).Accepted, Is.False,
                "Issued tokens are dormant until disconnect.");

            Assert.That(service.Activate(new PlayerId(1)), Is.True);
            clock.Advance(TimeSpan.FromSeconds(30));
            ReconnectResult result = service.TryRebind(grant.Token, 7);

            Assert.That(result.Accepted, Is.True);
            Assert.That(result.Player, Is.EqualTo(new PlayerId(1)));
            Assert.That(result.ClientId, Is.EqualTo(7UL));
        }

        [Test]
        public void ExpiredWrongMalformedOtherSeatAndReplayTokensAreRejected()
        {
            var clock = new FakeClock();
            var service = new UAReconnectService(clock);
            ReconnectGrant seatOne = service.Issue(new PlayerId(1),
                TimeSpan.FromSeconds(30));
            ReconnectGrant seatZero = service.Issue(new PlayerId(0),
                TimeSpan.FromSeconds(30));
            service.Activate(new PlayerId(1));
            service.Activate(new PlayerId(0));

            Assert.That(service.TryRebind("not-a-token", 8).Accepted,
                Is.False);
            Assert.That(service.TryRebind(new string('0', 32), 8).Accepted,
                Is.False);
            Assert.That(service.TryRebind(seatZero.Token, 8).Accepted,
                Is.False);
            Assert.That(service.TryRebind(seatOne.Token, 8).Accepted, Is.True);
            Assert.That(service.TryRebind(seatOne.Token, 9).Accepted, Is.False,
                "A successful token is single-use.");

            ReconnectGrant expiring = service.Issue(new PlayerId(1),
                TimeSpan.FromSeconds(30));
            service.Activate(new PlayerId(1));
            clock.Advance(TimeSpan.FromSeconds(30));
            clock.Advance(TimeSpan.FromTicks(1));
            Assert.That(service.TryRebind(expiring.Token, 10).Accepted,
                Is.False);
        }

        [Test]
        public void SuccessfulRebindRotatesToANewDormantToken()
        {
            var service = new UAReconnectService(new FakeClock());
            ReconnectGrant original = service.Issue(new PlayerId(1),
                TimeSpan.FromSeconds(30));
            service.Activate(new PlayerId(1));

            ReconnectResult result = service.TryRebind(original.Token, 11);

            Assert.That(result.Accepted, Is.True);
            Assert.That(result.NextGrant.Token, Does.Match("^[0-9a-f]{32}$"));
            Assert.That(result.NextGrant.Token, Is.Not.EqualTo(original.Token));
            Assert.That(service.TryRebind(result.NextGrant.Token, 12).Accepted,
                Is.False, "The rotated grant activates on the next disconnect.");
        }

        [Test]
        public void DuplicateDisconnectActivationDoesNotExtendGrace()
        {
            var clock = new FakeClock();
            var service = new UAReconnectService(clock);
            ReconnectGrant grant = service.Issue(new PlayerId(1),
                TimeSpan.FromSeconds(30));
            service.Activate(new PlayerId(1));
            clock.Advance(TimeSpan.FromSeconds(20));

            service.Activate(new PlayerId(1));
            clock.Advance(TimeSpan.FromSeconds(10) + TimeSpan.FromTicks(1));

            Assert.That(service.TryRebind(grant.Token, 17).Accepted, Is.False);
        }

        [Test]
        public void ReconnectCodecRoundTripsEveryExactTypedShape()
        {
            string token = new string('a', 32);
            UAReconnectMessage[] messages =
            {
                UAReconnectMessage.Grant(token),
                UAReconnectMessage.Request(token, 17),
                UAReconnectMessage.Result(false, "token 无效"),
                UAReconnectMessage.Result(true, "重连成功", token),
                UAReconnectMessage.Recovery(new byte[] { 1, 2, 3, 4 })
            };

            foreach (UAReconnectMessage expected in messages)
            {
                byte[] payload = UAReconnectMessageCodec.Serialize(expected);
                Assert.That(UAReconnectMessageCodec.TryDeserialize(payload,
                    out UAReconnectMessage actual), Is.True);
                Assert.That(actual.Kind, Is.EqualTo(expected.Kind));
                Assert.That(actual.Token, Is.EqualTo(expected.Token));
                Assert.That(actual.LastKnownRevision,
                    Is.EqualTo(expected.LastKnownRevision));
                Assert.That(actual.Accepted, Is.EqualTo(expected.Accepted));
                Assert.That(actual.Status, Is.EqualTo(expected.Status));
                Assert.That(actual.SnapshotPayload,
                    Is.EqualTo(expected.SnapshotPayload));
            }
        }

        [TestCase("{\"version\":1,\"kind\":2,\"token\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\"}")]
        [TestCase("{\"version\":1,\"kind\":2,\"token\":null,\"lastKnownRevision\":0}")]
        [TestCase("{\"version\":1,\"kind\":2,\"token\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\",\"lastKnownRevision\":\"0\"}")]
        [TestCase("{\"version\":1,\"kind\":2,\"token\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\",\"lastKnownRevision\":0,\"extra\":true}")]
        [TestCase("{\"version\":1,\"kind\":2,\"token\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\",\"token\":\"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb\",\"lastKnownRevision\":0}")]
        [TestCase("{'version':1,'kind':2,'token':'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa','lastKnownRevision':0}")]
        [TestCase("{\"version\":1,/*x*/\"kind\":2,\"token\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\",\"lastKnownRevision\":0}")]
        [TestCase("{\"version\":1,\"kind\":2,\"token\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\",\"lastKnownRevision\":0,}")]
        public void ReconnectCodecRejectsAmbiguousMissingAndNonStandardJson(
            string json)
        {
            Assert.That(UAReconnectMessageCodec.TryDeserialize(
                Encoding.UTF8.GetBytes(json), out _), Is.False, json);
        }

        [Test]
        public void ReconnectCodecRejectsInvalidUtf8OversizeAndInvalidValues()
        {
            Assert.That(UAReconnectMessageCodec.TryDeserialize(
                new byte[] { 0x7b, 0xc3, 0x28, 0x7d }, out _), Is.False);
            Assert.That(UAReconnectMessageCodec.TryDeserialize(
                new byte[NetworkDtoMapper.MaximumPayloadBytes + 1], out _),
                Is.False);
            Assert.That(UAReconnectMessageCodec.TryDeserialize(
                Encoding.UTF8.GetBytes("{\"version\":1,\"kind\":2," +
                    "\"token\":\"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA\"," +
                    "\"lastKnownRevision\":0}"), out _), Is.False);
            Assert.That(UAReconnectMessageCodec.TryDeserialize(
                Encoding.UTF8.GetBytes("{\"version\":1,\"kind\":2," +
                    "\"token\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\"," +
                    "\"lastKnownRevision\":-1}"), out _), Is.False);
        }

        [Test]
        public void DisconnectRetainsSeatPausesMatchAndLeavesNextConnectionUnbound()
        {
            MatchState state = CreateState();
            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, state,
                new UAReconnectService(new FakeClock()));
            coordinator.StartHost(7777);
            transport.Connect(1);
            UAReconnectMessage grant = transport.ReconnectToClients.Single()
                .Message;
            transport.Disconnect(1);
            transport.Connect(3);
            long revision = state.Revision;

            transport.ReceiveCommand(0, Command(state, "paused-host",
                new DecideMulliganCommand(false)));
            transport.ReceiveCommand(3, Command(state, "unbound-client",
                new DecideMulliganCommand(false)));

            Assert.That(coordinator.TryGetSeat(1, out _), Is.False);
            Assert.That(coordinator.TryGetSeat(3, out _), Is.False);
            Assert.That(coordinator.IsMatchPaused, Is.True);
            Assert.That(state.Revision, Is.EqualTo(revision));
            Assert.That(state.PendingEffectSession, Is.Null);
            Assert.That(transport.DisconnectedClients, Is.Empty);
            Assert.That(grant.Token, Does.Match("^[0-9a-f]{32}$"));
            Assert.That(transport.Rejections, Has.Count.EqualTo(2));
        }

        [Test]
        public void RebindAtomicallyMapsSeatSendsCurrentPrivateSnapshotAndRotates()
        {
            MatchState state = CreateState();
            state.PendingEffectSession = new EffectSessionState("pending",
                new PlayerId(1), 1, new[] { "candidate-a", "candidate-b" });
            long revision = state.Revision;
            string sessionId = state.PendingEffectSession.Id;
            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, state,
                new UAReconnectService(new FakeClock()));
            coordinator.StartHost(7777);
            transport.Connect(1);
            string token = transport.ReconnectToClients.Single().Message.Token;
            transport.Disconnect(1);
            transport.Connect(5);

            transport.ReceiveReconnect(5, UAReconnectMessage.Request(token,
                revision));

            Assert.That(coordinator.TryGetSeat(5, out PlayerId rebound),
                Is.True);
            Assert.That(rebound, Is.EqualTo(new PlayerId(1)));
            Assert.That(coordinator.IsMatchPaused, Is.False);
            Assert.That(state.Revision, Is.EqualTo(revision));
            Assert.That(state.PendingEffectSession.Id, Is.EqualTo(sessionId));
            UAReconnectMessage result = transport.ReconnectToClients
                .Single(item => item.Message.Kind ==
                    UAReconnectMessageKind.Result).Message;
            Assert.That(result.Accepted, Is.True);
            Assert.That(result.Token, Is.Not.EqualTo(token));
            UAReconnectMessage recovery = transport.ReconnectToClients
                .Single(item => item.Message.Kind ==
                    UAReconnectMessageKind.Recovery).Message;
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                recovery.SnapshotPayload, out PlayerSnapshot snapshot,
                out IReadOnlyList<MatchEvent> events), Is.True);
            Assert.That(snapshot.Revision, Is.EqualTo(revision));
            Assert.That(snapshot.PendingEffectSession.Id, Is.EqualTo(sessionId));
            Assert.That(snapshot.PendingEffectSession.Candidates,
                Has.Count.EqualTo(2));
            Assert.That(events, Is.Empty);
            Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state,
                new PlayerId(1)), Is.Empty);
            Assert.That(snapshot.Players[0].Hand.Cards.All(card =>
                card.InstanceId == null && card.DefinitionId == null), Is.True);

            transport.ReceiveCommand(1, Command(state, "old-connection",
                new DecideMulliganCommand(false)));
            transport.Connect(6);
            transport.ReceiveReconnect(6, UAReconnectMessage.Request(token,
                revision));
            Assert.That(state.Revision, Is.EqualTo(revision));
            Assert.That(transport.DisconnectedClients, Does.Contain(6UL));
        }

        [Test]
        public void InvalidRevisionOrExpiredRequestEndsSafelyWithoutPollution()
        {
            MatchState state = CreateState();
            var clock = new FakeClock();
            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, state,
                new UAReconnectService(clock));
            coordinator.StartHost(7777);
            transport.Connect(1);
            string token = transport.ReconnectToClients.Single().Message.Token;
            transport.Disconnect(1);
            transport.Connect(2);
            long revision = state.Revision;

            transport.ReceiveReconnect(2, UAReconnectMessage.Request(token,
                revision + 1));
            Assert.That(state.Revision, Is.EqualTo(revision));
            Assert.That(coordinator.IsMatchPaused, Is.True);

            transport.Connect(3);
            clock.Advance(TimeSpan.FromSeconds(30) + TimeSpan.FromTicks(1));
            coordinator.Tick();
            transport.ReceiveReconnect(3, UAReconnectMessage.Request(token,
                revision));

            Assert.That(coordinator.IsMatchEndedSafely, Is.True);
            Assert.That(coordinator.ConnectionStatus, Does.Contain("超时"));
            Assert.That(state.Revision, Is.EqualTo(revision));
            Assert.That(transport.DisconnectedClients, Does.Contain(3UL));
        }

        [Test]
        public void StaleRevisionStillReturnsTheCurrentViewerSnapshot()
        {
            MatchState state = CreateState();
            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, state,
                new UAReconnectService(new FakeClock()));
            coordinator.StartHost(7777);
            transport.Connect(1);
            string token = transport.ReconnectToClients.Single().Message.Token;
            transport.ReceiveCommand(0, Command(state, "advance-revision",
                new DecideMulliganCommand(false)));
            Assert.That(state.Revision, Is.EqualTo(1));
            transport.Disconnect(1);
            transport.Connect(4);

            transport.ReceiveReconnect(4, UAReconnectMessage.Request(token, 0));

            UAReconnectMessage recovery = transport.ReconnectToClients.Last(
                item => item.Message.Kind ==
                    UAReconnectMessageKind.Recovery).Message;
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                recovery.SnapshotPayload, out PlayerSnapshot snapshot, out _),
                Is.True);
            Assert.That(snapshot.Revision, Is.EqualTo(1));
            Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state,
                new PlayerId(1)), Is.Empty);
        }

        [Test]
        public void ClientRequestSnapshotUsesStoredGrantWithoutExposingRawWire()
        {
            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, null);
            coordinator.StartClient("127.0.0.1", 7777);
            string token = new string('d', 32);
            transport.ReceiveReconnect(0, UAReconnectMessage.Grant(token));

            Assert.That(coordinator.RequestSnapshot(9), Is.True);
            Assert.That(coordinator.ConnectionStatus, Does.Contain("正在重连"));
            Assert.That(transport.ReconnectToServer.Single().Kind,
                Is.EqualTo(UAReconnectMessageKind.Request));
            Assert.That(transport.ReconnectToServer.Single().Token,
                Is.EqualTo(token));
            Assert.That(transport.ReconnectToServer.Single()
                .LastKnownRevision, Is.EqualTo(9));
            Assert.That(coordinator.RequestSnapshot(-1), Is.False);
        }

        [Test]
        public void ClientHostDisconnectFailsClosedAndNeverSendsCommands()
        {
            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, null);
            coordinator.StartClient("127.0.0.1", 7777);
            transport.ReceiveReconnect(0,
                UAReconnectMessage.Grant(new string('c', 32)));
            transport.Disconnect(0);

            bool submitted = coordinator.Submit(new MatchCommandEnvelope(
                "match", "after-host-left", 0,
                new AdvancePhaseCommand()));

            Assert.That(submitted, Is.False);
            Assert.That(coordinator.IsMatchEndedSafely, Is.True);
            Assert.That(coordinator.ConnectionStatus,
                Does.Contain("Host 已断线").And.Contain("对局结束"));
            Assert.That(transport.ClientCommands, Is.Empty);
            Assert.That(transport.HostMigrationStarts, Is.Zero);
        }

        [Test]
        public void ProductionBattleBindingUsesCoordinatorAndDisablesInMemoryHost()
        {
            MatchState state = CreateState();
            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, state,
                new UAReconnectService(new FakeClock()));
            coordinator.StartHost(7777);
            transport.Connect(1);
            string token = transport.ReconnectToClients.Single().Message.Token;
            GameObject owner = Track(new GameObject("network-battle-binding"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UABattlePresenter presenter = owner.AddComponent<UABattlePresenter>();
            UAEffectSessionPresenter effect =
                owner.AddComponent<UAEffectSessionPresenter>();
            UAInMemoryMatchHost inMemory =
                owner.AddComponent<UAInMemoryMatchHost>();
            using var binding = new UANetworkBattleBinding(coordinator,
                new PlayerId(0), presenter, adapter, effect, inMemory, _ => { });
            Assert.That(adapter.InputEnabled, Is.False,
                "Input stays closed until the first authoritative snapshot.");
            coordinator.PublishCurrentSnapshots();

            transport.Disconnect(1);
            Assert.That(adapter.InputEnabled, Is.False);
            transport.Connect(7);
            transport.ReceiveReconnect(7, UAReconnectMessage.Request(token,
                state.Revision));
            adapter.RequestInitialization();

            Assert.That(inMemory.enabled, Is.False);
            Assert.That(state.Revision, Is.EqualTo(1));
            Assert.That(transport.ReconnectToClients.Any(item =>
                item.ClientId == 7 && item.Message.Kind ==
                    UAReconnectMessageKind.Recovery), Is.True);
            Assert.That(transport.ClientCommands, Is.Empty,
                "Host UI intent must enter the real coordinator directly.");
        }

        private GameObject Track(GameObject item)
        {
            cleanup.Add(item);
            return item;
        }

        private static MatchState CreateState()
        {
            var definition = new CardDefinition("UA44BT/EVA-1-001C",
                CardType.Character, 3000, 0, EnergyRequirement.None,
                EnergyRequirement.None, "-", "-", TriggerKind.Draw,
                string.Empty, new[] { Keyword.Step }, "Reconnect test", null,
                0, 1);
            string[] ids = Enumerable.Repeat(definition.CardId, 30).ToArray();
            var deck = new EvaRedDeckDefinition(ids,
                new Dictionary<string, CardDefinition>
                {
                    [definition.CardId] = definition
                }, "reconnect-test");
            return MatchSetupEngine.Create("reconnect-match", deck, deck, 1515);
        }

        private static byte[] Command(MatchState state, string actionId,
            MatchCommand command) => NetworkDtoMapper.SerializeCommand(
                new MatchCommandEnvelope(state.MatchId, actionId,
                    state.Revision, command));

        private sealed class FakeClock : IUAReconnectClock
        {
            public DateTimeOffset UtcNow { get; private set; } =
                new DateTimeOffset(2026, 8, 13, 0, 0, 0, TimeSpan.Zero);

            public void Advance(TimeSpan duration)
            {
                UtcNow += duration;
            }
        }

        private sealed class ReconnectTransport : IUALanTransport
        {
            public ulong ServerClientId => 0;
            public bool IsHost { get; private set; }
            public bool IsClient { get; private set; }
            public int HostMigrationStarts { get; private set; }
            public List<byte[]> ClientCommands { get; } = new List<byte[]>();
            public List<ReconnectDelivery> ReconnectToClients { get; } =
                new List<ReconnectDelivery>();
            public List<UAReconnectMessage> ReconnectToServer { get; } =
                new List<UAReconnectMessage>();
            public List<ulong> DisconnectedClients { get; } = new List<ulong>();
            public List<ulong> Rejections { get; } = new List<ulong>();

            public event Action<ulong> ClientConnected;
            public event Action<ulong> ClientDisconnected;
            public event Action<ulong, byte[]> CommandReceived;
            public event Action<ulong, byte[]> SnapshotReceived;
            public event Action<ulong, byte[]> RejectionReceived;
            public event Action<ulong, UAReconnectMessage>
                ReconnectMessageReceived;

            public bool StartHost(ushort port)
            {
                IsHost = port != 0;
                IsClient = IsHost;
                return IsHost;
            }

            public bool StartClient(string address, ushort port)
            {
                IsClient = !string.IsNullOrWhiteSpace(address) && port != 0;
                return IsClient;
            }

            public bool SendCommandToServer(byte[] payload)
            {
                ClientCommands.Add(payload);
                return true;
            }

            public void SendSnapshot(ulong clientId, byte[] payload)
            {
                if (clientId == ServerClientId)
                    SnapshotReceived?.Invoke(ServerClientId, payload);
            }
            public void SendRejection(ulong clientId, byte[] payload) =>
                Rejections.Add(clientId);

            public bool SendReconnectToServer(UAReconnectMessage message)
            {
                ReconnectToServer.Add(message);
                return true;
            }

            public bool SendReconnect(ulong clientId,
                UAReconnectMessage message)
            {
                ReconnectToClients.Add(new ReconnectDelivery(clientId,
                    message));
                return true;
            }

            public void DisconnectClient(ulong clientId) =>
                DisconnectedClients.Add(clientId);
            public void Connect(ulong clientId) =>
                ClientConnected?.Invoke(clientId);
            public void Disconnect(ulong clientId) =>
                ClientDisconnected?.Invoke(clientId);
            public void ReceiveCommand(ulong clientId, byte[] payload) =>
                CommandReceived?.Invoke(clientId, payload);
            public void ReceiveReconnect(ulong clientId,
                UAReconnectMessage message) =>
                ReconnectMessageReceived?.Invoke(clientId, message);
            public void Dispose() { }
        }

        private readonly struct ReconnectDelivery
        {
            public ReconnectDelivery(ulong clientId,
                UAReconnectMessage message)
            {
                ClientId = clientId;
                Message = message;
            }

            public ulong ClientId { get; }
            public UAReconnectMessage Message { get; }
        }
    }
}
