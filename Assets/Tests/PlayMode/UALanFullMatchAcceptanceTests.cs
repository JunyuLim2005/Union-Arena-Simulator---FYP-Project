using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    public sealed class UALanFullMatchAcceptanceTests
    {
        private const ulong HostClientId = 0;
        private const ulong FirstClientId = 1;
        private const ulong ReconnectedClientId = 2;
        private const int Seed = 4242;

        private readonly List<GameObject> objects = new();
        private readonly DeterministicClock clock = new();
        private MatchState state;
        private DelayedNamedMessageChannel hostChannel;
        private DelayedNamedMessageChannel clientChannel;
        private UALanConnectionService hostService;
        private UALanConnectionService clientService;
        private UANetworkRoomSession hostRoom;
        private UANetworkRoomSession clientRoom;
        private PlayerSnapshot latestHostSnapshot;
        private PlayerSnapshot latestClientSnapshot;
        private PlayerSnapshot recoverySnapshot;
        private readonly List<RejectReason> clientRejections = new();
        private string reconnectToken;

        [TearDown]
        public void TearDown()
        {
            hostRoom?.Dispose();
            clientRoom?.Dispose();
            hostRoom = null;
            clientRoom = null;
            foreach (GameObject item in objects)
            {
                if (item != null)
                    UnityEngine.Object.DestroyImmediate(item);
            }
            objects.Clear();
        }

        [UnityTest]
        public IEnumerator FullProductionSeamCompletesFaultedLanMatchAndEndsSafely()
        {
            yield return SceneManager.LoadSceneAsync(
                UANetworkRoomSession.BattleSceneName, LoadSceneMode.Single);
            EvaRedDeckDefinition deck = CreateAcceptanceDeck();
            state = MatchSetupEngine.Create(
                "ua-lan-full-acceptance", deck, deck, Seed);
            BuildProductionPeerSeam(deck);
            CompleteRoomHandshake();
            BindClientRuntimeOwnerAndPublish();

            string[] initiallyHiddenOpponentIds = state.Player(0).Hand
                .Select(card => card.TopInstanceId).ToArray();
            Assert.That(initiallyHiddenOpponentIds.Any(id =>
                clientChannel.DeliveredSnapshotJson.Contains(id)), Is.False,
                "Client snapshot capture exposed an opponent hidden instance.");

            SubmitHost(new DecideMulliganCommand(false), "p0-mulligan");
            UAInputCommandAdapter input = UnityEngine.Object
                .FindFirstObjectByType<UAInputCommandAdapter>();
            Assert.That(input, Is.Not.Null);
            Assert.That(input.InputEnabled, Is.True);
            input.RequestInitialization(false);
            FlushClientCommandAndHostOutput(FirstClientId);
            Assert.That(state.Revision, Is.EqualTo(2));

            SubmitHost(new AdvancePhaseCommand(), "p0-start");
            SubmitHost(new DecideExtraDrawCommand(false), "p0-no-draw");
            SubmitHost(new AdvancePhaseCommand(), "p0-move-to-main");
            string baseId = HandId(0, "ACCEPT/RAID-BASE");
            string raidId = HandId(0, "ACCEPT/IMPACT-RAID");
            string damageSevenId = HandId(0, "ACCEPT/DAMAGE-SEVEN");
            string damageOneId = HandId(0, "ACCEPT/DAMAGE-ONE");
            SubmitHost(new PlayCharacterCommand(baseId, CardZone.FrontLine),
                "p0-base");
            SubmitHost(new RaidCommand(raidId, baseId), "p0-raid");
            SubmitHost(new PlayCharacterCommand(damageSevenId,
                CardZone.FrontLine), "p0-damage-seven");
            SubmitHost(new PlayCharacterCommand(damageOneId,
                CardZone.EnergyLine), "p0-damage-one-energy");
            SubmitHost(new AdvancePhaseCommand(), "p0-main-to-attack");
            SubmitHost(new AdvancePhaseCommand(), "p0-skip-attack");
            SubmitHost(new AdvancePhaseCommand(), "p0-end-turn");

            SubmitClient(new AdvancePhaseCommand(), "p1-start");
            SubmitClient(new DecideExtraDrawCommand(false), "p1-no-draw");
            SubmitClient(new AdvancePhaseCommand(), "p1-move-to-main");
            string blockerId = HandId(1, "ACCEPT/NULLIFY-BLOCKER");
            const string paidActionId = "p1-paid-blocker";
            SubmitClient(new PlayCharacterCommand(blockerId,
                CardZone.FrontLine), paidActionId);
            int apAfterPayment = state.Player(1).AvailableActionPoints;
            long paidRevision = state.Revision;

            SubmitClientExpectReject(new PlayCharacterCommand(blockerId,
                    CardZone.FrontLine), paidActionId, paidRevision,
                RejectReason.DuplicateAction);
            Assert.That(state.Player(1).AvailableActionPoints,
                Is.EqualTo(apAfterPayment), "Duplicate action repaid AP.");
            SubmitClientExpectReject(new AdvancePhaseCommand(), "p1-stale",
                paidRevision - 1, RejectReason.StaleRevision);
            Assert.That(state.Revision, Is.EqualTo(paidRevision));

            DisconnectAndReconnect();
            Assert.That(recoverySnapshot, Is.Not.Null);
            Assert.That(recoverySnapshot.Revision,
                Is.EqualTo(paidRevision));
            Assert.That(SnapshotPrivacyScanner.Scan(recoverySnapshot, state,
                new PlayerId(1)), Is.Empty);

            SubmitClient(new AdvancePhaseCommand(), "p1-main-to-attack");
            SubmitClient(new AdvancePhaseCommand(), "p1-skip-attack");
            SubmitClient(new AdvancePhaseCommand(), "p1-end-turn");
            SubmitHost(new AdvancePhaseCommand(), "p0-second-start");
            SubmitHost(new DecideExtraDrawCommand(false),
                "p0-second-no-draw");
            SubmitHost(new MoveCardsCommand(new[]
            {
                new MoveSelection(damageOneId, CardZone.FrontLine)
            }), "p0-real-move");
            SubmitHost(new AdvancePhaseCommand(), "p0-second-main");
            SubmitHost(new AdvancePhaseCommand(), "p0-second-attack");

            SubmitHost(new DeclareAttackCommand(raidId), "impact-attack");
            SubmitClient(new DeclareBlockCommand(blockerId), "nullify-block");
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(7),
                "Nullify Impact must suppress Impact life damage.");

            SubmitHost(new DeclareAttackCommand(damageSevenId),
                "multi-life-attack");
            SubmitClient(new PassBlockCommand(), "multi-life-pass");
            string[] allLifeTokens = latestHostSnapshot.PendingEffectSession
                .Candidates.Select(candidate => candidate.Token).ToArray();
            Assert.That(allLifeTokens, Has.Length.EqualTo(7));
            SubmitHost(new SelectLifeCardsCommand(
                latestHostSnapshot.PendingEffectSession.Id, allLifeTokens),
                "select-seven-life");
            EffectSessionSnapshot finalSession =
                latestClientSnapshot.PendingEffectSession;
            Assert.That(finalSession, Is.Not.Null);
            Assert.That(finalSession.Candidates, Has.Count.EqualTo(1));
            SubmitClient(new OrderLifeTriggersCommand(finalSession.Id,
                    finalSession.Candidates.Select(item => item.Token)),
                "resolve-final");
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(1),
                "Final must add one life before the finishing attack.");

            SubmitHost(new DeclareAttackCommand(damageOneId),
                "finishing-attack");
            SubmitClient(new PassBlockCommand(), "finishing-pass");
            EffectSessionSnapshot finalLife =
                latestHostSnapshot.PendingEffectSession;
            SubmitHost(new SelectLifeCardsCommand(finalLife.Id,
                    finalLife.Candidates.Select(item => item.Token)),
                "select-final-life");

            Assert.That(state.Outcome,
                Is.EqualTo(MatchOutcome.PlayerZeroWon));
            Assert.That(latestHostSnapshot.Revision,
                Is.EqualTo(state.Revision));
            Assert.That(latestClientSnapshot.Revision,
                Is.EqualTo(state.Revision));
            Assert.That(SnapshotPrivacyScanner.Scan(latestClientSnapshot,
                state, new PlayerId(1)), Is.Empty);
            Assert.That(clientChannel.DeliveredSnapshotJson,
                Does.Not.Contain(reconnectToken));

            long finalRevision = state.Revision;
            hostRoom.Dispose();
            hostRoom = null;
            FlushHostOutput(ReconnectedClientId);
            Assert.That(clientRoom.Coordinator.IsMatchEndedSafely, Is.True);
            Assert.That(clientRoom.Coordinator.ConnectionStatus,
                Does.Contain("Host 已结束对局").And.Contain("对局结束"));
            Assert.That(clientRoom.Coordinator.ConnectionStatus,
                Does.Not.Contain("迁移"));
            Assert.That(input.InputEnabled, Is.False);
            Assert.That(state.Revision, Is.EqualTo(finalRevision));
        }

        private void BuildProductionPeerSeam(EvaRedDeckDefinition deck)
        {
            GameObject hostObject = Track(new GameObject("acceptance-host"));
            NetworkManager hostManager =
                hostObject.AddComponent<NetworkManager>();
            UnityTransport hostUnity =
                hostObject.AddComponent<UnityTransport>();
            hostManager.NetworkConfig = new NetworkConfig();
            GameObject clientObject = Track(new GameObject("acceptance-client"));
            NetworkManager clientManager =
                clientObject.AddComponent<NetworkManager>();
            UnityTransport clientUnity =
                clientObject.AddComponent<UnityTransport>();
            clientManager.NetworkConfig = new NetworkConfig();
            hostChannel = new DelayedNamedMessageChannel(clock);
            clientChannel = new DelayedNamedMessageChannel(clock);
            hostService = new UALanConnectionService(hostManager, hostUnity,
                new UANetworkCoordinatorTests.FakeNetworkStarter(),
                hostChannel, new UANetworkCoordinatorTests
                    .RecordingNgoSceneAdapter
                    {
                        Result = SceneEventProgressStatus.Started
                    });
            clientService = new UALanConnectionService(clientManager,
                clientUnity,
                new UANetworkCoordinatorTests.FakeNetworkStarter(),
                clientChannel,
                new UANetworkCoordinatorTests.RecordingNgoSceneAdapter());
            UADeckIdentity identity = UADeckIdentity.FromDeck(deck);
            hostRoom = new UANetworkRoomSession(hostService, identity,
                () => state);
            clientRoom = new UANetworkRoomSession(clientService, identity,
                () => null);
        }

        private void CompleteRoomHandshake()
        {
            Assert.That(hostRoom.StartHost(8123), Is.True);
            Assert.That(clientRoom.StartClient("127.0.0.1", 8123), Is.True);
            clientRoom.Coordinator.RecoverySnapshotReceived += snapshot =>
                recoverySnapshot = snapshot;
            clientRoom.Coordinator.CommandRejected += reason =>
                clientRejections.Add(reason);

            RaiseConnection(hostService, true, FirstClientId);
            FlushHostOutput(FirstClientId);
            reconnectToken = clientChannel.LastReconnectToken;
            Assert.That(reconnectToken, Has.Length.EqualTo(32));
            RaiseConnection(clientService, true, 41);
            Assert.That(clientRoom.IsConnected, Is.True,
                $"Client room did not observe the connection: {clientRoom.Status}");
            FlushClientOnly(FirstClientId, "initial deck identity");
            FlushHostOutput(FirstClientId);
            Assert.That(clientRoom.SetReady(), Is.True);
            FlushClientOnly(FirstClientId, "client ready");
            Assert.That(hostRoom.SetReady(), Is.True);
            FlushHostOutput(FirstClientId);
            Assert.That(hostRoom.Coordinator, Is.Not.Null);
            Assert.That(clientRoom.Coordinator, Is.Not.Null);
        }

        private void BindClientRuntimeOwnerAndPublish()
        {
            GameObject runtimeObject = Track(new GameObject(
                "acceptance-runtime-owner"));
            runtimeObject.SetActive(false);
            UANetworkBootstrapUI ui =
                runtimeObject.AddComponent<UANetworkBootstrapUI>();
            Type ownerType = Type.GetType(
                "UANetworkBootstrapRuntimeOwner, Assembly-CSharp", true);
            Component owner = runtimeObject.AddComponent(ownerType);
            SetField(owner, "roomSession", clientRoom);
            SetField(owner, "bootstrapUI", ui);
            ownerType.GetMethod("HandleSceneLoaded",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(owner, new object[]
                {
                    SceneManager.GetActiveScene(), LoadSceneMode.Single
                });
            hostRoom.Coordinator.PublishCurrentSnapshots();
            FlushHostOutput(FirstClientId);
        }

        private void SubmitHost(MatchCommand command, string actionId)
        {
            long before = state.Revision;
            Assert.That(hostRoom.Coordinator.Submit(new MatchCommandEnvelope(
                state.MatchId, actionId, before, command)), Is.True, actionId);
            FlushHostOutput(CurrentClientId());
            Assert.That(state.Revision, Is.EqualTo(before + 1), actionId);
        }

        private void SubmitClient(MatchCommand command, string actionId)
        {
            long before = state.Revision;
            Assert.That(clientRoom.Coordinator.Submit(new MatchCommandEnvelope(
                state.MatchId, actionId, before, command)), Is.True, actionId);
            FlushClientCommandAndHostOutput(CurrentClientId());
            Assert.That(state.Revision, Is.EqualTo(before + 1), actionId);
        }

        private void SubmitClientExpectReject(MatchCommand command,
            string actionId, long expectedRevision, RejectReason expected)
        {
            int rejectionCount = clientRejections.Count;
            long before = state.Revision;
            Assert.That(clientRoom.Coordinator.Submit(new MatchCommandEnvelope(
                state.MatchId, actionId, expectedRevision, command)), Is.True);
            FlushClientCommandAndHostOutput(CurrentClientId());
            Assert.That(state.Revision, Is.EqualTo(before));
            Assert.That(clientRejections.Skip(rejectionCount),
                Is.EqualTo(new[] { expected }));
        }

        private void DisconnectAndReconnect()
        {
            RaiseConnection(hostService, false, FirstClientId);
            RaiseConnection(clientService, false, 41);
            Assert.That(hostRoom.Coordinator.IsMatchPaused, Is.True);
            Assert.That(clientRoom.Coordinator.IsMatchPaused, Is.True);
            RaiseConnection(hostService, true, ReconnectedClientId);
            RaiseConnection(clientService, true, 52);
            FlushClientOnly(ReconnectedClientId, "reconnect request");
            FlushHostOutput(ReconnectedClientId);
            Assert.That(hostRoom.Coordinator.IsMatchPaused, Is.False);
            Assert.That(clientRoom.Coordinator.IsMatchPaused, Is.False);
            Assert.That(clientRoom.Coordinator.ConnectionStatus,
                Does.Contain("重连成功"));
        }

        private void FlushClientCommandAndHostOutput(ulong clientId)
        {
            FlushClientOnly(clientId, "match command");
            FlushHostOutput(clientId);
        }

        private void FlushClientOnly(ulong senderClientId, string stage)
        {
            Assert.That(clientChannel.HasPending, Is.True,
                $"No client message was queued for {stage}.");
            Assert.That(clientChannel.DeliverDue(hostChannel,
                HostClientId, senderClientId), Is.Zero,
                "Messages must not arrive before the injected 500 ms delay.");
            clock.Advance(TimeSpan.FromMilliseconds(500));
            Assert.That(clientChannel.DeliverDue(hostChannel,
                HostClientId, senderClientId), Is.GreaterThan(0));
        }

        private void FlushHostOutput(ulong targetClientId)
        {
            Assert.That(hostChannel.HasPending, Is.True);
            Assert.That(hostChannel.DeliverDue(clientChannel,
                targetClientId, HostClientId), Is.Zero,
                "Messages must not arrive before the injected 500 ms delay.");
            clock.Advance(TimeSpan.FromMilliseconds(500));
            hostChannel.ConsumeDueLocally(HostClientId, (name, payload) =>
            {
                if (name == "fyp.ua.snapshot.v1")
                    DecodeSnapshot(payload, out latestHostSnapshot);
            });
            int delivered = hostChannel.DeliverDue(clientChannel,
                targetClientId, HostClientId);
            Assert.That(delivered, Is.GreaterThan(0),
                $"No host message targeted client {targetClientId}; " +
                hostChannel.PendingSummary);
            if (clientChannel.LatestSnapshot != null)
                latestClientSnapshot = clientChannel.LatestSnapshot;
            if (latestClientSnapshot != null)
                Assert.That(SnapshotPrivacyScanner.Scan(latestClientSnapshot,
                    state, new PlayerId(1)), Is.Empty);
        }

        private ulong CurrentClientId()
        {
            return hostRoom.Coordinator.TryGetSeat(ReconnectedClientId, out _)
                ? ReconnectedClientId
                : FirstClientId;
        }

        private string HandId(int seat, string definitionId)
        {
            return state.Player(seat).Hand.Single(card =>
                card.DefinitionId == definitionId).TopInstanceId;
        }

        private static void DecodeSnapshot(byte[] payload,
            out PlayerSnapshot snapshot)
        {
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(payload,
                out snapshot, out _), Is.True);
        }

        private GameObject Track(GameObject item)
        {
            objects.Add(item);
            return item;
        }

        private static void RaiseConnection(UALanConnectionService service,
            bool connected, ulong clientId)
        {
            typeof(UALanConnectionService).GetMethod(
                    connected ? "OnClientConnected" : "OnClientDisconnected",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(service, new object[] { clientId });
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, name);
            field.SetValue(target, value);
        }

        private static EvaRedDeckDefinition CreateAcceptanceDeck()
        {
            CardDefinition filler = Definition("ACCEPT/FILLER", 1000);
            CardDefinition raidBase = Definition("ACCEPT/RAID-BASE", 1500,
                ap: 1, name: "Acceptance Base");
            CardDefinition impactRaid = Definition("ACCEPT/IMPACT-RAID", 5000,
                keywords: new[] { Keyword.Raid, Keyword.Impact },
                name: "Acceptance Raid",
                raid: new RaidRequirement(RaidRequirementKind.Name,
                    "Acceptance Base"), impact: 2);
            CardDefinition damageSeven = Definition(
                "ACCEPT/DAMAGE-SEVEN", 4000,
                keywords: new[] { Keyword.Damage }, damage: 7);
            CardDefinition damageOne = Definition("ACCEPT/DAMAGE-ONE", 3000,
                keywords: new[] { Keyword.Damage }, damage: 1);
            CardDefinition nullify = Definition("ACCEPT/NULLIFY-BLOCKER", 1000,
                ap: 1, keywords: new[] { Keyword.NullifyImpact });
            CardDefinition final = new CardDefinition("ACCEPT/FINAL",
                CardType.Event, 0, 0, EnergyRequirement.None,
                EnergyRequirement.None, "-", "-", TriggerKind.Final,
                "Final", name: "Acceptance Final");
            var catalog = new Dictionary<string, CardDefinition>
            {
                [filler.CardId] = filler,
                [raidBase.CardId] = raidBase,
                [impactRaid.CardId] = impactRaid,
                [damageSeven.CardId] = damageSeven,
                [damageOne.CardId] = damageOne,
                [nullify.CardId] = nullify,
                [final.CardId] = final
            };
            string[] ids = Enumerable.Repeat(filler.CardId, 30).ToArray();
            ids[1] = raidBase.CardId;
            ids[8] = impactRaid.CardId;
            ids[21] = damageSeven.CardId;
            ids[12] = damageOne.CardId;
            ids[0] = nullify.CardId;
            ids[17] = final.CardId;
            return EvaRedDeckCanonicalizer.Create(ids, catalog);
        }

        private static CardDefinition Definition(string id, int bp,
            int ap = 0, IEnumerable<Keyword> keywords = null,
            string name = "", RaidRequirement raid = null, int impact = 0,
            int damage = 0)
        {
            return new CardDefinition(id, CardType.Character, bp, ap,
                EnergyRequirement.None, EnergyRequirement.None, "-", "-",
                TriggerKind.None, string.Empty, keywords, name, raid, impact,
                damage);
        }

        private sealed class DeterministicClock
        {
            public TimeSpan Now { get; private set; }
            public void Advance(TimeSpan duration) => Now += duration;
        }

        private sealed class DelayedNamedMessageChannel :
            IUANamedMessageChannel
        {
            private static readonly TimeSpan Delay =
                TimeSpan.FromMilliseconds(500);
            private readonly DeterministicClock clock;
            private readonly Dictionary<string,
                CustomMessagingManager.HandleNamedMessageDelegate> handlers =
                new();
            private readonly List<Delivery> pending = new();

            public DelayedNamedMessageChannel(DeterministicClock clock)
            {
                this.clock = clock;
            }

            public bool HasPending => pending.Count != 0;
            public PlayerSnapshot LatestSnapshot { get; private set; }
            public string LastReconnectToken { get; private set; }
            public string DeliveredSnapshotJson { get; private set; } =
                string.Empty;
            public string PendingSummary => string.Join(", ", pending.Select(
                item => $"{item.Name}->{item.TargetClientId}@{item.Due}"));

            public void Register(string name,
                CustomMessagingManager.HandleNamedMessageDelegate handler) =>
                handlers.Add(name, handler);

            public void Unregister(string name) => handlers.Remove(name);

            public void Send(string name, ulong clientId,
                FastBufferWriter writer, NetworkDelivery delivery)
            {
                pending.Add(new Delivery(name, clientId, writer.ToArray(),
                    clock.Now + Delay));
            }

            public int DeliverDue(DelayedNamedMessageChannel destination,
                ulong targetClientId, ulong senderClientId)
            {
                Delivery[] due = pending.Where(item =>
                    item.TargetClientId == targetClientId &&
                    item.Due <= clock.Now).ToArray();
                foreach (Delivery delivery in due)
                {
                    pending.Remove(delivery);
                    destination.Receive(delivery.Name, senderClientId,
                        delivery.Payload);
                }
                return due.Length;
            }

            public void ConsumeDueLocally(ulong targetClientId,
                Action<string, byte[]> consumer)
            {
                Delivery[] due = pending.Where(item =>
                    item.TargetClientId == targetClientId &&
                    item.Due <= clock.Now).ToArray();
                foreach (Delivery delivery in due)
                {
                    pending.Remove(delivery);
                    consumer(delivery.Name, delivery.Payload);
                }
            }

            private void Receive(string name, ulong senderClientId,
                byte[] payload)
            {
                Assert.That(handlers.TryGetValue(name, out var handler),
                    Is.True, name);
                if (name == "fyp.ua.snapshot.v1")
                {
                    DeliveredSnapshotJson +=
                        System.Text.Encoding.UTF8.GetString(payload);
                    DecodeSnapshot(payload, out PlayerSnapshot snapshot);
                    LatestSnapshot = snapshot;
                }
                else if (name == "fyp.ua.reconnect.v1" &&
                    UAReconnectMessageCodec.TryDeserialize(payload,
                        out UAReconnectMessage reconnect) &&
                    reconnect.Kind == UAReconnectMessageKind.Grant)
                {
                    LastReconnectToken = reconnect.Token;
                }
                using var reader = new FastBufferReader(payload,
                    Allocator.Temp);
                handler(senderClientId, reader);
            }

            private sealed class Delivery
            {
                public Delivery(string name, ulong targetClientId,
                    byte[] payload, TimeSpan due)
                {
                    Name = name;
                    TargetClientId = targetClientId;
                    Payload = payload;
                    Due = due;
                }

                public string Name { get; }
                public ulong TargetClientId { get; }
                public byte[] Payload { get; }
                public TimeSpan Due { get; }
            }
        }
    }
}
