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
        public void LostRefreshKeepsPreviousGrantUntilOriginalDeadlineAndConsumesBoth()
        {
            var clock = new FakeClock();
            var service = new UAReconnectService(clock);
            ReconnectGrant original = service.Issue(new PlayerId(1),
                TimeSpan.FromSeconds(30));
            ReconnectGrant refreshed = service.Issue(new PlayerId(1),
                TimeSpan.FromSeconds(30));
            ReconnectGrant otherSeat = service.Issue(new PlayerId(0),
                TimeSpan.FromSeconds(30));
            service.Activate(new PlayerId(1));
            service.Activate(new PlayerId(0));
            clock.Advance(TimeSpan.FromSeconds(30));

            Assert.That(service.TryRebind(otherSeat.Token, 8).Accepted, Is.False);
            ReconnectResult result = service.TryRebind(original.Token, 8);
            Assert.That(result.Accepted, Is.True);
            Assert.That(result.Player, Is.EqualTo(new PlayerId(1)));
            Assert.That(service.TryRebind(original.Token, 9).Accepted, Is.False);
            Assert.That(service.TryRebind(refreshed.Token, 9).Accepted, Is.False);
            service.Activate(new PlayerId(1));
            Assert.That(service.TryRebind(refreshed.Token, 9).Accepted, Is.False,
                "Consuming the old token must revoke its refreshed sibling.");
            Assert.That(service.TryRebind(result.NextGrant.Token, 9).Accepted,
                Is.True);
        }

        [Test]
        public void RefreshWindowRetainsOnlyLatestTwoHashesWithoutExtendingGrace()
        {
            var clock = new FakeClock();
            var service = new UAReconnectService(clock);
            ReconnectGrant oldest = service.Issue(new PlayerId(1),
                TimeSpan.FromSeconds(30));
            service.Activate(new PlayerId(1));
            clock.Advance(TimeSpan.FromSeconds(20));
            ReconnectGrant previous = service.Issue(new PlayerId(1),
                TimeSpan.FromSeconds(30));
            ReconnectGrant current = service.Issue(new PlayerId(1),
                TimeSpan.FromSeconds(30));

            Assert.That(service.TryRebind(oldest.Token, 8).Accepted, Is.False);
            clock.Advance(TimeSpan.FromSeconds(10) + TimeSpan.FromTicks(1));
            Assert.That(service.IsExpired(new PlayerId(1)), Is.True);
            Assert.That(service.TryRebind(previous.Token, 8).Accepted, Is.False);
            Assert.That(service.TryRebind(current.Token, 8).Accepted, Is.False);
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
                UAReconnectMessage.Recovery(new byte[] { 1, 2, 3, 4 }),
                UAReconnectMessage.End("Host 已结束对局，对局结束。")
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
        public void ReconnectCodecRejectsMalformedShapeMatrixForEveryKind()
        {
            string token = new string('a', 32);
            string[] malformed =
            {
                "{\"version\":1,\"kind\":1}",
                "{\"version\":1,\"kind\":1,\"token\":null}",
                "{\"version\":1,\"kind\":1,\"token\":3}",
                $"{{\"version\":1,\"kind\":1,\"token\":\"{token}\",\"extra\":0}}",
                $"{{\"version\":2,\"kind\":1,\"token\":\"{token}\"}}",
                $"{{\"version\":1,\"kind\":1,\"kind\":1,\"token\":\"{token}\"}}",
                $"{{\"version\":1,\"kind\":0,\"token\":\"{token}\"}}",
                $"{{\"version\":1,\"kind\":6,\"token\":\"{token}\"}}",
                $"{{\"version\":1,\"kind\":2,\"token\":\"{token}\"}}",
                $"{{\"version\":1,\"kind\":2,\"token\":\"{token}\",\"lastKnownRevision\":null}}",
                $"{{\"version\":1,\"kind\":2,\"token\":\"{token}\",\"lastKnownRevision\":\"0\"}}",
                $"{{\"version\":1,\"kind\":2,\"token\":\"{token}\",\"lastKnownRevision\":0,\"extra\":0}}",
                "{\"version\":1,\"kind\":3,\"accepted\":true,\"status\":\"重连成功\"}",
                $"{{\"version\":1,\"kind\":3,\"token\":\"{token}\",\"accepted\":false,\"status\":\"token 无效\"}}",
                "{\"version\":1,\"kind\":3,\"accepted\":null,\"status\":\"token 无效\"}",
                "{\"version\":1,\"kind\":3,\"accepted\":false,\"status\":null}",
                "{\"version\":1,\"kind\":3,\"accepted\":false,\"status\":3}",
                "{\"version\":1,\"kind\":3,\"accepted\":false,\"status\":\"token 无效\",\"extra\":0}",
                "{\"version\":1,\"kind\":4}",
                "{\"version\":1,\"kind\":4,\"snapshot\":null}",
                "{\"version\":1,\"kind\":4,\"snapshot\":3}",
                "{\"version\":1,\"kind\":4,\"snapshot\":\"%%%\"}",
                "{\"version\":1,\"kind\":4,\"snapshot\":\"AQ==\\n\"}",
                "{\"version\":1,\"kind\":4,\"snapshot\":\"AQ==\",\"extra\":0}",
                "{\"version\":1,\"kind\":5}",
                "{\"version\":1,\"kind\":5,\"status\":null}",
                "{\"version\":1,\"kind\":5,\"status\":3}",
                "{\"version\":1,\"kind\":5,\"status\":\"Host 已结束对局。\",\"extra\":0}"
            };

            foreach (string json in malformed)
            {
                Assert.That(UAReconnectMessageCodec.TryDeserialize(
                    Encoding.UTF8.GetBytes(json), out _), Is.False, json);
            }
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
        public void RebindPreservesSelectedLifeTriggerBeforeActivationConfirmation()
        {
            MatchState state = CreateState();
            Assert.That(MatchSetupEngine.DecideMulligan(
                state, new PlayerId(0), false).Accepted, Is.True);
            Assert.That(MatchSetupEngine.DecideMulligan(
                state, new PlayerId(1), false).Accepted, Is.True);
            Assert.That(UAPhaseEngine.DecideExtraDraw(
                state, state.ActivePlayer, false).Accepted, Is.True);
            var attackerDefinition = new CardDefinition("TEST/RECONNECT-DAMAGE-TWO",
                CardType.Character, 4000, 0, EnergyRequirement.None,
                EnergyRequirement.None, string.Empty, string.Empty,
                TriggerKind.None, string.Empty, new[] { Keyword.Damage },
                "Reconnect damage two", null, 0, 2);
            state.Player(0).FrontLine.Add(new CardState("reconnect-attacker",
                attackerDefinition, new PlayerId(0), CardZone.FrontLine)
                { Slot = 0 });
            state.Phase = UAPhase.Attack;
            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, state,
                new UAReconnectService(new FakeClock()));
            Assert.That(coordinator.StartHost(7777), Is.True);
            transport.Connect(1);
            string grant = transport.ReconnectToClients.Single().Message.Token;

            transport.ReceiveCommand(0, Command(state, "life-attack",
                new DeclareAttackCommand("reconnect-attacker")));
            EffectSessionSnapshot damage = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0)).PendingEffectSession;
            transport.ReceiveCommand(0, Command(state, "life-reveal",
                new SelectLifeCardsCommand(damage.Id,
                    damage.Candidates.Take(2).Select(candidate =>
                        candidate.Token).ToArray())));
            if (state.AttackStep == AttackStep.AwaitingBlockDecision)
                transport.ReceiveCommand(1, Command(state, "life-pass-block",
                    new PassBlockCommand()));
            PlayerSnapshot selection = PlayerSnapshotBuilder.Build(
                state, new PlayerId(1));
            Assert.That(transport.Rejections, Is.Empty);
            Assert.That(selection.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(selection.PendingEffectSession.Candidates,
                Has.Count.EqualTo(2));
            string selectedId = selection.Players[1].RevealedLife.Cards[1].InstanceId;
            string remainingId = selection.Players[1].RevealedLife.Cards[0].InstanceId;
            transport.ReceiveCommand(1, Command(state, "life-choose",
                new ChooseCardsCommand(selection.PendingEffectSession.Id,
                    new[] { selection.PendingEffectSession.Candidates[1].Token })));
            Assert.That(transport.Rejections, Is.Empty);
            PlayerSnapshot before = PlayerSnapshotBuilder.Build(state,
                new PlayerId(1));
            Assert.That(before.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeTriggerActivationRuleId));
            Assert.That(before.PendingEffectSession.SourceInstanceId,
                Is.EqualTo(selectedId));
            byte[] beforePayload = NetworkDtoMapper.SerializeSnapshot(before,
                new PlayerId(1), Array.Empty<MatchEvent>());
            long revision = state.Revision;
            string[] CardLocations() => state.Players.SelectMany(player =>
                new[] { player.Deck, player.Hand, player.Life, player.RevealedLife,
                    player.FrontLine, player.EnergyLine, player.Outside, player.Removed }
                .SelectMany((cards, zone) => cards.Select((card, index) =>
                    $"{player.Id.Value}:{zone}:{index}:{card.TopInstanceId}:{card.Zone}:{card.Slot}")))
                .ToArray();
            string[] cardLocations = CardLocations();

            transport.Disconnect(1);
            Assert.That(coordinator.IsMatchPaused, Is.True);
            transport.Connect(5);
            transport.ReceiveReconnect(5, UAReconnectMessage.Request(grant,
                revision));

            Assert.That(coordinator.TryGetSeat(5, out PlayerId rebound), Is.True);
            Assert.That(rebound, Is.EqualTo(new PlayerId(1)));
            Assert.That(coordinator.TryGetSeat(1, out _), Is.False);
            Assert.That(coordinator.IsMatchPaused, Is.False);
            Assert.That(state.Revision, Is.EqualTo(revision));
            Assert.That(CardLocations(), Is.EqualTo(cardLocations),
                "Reconnect cannot move or reorder cards in any authoritative zone.");
            UAReconnectMessage recovery = transport.ReconnectToClients.Single(item =>
                item.ClientId == 5 && item.Message.Kind ==
                UAReconnectMessageKind.Recovery).Message;
            CollectionAssert.AreEqual(beforePayload, recovery.SnapshotPayload,
                "Reconnect must preserve the complete viewer payload without moving cards.");
            CollectionAssert.AreEqual(beforePayload,
                NetworkDtoMapper.SerializeSnapshot(PlayerSnapshotBuilder.Build(
                    state, new PlayerId(1)), new PlayerId(1),
                    Array.Empty<MatchEvent>()));
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                recovery.SnapshotPayload, out PlayerSnapshot restored,
                out IReadOnlyList<MatchEvent> events), Is.True);
            Assert.That(events, Is.Empty);
            Assert.That(restored.Revision, Is.EqualTo(revision));
            Assert.That(restored.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeTriggerActivationRuleId));
            Assert.That(restored.PendingEffectSession.Id,
                Is.EqualTo(before.PendingEffectSession.Id));
            Assert.That(restored.PendingEffectSession.SourceInstanceId,
                Is.EqualTo(selectedId));
            Assert.That(restored.PendingEffectSession.StepId,
                Is.EqualTo(before.PendingEffectSession.StepId));
            Assert.That(restored.PendingEffectSession.IsOptional, Is.True);
            Assert.That(restored.PendingEffectSession.Candidates.Select(candidate =>
                candidate.Token), Is.EqualTo(before.PendingEffectSession.Candidates
                    .Select(candidate => candidate.Token)));
            Assert.That(restored.PendingTriggerCheck.CurrentTriggerInstanceId,
                Is.EqualTo(selectedId));
            Assert.That(restored.PendingTriggerCheck.RevealedInstanceIds,
                Is.EqualTo(before.PendingTriggerCheck.RevealedInstanceIds));
            Assert.That(restored.PendingTriggerCheck.OrderedTriggerInstanceIds,
                Is.EqualTo(before.PendingTriggerCheck.OrderedTriggerInstanceIds));
            Assert.That(restored.PendingTriggerCheck.NextTriggerIndex,
                Is.EqualTo(before.PendingTriggerCheck.NextTriggerIndex));
            Assert.That(restored.Players[1].RevealedLife.Cards.Select(card =>
                card.InstanceId), Is.EqualTo(before.Players[1].RevealedLife.Cards
                    .Select(card => card.InstanceId)));
            Assert.That(restored.Players[1].RevealedLife.Cards.Select(card =>
                card.InstanceId), Is.EquivalentTo(new[] { remainingId, selectedId }));
            Assert.That(state.Player(1).Outside, Is.Empty);
            Assert.That(SnapshotPrivacyScanner.Scan(restored, state,
                new PlayerId(1)), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RebindRestoresAttackEndQueueWithoutReplayingProcessedSource(
            bool activationConfirmation)
        {
            MatchState state = ProcessAttackEndSource(
                activationConfirmation ? 1 : 2,
                opensNestedSession: false,
                out AttackEndRecoveryRule rule,
                out CardState processed,
                out CardState[] remaining,
                out _);

            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, state,
                new UAReconnectService(new FakeClock()));
            coordinator.StartHost(7777);
            transport.Connect(1);
            string token = transport.ReconnectToClients.Single().Message.Token;
            transport.Disconnect(1);
            transport.Connect(5);

            transport.ReceiveReconnect(5, UAReconnectMessage.Request(token,
                state.Revision));

            UAReconnectMessage recovery = transport.ReconnectToClients
                .Single(item => item.Message.Kind ==
                    UAReconnectMessageKind.Recovery).Message;
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                recovery.SnapshotPayload, out PlayerSnapshot snapshot,
                out _), Is.True);
            Assert.That(snapshot.PendingAttackEnd.Owner,
                Is.EqualTo(new PlayerId(1)));
            Assert.That(snapshot.PendingAttackEnd.CandidateInstanceIds,
                Is.EqualTo(remaining.Select(card => card.TopInstanceId)));
            Assert.That(snapshot.PendingAttackEnd.CandidateInstanceIds,
                Does.Not.Contain(processed.TopInstanceId));
            Assert.That(snapshot.PendingAttackEnd.CurrentSourceInstanceId,
                Is.EqualTo(activationConfirmation
                    ? remaining[0].TopInstanceId
                    : null));
            Assert.That(snapshot.PendingEffectSession.Owner,
                Is.EqualTo(new PlayerId(1)));
            Assert.That(state.PendingEffectSession.CandidateInstanceIds,
                Does.Not.Contain(processed.TopInstanceId));
            Assert.That(state.PendingAttackEndQueue.RemainingSources.Select(
                source => source.SourceInstanceId),
                Does.Not.Contain(processed.TopInstanceId));
            Assert.That(rule.ActivatedSourceIds,
                Is.EqualTo(new[] { processed.TopInstanceId }));
            Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state,
                new PlayerId(1)), Is.Empty);
        }

        [Test]
        public void RebindOmitsEmptyAttackEndQueueWhileNestedSessionContinues()
        {
            MatchState state = ProcessAttackEndSource(
                remainingSourceCount: 0,
                opensNestedSession: true,
                out _,
                out _,
                out _,
                out EvaRedRuleRegistry registry);
            EffectSessionState nested = state.PendingEffectSession;

            Assert.That(state.PendingAttackEndQueue.RemainingSources,
                Is.Empty);
            Assert.DoesNotThrow(() => PlayerSnapshotBuilder.Build(
                state, new PlayerId(1)));

            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, state,
                new UAReconnectService(new FakeClock()));
            coordinator.StartHost(7777);
            transport.Connect(1);
            string token = transport.ReconnectToClients.Single().Message.Token;
            transport.Disconnect(1);
            transport.Connect(5);
            transport.ReceiveReconnect(5, UAReconnectMessage.Request(token,
                state.Revision));

            PlayerSnapshot snapshot;
            UAReconnectMessage recovery = transport.ReconnectToClients.Single(
                item => item.Message.Kind == UAReconnectMessageKind.Recovery)
                .Message;
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                recovery.SnapshotPayload, out snapshot, out _), Is.True);
            Assert.That(snapshot.PendingAttackEnd, Is.Null);
            Assert.That(snapshot.PendingEffectSession.Id, Is.EqualTo(nested.Id));
            Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state,
                new PlayerId(1)), Is.Empty);

            var processor = new MatchCommandProcessor(registry);
            CommandResult continued = processor.Process(state, new PlayerId(1),
                new MatchCommandEnvelope(state.MatchId, "finish-nested",
                    state.Revision, new ChooseOptionCommand(nested.Id,
                        nested.CandidateTokens.Single())));

            Assert.That(continued.Accepted, Is.True);
            Assert.That(state.PendingAttackEndQueue, Is.Null);
            Assert.That(state.PendingEffectSession, Is.Null);
        }

        [TestCase(AttackStep.SelectingInitialLife, 0, 1, 0)]
        [TestCase(AttackStep.AwaitingBlockDecision, 1, 1, 0)]
        [TestCase(AttackStep.SelectingBlocker, 1, 1, 0)]
        [TestCase(AttackStep.AdjustingImpactLife, 2, 2, 1)]
        public void RecoveryRestoresApprovedOpaqueLifeReservationsForBothSeats(
            AttackStep attackStep,
            int reservedCount,
            int directHitTargetCount,
            int effectiveImpactTargetCount)
        {
            MatchState state = CreateState();
            MatchSetupEngine.DecideMulligan(
                state, new PlayerId(0), false);
            MatchSetupEngine.DecideMulligan(
                state, new PlayerId(1), false);
            UAPhaseEngine.DecideExtraDraw(
                state, state.ActivePlayer, false);
            CardState attacker = state.Player(0).Hand[0];
            state.Player(0).Hand.RemoveAt(0);
            attacker.Zone = CardZone.FrontLine;
            attacker.Slot = 0;
            state.Player(0).FrontLine.Add(attacker);
            CardState[] reserved = state.Player(1).Life
                .Take(reservedCount).ToArray();
            state.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1),
                attacker.TopInstanceId);
            state.Phase = UAPhase.Attack;
            state.AttackStep = attackStep;
            state.PendingAttack.SetReservedLife(
                reserved.Select(card => card.TopInstanceId));
            state.PendingAttack.DirectHitTargetCount = directHitTargetCount;
            state.PendingAttack.EffectiveImpactTargetCount =
                effectiveImpactTargetCount;
            if (attackStep == AttackStep.SelectingInitialLife)
            {
                state.PendingEffectSession = new EffectSessionState(
                    "recovery-initial-life", new PlayerId(0), 1,
                    state.Player(1).Life.Select(card => card.TopInstanceId),
                    EffectSessionKind.LifeDamageSelection);
            }
            else if (attackStep == AttackStep.AdjustingImpactLife)
            {
                state.PendingEffectSession = new EffectSessionState(
                    "recovery-impact-adjustment", new PlayerId(0), 1,
                    reserved.Select(card => card.TopInstanceId),
                    EffectSessionKind.LifeDamageSelection);
            }

            foreach (PlayerId viewer in new[]
            {
                new PlayerId(0),
                new PlayerId(1)
            })
            {
                PlayerSnapshot original = PlayerSnapshotBuilder.Build(
                    state, viewer);
                byte[] recoveryWire = UAReconnectMessageCodec.Serialize(
                    UAReconnectMessage.Recovery(
                        NetworkDtoMapper.SerializeSnapshot(original, viewer,
                            Array.Empty<MatchEvent>())));
                Assert.That(UAReconnectMessageCodec.TryDeserialize(
                    recoveryWire, out UAReconnectMessage recovery), Is.True);
                Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                    recovery.SnapshotPayload, out PlayerSnapshot restored,
                    out _), Is.True);

                Assert.That(restored.PendingAttack.ReservedLifeBackTokens,
                    Is.EqualTo(original.PendingAttack.ReservedLifeBackTokens));
                Assert.That(restored.PendingAttack.ReservedLifeBackTokens,
                    Is.EqualTo(restored.Players[1].Life.Cards
                        .Take(reservedCount)
                        .Select(card => card.BackToken)));
                Assert.That(restored.AttackStep, Is.EqualTo(attackStep));
                Assert.That(restored.PendingAttack.DirectHitTargetCount,
                    Is.EqualTo(directHitTargetCount));
                Assert.That(restored.PendingAttack
                        .EffectiveImpactTargetCount,
                    Is.EqualTo(effectiveImpactTargetCount));
                Assert.That(restored.Players.SelectMany(player =>
                        player.Life.Cards).All(card =>
                        card.InstanceId == null &&
                        card.DefinitionId == null), Is.True);
                Assert.That(SnapshotPrivacyScanner.Scan(
                    restored, state, viewer), Is.Empty);
            }
        }

        [TestCase(4, false)]
        [TestCase(3, true)]
        public void RebindSendFailureOrDisconnectDuringResultNeverLeavesAuthority(
            int affectedKindValue, bool disconnectDuringSend)
        {
            var affectedKind = (UAReconnectMessageKind)affectedKindValue;
            MatchState state = CreateState();
            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, state,
                new UAReconnectService(new FakeClock()));
            coordinator.StartHost(7777);
            transport.Connect(1);
            string token = transport.ReconnectToClients.Single().Message.Token;
            transport.Disconnect(1);
            transport.Connect(8);
            if (disconnectDuringSend)
                transport.DisconnectDuringSend = affectedKind;
            else
                transport.FailedReconnectKinds.Add(affectedKind);

            transport.ReceiveReconnect(8,
                UAReconnectMessage.Request(token, state.Revision));

            Assert.That(coordinator.TryGetSeat(8, out _), Is.False);
            Assert.That(coordinator.IsMatchPaused, Is.True);
            Assert.That(coordinator.IsMatchEndedSafely, Is.True);
            Assert.That(state.Revision, Is.Zero);
        }

        [Test]
        public void DuplicateDisconnectAndCallbacksAfterDisposeAreIdempotent()
        {
            MatchState state = CreateState();
            var transport = new ReconnectTransport();
            var coordinator = new UANetworkCoordinator(transport, state,
                new UAReconnectService(new FakeClock()));
            coordinator.StartHost(7777);
            transport.Connect(1);
            transport.Disconnect(1);
            transport.Disconnect(1);
            string status = coordinator.ConnectionStatus;
            coordinator.Dispose();

            transport.Connect(9);
            transport.ReceiveCommand(0, Command(state, "after-dispose",
                new DecideMulliganCommand(false)));
            transport.ReceiveReconnect(9, null);

            Assert.That(state.Revision, Is.Zero);
            Assert.That(coordinator.ConnectionStatus, Is.EqualTo(status));
            Assert.That(coordinator.TryGetSeat(9, out _), Is.False);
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
            Assert.That(coordinator.ConnectionStatus, Does.Contain("timed out"));
            Assert.That(state.Revision, Is.EqualTo(revision));
            Assert.That(transport.DisconnectedClients, Does.Contain(3UL));
            Assert.That(transport.ReconnectToClients.Any(item =>
                item.ClientId == 3 && item.Message.Kind ==
                UAReconnectMessageKind.End &&
                item.Message.Status.Contains("timed out")), Is.True);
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
            Assert.That(coordinator.ConnectionStatus, Does.Contain("reconnecting"));
            Assert.That(transport.ReconnectToServer.Single().Kind,
                Is.EqualTo(UAReconnectMessageKind.Request));
            Assert.That(transport.ReconnectToServer.Single().Token,
                Is.EqualTo(token));
            Assert.That(transport.ReconnectToServer.Single()
                .LastKnownRevision, Is.EqualTo(9));
            Assert.That(coordinator.RequestSnapshot(-1), Is.False);
        }

        [Test]
        public void ClientTemporaryTransportLossRestartsAndAutomaticallyRequestsRecovery()
        {
            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, null);
            coordinator.StartClient("127.0.0.1", 7777);
            string token = new string('c', 32);
            transport.ReceiveReconnect(0, UAReconnectMessage.Grant(token));
            transport.Disconnect(0);
            transport.Connect(0);

            bool submitted = coordinator.Submit(new MatchCommandEnvelope(
                "match", "after-host-left", 0,
                new AdvancePhaseCommand()));

            Assert.That(submitted, Is.False);
            Assert.That(coordinator.IsMatchEndedSafely, Is.False);
            Assert.That(coordinator.IsMatchPaused, Is.True);
            Assert.That(coordinator.ConnectionStatus,
                Does.Contain("reconnecting"));
            Assert.That(transport.ClientRestartRequests, Is.EqualTo(1));
            Assert.That(transport.ReconnectToServer, Has.Count.EqualTo(1));
            Assert.That(transport.ReconnectToServer[0].Kind,
                Is.EqualTo(UAReconnectMessageKind.Request));
            Assert.That(transport.ReconnectToServer[0].Token,
                Is.EqualTo(token));
            Assert.That(transport.ReconnectToServer[0].LastKnownRevision,
                Is.EqualTo(0));
            Assert.That(transport.ClientCommands, Is.Empty);
            Assert.That(transport.HostMigrationStarts, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DuplicateClientDisconnectDoesNotAbortPendingRecovery(bool recover)
        {
            var clock = new FakeClock();
            var transport = new ReconnectTransport();
            using var client = new UANetworkCoordinator(transport, null,
                new UAReconnectService(clock));
            client.StartClient("127.0.0.1", 7777);
            transport.ReceiveReconnect(0, UAReconnectMessage.Grant(new string('c', 32)));
            transport.Disconnect(0);
            clock.Advance(TimeSpan.FromSeconds(10));
            transport.Disconnect(0);

            Assert.That(client.IsMatchEndedSafely, Is.False,
                "Shutdown/reconnect may emit another disconnect callback; recovery must remain active.");
            Assert.That(client.IsMatchPaused, Is.True);
            Assert.That(transport.ClientRestartRequests, Is.EqualTo(1));
            if (recover)
            {
                transport.Connect(0);
                Assert.That(transport.ReconnectToServer, Has.Count.EqualTo(1));
                MatchState state = CreateState();
                transport.ReceiveReconnect(0, UAReconnectMessage.Recovery(
                    NetworkDtoMapper.SerializeSnapshot(PlayerSnapshotBuilder.Build(
                        state, new PlayerId(1)), new PlayerId(1), Array.Empty<MatchEvent>())));
                Assert.That(client.IsMatchPaused, Is.False);
                Assert.That(client.IsMatchEndedSafely, Is.False);
            }
            else
            {
                clock.Advance(TimeSpan.FromSeconds(20) + TimeSpan.FromTicks(1));
                client.Tick();
                Assert.That(client.IsMatchEndedSafely, Is.True,
                    "Repeated callbacks must not extend the original recovery deadline.");
            }
        }

        [Test]
        public void DisconnectBeforeRecoverySnapshotStartsAnotherBoundedAttempt()
        {
            var clock = new FakeClock();
            var transport = new ReconnectTransport();
            using var client = new UANetworkCoordinator(transport, null,
                new UAReconnectService(clock));
            client.StartClient("127.0.0.1", 7777);
            transport.ReceiveReconnect(0, UAReconnectMessage.Grant(new string('c', 32)));
            transport.Disconnect(0);
            transport.Connect(0);
            transport.Disconnect(0);
            clock.Advance(TimeSpan.FromSeconds(1));

            client.Tick();

            Assert.That(transport.ClientRestartRequests, Is.EqualTo(2),
                "A failed recovery connection must be retried instead of waiting idle until timeout.");
            Assert.That(client.IsMatchEndedSafely, Is.False);
            transport.Connect(0);
            MatchState state = CreateState();
            transport.ReceiveReconnect(0, UAReconnectMessage.Recovery(
                NetworkDtoMapper.SerializeSnapshot(PlayerSnapshotBuilder.Build(
                    state, new PlayerId(1)), new PlayerId(1), Array.Empty<MatchEvent>())));
            Assert.That(client.IsMatchPaused, Is.False);
        }

        [Test]
        public void InterruptedRecoveryRestoresOriginalSeatWithRotatedGrant()
        {
            var clock = new FakeClock();
            MatchState state = CreateState();
            var hostTransport = new ReconnectTransport();
            var clientTransport = new ReconnectTransport();
            using var host = new UANetworkCoordinator(hostTransport, state,
                new UAReconnectService(clock));
            using var client = new UANetworkCoordinator(clientTransport, null,
                new UAReconnectService(clock));
            host.StartHost(7777);
            client.StartClient("127.0.0.1", 7777);
            hostTransport.Connect(1);
            clientTransport.ReceiveReconnect(0, hostTransport.ReconnectToClients.Single().Message);
            hostTransport.Disconnect(1);
            clientTransport.Disconnect(0);
            long revision = state.Revision;

            foreach (ulong connection in new ulong[] { 2, 3 })
            {
                hostTransport.Connect(connection);
                clientTransport.Connect(0);
                hostTransport.ReceiveReconnect(connection, clientTransport.ReconnectToServer.Last());
                UAReconnectMessage accepted = hostTransport.ReconnectToClients.Single(item =>
                    item.ClientId == connection && item.Message.Kind == UAReconnectMessageKind.Result).Message;
                Assert.That(accepted.Accepted, Is.True);
                clientTransport.ReceiveReconnect(0, accepted);
                if (connection == 2)
                {
                    hostTransport.Disconnect(connection);
                    clientTransport.Disconnect(0);
                    clock.Advance(TimeSpan.FromSeconds(1));
                    client.Tick();
                    Assert.That(clientTransport.ClientRestartRequests, Is.EqualTo(2));
                    continue;
                }
                clientTransport.ReceiveReconnect(0, hostTransport.ReconnectToClients.Single(item =>
                    item.ClientId == connection && item.Message.Kind == UAReconnectMessageKind.Recovery).Message);
            }

            Assert.That(host.TryGetSeat(3, out PlayerId seat), Is.True);
            Assert.That(seat, Is.EqualTo(new PlayerId(1)));
            Assert.That(host.TryGetSeat(1, out _), Is.False);
            Assert.That(host.TryGetSeat(2, out _), Is.False);
            Assert.That(host.IsMatchPaused, Is.False);
            Assert.That(client.IsMatchPaused, Is.False);
            Assert.That(client.IsMatchEndedSafely, Is.False);
            Assert.That(state.Revision, Is.EqualTo(revision));
        }

        [Test]
        public void AutomaticReconnectRequestSendFailureRetriesWithinGrace()
        {
            var clock = new FakeClock();
            var transport = new ReconnectTransport
            {
                ReconnectToServerSucceeds = false
            };
            using var coordinator = new UANetworkCoordinator(transport, null,
                new UAReconnectService(clock));
            coordinator.StartClient("127.0.0.1", 7777);
            transport.ReceiveReconnect(0,
                UAReconnectMessage.Grant(new string('c', 32)));
            transport.Disconnect(0);

            transport.Connect(0);

            Assert.That(coordinator.IsMatchEndedSafely, Is.False);
            Assert.That(coordinator.IsMatchPaused, Is.True);
            transport.ReconnectToServerSucceeds = true;
            clock.Advance(TimeSpan.FromSeconds(1));
            coordinator.Tick();
            Assert.That(transport.ClientRestartRequests, Is.EqualTo(2));
            transport.Connect(0);
            Assert.That(transport.ReconnectToServer.Last().Kind,
                Is.EqualTo(UAReconnectMessageKind.Request));
        }

        [Test]
        public void SuddenHostDropWithoutEndMessageTimesOutClientSafely()
        {
            var clock = new FakeClock();
            var transport = new ReconnectTransport();
            using var client = new UANetworkCoordinator(transport, null,
                new UAReconnectService(clock));
            client.StartClient("127.0.0.1", 7777);
            transport.ReceiveReconnect(0,
                UAReconnectMessage.Grant(new string('e', 32)));
            transport.Disconnect(0);

            clock.Advance(TimeSpan.FromSeconds(30) + TimeSpan.FromTicks(1));
            client.Tick();

            Assert.That(client.IsMatchEndedSafely, Is.True);
            Assert.That(client.IsMatchPaused, Is.True);
            Assert.That(client.ConnectionStatus,
                Does.Contain("Host disconnected").And.Contain("match ended"));
            Assert.That(transport.HostMigrationStarts, Is.Zero);
            Assert.That(client.Submit(new AdvancePhaseCommand()), Is.False);
        }

        [Test]
        public void IntentionalHostEndIsTypedAndClientNeverAttemptsMigrationOrRestart()
        {
            MatchState state = CreateState();
            var hostTransport = new ReconnectTransport();
            using var host = new UANetworkCoordinator(hostTransport, state,
                new UAReconnectService(new FakeClock()));
            host.StartHost(7777);
            hostTransport.Connect(1);

            host.EndMatch("Host 已结束对局，对局结束。");

            UAReconnectMessage end = hostTransport.ReconnectToClients
                .Single(item => item.ClientId == 1 && item.Message.Kind ==
                    UAReconnectMessageKind.End).Message;
            var clientTransport = new ReconnectTransport();
            using var client = new UANetworkCoordinator(clientTransport, null);
            client.StartClient("127.0.0.1", 7777);
            clientTransport.ReceiveReconnect(0, end);
            clientTransport.Disconnect(0);

            Assert.That(client.IsMatchEndedSafely, Is.True);
            Assert.That(client.IsMatchPaused, Is.True);
            Assert.That(client.ConnectionStatus,
                Is.EqualTo("Host 已结束对局，对局结束。"));
            Assert.That(clientTransport.ClientRestartRequests, Is.Zero);
            Assert.That(clientTransport.HostMigrationStarts, Is.Zero);
        }

        [Test]
        public void IntentionalHostEndAlsoNotifiesAnUnboundReconnectCandidate()
        {
            MatchState state = CreateState();
            var transport = new ReconnectTransport();
            using var host = new UANetworkCoordinator(transport, state,
                new UAReconnectService(new FakeClock()));
            host.StartHost(7777);
            transport.Connect(1);
            transport.Disconnect(1);
            transport.Connect(5);

            host.EndMatch("Host 已结束对局，对局结束。");

            Assert.That(transport.ReconnectToClients.Any(item =>
                item.ClientId == 5 && item.Message.Kind ==
                UAReconnectMessageKind.End), Is.True);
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

        [Test]
        public void BattleBindingAllowsAttackIntentRetryAfterCommandRejection()
        {
            MatchState state = CreateState();
            MatchSetupEngine.DecideMulligan(state, new PlayerId(0), false);
            MatchSetupEngine.DecideMulligan(state, new PlayerId(1), false);
            UAPhaseEngine.DecideExtraDraw(state, state.ActivePlayer, false);
            CardState attacker = state.Player(0).Hand[0];
            state.Player(0).Hand.RemoveAt(0);
            attacker.Zone = CardZone.FrontLine;
            attacker.Slot = 0;
            state.Player(0).FrontLine.Add(attacker);
            state.PendingAttack = new PendingAttackState(
                new PlayerId(0), new PlayerId(1), attacker.TopInstanceId);
            state.PendingAttack.SetReservedLife(new[]
            {
                state.Player(1).Life[0].TopInstanceId
            });
            state.Phase = UAPhase.Attack;
            state.AttackStep = AttackStep.AwaitingBlockDecision;
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(1));

            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, null);
            coordinator.StartClient("127.0.0.1", 7777);
            GameObject owner = Track(new GameObject("rejection-retry-binding"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UABattlePresenter presenter = owner.AddComponent<UABattlePresenter>();
            UAEffectSessionPresenter effect =
                owner.AddComponent<UAEffectSessionPresenter>();
            FieldInfo presenterAdapter = typeof(UABattlePresenter).GetField(
                "inputAdapter", BindingFlags.Instance |
                BindingFlags.NonPublic);
            Assert.That(presenterAdapter, Is.Not.Null);
            presenterAdapter.SetValue(presenter, adapter);
            using var binding = new UANetworkBattleBinding(coordinator,
                new PlayerId(1), presenter, adapter, effect, null, _ => { });
            transport.ReceiveSnapshot(NetworkDtoMapper.SerializeSnapshot(
                snapshot, new PlayerId(1), Array.Empty<MatchEvent>()));

            adapter.RequestBeginBlockSelection();
            Assert.That(adapter.AttackIntentPending, Is.True);
            Assert.That(transport.ClientCommands, Has.Count.EqualTo(1));

            transport.ReceiveRejection(NetworkDtoMapper.SerializeRejection(
                RejectReason.InvalidTarget));

            Assert.That(adapter.AttackIntentPending, Is.False);
            adapter.RequestBeginBlockSelection();
            Assert.That(transport.ClientCommands, Has.Count.EqualTo(2));
        }

        [Test]
        public void BattleBindingHydratesSnapshotReceivedBeforeSceneBinding()
        {
            MatchState state = CreateState();
            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, state,
                new UAReconnectService(new FakeClock()));
            coordinator.StartHost(7777);
            transport.Connect(1);
            coordinator.PublishCurrentSnapshots();

            GameObject owner = Track(new GameObject("late-network-binding"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UABattlePresenter presenter = owner.AddComponent<UABattlePresenter>();
            UAEffectSessionPresenter effect =
                owner.AddComponent<UAEffectSessionPresenter>();
            using var binding = new UANetworkBattleBinding(coordinator,
                new PlayerId(0), presenter, adapter, effect, null, _ => { });

            Assert.That(adapter.InputEnabled, Is.True);
        }

        [Test]
        public void BattleBindingInitialHydrationPreservesLaterRecoveryLatch()
        {
            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, null);
            coordinator.StartClient("127.0.0.1", 7777);
            GameObject canvasObject = Track(new GameObject(
                "binding-hydration-canvas", typeof(RectTransform),
                typeof(Canvas)));
            GameObject owner = Track(new GameObject("binding-hydration"));
            owner.transform.SetParent(canvasObject.transform, false);
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UABattlePresenter presenter = owner.AddComponent<UABattlePresenter>();
            UAEffectSessionPresenter effect =
                owner.AddComponent<UAEffectSessionPresenter>();
            FieldInfo presenterAdapter = typeof(UABattlePresenter).GetField(
                "inputAdapter", BindingFlags.Instance |
                BindingFlags.NonPublic);
            Assert.That(presenterAdapter, Is.Not.Null);
            presenterAdapter.SetValue(presenter, adapter);
            using var binding = new UANetworkBattleBinding(coordinator,
                new PlayerId(0), presenter, adapter, effect, null, _ => { });
            PlayerSnapshot initial = ExtraDrawSnapshot(1);

            transport.ReceiveSnapshot(NetworkDtoMapper.SerializeSnapshot(
                initial, new PlayerId(0), Array.Empty<MatchEvent>()));

            UAYesNoConfirmationDialog dialog = canvasObject
                .GetComponentInChildren<UAYesNoConfirmationDialog>(true);
            Assert.That(dialog, Is.Not.Null);
            Assert.That(dialog.gameObject.activeSelf, Is.True,
                "The first ordinary snapshot must complete initial hydration.");
            Assert.That(adapter.InputEnabled, Is.True);
            YesButton(dialog).onClick.Invoke();
            AssertExtraDrawCommand(transport.ClientCommands);
            transport.ClientCommands.Clear();

            PlayerSnapshot beforePause = ExtraDrawSnapshot(2);
            transport.ReceiveSnapshot(NetworkDtoMapper.SerializeSnapshot(
                beforePause, new PlayerId(0), Array.Empty<MatchEvent>()));
            Assert.That(dialog.gameObject.activeSelf, Is.True);
            transport.ReceiveReconnect(0,
                UAReconnectMessage.Grant(new string('f', 32)));
            transport.Disconnect(0);
            Assert.That(dialog.gameObject.activeSelf, Is.False);
            Assert.That(adapter.InputEnabled, Is.False);

            PlayerSnapshot duringPause = ExtraDrawSnapshot(3);
            byte[] duringPausePayload = NetworkDtoMapper.SerializeSnapshot(
                duringPause, new PlayerId(0), Array.Empty<MatchEvent>());
            transport.ReceiveSnapshot(duringPausePayload);

            Assert.That(dialog.gameObject.activeSelf, Is.False,
                "Ordinary snapshots after hydration cannot end recovery.");
            YesButton(dialog).onClick.Invoke();
            Assert.That(transport.ClientCommands, Is.Empty);

            transport.ReceiveReconnect(0,
                UAReconnectMessage.Recovery(duringPausePayload));

            Assert.That(dialog.gameObject.activeSelf, Is.True);
            Assert.That(adapter.InputEnabled, Is.True);
            YesButton(dialog).onClick.Invoke();
            AssertExtraDrawCommand(transport.ClientCommands);
        }

        [Test]
        public void BattleBindingIgnoresCoordinatorCallbacksAfterDispose()
        {
            MatchState state = CreateState();
            var transport = new ReconnectTransport();
            using var coordinator = new UANetworkCoordinator(transport, state,
                new UAReconnectService(new FakeClock()));
            coordinator.StartHost(7777);
            GameObject owner = Track(new GameObject("disposed-binding"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UABattlePresenter presenter = owner.AddComponent<UABattlePresenter>();
            UAEffectSessionPresenter effect =
                owner.AddComponent<UAEffectSessionPresenter>();
            var binding = new UANetworkBattleBinding(coordinator,
                new PlayerId(0), presenter, adapter, effect, null, _ => { });
            coordinator.PublishCurrentSnapshots();
            Assert.That(adapter.InputEnabled, Is.True);
            binding.Dispose();

            coordinator.PublishCurrentSnapshots();

            Assert.That(adapter.InputEnabled, Is.False);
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

        private static CardState MoveToPublicLine(PlayerMatchState player,
            CardZone zone, int slot)
        {
            CardState card = player.Deck[0];
            player.Deck.RemoveAt(0);
            card.Zone = zone;
            card.Slot = slot;
            if (zone == CardZone.FrontLine)
                player.FrontLine.Add(card);
            else
                player.EnergyLine.Add(card);
            return card;
        }

        private static MatchState ProcessAttackEndSource(
            int remainingSourceCount,
            bool opensNestedSession,
            out AttackEndRecoveryRule rule,
            out CardState processed,
            out CardState[] remaining,
            out EvaRedRuleRegistry registry)
        {
            MatchState state = CreateState();
            Assert.That(MatchSetupEngine.DecideMulligan(
                state, new PlayerId(0), false).Accepted, Is.True);
            Assert.That(MatchSetupEngine.DecideMulligan(
                state, new PlayerId(1), false).Accepted, Is.True);
            Assert.That(UAPhaseEngine.DecideExtraDraw(
                state, state.ActivePlayer, false).Accepted, Is.True);
            CardState attacker = MoveToPublicLine(state.Player(0),
                CardZone.FrontLine, 0);
            processed = AddAttackEndSource(state.Player(1), "processed", 0);
            remaining = Enumerable.Range(0, remainingSourceCount).Select(
                index => AddAttackEndSource(state.Player(1),
                    "remaining-" + index, index + 1)).ToArray();
            state.Phase = UAPhase.Attack;
            state.AttackStep = AttackStep.AttackEnd;
            state.PendingAttack = new PendingAttackState(new PlayerId(0),
                new PlayerId(1), attacker.TopInstanceId);
            rule = new AttackEndRecoveryRule(opensNestedSession);
            registry = new EvaRedRuleRegistry(new EvaRedCardRule[] { rule });
            var engine = new UAAttackEndEngine(registry);
            var sessions = new EffectSessionEngine();

            Assert.That(engine.Begin(state).Accepted, Is.True);
            if (state.PendingEffectSession.RuleId ==
                UAAttackEndEngine.SourceSelectionRuleId)
            {
                int index = state.PendingEffectSession.CandidateInstanceIds
                    .ToList().IndexOf(processed.TopInstanceId);
                Assert.That(sessions.ChooseCards(state, new PlayerId(1),
                    state.PendingEffectSession.Id, new[]
                    {
                        state.PendingEffectSession.CandidateTokens[index]
                    }).Accepted, Is.True);
                Assert.That(engine.TryResolveSystemSession(state,
                    out RuleResult selected), Is.True);
                Assert.That(selected.Accepted, Is.True);
            }

            EffectSessionState activation = state.PendingEffectSession;
            Assert.That(activation.RuleId,
                Is.EqualTo(UAAttackEndEngine.ActivationRuleId));
            Assert.That(sessions.ChooseOption(state, new PlayerId(1),
                activation.Id, activation.CandidateTokens.Single()).Accepted,
                Is.True);
            Assert.That(engine.TryResolveSystemSession(state,
                out RuleResult resolved), Is.True);
            Assert.That(resolved.Accepted, Is.True);
            return state;
        }

        private static CardState AddAttackEndSource(PlayerMatchState player,
            string instanceId, int slot)
        {
            var definition = new CardDefinition(AttackEndRecoveryRule.RuleCardId,
                CardType.Character, 3000, 0, EnergyRequirement.None,
                EnergyRequirement.None, "-", "-", TriggerKind.None,
                string.Empty, Array.Empty<Keyword>(), "Attack End test", null,
                0, 1);
            var card = new CardState(instanceId, definition, player.Id,
                CardZone.FrontLine) { Slot = slot };
            player.FrontLine.Add(card);
            return card;
        }

        private static PlayerSnapshot ExtraDrawSnapshot(long revision)
        {
            var empty = new ZoneSnapshot(0, Array.Empty<CardSnapshot>());
            PlayerStateSnapshot Player(int seat) => new PlayerStateSnapshot(
                new PlayerId(seat), 3, 2, 0, 1, empty, empty, empty, empty,
                empty, empty, empty, empty);
            return new PlayerSnapshot("binding-hydration", revision, 1,
                new PlayerId(0), UAPhase.Draw, AttackStep.None,
                MatchOutcome.InProgress, null,
                new[] { Player(0), Player(1) },
                new PendingDecisionSnapshot(DecisionKind.ExtraDraw,
                    new PlayerId(0)), null, null, null,
                Array.Empty<TimedEffectSnapshot>(),
                Array.Empty<RevealedIdentitySnapshot>(),
                Array.Empty<PlayerSnapshotEvent>());
        }

        private static UnityEngine.UI.Button YesButton(
            UAYesNoConfirmationDialog dialog)
        {
            return dialog.GetComponentsInChildren<UnityEngine.UI.Button>(true)
                .Single(button => button.name == "Yes Button");
        }

        private static void AssertExtraDrawCommand(
            IReadOnlyList<byte[]> commands)
        {
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(NetworkDtoMapper.TryDeserializeCommand(commands[0],
                out MatchCommandEnvelope envelope), Is.True);
            Assert.That(envelope.Command,
                Is.TypeOf<DecideExtraDrawCommand>());
            Assert.That(((DecideExtraDrawCommand)envelope.Command).Draw,
                Is.True);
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

        private sealed class AttackEndRecoveryRule : EvaRedCardRule
        {
            internal const string RuleCardId = "TEST/RECONNECT-ATTACK-END";
            internal const string NestedRuleId = "test.reconnect.nested";
            private readonly bool opensNestedSession;

            internal AttackEndRecoveryRule(bool opensNestedSession)
                : base(RuleCardId)
            {
                this.opensNestedSession = opensNestedSession;
            }

            internal List<string> ActivatedSourceIds { get; } =
                new List<string>();

            internal override bool CanTriggerAtAttackEnd(MatchState state,
                CardState source, PendingAttackState attack)
            {
                return true;
            }

            internal override RuleResult OnAttackEnd(MatchState state,
                CardState source)
            {
                ActivatedSourceIds.Add(source.TopInstanceId);
                return opensNestedSession
                    ? EvaRuleCards.OpenChoice(state, new EffectChoiceRequest(
                        NestedRuleId, source.TopInstanceId, source.Owner,
                        EffectChoiceStepDefinition.ChooseOption(
                            "nested", true, new[] { "yes" })))
                    : RuleResult.Accept();
            }

            internal override RuleResult ResolveCompletedEffect(MatchState state,
                EffectSessionResolutionState resolution, out bool handled)
            {
                handled = resolution.RuleId == NestedRuleId;
                if (handled)
                    state.CompletedEffectSession = null;
                return RuleResult.Accept();
            }
        }

        private sealed class ReconnectTransport : IUANetworkTransport
        {
            public bool AttachHost() => IsHost;
            public bool AttachClient() => IsClient;
            public void SetExternalReconnectHandler(Func<bool> handler) { }
            public ulong ServerClientId => 0;
            public bool IsHost { get; private set; }
            public bool IsClient { get; private set; }
            public int HostMigrationStarts { get; private set; }
            public int ClientRestartRequests { get; private set; }
            public bool ReconnectToServerSucceeds { get; set; } = true;
            public List<byte[]> ClientCommands { get; } = new List<byte[]>();
            public List<ReconnectDelivery> ReconnectToClients { get; } =
                new List<ReconnectDelivery>();
            public List<UAReconnectMessage> ReconnectToServer { get; } =
                new List<UAReconnectMessage>();
            public List<ulong> DisconnectedClients { get; } = new List<ulong>();
            public List<ulong> Rejections { get; } = new List<ulong>();
            public HashSet<UAReconnectMessageKind> FailedReconnectKinds
                { get; } = new HashSet<UAReconnectMessageKind>();
            public UAReconnectMessageKind? DisconnectDuringSend
                { get; set; }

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

            public void ReceiveRejection(byte[] payload) =>
                RejectionReceived?.Invoke(ServerClientId, payload);

            public bool SendReconnectToServer(UAReconnectMessage message)
            {
                ReconnectToServer.Add(message);
                return ReconnectToServerSucceeds;
            }

            public bool SendReconnect(ulong clientId,
                UAReconnectMessage message)
            {
                ReconnectToClients.Add(new ReconnectDelivery(clientId,
                    message));
                if (DisconnectDuringSend == message.Kind)
                {
                    DisconnectDuringSend = null;
                    ClientDisconnected?.Invoke(clientId);
                }
                return !FailedReconnectKinds.Contains(message.Kind);
            }

            public bool RestartClient()
            {
                ClientRestartRequests++;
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
            public void ReceiveSnapshot(byte[] payload) =>
                SnapshotReceived?.Invoke(ServerClientId, payload);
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
