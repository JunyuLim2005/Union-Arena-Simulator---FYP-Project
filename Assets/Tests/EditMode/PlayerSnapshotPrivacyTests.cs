using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FYP.UA.MatchCore.Tests.Fixtures;
using NUnit.Framework;

namespace FYP.UA.MatchCore.Tests
{
    public sealed class PlayerSnapshotPrivacyTests
    {
        [Test]
        public void SnapshotPublishesViewerSpecificMainActionAvailability()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            CardState playable = PlayRuleFixture.AddHand(
                state.Player(0), "snapshot-playable",
                PlayRuleFixture.Definition("TEST/SNAPSHOT-PLAYABLE",
                    CardType.Character));
            MainActionAvailability expected =
                UAMainActionAvailability.Evaluate(state, new PlayerId(0));

            PlayerSnapshot ownerView = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            PlayerSnapshot opponentView = PlayerSnapshotBuilder.Build(
                state, new PlayerId(1));

            Assert.That(ownerView.PlayableHandInstanceIds,
                Is.EqualTo(expected.PlayableHandInstanceIds));
            Assert.That(ownerView.PlayableHandInstanceIds,
                Does.Contain(playable.TopInstanceId));
            Assert.That(ownerView.ActivatableMainInstanceIds,
                Is.EqualTo(expected.ActivatableMainInstanceIds));
            Assert.That(opponentView.PlayableHandInstanceIds, Is.Empty);
            Assert.That(opponentView.ActivatableMainInstanceIds, Is.Empty);
        }

        [Test]
        public void SnapshotPublishesOnlyOwnersActivatableOutsideCard()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayerMatchState player = state.Player(0);
            for (int index = 0; index < 4; index++)
            {
                PlayRuleFixture.AddEnergy(player, "snapshot-075-energy-" + index,
                    "UA44BT/EVA-1-069C");
            }
            PlayRuleFixture.AddHand(player, "snapshot-075-hand-a",
                "UA44BT/EVA-1-084C");
            PlayRuleFixture.AddHand(player, "snapshot-075-hand-b",
                "UA44BT/EVA-1-085R");
            var source = new CardState("snapshot-075-outside",
                EvaRedFixture.CreateDeck().Catalog["UA44BT/EVA-1-075R"],
                player.Id, CardZone.Outside);
            player.Outside.Add(source);

            PlayerSnapshot owner = PlayerSnapshotBuilder.Build(state,
                new PlayerId(0));
            PlayerSnapshot opponent = PlayerSnapshotBuilder.Build(state,
                new PlayerId(1));

