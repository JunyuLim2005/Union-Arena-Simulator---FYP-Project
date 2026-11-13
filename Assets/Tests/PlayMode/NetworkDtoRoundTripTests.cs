using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using FYP.UA.MatchCore;
using FYP.UA.Networking;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace FYP.UA.Networking.Tests
{
    public sealed class NetworkDtoRoundTripTests
    {
        private GameObject databaseObject;
        private GameObject presenterObject;

        [Test]
        public void ReturnToDeckPresentationPayloadRoundTripsExactly()
        {
            MatchEventType type = (MatchEventType)Enum.Parse(typeof(MatchEventType),
                "CardsReturnedToDeck");
            const string payload = "owner=1;items=EffectSelection:2:Top:0,Hand:1:Bottom:0";
            var original = new MatchEvent(7, 2, type, payload);
            byte[] encoded = NetworkDtoMapper.SerializeSnapshot(RichSnapshot(),
                new PlayerId(0), new[] { original });
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(encoded,
                out _, out IReadOnlyList<MatchEvent> events), Is.True);
            Assert.That(events.Single().EventType, Is.EqualTo(type));
            Assert.That(events.Single().Payload, Is.EqualTo(payload));
            Assert.That(events.Single().EventIndex, Is.EqualTo(2));
            Assert.That(events.Single().Revision, Is.EqualTo(7));
        }

        [TearDown]
        public void TearDown()
        {
            if (databaseObject != null)
                UnityEngine.Object.DestroyImmediate(databaseObject);
            if (presenterObject != null)
                UnityEngine.Object.DestroyImmediate(presenterObject);
        }

        [TestCaseSource(nameof(SupportedCommands))]
        public void EverySupportedCommandRoundTrips(MatchCommand command)
        {
            var original = new MatchCommandEnvelope(
                "match-☄", "action-☄", 42, command);

            byte[] payload = NetworkDtoMapper.SerializeCommand(original);
            bool decoded = NetworkDtoMapper.TryDeserializeCommand(
                payload, out MatchCommandEnvelope roundTripped);

            Assert.That(decoded, Is.True);
            Assert.That(roundTripped.MatchId, Is.EqualTo(original.MatchId));
            Assert.That(roundTripped.ActionId, Is.EqualTo(original.ActionId));
            Assert.That(roundTripped.ExpectedRevision,
                Is.EqualTo(original.ExpectedRevision));
            Assert.That(roundTripped.Command.GetType(),
                Is.EqualTo(command.GetType()));
            Assert.That(CommandFields(roundTripped.Command),
                Is.EqualTo(CommandFields(command)),
                "Every command-specific field must survive the wire round-trip.");
            CollectionAssert.AreEqual(payload,
                NetworkDtoMapper.SerializeCommand(roundTripped));
        }

        [Test]
        public void BeginBlockSelectionUsesAppendOnlyWireValueAndRoundTrips()
        {
            Assert.That((int)MatchCommandWireType.CancelOptionalChoice,
                Is.EqualTo(21));
            Assert.That((int)MatchCommandWireType.BeginBlockSelection,
                Is.EqualTo(22));
            AssertCommandRoundTrip(new BeginBlockSelectionCommand());
        }

        [Test]
        public void SelectPhaseUsesAppendOnlyWireValueAndPreservesTarget()
        {
            Assert.That((int)MatchCommandWireType.BeginBlockSelection,
                Is.EqualTo(22));
            Assert.That((int)MatchCommandWireType.SelectPhase,
                Is.EqualTo(23));

            var original = new MatchCommandEnvelope(
                "match", "select-main", 7,
                new SelectPhaseCommand(UAPhase.Main));

            Assert.That(NetworkDtoMapper.TryDeserializeCommand(
                NetworkDtoMapper.SerializeCommand(original),
                out MatchCommandEnvelope decoded), Is.True);
            Assert.That(((SelectPhaseCommand)decoded.Command).TargetPhase,
                Is.EqualTo(UAPhase.Main));
        }

        [TestCase(null)]
        [TestCase((int)UAPhase.Start)]
        [TestCase((int)UAPhase.Draw)]
        [TestCase(999)]
        public void SelectPhaseRejectsMissingOrInvalidWireTarget(int? target)
        {
            var dto = new JObject
            {
                ["version"] = 1,
                ["matchId"] = "match",
                ["actionId"] = "invalid-phase",
                ["expectedRevision"] = 7,
                ["commandType"] = (int)MatchCommandWireType.SelectPhase,
                ["payload"] = target.HasValue
                    ? new JObject { ["targetPhase"] = target.Value }
                    : new JObject()
            };

            Assert.That(NetworkDtoMapper.TryDeserializeCommand(
                Encoding.UTF8.GetBytes(dto.ToString()), out _), Is.False);
        }

        [Test]
        public void ExactEvaRareCardIdSurvivesStrictUtf8RoundTrip()
        {
            const string cardId = "UA44BT/EVA-1-080SR★";
            var original = new MatchCommandEnvelope("match", "action", 4,
                new PlayEventCommand(cardId, 2));

            Assert.That(NetworkDtoMapper.TryDeserializeCommand(
                NetworkDtoMapper.SerializeCommand(original),
                out MatchCommandEnvelope decoded), Is.True);
            Assert.That(((PlayEventCommand)decoded.Command).HandInstanceId,
                Is.EqualTo(cardId));
        }

        [Test]
        public void InvalidUtf8CommandRejectsSafely()
        {
            byte[] invalidUtf8 =
            {
                (byte)'{', (byte)'"', (byte)'x', (byte)'"', (byte)':',
                (byte)'"', 0xC3, 0x28, (byte)'"', (byte)'}'
            };

            Assert.That(NetworkDtoMapper.TryDeserializeCommand(
                invalidUtf8, out _), Is.False);
        }

        [Test]
        public void CommandWireShapeHasNoClientControlledPlayerIdentity()
        {
            Type commandDto = typeof(NetworkDtoMapper).Assembly.GetType(
                "FYP.UA.Networking.MatchCommandWireDto", true);
            MemberInfo[] members = commandDto.GetMembers(
                BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic);

            Assert.That(members.Any(member =>
                member.Name.IndexOf("player", StringComparison.OrdinalIgnoreCase)
                    >= 0), Is.False);
            Assert.That(members.Any(member => MemberType(member) ==
                typeof(PlayerId)), Is.False);
        }

        [Test]
        public void EffectSessionIdentifiersAndTokensRoundTrip()
        {
            var original = new MatchCommandEnvelope("match", "action", 7,
                new ChooseCardsCommand("session-☄",
                    new[] { "token-1", "token-☄" }));

            Assert.That(NetworkDtoMapper.TryDeserializeCommand(
                NetworkDtoMapper.SerializeCommand(original),
                out MatchCommandEnvelope decoded), Is.True);

            var command = (ChooseCardsCommand)decoded.Command;
            Assert.That(command.EffectSessionId, Is.EqualTo("session-☄"));
            Assert.That(command.CandidateTokens,
                Is.EqualTo(new[] { "token-1", "token-☄" }));
        }

        [Test]
        public void TwoRevealedLifeCardsRoundTripMandatoryChoice()
        {
            MatchState state = CreateTwoLifeAttack();
            var transport = new ColorTriggerTransport();
            using var coordinator = new UANetworkCoordinator(transport, state);
            Assert.That(coordinator.StartHost(7777), Is.True);
            transport.Connect(1);
            BeginProductionLifeChoice(transport, state);

            PlayerSnapshot restored = ReadColorSnapshot(
                transport.Snapshots[1], state, new PlayerId(1));

            Assert.That(restored.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            Assert.That(restored.PendingEffectSession.Candidates,
                Has.Count.EqualTo(2));
            Assert.That(restored.PendingEffectSession.IsOptional, Is.False);
            Assert.That(restored.PendingEffectSession.MinimumSelections,
                Is.EqualTo(1));
            Assert.That(restored.PendingEffectSession.MaximumSelections,
                Is.EqualTo(1));
            Assert.That(restored.Players[1].RevealedLife.Cards.Select(card =>
                card.InstanceId), Is.EquivalentTo(new[]
                {
                    "wire-color-life", "wire-hidden-defender-life"
                }));
            Assert.That(restored.PendingTriggerCheck.RevealedInstanceIds,
                Is.EqualTo(state.PendingTriggerCheck.RevealedInstanceIds));
            Assert.That(restored.PendingTriggerCheck.CurrentTriggerInstanceId,
                Is.Null);
        }

        [Test]
        public void SelectedLifeTriggerRoundTripsActivationAndRemainingCard()
        {
            MatchState state = CreateTwoLifeAttack();
            var transport = new ColorTriggerTransport();
            using var coordinator = new UANetworkCoordinator(transport, state);
            Assert.That(coordinator.StartHost(7777), Is.True);
            transport.Connect(1);
            BeginProductionLifeChoice(transport, state);
            PlayerSnapshot choice = ReadColorSnapshot(
                transport.Snapshots[1], state, new PlayerId(1));
            SendColorCommand(transport, state, 1, new ChooseCardsCommand(
                choice.PendingEffectSession.Id, new[]
                {
                    choice.PendingEffectSession.Candidates.Single(candidate =>
                        candidate.DefinitionId == "UAPR/EVA-1-070U").Token
                }));

            PlayerSnapshot restored = ReadColorSnapshot(
                transport.Snapshots[1], state, new PlayerId(1));

            Assert.That(restored.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeTriggerActivationRuleId));
            Assert.That(restored.PendingEffectSession.SourceInstanceId,
                Is.EqualTo("wire-color-life"));
            Assert.That(restored.PendingEffectSession.IsOptional, Is.True);
            Assert.That(restored.PendingEffectSession.Candidates,
                Has.Count.EqualTo(1));
            Assert.That(restored.PendingEffectSession.Candidates.Select(candidate =>
                candidate.Token), Is.EqualTo(state.PendingEffectSession.CandidateTokens));
            Assert.That(restored.PendingTriggerCheck.CurrentTriggerInstanceId,
                Is.EqualTo("wire-color-life"));
            Assert.That(restored.PendingTriggerCheck.RevealedInstanceIds,
                Is.EqualTo(state.PendingTriggerCheck.RevealedInstanceIds));
            Assert.That(restored.PendingTriggerCheck.OrderedTriggerInstanceIds,
                Is.EqualTo(new[] { "wire-color-life" }));
            Assert.That(restored.PendingTriggerCheck.NextTriggerIndex,
                Is.EqualTo(state.PendingTriggerCheck.NextTriggerIndex));
            Assert.That(restored.Players[1].RevealedLife.Cards.Select(card =>
                card.InstanceId), Is.EquivalentTo(new[]
                {
                    "wire-color-life", "wire-hidden-defender-life"
                }));
            Assert.That(state.Player(1).Outside, Is.Empty);
        }

        // Official Color effects and source disposition:
        // docs/research/2026-09-08-union-arena-trigger-rules.md.
        [TestCase("UA44BT/EVA-1-017R")]
        [TestCase("UA44BT/EVA-1-039SR")]
        [TestCase("UA44BT/EVA-1-075R")]
        public void RealColorAttackSessionsSurviveDtoAndReconnectWithoutHiddenIdentities(
            string triggerId)
        {
            MatchState state = CreateProductionColorAttack(triggerId);
            var transport = new ColorTriggerTransport();
            using var coordinator = new UANetworkCoordinator(transport, state);
            Assert.That(coordinator.StartHost(7777), Is.True);
            transport.Connect(1);
            string grant = transport.ReconnectMessages.Single().Message.Token;

            SendColorCommand(transport, state, 0,
                new DeclareAttackCommand("wire-color-attacker"));
            PlayerSnapshot selection = ReadColorSnapshot(
                transport.Snapshots[0], state, new PlayerId(0));
            Assert.That(selection.PendingEffectSession.Candidates.All(candidate =>
                string.IsNullOrEmpty(candidate.DefinitionId)), Is.True);
            Assert.That(ReadColorSnapshot(transport.Snapshots[1], state,
                new PlayerId(1)).PendingEffectSession, Is.Null);
            SendColorCommand(transport, state, 0, new SelectLifeCardsCommand(
                selection.PendingEffectSession.Id,
                new[] { selection.PendingEffectSession.Candidates[0].Token }));
            if (state.AttackStep == AttackStep.AwaitingBlockDecision)
                SendColorCommand(transport, state, 1, new PassBlockCommand());

            PlayerSnapshot choice = ReadColorSnapshot(transport.Snapshots[1],
                state, new PlayerId(1));
            Assert.That(choice.Players[1].RevealedLife.Cards.Single().DefinitionId,
                Is.EqualTo(triggerId));
            Assert.That(choice.PendingAttack.BlockerInstanceId, Is.Null);
            ChooseAndActivateProductionTrigger(transport, state, choice);

            PlayerSnapshot before = ReadColorSnapshot(transport.Snapshots[1],
                state, new PlayerId(1));
            Assert.That(ReadColorSnapshot(transport.Snapshots[0], state,
                new PlayerId(0)).PendingEffectSession, Is.Null);
            Assert.That(before.PendingTriggerCheck.CurrentTriggerInstanceId,
                Is.EqualTo("wire-color-life"));
            Assert.That(before.Players[1].RevealedLife.Cards.Single().InstanceId,
                Is.EqualTo("wire-color-life"));
            long revision = state.Revision;

            transport.Disconnect(1);
            Assert.That(coordinator.IsMatchPaused, Is.True);
            transport.Connect(5);
            transport.ReceiveReconnect(5, UAReconnectMessage.Request(grant,
                state.Revision));

            Assert.That(coordinator.TryGetSeat(5, out PlayerId rebound), Is.True);
            Assert.That(rebound, Is.EqualTo(new PlayerId(1)));
            Assert.That(coordinator.TryGetSeat(1, out _), Is.False);
            Assert.That(coordinator.IsMatchPaused, Is.False);
            Assert.That(state.Revision, Is.EqualTo(revision));
            UAReconnectMessage recovery = transport.ReconnectMessages.Single(item =>
                item.ClientId == 5 && item.Message.Kind ==
                UAReconnectMessageKind.Recovery).Message;
            PlayerSnapshot recovered = ReadColorSnapshot(recovery.SnapshotPayload,
                state, new PlayerId(1));
            CollectionAssert.AreEqual(NetworkDtoMapper.SerializeSnapshot(before,
                new PlayerId(1), Array.Empty<MatchEvent>()), recovery.SnapshotPayload,
                "Reconnect must preserve the entire viewer snapshot without replaying events.");
            Assert.That(recovered.PendingEffectSession.Candidates.Select(candidate =>
                candidate.Token), Is.EqualTo(before.PendingEffectSession.Candidates
                    .Select(candidate => candidate.Token)));
            Assert.That(recovered.PendingTriggerCheck.OrderedTriggerInstanceIds,
                Is.EqualTo(before.PendingTriggerCheck.OrderedTriggerInstanceIds));
            Assert.That(recovered.PendingTriggerCheck.NextTriggerIndex,
                Is.EqualTo(before.PendingTriggerCheck.NextTriggerIndex));

            EffectSessionSnapshot triggerChoice = recovered.PendingEffectSession;
            if (triggerId == "UA44BT/EVA-1-039SR")
            {
                Assert.That(triggerChoice.RuleId, Is.EqualTo("system.trigger.color.purple"));
                Assert.That(triggerChoice.Candidates.Select(candidate => candidate.DefinitionId),
                    Is.EqualTo(new[] { "UA44BT/EVA-1-037C" }));
                Assert.That(state.Player(1).RevealedLife.Single().TopInstanceId,
                    Is.EqualTo("wire-color-life"));
                SendColorCommand(transport, state, 5, new ChooseCardsCommand(
                    triggerChoice.Id, new[] { triggerChoice.Candidates.Single().Token }));
                Assert.That(state.Player(1).FrontLine.Single().TopInstanceId,
                    Is.EqualTo("wire-purple-outside"));
                Assert.That(state.Player(1).FrontLine.Single().Orientation,
                    Is.EqualTo(CardOrientation.Active));
                Assert.That(state.Player(1).Removed.Single().TopInstanceId,
                    Is.EqualTo("wire-purple-removed"));
            }
            else
            {
                string targetId = state.Player(0).FrontLine.Single(card =>
                    card.TopInstanceId == "wire-color-target").DefinitionId;
                SendColorCommand(transport, state, 5, new ResolveTriggerTargetCommand(
                    triggerChoice.Id, triggerChoice.Candidates.Single(candidate =>
                        candidate.DefinitionId == targetId).Token));
                if (triggerId == "UA44BT/EVA-1-017R")
                {
                    CardSnapshot target = ReadColorSnapshot(transport.Snapshots[5],
                        state, new PlayerId(1)).Players[0].FrontLine.Cards.Single(card =>
                        card.InstanceId == "wire-color-target");
                    Assert.That(target.Orientation, Is.EqualTo(CardOrientation.Rested));
                    Assert.That(target.Modifiers.Single().Expiry,
                        Is.EqualTo(EffectExpiry.NextActivation));
                }
                else
                {
                    Assert.That(state.Player(0).Outside.Single().TopInstanceId,
                        Is.EqualTo("wire-color-target"));
                }
            }

            foreach (ulong connection in new[] { 0UL, 5UL })
            {
                PlayerSnapshot completed = ReadColorSnapshot(
                    transport.Snapshots[connection], state,
                    new PlayerId(connection == 0 ? 0 : 1));
                Assert.That(completed.AttackStep, Is.EqualTo(AttackStep.None));
                Assert.That(completed.PendingAttack, Is.Null);
                Assert.That(completed.PendingTriggerCheck, Is.Null);
                Assert.That(completed.PendingEffectSession, Is.Null);
                Assert.That(completed.Players[1].RevealedLife.Cards, Is.Empty);
                Assert.That(completed.Players[1].Outside.Cards.Single(card =>
                    card.InstanceId == "wire-color-life").DefinitionId,
                    Is.EqualTo(triggerId));
            }
        }

        [TestCase("UA44BT/EVA-1-093C", TriggerKind.Get)]
        [TestCase("UAPR/EVA-1-070U", TriggerKind.Draw)]
        [TestCase("UA44BT/EVA-1-100U", TriggerKind.Final)]
        public void ImmediateProductionTriggersReachBothViewerSnapshots(
            string triggerId, TriggerKind triggerKind)
        {
            MatchState state = CreateProductionColorAttack(triggerId);
            PlayerMatchState defender = state.Player(1);
            if (triggerKind == TriggerKind.Final)
            {
                defender.Life.RemoveAt(1);
            }
            if (triggerKind == TriggerKind.Draw ||
                triggerKind == TriggerKind.Final)
            {
                defender.Deck.Add(new CardState(
                    "wire-immediate-deck-card",
                    state.Player(0).Hand.Single().TopDefinition,
                    defender.Id,
                    CardZone.Deck));
            }
            int handBefore = defender.Hand.Count;
            var transport = new ColorTriggerTransport();
            using var coordinator = new UANetworkCoordinator(transport, state);
            Assert.That(coordinator.StartHost(7777), Is.True);
            transport.Connect(1);

            ResolveProductionTrigger(transport, state);

            foreach (ulong clientId in new[] { 0UL, 1UL })
            {
                PlayerSnapshot snapshot = ReadColorSnapshot(
                    transport.Snapshots[clientId], state,
                    new PlayerId((int)clientId));
                Assert.That(snapshot.PendingEffectSession, Is.Null);
                Assert.That(snapshot.PendingTriggerCheck, Is.Null);
                Assert.That(snapshot.AttackStep, Is.EqualTo(AttackStep.None));
            }

            Assert.That(defender.RevealedLife, Is.Empty);
            if (triggerKind == TriggerKind.Get)
            {
                Assert.That(defender.Hand.Select(card => card.DefinitionId),
                    Does.Contain(triggerId));
                Assert.That(defender.Hand, Has.Count.EqualTo(handBefore + 1));
            }
            else if (triggerKind == TriggerKind.Draw)
            {
                Assert.That(defender.Deck, Is.Empty);
                Assert.That(defender.Hand.Select(card => card.TopInstanceId),
                    Does.Contain("wire-immediate-deck-card"));
                Assert.That(defender.Hand, Has.Count.EqualTo(handBefore + 1));
                Assert.That(defender.Outside.Select(card => card.DefinitionId),
                    Does.Contain(triggerId));
            }
            else
            {
                Assert.That(defender.Life.Select(card => card.TopInstanceId),
                    Does.Contain("wire-immediate-deck-card"));
                Assert.That(defender.Outside.Select(card => card.DefinitionId),
                    Does.Contain(triggerId));
            }
        }

        [TestCase("UA44BT/EVA-1-074U", EffectSessionKind.ActiveTriggerTarget)]
        [TestCase("UA44BT/EVA-1-094C", EffectSessionKind.SpecialTriggerTarget)]
        [TestCase("UA44ST/EVA-1-105SR", EffectSessionKind.RaidTriggerChoice)]
        public void ChoiceProductionTriggersCompleteThroughNetworkCommands(
            string triggerId, EffectSessionKind expectedKind)
        {
            MatchState state = CreateProductionColorAttack(triggerId);
            PlayerMatchState defender = state.Player(1);
            if (expectedKind == EffectSessionKind.ActiveTriggerTarget)
            {
                CardDefinition friendlyDefinition = defender.Life[1].TopDefinition;
                Assert.That(friendlyDefinition.CardType,
                    Is.EqualTo(CardType.Character));
                defender.FrontLine.Add(new CardState(
                    "wire-active-friendly",
                    friendlyDefinition,
                    defender.Id,
                    CardZone.FrontLine)
                {
                    Slot = 0,
                    Orientation = CardOrientation.Rested
                });
            }

            var transport = new ColorTriggerTransport();
            using var coordinator = new UANetworkCoordinator(transport, state);
            Assert.That(coordinator.StartHost(7777), Is.True);
            transport.Connect(1);
            ResolveProductionTrigger(transport, state);

            PlayerSnapshot pending = ReadColorSnapshot(
                transport.Snapshots[1], state, new PlayerId(1));
            EffectSessionSnapshot choice = pending.PendingEffectSession;
            Assert.That(choice, Is.Not.Null);
            Assert.That(choice.RuleId, Is.EqualTo(expectedKind.ToString()));
            Assert.That(choice.Candidates, Is.Not.Empty);

            if (expectedKind == EffectSessionKind.RaidTriggerChoice)
            {
                Assert.That(choice.Candidates.All(candidate =>
                    candidate.Token.StartsWith("ct_", StringComparison.Ordinal)),
                    Is.True);
                Assert.That(choice.Candidates.All(candidate =>
                    RaidTriggerChoiceTokenCodec.TryDecode(
                        candidate.DisplayText, out _)), Is.True);
                EffectSessionCandidateSnapshot hand = choice.Candidates.Single(
                    candidate => RaidTriggerChoiceTokenCodec.TryDecode(
                        candidate.DisplayText, out var decoded) &&
                        decoded.Choice == RaidTriggerChoice.AddToHand);
                EffectSessionCandidateSnapshot[] bodies = choice.Candidates
                    .Where(candidate =>
                        RaidTriggerChoiceTokenCodec.TryDecode(
                            candidate.DisplayText, out var decoded) &&
                        decoded.TargetInstanceId != null)
                    .ToArray();
                Assert.That(bodies, Is.Not.Empty);
                Assert.That(bodies.All(candidate =>
                    !string.IsNullOrWhiteSpace(candidate.DefinitionId)), Is.True);

                PlayerSnapshot nonOwner = ReadColorSnapshot(
                    transport.Snapshots[0], state, new PlayerId(0));
                Assert.That(nonOwner.PendingEffectSession, Is.Null,
                    "RAID codec metadata is visible only to the session owner.");

                presenterObject = new GameObject("wire-raid-presenter");
                UAInputCommandAdapter adapter =
                    presenterObject.AddComponent<UAInputCommandAdapter>();
                UAEffectSessionPresenter presenter =
                    presenterObject.AddComponent<UAEffectSessionPresenter>();
                var cardView = new PassiveRaidCardView();
                var optionView = new RecordingRaidOptionView();
                var commands = new List<MatchCommand>();
                adapter.Configure(commands.Add, 1);
                SetField(presenter, "inputAdapter", adapter);
                SetField(presenter, "cardSelectionView", cardView);
                SetField(presenter, "optionSelectionView", optionView);

                presenter.ApplySnapshot(choice, new PlayerId(1), pending);
                Assert.That(optionView.Request.Options.Select(option =>
                    option.Token), Does.Contain("hand"));
                optionView.Choose("hand");
                ResolveRaidTriggerCommand command = commands.Single()
                    as ResolveRaidTriggerCommand;
                Assert.That(command, Is.Not.Null);
                Assert.That(command.CandidateToken, Is.EqualTo(hand.Token));
                SendColorCommand(transport, state, 1,
                    command);
                Assert.That(defender.Hand.Select(card => card.DefinitionId),
                    Does.Contain(triggerId));
            }
            else
            {
                string targetId = expectedKind ==
                    EffectSessionKind.ActiveTriggerTarget
                    ? "wire-active-friendly"
                    : "wire-color-target";
                CardState target = state.Players
                    .SelectMany(player => player.FrontLine)
                    .Single(card => card.TopInstanceId == targetId);
                string token = choice.Candidates.Single(candidate =>
                    candidate.DefinitionId == target.DefinitionId).Token;
                SendColorCommand(transport, state, 1,
                    new ResolveTriggerTargetCommand(choice.Id, token));
                if (expectedKind == EffectSessionKind.ActiveTriggerTarget)
                {
                    target = state.Player(1).FrontLine.Single(card =>
                        card.TopInstanceId == targetId);
                    Assert.That(target.Orientation,
                        Is.EqualTo(CardOrientation.Active));
                    Assert.That(target.Modifiers.Single().BPDelta,
                        Is.EqualTo(3000));
                }
                else
                {
                    Assert.That(state.Player(0).Outside.Select(card =>
                            card.TopInstanceId),
                        Does.Contain("wire-color-target"));
                }
            }

            PlayerSnapshot completed = ReadColorSnapshot(
                transport.Snapshots[1], state, new PlayerId(1));
            Assert.That(completed.PendingEffectSession, Is.Null);
            Assert.That(completed.PendingTriggerCheck, Is.Null);
            Assert.That(completed.Players[1].RevealedLife.Cards, Is.Empty);
            Assert.That(completed.AttackStep, Is.EqualTo(AttackStep.None));
        }

        [Test]
        public void UnknownDiscriminatorRejectsSafely()
        {
            byte[] valid = NetworkDtoMapper.SerializeCommand(
                new MatchCommandEnvelope("match", "action", 0,
                    new AdvancePhaseCommand()));
            string json = Encoding.UTF8.GetString(valid).Replace(
                "\"commandType\":1", "\"commandType\":999");

            Assert.That(NetworkDtoMapper.TryDeserializeCommand(
                Encoding.UTF8.GetBytes(json), out _), Is.False);
        }

        [Test]
        public void MalformedMissingInvalidTrailingAndOversizedCommandsReject()
        {
            byte[] valid = NetworkDtoMapper.SerializeCommand(
                new MatchCommandEnvelope("match", "action", 0,
                    new PlayCharacterCommand("instance", CardZone.FrontLine)));
            string json = Encoding.UTF8.GetString(valid);
            byte[][] invalid =
            {
                Encoding.UTF8.GetBytes("{"),
                Encoding.UTF8.GetBytes(json.Replace(
                    "\"matchId\":\"match\",", string.Empty)),
                Encoding.UTF8.GetBytes(json.Replace(
                    "\"targetZone\":4", "\"targetZone\":999")),
                Encoding.UTF8.GetBytes(json + "{}"),
                new byte[NetworkDtoMapper.MaximumPayloadBytes + 1]
            };

            foreach (byte[] payload in invalid)
            {
                Assert.That(NetworkDtoMapper.TryDeserializeCommand(
                    payload, out _), Is.False,
                    Encoding.UTF8.GetString(payload.Take(160).ToArray()));
            }
        }

        [Test]
        public void Eva093FieldPlaySnapshotRoundTripsAndResumes()
        {
            static CardDefinition Definition(string id, CardType type,
                string name) => new CardDefinition(id, type, 0, 1,
                    EnergyRequirement.None, EnergyRequirement.None, "-", "-",
                    TriggerKind.None, string.Empty, Array.Empty<Keyword>(),
                    name);

            var state = new MatchState("wire-093", 93,
                new PlayerMatchState(new PlayerId(0)),
                new PlayerMatchState(new PlayerId(1))) { Phase = UAPhase.Main };
            state.Player(0).MaximumActionPoints = 3;
            state.Player(0).AvailableActionPoints = 3;
            state.Player(0).Hand.Add(new CardState("wire-093",
                Definition("UA44BT/EVA-1-093C", CardType.Field, "作戦室"),
                new PlayerId(0), CardZone.Hand));
            state.Player(0).Deck.Add(new CardState("eligible",
                Definition("TEST/ELIGIBLE", CardType.Character, "零号機"),
                new PlayerId(0), CardZone.Deck));
            for (int index = 0; index < 4; index++)
                state.Player(0).Deck.Add(new CardState("other-" + index,
                    Definition("TEST/OTHER-" + index, CardType.Event, "Other"),
                    new PlayerId(0), CardZone.Deck));

            var processor = new MatchCommandProcessor();
            CommandResult Send(string id, MatchCommand command) => processor.Process(
                state, new PlayerId(0), new MatchCommandEnvelope(state.MatchId,
                    id, state.Revision, command));
            Assert.That(Send("play", new PlayFieldCommand("wire-093",
                CardZone.EnergyLine)).Accepted, Is.True);
            PlayerSnapshot owner = PlayerSnapshotBuilder.Build(state,
                new PlayerId(0));
            Assert.That(owner.Players[0].Hand.Cards, Is.Empty);
            Assert.That(owner.Players[0].EnergyLine.Cards.Single().InstanceId,
                Is.EqualTo("wire-093"));
            Assert.That(owner.PendingEffectSession.Candidates,
                Has.Count.EqualTo(5));
            Assert.That(owner.PendingEffectSession.Candidates.Select(candidate =>
                candidate.DefinitionId), Is.EqualTo(new[]
                {
                    "TEST/ELIGIBLE", "TEST/OTHER-0", "TEST/OTHER-1",
                    "TEST/OTHER-2", "TEST/OTHER-3"
                }));
            EffectSessionCandidateSnapshot eligible =
                owner.PendingEffectSession.Candidates.Single(candidate =>
                    candidate.DefinitionId == "TEST/ELIGIBLE");
            Assert.That(eligible.Token, Is.Not.Empty);
            Assert.That(owner.PendingEffectSession.Candidates.Where(candidate =>
                candidate.DefinitionId != "TEST/ELIGIBLE").All(candidate =>
                    candidate.Token == string.Empty), Is.True);
            Assert.That(PlayerSnapshotBuilder.Build(state,
                new PlayerId(1)).PendingEffectSession, Is.Null);
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                NetworkDtoMapper.SerializeSnapshot(owner, new PlayerId(0),
                    Array.Empty<MatchEvent>()), out PlayerSnapshot delivered,
                out _), Is.True);
            Assert.That(delivered.PendingEffectSession.Candidates,
                Has.Count.EqualTo(5));
            Assert.That(delivered.PendingEffectSession.Candidates.Select(
                candidate => (candidate.Token, candidate.DefinitionId,
                    candidate.DisplayText)), Is.EqualTo(
                owner.PendingEffectSession.Candidates.Select(candidate =>
                    (candidate.Token, candidate.DefinitionId,
                        candidate.DisplayText))));

            EffectSessionState add = state.PendingEffectSession;
            Assert.That(Send("choose", new ChooseCardsCommand(add.Id,
                new[] { eligible.Token })).Accepted, Is.True);
            EffectSessionState order = state.PendingEffectSession;
            Assert.That(Send("order", new OrderCardsCommand(order.Id,
                order.CandidateTokens)).Accepted, Is.True);
            Assert.That(Send("phase", new AdvancePhaseCommand()).Accepted,
                Is.True);
        }

        [Test]
        public void SelectionFieldLineLabelsRoundTrip()
        {
            var state = new EffectSessionState("line-label-session",
                new PlayerId(0), 1, new[] { "front-card", "energy-card" });
            var view = new EffectSessionView(state,
                state.CandidateTokens.Select((token, index) =>
                    new EffectSessionCandidateView(token, "DEF/SAME",
                        index == 0 ? "Front line" : "Energy line")));
            var effectSession = new EffectSessionSnapshot(view, "front-0",
                view.Candidates.Select(candidate =>
                    new EffectSessionCandidateSnapshot(candidate.Token,
                        candidate.DefinitionId, candidate.DisplayText)));
            PlayerSnapshot source = RichSnapshot(effectSession: effectSession);

            byte[] payload = NetworkDtoMapper.SerializeSnapshot(source,
                new PlayerId(0), Array.Empty<MatchEvent>());

            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(payload,
                out PlayerSnapshot restored,
                out IReadOnlyList<MatchEvent> _), Is.True);
            Assert.That(restored.PendingEffectSession.Candidates.Select(
                    candidate => candidate.DisplayText),
                Is.EqualTo(new[] { "Front line", "Energy line" }));
        }

        [Test]
        public void SnapshotRejectsDuplicateSelectableAndEmptyOptionTokens()
        {
            byte[] valid = NetworkDtoMapper.SerializeSnapshot(RichSnapshot(),
                new PlayerId(0), Array.Empty<MatchEvent>());
            JObject duplicate = JObject.Parse(Encoding.UTF8.GetString(valid));
            JArray duplicateCandidates = (JArray)duplicate["snapshot"]
                ["pendingEffectSession"]["candidates"];
            duplicateCandidates[1]["token"] =
                duplicateCandidates[0]["token"].Value<string>();
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                Encoding.UTF8.GetBytes(duplicate.ToString(
                    Newtonsoft.Json.Formatting.None)), out _, out _),
                Is.False);

            JObject emptyOption = JObject.Parse(Encoding.UTF8.GetString(valid));
            JToken effect = emptyOption["snapshot"]["pendingEffectSession"];
            effect["choiceKind"] = (int)EffectChoiceKind.Option;
            effect["candidates"][1]["token"] = "";
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                Encoding.UTF8.GetBytes(emptyOption.ToString(
                    Newtonsoft.Json.Formatting.None)), out _, out _),
                Is.False);
        }

        [Test]
        public void SnapshotRoundTripPreservesSafePublicAndOpaqueData()
        {
            PlayerSnapshot original = RichSnapshot();
            var events = new[]
            {
                new MatchEvent(12, 0, MatchEventType.CommandApplied,
                    "ChooseCards"),
                new MatchEvent(12, 1, MatchEventType.EffectChoiceResolved,
                    string.Empty)
            };

            byte[] payload = NetworkDtoMapper.SerializeSnapshot(
                original, new PlayerId(0), events);
            bool decoded = NetworkDtoMapper.TryDeserializeSnapshot(
                payload, out PlayerSnapshot snapshot,
                out IReadOnlyList<MatchEvent> decodedEvents);

            Assert.That(decoded, Is.True);
            Assert.That(snapshot.MatchId, Is.EqualTo("match-☄"));
            Assert.That(snapshot.Revision, Is.EqualTo(12));
            Assert.That(snapshot.Phase, Is.EqualTo(UAPhase.Draw));
            Assert.That(snapshot.Players[0].GeneratedEnergyTotal,
                Is.EqualTo(7));
            Assert.That(snapshot.Players[0].Hand.Cards.Single().DefinitionId,
                Is.EqualTo("UA44BT/EVA-☄"));
            Assert.That(snapshot.PlayableHandInstanceIds,
                Is.EqualTo(new[] { "instance-☄" }));
            Assert.That(snapshot.ActivatableMainInstanceIds,
                Is.EqualTo(new[] { "front-0" }));
            CardSnapshot front = snapshot.Players[0].FrontLine.Cards.Single();
            Assert.That(front.PrintedBP, Is.EqualTo(2500));
            Assert.That(front.CurrentBP, Is.EqualTo(3000));
            CardSnapshot opaque = snapshot.Players[1].Hand.Cards.Single();
            Assert.That(opaque.InstanceId, Is.Null);
            Assert.That(opaque.DefinitionId, Is.Null);
            Assert.That(opaque.BackToken, Is.EqualTo("opaque-hand-1"));
            Assert.That(snapshot.PendingDecision.Kind,
                Is.EqualTo(DecisionKind.ExtraDraw));
            Assert.That(snapshot.PendingAttack.ReservedLifeBackTokens,
                Is.EqualTo(new[] { "opaque-life-1" }));
            Assert.That(snapshot.PendingAttack.DirectHitTargetCount,
                Is.EqualTo(2));
            Assert.That(snapshot.PendingAttack.EffectiveImpactTargetCount,
                Is.EqualTo(3));
            Assert.That(snapshot.PendingEffectSession.Id,
                Is.EqualTo("session-☄"));
            Assert.That(snapshot.PendingEffectSession.Candidates,
                Has.Count.EqualTo(2));
            Assert.That(snapshot.PendingEffectSession.Candidates.All(item =>
                item.Token.StartsWith("ct_", StringComparison.Ordinal)),
                Is.True);
            Assert.That(snapshot.Events.Select(item =>
                (item.Revision, item.EventIndex)),
                Is.EqualTo(new[] { (11L, 0) }));
            Assert.That(snapshot.Events.Single().IdentityToken,
                Is.EqualTo("forgotten-☄"));
            Assert.That(decodedEvents.Select(item =>
                (item.Revision, item.EventIndex)),
                Is.EqualTo(new[] { (12L, 0), (12L, 1) }));
            CollectionAssert.AreEqual(payload,
                NetworkDtoMapper.SerializeSnapshot(snapshot,
                    new PlayerId(0), decodedEvents));
        }

        [Test]
        public void SnapshotRoundTripPreservesOwnersActivatableOutsideId()
        {
            ZoneSnapshot empty = new ZoneSnapshot(0,
                Array.Empty<CardSnapshot>());
            var outside = new ZoneSnapshot(1, new[]
            {
                VisibleCard("outside-main", "UA44BT/EVA-1-075R",
                    new PlayerId(0), CardZone.Outside, 0)
            });
            var players = new[]
            {
                new PlayerStateSnapshot(new PlayerId(0), 3, 1, 4, 1,
                    empty, empty, empty, empty, empty, empty, outside, empty),
                new PlayerStateSnapshot(new PlayerId(1), 3, 3, 0, 1,
                    empty, empty, empty, empty, empty, empty, empty, empty)
            };
            var source = new PlayerSnapshot("outside-main-wire", 1, 1,
                new PlayerId(0), UAPhase.Main, AttackStep.None,
                MatchOutcome.InProgress, null, players, null, null, null,
                null, Array.Empty<TimedEffectSnapshot>(),
                Array.Empty<RevealedIdentitySnapshot>(),
                Array.Empty<PlayerSnapshotEvent>(), null, null,
                new[] { "outside-main" });

            byte[] payload = NetworkDtoMapper.SerializeSnapshot(source,
                new PlayerId(0), Array.Empty<MatchEvent>());
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(payload,
                out PlayerSnapshot restored, out _), Is.True);
            Assert.That(restored.ActivatableMainInstanceIds,
                Is.EqualTo(new[] { "outside-main" }));
        }

        [Test]
        public void AttackEndQueueRoundTripsWithPublicSourcesAndCurrentOwner()
        {
            PlayerSnapshot source = RichSnapshot(new AttackEndQueueSnapshot(
                new PlayerId(1), new[] { "field-a", "field-b" },
                "field-a"));

            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                NetworkDtoMapper.SerializeSnapshot(source, new PlayerId(0),
                    Array.Empty<MatchEvent>()), out PlayerSnapshot restored,
                out _), Is.True);

            Assert.That(restored.PendingAttackEnd.Owner,
                Is.EqualTo(new PlayerId(1)));
            Assert.That(restored.PendingAttackEnd.CandidateInstanceIds,
                Is.EqualTo(new[] { "field-a", "field-b" }));
            Assert.That(restored.PendingAttackEnd.CurrentSourceInstanceId,
                Is.EqualTo("field-a"));
        }

        [Test]
        public void SnapshotRejectsBlankOrDuplicateAttackEndQueueCandidates()
        {
            PlayerSnapshot source = RichSnapshot(new AttackEndQueueSnapshot(
                new PlayerId(1), new[] { "field-a", "field-b" },
                "field-a"));
            string json = Encoding.UTF8.GetString(
                NetworkDtoMapper.SerializeSnapshot(source, new PlayerId(0),
                    Array.Empty<MatchEvent>()));
            string candidates = "\"candidateInstanceIds\":[\"field-a\",\"field-b\"]";
            string[] malformed =
            {
                json.Replace(candidates,
                    "\"candidateInstanceIds\":[\"field-a\",\"\"]"),
                json.Replace(candidates,
                    "\"candidateInstanceIds\":[\"field-a\",\"field-a\"]"),
                json.Replace(candidates,
                    "\"candidateInstanceIds\":[\"field-a\",\"opaque-hand-1\"]"),
                json.Replace(candidates,
                    "\"candidateInstanceIds\":[\"field-a\",\"opaque-life-1\"]"),
                json.Replace("\"ownerSeat\":1,\"candidateInstanceIds\"",
                    "\"ownerSeat\":0,\"candidateInstanceIds\""),
                json.Replace("\"currentSourceInstanceId\":\"field-a\"",
                    "\"currentSourceInstanceId\":\" \""),
                json.Replace("\"currentSourceInstanceId\":\"field-a\"",
                    "\"currentSourceInstanceId\":\"front-0\"")
            };

            foreach (string payload in malformed)
            {
                Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                    Encoding.UTF8.GetBytes(payload), out _, out _), Is.False);
            }
        }

        [Test]
        public void SnapshotRejectsMalformedMainActionAvailabilityIds()
        {
            PlayerSnapshot source = RichSnapshot();
            string json = Encoding.UTF8.GetString(
                NetworkDtoMapper.SerializeSnapshot(source, new PlayerId(0),
                    Array.Empty<MatchEvent>()));
            string playable = "\"playableHandInstanceIds\":[\"instance-☄\"]";
            string activatable = "\"activatableMainInstanceIds\":[\"front-0\"]";
            string[] malformed =
            {
                json.Replace(playable,
                    "\"playableHandInstanceIds\":[\" \" ]"),
                json.Replace(playable,
                    "\"playableHandInstanceIds\":[\"instance-☄\",\"instance-☄\"]"),
                json.Replace(playable,
                    "\"playableHandInstanceIds\":[\"opaque-hand-1\"]"),
                json.Replace(activatable,
                    "\"activatableMainInstanceIds\":[\"instance-☄\"]"),
                json.Replace(activatable,
                    "\"activatableMainInstanceIds\":[\"front-0\",\"front-0\"]")
            };

            foreach (string payload in malformed)
            {
                Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                    Encoding.UTF8.GetBytes(payload), out _, out _), Is.False);
            }
        }

        [TestCase(AttackStep.AwaitingBlockDecision, 1, 1, 0)]
        [TestCase(AttackStep.AdjustingImpactLife, 2, 2, 1)]
        public void ApprovedAttackReservationShapesRoundTripWithoutLifeIdentity(
            AttackStep attackStep,
            int reservedCount,
            int directHitTargetCount,
            int effectiveImpactTargetCount)
        {
            PlayerSnapshot original = ApprovedAttackSnapshot(attackStep,
                reservedCount, directHitTargetCount,
                effectiveImpactTargetCount);

            byte[] payload = NetworkDtoMapper.SerializeSnapshot(original,
                new PlayerId(0), Array.Empty<MatchEvent>());
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(payload,
                out PlayerSnapshot restored, out IReadOnlyList<MatchEvent> events),
                Is.True);

            Assert.That(restored.AttackStep, Is.EqualTo(attackStep));
            Assert.That(restored.PendingAttack.ReservedLifeBackTokens,
                Is.EqualTo(Enumerable.Range(0, reservedCount)
                    .Select(index => $"approved-life-back-{index}")));
            Assert.That(restored.PendingAttack.DirectHitTargetCount,
                Is.EqualTo(directHitTargetCount));
            Assert.That(restored.PendingAttack.EffectiveImpactTargetCount,
                Is.EqualTo(effectiveImpactTargetCount));
            Assert.That(restored.Players[1].Life.Cards.All(card =>
                card.InstanceId == null && card.DefinitionId == null),
                Is.True);
            string json = Encoding.UTF8.GetString(payload);
            Assert.That(json, Does.Not.Contain("secret-life-instance"));
            Assert.That(json, Does.Not.Contain("SECRET/LIFE-DEFINITION"));
            Assert.That(events, Is.Empty);
        }

        [Test]
        public void SnapshotRejectsTrailingOversizedAndInvalidViewerInput()
        {
            byte[] valid = NetworkDtoMapper.SerializeSnapshot(
                RichSnapshot(), new PlayerId(0), Array.Empty<MatchEvent>());
            string json = Encoding.UTF8.GetString(valid);
            byte[][] invalid =
            {
                Encoding.UTF8.GetBytes(json + "{}"),
                Encoding.UTF8.GetBytes(json.Replace(
                    "\"viewerSeat\":0", "\"viewerSeat\":4")),
                new byte[NetworkDtoMapper.MaximumPayloadBytes + 1]
            };

            foreach (byte[] payload in invalid)
            {
                Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(payload,
                    out _, out _), Is.False);
            }
        }

        [Test]
        public void SnapshotRejectsNegativeAttackPresentationCounts()
        {
            byte[] valid = NetworkDtoMapper.SerializeSnapshot(
                RichSnapshot(), new PlayerId(0), Array.Empty<MatchEvent>());
            string json = Encoding.UTF8.GetString(valid);
            string negativeDirect = json.Replace(
                "\"directHitTargetCount\":2",
                "\"directHitTargetCount\":-1");
            string negativeImpact = json.Replace(
                "\"effectiveImpactTargetCount\":3",
                "\"effectiveImpactTargetCount\":-1");

            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                Encoding.UTF8.GetBytes(negativeDirect), out _, out _),
                Is.False);
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(
                Encoding.UTF8.GetBytes(negativeImpact), out _, out _),
                Is.False);
        }

        [Test]
        public void WireDtosCannotCarryHostStateArbitraryObjectsOrDeckOrder()
        {
            Type[] dtoTypes = typeof(NetworkDtoMapper).Assembly.GetTypes()
                .Where(type => type.Namespace == "FYP.UA.Networking" &&
                    type.Name.EndsWith("Dto", StringComparison.Ordinal))
                .ToArray();

            Assert.That(dtoTypes, Is.Not.Empty);
            foreach (Type type in dtoTypes)
            {
                foreach (MemberInfo member in type.GetMembers(
                    BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.NonPublic))
                {
                    Type memberType = MemberType(member);
                    if (memberType == null)
                        continue;
                    Assert.That(memberType, Is.Not.EqualTo(typeof(MatchState)),
                        type.FullName + "." + member.Name);
                    Assert.That(memberType, Is.Not.EqualTo(typeof(object)),
                        type.FullName + "." + member.Name);
                    Assert.That(memberType, Is.Not.EqualTo(
                        typeof(Dictionary<string, object>)),
                        type.FullName + "." + member.Name);
                    Assert.That(member.Name.IndexOf("DeckOrder",
                        StringComparison.OrdinalIgnoreCase), Is.LessThan(0),
                        type.FullName + "." + member.Name);
                }
            }
        }

        private MatchState CreateTwoLifeAttack()
        {
            MatchState state = CreateProductionColorAttack("UAPR/EVA-1-070U");
            var definition = new CardDefinition("TEST/WIRE-DAMAGE-TWO",
                CardType.Character, 4000, 0, EnergyRequirement.None,
                EnergyRequirement.None, string.Empty, string.Empty,
                TriggerKind.None, string.Empty, new[] { Keyword.Damage },
                "Wire damage two", null, 0, 2);
            state.Player(0).FrontLine[0] = new CardState("wire-color-attacker",
                definition, new PlayerId(0), CardZone.FrontLine) { Slot = 0 };
            return state;
        }

        private static void BeginProductionLifeChoice(
            ColorTriggerTransport transport, MatchState state)
        {
            SendColorCommand(transport, state, 0,
                new DeclareAttackCommand("wire-color-attacker"));
            PlayerSnapshot selection = ReadColorSnapshot(
                transport.Snapshots[0], state, new PlayerId(0));
            SendColorCommand(transport, state, 0, new SelectLifeCardsCommand(
                selection.PendingEffectSession.Id,
                selection.PendingEffectSession.Candidates.Take(
                    selection.PendingEffectSession.MinimumSelections)
                    .Select(candidate => candidate.Token).ToArray()));
            if (state.AttackStep == AttackStep.AwaitingBlockDecision)
                SendColorCommand(transport, state, 1, new PassBlockCommand());
        }

        private MatchState CreateProductionColorAttack(string triggerId)
        {
            // The test assembly cannot reference Assembly-CSharp directly;
            // load the same database/adapter seam as production acceptance tests.
            Type databaseType = Type.GetType("UACardDatabase, Assembly-CSharp", true);
            Component database = (Component)databaseType.GetProperty("Instance",
                BindingFlags.Public | BindingFlags.Static).GetValue(null);
            if (database == null)
            {
                databaseObject = new GameObject("wire-production-color-database");
                database = databaseObject.AddComponent(databaseType);
            }
            Type adapter = Type.GetType(
                "FYP.UA.Network.Adapters.UACardCatalogAdapter, Assembly-CSharp", true);
            string[] ids =
            {
                triggerId, "UA44BT/EVA-1-075R", "UA44BT/EVA-1-071R",
                "UA44BT/EVA-1-085R", "UA44BT/EVA-1-037C",
                "UA44BT/EVA-1-038U", "UA44BT/EVA-1-069C",
                "UA44BT/EVA-1-073C", "UA44BT/EVA-1-084C"
            };
            var catalog = (IReadOnlyDictionary<string, CardDefinition>)adapter
                .GetMethod("Adapt", new[] { databaseType, typeof(IEnumerable<string>) })
                .Invoke(null, new object[] { database, ids });
            Assert.That(catalog.Keys, Is.EquivalentTo(ids.Distinct()));
            var state = new MatchState("wire-production-color", 4406,
                new PlayerMatchState(new PlayerId(0)),
                new PlayerMatchState(new PlayerId(1)))
            {
                Phase = UAPhase.Attack
            };
            state.Player(0).FrontLine.Add(new CardState("wire-color-attacker",
                catalog["UA44BT/EVA-1-075R"], new PlayerId(0), CardZone.FrontLine)
                { Slot = 0 });
            bool raid = triggerId == "UA44ST/EVA-1-105SR";
            PlayerMatchState targetOwner = state.Player(raid ? 1 : 0);
            targetOwner.FrontLine.Add(new CardState("wire-color-target",
                catalog[triggerId == "UA44BT/EVA-1-017R" || raid
                    ? "UA44BT/EVA-1-071R" : "UA44BT/EVA-1-085R"],
                targetOwner.Id, CardZone.FrontLine) { Slot = 1 });
            if (raid)
            {
                targetOwner.EnergyLine.Add(new CardState(
                    "wire-color-energy", catalog["UA44BT/EVA-1-069C"],
                    targetOwner.Id, CardZone.EnergyLine) { Slot = 0 });
                targetOwner.EnergyLine.Add(new CardState(
                    "wire-color-energy-two", catalog["UA44BT/EVA-1-085R"],
                    targetOwner.Id, CardZone.EnergyLine) { Slot = 1 });
                targetOwner.EnergyLine.Add(new CardState(
                    "wire-color-energy-three", catalog["UA44BT/EVA-1-069C"],
                    targetOwner.Id, CardZone.EnergyLine) { Slot = 2 });
            }
            state.Player(1).Life.Add(new CardState("wire-color-life",
                catalog[triggerId], new PlayerId(1), CardZone.Life));
            state.Player(1).Life.Add(new CardState("wire-hidden-defender-life",
                catalog["UA44BT/EVA-1-073C"], new PlayerId(1), CardZone.Life));
            state.Player(0).Life.Add(new CardState("wire-hidden-attacker-life",
                catalog["UA44BT/EVA-1-038U"], new PlayerId(0), CardZone.Life));
            state.Player(0).Hand.Add(new CardState("wire-hidden-attacker-hand",
                catalog["UA44BT/EVA-1-069C"], new PlayerId(0), CardZone.Hand));
            state.Player(1).Hand.Add(new CardState("wire-hidden-defender-hand",
                catalog["UA44BT/EVA-1-084C"], new PlayerId(1), CardZone.Hand));
            if (triggerId == "UA44BT/EVA-1-039SR")
            {
                state.Player(1).Outside.Add(new CardState("wire-purple-outside",
                    catalog["UA44BT/EVA-1-037C"], new PlayerId(1), CardZone.Outside));
                state.Player(1).Removed.Add(new CardState("wire-purple-removed",
                    catalog["UA44BT/EVA-1-037C"], new PlayerId(1), CardZone.Removed));
            }
            return state;
        }

        private static void SendColorCommand(ColorTriggerTransport transport,
            MatchState state, ulong clientId, MatchCommand command)
        {
            long revision = state.Revision;
            transport.ReceiveCommand(clientId, NetworkDtoMapper.SerializeCommand(
                new MatchCommandEnvelope(state.MatchId, "color-wire-" + revision,
                    revision, command)));
            Assert.That(transport.Rejections, Is.Empty, command.GetType().Name);
            Assert.That(state.Revision, Is.EqualTo(revision + 1),
                command.GetType().Name);
        }

        private static void ResolveProductionTrigger(
            ColorTriggerTransport transport,
            MatchState state)
        {
            BeginProductionLifeChoice(transport, state);
            PlayerSnapshot choice = ReadColorSnapshot(
                transport.Snapshots[1], state, new PlayerId(1));
            ChooseAndActivateProductionTrigger(transport, state, choice);
        }

        private static void ChooseAndActivateProductionTrigger(
            ColorTriggerTransport transport, MatchState state,
            PlayerSnapshot choice)
        {
            Assert.That(choice.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeCardChoiceRuleId));
            SendColorCommand(transport, state, 1, new ChooseCardsCommand(
                choice.PendingEffectSession.Id,
                new[] { choice.PendingEffectSession.Candidates.Single().Token }));
            PlayerSnapshot activation = ReadColorSnapshot(
                transport.Snapshots[1], state, new PlayerId(1));
            Assert.That(activation.PendingEffectSession.RuleId,
                Is.EqualTo(UATriggerEngine.LifeTriggerActivationRuleId));
            Assert.That(activation.PendingEffectSession.SourceInstanceId,
                Is.EqualTo("wire-color-life"));
            SendColorCommand(transport, state, 1, new ChooseOptionCommand(
                activation.PendingEffectSession.Id,
                activation.PendingEffectSession.Candidates.Single().Token));
        }

        private static PlayerSnapshot ReadColorSnapshot(byte[] payload,
            MatchState state, PlayerId viewer)
        {
            Assert.That(NetworkDtoMapper.TryDeserializeSnapshot(payload,
                out PlayerSnapshot restored, out IReadOnlyList<MatchEvent> events),
                Is.True);
            CollectionAssert.AreEqual(payload, NetworkDtoMapper.SerializeSnapshot(
                restored, viewer, events));
            Assert.That(restored.Revision, Is.EqualTo(state.Revision));
            Assert.That(SnapshotPrivacyScanner.Scan(restored, state, viewer), Is.Empty);
            string json = Encoding.UTF8.GetString(payload);
            foreach (CardState hidden in state.Players.SelectMany(player => player.Life)
                .Concat(state.Player(1 - viewer.Value).Hand))
                Assert.That(json, Does.Not.Contain(hidden.TopInstanceId));
            Assert.That(restored.Players.SelectMany(player => player.Life.Cards)
                .Concat(restored.Players[1 - viewer.Value].Hand.Cards).All(card =>
                    card.InstanceId == null && card.DefinitionId == null &&
                    !string.IsNullOrEmpty(card.BackToken)), Is.True);

            EffectSessionSnapshot expected = PlayerSnapshotBuilder.Build(state,
                viewer).PendingEffectSession;
            if (expected == null)
            {
                Assert.That(restored.PendingEffectSession, Is.Null);
            }
            else
            {
                EffectSessionSnapshot actual = restored.PendingEffectSession;
                Assert.That(actual, Is.Not.Null);
                Assert.That(actual.Id, Is.EqualTo(expected.Id));
                Assert.That(actual.RuleId, Is.EqualTo(expected.RuleId));
                Assert.That(actual.SourceInstanceId, Is.EqualTo(expected.SourceInstanceId));
                Assert.That(actual.Owner, Is.EqualTo(expected.Owner));
                Assert.That(actual.Step, Is.EqualTo(expected.Step));
                Assert.That(actual.StepId, Is.EqualTo(expected.StepId));
                Assert.That(actual.ChoiceKind, Is.EqualTo(expected.ChoiceKind));
                Assert.That(actual.MinimumSelections, Is.EqualTo(expected.MinimumSelections));
                Assert.That(actual.MaximumSelections, Is.EqualTo(expected.MaximumSelections));
                Assert.That(actual.IsOptional, Is.EqualTo(expected.IsOptional));
                Assert.That(actual.DeadlineUtcTicks, Is.EqualTo(expected.DeadlineUtcTicks));
                Assert.That(actual.Candidates.Select(candidate =>
                    (candidate.Token, candidate.DefinitionId, candidate.DisplayText)),
                    Is.EqualTo(expected.Candidates.Select(candidate =>
                        (candidate.Token, candidate.DefinitionId, candidate.DisplayText))));
                Assert.That(actual.Candidates.All(candidate =>
                    candidate.Token.StartsWith("ct_", StringComparison.Ordinal)), Is.True);
            }
            return restored;
        }

        private static void SetField(object target, string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Missing field {fieldName}");
            field.SetValue(target, value);
        }

        private sealed class PassiveRaidCardView : IUAEffectCardSelectionView
        {
            public void Open(UAEffectCardSelectionRequest request,
                Action<IReadOnlyList<string>> confirm, Action cancel)
            {
            }

            public void SetInteractionEnabled(bool enabled)
            {
            }

            public void Close()
            {
            }
        }

        private sealed class RecordingRaidOptionView :
            IUAEffectOptionSelectionView
        {
            private Action<string> choose;

            internal UAEffectOptionSelectionRequest Request { get; private set; }

            public void Open(UAEffectOptionSelectionRequest request,
                Action<string> onSelected, Action onCancel)
            {
                Request = request;
                choose = onSelected;
            }

            public void SetInteractionEnabled(bool enabled)
            {
            }

            public void Close()
            {
            }

            internal void Choose(string token) => choose?.Invoke(token);
        }

        private sealed class ColorTriggerTransport : IUANetworkTransport
        {
            public bool AttachHost() => IsHost;
            public bool AttachClient() => IsClient;
            public void SetExternalReconnectHandler(Func<bool> handler) { }
            public ulong ServerClientId => 0;
            public bool IsHost { get; private set; }
            public bool IsClient => IsHost;
            public Dictionary<ulong, byte[]> Snapshots { get; } =
                new Dictionary<ulong, byte[]>();
            public List<byte[]> Rejections { get; } = new List<byte[]>();
            public List<(ulong ClientId, UAReconnectMessage Message)> ReconnectMessages
                { get; } = new List<(ulong, UAReconnectMessage)>();
            public event Action<ulong> ClientConnected;
            public event Action<ulong> ClientDisconnected;
            public event Action<ulong, byte[]> CommandReceived;
            public event Action<ulong, byte[]> SnapshotReceived { add { } remove { } }
            public event Action<ulong, byte[]> RejectionReceived { add { } remove { } }
            public event Action<ulong, UAReconnectMessage> ReconnectMessageReceived;

            public bool StartHost(ushort port) => IsHost = port != 0;
            public bool StartClient(string address, ushort port) => false;
            public bool SendCommandToServer(byte[] payload) => false;
            public void SendSnapshot(ulong clientId, byte[] payload) =>
                Snapshots[clientId] = payload;
            public void SendRejection(ulong clientId, byte[] payload) =>
                Rejections.Add(payload);
            public bool SendReconnectToServer(UAReconnectMessage message) => false;
            public bool SendReconnect(ulong clientId, UAReconnectMessage message)
            {
                ReconnectMessages.Add((clientId, RoundTripReconnect(message)));
                return true;
            }
            public bool RestartClient() => false;
            public void DisconnectClient(ulong clientId) => Disconnect(clientId);
            public void Connect(ulong clientId) => ClientConnected?.Invoke(clientId);
            public void Disconnect(ulong clientId) => ClientDisconnected?.Invoke(clientId);
            public void ReceiveCommand(ulong clientId, byte[] payload) =>
                CommandReceived?.Invoke(clientId, payload);
            public void ReceiveReconnect(ulong clientId, UAReconnectMessage message) =>
                ReconnectMessageReceived?.Invoke(clientId, RoundTripReconnect(message));
            public void Dispose() { }

            private static UAReconnectMessage RoundTripReconnect(UAReconnectMessage message)
            {
                Assert.That(UAReconnectMessageCodec.TryDeserialize(
                    UAReconnectMessageCodec.Serialize(message),
                    out UAReconnectMessage restored), Is.True);
                return restored;
            }
        }

        private static IEnumerable SupportedCommands()
        {
            yield return new TestCaseData(new SubmitRpsChoiceCommand(2, RpsChoice.Scissors));
            yield return new TestCaseData(new ChooseTurnOrderCommand(false));
            yield return new TestCaseData(new AdvancePhaseCommand());
            yield return new TestCaseData(new SelectPhaseCommand(UAPhase.Attack));
            yield return new TestCaseData(new DecideMulliganCommand(true));
            yield return new TestCaseData(new DecideExtraDrawCommand(false));
            yield return new TestCaseData(new ResolveHandLimitCommand(
                "session", new[] { "a", "b" }));
            yield return new TestCaseData(new PlayCharacterCommand(
                "hand", CardZone.FrontLine, "replace", 2));
            yield return new TestCaseData(new PlayFieldCommand(
                "hand", CardZone.EnergyLine, "replace", 1));
            yield return new TestCaseData(new PlayEventCommand("hand", 3));
            yield return new TestCaseData(new RaidCommand(
                "hand", "target", "replace"));
            yield return new TestCaseData(new MoveCardsCommand(new[]
            {
                new MoveSelection("top-a", CardZone.FrontLine, 0),
                new MoveSelection("top-b", CardZone.EnergyLine, 1)
            }, new[] { "replace-a", "replace-b" }));
            yield return new TestCaseData(new DeclareAttackCommand("attack"));
            yield return new TestCaseData(new DeclareBlockCommand("block"));
            yield return new TestCaseData(new PassBlockCommand());
            yield return new TestCaseData(new BeginBlockSelectionCommand());
            yield return new TestCaseData(new SelectLifeCardsCommand(
                "session", new[] { "life-a" }));
            yield return new TestCaseData(new OrderLifeTriggersCommand(
                "session", new[] { "life-b", "life-a" }));
            yield return new TestCaseData(new ResolveTriggerTargetCommand(
                "session", "target"));
            yield return new TestCaseData(new ResolveRaidTriggerCommand(
                "session", "candidate"));
            yield return new TestCaseData(new ActivateMainCommand("source"));
            yield return new TestCaseData(new ChooseOptionCommand(
                "session", "option"));
            yield return new TestCaseData(new ChooseCardsCommand(
                "session", new[] { "a", "b" }));
            yield return new TestCaseData(new OrderCardsCommand(
                "session", new[] { "b", "a" }));
            yield return new TestCaseData(new CancelOptionalChoiceCommand(
                "session"));
        }

        private static void AssertCommandRoundTrip(MatchCommand command)
        {
            var original = new MatchCommandEnvelope(
                "match", "action", 42, command);

            Assert.That(NetworkDtoMapper.TryDeserializeCommand(
                NetworkDtoMapper.SerializeCommand(original),
                out MatchCommandEnvelope roundTripped), Is.True);
            Assert.That(roundTripped.Command.GetType(),
                Is.EqualTo(command.GetType()));
        }

        private static IReadOnlyList<string> CommandFields(MatchCommand command)
        {
            switch (command)
            {
                case SubmitRpsChoiceCommand item:
                    return new[] { "round:" + item.Round, "choice:" + item.Choice };
                case ChooseTurnOrderCommand item:
                    return new[] { "goFirst:" + item.GoFirst };
                case AdvancePhaseCommand _:
                case PassBlockCommand _:
                case BeginBlockSelectionCommand _:
                    return Array.Empty<string>();
                case SelectPhaseCommand item:
                    return new[] { "targetPhase:" + item.TargetPhase };
                case DecideMulliganCommand item:
                    return new[] { "redraw:" + item.Redraw };
                case DecideExtraDrawCommand item:
                    return new[] { "draw:" + item.Draw };
                case ResolveHandLimitCommand item:
                    return SessionTokens(item.EffectSessionId,
                        item.CandidateTokens);
                case PlayCharacterCommand item:
                    return PlayFields(item);
                case PlayFieldCommand item:
                    return PlayFields(item);
                case PlayEventCommand item:
                    return new[]
                    {
                        "hand:" + item.HandInstanceId,
                        "slot:" + item.TargetSlot
                    };
                case RaidCommand item:
                    return new[]
                    {
                        "hand:" + item.HandInstanceId,
                        "target:" + item.TargetTopInstanceId,
                        "replacement:" + item.ReplacementFrontInstanceId
                    };
                case MoveCardsCommand item:
                    return item.Moves.Select((move, index) =>
                            "move:" + index + ":" + move.TopInstanceId + ":" +
                            (int)move.TargetZone + ":" + move.TargetSlot)
                        .Concat(item.ReplacementInstanceIds.Select(
                            (replacement, index) =>
                                "replacement:" + index + ":" + replacement))
                        .ToArray();
                case DeclareAttackCommand item:
                    return new[] { "attacker:" + item.AttackerInstanceId };
                case DeclareBlockCommand item:
                    return new[] { "blocker:" + item.BlockerInstanceId };
                case SelectLifeCardsCommand item:
                    return SessionTokens(item.EffectSessionId,
                        item.CandidateTokens);
                case OrderLifeTriggersCommand item:
                    return SessionTokens(item.EffectSessionId,
                        item.OrderedCandidateTokens);
                case ResolveTriggerTargetCommand item:
                    return new[]
                    {
                        "session:" + item.EffectSessionId,
                        "target:" + item.TargetToken
                    };
                case ResolveRaidTriggerCommand item:
                    return new[]
                    {
                        "session:" + item.EffectSessionId,
                        "candidate:" + item.CandidateToken
                    };
                case ActivateMainCommand item:
                    return new[] { "source:" + item.SourceInstanceId };
                case ChooseOptionCommand item:
                    return new[]
                    {
                        "session:" + item.EffectSessionId,
                        "option:" + item.OptionToken
                    };
                case ChooseCardsCommand item:
                    return SessionTokens(item.EffectSessionId,
                        item.CandidateTokens);
                case OrderCardsCommand item:
                    return SessionTokens(item.EffectSessionId,
                        item.CandidateTokens);
                case CancelOptionalChoiceCommand item:
                    return new[] { "session:" + item.EffectSessionId };
                default:
                    Assert.Fail("Missing semantic comparer for " +
                        command.GetType().FullName);
                    return Array.Empty<string>();
            }
        }

        private static IReadOnlyList<string> PlayFields(
            PlayFromHandCommand command)
        {
            return new[]
            {
                "hand:" + command.HandInstanceId,
                "zone:" + (int)command.TargetZone,
                "replacement:" + command.ReplacementInstanceId,
                "slot:" + command.TargetSlot
            };
        }

        private static IReadOnlyList<string> SessionTokens(string sessionId,
            IReadOnlyList<string> tokens)
        {
            return new[] { "session:" + sessionId }.Concat(tokens.Select(
                (token, index) => "token:" + index + ":" + token)).ToArray();
        }

        private static PlayerSnapshot RichSnapshot(
            AttackEndQueueSnapshot pendingAttackEnd = null,
            EffectSessionSnapshot effectSession = null)
        {
            ZoneSnapshot empty = new ZoneSnapshot(0,
                Array.Empty<CardSnapshot>());
            var ownHand = new ZoneSnapshot(1, new[]
            {
                VisibleCard("instance-☄", "UA44BT/EVA-☄",
                    new PlayerId(0), CardZone.Hand, -1)
            });
            var opponentHand = new ZoneSnapshot(1, new[]
            {
                HiddenCard("opaque-hand-1", new PlayerId(1), CardZone.Hand)
            });
            var ownLife = new ZoneSnapshot(1, new[]
            {
                HiddenCard("opaque-life-0", new PlayerId(0), CardZone.Life)
            });
            var opponentLife = new ZoneSnapshot(1, new[]
            {
                HiddenCard("opaque-life-1", new PlayerId(1), CardZone.Life)
            });
            var front = new ZoneSnapshot(1, new[]
            {
                VisibleCard("front-0", "UA44BT/EVA-1-001C",
                    new PlayerId(0), CardZone.FrontLine, 0, 2500, 3000)
            });
            var opponentFront = new ZoneSnapshot(1, new[]
            {
                VisibleCard("field-a", "UA44BT/EVA-1-001C",
                    new PlayerId(1), CardZone.FrontLine, 0)
            });
            var opponentEnergy = new ZoneSnapshot(1, new[]
            {
                VisibleCard("field-b", "UA44BT/EVA-1-002C",
                    new PlayerId(1), CardZone.EnergyLine, 0)
            });
            var players = new[]
            {
                new PlayerStateSnapshot(new PlayerId(0), 3, 2, 7, 2,
                    new ZoneSnapshot(22, Array.Empty<CardSnapshot>()), ownHand,
                    ownLife, empty, front, empty, empty, empty),
                new PlayerStateSnapshot(new PlayerId(1), 2, 1, 4, 1,
                    new ZoneSnapshot(23, Array.Empty<CardSnapshot>()),
                    opponentHand, opponentLife, empty, opponentFront,
                    opponentEnergy, empty,
                    empty)
            };
            var session = new EffectSessionState("session-☄",
                new PlayerId(0), 1, new[] { "candidate-a", "candidate-b" });
            var sessionView = new EffectSessionView(session,
                session.CandidateTokens.Select((token, index) =>
                    new EffectSessionCandidateView(token,
                        index == 0 ? "UA44BT/EVA-☄" : null,
                        index == 0 ? "visible" : null)));
            var sessionSnapshot = new EffectSessionSnapshot(sessionView,
                "front-0", sessionView.Candidates.Select(item =>
                    new EffectSessionCandidateSnapshot(item.Token,
                        item.DefinitionId, item.DisplayText)));

            return new PlayerSnapshot("match-☄", 12, 3,
                new PlayerId(0), UAPhase.Draw,
                AttackStep.AwaitingBlockDecision,
                MatchOutcome.InProgress, null, players,
                new PendingDecisionSnapshot(DecisionKind.ExtraDraw,
                    new PlayerId(0)),
                new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1),
                    "front-0", null, 0, new[] { "opaque-life-1" },
                    directHitTargetCount: 2,
                    effectiveImpactTargetCount: 3),
                null, effectSession ?? sessionSnapshot,
                new[]
                {
                    new TimedEffectSnapshot("timed-1", new PlayerId(0),
                        EffectExpiry.EndOfTurn)
                },
                new[]
                {
                    new RevealedIdentitySnapshot(new PlayerId(1),
                        "revealed-token", "UA44BT/EVA-☄",
                        RevealAudience.AllPlayers,
                        RevealLifetime.CurrentRevision, 12)
                },
                new[]
                {
                    new PlayerSnapshotEvent(11, 0,
                        PlayerSnapshotEventType.ForgetRevealedIdentity,
                        "forgotten-☄", RevealAudience.AllPlayers)
                }, pendingAttackEnd,
                new[] { "instance-☄" }, new[] { "front-0" });
        }

        private static PlayerSnapshot ApprovedAttackSnapshot(
            AttackStep attackStep,
            int reservedCount,
            int directHitTargetCount,
            int effectiveImpactTargetCount)
        {
            ZoneSnapshot empty = new ZoneSnapshot(0,
                Array.Empty<CardSnapshot>());
            var life = new ZoneSnapshot(4, Enumerable.Range(0, 4)
                .Select(index => HiddenCard($"approved-life-back-{index}",
                    new PlayerId(1), CardZone.Life)));
            var front = new ZoneSnapshot(1, new[]
            {
                VisibleCard("approved-attacker", "APPROVED/ATTACKER",
                    new PlayerId(0), CardZone.FrontLine, 0)
            });
            var players = new[]
            {
                new PlayerStateSnapshot(new PlayerId(0), 2, 2, 0, 1,
                    empty, empty, empty, empty, front, empty, empty, empty),
                new PlayerStateSnapshot(new PlayerId(1), 2, 2, 0, 1,
                    empty, empty, life, empty, empty, empty, empty, empty)
            };
            EffectSessionSnapshot session = null;
            if (attackStep == AttackStep.AdjustingImpactLife)
            {
                var state = new EffectSessionState("approved-adjustment",
                    new PlayerId(0), 1,
                    Enumerable.Range(0, reservedCount)
                        .Select(index => "secret-life-instance-" + index),
                    EffectSessionKind.LifeDamageSelection);
                var view = new EffectSessionView(state,
                    state.CandidateTokens.Select(token =>
                        new EffectSessionCandidateView(token, null, null)));
                session = new EffectSessionSnapshot(view, null,
                    view.Candidates.Select(candidate =>
                        new EffectSessionCandidateSnapshot(candidate.Token,
                            null, null)));
            }

            return new PlayerSnapshot("approved-attack-shape", 9, 3,
                new PlayerId(0), UAPhase.Attack, attackStep,
                MatchOutcome.InProgress, null, players, null,
                new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1),
                    "approved-attacker", null, 0,
                    Enumerable.Range(0, reservedCount)
                        .Select(index => $"approved-life-back-{index}"),
                    directHitTargetCount, effectiveImpactTargetCount),
                null, session, Array.Empty<TimedEffectSnapshot>(),
                Array.Empty<RevealedIdentitySnapshot>(),
                Array.Empty<PlayerSnapshotEvent>());
        }

        private static CardSnapshot VisibleCard(string instanceId,
            string definitionId, PlayerId owner, CardZone zone, int slot,
            int? printedBP = null, int? currentBP = null)
        {
            return new CardSnapshot(instanceId, definitionId, null, owner,
                owner, zone, slot, CardOrientation.Active, false,
                new[]
                {
                    new CardLayerSnapshot(instanceId, definitionId, null,
                        owner, owner)
                }, Array.Empty<CardLayerSnapshot>(),
                Array.Empty<CardModifierSnapshot>(), printedBP, currentBP);
        }

        private static CardSnapshot HiddenCard(string backToken,
            PlayerId owner, CardZone zone)
        {
            return new CardSnapshot(null, null, backToken, owner, owner, zone,
                -1, CardOrientation.Active, false,
                Array.Empty<CardLayerSnapshot>(),
                Array.Empty<CardLayerSnapshot>(),
                Array.Empty<CardModifierSnapshot>());
        }

        private static Type MemberType(MemberInfo member)
        {
            if (member is FieldInfo field)
                return field.FieldType;
            if (member is PropertyInfo property)
                return property.PropertyType;
            return null;
        }
    }
}
