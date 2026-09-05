using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using FYP.UA.MatchCore;
using FYP.UA.Networking;
using NUnit.Framework;

namespace FYP.UA.Networking.Tests
{
    public sealed class NetworkDtoRoundTripTests
    {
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

        private static IEnumerable SupportedCommands()
        {
            yield return new TestCaseData(new AdvancePhaseCommand());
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
                case AdvancePhaseCommand _:
                case PassBlockCommand _:
                case BeginBlockSelectionCommand _:
                    return Array.Empty<string>();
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
            AttackEndQueueSnapshot pendingAttackEnd = null)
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
                    new PlayerId(0), CardZone.FrontLine, 0)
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
                null, sessionSnapshot,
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
            string definitionId, PlayerId owner, CardZone zone, int slot)
        {
            return new CardSnapshot(instanceId, definitionId, null, owner,
                owner, zone, slot, CardOrientation.Active, false,
                new[]
                {
                    new CardLayerSnapshot(instanceId, definitionId, null,
                        owner, owner)
                }, Array.Empty<CardLayerSnapshot>(),
                Array.Empty<CardModifierSnapshot>());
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
