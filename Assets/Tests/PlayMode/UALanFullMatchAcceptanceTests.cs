using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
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
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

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
        private NetworkManager hostManager;
        private NetworkManager clientManager;
        private UANetworkRoomSession hostRoom;
        private UANetworkRoomSession clientRoom;
        private PlayerSnapshot latestHostSnapshot;
        private PlayerSnapshot latestClientSnapshot;
        private PlayerSnapshot recoverySnapshot;
        private UANetworkBattleBinding battleBinding;
        private UABattlePresenter boundPresenter;
        private UAInputCommandAdapter boundInput;
        private UAEffectSessionPresenter boundEffectPresenter;
        private readonly List<RejectReason> clientRejections = new();
        private string reconnectToken;
        private readonly List<ulong> observedHostConnections = new();
        private string acceptanceAttackerId;
        private string acceptanceBlockerId;
        private string[] acceptanceDefenderLifeIds;

        [TearDown]
        public void TearDown()
        {
            hostRoom?.Dispose();
            clientRoom?.Dispose();
            battleBinding?.Dispose();
            battleBinding = null;
            hostRoom = null;
            clientRoom = null;
            latestHostSnapshot = null;
            latestClientSnapshot = null;
            recoverySnapshot = null;
            boundPresenter = null;
            boundInput = null;
            boundEffectPresenter = null;
            reconnectToken = null;
            acceptanceAttackerId = null;
            acceptanceBlockerId = null;
            acceptanceDefenderLifeIds = null;
            clientRejections.Clear();
            observedHostConnections.Clear();
            foreach (GameObject item in objects)
            {
                if (item != null)
                    UnityEngine.Object.DestroyImmediate(item);
            }
            objects.Clear();
        }

        [UnityTest]
        public IEnumerator ImpactThreeKeepsInitialLifeAndAddsTwoAfterWonBlock()
        {
            yield return StartAttackAcceptanceBattle(
                attackerSeat: 0,
                attackerImpact: 3,
                attackerDamage: 1);

            SubmitHost(new DeclareAttackCommand(acceptanceAttackerId),
                "impact-three-attack");
            SelectLifeThroughHost(new[] { 0 }, "impact-three-initial-life");
            AssertOpaqueLifeReservation(1, 0);
            Assert.That(latestHostSnapshot.AttackStep,
                Is.EqualTo(AttackStep.AwaitingBlockDecision));

            yield return DisconnectAndReconnect();
            AssertRecoveryPreservesOpaqueLifeReservation(1, 0);

            UAYesNoConfirmationDialog dialog = BlockDecisionDialog();
            Assert.That(dialog.gameObject.activeSelf, Is.True);
            Button yesButton = (Button)typeof(UAYesNoConfirmationDialog)
                .GetField("yesButton", BindingFlags.Instance |
                    BindingFlags.NonPublic).GetValue(dialog);
            long resumeRevision = state.Revision;
            int processedBefore = state.ProcessedActionIds.Count;

            yesButton.onClick.Invoke();
            FlushClientCommandAndHostOutput(CurrentClientId());

            Assert.That(state.Revision, Is.EqualTo(resumeRevision + 1));
            Assert.That(state.ProcessedActionIds,
                Has.Count.EqualTo(processedBefore + 1));
            string resumeActionId = state.ProcessedActionIds.Last();
            SubmitClientExpectReject(new BeginBlockSelectionCommand(),
                resumeActionId, resumeRevision, RejectReason.DuplicateAction);
            Assert.That(state.ProcessedActionIds,
                Has.Count.EqualTo(processedBefore + 1),
                "The resumed block decision must apply exactly once.");

            long blockRevision = state.Revision;
            GameObject blockerVisual = PresentedCardVisual(
                acceptanceBlockerId);
            Assert.That(blockerVisual.GetComponent<CanvasGroup>()
                    .interactable,
                Is.True);
            Assert.That(blockerVisual.GetComponentsInChildren<Outline>(true)
                    .Any(outline => outline.enabled),
                Is.True);
            ExecuteEvents.Execute(blockerVisual,
                new PointerEventData(null),
                ExecuteEvents.pointerClickHandler);
            FlushClientCommandAndHostOutput(CurrentClientId());
            Assert.That(state.Revision, Is.EqualTo(blockRevision + 1));
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.AdjustingImpactLife));
            AssertOpaqueLifeReservation(1, 0);

            SelectLifeThroughHost(new[] { 0, 1 },
                "impact-three-additional-life");

            CollectionAssert.AreEquivalent(new[] { 0, 1, 2 },
                RevealedLifeOriginalIndices(1));
            AssertPresenterAtLatestClientRevision();
        }

        [UnityTest]
        public IEnumerator DamageTwoThenImpactOneChoosesOneOriginalLifeAfterWonBlock()
        {
            yield return StartAttackAcceptanceBattle(
                attackerSeat: 1,
                attackerImpact: 1,
                attackerDamage: 2);

            long attackRevision = state.Revision;
            boundInput.RequestAttack(acceptanceAttackerId);
            FlushClientCommandAndHostOutput(CurrentClientId());
            Assert.That(state.Revision, Is.EqualTo(attackRevision + 1));
            EffectSessionSnapshot initialSession =
                latestClientSnapshot.PendingEffectSession;
            Assert.That(initialSession, Is.Not.Null);
            string[] initialTokens = initialSession.Candidates.Take(2)
                .Select(candidate => candidate.Token).ToArray();

            long initialLifeRevision = state.Revision;
            yield return WaitForBoundAnimations();
            boundEffectPresenter.SelectLifeCards(initialTokens);
            FlushClientCommandAndHostOutput(CurrentClientId());
            Assert.That(state.Revision,
                Is.EqualTo(initialLifeRevision + 1));
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.AwaitingBlockDecision));
            AssertOpaqueLifeReservation(0, 0, 1);

            SubmitHost(new BeginBlockSelectionCommand(),
                "damage-two-impact-one-begin-block");
            SubmitHost(new DeclareBlockCommand(acceptanceBlockerId),
                "damage-two-impact-one-block");
            Assert.That(state.AttackStep,
                Is.EqualTo(AttackStep.AdjustingImpactLife));
            Assert.That(latestClientSnapshot.PendingEffectSession.Owner,
                Is.EqualTo(new PlayerId(1)));
            Assert.That(latestClientSnapshot.PendingEffectSession.Candidates,
                Has.Count.EqualTo(2));
            AssertOpaqueLifeReservation(0, 0, 1);
            Assert.That(BoundEffectSession(), Is.Null,
                "Impact selection must stay hidden during the Block animation.");
            yield return WaitForBoundAnimations();
            EffectSessionSnapshot preReconnectSession =
                BoundEffectSession();
            Assert.That(preReconnectSession, Is.Not.Null);
            Assert.That(EffectSessionFingerprint(preReconnectSession),
                Is.EqualTo(EffectSessionFingerprint(
                    latestClientSnapshot.PendingEffectSession)));

            yield return DisconnectAndReconnect();
            AssertRecoveryPreservesOpaqueLifeReservation(0, 0, 1);
            Assert.That(recoverySnapshot.AttackStep,
                Is.EqualTo(AttackStep.AdjustingImpactLife));
            EffectSessionSnapshot resumedSession =
                recoverySnapshot.PendingEffectSession;
            EffectSessionSnapshot reboundSession = BoundEffectSession();
            Assert.That(reboundSession,
                Is.Not.SameAs(preReconnectSession));
            Assert.That(EffectSessionFingerprint(reboundSession),
                Is.EqualTo(EffectSessionFingerprint(resumedSession)));
            string[] finalTokens =
                { resumedSession.Candidates[1].Token };
            var resumedCommand = new SelectLifeCardsCommand(
                resumedSession.Id, finalTokens);
            long resumeRevision = state.Revision;
            int processedBefore = state.ProcessedActionIds.Count;

            boundEffectPresenter.SelectLifeCards(finalTokens);
            FlushClientCommandAndHostOutput(CurrentClientId());

            Assert.That(state.Revision, Is.EqualTo(resumeRevision + 1));
            Assert.That(state.ProcessedActionIds,
                Has.Count.EqualTo(processedBefore + 1));
            string resumeActionId = state.ProcessedActionIds.Last();
            SubmitClientExpectReject(resumedCommand, resumeActionId,
                resumeRevision, RejectReason.DuplicateAction);
            Assert.That(state.ProcessedActionIds,
                Has.Count.EqualTo(processedBefore + 1),
                "The resumed Impact reduction must apply exactly once.");

            CollectionAssert.AreEqual(new[] { 1 },
                RevealedLifeOriginalIndices(0));
            AssertPresenterAtLatestClientRevision();
        }

        [UnityTest]
        public IEnumerator AllowedInjectedSocketSeamCompletesFaultedLanMatch()
        {
            yield return SceneManager.LoadSceneAsync(
                "UA Network Bootstrap", LoadSceneMode.Single);
            Type runtimeOwnerType = Type.GetType(
                "UANetworkBootstrapRuntimeOwner, Assembly-CSharp");
            foreach (UnityEngine.Object staleOwner in
                UnityEngine.Object.FindObjectsByType(runtimeOwnerType,
                    FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(
                    ((Component)staleOwner).gameObject);
            EvaRedDeckDefinition deck = CreateAcceptanceDeck();
            state = MatchSetupEngine.Create(
                "ua-lan-full-acceptance", deck, deck, Seed);
            BuildProductionPeerSeam(deck);
            yield return CompleteRoomHandshake();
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
            int playerOneHandBeforeDraw = state.Player(1).Hand.Count;
            SubmitHost(new AdvancePhaseCommand(), "p0-end-turn");
            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(1)));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
            Assert.That(state.Player(1).Hand,
                Has.Count.EqualTo(playerOneHandBeforeDraw + 1));
            Assert.That(state.PendingDecision, Is.Not.Null);
            Assert.That(state.PendingDecision.Kind,
                Is.EqualTo(DecisionKind.ExtraDraw));
            Assert.That(state.PendingDecision.Player,
                Is.EqualTo(new PlayerId(1)));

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

            yield return DisconnectAndReconnect();
            Assert.That(recoverySnapshot, Is.Not.Null);
            Assert.That(recoverySnapshot.Revision,
                Is.EqualTo(paidRevision));
            Assert.That(SnapshotPrivacyScanner.Scan(recoverySnapshot, state,
                new PlayerId(1)), Is.Empty);

            SubmitClient(new AdvancePhaseCommand(), "p1-main-to-attack");
            SubmitClient(new AdvancePhaseCommand(), "p1-skip-attack");
            int playerZeroHandBeforeDraw = state.Player(0).Hand.Count;
            SubmitClient(new AdvancePhaseCommand(), "p1-end-turn");
            Assert.That(state.ActivePlayer, Is.EqualTo(new PlayerId(0)));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Draw));
            Assert.That(state.Player(0).Hand,
                Has.Count.EqualTo(playerZeroHandBeforeDraw + 1));
            Assert.That(state.PendingDecision, Is.Not.Null);
            Assert.That(state.PendingDecision.Kind,
                Is.EqualTo(DecisionKind.ExtraDraw));
            Assert.That(state.PendingDecision.Player,
                Is.EqualTo(new PlayerId(0)));
            SubmitHost(new DecideExtraDrawCommand(false),
                "p0-second-no-draw");
            SubmitHost(new MoveCardsCommand(new[]
            {
                new MoveSelection(damageOneId, CardZone.FrontLine)
            }), "p0-real-move");
            SubmitHost(new AdvancePhaseCommand(), "p0-second-main");
            SubmitHost(new AdvancePhaseCommand(), "p0-second-attack");

            SubmitHost(new DeclareAttackCommand(raidId), "impact-attack");
            SelectInitialLifeThroughHost("impact-reserve-life");
            SubmitClient(new BeginBlockSelectionCommand(),
                "begin-nullify-block");
            SubmitClient(new DeclareBlockCommand(blockerId), "nullify-block");
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(7),
                "Nullify Impact must suppress Impact life damage.");

            SubmitHost(new DeclareAttackCommand(damageSevenId),
                "multi-life-attack");
            PassBlockThroughClientUi("multi-life-pass");
            Assert.That(latestClientSnapshot.PendingEffectSession.Candidates,
                Has.Count.EqualTo(7));
            ConfirmRevealedLifeThroughLan(1, "resolve-final");
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            Assert.That(state.Player(1).Life, Has.Count.EqualTo(1),
                "Final must add one life before the finishing attack.");

            SubmitHost(new DeclareAttackCommand(damageOneId),
                "finishing-attack");
            PassBlockThroughClientUi("finishing-pass");
            ConfirmRevealedLifeThroughLan(1, "finishing-life");

            Assert.That(state.Outcome,
                Is.EqualTo(MatchOutcome.PlayerZeroWon));
            Assert.That(latestHostSnapshot.Revision,
                Is.EqualTo(state.Revision));
            Assert.That(latestClientSnapshot.Revision,
                Is.EqualTo(state.Revision));
            Assert.That(SnapshotPrivacyScanner.Scan(latestClientSnapshot,
                state, new PlayerId(1)), Is.Empty);
            Assert.That(clientChannel.DeliveredSnapshotJson,
                Does.Not.Contain(reconnectToken),
                "Reconnect credentials may travel on reconnect wire but " +
                "must never enter viewer snapshots.");
            Assert.That(clientChannel.ClientObservableLog,
                Does.Not.Contain(reconnectToken),
                "The client-observable log must not record raw credentials.");

            long finalRevision = state.Revision;
            hostRoom.Dispose();
            hostRoom = null;
            FlushHostOutput(ReconnectedClientId);
            Assert.That(clientRoom.Coordinator.IsMatchEndedSafely, Is.True);
            Assert.That(clientRoom.Coordinator.ConnectionStatus,
                Does.Contain("Host ended the match"));
            Assert.That(clientRoom.Coordinator.ConnectionStatus,
                Does.Not.Contain("迁移"));
            Assert.That(input.InputEnabled, Is.False);
            Assert.That(state.Revision, Is.EqualTo(finalRevision));
        }

        [UnityTest]
        public IEnumerator RealNgoHostDropDuringMatchEndsClientWithoutMigration()
        {
            yield return SceneManager.LoadSceneAsync(
                "UA Network Bootstrap", LoadSceneMode.Single);
            Type runtimeOwnerType = Type.GetType(
                "UANetworkBootstrapRuntimeOwner, Assembly-CSharp");
            foreach (UnityEngine.Object staleOwner in
                UnityEngine.Object.FindObjectsByType(runtimeOwnerType,
                    FindObjectsInactive.Include, FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(
                    ((Component)staleOwner).gameObject);

            EvaRedDeckDefinition deck = CreateAcceptanceDeck();
            state = MatchSetupEngine.Create(
                "ua-real-ngo-host-drop", deck, deck, 4);
            BuildProductionPeerSeam(deck);
            yield return CompleteRoomHandshake();
            Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));

            long revisionBeforeDrop = state.Revision;
            hostManager.Shutdown();
            float disconnectDeadline = Time.realtimeSinceStartup + 5f;
            while (!clientRoom.Coordinator.IsMatchPaused &&
                Time.realtimeSinceStartup < disconnectDeadline)
                yield return null;
            Assert.That(clientRoom.Coordinator.IsMatchPaused, Is.True);

            clock.Advance(TimeSpan.FromSeconds(31));
            clientRoom.Tick();
            Assert.That(clientRoom.Coordinator.IsMatchEndedSafely, Is.True);
            Assert.That(clientRoom.Coordinator.Submit(
                new MatchCommandEnvelope(state.MatchId,
                    "post-host-drop", revisionBeforeDrop,
                    new DecideMulliganCommand(false))), Is.False,
                "A safely-ended client must reject further input.");
            Assert.That(clientRoom.Coordinator.ConnectionStatus,
                Does.Contain("Host").And.Contain("match ended"));
            Assert.That(clientRoom.Coordinator.ConnectionStatus,
                Does.Not.Contain("迁移"));
            Assert.That(state.Revision, Is.EqualTo(revisionBeforeDrop));
        }

        [Test]
        public void ProductionEvaDeckSeedFourFixesDocumentedDemoCards()
        {
            EvaRedDeckDefinition deck = LoadProductionDeck();
            Assert.That(deck.CardIds, Has.Count.EqualTo(50));
            Assert.That(deck.CardIds.Distinct().Count(), Is.EqualTo(14));
            MatchState production = MatchSetupEngine.Create(
                "ua-production-seed-4", deck, deck, 4);
            Assert.That(MatchSetupEngine.DecideMulligan(production,
                new PlayerId(0), false).Accepted, Is.True);
            Assert.That(MatchSetupEngine.DecideMulligan(production,
                new PlayerId(1), false).Accepted, Is.True);

            Assert.That(production.Player(0).Hand.Select(card =>
                    card.DefinitionId), Does.Contain("UAPR/EVA-1-079UR"));
            Assert.That(production.Player(0).Hand.Select(card =>
                    card.DefinitionId), Does.Contain("UA44BT/EVA-1-074U"));
            Assert.That(production.Player(1).Hand.Select(card =>
                    card.DefinitionId), Does.Contain("UA44BT/EVA-1-071R"));
            Assert.That(production.Player(1).Life.Select(card =>
                    card.DefinitionId), Does.Contain("UA44BT/EVA-1-100U"));
        }

        private EvaRedDeckDefinition LoadProductionDeck()
        {
            Type databaseType = Type.GetType(
                "UACardDatabase, Assembly-CSharp", true);
            Component database = (Component)databaseType.GetProperty(
                    "Instance", BindingFlags.Public | BindingFlags.Static)
                .GetValue(null);
            if (database == null)
            {
                GameObject databaseObject = Track(new GameObject(
                    "acceptance-production-card-database"));
                database = databaseObject.AddComponent(databaseType);
            }
            string path = Path.Combine(Application.dataPath, "Decks", "UA",
                "Eva Red.json");
            var json = new TextAsset(File.ReadAllText(path));
            Type loader = Type.GetType(
                "FYP.UA.Network.Adapters.EvaRedDeckLoader, Assembly-CSharp",
                true);
            return (EvaRedDeckDefinition)loader.GetMethod("Load",
                    BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, new object[] { json, database });
        }

        private void BuildProductionPeerSeam(EvaRedDeckDefinition deck)
        {
            // Keep the scripted 30-card gameplay state and seed positions;
            // the room protocol independently requires a full 50-card submission.
            EvaRedDeckDefinition roomDeck = EvaRedDeckCanonicalizer.Create(
                deck.CardIds.Concat(Enumerable.Repeat(deck.CardIds[0],
                    50 - deck.CardIds.Count)), deck.Catalog);
            GameObject hostObject = Track(new GameObject("acceptance-host"));
            hostManager =
                hostObject.AddComponent<NetworkManager>();
            UnityTransport hostUnity =
                hostObject.AddComponent<UnityTransport>();
            hostManager.NetworkConfig = new NetworkConfig();
            GameObject clientObject = Track(new GameObject("acceptance-client"));
            clientManager =
                clientObject.AddComponent<NetworkManager>();
            UnityTransport clientUnity =
                clientObject.AddComponent<UnityTransport>();
            clientManager.NetworkConfig = new NetworkConfig();
            hostChannel = new DelayedNamedMessageChannel(clock);
            clientChannel = new DelayedNamedMessageChannel(clock);
            hostService = UALanConnectionService.CreateWithInjectedChannel(
                hostManager, hostChannel);
            clientService = UALanConnectionService.CreateWithInjectedChannel(
                clientManager, clientChannel);
            hostRoom = new UANetworkRoomSession(hostService, roomDeck,
                ids => ids.SequenceEqual(roomDeck.CardIds) ? roomDeck : null,
                (host, client) => state, () => new UAReconnectService(clock));
            clientRoom = new UANetworkRoomSession(clientService, roomDeck,
                ids => null, (host, client) => null, () => new UAReconnectService(clock));
        }

        private IEnumerator CompleteRoomHandshake()
        {
            ((IUANetworkTransport)hostService).ClientConnected += id =>
                observedHostConnections.Add(id);
            Assert.That(hostRoom.StartHost(18123), Is.True);
            Assert.That(clientRoom.StartClient("127.0.0.1", 18123), Is.True);
            clientRoom.Coordinator.RecoverySnapshotReceived += snapshot =>
                recoverySnapshot = snapshot;
            clientRoom.Coordinator.CommandRejected += reason =>
                clientRejections.Add(reason);

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((!clientManager.IsConnectedClient ||
                    hostManager.ConnectedClientsIds.Count < 2) &&
                Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(clientManager.IsConnectedClient, Is.True,
                "Real NGO Client did not connect to localhost Host.");
            Assert.That(hostManager.ConnectedClientsIds,
                Does.Contain(FirstClientId));
            yield return null;
            Assert.That(observedHostConnections,
                Does.Contain(FirstClientId),
                "NGO connected the peer but the production transport seam " +
                "did not publish its callback.");
            FlushConcurrentJoinMessages();
            reconnectToken = clientChannel.LastReconnectToken;
            Assert.That(reconnectToken, Has.Length.EqualTo(32));
            Assert.That(clientRoom.IsConnected, Is.True,
                $"Client room did not observe the connection: {clientRoom.Status}");
            FlushHostOutput(FirstClientId);
            Assert.That(clientRoom.SetReady(), Is.True);
            FlushClientOnly(FirstClientId, "client ready");
            int lastBattleLoadFrame = -1;
            void TrackBattleLoad(Scene loaded, LoadSceneMode _)
            {
                if (loaded.name == UANetworkRoomSession.BattleSceneName)
                    lastBattleLoadFrame = Time.frameCount;
            }
            SceneManager.sceneLoaded += TrackBattleLoad;
            Assert.That(hostRoom.SetReady(), Is.True);
            FlushHostOutput(FirstClientId);
            float sceneDeadline = Time.realtimeSinceStartup + 8f;
            while ((lastBattleLoadFrame < 0 ||
                    Time.frameCount - lastBattleLoadFrame < 60) &&
                Time.realtimeSinceStartup < sceneDeadline)
                yield return null;
            SceneManager.sceneLoaded -= TrackBattleLoad;
            Assert.That(SceneManager.GetActiveScene().name,
                Is.EqualTo(UANetworkRoomSession.BattleSceneName));
            Assert.That(lastBattleLoadFrame, Is.GreaterThanOrEqualTo(0));
            Assert.That(hostRoom.Coordinator, Is.Not.Null);
            Assert.That(clientRoom.Coordinator, Is.Not.Null);
        }

        private void BindClientRuntimeOwnerAndPublish()
        {
            UABattlePresenter presenter = UnityEngine.Object
                .FindFirstObjectByType<UABattlePresenter>();
            UAInputCommandAdapter input = UnityEngine.Object
                .FindFirstObjectByType<UAInputCommandAdapter>();
            UAEffectSessionPresenter effect = UnityEngine.Object
                .FindFirstObjectByType<UAEffectSessionPresenter>();
            UAInMemoryMatchHost inMemory = UnityEngine.Object
                .FindFirstObjectByType<UAInMemoryMatchHost>();
            battleBinding = new UANetworkBattleBinding(
                clientRoom.Coordinator, new PlayerId(1), presenter, input,
                effect, inMemory, _ => { });
            boundPresenter = presenter;
            boundInput = input;
            boundEffectPresenter = effect;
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

        private void PassBlockThroughClientUi(string stage)
        {
            SelectInitialLifeThroughHost(stage + "-reserve-life");
            UAYesNoConfirmationDialog dialog =
                (UAYesNoConfirmationDialog)typeof(UABattlePresenter).GetField(
                    "blockDecisionDialog", BindingFlags.Instance |
                    BindingFlags.NonPublic).GetValue(boundPresenter);
            int localSeat = (int)typeof(UABattlePresenter).GetField(
                    "localPlayerSeat", BindingFlags.Instance |
                    BindingFlags.NonPublic).GetValue(boundPresenter);
            Assert.That(latestClientSnapshot.Phase,
                Is.EqualTo(UAPhase.Attack), stage);
            if (latestClientSnapshot.AttackStep !=
                AttackStep.AwaitingBlockDecision)
            {
                if (latestClientSnapshot.PendingAttack == null)
                {
                    Assert.That(latestClientSnapshot.AttackStep,
                        Is.EqualTo(AttackStep.None),
                        $"{stage}: completed attacks must be cleaned up.");
                }
                else
                {
                    Assert.That(latestClientSnapshot.AttackStep,
                        Is.EqualTo(AttackStep.TriggerCheck).Or.EqualTo(
                            AttackStep.AttackEnd),
                        $"{stage}: pending attacks must remain in a " +
                        "post-block resolution step.");
                }
                Assert.That(dialog == null || !dialog.gameObject.activeSelf,
                    Is.True, stage);
                return;
            }
            Assert.That(dialog, Is.Not.Null, stage);
            Assert.That(dialog.gameObject.activeSelf, Is.True,
                $"{stage}: snapshot phase={latestClientSnapshot?.Phase}, " +
                $"step={latestClientSnapshot?.AttackStep}, defender=" +
                $"{latestClientSnapshot?.PendingAttack?.DefendingPlayer.Value}, " +
                $"boundSeat={localSeat}, active={boundPresenter.isActiveAndEnabled}");
            Button noButton = (Button)typeof(UAYesNoConfirmationDialog)
                .GetField("noButton", BindingFlags.Instance |
                    BindingFlags.NonPublic).GetValue(dialog);
            Assert.That(noButton, Is.Not.Null, stage);
            long before = state.Revision;
            noButton.onClick.Invoke();
            FlushClientCommandAndHostOutput(CurrentClientId());
            Assert.That(state.Revision, Is.EqualTo(before + 1), stage);
        }

        private void SelectInitialLifeThroughHost(string stage)
        {
            Assert.That(latestHostSnapshot.AttackStep,
                Is.EqualTo(AttackStep.SelectingInitialLife), stage);
            EffectSessionSnapshot session =
                latestHostSnapshot.PendingEffectSession;
            Assert.That(session, Is.Not.Null, stage);
            string[] tokens = session.Candidates
                .Take(session.MaximumSelections)
                .Select(candidate => candidate.Token).ToArray();
            Assert.That(tokens, Has.Length.EqualTo(
                latestHostSnapshot.PendingAttack.DirectHitTargetCount), stage);
            SubmitHost(new SelectLifeCardsCommand(session.Id, tokens), stage);
        }

        private void SelectLifeThroughHost(int[] candidateIndices,
            string stage)
        {
            Assert.That(latestHostSnapshot.PendingEffectSession,
                Is.Not.Null, stage);
            EffectSessionSnapshot session =
                latestHostSnapshot.PendingEffectSession;
            string[] tokens = candidateIndices.Select(index =>
                session.Candidates[index].Token).ToArray();
            SubmitHost(new SelectLifeCardsCommand(session.Id, tokens), stage);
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

        private IEnumerator DisconnectAndReconnect()
        {
            hostManager.DisconnectClient(FirstClientId);
            float disconnectedDeadline = Time.realtimeSinceStartup + 5f;
            while ((!hostRoom.Coordinator.IsMatchPaused ||
                    !clientRoom.Coordinator.IsMatchPaused) &&
                Time.realtimeSinceStartup < disconnectedDeadline)
                yield return null;
            Assert.That(hostRoom.Coordinator.IsMatchPaused, Is.True);
            Assert.That(clientRoom.Coordinator.IsMatchPaused, Is.True);
            float reconnectedDeadline = Time.realtimeSinceStartup + 8f;
            while ((!clientManager.IsConnectedClient ||
                    !hostManager.ConnectedClientsIds.Contains(
                        ReconnectedClientId) ||
                    !observedHostConnections.Contains(ReconnectedClientId)) &&
                Time.realtimeSinceStartup < reconnectedDeadline)
                yield return null;
            Assert.That(clientManager.IsConnectedClient, Is.True,
                "Real NGO Client did not restart and reconnect.");
            Assert.That(hostManager.ConnectedClientsIds,
                Does.Contain(ReconnectedClientId));
            Assert.That(observedHostConnections,
                Does.Contain(ReconnectedClientId));
            FlushClientOnly(ReconnectedClientId, "reconnect request");
            FlushHostOutput(ReconnectedClientId);
            Assert.That(hostRoom.Coordinator.IsMatchPaused, Is.False,
                "Host status: " + hostRoom.Coordinator.ConnectionStatus);
            Assert.That(clientRoom.Coordinator.IsMatchPaused, Is.False,
                "Client status: " + clientRoom.Coordinator.ConnectionStatus);
            Assert.That(clientRoom.Coordinator.ConnectionStatus,
                Does.Contain("Reconnected"));
        }

        private void FlushClientCommandAndHostOutput(ulong clientId)
        {
            FlushClientOnly(clientId, "match command");
            FlushHostOutput(clientId);
        }

        private void FlushConcurrentJoinMessages()
        {
            Assert.That(hostChannel.HasPending, Is.True);
            Assert.That(clientChannel.HasPending, Is.True);
            Assert.That(hostChannel.DeliverDue(clientChannel, FirstClientId,
                HostClientId), Is.Zero);
            Assert.That(clientChannel.DeliverDue(hostChannel, HostClientId,
                FirstClientId), Is.Zero);
            clock.Advance(TimeSpan.FromMilliseconds(500));
            Assert.That(hostChannel.DeliverDue(clientChannel, FirstClientId,
                HostClientId), Is.GreaterThan(0));
            Assert.That(clientChannel.DeliverDue(hostChannel, HostClientId,
                FirstClientId), Is.GreaterThan(0));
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

        private IEnumerator StartAttackAcceptanceBattle(int attackerSeat,
            int attackerImpact, int attackerDamage)
        {
            yield return SceneManager.LoadSceneAsync(
                "UA Network Bootstrap", LoadSceneMode.Single);
            Type runtimeOwnerType = Type.GetType(
                "UANetworkBootstrapRuntimeOwner, Assembly-CSharp");
            foreach (UnityEngine.Object staleOwner in
                UnityEngine.Object.FindObjectsByType(runtimeOwnerType,
                    FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                UnityEngine.Object.DestroyImmediate(
                    ((Component)staleOwner).gameObject);
            }

            CardDefinition attacker = AttackDefinition(
                "ACCEPT/APPROVED-ATTACKER", attackerImpact,
                attackerDamage);
            CardDefinition blocker = Definition(
                "ACCEPT/APPROVED-BLOCKER", 1000);
            CardDefinition warmup = Definition(
                "ACCEPT/WARMUP-DAMAGE-THREE", 4000,
                keywords: new[] { Keyword.Damage }, damage: 3);
            CardDefinition seatZero = attackerSeat == 0 ? attacker : blocker;
            CardDefinition seatOne = attackerSeat == 1 ? attacker : blocker;
            EvaRedDeckDefinition deck = CreateAttackAcceptanceDeck(
                seatZero, seatOne, warmup);
            state = MatchSetupEngine.Create(
                $"ua-approved-attack-{attackerImpact}-{attackerDamage}",
                deck, deck, Seed);
            int defenderSeat = 1 - attackerSeat;

            BuildProductionPeerSeam(deck);
            yield return CompleteRoomHandshake();
            BindClientRuntimeOwnerAndPublish();
            SetField(boundInput, "localCardTypeResolver",
                new DeckCardTypeResolver(deck));

            SubmitHost(new DecideMulliganCommand(false),
                "approved-p0-mulligan");
            SubmitClient(new DecideMulliganCommand(false),
                "approved-p1-mulligan");
            acceptanceAttackerId = HandId(attackerSeat, attacker.CardId);
            acceptanceBlockerId = HandId(defenderSeat, blocker.CardId);
            string warmupAttackerId = HandId(attackerSeat, warmup.CardId);

            if (attackerSeat == 0)
            {
                SubmitHost(new DecideExtraDrawCommand(false),
                    "approved-p0-no-draw");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-to-main");
                SubmitHost(new PlayCharacterCommand(warmupAttackerId,
                    CardZone.FrontLine), "approved-p0-warmup-attacker");
                SubmitHost(new PlayCharacterCommand(acceptanceAttackerId,
                    CardZone.FrontLine), "approved-p0-attacker");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-to-attack");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-skip-attack");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-end");

                SubmitClient(new DecideExtraDrawCommand(false),
                    "approved-p1-no-draw");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-to-main");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-to-attack");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-skip-attack");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-end");

                SubmitHost(new DecideExtraDrawCommand(false),
                    "approved-p0-second-no-draw");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-second-to-main");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-second-to-attack");
                yield return DealThreeLifeThroughLan(0, warmupAttackerId);
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-warmup-to-end");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-warmup-end");

                SubmitClient(new DecideExtraDrawCommand(false),
                    "approved-p1-second-no-draw");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-second-to-main");
                SubmitClient(new PlayCharacterCommand(acceptanceBlockerId,
                    CardZone.FrontLine), "approved-p1-blocker");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-second-to-attack");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-second-skip-attack");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-second-end");

                SubmitHost(new DecideExtraDrawCommand(false),
                    "approved-p0-third-no-draw");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-third-to-main");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-third-to-attack");
            }
            else
            {
                SubmitHost(new DecideExtraDrawCommand(false),
                    "approved-p0-no-draw");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-to-main");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-to-attack");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-skip-attack");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-end");

                SubmitClient(new DecideExtraDrawCommand(false),
                    "approved-p1-no-draw");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-to-main");
                SubmitClient(new PlayCharacterCommand(warmupAttackerId,
                    CardZone.FrontLine), "approved-p1-warmup-attacker");
                SubmitClient(new PlayCharacterCommand(acceptanceAttackerId,
                    CardZone.FrontLine), "approved-p1-attacker");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-to-attack");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-skip-attack");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-end");

                SubmitHost(new DecideExtraDrawCommand(false),
                    "approved-p0-second-no-draw");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-second-to-main");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-second-to-attack");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-second-skip-attack");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-second-end");

                SubmitClient(new DecideExtraDrawCommand(false),
                    "approved-p1-second-no-draw");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-second-to-main");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-second-to-attack");
                yield return DealThreeLifeThroughLan(1, warmupAttackerId);
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-warmup-to-end");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-warmup-end");

                SubmitHost(new DecideExtraDrawCommand(false),
                    "approved-p0-third-no-draw");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-third-to-main");
                SubmitHost(new PlayCharacterCommand(acceptanceBlockerId,
                    CardZone.FrontLine), "approved-p0-blocker");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-third-to-attack");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-third-skip-attack");
                SubmitHost(new AdvancePhaseCommand(),
                    "approved-p0-third-end");

                SubmitClient(new DecideExtraDrawCommand(false),
                    "approved-p1-third-no-draw");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-third-to-main");
                SubmitClient(new AdvancePhaseCommand(),
                    "approved-p1-third-to-attack");
            }

            acceptanceDefenderLifeIds = state.Player(defenderSeat).Life
                .Select(card => card.TopInstanceId).ToArray();

            Assert.That(state.ActivePlayer,
                Is.EqualTo(new PlayerId(attackerSeat)));
            Assert.That(state.Phase, Is.EqualTo(UAPhase.Attack));
            Assert.That(state.AttackStep, Is.EqualTo(AttackStep.None));
            Assert.That(state.Player(defenderSeat).Life,
                Has.Count.EqualTo(4));
        }

        private void AssertOpaqueLifeReservation(int defenderSeat,
            params int[] originalIndices)
        {
            Assert.That(latestHostSnapshot.Revision,
                Is.EqualTo(state.Revision));
            Assert.That(latestClientSnapshot.Revision,
                Is.EqualTo(state.Revision));
            string[] hostPositions = originalIndices.Select(index =>
                latestHostSnapshot.Players[defenderSeat]
                    .Life.Cards[index].BackToken).ToArray();
            string[] clientPositions = originalIndices.Select(index =>
                latestClientSnapshot.Players[defenderSeat]
                    .Life.Cards[index].BackToken).ToArray();
            Assert.That(latestHostSnapshot.PendingAttack
                    .ReservedLifeBackTokens,
                Is.EqualTo(hostPositions));
            Assert.That(latestClientSnapshot.PendingAttack
                    .ReservedLifeBackTokens,
                Is.EqualTo(clientPositions));
            Assert.That(hostPositions, Is.EqualTo(clientPositions));

            AssertSnapshotHidesReservedLife(latestHostSnapshot,
                new PlayerId(0), defenderSeat, originalIndices);
            AssertSnapshotHidesReservedLife(latestClientSnapshot,
                new PlayerId(1), defenderSeat, originalIndices);
            AssertPresenterAtLatestClientRevision();
        }

        private void AssertSnapshotHidesReservedLife(PlayerSnapshot snapshot,
            PlayerId viewer, int defenderSeat, IEnumerable<int> indices)
        {
            string json = Encoding.UTF8.GetString(
                NetworkDtoMapper.SerializeSnapshot(snapshot, viewer,
                    Array.Empty<MatchEvent>()));
            foreach (int index in indices)
            {
                CardSnapshot opaque =
                    snapshot.Players[defenderSeat].Life.Cards[index];
                Assert.That(opaque.InstanceId, Is.Null);
                Assert.That(opaque.DefinitionId, Is.Null);
                Assert.That(json, Does.Not.Contain(
                    acceptanceDefenderLifeIds[index]));
            }
            Assert.That(SnapshotPrivacyScanner.Scan(snapshot, state, viewer),
                Is.Empty);
        }

        private void AssertRecoveryPreservesOpaqueLifeReservation(
            int defenderSeat, params int[] originalIndices)
        {
            Assert.That(recoverySnapshot, Is.Not.Null);
            Assert.That(recoverySnapshot.Revision, Is.EqualTo(state.Revision));
            string[] positions = originalIndices.Select(index =>
                recoverySnapshot.Players[defenderSeat]
                    .Life.Cards[index].BackToken).ToArray();
            Assert.That(recoverySnapshot.PendingAttack.ReservedLifeBackTokens,
                Is.EqualTo(positions));
            AssertSnapshotHidesReservedLife(recoverySnapshot,
                new PlayerId(1), defenderSeat, originalIndices);
            AssertPresenterAtLatestClientRevision();
        }

        private void AssertPresenterAtLatestClientRevision()
        {
            FieldInfo latest = typeof(UABattlePresenter).GetField(
                "latestAcceptedSnapshot", BindingFlags.Instance |
                BindingFlags.NonPublic);
            Assert.That(latest, Is.Not.Null);
            PlayerSnapshot presented =
                (PlayerSnapshot)latest.GetValue(boundPresenter);
            Assert.That(presented, Is.Not.Null);
            Assert.That(presented.Revision,
                Is.EqualTo(latestClientSnapshot.Revision));
        }

        private UAYesNoConfirmationDialog BlockDecisionDialog()
        {
            UAYesNoConfirmationDialog dialog =
                (UAYesNoConfirmationDialog)typeof(UABattlePresenter).GetField(
                    "blockDecisionDialog", BindingFlags.Instance |
                    BindingFlags.NonPublic).GetValue(boundPresenter);
            Assert.That(dialog, Is.Not.Null);
            return dialog;
        }

        private GameObject PresentedCardVisual(string instanceId)
        {
            FieldInfo field = typeof(UABattlePresenter).GetField(
                "visuals", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            var visuals = (Dictionary<string, GameObject>)field.GetValue(
                boundPresenter);
            Assert.That(visuals.TryGetValue("instance:" + instanceId,
                out GameObject visual), Is.True);
            Assert.That(visual, Is.Not.Null);
            return visual;
        }

        private EffectSessionSnapshot BoundEffectSession()
        {
            FieldInfo field = typeof(UAEffectSessionPresenter).GetField(
                "currentSession", BindingFlags.Instance |
                BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (EffectSessionSnapshot)field.GetValue(
                boundEffectPresenter);
        }

        private static object[] EffectSessionFingerprint(
            EffectSessionSnapshot session)
        {
            Assert.That(session, Is.Not.Null);
            var fingerprint = new List<object>
            {
                session.Id,
                session.Owner,
                session.RuleId,
                session.Step,
                session.StepId,
                session.ChoiceKind,
                session.MinimumSelections,
                session.MaximumSelections,
                session.IsOptional,
                session.SourceInstanceId,
                session.DeadlineUtcTicks,
                session.Candidates.Count
            };
            foreach (EffectSessionCandidateSnapshot candidate in
                session.Candidates)
            {
                fingerprint.Add(candidate.Token);
                fingerprint.Add(candidate.DefinitionId);
                fingerprint.Add(candidate.DisplayText);
            }
            return fingerprint.ToArray();
        }

        private int[] RevealedLifeOriginalIndices(int defenderSeat)
        {
            HashSet<string> revealed = state.Player(defenderSeat).RevealedLife
                .Select(card => card.TopInstanceId).ToHashSet(
                    StringComparer.Ordinal);
            return acceptanceDefenderLifeIds.Select((id, index) =>
                    (id, index))
                .Where(item => revealed.Contains(item.id))
                .Select(item => item.index)
                .ToArray();
        }

        private IEnumerator WaitForBoundAnimations()
        {
            UACombatAnimationController controller = boundPresenter
                .GetComponent<UACombatAnimationController>();
            float deadline = Time.realtimeSinceStartup + 20f;
            while (controller.IsPlaying && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(controller.IsPlaying, Is.False,
                "The authoritative Effect Panel must wait for queued animations.");
        }

        private IEnumerator DealThreeLifeThroughLan(int attackerSeat,
            string attackerInstanceId)
        {
            int defenderSeat = 1 - attackerSeat;
            string[] selectedLifeIds = state.Player(defenderSeat).Life
                .Take(3).Select(card => card.TopInstanceId).ToArray();
            if (attackerSeat == 0)
            {
                SubmitHost(new DeclareAttackCommand(attackerInstanceId),
                    "approved-p0-warmup-damage-three");
                SelectLifeThroughHost(new[] { 0, 1, 2 },
                    "approved-p0-warmup-life");
            }
            else
            {
                long attackRevision = state.Revision;
                boundInput.RequestAttack(attackerInstanceId);
                FlushClientCommandAndHostOutput(CurrentClientId());
                Assert.That(state.Revision, Is.EqualTo(attackRevision + 1));
                EffectSessionSnapshot session =
                    latestClientSnapshot.PendingEffectSession;
                string[] tokens = session.Candidates.Take(3)
                    .Select(candidate => candidate.Token).ToArray();
                long selectionRevision = state.Revision;
                yield return WaitForBoundAnimations();
                boundEffectPresenter.SelectLifeCards(tokens);
                FlushClientCommandAndHostOutput(CurrentClientId());
                Assert.That(state.Revision,
                    Is.EqualTo(selectionRevision + 1));
            }
            Assert.That(state.Player(defenderSeat).Life,
                Has.Count.EqualTo(4));
            ConfirmRevealedLifeThroughLan(defenderSeat, "approved-warmup-life");
            CollectionAssert.IsSubsetOf(selectedLifeIds,
                state.Player(defenderSeat).Outside.Select(card =>
                    card.TopInstanceId));
        }

        private void ConfirmRevealedLifeThroughLan(int defenderSeat, string actionPrefix)
        {
            int index = 0;
            while (state.Player(defenderSeat).RevealedLife.Count > 0)
            {
                EffectSessionSnapshot choose = (defenderSeat == 0
                    ? latestHostSnapshot : latestClientSnapshot).PendingEffectSession;
                Assert.That(choose.ChoiceKind, Is.EqualTo(EffectChoiceKind.Cards));
                EffectSessionCandidateSnapshot card = choose.Candidates
                    .FirstOrDefault(candidate => candidate.DefinitionId == "ACCEPT/FINAL")
                    ?? choose.Candidates[0];
                var select = new ChooseCardsCommand(choose.Id, new[] { card.Token });
                string actionId = actionPrefix + "-" + index++;
                if (defenderSeat == 0) SubmitHost(select, actionId + "-choose");
                else SubmitClient(select, actionId + "-choose");
                EffectSessionSnapshot confirm = (defenderSeat == 0
                    ? latestHostSnapshot : latestClientSnapshot).PendingEffectSession;
                Assert.That(confirm.ChoiceKind, Is.EqualTo(EffectChoiceKind.Option));
                var activate = new ChooseOptionCommand(confirm.Id,
                    confirm.Candidates.Single().Token);
                if (defenderSeat == 0) SubmitHost(activate, actionId + "-confirm");
                else SubmitClient(activate, actionId + "-confirm");
                if (state.Player(defenderSeat).RevealedLife.Count > 0)
                    Assert.That(state.Outcome, Is.EqualTo(MatchOutcome.InProgress));
            }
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

        private static EvaRedDeckDefinition CreateAttackAcceptanceDeck(
            CardDefinition seatZeroHandCard,
            CardDefinition seatOneHandCard,
            CardDefinition warmupAttacker)
        {
            var catalog = new Dictionary<string, CardDefinition>();
            string[] ids = new string[30];
            for (int index = 0; index < ids.Length; index++)
            {
                string id = $"ACCEPT/OPAQUE-LIFE-{index:00}";
                var definition = new CardDefinition(id, CardType.Character,
                    1000, 0, EnergyRequirement.None,
                    EnergyRequirement.None, "-", "-", TriggerKind.None,
                    string.Empty, name: id);
                catalog.Add(id, definition);
                ids[index] = id;
            }
            catalog.Add(seatZeroHandCard.CardId, seatZeroHandCard);
            catalog.Add(seatOneHandCard.CardId, seatOneHandCard);
            catalog.Add(warmupAttacker.CardId, warmupAttacker);
            ids[8] = seatZeroHandCard.CardId;
            ids[0] = seatOneHandCard.CardId;
            ids[1] = warmupAttacker.CardId;
            ids[15] = warmupAttacker.CardId;
            return EvaRedDeckCanonicalizer.Create(ids, catalog);
        }

        private static CardDefinition AttackDefinition(string id, int impact,
            int damage)
        {
            var keywords = new List<Keyword> { Keyword.Impact };
            int directDamage = 0;
            if (damage > 1)
            {
                keywords.Add(Keyword.Damage);
                directDamage = damage;
            }
            return Definition(id, 4000, keywords: keywords,
                impact: impact, damage: directDamage);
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

        private sealed class DeckCardTypeResolver : IUALocalCardTypeResolver
        {
            private readonly IReadOnlyDictionary<string, CardDefinition>
                catalog;

            public DeckCardTypeResolver(EvaRedDeckDefinition deck)
            {
                catalog = deck?.Catalog ??
                    throw new ArgumentNullException(nameof(deck));
            }

            public CardType ResolveCardType(string definitionId) =>
                catalog.TryGetValue(definitionId ?? string.Empty,
                    out CardDefinition definition)
                    ? definition.CardType
                    : CardType.Unknown;
        }

        private sealed class DeterministicClock : IUAReconnectClock
        {
            public TimeSpan Now { get; private set; }
            public DateTimeOffset UtcNow =>
                new DateTimeOffset(2026, 8, 13, 0, 0, 0,
                    TimeSpan.Zero) + Now;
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
            public string ClientObservableLog { get; private set; } =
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
                    ClientObservableLog += "snapshot received\n";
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
                    ClientObservableLog += "reconnect credential received\n";
                    LastReconnectToken = reconnect.Token;
                }
                else
                {
                    ClientObservableLog += name + " received\n";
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