            Assert.That(owner.ActivatableMainInstanceIds,
                Does.Contain(source.TopInstanceId));
            Assert.That(opponent.ActivatableMainInstanceIds, Is.Empty);
            Assert.That(SnapshotPrivacyScanner.Scan(owner, state,
                new PlayerId(0)), Is.Empty);
            Assert.That(SnapshotPrivacyScanner.Scan(opponent, state,
                new PlayerId(1)), Is.Empty);
        }

        [Test]
        public void SnapshotClearsMainActionAvailabilityOutsideQueryGate()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            PlayRuleFixture.AddHand(state.Player(0), "snapshot-gated",
                PlayRuleFixture.Definition("TEST/SNAPSHOT-GATED",
                    CardType.Character));
            state.PendingDecision = new PendingDecisionState(
                DecisionKind.ExtraDraw, new PlayerId(0));

            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));

            Assert.That(snapshot.PlayableHandInstanceIds, Is.Empty);
            Assert.That(snapshot.ActivatableMainInstanceIds, Is.Empty);
            Assert.That(SnapshotPrivacyScanner.Scan(
                snapshot, state, new PlayerId(0)), Is.Empty);
        }

        [Test]
        public void PrivacyScannerRejectsAvailabilityIdsFromWrongZoneOrOwner()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(1);
            CardState playable = PlayRuleFixture.AddHand(
                state.Player(0), "snapshot-valid-playable",
                PlayRuleFixture.Definition("TEST/SNAPSHOT-VALID-PLAYABLE",
                    CardType.Character));
            CardState opponentHidden = state.Player(1).Hand[0];
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            SetBackingField(snapshot, "PlayableHandInstanceIds",
                new[] { opponentHidden.TopInstanceId });
            SetBackingField(snapshot, "ActivatableMainInstanceIds",
                new[] { playable.TopInstanceId });

            IReadOnlyList<PrivacyViolation> violations =
                SnapshotPrivacyScanner.Scan(
                    snapshot, state, new PlayerId(0));

            Assert.That(violations.Select(item => item.Code),
                Does.Contain(PrivacyViolationCode.SnapshotStateMismatch));
            Assert.That(violations.Select(item => item.Path),
                Does.Contain("PlayableHandInstanceIds"));
            Assert.That(violations.Select(item => item.Path),
                Does.Contain("ActivatableMainInstanceIds"));
        }

        [Test]
        public void SnapshotRejectsRepeatedAvailabilityIds()
        {
            Assert.Throws<ArgumentException>(() => new PlayerSnapshot(
                "snapshot-duplicate", 0, 0, new PlayerId(0),
                UAPhase.Main, AttackStep.None, MatchOutcome.InProgress,
                null, Array.Empty<PlayerStateSnapshot>(), null, null, null,
                null, Array.Empty<TimedEffectSnapshot>(),
                Array.Empty<RevealedIdentitySnapshot>(),
                Array.Empty<PlayerSnapshotEvent>(), null,
                new[] { "duplicate", "duplicate" }, null));
        }

        [Test]
        public void OpponentHiddenZonesContainCountsAndTokensButNoDefinitionIds()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));

            Assert.That(snapshot.Players[1].Hand.Cards.All(card =>
                card.DefinitionId == null && card.InstanceId == null &&
                !string.IsNullOrWhiteSpace(card.BackToken)), Is.True);
            Assert.That(snapshot.Players[1].Deck.Cards, Is.Empty);
            Assert.That(snapshot.Players[1].Deck.Count,
                Is.EqualTo(state.Player(1).Deck.Count));
            Assert.That(SnapshotPrivacyScanner.Scan(
                snapshot, state, new PlayerId(0)), Is.Empty);
        }

        [Test]
        public void PlayerSnapshotCarriesAuthoritativeGeneratedEnergyTotal()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState player = state.Player(0);
            CardState energy = PlayRuleFixture.AddEnergy(
                player, "snapshot-energy", "UA44BT/EVA-1-085R");
            energy.Modifiers.Add(new CardModifierState(
                "snapshot-energy-plus-two",
                0,
                new EnergyRequirement(
                    2,
                    new Dictionary<UAColor, int> { [UAColor.Red] = 2 }),
                Array.Empty<Keyword>(),
                EffectExpiry.EndOfTurn));

            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));

            Assert.That(snapshot.Players[0].GeneratedEnergyTotal,
                Is.EqualTo(UAEnergyCalculator.Calculate(player).Total));
        }

        [Test]
        public void PublicFieldSnapshotsExposePrintedAndCurrentBpForBothViewers()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState player = state.Player(0);
            var characterDefinition = new CardDefinition(
                "TEST/BP-CHARACTER", CardType.Character, 2500, 1,
                EnergyRequirement.None, EnergyRequirement.None,
                "-", "-", TriggerKind.None, string.Empty);
            CardState character = PlayRuleFixture.AddFront(
                player, "snapshot-bp-character", characterDefinition);
            character.Modifiers.Add(new CardModifierState(
                "snapshot-bp-plus", 3000, EnergyRequirement.None,
                Array.Empty<Keyword>(), EffectExpiry.EndOfTurn));
            PlayRuleFixture.AddEnergy(player, "snapshot-bp-field",
                PlayRuleFixture.Definition(
                    "TEST/BP-FIELD", CardType.Field));

            foreach (int viewer in new[] { 0, 1 })
            {
                PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                    state, new PlayerId(viewer));
                CardSnapshot visibleCharacter = snapshot.Players[0]
                    .FrontLine.Cards.Single(card =>
                        card.InstanceId == "snapshot-bp-character");
                CardSnapshot visibleField = snapshot.Players[0]
                    .EnergyLine.Cards.Single(card =>
                        card.InstanceId == "snapshot-bp-field");

                Assert.That(visibleCharacter.PrintedBP, Is.EqualTo(2500));
                Assert.That(visibleCharacter.CurrentBP, Is.EqualTo(5500));
                Assert.That(visibleField.PrintedBP, Is.Null);
                Assert.That(visibleField.CurrentBP, Is.Null);
            }
        }

        [Test]
        public void PrivacyScannerRejectsBpThatDiffersFromAuthority()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayRuleFixture.AddFront(state.Player(0), "snapshot-bp-tamper",
                new CardDefinition("TEST/BP-TAMPER", CardType.Character,
                    2500, 1, EnergyRequirement.None, EnergyRequirement.None,
                    "-", "-", TriggerKind.None, string.Empty));
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(1));
            SetBackingField(snapshot.Players[0].FrontLine.Cards.Single(),
                "CurrentBP", 9999);

            Assert.That(SnapshotPrivacyScanner.Scan(
                    snapshot, state, new PlayerId(1))
                .Select(item => item.Code),
                Does.Contain(PrivacyViolationCode.SnapshotStateMismatch));
        }

        [Test]
        public void BothViewersSeeOnlyTheirOwnHandIdentities()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();

            for (int viewer = 0; viewer < 2; viewer++)
            {
                PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                    state, new PlayerId(viewer));
                Assert.That(snapshot.Players[viewer].Hand.Cards.All(card =>
                    !string.IsNullOrWhiteSpace(card.DefinitionId) &&
                    !string.IsNullOrWhiteSpace(card.InstanceId) &&
                    card.BackToken == null), Is.True);
                Assert.That(snapshot.Players[1 - viewer].Hand.Cards.All(card =>
                    card.DefinitionId == null && card.InstanceId == null &&
                    !string.IsNullOrWhiteSpace(card.BackToken)), Is.True);
                Assert.That(SnapshotPrivacyScanner.Scan(
                    snapshot, state, new PlayerId(viewer)), Is.Empty);
            }
        }

        [Test]
        public void DeckOrderAndFaceDownLifeIdentityAreNeverSerialized()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();

            for (int viewer = 0; viewer < 2; viewer++)
            {
                PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                    state, new PlayerId(viewer));
                foreach (PlayerStateSnapshot player in snapshot.Players)
                {
                    Assert.That(player.Deck.Cards, Is.Empty);
                    Assert.That(player.Life.Cards, Has.Count.EqualTo(
                        state.Player(player.Id).Life.Count));
                    Assert.That(player.Life.Cards.All(card =>
                        card.InstanceId == null &&
                        card.DefinitionId == null &&
                        !string.IsNullOrWhiteSpace(card.BackToken)), Is.True);
                }
                Assert.That(SnapshotPrivacyScanner.Scan(
                    snapshot, state, new PlayerId(viewer)), Is.Empty);
            }
        }

        [Test]
        public void RaidLayersStayPublicWhileAttachmentsAreOwnerPrivate()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState owner = state.Player(0);
            CardDefinition baseDefinition = PlayRuleFixture.Definition(
                "TEST/PUBLIC-BASE", CardType.Character, name: "Public base");
            CardDefinition raidDefinition = new CardDefinition(
                "TEST/PUBLIC-RAID", CardType.Character, 4000, 1,
                EnergyRequirement.None, EnergyRequirement.None,
                "-", "-", TriggerKind.None, string.Empty,
                new[] { Keyword.Raid }, "Public raid",
                new RaidRequirement(RaidRequirementKind.Name, "Public base"));
            CardState host = PlayRuleFixture.AddFront(
                owner, "public-base-instance", baseDefinition);
            host.AddRaidLayer(new CardState(
                "public-raid-instance", raidDefinition, owner.Id,
                CardZone.Hand));
            var attachment = new CardState(
                "private-attachment-instance",
                PlayRuleFixture.Definition(
                    "TEST/PRIVATE-ATTACHMENT", CardType.Character),
                owner.Id, CardZone.Outside);
            host.AttachFaceDown(attachment);

            PlayerSnapshot ownerView = PlayerSnapshotBuilder.Build(
                state, owner.Id);
            PlayerSnapshot opponentView = PlayerSnapshotBuilder.Build(
                state, new PlayerId(1));
            CardSnapshot ownerHost = ownerView.Players[0]
                .FrontLine.Cards.Single(card => card.Slot == host.Slot);
            CardSnapshot opponentHost = opponentView.Players[0]
                .FrontLine.Cards.Single(card => card.Slot == host.Slot);

            Assert.That(opponentHost.RaidLayers.Select(layer =>
                layer.DefinitionId), Is.EqualTo(new[]
                {
                    "TEST/PUBLIC-BASE", "TEST/PUBLIC-RAID"
                }));
            Assert.That(ownerHost.FaceDownAttachments.Single().DefinitionId,
                Is.EqualTo("TEST/PRIVATE-ATTACHMENT"));
            Assert.That(ownerHost.FaceDownAttachments.Single().InstanceId,
                Is.EqualTo("private-attachment-instance"));
            Assert.That(opponentHost.FaceDownAttachments.Single().DefinitionId,
                Is.Null);
            Assert.That(opponentHost.FaceDownAttachments.Single().InstanceId,
                Is.Null);
            Assert.That(opponentHost.FaceDownAttachments.Single().BackToken,
                Is.Not.Empty);
            Assert.That(SnapshotPrivacyScanner.Scan(
                ownerView, state, owner.Id), Is.Empty);
            Assert.That(SnapshotPrivacyScanner.Scan(
                opponentView, state, new PlayerId(1)), Is.Empty);
        }

        [Test]
        public void PrivateEffectSessionIsIncludedOnlyForItsOwner()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState candidate = state.Player(0).Hand[0];
            state.PendingEffectSession = new EffectSessionState(
                "owner-private-session",
                new PlayerId(0),
                1,
                new[] { candidate.TopInstanceId });

            PlayerSnapshot ownerView = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            PlayerSnapshot opponentView = PlayerSnapshotBuilder.Build(
                state, new PlayerId(1));

            Assert.That(ownerView.PendingEffectSession, Is.Not.Null);
            Assert.That(ownerView.PendingEffectSession.Candidates.Single()
                .DefinitionId, Is.EqualTo(candidate.DefinitionId));
            Assert.That(ownerView.PendingEffectSession.Candidates.Single()
                .Token, Is.Not.EqualTo(candidate.TopInstanceId));
            Assert.That(opponentView.PendingEffectSession, Is.Null);
            Assert.That(SnapshotPrivacyScanner.Scan(
                ownerView, state, new PlayerId(0)), Is.Empty);
            Assert.That(SnapshotPrivacyScanner.Scan(
                opponentView, state, new PlayerId(1)), Is.Empty);
        }

        [Test]
        public void GenericLifeCandidateIsRedactedEvenForSessionOwner()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState candidate = state.Player(0).Life[0];
            state.PendingEffectSession = new EffectSessionState(
                "owner-hidden-life-candidate",
                new PlayerId(0),
                1,
                new[] { candidate.TopInstanceId });

            var view = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0)).PendingEffectSession
                .Candidates.Single();

            Assert.That(view.Token, Is.Not.Empty);
            Assert.That(view.Token, Is.Not.EqualTo(candidate.TopInstanceId));
            Assert.That(view.DefinitionId, Is.Null);
            Assert.That(view.DisplayText, Is.Null);
        }

        [Test]
        public void GenericDeckCandidateIsRedactedEvenForSessionOwner()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState candidate = state.Player(0).Deck[0];
            state.PendingEffectSession = new EffectSessionState(
                "owner-hidden-deck-candidate",
                new PlayerId(0),
                1,
                new[] { candidate.TopInstanceId });

            var view = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0)).PendingEffectSession
                .Candidates.Single();

            Assert.That(view.Token, Is.Not.Empty);
            Assert.That(view.Token, Is.Not.EqualTo(candidate.TopInstanceId));
            Assert.That(view.DefinitionId, Is.Null);
            Assert.That(view.DisplayText, Is.Null);
        }

        [Test]
        public void GenericPublicCandidateKeepsIdentityAndShowsItsLine()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            CardState candidate = PlayRuleFixture.AddFront(
                state.Player(0),
                "public-session-candidate",
                PlayRuleFixture.Definition(
                    "TEST/PUBLIC-SESSION-CANDIDATE", CardType.Character));
            state.PendingEffectSession = new EffectSessionState(
                "owner-public-candidate",
                new PlayerId(0),
                1,
                new[] { candidate.TopInstanceId });

            var view = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0)).PendingEffectSession
                .Candidates.Single();

            Assert.That(view.DefinitionId, Is.EqualTo(candidate.DefinitionId));
            Assert.That(view.DisplayText, Is.EqualTo("Front line"));
        }

        [Test]
        public void CharacterSelectionCandidatesShowTheirExactFieldLine()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerMatchState player = state.Player(0);
            CardDefinition definition = PlayRuleFixture.Definition(
                "TEST/SAME-CHARACTER", CardType.Character);
            CardState front = PlayRuleFixture.AddFront(player,
                "line-front", definition);
            CardState energy = PlayRuleFixture.AddEnergy(player,
                "line-energy", definition);
            CardState hand = PlayRuleFixture.AddHand(player,
                "line-hand", definition);
            var outside = new CardState("line-outside", definition,
                player.Id, CardZone.Outside);
            player.Outside.Add(outside);
            var request = new EffectChoiceRequest(
                "test.selection-lines",
                front.TopInstanceId,
                player.Id,
                EffectChoiceStepDefinition.ChooseCards(
                    "choose",
                    1,
                    1,
                    false,
                    EffectCandidateQuery.FixedInstances(new[]
                    {
                        front.TopInstanceId,
                        energy.TopInstanceId,
                        hand.TopInstanceId,
                        outside.TopInstanceId
                    })));
            Assert.That(new EffectSessionEngine().OpenChoice(state, request)
                .Accepted, Is.True);

            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, player.Id);

            Assert.That(snapshot.PendingEffectSession.Candidates.Select(
                    candidate => candidate.DefinitionId),
                Is.EqualTo(Enumerable.Repeat(definition.CardId, 4)));
            Assert.That(snapshot.PendingEffectSession.Candidates.Select(
                    candidate => candidate.DisplayText),
                Is.EqualTo(new[]
                {
                    "Front line", "Energy line", string.Empty, string.Empty
                }));
            Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state, player.Id),
                Is.Empty);
        }

        [Test]
        public void OptionSelectionCandidateKeepsItsAuthoredDisplayText()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            PlayerId owner = state.Player(0).Id;
            var request = new EffectChoiceRequest(
                "test.option-copy",
                "source-card",
                owner,
                EffectChoiceStepDefinition.ChooseOption(
                    "destination", false, new[] { "Front", "Energy" }));
            Assert.That(new EffectSessionEngine().OpenChoice(state, request)
                .Accepted, Is.True);

            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(state, owner);

            Assert.That(snapshot.PendingEffectSession.Candidates.Select(
                    candidate => candidate.DisplayText),
                Is.EqualTo(new[] { "Front", "Energy" }));
        }

        [Test]
        public void OwnerSessionStillRedactsItsFaceDownLifeSource()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            UAPhaseEngine.DecideExtraDraw(
                state,
                state.ActivePlayer,
                false);
            CardState hiddenSource = state.Player(0).Life[0];
            CardState candidate = state.Player(0).Hand[0];
            var request = new EffectChoiceRequest(
                "test.hidden-source",
                hiddenSource.TopInstanceId,
                new PlayerId(0),
                EffectChoiceStepDefinition.ChooseCards(
                    "choose",
                    1,
                    1,
                    false,
                    EffectCandidateQuery.FixedInstances(
                        new[] { candidate.TopInstanceId })));
            Assert.That(new EffectSessionEngine().OpenChoice(state, request)
                .Accepted, Is.True);

            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));

            Assert.That(snapshot.PendingEffectSession, Is.Not.Null);
            Assert.That(snapshot.PendingEffectSession.SourceInstanceId,
                Is.Null);
            Assert.That(snapshot.PendingEffectSession.Candidates.Single()
                .DefinitionId, Is.EqualTo(candidate.DefinitionId));
            Assert.That(SnapshotPrivacyScanner.Scan(
                snapshot, state, new PlayerId(0)), Is.Empty);
        }

        [Test]
        public void BackTokenIsStableInZoneAndRotatesAfterUnobservedZoneExit()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            PlayerMatchState opponent = state.Player(1);
            CardState card = opponent.Hand[0];

            string first = PlayerSnapshotBuilder.Build(state, new PlayerId(0))
                .Players[1].Hand.Cards[0].BackToken;
            string stable = PlayerSnapshotBuilder.Build(state, new PlayerId(0))
                .Players[1].Hand.Cards[0].BackToken;
            opponent.Hand.Remove(card);
            card.Zone = CardZone.Outside;
            opponent.Outside.Add(card);
            opponent.Outside.Remove(card);
            card.Zone = CardZone.Hand;
            opponent.Hand.Insert(0, card);
            string returned = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0)).Players[1].Hand.Cards[0].BackToken;

            Assert.That(stable, Is.EqualTo(first));
            Assert.That(returned, Is.Not.EqualTo(first));
            Assert.That(returned, Does.Not.Contain(card.TopInstanceId));
            Assert.That(returned, Does.Not.Contain(card.DefinitionId));
        }

        [Test]
        public void PublicRevealHasScopeAndExpiresWithForgetEvent()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState card = state.Player(1).Hand[0];
            state.RecordPublicCardReveal(
                card.Owner,
                new[] { card },
                RevealAudience.AllPlayers,
                RevealLifetime.CurrentRevision);

            PlayerSnapshot revealed = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            RevealedIdentitySnapshot identity =
                revealed.RevealedIdentities.Single();
            string handToken = revealed.Players[1].Hand.Cards[0].BackToken;

            Assert.That(identity.Audience,
                Is.EqualTo(RevealAudience.AllPlayers));
            Assert.That(identity.Lifetime,
                Is.EqualTo(RevealLifetime.CurrentRevision));
            Assert.That(identity.IdentityToken, Is.EqualTo(handToken));
            Assert.That(identity.DefinitionId, Is.EqualTo(card.DefinitionId));
            Assert.That(revealed.Players[1].Hand.Cards[0].DefinitionId,
                Is.Null, "the hidden-zone DTO remains redacted");
            Assert.That(SnapshotPrivacyScanner.Scan(
                revealed, state, new PlayerId(0)), Is.Empty);

            state.Revision++;
            PlayerSnapshot forgotten = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            Assert.That(forgotten.RevealedIdentities, Is.Empty);
            PlayerSnapshotEvent forget = forgotten.Events.Single();
            Assert.That(forget.Type,
                Is.EqualTo(PlayerSnapshotEventType.ForgetRevealedIdentity));
            Assert.That(forget.IdentityToken, Is.EqualTo(handToken));
            Assert.That(forget.Revision, Is.EqualTo(state.Revision));
            Assert.That(SnapshotPrivacyScanner.Scan(
                forgotten, state, new PlayerId(0)), Is.Empty);
        }

        [Test]
        public void RevealRevocationSurvivesCloneAndHiddenZoneRotation()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState card = state.Player(1).Hand[0];
            state.RecordPublicCardReveal(
                card.Owner,
                new[] { card },
                RevealAudience.AllPlayers,
                RevealLifetime.CurrentRevision);
            string revealedToken = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0)).RevealedIdentities.Single()
                .IdentityToken;
            MatchState clone = state.DeepClone();
            CardState clonedCard = clone.Player(1).Hand[0];
            clone.Player(1).Hand.RemoveAt(0);
            clonedCard.Zone = CardZone.Life;
            clone.Player(1).Life.Add(clonedCard);
            clone.Revision++;

            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                clone, new PlayerId(0));

            Assert.That(snapshot.Events.Single().IdentityToken,
                Is.EqualTo(revealedToken));
            Assert.That(snapshot.Players[1].Life.Cards.Last().BackToken,
                Is.Not.EqualTo(revealedToken));
        }

        [Test]
        public void RebuildingSameRevisionProducesSameOrderedForgetEvents()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState first = state.Player(1).Hand[0];
            CardState second = state.Player(1).Hand[1];
            state.RecordPublicCardReveal(
                first.Owner,
                new[] { first, second },
                RevealAudience.AllPlayers,
                RevealLifetime.CurrentRevision);
            PlayerSnapshotBuilder.Build(state, new PlayerId(0));
            state.Revision++;

            PlayerSnapshot firstBuild = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            PlayerSnapshot secondBuild = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));

            Assert.That(secondBuild.Events.Select(item => new
                {
                    item.Revision,
                    item.EventIndex,
                    item.Type,
                    item.IdentityToken
                }), Is.EqualTo(firstBuild.Events.Select(item => new
                {
                    item.Revision,
                    item.EventIndex,
                    item.Type,
                    item.IdentityToken
                })));
        }

        [Test]
        public void HistoricalForgetEventIndexDoesNotChangeWhenPeerIsPublic()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            PlayerMatchState owner = state.Player(1);
            CardState first = owner.Hand[0];
            CardState second = owner.Hand[1];
            state.RecordPublicCardReveal(
                owner.Id,
                new[] { first, second },
                RevealAudience.AllPlayers,
                RevealLifetime.CurrentRevision);
            state.Revision++;
            PlayerSnapshot hidden = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            PlayerSnapshotEvent secondForget = hidden.Events.Single(item =>
                item.IdentityToken == state.PublicCardReveals.Single()
                    .IdentityTokens[1]);
            Assert.That(secondForget.EventIndex, Is.EqualTo(1));

            owner.Hand.Remove(first);
            first.Zone = CardZone.Outside;
            owner.Outside.Add(first);
            state.Revision++;
            PlayerSnapshot later = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));

            Assert.That(later.Events.Single().IdentityToken,
                Is.EqualTo(secondForget.IdentityToken));
            Assert.That(later.Events.Single().Revision,
                Is.EqualTo(secondForget.Revision));
            Assert.That(later.Events.Single().EventIndex,
                Is.EqualTo(secondForget.EventIndex));
        }

        [Test]
        public void PublicCardAtNextRevisionWaitsToForgetUntilItReturnsHidden()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            PlayerMatchState owner = state.Player(1);
            CardState card = owner.Hand[0];
            state.RecordPublicCardReveal(
                owner.Id,
                new[] { card },
                RevealAudience.AllPlayers,
                RevealLifetime.CurrentRevision);
            string revealedToken = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0)).RevealedIdentities.Single()
                .IdentityToken;
            owner.Hand.Remove(card);
            card.Zone = CardZone.Outside;
            owner.Outside.Add(card);
            state.Revision++;

            PlayerSnapshot publicSnapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));

            Assert.That(publicSnapshot.Events, Is.Empty);
            Assert.That(publicSnapshot.Players[1].Outside.Cards.Single()
                .DefinitionId, Is.EqualTo(card.DefinitionId));
            Assert.That(SnapshotPrivacyScanner.Scan(
                publicSnapshot, state, new PlayerId(0)), Is.Empty);

            owner.Outside.Remove(card);
            card.Zone = CardZone.Hand;
            owner.Hand.Add(card);
            state.Revision++;
            PlayerSnapshot hiddenSnapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));

            Assert.That(hiddenSnapshot.Events.Single().IdentityToken,
                Is.EqualTo(revealedToken));
            Assert.That(hiddenSnapshot.Events.Single().Revision,
                Is.EqualTo(state.Revision));
            Assert.That(SnapshotPrivacyScanner.Scan(
                hiddenSnapshot, state, new PlayerId(0)), Is.Empty);
        }

        [Test]
        public void OwnerOnlyRevealForgetsOnlyForOwnerViewer()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState card = state.Player(1).Hand[0];
            state.RecordPublicCardReveal(
                card.Owner,
                new[] { card },
                RevealAudience.OwnerOnly,
                RevealLifetime.CurrentRevision);

            PlayerSnapshot nonOwnerReveal = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            PlayerSnapshot ownerReveal = PlayerSnapshotBuilder.Build(
                state, new PlayerId(1));
            Assert.That(nonOwnerReveal.RevealedIdentities, Is.Empty);
            Assert.That(ownerReveal.RevealedIdentities, Has.Count.EqualTo(1));
            string token = ownerReveal.RevealedIdentities.Single()
                .IdentityToken;
            state.Revision++;

            Assert.That(PlayerSnapshotBuilder.Build(
                state, new PlayerId(0)).Events, Is.Empty);
            Assert.That(PlayerSnapshotBuilder.Build(
                state, new PlayerId(1)).Events.Single().IdentityToken,
                Is.EqualTo(token));
            Assert.That(SnapshotPrivacyScanner.Scan(
                PlayerSnapshotBuilder.Build(state, new PlayerId(0)),
                state, new PlayerId(0)), Is.Empty);
            Assert.That(SnapshotPrivacyScanner.Scan(
                PlayerSnapshotBuilder.Build(state, new PlayerId(1)),
                state, new PlayerId(1)), Is.Empty);
        }

        [Test]
        public void SnapshotBuildOrderDoesNotMutateCanonicalMatchState()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState card = state.Player(1).Hand[0];
            state.RecordPublicCardReveal(
                card.Owner,
                new[] { card },
                RevealAudience.AllPlayers,
                RevealLifetime.CurrentRevision);
            string before = CanonicalStateWriter.Write(state);

            PlayerSnapshot playerOneFirst = PlayerSnapshotBuilder.Build(
                state, new PlayerId(1));
            PlayerSnapshot playerZeroSecond = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));

            Assert.That(CanonicalStateWriter.Write(state), Is.EqualTo(before));
            Assert.That(playerOneFirst.RevealedIdentities.Single()
                .IdentityToken, Is.EqualTo(playerZeroSecond
                    .RevealedIdentities.Single().IdentityToken));

            state.Revision++;
            string afterRevision = CanonicalStateWriter.Write(state);

            PlayerSnapshot playerZeroFirst = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            PlayerSnapshot playerOneSecond = PlayerSnapshotBuilder.Build(
                state, new PlayerId(1));

            Assert.That(CanonicalStateWriter.Write(state),
                Is.EqualTo(afterRevision));
            Assert.That(playerZeroFirst.Events.Select(item =>
                    $"{item.Revision}:{item.EventIndex}:{item.Type}:" +
                    item.IdentityToken),
                Is.EqualTo(playerOneSecond.Events.Select(item =>
                    $"{item.Revision}:{item.EventIndex}:{item.Type}:" +
                    item.IdentityToken)));
        }

        [Test]
        public void ReconnectSnapshotForgetsAfterMultipleMissedRevisions()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState card = state.Player(1).Hand[0];
            state.RecordPublicCardReveal(
                card.Owner,
                new[] { card },
                RevealAudience.AllPlayers,
                RevealLifetime.CurrentRevision);
            string token = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0)).RevealedIdentities.Single()
                .IdentityToken;
            MatchState reconnectState = state.DeepClone();
            reconnectState.Revision += 3;

            PlayerSnapshot reconnect = PlayerSnapshotBuilder.Build(
                reconnectState, new PlayerId(0));

            Assert.That(reconnect.Events.Single().IdentityToken,
                Is.EqualTo(token));
            Assert.That(reconnect.Events.Single().Revision,
                Is.EqualTo(reconnectState.Revision));
            Assert.That(SnapshotPrivacyScanner.Scan(
                reconnect, reconnectState, new PlayerId(0)), Is.Empty);
        }

        [Test]
        public void SnapshotCarriesCanonicalPresenterState()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            CardState publicCard = PlayRuleFixture.AddFront(
                state.Player(0),
                "presenter-public-instance",
                PlayRuleFixture.Definition(
                    "TEST/PRESENTER-PUBLIC", CardType.Character));
            CardState privateChoice = PlayRuleFixture.AddHand(
                state.Player(0),
                "presenter-private-choice",
                PlayRuleFixture.Definition(
                    "TEST/PRESENTER-PRIVATE", CardType.Character));
            var request = new EffectChoiceRequest(
                "test.presenter-session",
                publicCard.TopInstanceId,
                new PlayerId(0),
                EffectChoiceStepDefinition.ChooseCards(
                    "choose",
                    1,
                    1,
                    false,
                    EffectCandidateQuery.FixedInstances(
                        new[] { privateChoice.TopInstanceId })));
            Assert.That(new EffectSessionEngine().OpenChoice(state, request)
                .Accepted, Is.True);

            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));

            Assert.That(snapshot.MatchId, Is.EqualTo(state.MatchId));
            Assert.That(snapshot.Revision, Is.EqualTo(state.Revision));
            Assert.That(snapshot.TurnNumber, Is.EqualTo(state.TurnNumber));
            Assert.That(snapshot.ActivePlayer, Is.EqualTo(state.ActivePlayer));
            Assert.That(snapshot.Phase, Is.EqualTo(state.Phase));
            Assert.That(snapshot.AttackStep, Is.EqualTo(state.AttackStep));
            Assert.That(snapshot.Outcome, Is.EqualTo(state.Outcome));
            Assert.That(snapshot.Players[0].AvailableActionPoints,
                Is.EqualTo(state.Player(0).AvailableActionPoints));
            Assert.That(snapshot.Players[0].MaximumActionPoints,
                Is.EqualTo(state.Player(0).MaximumActionPoints));
            Assert.That(snapshot.Players[0].FrontLine.Cards.Single()
                .InstanceId, Is.EqualTo(publicCard.TopInstanceId));
            Assert.That(snapshot.PendingEffectSession, Is.Not.Null);
            Assert.That(snapshot.PendingEffectSession.SourceInstanceId,
                Is.EqualTo(publicCard.TopInstanceId));
            Assert.That(SnapshotPrivacyScanner.Scan(
                snapshot, state, new PlayerId(0)), Is.Empty);
        }

        [Test]
        public void SnapshotDtoGraphContainsNoHostStateDictionaryOrRawHiddenId()
        {
            MatchState state = PlayRuleFixture.CreateMainPhaseState(2);
            CardState hidden = PlayRuleFixture.AddHand(
                state.Player(1),
                "uniquely-hidden-instance",
                PlayRuleFixture.Definition(
                    "TEST/UNIQUELY-HIDDEN-DEFINITION", CardType.Character));
            var candidate = new CardState(
                "dto-private-candidate",
                PlayRuleFixture.Definition(
                    "TEST/DTO-PRIVATE-CANDIDATE", CardType.Character),
                new PlayerId(0),
                CardZone.Life);
            state.Player(0).Life.Add(candidate);
            state.PendingEffectSession = new EffectSessionState(
                "dto-hidden-candidate",
                new PlayerId(0),
                1,
                new[] { candidate.TopInstanceId });
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));

            AssertPublicDtoTypesAreExplicit(typeof(PlayerSnapshot),
                new HashSet<Type>());
            string[] serializedStrings = EnumerateStrings(snapshot,
                new HashSet<object>(ReferenceComparer.Instance)).ToArray();
            Assert.That(serializedStrings,
                Does.Not.Contain(hidden.TopInstanceId));
            Assert.That(serializedStrings,
                Does.Not.Contain(hidden.DefinitionId));
            Assert.That(snapshot.PendingEffectSession.Candidates, Is.Not.Empty);
            Assert.That(serializedStrings,
                Does.Not.Contain(candidate.TopInstanceId));
            Assert.That(snapshot.PendingEffectSession.Candidates.Single()
                .Token, Is.Not.EqualTo(candidate.TopInstanceId));
        }

        [Test]
        public void ReturnEventPayloadForHiddenHandContainsOnlyOwnerAndOrdinal()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState hidden = state.Player(1).Hand[0];
            PlayerSnapshot opponentView = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            string candidateToken = opponentView.Players[1].Hand.Cards[0]
                .BackToken;
            string payload = UAReturnToDeckEventCodec.Encode(new[]
            {
                new UAReturnToDeckEventItem(1,
                    UAReturnToDeckSourceKind.Hand, 0,
                    UAReturnToDeckDestination.Top, 0)
            });

            Assert.That(payload, Does.Not.Contain(hidden.TopInstanceId));
            Assert.That(payload, Does.Not.Contain(hidden.DefinitionId));
            Assert.That(payload, Does.Not.Contain(candidateToken));
            Assert.That(UAReturnToDeckEventCodec.TryDecode(payload,
                out IReadOnlyList<UAReturnToDeckEventItem> decoded), Is.True);
            Assert.That(decoded.Single().OwnerSeat, Is.EqualTo(1));
            Assert.That(decoded.Single().SourceKind,
                Is.EqualTo(UAReturnToDeckSourceKind.Hand));
            Assert.That(decoded.Single().SourceIndex, Is.Zero);
        }

        [Test]
        public void PrivacyScannerDetectsAnArtificialOpponentHandLeak()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            CardSnapshot leaked = snapshot.Players[1].Hand.Cards[0];
            typeof(CardSnapshot).GetField(
                    "<DefinitionId>k__BackingField",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(leaked, state.Player(1).Hand[0].DefinitionId);

            IReadOnlyList<PrivacyViolation> violations =
                SnapshotPrivacyScanner.Scan(
                    snapshot, state, new PlayerId(0));

            Assert.That(violations.Select(item => item.Code),
                Does.Contain(PrivacyViolationCode.HiddenDefinitionExposed));
        }

        [Test]
        public void PrivacyScannerRejectsArtificialHiddenCandidateTextLeak()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState candidate = state.Player(0).Life[0];
            state.PendingEffectSession = new EffectSessionState(
                "scanner-hidden-candidate",
                new PlayerId(0),
                1,
                new[] { candidate.TopInstanceId });
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            EffectSessionCandidateSnapshot polluted = snapshot
                .PendingEffectSession.Candidates.Single();
            SetBackingField(polluted, "DefinitionId", candidate.DefinitionId);
            SetBackingField(polluted, "DisplayText", candidate.DefinitionId);

            IReadOnlyList<PrivacyViolation> violations =
                SnapshotPrivacyScanner.Scan(
                    snapshot, state, new PlayerId(0));

            Assert.That(violations.Count(item => item.Code ==
                PrivacyViolationCode.HiddenDefinitionExposed),
                Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void PrivacyScannerReturnsViolationWhenOnlyDtoHasSession()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            MatchState donor = state.DeepClone();
            CardState candidate = donor.Player(0).Hand[0];
            donor.PendingEffectSession = new EffectSessionState(
                "polluted-dto-only-session",
                new PlayerId(0),
                1,
                new[] { candidate.TopInstanceId });
            EffectSessionSnapshot pollutedSession = PlayerSnapshotBuilder
                .Build(donor, new PlayerId(0)).PendingEffectSession;
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            SetBackingField(snapshot, "PendingEffectSession", pollutedSession);
            SetBackingField(pollutedSession.Candidates.Single(), "Token",
                state.Player(0).Hand[0].TopInstanceId);

            IReadOnlyList<PrivacyViolation> violations = null;
            Assert.DoesNotThrow(() => violations =
                SnapshotPrivacyScanner.Scan(
                    snapshot, state, new PlayerId(0)));
            Assert.That(violations.Select(item => item.Code),
                Does.Contain(PrivacyViolationCode.PrivateSessionExposed));
            Assert.That(violations.Select(item => item.Code),
                Does.Contain(PrivacyViolationCode.HiddenInstanceExposed));
        }

        [Test]
        public void PrivacyScannerReturnsViolationWhenOnlyStateHasSession()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState candidate = state.Player(0).Hand[0];
            state.PendingEffectSession = new EffectSessionState(
                "authority-only-session",
                new PlayerId(0),
                1,
                new[] { candidate.TopInstanceId });
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            SetBackingField(snapshot, "PendingEffectSession", null);

            IReadOnlyList<PrivacyViolation> violations = null;
            Assert.DoesNotThrow(() => violations =
                SnapshotPrivacyScanner.Scan(
                    snapshot, state, new PlayerId(0)));
            Assert.That(violations.Select(item => item.Code),
                Does.Contain(PrivacyViolationCode.PrivateSessionExposed));
        }

        [Test]
        public void PrivacyScannerReturnsViolationForSessionOwnerMismatch()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState candidate = state.Player(0).Hand[0];
            state.PendingEffectSession = new EffectSessionState(
                "wrong-viewer-session",
                new PlayerId(0),
                1,
                new[] { candidate.TopInstanceId });
            EffectSessionSnapshot ownerSession = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0)).PendingEffectSession;
            PlayerSnapshot opponentSnapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(1));
            SetBackingField(
                opponentSnapshot, "PendingEffectSession", ownerSession);

            IReadOnlyList<PrivacyViolation> violations = null;
            Assert.DoesNotThrow(() => violations =
                SnapshotPrivacyScanner.Scan(
                    opponentSnapshot, state, new PlayerId(1)));
            Assert.That(violations.Select(item => item.Code),
                Does.Contain(PrivacyViolationCode.PrivateSessionExposed));
        }

        [Test]
        public void PrivacyScannerValidatesSessionCandidateCountAndMetadata()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState candidate = state.Player(0).Hand[0];
            state.PendingEffectSession = new EffectSessionState(
                "scanner-session-metadata",
                new PlayerId(0),
                1,
                new[] { candidate.TopInstanceId });

            PlayerSnapshot wrongCount = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            SetBackingField(wrongCount.PendingEffectSession, "Candidates",
                Array.Empty<EffectSessionCandidateSnapshot>());
            PlayerSnapshot wrongMetadata = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            SetBackingField(wrongMetadata.PendingEffectSession, "StepId",
                "polluted-step");

            Assert.That(SnapshotPrivacyScanner.Scan(
                wrongCount, state, new PlayerId(0)), Is.Not.Empty);
            Assert.That(SnapshotPrivacyScanner.Scan(
                wrongMetadata, state, new PlayerId(0)), Is.Not.Empty);
        }

        [TestCase(CardZone.Hand)]
        [TestCase(CardZone.Life)]
        public void PrivacyScannerRejectsNestedIdentityInHiddenZone(
            CardZone zone)
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            ZoneSnapshot hiddenZone = zone == CardZone.Hand
                ? snapshot.Players[1].Hand
                : snapshot.Players[1].Life;
            CardSnapshot hidden = hiddenZone.Cards[0];
            CardState authoritative = zone == CardZone.Hand
                ? state.Player(1).Hand[0]
                : state.Player(1).Life[0];
            SetBackingField(hidden, "RaidLayers", new[]
            {
                new CardLayerSnapshot(
                    authoritative.TopInstanceId,
                    authoritative.DefinitionId,
                    null,
                    authoritative.Owner,
                    authoritative.Controller)
            });
            SetBackingField(hidden, "FaceDownAttachments", new[]
            {
                new CardLayerSnapshot(
                    authoritative.TopInstanceId,
                    authoritative.DefinitionId,
                    null,
                    authoritative.Owner,
                    authoritative.Controller)
            });
            SetBackingField(hidden, "Modifiers", new[]
            {
                new CardModifierSnapshot(
                    "hidden-modifier", 1000, 0,
                    Array.Empty<EnergyColorSnapshot>(),
                    Array.Empty<Keyword>(), EffectExpiry.EndOfTurn)
            });

            IReadOnlyList<PrivacyViolation> violations =
                SnapshotPrivacyScanner.Scan(
                    snapshot, state, new PlayerId(0));

            Assert.That(violations.Select(item => item.Code),
                Does.Contain(PrivacyViolationCode.HiddenInstanceExposed));
            Assert.That(violations.Count, Is.GreaterThanOrEqualTo(3));
        }

        [Test]
        public void PrivacyScannerRejectsBackTokenThatDiffersFromAuthority()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                state, new PlayerId(0));
            SetBackingField(snapshot.Players[1].Hand.Cards[0], "BackToken",
                "back-plausible-but-wrong");

            Assert.That(SnapshotPrivacyScanner.Scan(
                    snapshot, state, new PlayerId(0))
                .Select(item => item.Code),
                Does.Contain(PrivacyViolationCode.OpaqueTokenInvalid));
        }

        [Test]
        public void PrivacyScannerValidatesEveryForgetEventField()
        {
            MatchState state = EvaRedFixture.CreateStartedMatch();
            CardState card = state.Player(1).Hand[0];
            state.RecordPublicCardReveal(
                card.Owner,
                new[] { card },
                RevealAudience.AllPlayers,
                RevealLifetime.CurrentRevision);
            state.Revision++;

            var corruptions = new Action<PlayerSnapshotEvent>[]
            {
                item => SetBackingField(item, "IdentityToken", "wrong-token"),
                item => SetBackingField(item, "Revision", item.Revision + 1),
                item => SetBackingField(item, "EventIndex", item.EventIndex + 2),
                item => SetBackingField(item, "Type", (PlayerSnapshotEventType)99),
                item => SetBackingField(item, "Audience", RevealAudience.OwnerOnly)
            };
            foreach (Action<PlayerSnapshotEvent> corrupt in corruptions)
            {
                PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(
                    state, new PlayerId(0));
                corrupt(snapshot.Events.Single());
                Assert.That(SnapshotPrivacyScanner.Scan(
                    snapshot, state, new PlayerId(0)), Is.Not.Empty);
            }
        }

        [Test]
        public void PublicDtoSurfaceRejectsSystemObject()
        {
            Assert.Throws<AssertionException>(() =>
                AssertPublicDtoTypesAreExplicit(
                    typeof(UnsafeObjectDto), new HashSet<Type>()));
        }

        private static void AssertPublicDtoTypesAreExplicit(
            Type type,
            ISet<Type> visited)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            Assert.That(type, Is.Not.EqualTo(typeof(object)), type.FullName);
            if (!visited.Add(type) || type == typeof(string) ||
                type.IsPrimitive || type.IsEnum)
            {
                return;
            }

            Assert.That(typeof(MatchState).IsAssignableFrom(type), Is.False,
                type.FullName);
            Assert.That(type.GetInterfaces().Any(item =>
                item.IsGenericType &&
                (item.GetGenericTypeDefinition() == typeof(IDictionary<,>) ||
                 item.GetGenericTypeDefinition().Name.StartsWith(
                     "IReadOnlyDictionary", StringComparison.Ordinal))),
                Is.False, type.FullName);

            if (type.IsArray)
            {
                AssertPublicDtoTypesAreExplicit(
                    type.GetElementType(), visited);
                return;
            }

            if (type.IsGenericType &&
                typeof(IEnumerable).IsAssignableFrom(type))
            {
                foreach (Type argument in type.GetGenericArguments())
                {
                    AssertPublicDtoTypesAreExplicit(argument, visited);
                }
                return;
            }

            foreach (PropertyInfo property in type.GetProperties(
                BindingFlags.Instance | BindingFlags.Public))
            {
                AssertPublicDtoTypesAreExplicit(property.PropertyType, visited);
            }
        }

        private static IEnumerable<string> EnumerateStrings(
            object value,
            ISet<object> visited)
        {
            if (value == null)
            {
                yield break;
            }

            if (value is string text)
            {
                yield return text;
                yield break;
            }

            Type type = value.GetType();
            if (type.IsPrimitive || type.IsEnum ||
                !visited.Add(value))
            {
                yield break;
            }

            if (value is IEnumerable enumerable)
            {
                foreach (object item in enumerable)
                {
                    foreach (string nested in EnumerateStrings(item, visited))
                    {
                        yield return nested;
                    }
                }
                yield break;
            }

            foreach (PropertyInfo property in type.GetProperties(
                BindingFlags.Instance | BindingFlags.Public))
            {
                if (property.GetIndexParameters().Length != 0)
                {
                    continue;
                }

                foreach (string nested in EnumerateStrings(
                    property.GetValue(value), visited))
                {
                    yield return nested;
                }
            }
        }

        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            internal static readonly ReferenceComparer Instance =
                new ReferenceComparer();

            public new bool Equals(object left, object right)
            {
                return ReferenceEquals(left, right);
            }

            public int GetHashCode(object value)
            {
                return System.Runtime.CompilerServices.RuntimeHelpers
                    .GetHashCode(value);
            }
        }

        private sealed class UnsafeObjectDto
        {
            public object Payload { get; }
        }

        private static void SetBackingField(
            object target,
            string propertyName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                "<" + propertyName + ">k__BackingField",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, propertyName);
            field.SetValue(target, value);
        }
    }
}
