using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using FYP.CardContent;
using FYP.UA.MatchCore;
using FYP.UA.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace FYP.UA.Networking.Tests
{
    public sealed class ParentChangeProbe : MonoBehaviour
    {
        public int ChangeCount { get; private set; }

        private void OnTransformParentChanged()
        {
            ChangeCount++;
        }
    }

    public sealed class RecordingReadOnlyInspector : MonoBehaviour,
        IUAReadOnlyCardInspector
    {
        public bool IsOpen { get; private set; }
        public string ViewerKey { get; private set; }
        public IReadOnlyList<string> Definitions { get; private set; }
        public IReadOnlyList<UAUnderCardViewerItem> UnderCards { get; private set; }
        public string DetailId { get; private set; }
        public int CloseCount { get; private set; }

        public void OpenDefinitions(string viewerKey, string title,
            IReadOnlyList<string> definitionIds)
        {
            IsOpen = true;
            ViewerKey = viewerKey;
            Definitions = definitionIds;
        }

        public void OpenUnderCards(string viewerKey, string title,
            IReadOnlyList<UAUnderCardViewerItem> items)
        {
            IsOpen = true;
            ViewerKey = viewerKey;
            UnderCards = items;
        }

        public void ShowDetail(string definitionId) => DetailId = definitionId;

        public void Close()
        {
            CloseCount++;
            IsOpen = false;
        }
    }

    public sealed class RecordingReadOnlyDetailPresenter : MonoBehaviour,
        IUACardDetailPresenter
    {
        public readonly List<string> Requests = new();
        public void ShowDetail(string definitionId) => Requests.Add(definitionId);
    }

    public sealed class UABattlePresenterTests
    {
        private readonly List<UnityEngine.Object> cleanup = new();

        [Test]
        public void SelectionOperationContractsHaveStableFallbacksAndExplicitIds()
        {
            var cards = new UAEffectCardSelectionRequest("legacy-session", "Cards",
                0, 1, false, false, Array.Empty<UAEffectCardCandidate>());
            Assert.That(OperationId(cards), Is.EqualTo("legacy-session"));
            var options = new[] { new UAEffectOptionSelectionItem("a", "First") };
            var first = new UAEffectOptionSelectionRequest("Choose", options, false);
            Assert.That(OperationId(first), Is.Not.Null.And.Not.Empty);
            Assert.That(OperationId(new UAEffectOptionSelectionRequest("Choose", options, false)),
                Is.EqualTo(OperationId(first)));
            Assert.That(OperationId(new UAEffectOptionSelectionRequest("Choose",
                new[] { new UAEffectOptionSelectionItem("b", "Second") }, false)),
                Is.Not.EqualTo(OperationId(first)));
            Assert.That(OperationId(CollapseCardRequest("explicit")), Is.EqualTo("explicit"));
            Assert.That(OperationId(CollapseOptionRequest("explicit")), Is.EqualTo("explicit"));
        }

        [Test]
        public void CollapsedCardRefreshKeepsOrderVisualsCallbacksAndDisabledInteraction()
        {
            Component modal = CreateDefinitionViewer(Track(new GameObject("collapse-canvas",
                typeof(RectTransform))).transform);
            UACollapsiblePanel panel = AttachSelectionCollapse(modal, "collapsiblePanel");
            modal.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(modal, null);
            string[] submitted = null;
            int cancelled = 0;
            Action<IReadOnlyList<string>> confirm = tokens => submitted = tokens.ToArray();
            Action cancel = () => cancelled++;
            OpenCollapseCards(modal, CollapseCardRequest("effect:cards:0:top"), confirm, cancel);
            Transform cards = GetField<Transform>(modal, "cardGridContent");
            Component[] visuals = cards.Cast<Transform>().Select(child => child.GetComponent(
                Type.GetType("UACardSelectionOptionUI, Assembly-CSharp", true))).ToArray();
            modal.GetType().GetMethod("ToggleSelection").Invoke(modal, new object[] { visuals[1] });
            modal.GetType().GetMethod("ToggleSelection").Invoke(modal, new object[] { visuals[0] });
            panel.Collapse();
            OpenCollapseCards(modal, CollapseCardRequest("effect:cards:0:top", "Updated"),
                _ => Assert.Fail("Refresh replaced confirmation"), () => Assert.Fail("Refresh replaced cancel"));
            Assert.That(GetField<TMP_Text>(modal, "selectedCountText").text, Is.EqualTo("2 / 3"));
            Assert.That(panel.IsCollapsed, Is.True);
            Assert.That(panel.GetComponentsInChildren<TMP_Text>(true).Any(label =>
                label.text == "Updated · 2/3"), Is.True);
            var source = (IUAEffectCardSelectionAnimationSource)modal;
            Assert.That(source.AnimationRoot, Is.SameAs(cards));
            Assert.That(source.TryGetCandidateVisual("a", out GameObject visual), Is.True);
            Assert.That(visual, Is.SameAs(visuals[0].gameObject));
            Assert.That(visual.transform.Find("ZoneLabel").GetComponent<TMP_Text>().text,
                Is.EqualTo("Updated A"));
            panel.Expand();
            GetField<Button>(modal, "confirmButton").onClick.Invoke();
            Assert.That(submitted, Is.EqualTo(new[] { "b", "a" }));
            panel.Collapse();
            OpenCollapseCards(modal, CollapseCardRequest("effect:cards:0:top"), confirm, cancel);
            panel.Expand();
            Assert.That(GetField<Button>(modal, "confirmButton").interactable, Is.False);
            Assert.That(GetField<Button>(modal, "cancelButton").interactable, Is.False);
            modal.GetType().GetMethod("SetAuthoritativeInteractionEnabled").Invoke(modal, new object[] { true });
            GetField<Button>(modal, "cancelButton").onClick.Invoke();
            Assert.That(cancelled, Is.EqualTo(1));
            panel.Collapse();
            OpenCollapseCards(modal, CollapseCardRequest("effect:cards:1:bottom"), confirm, cancel);
            Assert.That(panel.IsCollapsed, Is.False);
            Assert.That(GetField<TMP_Text>(modal, "selectedCountText").text, Is.EqualTo("0 / 3"));
            modal.GetType().GetMethod("CloseAuthoritative").Invoke(modal, null);
            Assert.That(panel.IsOpen, Is.False);
            Assert.That(GetField<object>(modal, "authoritativeConfirm"), Is.Null);
            modal.GetType().GetMethod("OpenDefinitionViewer").Invoke(modal,
                new object[] { "viewer", "Viewer", Array.Empty<string>() });
            Assert.That(panel.IsOpen, Is.False);
        }

        [Test]
        public void CollapsedOptionRefreshKeepsSecondTabCallbacksAndDisabledInteraction()
        {
            Component modal = Track(new GameObject("collapse-options", typeof(RectTransform)))
                .AddComponent(Type.GetType("UAOptionSelectionModalUI, Assembly-CSharp", true));
            SetField(modal, "effectText", TmpChild(modal.gameObject, "Effect"));
            SetField(modal, "tabContent", Child(modal.gameObject, "Tabs"));
            SetField(modal, "tabPrefab", Track(new GameObject("tab-prefab"))
                .AddComponent(Type.GetType("UAEffectOptionTabUI, Assembly-CSharp", true)));
            Button ok = ButtonChild(modal.gameObject, "OK");
            SetField(modal, "okButton", ok);
            SetField(modal, "cancelButton", ButtonChild(modal.gameObject, "Cancel"));
            modal.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(modal, null);
            UACollapsiblePanel panel = AttachSelectionCollapse(modal, "collapsiblePanel");
            var view = (IUAEffectOptionSelectionView)modal;
            string submitted = null;
            int cancelled = 0;
            view.Open(CollapseOptionRequest("effect:options:0:choice"), token => submitted = token, () => cancelled++);
            modal.GetType().GetMethod("SelectTab", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(modal, new object[] { 1 });
            panel.Collapse();
            view.Open(CollapseOptionRequest("effect:options:0:choice", "Updated second"),
                _ => Assert.Fail("Refresh replaced confirmation"), () => Assert.Fail("Refresh replaced cancel"));
            Assert.That(GetField<TMP_Text>(modal, "effectText").text, Is.EqualTo("Updated second"));
            Assert.That(panel.IsCollapsed, Is.True);
            panel.Expand();
            ok.onClick.Invoke();
            Assert.That(submitted, Is.EqualTo("b"));
            view.SetInteractionEnabled(false);
            panel.Collapse();
            view.Open(CollapseOptionRequest("effect:options:0:choice"), _ => { }, () => { });
            panel.Expand();
            Assert.That(ok.interactable, Is.False);
            view.SetInteractionEnabled(true);
            GetField<Button>(modal, "cancelButton").onClick.Invoke();
            Assert.That(cancelled, Is.EqualTo(1));
            panel.Collapse();
            view.Open(CollapseOptionRequest("effect:options:1:choice"), _ => { }, () => { });
            Assert.That(panel.IsCollapsed, Is.False);
            Assert.That(GetField<int>(modal, "selectedIndex"), Is.Zero);
            view.Close();
            Assert.That(panel.IsOpen, Is.False);
        }

        [Test]
        public void CollapsedInlineSnapshotKeepsTokensUntilNextStepAndResetsLifecycle()
        {
            GameObject owner = Track(new GameObject("inline-owner"));
            UAEffectSessionPresenter presenter = owner.AddComponent<UAEffectSessionPresenter>();
            GameObject root = Track(new GameObject("inline-root", typeof(RectTransform)));
            GameObject content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(root.transform, false);
            UACollapsiblePanel panel = UACollapsiblePanel.Attach(root, content, null);
            SetField(presenter, "sessionRoot", root);
            SetField(presenter, "candidateRoot", Child(content, "Candidates"));
            presenter.GetType().GetField("inlineCollapsiblePanel", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(presenter, panel);
            var candidates = new[] { new EffectSessionCandidateSnapshot("a", null, "A"),
                new EffectSessionCandidateSnapshot("b", null, "B"), new EffectSessionCandidateSnapshot("c", null, "C") };
            EffectSessionSnapshot session = CreateCardSession("inline", EffectSessionKind.Generic,
                "top", EffectChoiceKind.OrderCards, false, candidates);
            presenter.ApplySnapshot(session, new PlayerId(0));
            Transform items = GetField<Transform>(presenter, "candidateRoot");
            items.GetChild(1).GetComponent<Button>().onClick.Invoke();
            items.GetChild(0).GetComponent<Button>().onClick.Invoke();
            panel.Collapse();
            presenter.ApplySnapshot(CreateCardSession("inline", EffectSessionKind.Generic,
                "top", EffectChoiceKind.OrderCards, false, candidates), new PlayerId(0));
            Assert.That(GetField<List<string>>(presenter, "selectedTokens"), Is.EqualTo(new[] { "b", "a" }));
            Assert.That(panel.IsCollapsed, Is.True);
            Assert.That(panel.GetComponentsInChildren<TMP_Text>(true).Any(label => label.text.EndsWith("2/3")), Is.True);
            presenter.ApplySnapshot(CreateCardSession("inline", EffectSessionKind.Generic,
                "bottom", EffectChoiceKind.OrderCards, false, candidates), new PlayerId(0));
            Assert.That(panel.IsCollapsed, Is.False);
            Assert.That(GetField<List<string>>(presenter, "selectedTokens"), Is.Empty);
            presenter.ApplySnapshot(null, new PlayerId(0));
            Assert.That(panel.IsOpen, Is.False);
            presenter.ApplySnapshot(session, new PlayerId(0));
            panel.Collapse();
            presenter.ResetForNewMatch();
            Assert.That(panel.IsOpen, Is.False);
        }

        [Test]
        public void RecoverySnapshotRestartsSameInlineOperationExpandedWithoutOldSelection()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAEffectSessionPresenter effect = fixture.Presenter.gameObject
                .AddComponent<UAEffectSessionPresenter>();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            SetField(effect, "inputAdapter", adapter);
            GameObject root = Track(new GameObject("recovery-inline", typeof(RectTransform)));
            GameObject content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(root.transform, false);
            Transform candidates = Child(content, "Candidates");
            UACollapsiblePanel panel = UACollapsiblePanel.Attach(root, content, null);
            SetField(effect, "sessionRoot", root);
            SetField(effect, "candidateRoot", candidates);
            SetField(effect, "inlineCollapsiblePanel", panel);
            EffectSessionSnapshot session = CreateCardSession("recovery-inline",
                EffectSessionKind.Generic, "top", EffectChoiceKind.OrderCards, false,
                new EffectSessionCandidateSnapshot("a", null, "A"),
                new EffectSessionCandidateSnapshot("b", null, "B"),
                new EffectSessionCandidateSnapshot("c", null, "C"));
            PlayerSnapshot snapshot = Snapshot(1, Player(0), Player(1), effectSession: session);
            fixture.Presenter.ApplySnapshot(snapshot);
            candidates.GetChild(1).GetComponent<Button>().onClick.Invoke();
            candidates.GetChild(0).GetComponent<Button>().onClick.Invoke();
            Assert.That(GetField<List<string>>(effect, "selectedTokens"), Is.EqualTo(new[] { "b", "a" }));
            panel.Collapse();

            fixture.Presenter.BeginRecovery();
            fixture.Presenter.ApplyRecoverySnapshot(snapshot);

            Assert.That(GetField<List<string>>(effect, "selectedTokens"), Is.Empty);
            Assert.That(panel.OperationId, Is.EqualTo("effect:recovery-inline:0:top"));
            Assert.That(panel.IsOpen, Is.True);
            Assert.That(panel.IsCollapsed, Is.False);
            Assert.That(content.activeSelf, Is.True);
            Assert.That(effect.InteractionEnabled, Is.True);
            Assert.That(panel.GetComponentsInChildren<TMP_Text>(true).Any(label => label.text.EndsWith("0/3")), Is.True);
            foreach (int index in new[] { 2, 1, 0 })
                candidates.GetChild(index).GetComponent<Button>().onClick.Invoke();
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(((OrderCardsCommand)commands.Single()).CandidateTokens,
                Is.EqualTo(new[] { "c", "b", "a" }));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void RecoverySnapshotRestartsSameModalOperationAndInvalidatesOldCallbacks(bool option, bool pending)
        {
            GameObject owner = Track(new GameObject("recovery-modal-owner"));
            UAEffectSessionPresenter effect = owner.AddComponent<UAEffectSessionPresenter>();
            UAInputCommandAdapter adapter = owner.AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(effect, "inputAdapter", adapter);
            var cards = new RecordingEffectCardView();
            var options = new RecordingEffectOptionView();
            SetField(effect, "cardSelectionView", cards);
            SetField(effect, "optionSelectionView", options);
            EffectSessionSnapshot session = CreateCardSession("recovery-modal",
                EffectSessionKind.Generic, "choose",
                option ? EffectChoiceKind.Option : EffectChoiceKind.Cards, true,
                new EffectSessionCandidateSnapshot("a", null, "A"),
                new EffectSessionCandidateSnapshot("b", null, "B"));
            effect.ApplySnapshot(session, new PlayerId(0));
            Action<IReadOnlyList<string>> cardConfirm = cards.Confirm;
            Action<string> optionConfirm = options.ChooseCallback;
            Action oldConfirm = option ? () => optionConfirm("a") : () => cardConfirm(new[] { "a" });
            Action oldCancel = option ? GetField<Action>(options, "cancel") : cards.Cancel;
            if (pending)
                oldConfirm();
            int previousCommands = commands.Count;
            effect.SetInteractionEnabled(false);

            effect.ApplyRecoverySnapshot(session, new PlayerId(0));

            Assert.That(GetField<bool>(effect, "awaitingCardSelectionSnapshot"), Is.False);
            Assert.That(GetField<bool>(effect, "awaitingOptionSelectionSnapshot"), Is.False);
            effect.SetInteractionEnabled(true);
            oldConfirm();
            oldCancel();
            Assert.That(commands, Has.Count.EqualTo(previousCommands),
                "Callbacks captured before recovery must remain invalid after interaction resumes.");
            Assert.That(option ? options.OpenCount : cards.OpenCount, Is.EqualTo(2));
            Assert.That(option ? options.InteractionEnabled : cards.InteractionEnabled, Is.True);
            if (option)
                options.Choose("b");
            else
                cards.Confirm(new[] { "b" });
            Assert.That(commands, Has.Count.EqualTo(previousCommands + 1));
            Assert.That(option ? options.InteractionEnabled : cards.InteractionEnabled, Is.False);
        }

        [Test]
        public void EffectRequestsShareStableOperationIdsIncludingRaidSubsteps()
        {
            GameObject owner = Track(new GameObject("operation-presenter"));
            UAEffectSessionPresenter presenter = owner.AddComponent<UAEffectSessionPresenter>();
            var cards = new RecordingEffectCardView();
            var options = new RecordingEffectOptionView();
            SetField(presenter, "cardSelectionView", cards);
            SetField(presenter, "optionSelectionView", options);
            var candidate = new EffectSessionCandidateSnapshot("a", null, "A");
            presenter.ApplySnapshot(CreateCardSession("stable", EffectSessionKind.Generic,
                "top", EffectChoiceKind.Cards, false, candidate), new PlayerId(0));
            Assert.That(OperationId(cards.Request), Is.EqualTo("effect:stable:0:top"));
            presenter.ApplySnapshot(CreateCardSession("stable", EffectSessionKind.Generic,
                "choice", EffectChoiceKind.Option, false, candidate), new PlayerId(0));
            Assert.That(OperationId(options.Request), Is.EqualTo("effect:stable:0:choice"));
            RaidPresenterFixture raid = CreateRaidWizardFixture(true, 4);
            Assert.That(OperationId(raid.OptionView.Request), Is.EqualTo("effect:raid-session:0:raid"));
            raid.OptionView.Choose("raid");
            Assert.That(OperationId(raid.CardView.Request), Is.EqualTo("effect:raid-session:0:raid:raid-body"));
            raid.CardView.Confirm(new[] { "body" });
            Assert.That(OperationId(raid.OptionView.Request), Is.EqualTo("effect:raid-session:0:raid:raid-position"));
            raid.OptionView.Choose("move");
            Assert.That(OperationId(raid.CardView.Request), Is.EqualTo("effect:raid-session:0:raid:raid-retire"));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void SameOperationPresentationRefreshPreservesCallbackAndPendingState(bool option, bool pending)
        {
            GameObject owner = Track(new GameObject("refresh-operation-owner"));
            UAEffectSessionPresenter presenter = owner.AddComponent<UAEffectSessionPresenter>();
            UAInputCommandAdapter adapter = owner.AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(presenter, "inputAdapter", adapter);
            var cards = new RecordingEffectCardView();
            var options = new RecordingEffectOptionView();
            SetField(presenter, "cardSelectionView", cards);
            SetField(presenter, "optionSelectionView", options);
            EffectChoiceKind kind = option ? EffectChoiceKind.Option : EffectChoiceKind.Cards;
            presenter.ApplySnapshot(CreateCardSession("refresh", EffectSessionKind.Generic,
                "choose", kind, false, new EffectSessionCandidateSnapshot("a", null, "Before")), new PlayerId(0));
            Action<IReadOnlyList<string>> cardConfirm = cards.Confirm;
            Action<string> optionConfirm = options.ChooseCallback;
            Action confirm = option ? () => optionConfirm("a") : () => cardConfirm(new[] { "a" });
            if (pending)
                confirm();
            presenter.ApplySnapshot(CreateCardSession("refresh", EffectSessionKind.Generic,
                "choose", kind, false, new EffectSessionCandidateSnapshot("a", null, "After")), new PlayerId(0));
            if (!pending)
                confirm();
            Assert.That(commands, Has.Count.EqualTo(1), "The original operation callback must remain valid after a display refresh.");
            Assert.That(option ? options.InteractionEnabled : cards.InteractionEnabled, Is.False,
                "A pending operation must stay disabled across a display refresh.");
            confirm();
            Assert.That(commands, Has.Count.EqualTo(1));
        }

        private static string OperationId(object request)
        {
            PropertyInfo property = request.GetType().GetProperty("OperationId");
            Assert.That(property, Is.Not.Null, "Requests must expose stable operation identity");
            return (string)property.GetValue(request);
        }

        private static UAEffectCardSelectionRequest CollapseCardRequest(string operationId, string title = "Cards")
        {
            var candidates = new[] { new UAEffectCardCandidate("a", null, title + " A"),
                new UAEffectCardCandidate("b", null, "B"), new UAEffectCardCandidate("c", null, "C") };
            return new UAEffectCardSelectionRequest("cards", title, 1, 3, true, true,
                candidates, operationId: operationId);
        }

        private static UAEffectOptionSelectionRequest CollapseOptionRequest(string operationId, string second = "Second")
        {
            return new UAEffectOptionSelectionRequest("Options", new[] {
                new UAEffectOptionSelectionItem("a", "First"),
                new UAEffectOptionSelectionItem("b", second) }, true, operationId);
        }

        private UACollapsiblePanel AttachSelectionCollapse(Component modal, string field)
        {
            GameObject operation = Track(new GameObject("Operation", typeof(RectTransform)));
            modal.transform.SetParent(operation.transform, false);
            UACollapsiblePanel panel = UACollapsiblePanel.Attach(operation, modal.gameObject, null);
            modal.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(modal, panel);
            return panel;
        }

        private static void OpenCollapseCards(Component modal, UAEffectCardSelectionRequest request,
            Action<IReadOnlyList<string>> confirm, Action cancel) => modal.GetType()
            .GetMethod("OpenAuthoritative").Invoke(modal, new object[] { request, confirm, cancel });

        [Test]
        public void InitialSnapshotConsumesHistoricalFieldAndEventSoundsSilently()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UABattleAudioController audio = ConfigureAudio(
                fixture.Presenter.GetComponent<UABattleAudioController>());
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(1, 0, MatchEventType.CardPlayed, "field"),
                new MatchEvent(1, 1, MatchEventType.CardPlayed, "event")
            });

            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            Assert.That(audio.CardPlayCount, Is.Zero);
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1)));
            Assert.That(audio.CardPlayCount, Is.Zero);
        }

        [Test]
        public void PendingRecoverySnapshotConsumesFieldAndEventSoundsSilently()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UABattleAudioController audio = ConfigureAudio(
                fixture.Presenter.GetComponent<UABattleAudioController>());
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            fixture.Presenter.BeginRecovery();
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(2, 0, MatchEventType.CardPlayed, "field"),
                new MatchEvent(2, 1, MatchEventType.CardPlayed, "event")
            });

            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1)));
            Assert.That(GetField<bool>(fixture.Presenter, "recoveryInProgress"),
                Is.True);
            Assert.That(audio.CardPlayCount, Is.Zero);
            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(3, Player(0), Player(1)));
            fixture.Presenter.ApplySnapshot(Snapshot(4, Player(0), Player(1)));
            Assert.That(audio.CardPlayCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator FieldAndEventPlaySoundAfterMatchingAcceptedSnapshot()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UABattleAudioController audio = ConfigureAudio(
                fixture.Presenter.GetComponent<UABattleAudioController>());
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(2, 0, MatchEventType.CardPlayed, "field"),
                new MatchEvent(2, 1, MatchEventType.CardPlayed, "event")
            });
            Assert.That(audio.CardPlayCount, Is.Zero);

            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1)));
            yield return null;
            Assert.That(audio.CardPlayCount, Is.EqualTo(2));
        }

        [Test]
        public void CharacterEventDoesNotBypassEntryCueOrDoublePlay()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UABattleAudioController audio = ConfigureAudio(
                fixture.Presenter.GetComponent<UABattleAudioController>());
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(2, 0, MatchEventType.CardPlayed, "character")
            });
            Assert.That(audio.CardPlayCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator LocalEventCardIsPresentedBeforeEffectChoices() => EventCardPresentation(0);

        [UnityTest]
        public IEnumerator OpponentEventCardIsPresentedBeforeEffectChoices() => EventCardPresentation(1);

        [UnityTest]
        public IEnumerator OpponentTriggerShowsItsCardBeforeContinuingEffectChoices()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            var resolver = new RecordingArtResolver { Address = "-" };
            SetField(fixture.Presenter, "definitionArtResolver", resolver);
            fixture.OpponentRevealed.localPosition = new Vector3(310f, 140f);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            var activated = new MatchEvent(2, 1, MatchEventType.TriggerActivated, "card|1|DEF%2FTRIGGER");
            fixture.Presenter.ApplyEvents(new[] { activated });
            PlayerSnapshot after = Snapshot(2, Player(0), Player(1), effectSession: DrawEffect("after-trigger"));
            fixture.Presenter.ApplySnapshot(after);
            var controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.True, "Show the opponent's activated life card.");
            UACombatPreparedSequence sequence = GetField<UACombatPreparedSequence>(controller, "current");
            Assert.That(sequence.Cues.Single().Cue.Type.ToString(), Is.EqualTo("TriggerActivation"));
            Assert.That(sequence.Cues.Single().Cue.AttackingPlayer.Value, Is.EqualTo(1));
            Assert.That(view.IsOpen, Is.False);
            Assert.That(resolver.Requests, Does.Contain("DEF/TRIGGER"));
            fixture.Presenter.ApplyEvents(new[] { activated });
            fixture.Presenter.ApplySnapshot(after);
            Assert.That(GetField<Queue<UACombatPreparedSequence>>(controller, "queue"), Is.Empty);
            yield return new WaitForSecondsRealtime(.45f);
            UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single();
            Assert.That(proxy.Group.alpha, Is.GreaterThan(.9f));
            Assert.That(proxy.Rect.anchoredPosition.magnitude, Is.LessThan(1f));
            Assert.That(proxy.Rect.parent.GetComponentsInChildren<TMP_Text>()
                .Any(label => label.text == "OPPONENT'S TRIGGER"), Is.True);
            yield return FinishEntryQueue(controller);
            Assert.That(view.IsOpen, Is.True);
        }

        [UnityTest]
        public IEnumerator EventPresentationWaitsForLoadedCardArtAndReleasesIt() => CardPresentationArt(false);

        [UnityTest]
        public IEnumerator TriggerPresentationWaitsForLoadedCardArtAndReleasesIt() => CardPresentationArt(true);

        private IEnumerator CardPresentationArt(bool trigger)
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            var controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            controller.ConfigureCardArt(_ => "-");
            var cue = new UACombatAnimationCue(trigger ? UACombatAnimationCueType.TriggerActivation : UACombatAnimationCueType.EventPlay,
                new PlayerId(trigger ? 1 : 0), new PlayerId(trigger ? 1 : 0), new[] { "card-art" },
                entrySourceZone: trigger ? CardZone.RevealedLife : CardZone.Hand, presentedDefinitionId: "DEF/CARD");
            UACombatPreparedSequence sequence = controller.Prepare(new[] { cue }, _ => null);
            UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single();
            var loader = new DeferredArtLoader();
            CardArtBinder binder = proxy.Image.GetComponent<CardArtBinder>();
            SetField(binder, "provider", new CardSpriteProvider(loader));
            const string address = "tests/event-art";
            binder.Bind(proxy.Image, address);
            controller.Enqueue(sequence);
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(proxy.Group.alpha, Is.Zero, "Wait for the public card face before showing it.");
            Assert.That(loader.LoadCount(address), Is.EqualTo(1));

            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite art = Track(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero));
            loader.Succeed(address, art);
            yield return WaitUntil(() => proxy.Image.sprite == art);
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(proxy.Image.sprite, Is.SameAs(art));
            Assert.That(proxy.Group.alpha, Is.GreaterThan(.9f));
            yield return FinishEntryQueue(controller);
            yield return WaitUntil(() => loader.ReleaseCount == 1);
        }

        [UnityTest]
        public IEnumerator RecoveryCancelsEventPresentationAndConsumesHistoricalEvents() => CardPresentationRecovery(false);

        [UnityTest]
        public IEnumerator RecoveryCancelsTriggerPresentationAndConsumesHistoricalEvents() => CardPresentationRecovery(true);

        private IEnumerator CardPresentationRecovery(bool trigger)
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            SetField(fixture.Presenter, "definitionArtResolver", new RecordingArtResolver { Address = "-" });
            MatchEventType type = trigger ? MatchEventType.TriggerActivated : MatchEventType.CardPlayed;
            string payload = trigger ? "card|1|DEF%2FTRIGGER" : "event|0|DEF%2FEVENT";
            var used = new MatchEvent(1, 1, type, payload);
            fixture.Presenter.ApplyEvents(new[] { used });
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            var controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.False, "Initial history must be consumed silently.");

            used = new MatchEvent(2, 1, type, payload);
            fixture.Presenter.ApplyEvents(new[] { used });
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
                effectSession: DrawEffect("stale")));
            Assert.That(controller.IsPlaying, Is.True);
            Assert.That(view.IsOpen, Is.False);
            fixture.Presenter.BeginRecovery();
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(3, 1, type, payload)
            });
            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(3, Player(0), Player(1),
                effectSession: DrawEffect("recovered")));
            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(controller.LiveProxyCount, Is.Zero);
            Assert.That(GetField<IDictionary>(fixture.Presenter, "pendingCardPresentations"), Is.Empty);
            Assert.That(view.OpenCount, Is.EqualTo(1));
            Assert.That(view.Request.SessionId, Is.EqualTo("recovered"));
            yield return null;
            Assert.That(view.OpenCount, Is.EqualTo(1));
        }

        [Test]
        public void OwnTriggerDoesNotDelayLocalEffectChoices()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(2, 1, MatchEventType.TriggerActivated, "card|0|DEF%2FTRIGGER")
            });
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
                effectSession: DrawEffect("local-trigger")));
            Assert.That(fixture.Presenter.GetComponent<UACombatAnimationController>().IsPlaying, Is.False);
            Assert.That(view.IsOpen, Is.True);
        }

        [UnityTest]
        public IEnumerator ConsecutiveOpponentTriggersFinishBeforeLatestEffectPanel()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            SetField(fixture.Presenter, "definitionArtResolver", new RecordingArtResolver { Address = "-" });
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            for (int revision = 2; revision <= 3; revision++)
            {
                fixture.Presenter.ApplyEvents(new[]
                {
                    new MatchEvent(revision, 1, MatchEventType.TriggerActivated, "card|1|DEF%2FTRIGGER" + revision)
                });
                fixture.Presenter.ApplySnapshot(Snapshot(revision, Player(0), Player(1),
                    effectSession: DrawEffect("after-" + revision)));
            }
            var controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            Assert.That(GetField<UACombatPreparedSequence>(controller, "current")
                .Cues.Single().Cue.PresentedDefinitionId, Is.EqualTo("DEF/TRIGGER2"));
            Assert.That(GetField<Queue<UACombatPreparedSequence>>(controller, "queue")
                .Single().Cues.Single().Cue.PresentedDefinitionId, Is.EqualTo("DEF/TRIGGER3"));
            yield return new WaitForSecondsRealtime(2.3f);
            Assert.That(controller.IsPlaying, Is.True);
            Assert.That(view.IsOpen, Is.False);
            Assert.That(GetField<UACombatPreparedSequence>(controller, "current")
                .Cues.Single().Cue.PresentedDefinitionId, Is.EqualTo("DEF/TRIGGER3"));
            yield return FinishEntryQueue(controller);
            Assert.That(view.OpenCount, Is.EqualTo(1));
            Assert.That(view.Request.SessionId, Is.EqualTo("after-3"));
        }

        private IEnumerator EventCardPresentation(int owner)
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            var resolver = new RecordingArtResolver { Address = "-" };
            SetField(fixture.Presenter, "definitionArtResolver", resolver);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            var used = new MatchEvent(2, 1, MatchEventType.CardPlayed,
                "event|" + owner + "|DEF%2FEVENT");
            fixture.Presenter.ApplyEvents(new[] { used });
            CardSnapshot card = Card("played-event", "DEF/EVENT", null, owner, CardZone.Outside, 0);
            PlayerSnapshot after = Snapshot(2,
                owner == 0 ? Player(0, outside: Zone(card)) : Player(0),
                owner == 1 ? Player(1, outside: Zone(card)) : Player(1),
                effectSession: DrawEffect("event-choice"));
            fixture.Presenter.ApplySnapshot(after);
            var controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.True, "An accepted event card must have a visible presentation.");
            var sequence = GetField<UACombatPreparedSequence>(controller, "current");
            Assert.That(sequence.Cues.Single().Cue.Type.ToString(), Is.EqualTo("EventPlay"));
            Assert.That(sequence.Cues.Single().Cue.AttackingPlayer.Value, Is.EqualTo(owner));
            Assert.That(view.IsOpen, Is.False, "Show the event before its effect choices.");
            Assert.That(resolver.Requests, Does.Contain("DEF/EVENT"));
            fixture.Presenter.ApplyEvents(new[] { used });
            fixture.Presenter.ApplySnapshot(after);
            Assert.That(GetField<Queue<UACombatPreparedSequence>>(controller, "queue"), Is.Empty,
                "Duplicate delivery must not present the event again.");
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(sequence.Cues.Single().Proxies.Single().Group.alpha, Is.GreaterThan(.9f));
            yield return FinishEntryQueue(controller);
            Assert.That(view.IsOpen, Is.True);
        }

        [Test]
        public void RecoveryAndDuplicateFieldEventsStaySilentOrPlayOnce()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UABattleAudioController audio = ConfigureAudio(
                fixture.Presenter.GetComponent<UABattleAudioController>());
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            var events = new[]
            {
                new MatchEvent(2, 0, MatchEventType.CardPlayed, "field")
            };
            fixture.Presenter.ApplyEvents(events);
            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(2, Player(0), Player(1)));
            Assert.That(audio.CardPlayCount, Is.Zero);

            fixture.Presenter.ApplyEvents(events);
            fixture.Presenter.ApplySnapshot(Snapshot(3, Player(0), Player(1)));
            Assert.That(audio.CardPlayCount, Is.Zero,
                "The already accepted revision must not be replayed at revision 3.");
        }

        [Test]
        public void DuplicateFieldEventsAndSnapshotsPlayOnce()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UABattleAudioController audio = ConfigureAudio(
                fixture.Presenter.GetComponent<UABattleAudioController>());
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            var events = new[]
            {
                new MatchEvent(2, 0, MatchEventType.CardPlayed, "field")
            };
            fixture.Presenter.ApplyEvents(events);
            fixture.Presenter.ApplyEvents(events);
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1)));
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1)));
            fixture.Presenter.ApplySnapshot(Snapshot(3, Player(0), Player(1)));
            Assert.That(audio.CardPlayCount, Is.EqualTo(1));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object item in cleanup)
            {
                if (item != null)
                    UnityEngine.Object.DestroyImmediate(item);
            }
            cleanup.Clear();
        }

        [Test]
        public void BigCardDetailsKeepOfficialJapaneseEffectUnderEnglishHeading()
        {
            Type cardType = Type.GetType("UACardTemplate, Assembly-CSharp", true);
            object card = Activator.CreateInstance(cardType);
            cardType.GetField("Name").SetValue(card, "Test card");
            cardType.GetField("EnergyReq").SetValue(card, "1");
            cardType.GetField("EffectText1").SetValue(card,
                "攻撃時にカードを引く");
            GameObject battleRoot = Track(new GameObject("battle-detail"));
            Type battleType = Type.GetType(
                "UABattleDetailPanel, Assembly-CSharp", true);
            Component battle = battleRoot.AddComponent(battleType);
            TextMeshProUGUI battleBody = Track(new GameObject("effect-body",
                typeof(RectTransform), typeof(TextMeshProUGUI)))
                .GetComponent<TextMeshProUGUI>();
            battleType.GetField("effectText").SetValue(battle, battleBody);
            battleType.GetMethod("UpdateTextDisplay",
                BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(battle, new object[] { card });
            Assert.That(battleBody.text, Does.Contain("[Effect]\n攻撃時にカードを引く"));
            Assert.That(battleBody.text, Does.Contain("\nBP: 0\nEnergy Requirement: 1\nAP Cost: 0\n"));

            Type deckType = Type.GetType("UADeckBuilderUI, Assembly-CSharp", true);
            Component deck = Track(new GameObject("deck-detail"))
                .AddComponent(deckType);
            string deckBody = (string)deckType
                .GetMethod("GetFormattedEffect",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(deck, new object[] { card });
            Assert.That(deckBody, Does.Contain("[Effect]\n攻撃時にカードを引く"));
            Assert.That(deckBody, Does.Contain("\nBP: 0\nEnergy Requirement: 1\nAP Cost: 0\n"));
        }

        [Test]
        public void LegacyEffectOptionsShowEnglishWithoutChangingRuleIdentity()
        {
            Type modalType = Type.GetType(
                "UAOptionSelectionModalUI, Assembly-CSharp", true);
            Component modal = Track(new GameObject("legacy-options"))
                .AddComponent(modalType);
            TMP_Text body = Track(new GameObject("effect-body",
                typeof(RectTransform), typeof(TextMeshProUGUI)))
                .GetComponent<TMP_Text>();
            SetField(modal, "effectText", body);
            SetField(modal, "tabContent", Track(new GameObject("tabs")).transform);
            Type tabType = Type.GetType("UAEffectOptionTabUI, Assembly-CSharp", true);
            SetField(modal, "tabPrefab", Track(new GameObject("tab"))
                .AddComponent(tabType));
            Type ruleType = Type.GetType("UAEffectRule, Assembly-CSharp", true);
            object first = Activator.CreateInstance(ruleType);
            ruleType.GetField("RuleId").SetValue(first,
                "eva_085r_option_bp_1000");
            ruleType.GetField("DisplayText").SetValue(first,
                "自分の場の他のキャラを1枚まで選び、このターン中、BP+1000。");
            object second = Activator.CreateInstance(ruleType);
            ruleType.GetField("RuleId").SetValue(second,
                "eva_085r_option_move_line");
            ruleType.GetField("DisplayText").SetValue(second,
                "自分の場のキャラを1枚まで選び、別のラインに移動させる。");
            var options = (System.Collections.IList)Activator.CreateInstance(
                typeof(List<>).MakeGenericType(ruleType));
            options.Add(first);
            options.Add(second);
            object parent = Activator.CreateInstance(ruleType);
            ruleType.GetField("RuleId").SetValue(parent,
                "eva_085r_on_play_choose_1");
            ruleType.GetField("ChoiceOptions").SetValue(parent, options);
            Type executorType = Type.GetType("UAActionExecutor, Assembly-CSharp", true);
            Component executor = Track(new GameObject("legacy-executor"))
                .AddComponent(executorType);
            executorType.GetMethod("ExecuteRule").Invoke(executor,
                new object[] { parent, null });

            Assert.That(body.text,
                Is.EqualTo("Give another character BP +1000 this turn"));
            Assert.That(GetField<object>(modal,
                "currentOptions"), Is.SameAs(options));
            modalType.GetMethod("SelectTab", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(modal, new object[] { 1 });
            Assert.That(body.text,
                Is.EqualTo("Move one of your characters to another line"));
            Assert.That(ruleType.GetField("DisplayText").GetValue(first),
                Does.Contain("自分"));
            Assert.That(ruleType.GetField("DisplayText").GetValue(second),
                Does.Contain("自分"));
        }

        [Test]
        public void LegacyPhaseDisplayShowsSentenceCaseForEveryPhaseAndFallback()
        {
            Type ruleType = Type.GetType("UARuleManager, Assembly-CSharp", true);
            Component rule = Track(new GameObject("phase-rules"))
                .AddComponent(ruleType);
            Type legacyPhaseType = Type.GetType("UAPhase, Assembly-CSharp", true);
            var expected = new[]
            {
                ("Draw", "Draw phase"),
                ("Move", "Move phase"),
                ("Main", "Main phase"),
                ("Battle", "Battle phase"),
                ("End", "End phase"),
                ("999", "Draw phase")
            };
            foreach (var item in expected)
            {
                object phase = item.Item1 == "999"
                    ? Enum.ToObject(legacyPhaseType, 999)
                    : Enum.Parse(legacyPhaseType, item.Item1);
                SetField(rule, "currentPhase", phase);
                Assert.That(ruleType.GetMethod("GetPhaseDisplayText")
                    .Invoke(rule, null), Is.EqualTo(item.Item2), item.Item1);
            }
        }

        [Test]
        public void EmptySavedDeckDropdownShowsSentenceCaseSentinel()
        {
            FieldInfo folderOverride = Type.GetType(
                "UADeckFileStore, Assembly-CSharp", true).GetField(
                "FolderOverrideForTests", BindingFlags.Static |
                BindingFlags.NonPublic);
            object previous = folderOverride.GetValue(null);
            folderOverride.SetValue(null, System.IO.Path.Combine(
                Application.temporaryCachePath, "missing-decks-" +
                Guid.NewGuid().ToString("N")));
            try
            {
                Type managerType = Type.GetType("UADeckManager, Assembly-CSharp", true);
                Type builderType = Type.GetType("UADeckBuilderUI, Assembly-CSharp", true);
                Component manager = Track(new GameObject("empty-deck-manager"))
                    .AddComponent(managerType);
                Component builder = Track(new GameObject("empty-deck-builder"))
                    .AddComponent(builderType);
                TMP_Dropdown dropdown = Track(new GameObject("saved-decks",
                    typeof(RectTransform), typeof(TMP_Dropdown)))
                    .GetComponent<TMP_Dropdown>();
                builderType.GetField("deckManager").SetValue(builder, manager);
                builderType.GetField("savedDecksDropdown").SetValue(builder,
                    dropdown);
                builderType.GetMethod("RefreshSavedDecksList",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(builder, null);
                Assert.That(dropdown.options.Select(item => item.text),
                    Is.EqualTo(new[] { "No saved decks" }));
                Assert.DoesNotThrow(() => builderType.GetMethod("OnLoadDeck",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(builder, null));
                Assert.DoesNotThrow(() => builderType.GetMethod("OnDeleteDeck",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(builder, null));
            }
            finally
            {
                folderOverride.SetValue(null, previous);
            }
        }

        [Test]
        public void SavedDeckNamedLikeEmptyPlaceholderCanBeDeleted()
        {
            const string deckName = "No saved decks";
            FieldInfo folderOverride = Type.GetType(
                "UADeckFileStore, Assembly-CSharp", true).GetField(
                "FolderOverrideForTests", BindingFlags.Static |
                BindingFlags.NonPublic);
            object previous = folderOverride.GetValue(null);
            string folder = System.IO.Path.Combine(
                Application.temporaryCachePath, "named-placeholder-deck-" +
                Guid.NewGuid().ToString("N"));
            folderOverride.SetValue(null, folder);
            try
            {
                Type storeType = Type.GetType(
                    "UADeckFileStore, Assembly-CSharp", true);
                Type saveDataType = Type.GetType(
                    "DeckSaveData, Assembly-CSharp", true);
                object saveData = Activator.CreateInstance(saveDataType,
                    deckName, "UA", new List<string>());
                object[] saveArgs = { deckName, saveData, null };
                bool saved = (bool)storeType.GetMethod("TryWrite",
                    BindingFlags.Static | BindingFlags.Public)
                    .Invoke(null, saveArgs);
                Assert.That(saved, Is.True, saveArgs[2]?.ToString());

                Type managerType = Type.GetType(
                    "UADeckManager, Assembly-CSharp", true);
                Type builderType = Type.GetType(
                    "UADeckBuilderUI, Assembly-CSharp", true);
                Component manager = Track(new GameObject("named-deck-manager"))
                    .AddComponent(managerType);
                Component builder = Track(new GameObject("named-deck-builder"))
                    .AddComponent(builderType);
                TMP_Dropdown dropdown = Track(new GameObject("saved-decks",
                    typeof(RectTransform), typeof(TMP_Dropdown)))
                    .GetComponent<TMP_Dropdown>();
                builderType.GetField("deckManager").SetValue(builder, manager);
                builderType.GetField("savedDecksDropdown").SetValue(builder,
                    dropdown);
                builderType.GetMethod("RefreshSavedDecksList",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(builder, null);

                Assert.That(dropdown.options.Select(item => item.text),
                    Is.EqualTo(new[] { deckName }));
                builderType.GetMethod("OnDeleteDeck",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(builder, null);
                Assert.That(System.IO.File.Exists(System.IO.Path.Combine(
                    folder, deckName + ".json")), Is.False);
                Assert.That(dropdown.options.Select(item => item.text),
                    Is.EqualTo(new[] { "No saved decks" }));
            }
            finally
            {
                folderOverride.SetValue(null, previous);
            }
        }

        [Test]
        public void LegacyRemovalZoneViewerUsesSentenceCaseTitle()
        {
            Type managerType = Type.GetType("UABattleManager, Assembly-CSharp", true);
            Type zoneType = Type.GetType("UABattleZonePanelUI, Assembly-CSharp", true);
            Type viewerType = Type.GetType("UAZoneViewerUI, Assembly-CSharp", true);
            Type modalType = Type.GetType("UACardSelectionModalUI, Assembly-CSharp", true);
            Component manager = Track(new GameObject("zone-manager"))
                .AddComponent(managerType);
            Component modal = Track(new GameObject("zone-modal"))
                .AddComponent(modalType);
            TMP_Text title = Track(new GameObject("zone-title",
                typeof(RectTransform), typeof(TextMeshProUGUI)))
                .GetComponent<TMP_Text>();
            SetField(modal, "titleText", title);
            Component viewer = Track(new GameObject("zone-viewer"))
                .AddComponent(viewerType);
            SetField(viewer, "modalUI", modal);
            Component zone = Track(new GameObject("zone-panel"))
                .AddComponent(zoneType);
            SetField(zone, "battleManager", manager);
            SetField(zone, "zoneViewer", viewer);
            zoneType.GetMethod("OpenRemoveArea", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(zone, null);
            Assert.That(title.text, Is.EqualTo("Removal area"));
        }

        [Test]
        public void DeckFiltersDisplayEnglishAliasesButUseRawSeriesAndTraits()
        {
            Type databaseType = Type.GetType("UACardDatabase, Assembly-CSharp", true);
            Component database = UnityEngine.Object.FindFirstObjectByType(
                databaseType) as Component;
            if (database == null)
                database = Track(new GameObject("alias-database"))
                    .AddComponent(databaseType);
            FieldInfo templatesField = databaseType.GetField("Templates",
                BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.FlattenHierarchy);
            object originalTemplates = templatesField.GetValue(database);
            Type cardType = Type.GetType("UACardTemplate, Assembly-CSharp", true);
            Array cards = Array.CreateInstance(cardType, 3);
            string[] ids = { "EX02BT/CGH-2-001C", "EX02BT/CGH-2-002C",
                "EX01BT/HTR-2-009U" };
            string[] series = { "コードギアス 反逆のルルーシュ",
                "コードギアス 反逆のルルーシュ", "HUNTER×HUNTER" };
            string[] traits = { "念獣", "念獣化", "念獣" };
            var templates = (System.Collections.IDictionary)Activator.CreateInstance(
                typeof(Dictionary<,>).MakeGenericType(typeof(string), cardType));
            for (int index = 0; index < cards.Length; index++)
            {
                object card = Activator.CreateInstance(cardType);
                cardType.GetField("CardId", BindingFlags.Instance |
                    BindingFlags.Public | BindingFlags.FlattenHierarchy)
                    .SetValue(card, ids[index]);
                cardType.GetField("Series").SetValue(card, series[index]);
                cardType.GetField("Traits").SetValue(card, traits[index]);
                templates[ids[index]] = card;
                cards.SetValue(card, index);
            }

            try
            {
                templatesField.SetValue(database, templates);
                Type deckType = Type.GetType("UADeckBuilderUI, Assembly-CSharp", true);
                Component deck = Track(new GameObject("alias-deck"))
                    .AddComponent(deckType);
                TMP_Dropdown seriesDropdown = Track(new GameObject("series",
                    typeof(RectTransform), typeof(TMP_Dropdown)))
                    .GetComponent<TMP_Dropdown>();
                TMP_Dropdown traitsDropdown = Track(new GameObject("traits",
                    typeof(RectTransform), typeof(TMP_Dropdown)))
                    .GetComponent<TMP_Dropdown>();
                deckType.GetField("seriesDropdown").SetValue(deck, seriesDropdown);
                deckType.GetField("traitsDropdown").SetValue(deck, traitsDropdown);
                deckType.GetMethod("InitDynamicDropdowns",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(deck, null);

                Assert.That(seriesDropdown.options.Select(item => item.text)
                    .Concat(traitsDropdown.options.Select(item => item.text)),
                    Is.All.Not.Matches("[\\p{IsCJKUnifiedIdeographs}\\p{IsHiragana}\\p{IsKatakana}]"));
                Assert.That(seriesDropdown.options.Select(item => item.text),
                    Is.EquivalentTo(new[] { "All", "HUNTER HUNTER",
                        "CGH series" }));
                seriesDropdown.value = seriesDropdown.options.FindIndex(item =>
                    item.text.Contains("CGH"));
                Assert.That(seriesDropdown.value, Is.GreaterThan(0));
                deckType.GetMethod("UpdateTraitsDropdown",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(deck, null);
                Assert.That(traitsDropdown.options, Has.Count.EqualTo(3));
                Assert.That(traitsDropdown.options.Select(item => item.text),
                    Is.EqualTo(new[] { "All", "CGH trait 01",
                        "CGH trait 02" }));
                traitsDropdown.value = traitsDropdown.options.FindIndex(item =>
                    item.text.Contains("trait"));
                Assert.That(traitsDropdown.value, Is.GreaterThan(0));
                MethodInfo match = deckType.GetMethod("IsCardMatchFilters",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(match.Invoke(deck, new[] { cards.GetValue(0), "" }),
                    Is.EqualTo(true));
                Assert.That(match.Invoke(deck, new[] { cards.GetValue(1), "" }),
                    Is.EqualTo(false));
                Assert.That(match.Invoke(deck, new[] { cards.GetValue(2), "" }),
                    Is.EqualTo(false));
            }
            finally
            {
                templatesField.SetValue(database, originalTemplates);
            }
        }

        [Test]
        public void YesNoDialogInvokesOnlyTheChosenCallbackAndCloses()
        {
            GameObject host = Track(new GameObject("dialog-host",
                typeof(RectTransform)));
            UAYesNoConfirmationDialog dialog =
                UAYesNoConfirmationDialog.Create(host.transform, "Confirmation");
            int yesCount = 0;
            int noCount = 0;

            dialog.Show("Phase confirmation", "Proceed to the next phase?", "Yes", "No",
                () => yesCount++, () => noCount++);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();

            Assert.That(yesCount, Is.EqualTo(1));
            Assert.That(noCount, Is.Zero);
            Assert.That(dialog.gameObject.activeSelf, Is.False);

            dialog.Show("Phase confirmation", "Proceed to the next phase?", "Yes", "No",
                () => yesCount++, () => noCount++);
            GetField<Button>(dialog, "noButton").onClick.Invoke();

            Assert.That(yesCount, Is.EqualTo(1));
            Assert.That(noCount, Is.EqualTo(1));
            Assert.That(dialog.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator CollapsibleConfirmationKeepsCallbacksWithoutResolving()
        {
            UAYesNoConfirmationDialog dialog = CreateCollapsibleConfirmation();
            int yes = 0;
            int no = 0;
            ShowCollapsibleConfirmation(dialog, "decision:m1:ExtraDraw:0",
                () => yes++, () => no++);
            UACollapsiblePanel panel = ConfirmationPanel(dialog);
            panel.Collapse();
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(yes + no, Is.Zero);
            Assert.That(dialog.transform.Find("Collapsed Status Bar").gameObject.activeSelf,
                Is.True);
            panel.Expand();
            yield return new WaitForSecondsRealtime(0.25f);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(yes, Is.EqualTo(1));
            Assert.That(no, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RuntimeYesNoCollapseFadesContentAndIndependentBackdrop()
        {
            UAYesNoConfirmationDialog dialog = CreateCollapsibleConfirmation();
            ShowCollapsibleConfirmation(dialog, "fade:yes-no", null, null);
            UACollapsiblePanel panel = ConfirmationPanel(dialog);
            CanvasGroup content = dialog.transform.Find("Panel")
                .GetComponent<CanvasGroup>();
            Graphic backdrop = GetField<Graphic>(panel, "backdrop");
            Assert.That(content, Is.Not.Null);
            Assert.That(backdrop, Is.Not.Null);
            Assert.That(backdrop.gameObject, Is.Not.SameAs(dialog.gameObject));
            CanvasGroup shade = backdrop.GetComponent<CanvasGroup>();
            Assert.That(shade, Is.Not.Null);
            Assert.That(dialog.GetComponent<CanvasGroup>(), Is.Null);
            yield return null;

            panel.Collapse();

            Assert.That(content.alpha, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(shade.alpha, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(dialog.transform.Find("Collapsed Status Bar")
                .gameObject.activeSelf, Is.True);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(content.alpha, Is.Zero);
            Assert.That(shade.alpha, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RuntimeMulliganCollapseFadesContentAndIndependentBackdrop()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                decision: new PendingDecisionSnapshot(DecisionKind.Mulligan,
                    new PlayerId(0))));
            GameObject dialog = GetField<GameObject>(fixture.Presenter,
                "mulliganDialog");
            UACollapsiblePanel panel = dialog.GetComponent<UACollapsiblePanel>();
            CanvasGroup content = dialog.transform.Find("Panel")
                .GetComponent<CanvasGroup>();
            Graphic backdrop = GetField<Graphic>(panel, "backdrop");
            Assert.That(content, Is.Not.Null);
            Assert.That(backdrop, Is.Not.Null);
            Assert.That(backdrop.gameObject, Is.Not.SameAs(dialog));
            CanvasGroup shade = backdrop.GetComponent<CanvasGroup>();
            Assert.That(shade, Is.Not.Null);
            Assert.That(dialog.GetComponent<CanvasGroup>(), Is.Null);
            yield return null;

            panel.Collapse();

            Assert.That(content.alpha, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(shade.alpha, Is.GreaterThan(0f).And.LessThan(1f));
            Assert.That(dialog.transform.Find("Collapsed Status Bar")
                .gameObject.activeSelf, Is.True);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(content.alpha, Is.Zero);
            Assert.That(shade.alpha, Is.Zero);
        }

        [Test]
        public void CollapsibleConfirmationSameIdRetainsCollapseAndDisabledButtons()
        {
            UAYesNoConfirmationDialog dialog = CreateCollapsibleConfirmation();
            int old = 0;
            int refreshed = 0;
            ShowCollapsibleConfirmation(dialog, "same", () => old++, null);
            UACollapsiblePanel panel = ConfirmationPanel(dialog);
            GetField<Button>(dialog, "yesButton").interactable = false;
            GetField<Button>(dialog, "noButton").interactable = false;
            panel.Collapse();
            ShowCollapsibleConfirmation(dialog, "same", () => refreshed++, null);
            Assert.That(panel.IsCollapsed, Is.True);
            panel.Expand();
            Assert.That(GetField<Button>(dialog, "yesButton").interactable, Is.False);
            Assert.That(GetField<Button>(dialog, "noButton").interactable, Is.False);
            GetField<Button>(dialog, "yesButton").interactable = true;
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(old, Is.Zero);
            Assert.That(refreshed, Is.EqualTo(1));
        }

        [Test]
        public void CollapsibleConfirmationNewIdExpandsAndHideClearsOperationAndCallbacks()
        {
            UAYesNoConfirmationDialog dialog = CreateCollapsibleConfirmation();
            int callbacks = 0;
            ShowCollapsibleConfirmation(dialog, "old", () => callbacks++, () => callbacks++);
            UACollapsiblePanel panel = ConfirmationPanel(dialog);
            panel.Collapse();
            ShowCollapsibleConfirmation(dialog, "new", () => callbacks++, () => callbacks++);
            Assert.That(panel.IsCollapsed, Is.False);
            Assert.That(panel.OperationId, Is.EqualTo("new"));
            panel.Collapse();
            dialog.Hide();
            Assert.That(panel.IsOpen, Is.False);
            Assert.That(panel.OperationId, Is.Null);
            Assert.That(panel.IsCollapsed, Is.False);
            Assert.That(GetField<Action>(dialog, "onYes"), Is.Null);
            Assert.That(GetField<Action>(dialog, "onNo"), Is.Null);
            Assert.That(GetField<Button>(dialog, "yesButton").interactable, Is.False);
            Assert.That(GetField<Button>(dialog, "noButton").interactable, Is.False);
            Assert.That(dialog.transform.Find("Collapsed Status Bar").gameObject.activeSelf,
                Is.False);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            GetField<Button>(dialog, "noButton").onClick.Invoke();
            Assert.That(callbacks, Is.Zero);
        }

        [Test]
        public void CollapsibleConfirmationDirectDisableClearsOldCallback()
        {
            UAYesNoConfirmationDialog dialog = CreateCollapsibleConfirmation();
            int callbacks = 0;
            ShowCollapsibleConfirmation(dialog, "old", () => callbacks++, null);
            UACollapsiblePanel panel = ConfirmationPanel(dialog);
            panel.Collapse();
            dialog.gameObject.SetActive(false);
            Assert.That(panel.OperationId, Is.Null);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(callbacks, Is.Zero);
        }

        [TestCase("block")]
        [TestCase("extra-draw")]
        [TestCase("mulligan")]
        public void CollapsibleConfirmationBattleDecisionsKeepStableIdAndDoNotSendCommands(
            string kind)
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            int seat = kind == "block" ? 1 : 0;
            adapter.Configure(commands.Add, seat);
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(seat));
            SetField(fixture.Presenter, "inputAdapter", adapter);
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1);
            PlayerSnapshot Decision(long revision, string match = "presentation-test",
                string attacker = "attacker") => kind == "block"
                ? Snapshot(revision, Player(0), Player(1), UAPhase.Attack,
                    pendingAttack: new PendingAttackSnapshot(new PlayerId(0),
                        new PlayerId(1), attacker, null, 1),
                    attackStep: AttackStep.AwaitingBlockDecision, matchId: match)
                : Snapshot(revision, Player(0), Player(1), UAPhase.Draw,
                    decision: new PendingDecisionSnapshot(kind == "mulligan"
                        ? DecisionKind.Mulligan : DecisionKind.ExtraDraw,
                        new PlayerId(0)), matchId: match);
            fixture.Presenter.ApplySnapshot(Decision(1));
            UAYesNoConfirmationDialog dialog = kind == "mulligan" ? null :
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    kind == "block" ? "blockDecisionDialog" : "extraDrawDialog");
            GameObject root = kind == "mulligan"
                ? GetField<GameObject>(fixture.Presenter, "mulliganDialog")
                : dialog.gameObject;
            UACollapsiblePanel panel = root.GetComponent<UACollapsiblePanel>();
            Assert.That(panel, Is.Not.Null, "Every battle confirmation must attach a panel.");
            string expected = kind == "block" ? "block:presentation-test:attacker:1"
                : kind == "mulligan" ? "decision:presentation-test:0:Mulligan"
                : "decision:presentation-test:ExtraDraw:0";
            Assert.That(panel.OperationId, Is.EqualTo(expected));
            panel.Collapse();
            fixture.Presenter.ApplySnapshot(Decision(2));
            Assert.That(panel.IsCollapsed, Is.True);
            Assert.That(commands, Is.Empty);
            panel.Expand();
            Assert.That(commands, Is.Empty);
            panel.Collapse();
            fixture.Presenter.ApplySnapshot(Decision(3, "next-match", "next-attacker"));
            Assert.That(panel.IsOpen, Is.True);
            Assert.That(panel.IsCollapsed, Is.False);
            panel.Collapse();
            fixture.Presenter.BeginRecovery();
            Assert.That(panel.OperationId, Is.Null);
            Assert.That(root.activeSelf, Is.False);
            foreach (Button button in root.GetComponentsInChildren<Button>(true)
                .Where(button => button.name != "Collapse Button" &&
                    button.name != "Expand Button"))
                button.onClick.Invoke();
            Assert.That(commands, Is.Empty, "Recovery must discard old callbacks.");
            fixture.Presenter.ApplyRecoverySnapshot(Decision(3, "next-match", "next-attacker"));
            Assert.That(panel.IsOpen, Is.True);
            Assert.That(panel.IsCollapsed, Is.False);
            panel.Collapse();
            fixture.Presenter.ApplyRecoverySnapshot(Decision(3, "next-match", "next-attacker"));
            Assert.That(panel.IsCollapsed, Is.False,
                "Direct recovery must reset even the same operation.");
            panel.Collapse();
            fixture.Presenter.enabled = false;
            Assert.That(panel.OperationId, Is.Null);
            Assert.That(root.activeSelf, Is.False);
        }

        [Test]
        public void MulliganNewOperationReplacesOldButtonListeners()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);

            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                decision: new PendingDecisionSnapshot(DecisionKind.Mulligan,
                    new PlayerId(0))));
            GameObject dialog = GetField<GameObject>(fixture.Presenter,
                "mulliganDialog");
            UACollapsiblePanel panel = dialog.GetComponent<UACollapsiblePanel>();
            Assert.That(panel.OperationId,
                Is.EqualTo("decision:presentation-test:0:Mulligan"));

            adapter.Configure(commands.Add, 1);
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(1));
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
                decision: new PendingDecisionSnapshot(DecisionKind.Mulligan,
                    new PlayerId(1))));
            Assert.That(dialog.activeSelf, Is.True);
            Assert.That(panel.OperationId,
                Is.EqualTo("decision:presentation-test:1:Mulligan"));

            GetField<Button>(fixture.Presenter, "mulliganRedrawButton")
                .onClick.Invoke();
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<DecideMulliganCommand>());
            Assert.That(((DecideMulliganCommand)commands[0]).Redraw, Is.True);
        }

        [Test]
        public void CollapsibleConfirmationAttackEndKeepsIdAndRecoveryExpands()
        {
            GameObject root = Track(new GameObject("attack-end-collapse"));
            UAEffectSessionPresenter effect = root.AddComponent<UAEffectSessionPresenter>();
            UAInputCommandAdapter adapter = root.AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(effect, "inputAdapter", adapter);
            EffectSessionSnapshot session = CreateCardSession("attack-session",
                EffectSessionKind.Generic, "activate", EffectChoiceKind.Option,
                true, new EffectSessionCandidateSnapshot("yes", null, "yes"));
            SetAutoProperty(session, "RuleId", "system.attack-end.activation");
            effect.ApplySnapshot(session, new PlayerId(0));
            UAYesNoConfirmationDialog dialog = GetField<UAYesNoConfirmationDialog>(
                effect, "attackEndDialog");
            UACollapsiblePanel panel = ConfirmationPanel(dialog);
            Assert.That(panel.OperationId, Is.EqualTo(
                $"effect:{session.Id}:{session.Step}:{session.StepId}:attack-end"));
            panel.Collapse();
            effect.ApplySnapshot(session, new PlayerId(0));
            Assert.That(panel.IsCollapsed, Is.True);
            Assert.That(commands, Is.Empty);
            panel.Expand();
            Assert.That(commands, Is.Empty);
            panel.Collapse();
            effect.ApplyRecoverySnapshot(session, new PlayerId(0));
            Assert.That(panel.IsCollapsed, Is.False);
            panel.Collapse();
            effect.enabled = false;
            Assert.That(panel.OperationId, Is.Null);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Is.Empty);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void CollapsibleConfirmationPhaseUsesStableAuthoritativeOrLocalId(bool authoritative)
        {
            if (authoritative)
                CheckPhaseConfirmationId(true);
            else
                WithLocalPhaseRules(_ => CheckPhaseConfirmationId(false));
        }

        private void CheckPhaseConfirmationId(bool authoritative)
        {
            var commands = new List<MatchCommand>();
            if (authoritative)
                CreatePhaseAdapter(commands, UAPhase.Main);
            Component section = CreatePhaseSection(out Button selectButton);
            OpenEndPhase(section, selectButton);
            UAYesNoConfirmationDialog dialog = GetField<UAYesNoConfirmationDialog>(
                section, "phaseConfirmationDialog");
            UACollapsiblePanel panel = ConfirmationPanel(dialog);
            Assert.That(panel.OperationId, Is.EqualTo(authoritative
                ? "phase:presentation-test:1:0:End" : "phase:local:Draw:End"));
            panel.Collapse();
            OpenEndPhase(section, selectButton);
            Assert.That(panel.IsCollapsed, Is.True);
            Assert.That(commands, Is.Empty);
            panel.Expand();
            GetField<Button>(dialog, "noButton").onClick.Invoke();
            Assert.That(panel.OperationId, Is.Null);
            OpenEndPhase(section, selectButton);
            panel.Collapse();
            ((Behaviour)section).enabled = false;
            Assert.That(panel.OperationId, Is.Null);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Is.Empty);
        }

        private UAYesNoConfirmationDialog CreateCollapsibleConfirmation() =>
            UAYesNoConfirmationDialog.Create(Track(new GameObject("confirmation-host",
                typeof(RectTransform))).transform, "Confirmation");

        private static UACollapsiblePanel ConfirmationPanel(UAYesNoConfirmationDialog dialog)
        {
            PropertyInfo property = dialog.GetType().GetProperty("CollapsiblePanel");
            Assert.That(property, Is.Not.Null, "Dialog must expose its collapsible panel.");
            UACollapsiblePanel panel = property.GetValue(dialog) as UACollapsiblePanel;
            Assert.That(panel, Is.Not.Null);
            return panel;
        }

        private static void ShowCollapsibleConfirmation(UAYesNoConfirmationDialog dialog,
            string operationId, Action yes, Action no)
        {
            MethodInfo show = dialog.GetType().GetMethod("Show", new[]
            {
                typeof(string), typeof(string), typeof(string), typeof(string),
                typeof(string), typeof(Action), typeof(Action), typeof(string)
            });
            Assert.That(show, Is.Not.Null, "Dialog needs the stable operation ID overload.");
            show.Invoke(dialog, new object[] { operationId, "AP draw", "Draw?", "Yes",
                "No", yes, no, "Waiting" });
        }

        [Test]
        public void RejectedDeckSaveShowsExactErrorAndKeepsDeckCount()
        {
            Type managerType = Type.GetType("UADeckManager, Assembly-CSharp", true);
            Type builderType = Type.GetType("UADeckBuilderUI, Assembly-CSharp", true);
            Component manager = Track(new GameObject("invalid-deck"))
                .AddComponent(managerType);
            object[] validation = { "Unsaved deck", null };
            Assert.That((bool)managerType.GetMethod("SaveDeck")
                .Invoke(manager, validation), Is.False);
            string error = (string)validation[1];
            Assert.That(error, Is.Not.Empty);

            GameObject host = Track(new GameObject("deck-builder-host",
                typeof(RectTransform), typeof(Canvas)));
            Component builder = host.AddComponent(builderType);
            TMP_InputField deckName = Track(new GameObject("deck-name",
                typeof(RectTransform), typeof(TMP_InputField)))
                .GetComponent<TMP_InputField>();
            deckName.text = "Unsaved deck";
            TextMeshProUGUI count = Track(new GameObject("deck-count",
                typeof(RectTransform), typeof(TextMeshProUGUI)))
                .GetComponent<TextMeshProUGUI>();
            count.text = "0 / 50";
            builderType.GetField("deckManager").SetValue(builder, manager);
            builderType.GetField("deckNameInput").SetValue(builder, deckName);
            builderType.BaseType.GetField("deckCountText").SetValue(builder, count);

            builderType.GetMethod("OnSaveDeck", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(builder, null);

            Transform dialog = host.transform.Find("Deck save error");
            Assert.That(dialog, Is.Not.Null);
            Assert.That(dialog.gameObject.activeSelf, Is.True);
            Assert.That(dialog.Find("Panel/Description")
                .GetComponent<TMP_Text>().text, Is.EqualTo(error));
            Assert.That(dialog.Find("Panel/Title")
                .GetComponent<TMP_Text>().text, Is.EqualTo("Deck not saved"));
            Assert.That(dialog.Find("Panel/Yes Button/Label")
                .GetComponent<TMP_Text>().text, Is.EqualTo("Close"));
            Assert.That(dialog.Find("Panel/No Button").gameObject.activeSelf,
                Is.False);
            Assert.That(((RectTransform)dialog.Find("Panel/Yes Button"))
                .anchoredPosition.x, Is.Zero);
            Assert.That(count.text, Is.EqualTo("0 / 50"));
            dialog.Find("Panel/Yes Button").GetComponent<Button>()
                .onClick.Invoke();
            Assert.That(dialog.gameObject.activeSelf, Is.False);
            Assert.That(count.text, Is.EqualTo("0 / 50"));

            UAYesNoConfirmationDialog confirmation =
                dialog.GetComponent<UAYesNoConfirmationDialog>();
            confirmation.Show("Confirm", "Continue?", "Yes", "No",
                null, null);
            Assert.That(dialog.Find("Panel/No Button").gameObject.activeSelf,
                Is.True);
            Assert.That(((RectTransform)dialog.Find("Panel/Yes Button"))
                .anchoredPosition.x, Is.EqualTo(-178f));
            confirmation.Hide();

            builderType.BaseType.GetField("deckContentParent").SetValue(
                builder, Track(new GameObject("deck-content")).transform);
            count.text = "stale";
            builderType.GetMethod("RefreshDeckUI", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(builder, null);
            Assert.That(count.text, Is.EqualTo("0 / 50"));
        }

        [Test]
        public void NewRevisionReusesMovesAndRemovesVisualCards()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            CardSnapshot moving = Card("moving", "DEF/MOVE", null, 0,
                CardZone.Hand, 0);
            CardSnapshot removed = Card("removed", "DEF/REMOVE", null, 0,
                CardZone.Hand, 1);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(moving, removed)), Player(1)));

            Transform original = FindPresented(fixture.PlayerHand, "moving");
            Transform removedVisual = FindPresented(fixture.PlayerHand,
                "removed");
            Assert.That(original, Is.Not.Null);
            Assert.That(removedVisual, Is.Not.Null);

            CardSnapshot moved = Card("moving", "DEF/MOVE", null, 0,
                CardZone.FrontLine, 0, CardOrientation.Rested);
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(moved)), Player(1)));

            Assert.That(FindPresented(fixture.PlayerFront, "moving"),
                Is.SameAs(original));
            Assert.That(original.localEulerAngles.z,
                Is.EqualTo(90f).Within(0.1f));
            Assert.That(removedVisual == null ||
                !removedVisual.gameObject.activeSelf, Is.True,
                "Visual absent from the authoritative snapshot must be recycled.");
        }

        [Test]
        public void MainSnapshotShowsBlueHandAndGoldMainOutlinesOnlyLocally()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseGraphicCardPrefab(fixture.Presenter);
            CardSnapshot hand = Card("hand-action", "DEF/HAND", null, 0,
                CardZone.Hand, 0);
            CardSnapshot idleHand = Card("hand-idle", "DEF/IDLE", null, 0,
                CardZone.Hand, 1);
            CardSnapshot front = Card("front-action", "DEF/FRONT", null, 0,
                CardZone.FrontLine, 0);
            CardSnapshot energy = Card("energy-action", "DEF/ENERGY", null,
                0, CardZone.EnergyLine, 0);
            CardSnapshot opponent = Card("opponent-action", "DEF/OPP", null,
                1, CardZone.FrontLine, 0);

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(hand, idleHand), front: Zone(front),
                    energy: Zone(energy)),
                Player(1, front: Zone(opponent)),
                playableHand: new[] { "hand-action" },
                activatableMain: new[] { "front-action", "energy-action",
                    "opponent-action" }));
            Transform handVisual = FindPresented(fixture.PlayerHand,
                "hand-action");
            Image originalBorder = handVisual.Find("ActionableOutline")
                ?.GetComponent<Image>();
            Assert.That(originalBorder, Is.Not.Null);
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, hand: Zone(hand, idleHand), front: Zone(front),
                    energy: Zone(energy)),
                Player(1, front: Zone(opponent)),
                playableHand: new[] { "hand-action" },
                activatableMain: new[] { "front-action", "energy-action",
                    "opponent-action" }));
            Transform reconciledVisual = FindPresented(fixture.PlayerHand,
                "hand-action");
            Assert.That(reconciledVisual, Is.SameAs(handVisual));
            Assert.That(reconciledVisual.Find("ActionableOutline")
                ?.GetComponent<Image>(), Is.SameAs(originalBorder));

            AssertActionableOutline(fixture.PlayerHand, "hand-action",
                new Color32(0, 200, 255, 255));
            AssertNoEnabledOutline(fixture.PlayerHand, "hand-idle");
            AssertActionableOutline(fixture.PlayerFront, "front-action",
                new Color32(255, 196, 64, 255));
            AssertActionableOutline(fixture.PlayerEnergy, "energy-action",
                new Color32(255, 196, 64, 255));
            AssertNoEnabledOutline(fixture.OpponentFront, "opponent-action");
        }

        [Test]
        public void UsableEventShowsGreenOutlineAndClearsWhenNoLongerAvailable()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseGraphicCardPrefab(fixture.Presenter);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            adapter.Configure(_ => { }, 0);
            SetField(adapter, "localCardTypeResolver", new RecordingCardTypeResolver(
                new Dictionary<string, CardType>
                {
                    ["DEF/EVENT"] = CardType.Event,
                    ["DEF/CHARACTER"] = CardType.Character,
                    ["DEF/FIELD"] = CardType.Field
                }));
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot usable = Card("usable-event", "DEF/EVENT", null,
                0, CardZone.Hand, 0);
            CardSnapshot blocked = Card("blocked-event", "DEF/EVENT", null,
                0, CardZone.Hand, 1);
            CardSnapshot character = Card("character", "DEF/CHARACTER", null,
                0, CardZone.Hand, 2);
            CardSnapshot field = Card("field", "DEF/FIELD", null,
                0, CardZone.Hand, 3);
            PlayerStateSnapshot player = Player(0,
                hand: Zone(usable, blocked, character, field));

            fixture.Presenter.ApplySnapshot(Snapshot(1, player, Player(1),
                playableHand: new[] { "usable-event", "character", "field" }));

            AssertActionableOutline(fixture.PlayerHand, "usable-event",
                new Color32(64, 220, 120, 255));
            AssertNoEnabledOutline(fixture.PlayerHand, "blocked-event");
            AssertActionableOutline(fixture.PlayerHand, "character",
                new Color32(0, 200, 255, 255));
            AssertActionableOutline(fixture.PlayerHand, "field",
                new Color32(0, 200, 255, 255));

            fixture.Presenter.ApplySnapshot(Snapshot(2, player, Player(1),
                playableHand: new[] { "character", "field" }));
            AssertNoEnabledOutline(fixture.PlayerHand, "usable-event");
        }

        [Test]
        public void ActionableOutlinesAreFullyReplacedAndClearedAtBoundaries()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseGraphicCardPrefab(fixture.Presenter);
            CardSnapshot hand = Card("hand-action", "DEF/HAND", null, 0,
                CardZone.Hand, 0);
            CardSnapshot front = Card("front-action", "DEF/FRONT", null, 0,
                CardZone.FrontLine, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(hand), front: Zone(front)), Player(1),
                playableHand: new[] { "hand-action" },
                activatableMain: new[] { "front-action" }));
            Transform handVisual = FindPresented(fixture.PlayerHand,
                "hand-action");
            Transform frontVisual = FindPresented(fixture.PlayerFront,
                "front-action");
            Assert.That(EnabledOutline(handVisual), Is.True);
            Assert.That(EnabledOutline(frontVisual), Is.True);

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, hand: Zone(hand), front: Zone(front)), Player(1),
                UAPhase.Main, new PlayerId(1),
                playableHand: Array.Empty<string>(),
                activatableMain: Array.Empty<string>()));
            Assert.That(EnabledOutline(handVisual), Is.False);
            Assert.That(EnabledOutline(frontVisual), Is.False);

            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, hand: Zone(hand)), Player(1),
                playableHand: new[] { "hand-action" }));
            Assert.That(EnabledOutline(handVisual), Is.True);
            fixture.Presenter.BeginRecovery();
            Assert.That(EnabledOutline(handVisual), Is.False);
            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(4,
                Player(0, hand: Zone(hand)), Player(1),
                playableHand: new[] { "hand-action" }));
            Assert.That(EnabledOutline(handVisual), Is.True);

            fixture.Presenter.ApplySnapshot(Snapshot(5,
                Player(0, hand: Zone(hand)), Player(1),
                decision: new PendingDecisionSnapshot(DecisionKind.ExtraDraw,
                    new PlayerId(0)),
                playableHand: new[] { "hand-action" }));
            Assert.That(EnabledOutline(handVisual), Is.False);

            fixture.Presenter.ApplySnapshot(Snapshot(6,
                Player(0), Player(1), playableHand: Array.Empty<string>(),
                activatableMain: Array.Empty<string>()));
            Assert.That(handVisual == null || !handVisual.gameObject.activeSelf,
                Is.True);

            fixture.Presenter.ApplySnapshot(Snapshot(7,
                Player(0), Player(1), playableHand: Array.Empty<string>(),
                matchId: "new-match"));
            Assert.That(handVisual == null || !handVisual.gameObject.activeSelf,
                Is.True);
        }

        [Test]
        public void ActionableOutlinesDoNotReplaceAttackSelectionOutline()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseGraphicCardPrefab(fixture.Presenter);
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(1));
            CardSnapshot reservedLife = Card(null, null, "reserved-back",
                1, CardZone.Life, 0);
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1,
                new[] { "reserved-back" });

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0), Player(1, life: Zone(reservedLife)),
                UAPhase.Attack, new PlayerId(0),
                pendingAttack: pending,
                attackStep: AttackStep.AttackEnd));

            Transform visual = FindPresented(fixture.PlayerLife,
                "reserved-back");
            Outline outline = visual.GetComponentsInChildren<Outline>(true)
                .Single(item => item.enabled);
            Assert.That(outline.effectColor,
                Is.EqualTo(new Color(1f, 0.74f, 0.12f, 1f)));
        }

        [TestCase(0, 0)]
        [TestCase(0, 1)]
        [TestCase(1, 0)]
        [TestCase(1, 1)]
        public void CurrentAttackerStaysHighlightedForEitherViewer(int localSeat, int attackingSeat)
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseProductionBattleCardPrefab(fixture.Presenter);
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(localSeat));
            CardSnapshot attacker = Card("attacker", "DEF/SAME", null, attackingSeat,
                CardZone.FrontLine, 0, CardOrientation.Rested);
            CardSnapshot other = Card("other", "DEF/SAME", null, attackingSeat,
                CardZone.FrontLine, 1);
            var pending = new PendingAttackSnapshot(new PlayerId(attackingSeat),
                new PlayerId(1 - attackingSeat), "attacker", null, 1);
            Transform front = attackingSeat == localSeat ? fixture.PlayerFront : fixture.OpponentFront;
            long revision = 0;
            foreach (AttackStep step in new[] { AttackStep.AwaitingBlockDecision,
                AttackStep.SelectingBlocker, AttackStep.AttackEnd })
            {
                fixture.Presenter.ApplySnapshot(Snapshot(++revision,
                    attackingSeat == 0 ? Player(0, front: Zone(attacker, other)) : Player(0),
                    attackingSeat == 1 ? Player(1, front: Zone(attacker, other)) : Player(1),
                    UAPhase.Attack, new PlayerId(attackingSeat), pendingAttack: pending,
                    attackStep: step));
                AssertActionableOutline(front, "attacker", new Color32(255, 96, 64, 255));
                AssertNoEnabledOutline(front, "other");
            }

            fixture.Presenter.ApplySnapshot(Snapshot(++revision,
                attackingSeat == 0 ? Player(0, front: Zone(attacker, other)) : Player(0),
                attackingSeat == 1 ? Player(1, front: Zone(attacker, other)) : Player(1),
                UAPhase.Attack, new PlayerId(attackingSeat)));
            AssertNoEnabledOutline(front, "attacker");
        }

        [Test]
        public void AttackerHighlightRestoresAfterRecoveryAndClearsWhenAttackerLeavesFrontLine()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseProductionBattleCardPrefab(fixture.Presenter);
            var adapter = fixture.Presenter.gameObject.AddComponent<UAInputCommandAdapter>();
            adapter.Configure(_ => { }, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot attacker = Card("attacker", "DEF/ATTACKER", null, 1,
                CardZone.FrontLine, 0, CardOrientation.Rested);
            var pending = new PendingAttackSnapshot(new PlayerId(1), new PlayerId(0),
                "attacker", null, 1);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1, front: Zone(attacker)),
                UAPhase.Attack, new PlayerId(1), pendingAttack: pending,
                attackStep: AttackStep.AwaitingBlockDecision));
            adapter.SetInputEnabled(false);
            AssertActionableOutline(fixture.OpponentFront, "attacker", new Color32(255, 96, 64, 255));
            fixture.Presenter.BeginRecovery();
            AssertNoEnabledOutline(fixture.OpponentFront, "attacker");
            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(2, Player(0), Player(1, front: Zone(attacker)),
                UAPhase.Attack, new PlayerId(1), pendingAttack: pending,
                attackStep: AttackStep.AwaitingBlockDecision));
            AssertActionableOutline(fixture.OpponentFront, "attacker", new Color32(255, 96, 64, 255));

            fixture.Presenter.ApplySnapshot(Snapshot(3, Player(0),
                Player(1, outside: Zone(Card("attacker", "DEF/ATTACKER", null, 1, CardZone.Outside, 0))),
                UAPhase.Attack, new PlayerId(1), pendingAttack: pending,
                attackStep: AttackStep.AttackEnd));
            AssertNoEnabledOutline(fixture.OpponentOutside, "attacker");
        }

        [Test]
        public void InputEnabledRefreshPreservesMainActionableOutlines()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseGraphicCardPrefab(fixture.Presenter);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            adapter.Configure(_ => { }, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot hand = Card("hand-action", "DEF/HAND", null, 0,
                CardZone.Hand, 0);
            CardSnapshot front = Card("front-action", "DEF/FRONT", null, 0,
                CardZone.FrontLine, 0);

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(hand), front: Zone(front)), Player(1),
                playableHand: new[] { "hand-action" },
                activatableMain: new[] { "front-action" }));
            Transform handVisual = FindPresented(fixture.PlayerHand,
                "hand-action");
            Transform frontVisual = FindPresented(fixture.PlayerFront,
                "front-action");
            Assert.That(EnabledOutline(handVisual), Is.True);
            Assert.That(EnabledOutline(frontVisual), Is.True);

            adapter.SetInputEnabled(true);

            Assert.That(EnabledOutline(handVisual), Is.True);
            Assert.That(EnabledOutline(frontVisual), Is.True);
        }

        [Test]
        public void MainActionOutlinesClearWhenPhaseChanges()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseGraphicCardPrefab(fixture.Presenter);
            CardSnapshot hand = Card("phase-hand", "DEF/HAND", null, 0,
                CardZone.Hand, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(hand)), Player(1),
                playableHand: new[] { "phase-hand" }));
            Transform visual = FindPresented(fixture.PlayerHand, "phase-hand");
            Assert.That(EnabledOutline(visual), Is.True);

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, hand: Zone(hand)), Player(1), UAPhase.Attack,
                new PlayerId(0)));

            Assert.That(EnabledOutline(visual), Is.False);
        }

        [Test]
        public void MainActionOutlinesClearWhenPendingEffectSessionAppears()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseGraphicCardPrefab(fixture.Presenter);
            CardSnapshot hand = Card("effect-hand", "DEF/HAND", null, 0,
                CardZone.Hand, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(hand)), Player(1),
                playableHand: new[] { "effect-hand" }));
            Transform visual = FindPresented(fixture.PlayerHand, "effect-hand");
            Assert.That(EnabledOutline(visual), Is.True);

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, hand: Zone(hand)), Player(1),
                effectSession: CreateCardSession("pending",
                    EffectSessionKind.Generic,
                    new EffectSessionCandidateSnapshot("candidate", null,
                        null)),
                playableHand: new[] { "effect-hand" }));

            Assert.That(EnabledOutline(visual), Is.False);
        }

        [Test]
        public void CompletedMainSnapshotClearsActionableOutlines()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseGraphicCardPrefab(fixture.Presenter);
            CardSnapshot hand = Card("completed-hand", "DEF/HAND", null, 0,
                CardZone.Hand, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(hand)), Player(1),
                playableHand: new[] { "completed-hand" }));
            Transform visual = FindPresented(fixture.PlayerHand,
                "completed-hand");
            Assert.That(EnabledOutline(visual), Is.True);

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, hand: Zone(hand)), Player(1),
                outcome: MatchOutcome.PlayerZeroWon,
                playableHand: new[] { "completed-hand" }));

            Assert.That(EnabledOutline(visual), Is.False);
        }

        [Test]
        public void LocalEventCardWithoutAvailabilityIdHasNoActionableOutline()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseGraphicCardPrefab(fixture.Presenter);
            CardSnapshot eventCard = Card("event-hand", "DEF/EVENT", null, 0,
                CardZone.Hand, 0);

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(eventCard)), Player(1)));

            Assert.That(EnabledOutline(FindPresented(fixture.PlayerHand,
                "event-hand")), Is.False);
        }

        [Test]
        public void RemovedVisualClearsItsActionableOutline()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseGraphicCardPrefab(fixture.Presenter);
            CardSnapshot hand = Card("removed-hand", "DEF/HAND", null, 0,
                CardZone.Hand, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(hand)), Player(1),
                playableHand: new[] { "removed-hand" }));
            Transform visual = FindPresented(fixture.PlayerHand,
                "removed-hand");
            Assert.That(EnabledOutline(visual), Is.True);

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0), Player(1)));

            Assert.That(visual == null || !visual.gameObject.activeSelf,
                Is.True);
        }

        [Test]
        public void NewMatchResetClearsActionableOutline()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseGraphicCardPrefab(fixture.Presenter);
            CardSnapshot hand = Card("new-match-hand", "DEF/HAND", null, 0,
                CardZone.Hand, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(hand)), Player(1),
                playableHand: new[] { "new-match-hand" }));
            Transform visual = FindPresented(fixture.PlayerHand,
                "new-match-hand");
            Assert.That(EnabledOutline(visual), Is.True);

            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                matchId: "new-match"));

            Assert.That(visual, Is.Not.Null);
            Assert.That(EnabledOutline(visual), Is.False);
            Assert.That(visual.parent, Is.Null);
        }

        [Test]
        public void CompletedAttackShowsActionableAttackPhaseWithoutAttackEnd()
        {
            PresenterFixture fixture = CreatePresenterFixture();

            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0),
                attackStep: AttackStep.None));

            Assert.That(fixture.Status.text, Does.StartWith("Attack phase"));
            Assert.That(fixture.Status.text, Does.Not.Contain("AttackEnd"));
        }

        [UnityTest]
        public IEnumerator AttackEndActivationUsesEnglishYesNoAndRecovers()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter effect = fixture.Presenter.gameObject
                .AddComponent<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            var cardView = new RecordingEffectCardView();
            var optionView = new RecordingEffectOptionView();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            SetField(effect, "inputAdapter", adapter);
            SetField(effect, "cardSelectionView", cardView);
            SetField(effect, "optionSelectionView", optionView);
            EffectSessionSnapshot activation = CreateCardSession(
                "attack-end-activation", EffectSessionKind.Generic,
                "activate", EffectChoiceKind.Option, true,
                new EffectSessionCandidateSnapshot("opaque-yes", null,
                    "yes"));
            SetAutoProperty(activation, "RuleId",
                "system.attack-end.activation");

            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), effectSession: activation,
                attackStep: AttackStep.AttackEnd));

            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(effect,
                    "attackEndDialog");
            Assert.That(GetField<TMP_Text>(dialog, "titleText").text,
                Is.EqualTo("Attack end effect"));
            Assert.That(GetField<TMP_Text>(dialog, "descriptionText").text,
                Is.EqualTo("Activate this effect?"));
            Assert.That(GetField<TMP_Text>(dialog, "yesButtonText").text,
                Is.EqualTo("Yes"));
            Assert.That(GetField<TMP_Text>(dialog, "noButtonText").text,
                Is.EqualTo("No"));
            Assert.That(cardView.OpenCount, Is.Zero);
            Assert.That(optionView.OpenCount, Is.Zero);

            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), effectSession: activation,
                attackStep: AttackStep.AttackEnd));
            Assert.That(fixture.Presenter.GetComponentsInChildren<
                UAYesNoConfirmationDialog>(true), Has.Length.EqualTo(1));
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands[0], Is.TypeOf<ChooseOptionCommand>());
            Assert.That(((ChooseOptionCommand)commands[0]).OptionToken,
                Is.EqualTo("opaque-yes"));

            fixture.Presenter.BeginRecovery();
            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(2, Player(0),
                Player(1), UAPhase.Attack, new PlayerId(0),
                effectSession: activation, attackStep: AttackStep.AttackEnd));
            Assert.That(dialog.gameObject.activeSelf, Is.True);
            GetField<Button>(dialog, "noButton").onClick.Invoke();
            Assert.That(commands[1], Is.TypeOf<CancelOptionalChoiceCommand>());

            EffectSessionSnapshot source = CreateCardSession(
                "attack-end-source", EffectSessionKind.Generic, "source",
                EffectChoiceKind.Cards, false,
                new EffectSessionCandidateSnapshot("public-source", "DEF/A",
                    "A"));
            SetAutoProperty(source, "RuleId", "system.attack-end.source");
            fixture.Presenter.ApplySnapshot(Snapshot(3, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), effectSession: source,
                attackStep: AttackStep.AttackEnd));
            Assert.That(cardView.Request.Title,
                Is.EqualTo("Choose an attack end effect"));
            Assert.That(dialog.gameObject.activeSelf, Is.False);

            SetAutoProperty(activation, "Owner", new PlayerId(1));
            fixture.Presenter.ApplySnapshot(Snapshot(4, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), effectSession: activation,
                attackStep: AttackStep.AttackEnd));
            Assert.That(dialog.gameObject.activeSelf, Is.False,
                "Only the authoritative session owner may see the dialog.");

            SetAutoProperty(activation, "Owner", new PlayerId(0));
            fixture.Presenter.ApplySnapshot(Snapshot(5, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), effectSession: activation,
                attackStep: AttackStep.AttackEnd));
            fixture.Presenter.gameObject.SetActive(false);
            yield return null;
            Assert.That(dialog.gameObject.activeSelf, Is.False);
            fixture.Presenter.gameObject.SetActive(true);
            yield return null;
            Assert.That(dialog.gameObject.activeSelf, Is.False,
                "Re-enabling waits for the next authoritative snapshot.");
            fixture.Presenter.ApplySnapshot(Snapshot(6, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), effectSession: activation,
                attackStep: AttackStep.AttackEnd));
            Assert.That(dialog.gameObject.activeSelf, Is.True,
                "The next authoritative owner snapshot reopens the dialog.");
            UnityEngine.Object.Destroy(fixture.Presenter.gameObject);
            yield return null;
            Assert.That(dialog == null, Is.True);
        }

        [Test]
        public void AttackEndDialogSkipsDisabledLocalRaycaster()
        {
            GameObject activeHost = Track(new GameObject(
                "Active Attack End Canvas", typeof(RectTransform),
                typeof(Canvas), typeof(GraphicRaycaster)));
            activeHost.GetComponent<Canvas>().renderMode =
                RenderMode.ScreenSpaceOverlay;
            GameObject disabledHost = Track(new GameObject(
                "Disabled Attack End Canvas", typeof(RectTransform),
                typeof(Canvas), typeof(GraphicRaycaster)));
            disabledHost.transform.SetParent(activeHost.transform, false);
            disabledHost.GetComponent<GraphicRaycaster>().enabled = false;
            GameObject owner = Track(new GameObject(
                "Attack End Presenter With Disabled Raycaster"));
            owner.transform.SetParent(disabledHost.transform, false);
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            adapter.Configure(_ => { }, 0);
            UAEffectSessionPresenter effect =
                owner.AddComponent<UAEffectSessionPresenter>();
            SetField(effect, "inputAdapter", adapter);
            EffectSessionSnapshot attackEnd = CreateCardSession(
                "disabled-raycaster-attack-end", EffectSessionKind.Generic,
                "activate", EffectChoiceKind.Option, true,
                new EffectSessionCandidateSnapshot(
                    "attack-end-choice", null, "yes"));
            SetAutoProperty(attackEnd, "RuleId",
                "system.attack-end.activation");

            effect.ApplySnapshot(attackEnd, new PlayerId(0));

            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(effect,
                    "attackEndDialog");
            Assert.That(dialog.GetComponentInParent<Canvas>(),
                Is.SameAs(activeHost.GetComponent<Canvas>()));
        }

        [UnityTest]
        public IEnumerator PointerClickRejectsButtonBehindHigherCanvas()
        {
            yield return LoadBattleScene();
            UABattlePresenter presenter =
                UnityEngine.Object.FindFirstObjectByType<UABattlePresenter>();
            UAInputCommandAdapter adapter =
                UnityEngine.Object.FindFirstObjectByType<UAInputCommandAdapter>();
            UAEffectSessionPresenter effect =
                UnityEngine.Object.FindFirstObjectByType<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            EffectSessionSnapshot attackEnd = CreateCardSession(
                "blocked-attack-end", EffectSessionKind.Generic,
                "activate", EffectChoiceKind.Option, true,
                new EffectSessionCandidateSnapshot(
                    "attack-end-choice", null, "yes"));
            SetAutoProperty(attackEnd, "RuleId",
                "system.attack-end.activation");
            presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), effectSession: attackEnd,
                attackStep: AttackStep.AttackEnd));
            yield return null;
            Canvas.ForceUpdateCanvases();
            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(effect,
                    "attackEndDialog");
            Canvas buttonCanvas = dialog.GetComponentInParent<Canvas>();
            Assert.That(buttonCanvas.GetComponent<GraphicRaycaster>(),
                Is.Not.Null);
            EventSystem eventSystem = EventSystem.current;
            Button yesButton = GetField<Button>(dialog, "yesButton");
            PointerClick(eventSystem, (RectTransform)yesButton.transform);
            Assert.That(commands, Has.Count.EqualTo(1));

            presenter.BeginRecovery();
            presenter.ApplyRecoverySnapshot(Snapshot(2,
                Player(0), Player(1), UAPhase.Attack, new PlayerId(0),
                effectSession: attackEnd, attackStep: AttackStep.AttackEnd));
            yield return null;
            Canvas.ForceUpdateCanvases();
            Button noButton = GetField<Button>(dialog, "noButton");

            GameObject blocker = Track(new GameObject(
                "Higher Canvas Blocker", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image)));
            blocker.transform.SetParent(noButton.transform.parent, false);
            RectTransform blockerRect = (RectTransform)blocker.transform;
            RectTransform noButtonRect = (RectTransform)noButton.transform;
            blockerRect.anchorMin = noButtonRect.anchorMin;
            blockerRect.anchorMax = noButtonRect.anchorMax;
            blockerRect.pivot = noButtonRect.pivot;
            blockerRect.anchoredPosition = noButtonRect.anchoredPosition;
            blockerRect.sizeDelta = noButtonRect.sizeDelta;
            blocker.transform.SetAsLastSibling();
            yield return null;
            Canvas.ForceUpdateCanvases();

            Assert.Throws<AssertionException>(() => PointerClick(
                eventSystem, (RectTransform)noButton.transform));
            Assert.That(commands, Has.Count.EqualTo(1));
            effect.ApplySnapshot(null, new PlayerId(0));
            Assert.That(dialog.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator OpponentTriggerThenLocalAttackEndAcceptsRealPointerClicks()
        {
            yield return LoadBattleScene();
            UABattlePresenter presenter =
                UnityEngine.Object.FindFirstObjectByType<UABattlePresenter>();
            UAInputCommandAdapter adapter =
                UnityEngine.Object.FindFirstObjectByType<UAInputCommandAdapter>();
            UAEffectSessionPresenter effect =
                UnityEngine.Object.FindFirstObjectByType<UAEffectSessionPresenter>();
            Assert.That(presenter, Is.Not.Null);
            Assert.That(adapter, Is.Not.Null);
            Assert.That(effect, Is.Not.Null);
            SetField(presenter, "localPlayerSeat", 1);
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 1);

            EffectSessionSnapshot trigger = CreateCardSession(
                "opponent-trigger", EffectSessionKind.Generic,
                "activate", EffectChoiceKind.Option, true,
                new EffectSessionCandidateSnapshot(
                    "trigger-choice", null, "Activate trigger"));
            SetAutoProperty(trigger, "RuleId",
                UATriggerEngine.LifeTriggerActivationRuleId);
            presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(1), effectSession: trigger,
                attackStep: AttackStep.AttackEnd));
            Assert.That(GetField<UAYesNoConfirmationDialog>(effect,
                "attackEndDialog"), Is.Null);

            EffectSessionSnapshot attackEnd = CreateCardSession(
                "local-attack-end", EffectSessionKind.Generic,
                "activate", EffectChoiceKind.Option, true,
                new EffectSessionCandidateSnapshot(
                    "attack-end-choice", null, "yes"));
            SetAutoProperty(attackEnd, "Owner", new PlayerId(1));
            SetAutoProperty(attackEnd, "RuleId",
                "system.attack-end.activation");
            presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(1), effectSession: attackEnd,
                attackStep: AttackStep.AttackEnd));
            presenter.ApplySnapshot(Snapshot(3, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(1), effectSession: attackEnd,
                attackStep: AttackStep.AttackEnd));

            yield return null;
            Canvas.ForceUpdateCanvases();
            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(effect,
                    "attackEndDialog");
            Assert.That(UnityEngine.Object.FindObjectsByType<
                UAYesNoConfirmationDialog>(FindObjectsInactive.Include,
                FindObjectsSortMode.None).Count(item =>
                    item.name == "Attack End Effect Confirmation"),
                Is.EqualTo(1));
            Button button = GetField<Button>(dialog, "yesButton");
            Canvas canvas = dialog.GetComponentInParent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.isRootCanvas, Is.True,
                "Battle dialogs must not be hosted by the small Settings button canvas.");
            GraphicRaycaster raycaster = canvas.GetComponent<GraphicRaycaster>();
            Assert.That(raycaster, Is.Not.Null);
            Assert.That(EventSystem.current, Is.Not.Null);
            PointerClick(EventSystem.current,
                (RectTransform)button.transform);

            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<ChooseOptionCommand>());
            Assert.That(((ChooseOptionCommand)commands[0]).OptionToken,
                Is.EqualTo("attack-end-choice"));

            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null,
                    ((RectTransform)button.transform).TransformPoint(
                        ((RectTransform)button.transform).rect.center))
            };
            var hiddenHits = new List<RaycastResult>();
            raycaster.Raycast(pointer, hiddenHits);
            Assert.That(hiddenHits.Any(item => item.gameObject ==
                button.gameObject || item.gameObject.transform.IsChildOf(
                    button.transform)), Is.False,
                "A submitted Attack End dialog must stop receiving raycasts.");
            Assert.That(commands, Has.Count.EqualTo(1));

            presenter.BeginRecovery();
            presenter.ApplyRecoverySnapshot(Snapshot(4, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(1), effectSession: attackEnd,
                attackStep: AttackStep.AttackEnd));
            yield return null;
            Canvas.ForceUpdateCanvases();
            Button noButton = GetField<Button>(dialog, "noButton");
            PointerClick(EventSystem.current,
                (RectTransform)noButton.transform);
            Assert.That(commands, Has.Count.EqualTo(2));
            Assert.That(commands[1],
                Is.TypeOf<CancelOptionalChoiceCommand>());

            SetAutoProperty(attackEnd, "Owner", new PlayerId(0));
            presenter.ApplySnapshot(Snapshot(5, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(1), effectSession: attackEnd,
                attackStep: AttackStep.AttackEnd));
            Assert.That(dialog.gameObject.activeSelf, Is.False,
                "An opponent-owned Attack End session must not be actionable.");
        }

        [Test]
        public void RejectedAttackEndChoiceReopensCurrentPanel()
        {
            GameObject owner = Track(new GameObject(
                "rejected-attack-end-panel"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(presenter, "inputAdapter", adapter);
            EffectSessionSnapshot activation = CreateCardSession(
                "rejected-attack-end", EffectSessionKind.Generic,
                "activate", EffectChoiceKind.Option, true,
                new EffectSessionCandidateSnapshot(
                    "opaque-yes", null, "yes"));
            SetAutoProperty(activation, "RuleId",
                "system.attack-end.activation");
            presenter.ApplySnapshot(activation, new PlayerId(0));
            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(presenter,
                    "attackEndDialog");

            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(dialog.gameObject.activeSelf, Is.False);

            presenter.NotifyCommandRejected(RejectReason.InvalidSelection);

            Assert.That(dialog.gameObject.activeSelf, Is.True,
                "A rejection has no replacement snapshot, so the current " +
                "panel must become actionable again.");
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Has.Count.EqualTo(2));
        }

        [TestCase(UATriggerEngine.LifeCardSidelineRuleId, false)]
        [TestCase(UATriggerEngine.LifeTriggerActivationRuleId, true)]
        public void ReenableRestoresLifeConfirmationWithoutNewRevision(
            string ruleId, bool optional)
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAEffectSessionPresenter effect = fixture.Presenter.gameObject
                .AddComponent<UAEffectSessionPresenter>();
            var view = new RecordingEffectOptionView();
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            SetField(effect, "optionSelectionView", view);
            EffectSessionSnapshot session = CreateCardSession("life-confirm",
                EffectSessionKind.Generic, "confirm", EffectChoiceKind.Option,
                optional, new EffectSessionCandidateSnapshot("confirm", null,
                    "Confirm"));
            SetAutoProperty(session, "RuleId", ruleId);
            PlayerSnapshot snapshot = LifeFlowSnapshot(session);
            fixture.Presenter.ApplySnapshot(snapshot);
            Assert.That(view.IsOpen, Is.True);

            fixture.Presenter.enabled = false;
            Assert.That(view.IsOpen, Is.False);
            fixture.Presenter.enabled = true;

            Assert.That(view.IsOpen, Is.True,
                "The accepted life confirmation must return without a new revision.");
            Assert.That(GetField<EffectSessionSnapshot>(effect, "currentSession"),
                Is.SameAs(session));
            Assert.That(view.InteractionEnabled, Is.True);
            Assert.That(view.OpenCount, Is.EqualTo(2));
            Assert.That(GetField<PlayerSnapshot>(fixture.Presenter,
                "latestAcceptedSnapshot"), Is.SameAs(snapshot));
        }

        [TestCase(nameof(EffectSessionKind.ActiveTriggerTarget))]
        [TestCase(nameof(EffectSessionKind.ColorTriggerTarget))]
        [TestCase(nameof(EffectSessionKind.SpecialTriggerTarget))]
        [TestCase("system.trigger.color.green")]
        [TestCase("system.trigger.color.replace.front")]
        public void ReenableRestoresLifeTriggerTargetWithoutNewRevision(string ruleId)
        {
            PresenterFixture fixture = CreatePresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            EffectSessionSnapshot session = DrawEffect("life-target");
            SetAutoProperty(session, "RuleId", ruleId);
            fixture.Presenter.ApplySnapshot(LifeFlowSnapshot(session));
            Assert.That(view.IsOpen, Is.True);

            fixture.Presenter.enabled = false;
            Assert.That(view.IsOpen, Is.False);
            fixture.Presenter.enabled = true;

            Assert.That(view.IsOpen, Is.True,
                "An active life Trigger target must return without a new revision.");
            Assert.That(view.Request.SessionId, Is.EqualTo(session.Id));
            Assert.That(view.InteractionEnabled, Is.True);
            Assert.That(view.OpenCount, Is.EqualTo(2));
        }

        private static PlayerSnapshot LifeFlowSnapshot(EffectSessionSnapshot session)
        {
            PlayerSnapshot snapshot = Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, effectSession: session,
                attackStep: AttackStep.TriggerCheck);
            SetAutoProperty(snapshot, "PendingTriggerCheck", new TriggerCheckSnapshot(
                new PlayerId(1), new PlayerId(0), new[] { "life-card" },
                new[] { "life-card" }, 0, "life-card"));
            return snapshot;
        }

        [Test]
        public void ReenableOrdinaryAttackEndStillWaitsForNewRevision()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAEffectSessionPresenter effect = fixture.Presenter.gameObject
                .AddComponent<UAEffectSessionPresenter>();
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            EffectSessionSnapshot session = CreateCardSession("attack-end",
                EffectSessionKind.Generic, "activate", EffectChoiceKind.Option,
                true, new EffectSessionCandidateSnapshot("yes", null, "yes"));
            SetAutoProperty(session, "RuleId", "system.attack-end.activation");
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, effectSession: session,
                attackStep: AttackStep.AttackEnd));
            UAYesNoConfirmationDialog dialog = GetField<UAYesNoConfirmationDialog>(
                effect, "attackEndDialog");
            Assert.That(dialog.gameObject.activeSelf, Is.True);

            fixture.Presenter.enabled = false;
            fixture.Presenter.enabled = true;

            Assert.That(dialog.gameObject.activeSelf, Is.False);
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
                UAPhase.Attack, effectSession: session,
                attackStep: AttackStep.AttackEnd));
            Assert.That(dialog.gameObject.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator BlockDelaysAttackEndUntilCompletion() =>
            CheckBlockAttackEndPanel("complete");

        [UnityTest]
        public IEnumerator CancelledBlockRestoresLatestAttackEnd() =>
            CheckBlockAttackEndPanel("cancel");

        [UnityTest]
        public IEnumerator DisabledBlockControllerRestoresLatestAttackEnd() =>
            CheckBlockAttackEndPanel("disable-controller");

        [UnityTest]
        public IEnumerator DisabledBlockPresenterRestoresLatestAttackEndOnReenable() =>
            CheckBlockAttackEndPanel("disable-presenter");

        [UnityTest]
        public IEnumerator RecoveryCancelsBlockWithoutReopeningOldAttackEnd() =>
            CheckBlockAttackEndPanel("recovery");

        [UnityTest]
        public IEnumerator NewMatchCancelsBlockWithoutReopeningOldAttackEnd() =>
            CheckBlockAttackEndPanel("new-match");

        private IEnumerator CheckBlockAttackEndPanel(string mode)
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            GameObject canvas = Track(new GameObject("block-panel-canvas",
                typeof(RectTransform), typeof(Canvas)));
            fixture.Presenter.transform.SetParent(canvas.transform, false);
            UAEffectSessionPresenter effect = fixture.Presenter.gameObject
                .AddComponent<UAEffectSessionPresenter>();
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            CardSnapshot attacker = Card("attacker", "DEF/A", null, 0,
                CardZone.FrontLine, 0, CardOrientation.Rested,
                printedBP: 3000, currentBP: 3000);
            CardSnapshot blocker = Card("blocker", "DEF/B", null, 1,
                CardZone.FrontLine, 0, printedBP: 5000, currentBP: 5000);
            CardSnapshot restedBlocker = Card("blocker", "DEF/B", null, 1,
                CardZone.FrontLine, 0, CardOrientation.Rested,
                printedBP: 5000, currentBP: 5000);
            var beforeAttack = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1);
            var blockedAttack = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", "blocker", 1);
            PlayerSnapshot before = Snapshot(1, Player(0, front: Zone(attacker)),
                Player(1, front: Zone(blocker)), UAPhase.Attack,
                pendingAttack: beforeAttack, attackStep: AttackStep.SelectingBlocker);
            EffectSessionSnapshot Activation(string id)
            {
                EffectSessionSnapshot session = CreateCardSession(id,
                    EffectSessionKind.Generic, "activate", EffectChoiceKind.Option,
                    true, new EffectSessionCandidateSnapshot(id + "-yes", null, "yes"));
                SetAutoProperty(session, "RuleId", "system.attack-end.activation");
                return session;
            }
            PlayerSnapshot Blocked(long revision, EffectSessionSnapshot session) =>
                Snapshot(revision, Player(0, front: Zone(attacker)),
                    Player(1, front: Zone(restedBlocker)), UAPhase.Attack,
                    pendingAttack: blockedAttack, effectSession: session,
                    attackStep: AttackStep.AttackEnd);
            PlayerSnapshot blocked = Blocked(2, Activation("stale-attack-end"));
            Assert.That(UACombatAnimationPlanner.Build(before, blocked)
                .Select(cue => cue.Type),
                Is.EqualTo(new[] { UACombatAnimationCueType.Block }),
                "A surviving higher-BP blocker produces only a Block sequence.");
            fixture.Presenter.ApplySnapshot(before);
            fixture.Presenter.ApplySnapshot(blocked);
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            bool PanelOpen() => GetField<UAYesNoConfirmationDialog>(effect,
                "attackEndDialog")?.gameObject.activeSelf ?? false;
            Assert.That(controller.IsPlaying, Is.True);
            Assert.That(PanelOpen(), Is.False,
                "Attack End must stay hidden from the first Block animation frame.");
            EffectSessionSnapshot latest = Activation("latest-attack-end");
            fixture.Presenter.ApplySnapshot(Blocked(3, latest));
            Assert.That(PanelOpen(), Is.False,
                "A newer cue-less revision must remain behind the Block sequence.");

            if (mode == "cancel")
                controller.CancelAll();
            else if (mode == "disable-controller")
                controller.enabled = false;
            else if (mode == "disable-presenter")
            {
                fixture.Presenter.enabled = false;
                Assert.That(PanelOpen(), Is.False);
                fixture.Presenter.enabled = true;
            }
            else if (mode == "recovery")
            {
                fixture.Presenter.BeginRecovery();
                Assert.That(PanelOpen(), Is.False);
                Assert.That(GetField<UAYesNoConfirmationDialog>(effect,
                    "attackEndDialog"), Is.Null,
                    "Recovery cancellation cannot even transiently create the stale dialog.");
                fixture.Presenter.ApplyRecoverySnapshot(Blocked(4, latest));
            }
            else if (mode == "new-match")
            {
                fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                    matchId: "next-block-match"));
                Assert.That(controller.IsPlaying, Is.False);
                Assert.That(PanelOpen(), Is.False);
                Assert.That(GetField<UAYesNoConfirmationDialog>(effect,
                    "attackEndDialog"), Is.Null,
                    "New-match cancellation cannot create the previous match dialog.");
                yield break;
            }
            else
            {
                float deadline = Time.realtimeSinceStartup + 5f;
                while (controller.IsPlaying && Time.realtimeSinceStartup < deadline)
                {
                    Assert.That(PanelOpen(), Is.False);
                    yield return null;
                }
            }

            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(PanelOpen(), Is.True);
            Assert.That(GetField<EffectSessionSnapshot>(effect, "currentSession"),
                Is.SameAs(latest), "Completion/cancellation must use the latest snapshot.");
        }

        [UnityTest]
        public IEnumerator BlockedFrontLineReflowsOnlyAfterAnimation() =>
            CheckBlockedFrontLineReflow(false);

        [UnityTest]
        public IEnumerator CancelledBlockImmediatelyReconcilesFrontLine() =>
            CheckBlockedFrontLineReflow(true);

        [UnityTest]
        public IEnumerator DisabledPresenterReconcilesBlockedFrontLineOnReenable() =>
            CheckBlockedFrontLineReflow(false, disablePresenter: true);

        [UnityTest]
        public IEnumerator BlockedFrontLineBadgesReflowWithTheirCards() =>
            CheckBlockedFrontLineReflow(false, checkBadges: true);

        [UnityTest]
        public IEnumerator BeginRecoveryReconcilesBlockedFrontLineWithoutNewSnapshot() =>
            CheckBlockedFrontLineReflow(false, checkBadges: true,
                beginRecovery: true);

        private IEnumerator CheckBlockedFrontLineReflow(bool cancel,
            bool disablePresenter = false, bool checkBadges = false,
            bool beginRecovery = false)
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseGraphicCardPrefab(fixture.Presenter);
            UAInputCommandAdapter adapter = null;
            UAEffectSessionPresenter effect = null;
            RecordingEffectOptionView recoveryView = null;
            EffectSessionSnapshot recoverySession = null;
            var recoveryCommands = new List<MatchCommand>();
            if (beginRecovery)
            {
                adapter = fixture.Presenter.gameObject
                    .AddComponent<UAInputCommandAdapter>();
                adapter.Configure(recoveryCommands.Add, 0);
                effect = fixture.Presenter.gameObject
                    .AddComponent<UAEffectSessionPresenter>();
                recoveryView = new RecordingEffectOptionView();
                SetField(fixture.Presenter, "inputAdapter", adapter);
                SetField(fixture.Presenter, "effectSessionPresenter", effect);
                SetField(effect, "inputAdapter", adapter);
                SetField(effect, "optionSelectionView", recoveryView);
                recoverySession = CreateCardSession("recovery-attack-end",
                    EffectSessionKind.Generic, "activate", EffectChoiceKind.Option,
                    true, new EffectSessionCandidateSnapshot("recovery-yes", null,
                        "yes"));
                SetAutoProperty(recoverySession, "RuleId",
                    "system.attack-end.activation");
            }
            CardSnapshot attacker = Card("attacker", "DEF/ATTACKER", null, 0,
                CardZone.FrontLine, 0, CardOrientation.Rested);
            CardSnapshot a = Card("A", "DEF/A", null, 1,
                CardZone.FrontLine, 0);
            CardSnapshot bOld = Card("B", "DEF/B", null, 1,
                CardZone.FrontLine, 1, printedBP: 2000, currentBP: 2000);
            CardSnapshot cOld = Card("C", "DEF/C", null, 1,
                CardZone.FrontLine, 2, printedBP: 3000, currentBP: 3000);
            CardSnapshot aOutside = Card("A", "DEF/A", null, 1,
                CardZone.Outside, 0, CardOrientation.Rested);
            CardSnapshot bNew = Card("B", "DEF/B", null, 1,
                CardZone.FrontLine, 0, printedBP: 2000, currentBP: 2000);
            CardSnapshot cNew = Card("C", "DEF/C", null, 1,
                CardZone.FrontLine, 1, printedBP: 3000, currentBP: 3000);
            var attack = new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1),
                "attacker", null, 1);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(attacker)),
                Player(1, front: Zone(a, bOld, cOld)), UAPhase.Attack,
                pendingAttack: attack, attackStep: AttackStep.SelectingBlocker));
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(2, 1, MatchEventType.BlockDeclared, "A")
            });
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(attacker)),
                Player(1, front: Zone(bNew, cNew), outside: Zone(aOutside)),
                UAPhase.Attack, effectSession: recoverySession,
                attackStep: beginRecovery ? AttackStep.AttackEnd : AttackStep.None));

            Transform b = FindPresented(fixture.OpponentFront, "B");
            Transform c = FindPresented(fixture.OpponentFront, "C");
            Assert.That(b.parent, Is.SameAs(fixture.OpponentFront.GetChild(1)));
            Assert.That(c.parent, Is.SameAs(fixture.OpponentFront.GetChild(2)));
            if (checkBadges)
            {
                AssertBadge(fixture.OpponentFront, 0, "-",
                    UABoardBpBadge.NeutralColor);
                AssertBadge(fixture.OpponentFront, 1, "2000",
                    UABoardBpBadge.EqualColor);
                AssertBadge(fixture.OpponentFront, 2, "3000",
                    UABoardBpBadge.EqualColor);
            }
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            if (beginRecovery)
            {
                Assert.That(controller.IsPlaying, Is.True);
                Assert.That(adapter.InputEnabled, Is.True);
                Assert.That(recoveryView.IsOpen, Is.False);
                Assert.That(GetField<UAYesNoConfirmationDialog>(effect,
                    "attackEndDialog"), Is.Null);
                fixture.Presenter.BeginRecovery();
                yield return null;
                Assert.That(controller.IsPlaying, Is.False);
                Assert.That(adapter.InputEnabled, Is.False);
                Assert.That(recoveryView.InteractionEnabled, Is.False);
                Assert.That(recoveryView.IsOpen, Is.False);
                Assert.That(GetField<UAYesNoConfirmationDialog>(effect,
                    "attackEndDialog"), Is.Null,
                    "Recovery cancellation cannot reopen the deferred Panel.");
                adapter.RequestEffectOption(recoverySession.Id, "recovery-yes");
                Assert.That(recoveryCommands, Is.Empty);
            }
            else if (disablePresenter)
            {
                fixture.Presenter.enabled = false;
                fixture.Presenter.enabled = true;
                yield return null;
                Assert.That(controller.IsPlaying, Is.False);
            }
            else if (cancel)
            {
                controller.CancelAll();
                yield return null;
            }
            else
            {
                float deadline = Time.realtimeSinceStartup + 5f;
                while (controller.IsPlaying && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.IsPlaying, Is.False);
            }

            Assert.That(b.parent, Is.SameAs(fixture.OpponentFront.GetChild(0)));
            Assert.That(c.parent, Is.SameAs(fixture.OpponentFront.GetChild(1)));
            if (checkBadges)
            {
                AssertBadge(fixture.OpponentFront, 0, "2000",
                    UABoardBpBadge.EqualColor);
                AssertBadge(fixture.OpponentFront, 1, "3000",
                    UABoardBpBadge.EqualColor);
                AssertBadge(fixture.OpponentFront, 2, "-",
                    UABoardBpBadge.NeutralColor);
            }
        }

        [Test]
        public void AttackEndDialogClosesExistingSelectionViewsAndInvalidatesViewerCallback()
        {
            GameObject owner = Track(new GameObject("attack-end-panel-owner"));
            UAInputCommandAdapter adapter = owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            var cardView = new RecordingEffectCardView();
            var optionView = new RecordingEffectOptionView();
            adapter.Configure(commands.Add, 0);
            SetField(presenter, "inputAdapter", adapter);
            SetField(presenter, "cardSelectionView", cardView);
            SetField(presenter, "optionSelectionView", optionView);
            EffectSessionSnapshot viewer = CreateCardSession("graveyard-viewer",
                EffectSessionKind.Generic, "Graveyard", EffectChoiceKind.Cards,
                false, new EffectSessionCandidateSnapshot("viewer-card",
                    "DEF/A", "A"));
            presenter.ApplySnapshot(viewer, new PlayerId(0));
            Action<IReadOnlyList<string>> staleViewerConfirm = cardView.Confirm;
            optionView.Open(new UAEffectOptionSelectionRequest("Other panel",
                Array.Empty<UAEffectOptionSelectionItem>(), false), _ => { },
                () => { });
            EffectSessionSnapshot activation = CreateCardSession(
                "attack-end-activation", EffectSessionKind.Generic,
                "activate", EffectChoiceKind.Option, true,
                new EffectSessionCandidateSnapshot("opaque-yes", null, "yes"));
            SetAutoProperty(activation, "RuleId",
                "system.attack-end.activation");

            presenter.ApplySnapshot(activation, new PlayerId(0));

            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(presenter,
                    "attackEndDialog");
            Assert.That(cardView.IsOpen, Is.False);
            Assert.That(optionView.IsOpen, Is.False);
            Assert.That(dialog.gameObject.activeSelf, Is.True);
            staleViewerConfirm(new[] { "viewer-card" });
            Assert.That(commands, Is.Empty,
                "A callback from the closed viewer must be stale.");
        }

        [Test]
        public void PublicZonesShowOnlyTopPreviewAndDeckShowsOneOpaqueBack()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            ZoneSnapshot deck = new ZoneSnapshot(34, Array.Empty<CardSnapshot>());
            CardSnapshot graveBottom = Card("grave-bottom", "DEF/GB", null, 0,
                CardZone.Outside, 0);
            CardSnapshot graveTop = Card("grave-top", "DEF/GT", null, 0,
                CardZone.Outside, 1);
            CardSnapshot removeBottom = Card("remove-bottom", "DEF/RB", null, 0,
                CardZone.Removed, 0);
            CardSnapshot removeTop = Card("remove-top", "DEF/RT", null, 0,
                CardZone.Removed, 1);

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, deck: deck, outside: Zone(graveBottom, graveTop),
                    removed: Zone(removeBottom, removeTop)),
                Player(1, deck: deck)));

            Assert.That(ActivePreviewCount(fixture.PlayerDeck), Is.EqualTo(1));
            Transform playerDeckBack = FindPresented(fixture.PlayerDeck,
                "deck-back:0");
            Assert.That(playerDeckBack.Find("Front").gameObject.activeSelf,
                Is.False);
            Assert.That(playerDeckBack.Find("Back").gameObject.activeSelf,
                Is.True);
            CanvasGroup deckGroup = playerDeckBack.GetComponent<CanvasGroup>();
            Assert.That(deckGroup.blocksRaycasts, Is.False);
            Assert.That(deckGroup.interactable, Is.False);
            Assert.That(FindPresented(fixture.PlayerOutside, "grave-top"),
                Is.Not.Null);
            Assert.That(FindPresented(fixture.PlayerOutside, "grave-bottom"),
                Is.Null);
            Assert.That(FindPresented(fixture.PlayerRemoved, "remove-top"),
                Is.Not.Null);
            Assert.That(FindPresented(fixture.PlayerRemoved, "remove-bottom"),
                Is.Null);
            Assert.That(ActivePreviewCount(fixture.OpponentDeck), Is.EqualTo(1));
        }

        [Test]
        public void TopPreviewIsAComponentChildBehindLabelsAndDoesNotBlockClicks()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            Transform label = Child(fixture.PlayerOutside.gameObject, "Label");
            Transform count = Child(fixture.PlayerOutside.gameObject, "Count");
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, outside: Zone(Card("top", "DEF/TOP", null, 0,
                    CardZone.Outside, 0))), Player(1)));

            Transform preview = FindPresented(fixture.PlayerOutside, "top");
            Assert.That(preview.parent, Is.SameAs(fixture.PlayerOutside));
            Assert.That(preview.GetSiblingIndex(),
                Is.LessThan(label.GetSiblingIndex()));
            Assert.That(preview.GetSiblingIndex(),
                Is.LessThan(count.GetSiblingIndex()));
            Assert.That(preview.GetComponent<CanvasGroup>().blocksRaycasts,
                Is.False);
            Vector3 before = preview.position;
            fixture.PlayerOutside.position += new Vector3(73f, 41f, 0f);
            Assert.That(preview.position - before,
                Is.EqualTo(new Vector3(73f, 41f, 0f)));
        }

        [Test]
        public void TopPreviewRetiresWhenZoneBecomesEmptyWhileCountRemainsAuthoritative()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var zonePanel = new RecordingZonePanel();
            SetField(fixture.Presenter, "localZonePanel", zonePanel);
            CardSnapshot top = Card("top", "DEF/TOP", null, 0,
                CardZone.Outside, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, outside: Zone(top)), Player(1)));
            Transform preview = FindPresented(fixture.PlayerOutside, "top");

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, outside: new ZoneSnapshot(4,
                    Array.Empty<CardSnapshot>())), Player(1)));

            Assert.That(preview.gameObject.activeSelf, Is.False);
            Assert.That(zonePanel.Last.GraveyardCount, Is.EqualTo(4));
        }

        [Test]
        public void PreviewGeometryIsRestoredWhenCardReturnsToNormalZones()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            RectTransform layoutHand = RectChild(fixture.Presenter.gameObject,
                "LayoutHand");
            layoutHand.gameObject.AddComponent<HorizontalLayoutGroup>();
            SetField(fixture.Presenter, "playerHand", layoutHand);
            GameObject prefab = Track(new GameObject("RectCardPrefab",
                typeof(RectTransform)));
            RectTransform prefabRect = prefab.GetComponent<RectTransform>();
            prefabRect.anchorMin = new Vector2(0.2f, 0.3f);
            prefabRect.anchorMax = new Vector2(0.4f, 0.7f);
            prefabRect.offsetMin = new Vector2(17f, 23f);
            prefabRect.offsetMax = new Vector2(151f, 287f);
            new GameObject("Front").transform.SetParent(prefab.transform);
            new GameObject("Back").transform.SetParent(prefab.transform);
            SetField(fixture.Presenter, "cardPrefab", prefab);

            CardSnapshot outside = Card("returning", "DEF/RETURN", null, 0,
                CardZone.Outside, 0);
            CardSnapshot front = Card("returning", "DEF/RETURN", null, 0,
                CardZone.FrontLine, 0);
            CardSnapshot hand = Card("returning", "DEF/RETURN", null, 0,
                CardZone.Hand, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, outside: Zone(outside)), Player(1)));

            RectTransform visual = FindPresented(fixture.PlayerOutside,
                "returning") as RectTransform;
            Assert.That(visual.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(visual.anchorMax, Is.EqualTo(Vector2.one));

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(front)), Player(1)));

            Assert.That(visual.parent,
                Is.SameAs(fixture.PlayerFront.GetChild(0)));
            Assert.That(visual.anchorMin, Is.EqualTo(prefabRect.anchorMin));
            Assert.That(visual.anchorMax, Is.EqualTo(prefabRect.anchorMax));
            Assert.That(visual.pivot, Is.EqualTo(prefabRect.pivot));
            Assert.That(visual.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(visual.sizeDelta, Is.EqualTo(prefabRect.sizeDelta));
            Assert.That(visual.GetComponent<CanvasGroup>().blocksRaycasts,
                Is.True);

            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, hand: Zone(hand)), Player(1)));
            LayoutRebuilder.ForceRebuildLayoutImmediate(layoutHand);

            Assert.That(visual.parent, Is.SameAs(layoutHand));
            Assert.That(visual.GetComponent<CanvasGroup>().blocksRaycasts,
                Is.True);
        }

        [UnityTest]
        public IEnumerator ReusedOutsidePreviewMatchesColdOpponentFieldGeometry()
        {
            foreach (CardZone targetZone in new[]
            {
                CardZone.FrontLine, CardZone.EnergyLine
            })
            {
                PresenterFixture owner = CreatePresenterFixture();
                PresenterFixture opponent = CreatePresenterFixture();
                SetField(opponent.Presenter, "localPlayerSeat", 1);
                GameObject prefab = Track(new GameObject(
                    "Eva105RectCardPrefab-" + targetZone,
                    typeof(RectTransform)));
                RectTransform prefabRect = prefab.GetComponent<RectTransform>();
                prefabRect.anchorMin = new Vector2(0.2f, 0.3f);
                prefabRect.anchorMax = new Vector2(0.4f, 0.7f);
                prefabRect.pivot = new Vector2(0.35f, 0.65f);
                prefabRect.offsetMin = new Vector2(17f, 23f);
                prefabRect.offsetMax = new Vector2(151f, 287f);
                new GameObject("Front").transform.SetParent(prefab.transform);
                new GameObject("Back").transform.SetParent(prefab.transform);
                SetField(owner.Presenter, "cardPrefab", prefab);
                SetField(opponent.Presenter, "cardPrefab", prefab);

                CardSnapshot outside = Card("eva105-rei", "UA44BT/EVA-1-069C",
                    null, 0, CardZone.Outside, 0);
                owner.Presenter.ApplySnapshot(Snapshot(1,
                    Player(0, outside: Zone(outside)), Player(1),
                    matchId: "eva105-owner-" + targetZone));
                yield return null;

                CardSnapshot deployed = Card("eva105-rei",
                    "UA44BT/EVA-1-069C", null, 0, targetZone, 0,
                    CardOrientation.Rested);
                PlayerStateSnapshot deployedOwner = targetZone ==
                    CardZone.FrontLine
                    ? Player(0, front: Zone(deployed))
                    : Player(0, energy: Zone(deployed));
                owner.Presenter.ApplySnapshot(Snapshot(2, deployedOwner,
                    Player(1), matchId: "eva105-owner-" + targetZone));
                opponent.Presenter.ApplySnapshot(Snapshot(1, deployedOwner,
                    Player(1), matchId: "eva105-opponent-" + targetZone));
                yield return null;

                Transform ownerRoot = targetZone == CardZone.FrontLine
                    ? owner.PlayerFront : owner.PlayerEnergy;
                Transform opponentRoot = targetZone == CardZone.FrontLine
                    ? opponent.OpponentFront : opponent.OpponentEnergy;
                RectTransform reused = FindPresented(ownerRoot,
                    "eva105-rei") as RectTransform;
                RectTransform cold = FindPresented(opponentRoot,
                    "eva105-rei") as RectTransform;

                Assert.That(reused, Is.Not.Null);
                Assert.That(cold, Is.Not.Null);
                Assert.That(reused.parent, Is.SameAs(ownerRoot.GetChild(0)));
                Assert.That(cold.parent, Is.SameAs(opponentRoot.GetChild(0)));
                Assert.That(reused.anchorMin, Is.EqualTo(cold.anchorMin));
                Assert.That(reused.anchorMax, Is.EqualTo(cold.anchorMax));
                Assert.That(reused.pivot, Is.EqualTo(cold.pivot));
                Assert.That(reused.anchoredPosition,
                    Is.EqualTo(cold.anchoredPosition));
                Assert.That(reused.sizeDelta, Is.EqualTo(cold.sizeDelta));
                Assert.That(reused.localScale, Is.EqualTo(cold.localScale));
                Assert.That(Mathf.DeltaAngle(reused.localEulerAngles.z,
                        cold.localEulerAngles.z),
                    Is.EqualTo(0f).Within(0.01f));
                Assert.That(Mathf.DeltaAngle(reused.localEulerAngles.z, 90f),
                    Is.EqualTo(0f).Within(0.01f));
            }
        }

        [Test]
        public void PreviewVisualIsRestoredBeforeReuseAsRaidLayer()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            GameObject prefab = Track(new GameObject("RectCardPrefab",
                typeof(RectTransform)));
            RectTransform prefabRect = prefab.GetComponent<RectTransform>();
            prefabRect.anchorMin = new Vector2(0.2f, 0.3f);
            prefabRect.anchorMax = new Vector2(0.4f, 0.7f);
            prefabRect.offsetMin = new Vector2(17f, 23f);
            prefabRect.offsetMax = new Vector2(151f, 287f);
            new GameObject("Front").transform.SetParent(prefab.transform);
            new GameObject("Back").transform.SetParent(prefab.transform);
            SetField(fixture.Presenter, "cardPrefab", prefab);

            CardSnapshot preview = Card("reused", "DEF/PREVIEW", null, 0,
                CardZone.Outside, 0);
            CardSnapshot host = Card("host", "DEF/HOST", null, 0,
                CardZone.FrontLine, 0, CardOrientation.Active,
                new[] { Layer("reused", "DEF/RAID", null, 0) });
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, outside: Zone(preview)), Player(1)));
            Transform original = FindPresented(fixture.PlayerOutside, "reused");

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(host)), Player(1)));

            RectTransform layer = FindPresented(fixture.PlayerFront, "host")
                .Find("RaidLayers/reused") as RectTransform;
            Assert.That(layer, Is.SameAs(original));
            Assert.That(layer.localPosition, Is.EqualTo(Vector3.zero));
            CanvasGroup group = layer.GetComponent<CanvasGroup>();
            Assert.That(group.blocksRaycasts, Is.False);
            Assert.That(group.interactable, Is.False);
        }

        [Test]
        public void SameAndOlderRevisionsAreIdempotentlyIgnored()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, hand: Zone(Card("stable", "DEF/STABLE", null, 0,
                    CardZone.Hand, 0))), Player(1)));
            Transform original = FindPresented(fixture.PlayerHand, "stable");

            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, outside: Zone(Card("replacement", "DEF/NEW", null,
                    0, CardZone.Outside, 0))), Player(1)));
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, removed: Zone(Card("older", "DEF/OLD", null, 0,
                    CardZone.Removed, 0))), Player(1)));

            Assert.That(FindPresented(fixture.PlayerHand, "stable"),
                Is.SameAs(original));
            Assert.That(fixture.PlayerOutside.childCount, Is.Zero);
            Assert.That(fixture.PlayerRemoved.childCount, Is.Zero);
        }

        [Test]
        public void SameRevisionRecoveryReconcilesBeforeInputIsEnabled()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter effect = fixture.Presenter.gameObject
                .AddComponent<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            SetField(effect, "inputAdapter", adapter);
            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, hand: Zone(Card("stale", "DEF/STALE", null, 0,
                    CardZone.Hand, 0))), Player(1)));

            fixture.Presenter.BeginRecovery();
            adapter.RequestAdvancePhase();
            Assert.That(commands, Is.Empty);
            Assert.That(adapter.InputEnabled, Is.False);

            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(3,
                Player(0, outside: Zone(Card("current", "DEF/CURRENT", null,
                    0, CardZone.Outside, 0))), Player(1)));

            Assert.That(FindPresented(fixture.PlayerOutside, "current"),
                Is.Not.Null);
            Transform stale = FindPresented(fixture.PlayerHand, "stale");
            Assert.That(stale == null || !stale.gameObject.activeSelf, Is.True);
            Assert.That(fixture.PlayerOutside.GetComponentsInChildren<Transform>(
                true).Count(item => item.name == "current"), Is.EqualTo(1));
            Assert.That(adapter.InputEnabled, Is.True);
            adapter.RequestAdvancePhase();
            Assert.That(commands, Has.Count.EqualTo(1));
        }

        [Test]
        public void MatchingBlockEventDrivesOtherwiseInvisibleBlockCue()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseGraphicCardPrefab(fixture.Presenter);
            CardSnapshot attacker = Card("attacker", "DEF/A", null, 0,
                CardZone.FrontLine, 0, CardOrientation.Rested);
            CardSnapshot blocker = Card("blocker", "DEF/B", null, 1,
                CardZone.FrontLine, 0, CardOrientation.Active);
            var attack = new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1),
                "attacker", null, 1);
            PlayerSnapshot before = Snapshot(1, Player(0, front: Zone(attacker)),
                Player(1, front: Zone(blocker)), UAPhase.Attack,
                pendingAttack: attack, attackStep: AttackStep.SelectingBlocker);
            PlayerSnapshot after = Snapshot(2, Player(0, front: Zone(attacker)),
                Player(1, front: Zone(blocker)), UAPhase.Attack);
            fixture.Presenter.ApplySnapshot(before);
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(2, 1, MatchEventType.BlockDeclared, "blocker")
            });
            fixture.Presenter.ApplySnapshot(after);

            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence sequence = GetField<UACombatPreparedSequence>(
                controller, "current");
            try
            {
                Assert.That(sequence.Cues.Single().Cue.SourceKeys,
                    Is.EqualTo(new[] { "instance:attacker", "instance:blocker" }));
            }
            finally
            {
                controller.CancelAll();
            }
        }

        [Test]
        public void StaleBlockEventDoesNotDriveNewerSnapshot()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            CardSnapshot attacker = Card("attacker", "DEF/A", null, 0,
                CardZone.FrontLine, 0, CardOrientation.Rested);
            CardSnapshot blocker = Card("blocker", "DEF/B", null, 1,
                CardZone.FrontLine, 0);
            var attack = new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1),
                "attacker", null, 1);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(attacker)), Player(1, front: Zone(blocker)),
                UAPhase.Attack, pendingAttack: attack,
                attackStep: AttackStep.SelectingBlocker));
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(1, 1, MatchEventType.BlockDeclared, "blocker")
            });
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(attacker)), Player(1, front: Zone(blocker)),
                UAPhase.Attack));

            Assert.That(fixture.Presenter
                .GetComponent<UACombatAnimationController>().IsPlaying, Is.False);
        }

        [Test]
        public void ConnectionRecoveryStatusIsVisibleInBattleZone()
        {
            PresenterFixture fixture = CreatePresenterFixture();

            fixture.Presenter.ShowConnectionStatus(
                "Connection interrupted — reconnecting");

            Assert.That(fixture.Status.text,
                Is.EqualTo("Connection interrupted — reconnecting"));
        }

        [Test]
        public void MulliganDialogShowsForLocalPlayerAndEmitsRedrawOrKeep()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);

            var localMulligan = new PendingDecisionSnapshot(
                DecisionKind.Mulligan, new PlayerId(0));
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                decision: localMulligan));

            GameObject dialog = GetField<GameObject>(fixture.Presenter,
                "mulliganDialog");
            Assert.That(dialog, Is.Not.Null,
                "Local Mulligan pending must create the decision dialog.");
            Assert.That(dialog.activeSelf, Is.True);
            Button redraw = GetField<Button>(fixture.Presenter,
                "mulliganRedrawButton");
            Button keep = GetField<Button>(fixture.Presenter,
                "mulliganKeepButton");
            Assert.That(redraw, Is.Not.Null);
            Assert.That(keep, Is.Not.Null);
            Assert.That(dialog.GetComponentsInChildren<TMP_Text>(true)
                .Single(text => text.name == "Title").text,
                Is.EqualTo("Redraw opening hand?"));
            Assert.That(dialog.GetComponentsInChildren<TMP_Text>(true)
                .Single(text => text.name == "Description").text,
                Is.EqualTo("Redraw seven cards\nKeep opening hand"));
            Assert.That(redraw.GetComponentInChildren<TMP_Text>(true).text,
                Is.EqualTo("Redraw"));
            Assert.That(keep.GetComponentInChildren<TMP_Text>(true).text,
                Is.EqualTo("Keep"));

            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
                decision: new PendingDecisionSnapshot(
                    DecisionKind.Mulligan, new PlayerId(1))));
            Assert.That(dialog.activeSelf, Is.False,
                "Opponent Mulligan decision must hide the local dialog.");

            fixture.Presenter.ApplySnapshot(Snapshot(3, Player(0), Player(1),
                decision: localMulligan));
            Assert.That(dialog.activeSelf, Is.True);
            redraw.onClick.Invoke();
            keep.onClick.Invoke();
            Assert.That(commands.Select(command => command.CommandType),
                Is.EqualTo(new[]
                {
                    MatchCommandType.DecideMulligan,
                    MatchCommandType.DecideMulligan
                }));
            Assert.That(commands.OfType<DecideMulliganCommand>()
                .Select(command => command.Redraw),
                Is.EqualTo(new[] { true, false }));

            fixture.Presenter.ApplySnapshot(Snapshot(4, Player(0), Player(1)));
            Assert.That(dialog.activeSelf, Is.False,
                "Resolved decisions must hide the dialog.");
        }

        [Test]
        public void ReenableRestoresPendingMulliganWithoutNewSnapshot()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                decision: new PendingDecisionSnapshot(DecisionKind.Mulligan,
                    new PlayerId(0))));
            GameObject dialog = GetField<GameObject>(fixture.Presenter,
                "mulliganDialog");
            UACollapsiblePanel panel = dialog.GetComponent<UACollapsiblePanel>();
            Assert.That(panel.IsOpen, Is.True);

            fixture.Presenter.enabled = false;
            Assert.That(dialog.activeSelf, Is.False);
            fixture.Presenter.enabled = true;

            Assert.That(dialog.activeSelf, Is.True);
            Assert.That(panel.IsOpen, Is.True);
            GetField<Button>(fixture.Presenter, "mulliganKeepButton")
                .onClick.Invoke();
            Assert.That(commands.OfType<DecideMulliganCommand>()
                .Select(command => command.Redraw), Is.EqualTo(new[] { false }));
        }

        [Test]
        public void DrawTriggerSnapshotAddsTheDrawnCardToLocalHandVisuals()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            GameObject handRoot = Track(new GameObject("PlayerHand",
                typeof(RectTransform)));
            handRoot.AddComponent<HorizontalLayoutGroup>();
            SetField(fixture.Presenter, "playerHand", handRoot.transform);
            CardSnapshot initial = Card("draw-hand-initial", "DEF/INITIAL",
                null, 0, CardZone.Hand, 0);
            CardSnapshot drawn = Card("draw-hand-result", "DEF/DRAWN",
                null, 0, CardZone.Hand, 1);

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(initial)), Player(1)));
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, hand: Zone(initial, drawn)), Player(1)));

            Assert.That(ActiveHandVisuals(handRoot.transform, "draw-hand-"),
                Is.EqualTo(2));
            AssertZoneHas(handRoot.transform, "draw-hand-result");
        }

        [Test]
        public void BoardBpBadgesCoverBothLinesAndResetEmptySlots()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            CardSnapshot equal = Card("bp-equal", "BP/EQUAL", null, 0,
                CardZone.FrontLine, 0, printedBP: 2500, currentBP: 2500);
            CardSnapshot increased = Card("bp-up", "BP/UP", null, 0,
                CardZone.EnergyLine, 1, printedBP: 2500, currentBP: 5500);
            CardSnapshot decreased = Card("bp-down", "BP/DOWN", null, 1,
                CardZone.FrontLine, 2, CardOrientation.Rested,
                printedBP: 4000, currentBP: 3000);

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(equal), energy: Zone(increased)),
                Player(1, front: Zone(decreased))));

            Assert.That(fixture.LineRoots().Sum(root => root
                .GetComponentsInChildren<UABoardBpBadge>(true).Length),
                Is.EqualTo(16));
            AssertBadge(fixture.PlayerFront, 0, "2500",
                UABoardBpBadge.EqualColor);
            AssertBadge(fixture.PlayerEnergy, 1, "5500",
                UABoardBpBadge.IncreasedColor);
            AssertBadge(fixture.OpponentFront, 2, "3000",
                UABoardBpBadge.DecreasedColor);
            AssertBadge(fixture.OpponentEnergy, 0, "-",
                UABoardBpBadge.NeutralColor);

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0), Player(1)));

            foreach (Transform root in fixture.LineRoots())
            foreach (UABoardBpBadge badge in root
                .GetComponentsInChildren<UABoardBpBadge>(true))
                Assert.That(badge.GetComponentInChildren<TMP_Text>().text,
                    Is.EqualTo("-"));
        }

        [Test]
        public void RedrawOfOpponentDoesNotRecycleLocalHandVisuals()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(1));
            GameObject localHandRoot = Track(new GameObject("PlayerHand",
                typeof(RectTransform)));
            localHandRoot.AddComponent<HorizontalLayoutGroup>();
            GameObject opponentHandRoot = Track(new GameObject("OpponentHand",
                typeof(RectTransform)));
            opponentHandRoot.AddComponent<HorizontalLayoutGroup>();
            SetField(fixture.Presenter, "playerHand",
                localHandRoot.transform);
            SetField(fixture.Presenter, "opponentHand",
                opponentHandRoot.transform);
            CardSnapshot[] localHand = Enumerable.Range(0, 7)
                .Select(index => Card("p1-hand-" + index, "DEF/HAND", null,
                    1, CardZone.Hand, index))
                .ToArray();
            CardSnapshot[] opponentHand = Enumerable.Range(0, 7)
                .Select(index => Card(null, null, "p0-token-" + index, 0,
                    CardZone.Hand, index))
                .ToArray();

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(opponentHand)),
                Player(1, hand: Zone(localHand))));

            Assert.That(ActiveHandVisuals(localHandRoot.transform,
                "p1-hand-"),
                Is.EqualTo(7));
            Assert.That(ActiveHandVisuals(opponentHandRoot.transform,
                "p0-token-"),
                Is.EqualTo(7));

            CardSnapshot[] redrawnOpponent = Enumerable.Range(0, 7)
                .Select(index => Card(null, null, "p0-new-token-" + index, 0,
                    CardZone.Hand, index))
                .ToArray();
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, hand: Zone(redrawnOpponent)),
                Player(1, hand: Zone(localHand))));

            Assert.That(ActiveHandVisuals(localHandRoot.transform,
                "p1-hand-"),
                Is.EqualTo(7),
                "Opponent redraw must never change the local hand count.");
            Assert.That(
                ActiveHandVisuals(opponentHandRoot.transform,
                    "p0-new-token-"),
                Is.EqualTo(7));
            Assert.That(
                ActiveHandVisuals(opponentHandRoot.transform, "p0-token-"),
                Is.Zero, "Old hidden hand visuals must be recycled.");
        }

        [Test]
        public void LifeCardsAreRestedHorizontalAndStayPutOnReapply()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            GameObject lifeRoot = Track(new GameObject("PlayerLife",
                typeof(RectTransform)));
            lifeRoot.AddComponent<VerticalLayoutGroup>();
            SetField(fixture.Presenter, "playerLife", lifeRoot.transform);
            SetField(fixture.Presenter, "playerRevealedLife",
                lifeRoot.transform);

            CardSnapshot[] life =
            {
                Card(null, null, "life-a", 0, CardZone.Life, 0),
                Card(null, null, "life-b", 0, CardZone.Life, 0)
            };
            CardSnapshot[] revealed =
            {
                Card("revealed-a", "DEF/REVEALED", null, 0,
                    CardZone.RevealedLife, 0)
            };
            PlayerSnapshot snapshot = Snapshot(1,
                Player(0, life: Zone(life), revealed: Zone(revealed)),
                Player(1));
            fixture.Presenter.ApplySnapshot(snapshot);

            Transform hidden = FindPresented(lifeRoot.transform, "life-a");
            Transform visible = FindPresented(lifeRoot.transform,
                "revealed-a");
            Assert.That(hidden, Is.Not.Null);
            Assert.That(visible, Is.Not.Null);
            Assert.That(Mathf.DeltaAngle(0f,
                hidden.localRotation.eulerAngles.z),
                Is.EqualTo(-90f).Within(0.1f));
            Assert.That(Mathf.DeltaAngle(0f,
                visible.localRotation.eulerAngles.z),
                Is.EqualTo(-90f).Within(0.1f));
            Vector3 hiddenPosition = hidden.localPosition;
            Vector3 visiblePosition = visible.localPosition;

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, life: Zone(life), revealed: Zone(revealed)),
                Player(1)));
            Transform hiddenAfter = FindPresented(lifeRoot.transform,
                "life-a");
            Transform visibleAfter = FindPresented(lifeRoot.transform,
                "revealed-a");
            Assert.That(hiddenAfter, Is.SameAs(hidden));
            Assert.That(visibleAfter, Is.SameAs(visible));
            Assert.That(hiddenAfter.localPosition, Is.EqualTo(hiddenPosition));
            Assert.That(visibleAfter.localPosition,
                Is.EqualTo(visiblePosition));
        }

        [UnityTest]
        public IEnumerator ApDrawSnapshotDoesNotReparentOrMoveLifeCards()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            GameObject root = Track(new GameObject("StableLife",
                typeof(RectTransform), typeof(VerticalLayoutGroup)));
            SetField(fixture.Presenter, "playerLife", root.transform);
            SetField(fixture.Presenter, "playerRevealedLife",
                root.transform);
            CardSnapshot[] life =
            {
                Card(null, null, "life-a", 0, CardZone.Life, 0),
                Card(null, null, "life-b", 0, CardZone.Life, 1)
            };
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, 3, 2, new ZoneSnapshot(20,
                    Array.Empty<CardSnapshot>()), life: Zone(life)),
                Player(1), UAPhase.Start));
            Canvas.ForceUpdateCanvases();
            yield return null;

            Transform first = FindPresented(root.transform, "life-a");
            Transform second = FindPresented(root.transform, "life-b");
            ParentChangeProbe firstProbe =
                first.gameObject.AddComponent<ParentChangeProbe>();
            ParentChangeProbe secondProbe =
                second.gameObject.AddComponent<ParentChangeProbe>();
            Transform firstParent = first.parent;
            int firstIndex = first.GetSiblingIndex();
            Vector3 firstPosition = first.localPosition;

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, 3, 1, new ZoneSnapshot(19,
                    Array.Empty<CardSnapshot>()),
                    hand: Zone(Card("drawn", "DEF/DRAWN", null, 0,
                        CardZone.Hand, 0)), life: Zone(life)),
                Player(1), UAPhase.Start));
            Canvas.ForceUpdateCanvases();
            yield return null;

            Assert.That(firstProbe.ChangeCount, Is.Zero);
            Assert.That(secondProbe.ChangeCount, Is.Zero);
            Assert.That(first.parent, Is.SameAs(firstParent));
            Assert.That(first.GetSiblingIndex(), Is.EqualTo(firstIndex));
            Assert.That(first.localPosition, Is.EqualTo(firstPosition));
            Assert.That(Mathf.DeltaAngle(0f, first.localEulerAngles.z),
                Is.EqualTo(-90f).Within(0.1f));
            Assert.That(Mathf.DeltaAngle(0f, second.localEulerAngles.z),
                Is.EqualTo(-90f).Within(0.1f));
        }

        [UnityTest]
        public IEnumerator DrawAnimationHidesNewLocalCardAndExtraDrawUntilCompletion()
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            UABattleAudioController audio = ConfigureAudio(
                fixture.Presenter.GetComponent<UABattleAudioController>());
            UAYesNoConfirmationDialog dialog = UAYesNoConfirmationDialog.Create(
                fixture.Presenter.transform, "AP draw confirmation");
            SetField(fixture.Presenter, "extraDrawDialog", dialog);
            fixture.Presenter.ApplySnapshot(DrawSnapshot(1, 20, "old"));
            fixture.Presenter.ApplySnapshot(DrawSnapshot(2, 19, "old", "drawn"));
            CanvasGroup drawn = FindPresented(fixture.PlayerHand, "drawn")
                .GetComponent<CanvasGroup>();
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();

            Assert.That(controller.IsPlaying, Is.True);
            Assert.That(audio.DrawPlayCount, Is.EqualTo(1));
            Assert.That(drawn.alpha, Is.Zero);
            Assert.That(drawn.blocksRaycasts, Is.False);
            Assert.That(drawn.interactable, Is.False);
            Assert.That(dialog.gameObject.activeSelf, Is.False);

            yield return new WaitForSecondsRealtime(1.7f);

            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(drawn.alpha, Is.EqualTo(1f));
            Assert.That(drawn.blocksRaycasts, Is.True);
            Assert.That(drawn.interactable, Is.True);
            Assert.That(dialog.gameObject.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator NewerEffectSnapshotStaysHiddenUntilQueuedDrawCompletes()
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(DrawSnapshot(1, 20, "old"));
            fixture.Presenter.ApplySnapshot(DrawSnapshot(2, 19, "old", "drawn"));
            fixture.Presenter.ApplySnapshot(DrawEffectSnapshot(3, "latest"));

            Assert.That(view.IsOpen, Is.False);
            Assert.That(FindPresented(fixture.PlayerHand, "drawn")
                .GetComponent<CanvasGroup>().alpha, Is.Zero);
            Assert.That(FindPresented(fixture.PlayerHand, "drawn")
                .GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            yield return new WaitForSecondsRealtime(1.7f);

            Assert.That(view.IsOpen, Is.True);
            Assert.That(view.Request.SessionId, Is.EqualTo("latest"));
            Assert.That(view.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RecoveryCancelsDrawRestoresCardAndLatestPanelExactlyOnce()
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(DrawSnapshot(1, 20, "old"));
            fixture.Presenter.ApplySnapshot(DrawEffectSnapshot(2, "stale"));
            CanvasGroup drawn = FindPresented(fixture.PlayerHand, "drawn")
                .GetComponent<CanvasGroup>();
            Assert.That(drawn.alpha, Is.Zero);
            fixture.Presenter.BeginRecovery();
            Assert.That(drawn.alpha, Is.EqualTo(1f));
            Assert.That(view.IsOpen, Is.False);
            fixture.Presenter.ApplyRecoverySnapshot(DrawEffectSnapshot(3, "recovery"));

            Assert.That(fixture.Presenter.GetComponent<UACombatAnimationController>()
                .IsPlaying, Is.False);
            Assert.That(drawn.alpha, Is.EqualTo(1f));
            Assert.That(view.Request.SessionId, Is.EqualTo("recovery"));
            Assert.That(view.OpenCount, Is.EqualTo(1));
            yield return new WaitForSecondsRealtime(1.7f);
            Assert.That(view.OpenCount, Is.EqualTo(1));
            Assert.That(view.Request.SessionId, Is.EqualTo("recovery"));
        }

        [UnityTest]
        public IEnumerator CancelledDrawRestoresLatestEffectPanelExactlyOnce()
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(DrawSnapshot(1, 20, "old"));
            fixture.Presenter.ApplySnapshot(DrawEffectSnapshot(2, "stale"));
            fixture.Presenter.ApplySnapshot(DrawEffectSnapshot(3, "latest"));
            Assert.That(view.IsOpen, Is.False);
            fixture.Presenter.GetComponent<UACombatAnimationController>().CancelAll();

            Assert.That(FindPresented(fixture.PlayerHand, "drawn")
                .GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
            Assert.That(view.Request.SessionId, Is.EqualTo("latest"));
            Assert.That(view.OpenCount, Is.EqualTo(1));
            yield return new WaitForSecondsRealtime(1.7f);
            Assert.That(view.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator DisabledDrawRestoresCardAndLatestEffectOnReenable()
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(DrawSnapshot(1, 20, "old"));
            fixture.Presenter.ApplySnapshot(DrawEffectSnapshot(2, "stale"));
            Assert.That(view.IsOpen, Is.False);
            fixture.Presenter.enabled = false;
            Assert.That(FindPresented(fixture.PlayerHand, "drawn")
                .GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
            fixture.Presenter.ApplySnapshot(DrawEffectSnapshot(3, "latest"));
            Assert.That(view.IsOpen, Is.False);
            fixture.Presenter.enabled = true;
            Assert.That(view.Request.SessionId, Is.EqualTo("latest"));
            Assert.That(view.OpenCount, Is.EqualTo(1));
            yield return new WaitForSecondsRealtime(1.7f);
            Assert.That(view.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator NewMatchCancelsDrawWithoutOpeningOldEffect()
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(DrawSnapshot(1, 20, "old"));
            fixture.Presenter.ApplySnapshot(DrawEffectSnapshot(2, "stale"));
            Assert.That(view.IsOpen, Is.False);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                matchId: "new-match"));
            Assert.That(fixture.Presenter.GetComponent<UACombatAnimationController>()
                .IsPlaying, Is.False);
            yield return new WaitForSecondsRealtime(1.7f);
            Assert.That(view.OpenCount, Is.Zero);
            Assert.That(view.IsOpen, Is.False);
        }

        [UnityTest]
        public IEnumerator OlderDrawCompletionDoesNotOpenPanelBeforeNewerDraw()
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(DrawSnapshot(1, 20, "old"));
            fixture.Presenter.ApplySnapshot(DrawSnapshot(2, 19, "old", "drawn"));
            fixture.Presenter.ApplySnapshot(Snapshot(3,
                DrawPlayer(18, "old", "drawn", "second"), Player(1),
                effectSession: DrawEffect("latest")));
            yield return new WaitForSecondsRealtime(1.7f);
            Assert.That(FindPresented(fixture.PlayerHand, "drawn")
                .GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
            Assert.That(FindPresented(fixture.PlayerHand, "second")
                .GetComponent<CanvasGroup>().alpha, Is.Zero);
            Assert.That(view.IsOpen, Is.False);
            yield return new WaitForSecondsRealtime(1.7f);
            Assert.That(view.Request.SessionId, Is.EqualTo("latest"));
            Assert.That(view.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CombatCompletesBeforeDrawAndCannotOpenDeferredPanel()
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            CardSnapshot attacker = Card("attacker", "DEF/A", null, 1,
                CardZone.FrontLine, 0, CardOrientation.Rested);
            var attack = new PendingAttackSnapshot(new PlayerId(1),
                new PlayerId(0), "attacker", null, 1, new[] { "life-back" }, 1);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, deck: new ZoneSnapshot(20, Array.Empty<CardSnapshot>()),
                    life: Zone(Card(null, null, "life-back", 0, CardZone.Life, 0))),
                Player(1, front: Zone(attacker)), UAPhase.Attack,
                pendingAttack: attack, attackStep: AttackStep.AwaitingBlockDecision));
            CardSnapshot life = Card("life", "DEF/LIFE", null, 0,
                CardZone.RevealedLife, 0);
            EffectSessionSnapshot session = DrawEffect("latest-trigger");
            SetAutoProperty(session, "RuleId", UATriggerEngine.LifeCardChoiceRuleId);
            PlayerSnapshot damage = Snapshot(2,
                Player(0, deck: new ZoneSnapshot(19, Array.Empty<CardSnapshot>()),
                    hand: Zone(Card("drawn", "DEF/DRAWN", null, 0, CardZone.Hand, 0)),
                    revealed: Zone(life)), Player(1, front: Zone(attacker)),
                UAPhase.Attack, pendingAttack: attack, effectSession: session,
                attackStep: AttackStep.TriggerCheck);
            SetAutoProperty(damage, "PendingTriggerCheck", new TriggerCheckSnapshot(
                new PlayerId(1), new PlayerId(0), new[] { "life" },
                Array.Empty<string>(), 0, null));
            fixture.Presenter.ApplySnapshot(damage);
            CanvasGroup drawn = FindPresented(fixture.PlayerHand, "drawn")
                .GetComponent<CanvasGroup>();
            Assert.That(drawn.alpha, Is.Zero);

            yield return new WaitForSecondsRealtime(3.3f);

            Assert.That(FindPresented(fixture.PlayerRevealed, "life")
                .GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
            Assert.That(drawn.alpha, Is.Zero,
                "Draw must still be playing after combat completes.");
            Assert.That(view.IsOpen, Is.False,
                "Combat completion cannot bypass the deferred Draw sequence.");
            yield return new WaitForSecondsRealtime(1.7f);
            Assert.That(drawn.alpha, Is.EqualTo(1f));
            Assert.That(view.Request.SessionId, Is.EqualTo("latest-trigger"));
            Assert.That(view.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator LastLocalDrawStartsWithDeckBackThenRevealsFace() =>
            CheckLastDeckDraw(true);

        [UnityTest]
        public IEnumerator LastOpponentDrawKeepsDeckBackFromFirstFrame() =>
            CheckLastDeckDraw(false);

        private IEnumerator CheckLastDeckDraw(bool local)
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            GameObject canvas = Track(new GameObject("last-draw-canvas",
                typeof(RectTransform), typeof(Canvas)));
            fixture.Presenter.transform.SetParent(canvas.transform, false);
            GameObject prefab = GetField<GameObject>(fixture.Presenter, "cardPrefab");
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite back = Track(Sprite.Create(texture, new Rect(0, 0, 2, 2),
                Vector2.zero));
            Sprite face = Track(Sprite.Create(texture, new Rect(0, 0, 1, 1),
                Vector2.zero));
            prefab.transform.Find("Back").GetComponent<Image>().sprite = back;
            prefab.transform.Find("Front").GetComponent<Image>().sprite = face;
            int seat = local ? 0 : 1;
            CardSnapshot drawn = Card(local ? "last-drawn" : null,
                local ? "DEF/LAST" : null, local ? null : "last-drawn-back",
                seat, CardZone.Hand, 0);
            PlayerStateSnapshot DrawingPlayer(int deck, bool inHand) =>
                Player(seat, deck: new ZoneSnapshot(deck, Array.Empty<CardSnapshot>()),
                    hand: inHand ? Zone(drawn) : EmptyZone());
            PlayerSnapshot DrawState(long revision, int deck, bool inHand) =>
                Snapshot(revision, local ? DrawingPlayer(deck, inHand) : Player(0),
                    local ? Player(1) : DrawingPlayer(deck, inHand));
            fixture.Presenter.ApplySnapshot(DrawState(1, 1, false));
            string deckKey = "deck-back:" + seat;
            Transform deckVisual = FindPresented(local ? fixture.PlayerDeck :
                fixture.OpponentDeck, deckKey);
            Assert.That(deckVisual.gameObject.activeInHierarchy, Is.True);
            Image deckBack = deckVisual.Find("Back").GetComponent<Image>();
            Assert.That(deckBack.sprite, Is.SameAs(back));
            fixture.Presenter.ApplySnapshot(DrawState(2, 0, true));
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence sequence = GetField<UACombatPreparedSequence>(
                controller, "current");
            UACombatVisualProxy moving = sequence.Cues.Single().Proxies.Single(
                proxy => proxy.Key == deckKey);
            CanvasGroup hand = FindPresented(local ? fixture.PlayerHand :
                fixture.OpponentHand, local ? "last-drawn" : "last-drawn-back")
                .GetComponent<CanvasGroup>();
            Assert.That(controller.IsPlaying, Is.True);
            Assert.That(deckVisual.gameObject.activeSelf, Is.False,
                "The authoritative empty deck must remain empty during the animation.");
            Assert.That(hand.alpha, Is.Zero);
            Assert.That(moving.Image.sprite, Is.SameAs(back),
                "Deck 1 -> 0 must still copy the card back on the first animation frame.");
            Assert.That(moving.SourceRect, Is.SameAs(deckBack.rectTransform));
            bool sawFace = false;
            float deadline = Time.realtimeSinceStartup + 3f;
            while (controller.IsPlaying && Time.realtimeSinceStartup < deadline)
            {
                if (local)
                {
                    Assert.That(moving.Image.sprite,
                        Is.SameAs(back).Or.SameAs(face));
                    sawFace |= moving.Image.sprite == face;
                }
                else
                {
                    Assert.That(moving.Image.sprite, Is.SameAs(back),
                        "Opponent flight must retain its back from the first frame through settle.");
                    Assert.That(FindPresented(fixture.OpponentHand, "last-drawn-back")
                        .Find("Front").gameObject.activeSelf, Is.False);
                }
                yield return null;
            }
            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(sawFace, Is.EqualTo(local));
            Assert.That(hand.alpha, Is.EqualTo(1f));
            Assert.That(controller.LiveProxyCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator DrawFlightUsesFaceLoadedAfterPrepareBeforeFlip()
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            fixture.Presenter.ApplySnapshot(DrawSnapshot(1, 20));
            GameObject visual = Track(UnityEngine.Object.Instantiate(
                GetField<GameObject>(fixture.Presenter, "cardPrefab")));
            Image image = visual.transform.Find("Front").GetComponent<Image>();
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite placeholder = Track(Sprite.Create(texture,
                new Rect(0, 0, 1, 1), Vector2.zero));
            Sprite face = Track(Sprite.Create(texture,
                new Rect(0, 0, 2, 2), Vector2.zero));
            var loader = new DeferredArtLoader();
            CardArtBinder binder = image.gameObject.AddComponent<CardArtBinder>();
            SetField(binder, "provider", new CardSpriteProvider(loader));
            SetField(binder, "placeholder", placeholder);
            GetField<Dictionary<string, GameObject>>(fixture.Presenter, "visuals")
                ["instance:drawn"] = visual;
            const string address = "tests/cold-draw-face";
            SetField(fixture.Presenter, "definitionArtResolver",
                new RecordingArtResolver { Address = address });

            fixture.Presenter.ApplySnapshot(DrawSnapshot(2, 19, "drawn"));
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence sequence = GetField<UACombatPreparedSequence>(
                controller, "current");
            Image moving = sequence.Cues[0].Proxies.Single(proxy =>
                proxy.Key == "deck-back:0").Image;
            Assert.That(loader.LoadCount(address), Is.EqualTo(1));
            Assert.That(image.sprite, Is.SameAs(placeholder));
            loader.Succeed(address, face);
            yield return WaitUntil(() => image.sprite == face);
            yield return new WaitForSecondsRealtime(0.8f);

            Assert.That(controller.IsPlaying, Is.True);
            Assert.That(moving.sprite, Is.SameAs(face),
                "A face loaded before the flip must replace the captured placeholder.");
        }

        [UnityTest]
        public IEnumerator DrawProxiesFinishAtDistinctRebuiltHandLayoutDestinations()
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            GameObject canvas = Track(new GameObject("Draw layout canvas",
                typeof(RectTransform), typeof(Canvas)));
            fixture.Presenter.transform.SetParent(canvas.transform, false);
            GameObject hand = Track(new GameObject("Layout hand",
                typeof(RectTransform), typeof(HorizontalLayoutGroup)));
            hand.transform.SetParent(canvas.transform, false);
            RectTransform handRect = (RectTransform)hand.transform;
            handRect.sizeDelta = new Vector2(500f, 140f);
            handRect.anchoredPosition = new Vector2(0f, -200f);
            HorizontalLayoutGroup layout = hand.GetComponent<HorizontalLayoutGroup>();
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 20f;
            SetField(fixture.Presenter, "playerHand", hand.transform);
            GameObject prefab = GetField<GameObject>(fixture.Presenter, "cardPrefab");
            ((RectTransform)prefab.transform).sizeDelta = new Vector2(80f, 112f);
            fixture.Presenter.ApplySnapshot(DrawSnapshot(1, 20, "old"));
            Canvas.ForceUpdateCanvases();
            fixture.Presenter.ApplySnapshot(DrawSnapshot(2, 18, "old", "first", "second"));
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence sequence = GetField<UACombatPreparedSequence>(
                controller, "current");
            var endpoints = new Dictionary<string, Vector2>();
            Action<UACombatAnimationCue> reveal = sequence.CueCompletion;
            sequence.CueCompletion = cue =>
            {
                UACombatVisualProxy moving = sequence.Cues.Single(item =>
                    item.Cue == cue).Proxies.Single(proxy => proxy.Key == "deck-back:0");
                endpoints[cue.DestinationKey] = moving.Rect.anchoredPosition;
                reveal(cue);
            };
            // Let the real Canvas layout rebuild after same-frame reconcile/Prepare.
            yield return null;
            yield return null;
            RectTransform overlay = (RectTransform)sequence.Cues[0].Proxies[0].Rect.parent;
            Vector2 LayoutCenter(string id)
            {
                RectTransform front = (RectTransform)FindPresented(hand.transform, id)
                    .Find("Front");
                return overlay.InverseTransformPoint(front.TransformPoint(front.rect.center));
            }
            Vector2 first = LayoutCenter("first");
            Vector2 second = LayoutCenter("second");
            Assert.That(Vector2.Distance(first, second), Is.GreaterThan(50f));
            float deadline = Time.realtimeSinceStartup + 4f;
            while (controller.IsPlaying && Time.realtimeSinceStartup < deadline)
                yield return null;

            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(endpoints, Has.Count.EqualTo(2));
            Assert.That(Vector2.Distance(endpoints["instance:first"], first), Is.LessThan(0.1f));
            Assert.That(Vector2.Distance(endpoints["instance:second"], second), Is.LessThan(0.1f));
        }

        [UnityTest]
        public IEnumerator ColdOpponentEntryFirstVisibleFrameUsesLoadedPublicFace() =>
            CheckColdOpponentEntry(queued: false);

        [UnityTest]
        public IEnumerator ColdOpponentEntryLoadedWhileQueuedUsesPublicFaceOnStart() =>
            CheckColdOpponentEntry(queued: true);

        private IEnumerator CheckColdOpponentEntry(bool queued)
        {
            var art = PrepareColdOpponentEntry(queued);
            UACombatAnimationController controller = art.Fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            Assert.That(art.Face.sprite, Is.SameAs(art.Placeholder));
            Assert.That(art.Proxy.Image.sprite, Is.SameAs(art.Placeholder));
            Assert.That(art.Face.enabled, Is.False);
            Assert.That(art.View.IsOpen, Is.False);
            Assert.That(art.Loader.LoadCount("tests/cold-entry-face"), Is.EqualTo(1));
            float start = Time.realtimeSinceStartup;
            float deadline = start + 5f;
            float firstVisible = -1f;
            bool loaded = false;
            while (controller.IsPlaying && Time.realtimeSinceStartup < deadline)
            {
                if (!loaded && Time.realtimeSinceStartup - start >= 0.2f)
                {
                    art.Loader.Succeed("tests/cold-entry-face", art.Loaded);
                    loaded = true;
                }
                if (art.Proxy.Rect != null && art.Proxy.Rect.gameObject.activeSelf &&
                    art.Proxy.Group.alpha > 0f)
                {
                    Assert.That(art.Proxy.Image.sprite, Is.SameAs(art.Loaded),
                        "Entry's first visible frame must use the loaded public face, not the captured placeholder.");
                    Assert.That(art.Face.sprite, Is.SameAs(art.Loaded));
                    if (firstVisible < 0f)
                        firstVisible = Time.realtimeSinceStartup;
                }
                yield return null;
            }
            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(firstVisible, Is.GreaterThanOrEqualTo(start + 0.2f));
            Assert.That(Time.realtimeSinceStartup - firstVisible,
                Is.InRange(1.1f, 1.5f), "Loading must precede the existing 1.2 second performance.");
            Assert.That(art.Face.enabled, Is.True);
            Assert.That(controller.LiveProxyCount, Is.Zero);
            Assert.That(art.View.Request.SessionId, Is.EqualTo("cold-latest"));
            Assert.That(art.View.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ColdOpponentEntryCancellationRestoresFaceAndPanelWhileArtPending()
        {
            var art = PrepareColdOpponentEntry(queued: false);
            UACombatAnimationController controller = art.Fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(art.Proxy.Group.alpha, Is.Zero,
                "Pending public art must not expose the placeholder before cancellation.");
            Assert.That(art.Face.enabled, Is.False);
            Assert.That(art.View.IsOpen, Is.False);
            controller.CancelAll();
            yield return null;
            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(controller.LiveProxyCount, Is.Zero);
            Assert.That(art.Face.enabled, Is.True);
            Assert.That(art.View.Request.SessionId, Is.EqualTo("cold-latest"));
            Assert.That(art.View.OpenCount, Is.EqualTo(1));
            art.Loader.Succeed("tests/cold-entry-face", art.Loaded);
            yield return WaitUntil(() => art.Face.sprite == art.Loaded);
            Assert.That(art.Face.enabled, Is.True);
            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(controller.LiveProxyCount, Is.Zero);
            Assert.That(art.View.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ColdOpponentEntryFailedArtFinishesFallbackAndUnblocksPanel()
        {
            var art = PrepareColdOpponentEntry(queued: false);
            LogAssert.Expect(LogType.Warning,
                "Failed to load card art 'tests/cold-entry-face': Test sprite failure.");
            art.Loader.Fail("tests/cold-entry-face");
            yield return FinishEntryQueue(art.Fixture.Presenter
                .GetComponent<UACombatAnimationController>());
            Assert.That(art.Face.sprite, Is.SameAs(art.Placeholder));
            Assert.That(art.Face.enabled, Is.True);
            Assert.That(art.View.OpenCount, Is.EqualTo(1));
        }

        private (PresenterFixture Fixture, RecordingEffectCardView View,
            DeferredArtLoader Loader, Image Face, Sprite Placeholder,
            Sprite Loaded, UACombatVisualProxy Proxy) PrepareColdOpponentEntry(bool queued)
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            ZoneSnapshot hiddenHand = Zone(Card(null, null, "cold-hidden", 1,
                CardZone.Hand, 0));
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                queued ? Player(0, hand: Zone(EntryCard("entry", CardZone.Hand))) : Player(0),
                Player(1, hand: hiddenHand)));
            if (queued)
                fixture.Presenter.ApplySnapshot(Snapshot(2,
                    Player(0, front: Zone(EntryCard("entry", CardZone.FrontLine))),
                    Player(1, hand: hiddenHand)));
            GameObject visual = Track(UnityEngine.Object.Instantiate(
                GetField<GameObject>(fixture.Presenter, "cardPrefab")));
            Image face = visual.transform.Find("Front").GetComponent<Image>();
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite placeholder = Track(Sprite.Create(texture,
                new Rect(0, 0, 1, 1), Vector2.zero));
            Sprite loaded = Track(Sprite.Create(texture,
                new Rect(0, 0, 2, 2), Vector2.zero));
            var loader = new DeferredArtLoader();
            CardArtBinder binder = face.gameObject.AddComponent<CardArtBinder>();
            SetField(binder, "provider", new CardSpriteProvider(loader));
            SetField(binder, "placeholder", placeholder);
            GetField<Dictionary<string, GameObject>>(fixture.Presenter, "visuals")
                ["instance:cold-public"] = visual;
            SetField(fixture.Presenter, "definitionArtResolver",
                new RecordingArtResolver { Address = "tests/cold-entry-face" });
            // The already-playing local card needs no new address load.
            GetField<Dictionary<string, string>>(fixture.Presenter, "artCache")
                ["DEF/entry"] = "-";
            fixture.Presenter.ApplySnapshot(Snapshot(queued ? 3 : 2,
                queued ? Player(0, front: Zone(EntryCard("entry", CardZone.FrontLine))) : Player(0),
                Player(1, front: Zone(EntryCard("cold-public", CardZone.FrontLine, owner: 1))),
                effectSession: DrawEffect("cold-latest")));
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence sequence = queued
                ? GetField<Queue<UACombatPreparedSequence>>(controller, "queue").Single()
                : GetField<UACombatPreparedSequence>(controller, "current");
            return (fixture, view, loader, face, placeholder, loaded,
                sequence.Cues.Single().Proxies.Single());
        }

        [UnityTest]
        public IEnumerator CharacterEntryFinishesBeforeLatestEffectPanel()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            UABattleAudioController audio = ConfigureAudio(
                fixture.Presenter.GetComponent<UABattleAudioController>());
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            ApplyEntryBefore(fixture);
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(2, 1, MatchEventType.CardPlayed, "character")
            });
            fixture.Presenter.ApplySnapshot(EntryAfter(2, "stale"));
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            Image face = EntryFace(fixture);
            Assert.That(controller.IsPlaying, Is.True);
            Assert.That(audio.CardPlayCount, Is.EqualTo(1));
            Assert.That(face.enabled, Is.False);
            Assert.That(view.IsOpen, Is.False);
            Assert.That(GetField<long>(fixture.Presenter,
                "characterPlayedEventRevision"), Is.EqualTo(-1));
            fixture.Presenter.ApplySnapshot(EntryAfter(3, "latest"));
            Assert.That(face.enabled, Is.False);
            Assert.That(view.IsOpen, Is.False);
            yield return FinishEntryQueue(controller);
            Assert.That(face.enabled, Is.True);
            Assert.That(view.Request.SessionId, Is.EqualTo("latest"));
            Assert.That(view.OpenCount, Is.EqualTo(1));
            Assert.That(audio.CardPlayCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RaidEntryHidesOnlyTopFaceWhileBodyRemainsVisible()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            UABattleAudioController audio = ConfigureAudio(
                fixture.Presenter.GetComponent<UABattleAudioController>());
            CardSnapshot body = EntryCard("body", CardZone.FrontLine);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(EntryCard("entry", CardZone.Hand)),
                    front: Zone(body)), Player(1)));
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(2, 1, MatchEventType.RaidPerformed, "entry")
            });
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(Card("entry", "DEF/entry", null, 0,
                    CardZone.FrontLine, 0, raid: new[]
                    {
                        Layer("body", "DEF/body", null, 0),
                        Layer("entry", "DEF/entry", null, 0)
                    }, printedBP: 4000, currentBP: 4000))), Player(1)));
            Transform root = FindPresented(fixture.PlayerFront, "entry");
            Image face = root.Find("Front").GetComponent<Image>();
            Image bodyFace = root.Find("RaidLayers/body/Front").GetComponent<Image>();
            Assert.That(face.enabled, Is.False);
            Assert.That(audio.CardPlayCount, Is.EqualTo(1));
            Assert.That(root.gameObject.activeInHierarchy, Is.True);
            Assert.That(root.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1f));
            Assert.That(bodyFace.enabled, Is.True);
            Assert.That(bodyFace.gameObject.activeInHierarchy, Is.True);
            Assert.That(GetField<long>(fixture.Presenter,
                "raidPerformedEventRevision"), Is.EqualTo(-1));
            yield return FinishEntryQueue(fixture.Presenter
                .GetComponent<UACombatAnimationController>());
            Assert.That(face.enabled, Is.True);
            Assert.That(bodyFace.gameObject.activeInHierarchy, Is.True);
        }

        [UnityTest]
        public IEnumerator EntryAndDrawShareOneSequenceBeforePanel()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            ApplyEntryBefore(fixture, draw: true);
            fixture.Presenter.ApplySnapshot(EntryAfter(2, "latest", draw: true));
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            Image face = EntryFace(fixture);
            CanvasGroup drawn = FindPresented(fixture.PlayerHand, "drawn")
                .GetComponent<CanvasGroup>();
            Assert.That(face.enabled, Is.False);
            UACombatPreparedSequence sequence = GetField<UACombatPreparedSequence>(
                controller, "current");
            Assert.That(sequence.Cues.Select(item => item.Cue.Type), Is.EqualTo(new[]
            {
                UACombatAnimationCueType.Entry, UACombatAnimationCueType.Draw
            }));
            Assert.That(GetField<UACombatPreparedSequence>(fixture.Presenter,
                "deferredEntrySequence"), Is.SameAs(sequence));
            Assert.That(GetField<UACombatPreparedSequence>(fixture.Presenter,
                "deferredDrawSequence"), Is.SameAs(sequence));
            Assert.That(GetField<Queue<UACombatPreparedSequence>>(controller,
                "queue"), Is.Empty, "The merged sequence must be enqueued once.");
            Assert.That(drawn.alpha, Is.Zero);
            Assert.That(view.IsOpen, Is.False);
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.That(face.enabled, Is.True);
            Assert.That(controller.IsPlaying, Is.True);
            Assert.That(drawn.alpha, Is.Zero);
            Assert.That(view.IsOpen, Is.False);
            yield return FinishEntryQueue(controller);
            Assert.That(drawn.alpha, Is.EqualTo(1f));
            Assert.That(drawn.blocksRaycasts, Is.True);
            Assert.That(drawn.interactable, Is.True);
            Assert.That(view.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator OutsideEntryStartsAtOutsideAnchor() =>
            CheckEntrySource(CardZone.Outside);

        [UnityTest]
        public IEnumerator RemovedEntryStartsAtRemovedAnchor() =>
            CheckEntrySource(CardZone.Removed);

        private IEnumerator CheckEntrySource(CardZone zone)
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            CardSnapshot source = EntryCard("entry", zone);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, outside: zone == CardZone.Outside ? Zone(source) : null,
                    removed: zone == CardZone.Removed ? Zone(source) : null), Player(1)));
            fixture.Presenter.ApplySnapshot(EntryAfter(2, null));
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.True);
            UACombatVisualProxy proxy = GetField<UACombatPreparedSequence>(controller,
                "current").Cues.Single().Proxies.Single();
            Transform anchor = zone == CardZone.Outside
                ? fixture.PlayerOutside : fixture.PlayerRemoved;
            RectTransform sourceRect = (RectTransform)anchor;
            Vector2 expected = proxy.Rect.parent.InverseTransformPoint(
                sourceRect.TransformPoint(sourceRect.rect.center));
            Assert.That(Vector2.Distance(proxy.Rect.anchoredPosition, expected),
                Is.LessThan(0.01f));
            Assert.That(EntryFace(fixture).enabled, Is.False);
            yield return FinishEntryQueue(controller);
            Assert.That(EntryFace(fixture).enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator OpponentHiddenHandEntryUsesEventAndPublicFace()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0),
                Player(1, hand: new ZoneSnapshot(2, new[]
                {
                    Card(null, null, "hidden-a", 1, CardZone.Hand, 0),
                    Card(null, null, "hidden-b", 1, CardZone.Hand, 1)
                }))));
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(2, 1, MatchEventType.CardPlayed, "character")
            });
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0),
                Player(1, front: Zone(EntryCard("public", CardZone.FrontLine,
                    owner: 1)))));
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.True);
            UACombatVisualProxy proxy = GetField<UACombatPreparedSequence>(controller,
                "current").Cues.Single().Proxies.Single();
            Image face = FindPresented(fixture.OpponentFront, "public")
                .Find("Front").GetComponent<Image>();
            Vector2 expected = proxy.Rect.parent.InverseTransformPoint(
                fixture.OpponentHand.position);
            Assert.That(Vector2.Distance(proxy.Rect.anchoredPosition, expected),
                Is.LessThan(0.01f));
            Assert.That(proxy.Image.sprite, Is.SameAs(face.sprite));
            Assert.That(proxy.Image.sprite, Is.Not.Null);
            Assert.That(face.enabled, Is.False);
            yield return FinishEntryQueue(controller);
            Assert.That(face.enabled, Is.True);
        }

        [UnityTest]
        public IEnumerator MultipleEntriesRevealPerCueAndOpenPanelOnce()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(EntryCard("first", CardZone.Hand),
                    EntryCard("second", CardZone.Hand, 1))), Player(1)));
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(EntryCard("first", CardZone.FrontLine),
                    EntryCard("second", CardZone.FrontLine, 1))), Player(1),
                effectSession: DrawEffect("latest")));
            Image first = FindPresented(fixture.PlayerFront, "first")
                .Find("Front").GetComponent<Image>();
            Image second = FindPresented(fixture.PlayerFront, "second")
                .Find("Front").GetComponent<Image>();
            Assert.That(first.enabled, Is.False);
            Assert.That(second.enabled, Is.False);
            Assert.That(view.IsOpen, Is.False);
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.That(first.enabled, Is.True);
            Assert.That(second.enabled, Is.False);
            Assert.That(view.IsOpen, Is.False);
            yield return FinishEntryQueue(fixture.Presenter
                .GetComponent<UACombatAnimationController>());
            Assert.That(second.enabled, Is.True);
            Assert.That(view.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator OlderEntryCompletionCannotOpenPanelBeforeQueuedEntry()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(EntryCard("entry", CardZone.Hand),
                    EntryCard("second", CardZone.Hand, 1))), Player(1)));
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, hand: Zone(EntryCard("second", CardZone.Hand)),
                    front: Zone(EntryCard("entry", CardZone.FrontLine))), Player(1),
                effectSession: DrawEffect("stale")));
            Assert.That(EntryFace(fixture).enabled, Is.False);
            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, front: Zone(EntryCard("entry", CardZone.FrontLine),
                    EntryCard("second", CardZone.FrontLine, 1))), Player(1),
                effectSession: DrawEffect("latest")));
            Image second = FindPresented(fixture.PlayerFront, "second")
                .Find("Front").GetComponent<Image>();
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.That(EntryFace(fixture).enabled, Is.True);
            Assert.That(second.enabled, Is.False);
            Assert.That(view.IsOpen, Is.False);
            yield return FinishEntryQueue(fixture.Presenter
                .GetComponent<UACombatAnimationController>());
            Assert.That(second.enabled, Is.True);
            Assert.That(view.Request.SessionId, Is.EqualTo("latest"));
            Assert.That(view.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator SameInstanceEntryOldCueCannotRevealLatestFace() =>
            CheckSameInstanceEntryOwnership("cue");

        [UnityTest]
        public IEnumerator SameInstanceEntryOldSequenceCannotRevealLatestFace() =>
            CheckSameInstanceEntryOwnership("sequence");

        [UnityTest]
        public IEnumerator SameInstanceEntryRepeatedOldCancellationCannotRevealLatestFace() =>
            CheckSameInstanceEntryOwnership("cancel");

        [UnityTest]
        public IEnumerator SameInstanceEntryLatestSequenceReleasesFaceWhenCueCallbackIsAbsent() =>
            CheckSameInstanceEntryOwnership("sequence", skipLatestCue: true);

        [UnityTest]
        public IEnumerator SameInstanceEntryCancelAllRestoresLatestFaceAndPanel() =>
            CheckSameInstanceEntryOwnership("cancel-all");

        private IEnumerator CheckSameInstanceEntryOwnership(string staleCallback,
            bool skipLatestCue = false)
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            ApplyEntryBefore(fixture);
            fixture.Presenter.ApplySnapshot(EntryAfter(2, "stale"));
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            Image face = EntryFace(fixture);
            UACombatPreparedSequence oldSequence = GetField<UACombatPreparedSequence>(
                controller, "current");
            Action<UACombatAnimationCue> oldCue = oldSequence.CueCompletion;
            Action oldCompletion = oldSequence.Completion;
            Action oldCancellation = oldSequence.Cancellation;
            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, hand: Zone(EntryCard("entry", CardZone.Hand))), Player(1)));
            Assert.That(FindPresented(fixture.PlayerHand, "entry")
                .Find("Front").GetComponent<Image>(), Is.SameAs(face));
            fixture.Presenter.ApplySnapshot(EntryAfter(4, "latest"));
            UACombatPreparedSequence latest = GetField<Queue<UACombatPreparedSequence>>(
                controller, "queue").Single();
            Assert.That(latest.Cues.Single().Proxies.Single().SourceImage, Is.SameAs(face),
                "Hand -> Front -> Hand -> Front reuses the same real Image.");
            Assert.That(face.enabled, Is.False);
            Assert.That(view.IsOpen, Is.False);
            if (skipLatestCue)
                latest.CueCompletion = null;
            if (staleCallback == "cancel-all")
            {
                controller.CancelAll();
                oldCancellation();
                oldCancellation();
                yield return null;
                Assert.That(controller.IsPlaying, Is.False);
                Assert.That(controller.LiveProxyCount, Is.Zero);
                Assert.That(face.enabled, Is.True);
                Assert.That(view.Request.SessionId, Is.EqualTo("latest"));
                Assert.That(view.OpenCount, Is.EqualTo(1));
                yield break;
            }
            void ReplayOldCallback()
            {
                if (staleCallback == "cue")
                    oldCue(oldSequence.Cues.Single().Cue);
                else if (staleCallback == "sequence")
                    oldCompletion();
                else
                {
                    oldCancellation();
                    oldCancellation();
                }
            }
            ReplayOldCallback();
            Assert.That(face.enabled, Is.False,
                "An old Entry callback must not release the newer sequence's hidden face.");
            Assert.That(GetField<UACombatPreparedSequence>(fixture.Presenter,
                "deferredEntrySequence"), Is.SameAs(latest));
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.That(controller.IsPlaying, Is.True);
            Assert.That(face.enabled, Is.False,
                "Natural old cue and sequence completion must preserve the latest owner.");
            ReplayOldCallback();
            Assert.That(face.enabled, Is.False,
                "Repeated stale callbacks while the new Entry plays must remain harmless.");
            Assert.That(view.IsOpen, Is.False);
            yield return FinishEntryQueue(controller);
            Assert.That(face.enabled, Is.True);
            Assert.That(view.Request.SessionId, Is.EqualTo("latest"));
            Assert.That(view.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator CancelledEntryRestoresFacesDrawAndLatestPanel() =>
            CheckEntryLifecycle("cancel");

        [UnityTest]
        public IEnumerator DisabledEntryPresenterRestoresLatestPanelOnEnable() =>
            CheckEntryLifecycle("disable");

        [UnityTest]
        public IEnumerator DisabledEntryControllerRestoresLatestPanel() =>
            CheckEntryLifecycle("controller-disable");

        [UnityTest]
        public IEnumerator RecoveryCancelsEntryWithoutOpeningOldPanel() =>
            CheckEntryLifecycle("recovery");

        [UnityTest]
        public IEnumerator RecoverySnapshotCancelsEntryWithoutOpeningOldPanel() =>
            CheckEntryLifecycle("recovery-snapshot");

        [UnityTest]
        public IEnumerator NewMatchCancelsEntryWithoutOpeningOldPanel() =>
            CheckEntryLifecycle("match");

        [UnityTest]
        public IEnumerator DestroyedEntryPresenterRestoresFacesAndClearsEvents() =>
            CheckEntryLifecycle("destroy");

        private IEnumerator CheckEntryLifecycle(string action)
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView view = BindDrawEffectView(fixture);
            ApplyEntryBefore(fixture, draw: true);
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(2, 1, MatchEventType.CardPlayed, "character"),
                new MatchEvent(2, 2, MatchEventType.RaidPerformed, "entry")
            });
            fixture.Presenter.ApplySnapshot(EntryAfter(2, "stale", draw: true));
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            Image face = EntryFace(fixture);
            CanvasGroup draw = FindPresented(fixture.PlayerHand, "drawn")
                .GetComponent<CanvasGroup>();
            Assert.That(face.enabled, Is.False);
            Assert.That(draw.alpha, Is.Zero);
            Assert.That(view.IsOpen, Is.False);
            UACombatPreparedSequence sequence = GetField<UACombatPreparedSequence>(
                controller, "current");
            Action cancelAgain = sequence.Cancellation;
            Action completeAgain = sequence.Completion;
            bool restoredBeforeNewMatchRetirement = false;
            if (action == "match")
            {
                sequence.Cancellation = () =>
                {
                    cancelAgain();
                    Assert.That(face.enabled, Is.True,
                        "Cancellation must restore the face before new-match visual retirement.");
                    Assert.That(draw.alpha, Is.EqualTo(1f));
                    Assert.That(draw.blocksRaycasts, Is.True);
                    Assert.That(draw.interactable, Is.True);
                    restoredBeforeNewMatchRetirement = true;
                };
            }
            if (action == "match" || action == "disable" || action == "destroy")
                fixture.Presenter.ApplyEvents(new[]
                {
                    new MatchEvent(8, 1, MatchEventType.CardPlayed, "character"),
                    new MatchEvent(8, 2, MatchEventType.RaidPerformed, "entry")
                });
            if (action == "match")
                fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                    matchId: "new-entry-match"));
            else if (action == "recovery" || action == "recovery-snapshot")
            {
                fixture.Presenter.ApplyEvents(new[]
                {
                    new MatchEvent(8, 1, MatchEventType.CardPlayed, "character"),
                    new MatchEvent(8, 2, MatchEventType.RaidPerformed, "entry")
                });
                if (action == "recovery")
                    fixture.Presenter.BeginRecovery();
                else
                    fixture.Presenter.ApplyRecoverySnapshot(EntryAfter(3, "latest", draw: true));
            }
            else
            {
                fixture.Presenter.ApplySnapshot(EntryAfter(3, "latest", draw: true));
                if (action == "cancel")
                    controller.CancelAll();
                else if (action == "disable")
                    fixture.Presenter.enabled = false;
                else if (action == "controller-disable")
                    controller.enabled = false;
                else
                {
                    UnityEngine.Object.Destroy(fixture.Presenter);
                    yield return null;
                }
            }
            // Replaying a captured callback must recover visuals even after
            // lifecycle cleanup cleared the sequence fields, without stale UI.
            // ResetForNewMatch destroys the old visuals. Observe restoration
            // in its cancellation callback, before Destroy disables them.
            if (action == "match")
                Assert.That(restoredBeforeNewMatchRetirement, Is.True);
            else
            {
                Assert.That(face.enabled, Is.True);
                Assert.That(draw.alpha, Is.EqualTo(1f));
                Assert.That(draw.blocksRaycasts, Is.True);
                Assert.That(draw.interactable, Is.True);
            }
            if (action != "destroy")
            {
                cancelAgain();
                completeAgain();
            }
            Assert.That(GetField<long>(fixture.Presenter,
                "characterPlayedEventRevision"), Is.EqualTo(-1));
            Assert.That(GetField<long>(fixture.Presenter,
                "raidPerformedEventRevision"), Is.EqualTo(-1));
            Assert.That(GetField<UACombatPreparedSequence>(fixture.Presenter,
                "deferredEntrySequence"), Is.Null);
            Assert.That(GetField<UACombatPreparedSequence>(fixture.Presenter,
                "deferredDrawSequence"), Is.Null);
            if (action == "disable" || action == "recovery" ||
                action == "match" || action == "destroy")
                Assert.That(view.OpenCount, Is.Zero);
            yield return null;
            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(controller.LiveProxyCount, Is.Zero);
            if (action == "disable")
                fixture.Presenter.enabled = true;
            if (action == "recovery")
                fixture.Presenter.ApplyRecoverySnapshot(EntryAfter(3, "latest", draw: true));
            if (action == "match" || action == "destroy")
            {
                Assert.That(view.IsOpen, Is.False);
                Assert.That(view.OpenCount, Is.Zero);
                if (action == "match")
                    Assert.That(face == null, Is.True,
                        "Old-match visuals must be retired by the next frame.");
            }
            else
            {
                Assert.That(view.IsOpen, Is.True);
                Assert.That(view.Request.SessionId, Is.EqualTo("latest"));
                Assert.That(view.OpenCount, Is.EqualTo(1));
            }
        }

        [UnityTest]
        public IEnumerator RetirementCompletesBeforeEntryDrawAndLatestPanel()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView panel = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(EntryCard("retiring", CardZone.FrontLine)),
                    hand: Zone(EntryCard("entering", CardZone.Hand)),
                    deck: new ZoneSnapshot(20, Array.Empty<CardSnapshot>())), Player(1)));
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, outside: Zone(EntryCard("retiring", CardZone.Outside)),
                    front: Zone(EntryCard("entering", CardZone.FrontLine)),
                    hand: Zone(EntryCard("drawn", CardZone.Hand)),
                    deck: new ZoneSnapshot(19, Array.Empty<CardSnapshot>())), Player(1),
                effectSession: DrawEffect("stale")));
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence current = GetField<UACombatPreparedSequence>(controller, "current");
            Assert.That(current.Cues.Select(item => item.Cue.Type), Is.EqualTo(new[]
            {
                UACombatAnimationCueType.Retirement
            }));
            Assert.That(GetField<Queue<UACombatPreparedSequence>>(controller, "queue")
                .Single().Cues.Select(item => item.Cue.Type), Is.EqualTo(new[]
            {
                UACombatAnimationCueType.Entry, UACombatAnimationCueType.Draw
            }));
            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, outside: Zone(EntryCard("retiring", CardZone.Outside)),
                    front: Zone(EntryCard("entering", CardZone.FrontLine)),
                    hand: Zone(EntryCard("drawn", CardZone.Hand)),
                    deck: new ZoneSnapshot(19, Array.Empty<CardSnapshot>())), Player(1),
                effectSession: DrawEffect("latest")));
            Assert.That(panel.IsOpen, Is.False);
            yield return FinishEntryQueue(controller);
            Assert.That(panel.Request.SessionId, Is.EqualTo("latest"));
            Assert.That(panel.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RetirementRevealsDestinationsPerCueBeforeLatestPanel()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView panel = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(EntryCard("first", CardZone.FrontLine))),
                Player(1, front: Zone(EntryCard("second", CardZone.FrontLine, owner: 1)))));
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, outside: Zone(EntryCard("first", CardZone.Outside))),
                Player(1, outside: Zone(EntryCard("second", CardZone.Outside, owner: 1))),
                effectSession: DrawEffect("latest")));
            CanvasGroup first = FindPresented(fixture.PlayerOutside, "first").GetComponent<CanvasGroup>();
            CanvasGroup second = FindPresented(fixture.OpponentOutside, "second").GetComponent<CanvasGroup>();
            Assert.That(first.alpha, Is.Zero);
            Assert.That(second.alpha, Is.Zero);
            Assert.That(first.blocksRaycasts, Is.False);
            Assert.That(first.interactable, Is.False);
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.That(first.alpha, Is.EqualTo(1f));
            Assert.That(second.alpha, Is.Zero);
            Assert.That(panel.IsOpen, Is.False);
            yield return FinishEntryQueue(fixture.Presenter.GetComponent<UACombatAnimationController>());
            Assert.That(second.alpha, Is.EqualTo(1f));
            Assert.That(panel.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RetirementFreezesLocalFrontSlotsUntilSequenceEnds() =>
            CheckRetirementBoardSlots(CardZone.FrontLine, 0);

        [UnityTest]
        public IEnumerator SameOwnerRetirementsExposeEachCompletedCardBeforePanel()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView panel = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0, front: Zone(
                EntryCard("first", CardZone.FrontLine), EntryCard("second", CardZone.FrontLine, 1))), Player(1)));
            Transform firstSource = FindPresented(fixture.PlayerFront, "first");
            Transform firstParent = firstSource.parent;
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite firstFace = Track(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one));
            firstSource.Find("Front").GetComponent<Image>().sprite = firstFace;
            Sprite secondFace = FindPresented(fixture.PlayerFront, "second").Find("Front").GetComponent<Image>().sprite;
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0, outside: Zone(
                EntryCard("first", CardZone.Outside), EntryCard("second", CardZone.Outside, 1))), Player(1),
                effectSession: DrawEffect("latest")));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence sequence = GetField<UACombatPreparedSequence>(controller, "current");
            Action<UACombatAnimationCue> completeCue = sequence.CueCompletion;
            var facesAtCompletion = new List<Sprite[]>();
            var panelsAtCompletion = new List<bool>();
            sequence.CueCompletion = cue =>
            {
                completeCue(cue);
                facesAtCompletion.Add(VisibleSidelineFaces(fixture.PlayerOutside));
                panelsAtCompletion.Add(panel.IsOpen);
            };
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.That(facesAtCompletion.Count, Is.EqualTo(1));
            Assert.That(facesAtCompletion[0], Is.EqualTo(new[] { firstFace }), "A must be public before B finishes.");
            Assert.That(firstSource.parent, Is.SameAs(firstParent), "A retained board source must never be reparented for the cue preview.");
            Assert.That(FindPresented(fixture.PlayerOutside, "second").GetComponent<CanvasGroup>().alpha, Is.Zero);
            Assert.That(panel.IsOpen, Is.False);
            yield return FinishEntryQueue(controller);
            Assert.That(facesAtCompletion[1], Is.EqualTo(new[] { secondFace }));
            Assert.That(panelsAtCompletion, Is.EqualTo(new[] { false, false }));
            Assert.That(VisibleSidelineFaces(fixture.PlayerOutside), Is.EqualTo(new[] { secondFace }));
            Assert.That(panel.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator NewSnapshotInvalidatesCompletedSidelineCuePreview()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0, front: Zone(
                EntryCard("first", CardZone.FrontLine), EntryCard("second", CardZone.FrontLine, 1))), Player(1)));
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0, outside: Zone(
                EntryCard("first", CardZone.Outside), EntryCard("second", CardZone.Outside, 1))), Player(1)));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.That(VisibleSidelineFaces(fixture.PlayerOutside).Length, Is.EqualTo(1));
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite latestFace = Track(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one));
            fixture.Presenter.ApplySnapshot(Snapshot(3, Player(0,
                outside: Zone(EntryCard("latest", CardZone.Outside))), Player(1)));
            FindPresented(fixture.PlayerOutside, "latest").Find("Front").GetComponent<Image>().sprite = latestFace;
            Assert.That(VisibleSidelineFaces(fixture.PlayerOutside), Is.EqualTo(new[] { latestFace }));
            yield return FinishEntryQueue(controller);
            Assert.That(VisibleSidelineFaces(fixture.PlayerOutside), Is.EqualTo(new[] { latestFace }),
                "An older cue must never replace the latest authoritative top card.");
        }

        private static Sprite[] VisibleSidelineFaces(Transform outside) => outside
            .GetComponentsInChildren<Image>().Where(image => image.sprite != null &&
                image.GetComponentsInParent<CanvasGroup>().All(group => group.alpha > 0f))
            .Select(image => image.sprite).ToArray();

        [UnityTest]
        public IEnumerator InvalidatedRetirementPreviewReleasesSourceInHand() =>
            CheckInvalidatedRetirementPreview(CardZone.Hand, 0);

        [UnityTest]
        public IEnumerator InvalidatedRetirementPreviewReleasesSourceInFront() =>
            CheckInvalidatedRetirementPreview(CardZone.FrontLine, 0);

        [UnityTest]
        public IEnumerator InvalidatedRetirementPreviewReleasesSourceInOtherOutside() =>
            CheckInvalidatedRetirementPreview(CardZone.Outside, 1);

        private IEnumerator CheckInvalidatedRetirementPreview(CardZone destination, int owner)
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView panel = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0, front: Zone(
                EntryCard("first", CardZone.FrontLine), EntryCard("second", CardZone.FrontLine, 1))), Player(1)));
            Transform source = FindPresented(fixture.PlayerFront, "first");
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0, outside: Zone(
                EntryCard("first", CardZone.Outside), EntryCard("second", CardZone.Outside, 1))), Player(1),
                effectSession: DrawEffect("old-panel")));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence old = GetField<UACombatPreparedSequence>(controller, "current");
            float deadline = Time.realtimeSinceStartup + 3f;
            while (fixture.PlayerOutside.Find("Retirement Cue Preview") == null &&
                   Time.realtimeSinceStartup < deadline) yield return null;
            Transform preview = fixture.PlayerOutside.Find("Retirement Cue Preview");
            Assert.That(preview, Is.Not.Null);
            while (!old.Cues[1].Proxies.Single().Rect.gameObject.activeSelf &&
                   Time.realtimeSinceStartup < deadline) yield return null;
            CardSnapshot moved = EntryCard("first", destination, owner: owner);
            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, hand: destination == CardZone.Hand ? Zone(moved) : null,
                    front: destination == CardZone.FrontLine ? Zone(moved) : null,
                    outside: Zone(EntryCard("second", CardZone.Outside))),
                Player(1, outside: owner == 1 ? Zone(moved) : null), effectSession: DrawEffect("latest-panel")));
            Assert.That(preview.gameObject.activeSelf, Is.False);
            Transform root = destination == CardZone.Hand ? fixture.PlayerHand :
                destination == CardZone.FrontLine ? fixture.PlayerFront : fixture.OpponentOutside;
            Assert.That(FindPresented(root, "first"), Is.SameAs(source));
            CanvasGroup group = source.GetComponent<CanvasGroup>();
            Assert.That(group.alpha, Is.EqualTo(1f), "Invalidating A's cue preview must release its old retirement mask immediately.");
            Assert.That(group.blocksRaycasts, Is.EqualTo(destination != CardZone.Outside));
            Assert.That(group.interactable, Is.EqualTo(destination != CardZone.Outside));
            Assert.That(GetField<Dictionary<CanvasGroup, UACombatPreparedSequence>>(fixture.Presenter,
                "retirementVisualOwners").ContainsKey(group), Is.False);
            Image face = source.Find("Front").GetComponent<Image>();
            Assert.That(face.enabled, Is.EqualTo(destination != CardZone.FrontLine),
                "A new Front Entry owns its face mask independently of the released retirement mask.");
            Assert.That(face.sprite, Is.Not.Null);
            Assert.That(GetField<UACombatPreparedSequence>(controller, "current"), Is.SameAs(old));
            Assert.That(old.Cues[1].Proxies.Single().Rect.gameObject.activeSelf, Is.True, "B must keep playing.");
            Assert.That(panel.IsOpen, Is.False);
            yield return FinishRetirementQueue(controller);
            Assert.That(face.enabled, Is.True);
            Assert.That(panel.Request.SessionId, Is.EqualTo("latest-panel"));
            Assert.That(panel.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator InvalidatedRetirementPreviewCannotReleaseTransferredOwnership()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView panel = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0, front: Zone(
                EntryCard("first", CardZone.FrontLine), EntryCard("second", CardZone.FrontLine, 1))), Player(1)));
            Transform source = FindPresented(fixture.PlayerFront, "first");
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0, outside: Zone(
                EntryCard("first", CardZone.Outside), EntryCard("second", CardZone.Outside, 1))), Player(1),
                effectSession: DrawEffect("latest-panel")));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence old = GetField<UACombatPreparedSequence>(controller, "current");
            float deadline = Time.realtimeSinceStartup + 3f;
            while (fixture.PlayerOutside.Find("Retirement Cue Preview") == null &&
                   Time.realtimeSinceStartup < deadline) yield return null;
            Transform preview = fixture.PlayerOutside.Find("Retirement Cue Preview");
            Assert.That(preview, Is.Not.Null);
            while (!old.Cues[1].Proxies.Single().Rect.gameObject.activeSelf &&
                   Time.realtimeSinceStartup < deadline) yield return null;
            var cue = new UACombatAnimationCue(UACombatAnimationCueType.Retirement,
                new PlayerId(0), new PlayerId(0), new[] { "instance:first" }, destinationKey: "instance:first");
            UACombatPreparedSequence latest = controller.Prepare(new[] { cue }, _ => source.gameObject);
            // Reproduce a new sequence acquiring the mask before snapshot preview validation.
            typeof(UABattlePresenter).GetMethod("HideRetirementDestinations", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(fixture.Presenter, new object[] { latest });
            fixture.Presenter.ApplySnapshot(Snapshot(3, Player(0,
                hand: Zone(EntryCard("first", CardZone.Hand)),
                outside: Zone(EntryCard("second", CardZone.Outside))), Player(1), effectSession: DrawEffect("latest-panel")));
            CanvasGroup group = source.GetComponent<CanvasGroup>();
            Assert.That(preview.gameObject.activeSelf, Is.False);
            Assert.That(group.alpha, Is.Zero, "Cleaning an old preview cannot expose a new sequence's destination.");
            Assert.That(group.blocksRaycasts, Is.False);
            Assert.That(group.interactable, Is.False);
            Assert.That(GetField<Dictionary<CanvasGroup, UACombatPreparedSequence>>(fixture.Presenter,
                "retirementVisualOwners")[group], Is.SameAs(latest));
            old.CueCompletion(old.Cues[0].Cue);
            Assert.That(group.alpha, Is.Zero);
            Assert.That(old.Cues[1].Proxies.Single().Rect.gameObject.activeSelf, Is.True);
            Assert.That(panel.IsOpen, Is.False);
            controller.CancelAll();
            yield return null;
        }

        [UnityTest]
        public IEnumerator RapidEntryThenRetirementEnablesOnlyPublicProxyBeforeDrawAndPanel()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView panel = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(EntryCard("first", CardZone.Hand)),
                    deck: new ZoneSnapshot(20, Array.Empty<CardSnapshot>())), Player(1)));
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(EntryCard("first", CardZone.FrontLine)),
                    deck: new ZoneSnapshot(20, Array.Empty<CardSnapshot>())), Player(1)));
            Image source = FindPresented(fixture.PlayerFront, "first").Find("Front").GetComponent<Image>();
            Assert.That(source.enabled, Is.False);
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence entry = GetField<UACombatPreparedSequence>(controller, "current");
            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, outside: Zone(EntryCard("first", CardZone.Outside)),
                    hand: Zone(EntryCard("drawn", CardZone.Hand)),
                    deck: new ZoneSnapshot(19, Array.Empty<CardSnapshot>())), Player(1),
                effectSession: DrawEffect("latest-panel")));
            UACombatPreparedSequence[] queued = GetField<Queue<UACombatPreparedSequence>>(controller, "queue").ToArray();
            Assert.That(queued.SelectMany(sequence => sequence.Cues).Select(item => item.Cue.Type),
                Is.EqualTo(new[] { UACombatAnimationCueType.Retirement, UACombatAnimationCueType.Draw }));
            UACombatPreparedSequence retirement = queued[0];
            UACombatVisualProxy proxy = retirement.Cues.Single().Proxies.Single();
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite publicFace = Track(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one));
            source.sprite = publicFace;
            Assert.That(source.enabled, Is.False, "Preparing retirement cannot reveal the still-running Entry source.");
            Assert.That(GetField<UACombatPreparedSequence>(controller, "current"), Is.SameAs(entry));
            Assert.That(proxy.Rect.gameObject.activeSelf, Is.False);
            float deadline = Time.realtimeSinceStartup + 3f;
            while (!proxy.Rect.gameObject.activeSelf && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(proxy.Rect.gameObject.activeSelf, Is.True);
            float began = Time.realtimeSinceStartup;
            Assert.That(proxy.Image.enabled, Is.True, "The public retirement top cannot inherit Entry's disabled face.");
            Assert.That(proxy.Image.sprite, Is.SameAs(publicFace));
            Assert.That(source.GetComponentInParent<CanvasGroup>().alpha, Is.Zero);
            Assert.That(panel.IsOpen, Is.False);
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(GetField<UACombatPreparedSequence>(controller, "current"), Is.SameAs(retirement));
            Assert.That(proxy.Image.enabled, Is.True);
            Assert.That(panel.IsOpen, Is.False);
            while (GetField<UACombatPreparedSequence>(controller, "current") == retirement &&
                   Time.realtimeSinceStartup < deadline + 2f) yield return null;
            Assert.That(Time.realtimeSinceStartup - began, Is.InRange(1.1f, 1.55f));
            Assert.That(GetField<UACombatPreparedSequence>(controller, "current"), Is.SameAs(queued[1]));
            Assert.That(panel.IsOpen, Is.False);
            yield return FinishRetirementQueue(controller);
            Assert.That(panel.Request.SessionId, Is.EqualTo("latest-panel"));
            Assert.That(panel.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator UnchangedOutsideRevisionBeforeFirstRetirementKeepsCuePreview() =>
            CheckUnchangedOutsideRevision(false, false);

        [UnityTest]
        public IEnumerator UnchangedOutsideRevisionAfterFirstRetirementKeepsCuePreview() =>
            CheckUnchangedOutsideRevision(false, true);

        [UnityTest]
        public IEnumerator UnchangedOutsideRevisionBeforeBlockResultKeepsCuePreview() =>
            CheckUnchangedOutsideRevision(true, false);

        [UnityTest]
        public IEnumerator UnchangedOutsideRevisionAfterBlockResultKeepsCuePreview() =>
            CheckUnchangedOutsideRevision(true, true);

        private IEnumerator CheckUnchangedOutsideRevision(bool block, bool afterFirst)
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView panel = BindDrawEffectView(fixture);
            int owner = block ? 1 : 0;
            Transform front = block ? fixture.OpponentFront : fixture.PlayerFront;
            Transform outside = block ? fixture.OpponentOutside : fixture.PlayerOutside;
            Text label = TextChild(outside.gameObject, "Sideline Label");
            Text count = TextChild(outside.gameObject, "Sideline Count");
            ZoneSnapshot oldFront = Zone(EntryCard("first", CardZone.FrontLine, owner: owner),
                EntryCard("second", CardZone.FrontLine, 1, owner));
            fixture.Presenter.ApplySnapshot(block ? Snapshot(1,
                Player(0, front: Zone(EntryCard("attacker", CardZone.FrontLine))),
                Player(1, front: oldFront),
                pendingAttack: new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1), "attacker", null, 1),
                attackStep: AttackStep.SelectingBlocker) : Snapshot(1, Player(0, front: oldFront), Player(1)));
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite firstFace = Track(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one));
            FindPresented(front, "first").Find("Front").GetComponent<Image>().sprite = firstFace;
            Sprite secondFace = FindPresented(front, "second").Find("Front").GetComponent<Image>().sprite;
            ZoneSnapshot sameOutside = Zone(EntryCard("first", CardZone.Outside, owner: owner),
                EntryCard("second", CardZone.Outside, 1, owner));
            PlayerSnapshot After(long revision, string session) => block ? Snapshot(revision,
                Player(0, front: Zone(EntryCard("attacker", CardZone.FrontLine))),
                Player(1, outside: sameOutside), attackStep: AttackStep.AttackEnd,
                effectSession: DrawEffect(session)) : Snapshot(revision,
                Player(0, outside: sameOutside), Player(1), effectSession: DrawEffect(session));
            fixture.Presenter.ApplySnapshot(After(2, "old-panel"));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence firstSequence = GetField<UACombatPreparedSequence>(controller, "current");
            Action<UACombatAnimationCue> completeCue = firstSequence.CueCompletion;
            bool firstCompleted = false;
            firstSequence.CueCompletion = cue => { completeCue(cue); firstCompleted = true; };
            if (!afterFirst)
                fixture.Presenter.ApplySnapshot(After(3, "latest-panel"));
            float deadline = Time.realtimeSinceStartup + 4f;
            while (!firstCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(firstCompleted, Is.True);
            Assert.That(VisibleSidelineFaces(outside), Is.EqualTo(new[] { firstFace }),
                "An unrelated revision must still allow the first completed cue to be public.");
            Transform preview = outside.Find("Retirement Cue Preview");
            Assert.That(preview, Is.Not.Null);
            if (afterFirst)
                fixture.Presenter.ApplySnapshot(After(3, "latest-panel"));
            Assert.That(outside.Find("Retirement Cue Preview"), Is.SameAs(preview),
                "Unchanged Outside membership must preserve the valid preview instance.");
            Assert.That(VisibleSidelineFaces(outside), Is.EqualTo(new[] { firstFace }));
            Assert.That(FindPresented(outside, "second").GetComponent<CanvasGroup>().alpha, Is.Zero);
            Assert.That(panel.IsOpen, Is.False);
            Assert.That(preview.GetSiblingIndex(), Is.Zero);
            Assert.That(label.transform.GetSiblingIndex(), Is.GreaterThan(preview.GetSiblingIndex()));
            Assert.That(count.transform.GetSiblingIndex(), Is.GreaterThan(preview.GetSiblingIndex()));
            yield return FinishRetirementQueue(controller);
            Assert.That(VisibleSidelineFaces(outside), Is.EqualTo(new[] { secondFace }));
            Assert.That(panel.Request.SessionId, Is.EqualTo("latest-panel"));
            Assert.That(panel.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RetirementCuePreviewIsBelowSidelineLabelAndCount()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            Text label = TextChild(fixture.PlayerOutside.gameObject, "Sideline Label");
            Text count = TextChild(fixture.PlayerOutside.gameObject, "Sideline Count");
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0, front: Zone(
                EntryCard("first", CardZone.FrontLine), EntryCard("second", CardZone.FrontLine, 1))), Player(1)));
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0, outside: Zone(
                EntryCard("first", CardZone.Outside), EntryCard("second", CardZone.Outside, 1))), Player(1)));
            yield return new WaitForSecondsRealtime(1.3f);
            Transform preview = fixture.PlayerOutside.Find("Retirement Cue Preview");
            Assert.That(preview, Is.Not.Null);
            Assert.That(preview.GetSiblingIndex(), Is.Zero, "The card image must render below the zone captions.");
            Assert.That(label.transform.GetSiblingIndex(), Is.GreaterThan(preview.GetSiblingIndex()));
            Assert.That(count.transform.GetSiblingIndex(), Is.GreaterThan(preview.GetSiblingIndex()));
            yield return FinishRetirementQueue(fixture.Presenter.GetComponent<UACombatAnimationController>());
        }

        [UnityTest]
        public IEnumerator OlderRetirementCueCannotReplaceLaterCompletedPreview()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView panel = BindDrawEffectView(fixture);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0, front: Zone(
                EntryCard("first", CardZone.FrontLine), EntryCard("second", CardZone.FrontLine, 1),
                EntryCard("third", CardZone.FrontLine, 2))), Player(1)));
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite firstFace = Track(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one));
            FindPresented(fixture.PlayerFront, "first").Find("Front").GetComponent<Image>().sprite = firstFace;
            Sprite secondFace = FindPresented(fixture.PlayerFront, "second").Find("Front").GetComponent<Image>().sprite;
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0, outside: Zone(
                EntryCard("first", CardZone.Outside), EntryCard("second", CardZone.Outside, 1),
                EntryCard("third", CardZone.Outside, 2))), Player(1), effectSession: DrawEffect("latest")));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence sequence = GetField<UACombatPreparedSequence>(controller, "current");
            Action<UACombatAnimationCue> completeCue = sequence.CueCompletion;
            int completed = 0;
            sequence.CueCompletion = cue => { completeCue(cue); completed++; };
            float deadline = Time.realtimeSinceStartup + 3f;
            while (completed < 2 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(completed, Is.EqualTo(2));
            Assert.That(VisibleSidelineFaces(fixture.PlayerOutside), Is.EqualTo(new[] { secondFace }));
            completeCue(sequence.Cues.First().Cue);
            Assert.That(VisibleSidelineFaces(fixture.PlayerOutside), Is.EqualTo(new[] { secondFace }),
                "Replaying an earlier cue callback cannot roll the public preview back.");
            Assert.That(panel.IsOpen, Is.False);
            yield return FinishRetirementQueue(controller);
            Assert.That(panel.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RetirementFreezesLocalEnergySlotsUntilSequenceEnds() =>
            CheckRetirementBoardSlots(CardZone.EnergyLine, 0);

        [UnityTest]
        public IEnumerator RetirementFreezesOpponentFrontSlotsUntilSequenceEnds() =>
            CheckRetirementBoardSlots(CardZone.FrontLine, 1);

        [UnityTest]
        public IEnumerator RetirementFreezesOpponentEnergySlotsUntilSequenceEnds() =>
            CheckRetirementBoardSlots(CardZone.EnergyLine, 1);

        private IEnumerator CheckRetirementBoardSlots(CardZone zone, int owner)
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            Transform root = zone == CardZone.FrontLine
                ? owner == 0 ? fixture.PlayerFront : fixture.OpponentFront
                : owner == 0 ? fixture.PlayerEnergy : fixture.OpponentEnergy;
            for (int slot = 0; slot < 4; slot++)
                root.GetChild(slot).localPosition = new Vector3(slot * 150f, 80f);
            PlayerStateSnapshot Before(int seat) => Player(seat,
                front: zone == CardZone.FrontLine && owner == seat ? Zone(
                    EntryCard("retiring", zone, 1, seat), EntryCard("other", zone, 0, seat), EntryCard("two", zone, 2, seat),
                    EntryCard("three", zone, 3, seat)) : null,
                energy: zone == CardZone.EnergyLine && owner == seat ? Zone(
                    EntryCard("retiring", zone, 1, seat), EntryCard("other", zone, 0, seat), EntryCard("two", zone, 2, seat),
                    EntryCard("three", zone, 3, seat)) : null);
            PlayerStateSnapshot After(int seat) => Player(seat,
                front: zone == CardZone.FrontLine && owner == seat ? Zone(
                    EntryCard("two", zone, 1, seat), EntryCard("three", zone, 2, seat)) : null,
                energy: zone == CardZone.EnergyLine && owner == seat ? Zone(
                    EntryCard("two", zone, 1, seat), EntryCard("three", zone, 2, seat)) : null,
                outside: owner == seat ? Zone(EntryCard("other", CardZone.Outside, owner: seat),
                    EntryCard("retiring", CardZone.Outside, 1, seat)) : null);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Before(0), Before(1)));
            Vector3 oldPosition = FindPresented(root, "retiring").position;
            fixture.Presenter.ApplySnapshot(Snapshot(2, After(0), After(1)));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.True);
            UACombatVisualProxy proxy = GetField<UACombatPreparedSequence>(controller, "current")
                .Cues.Last().Proxies.Single();
            Assert.That(Vector3.Distance(proxy.Rect.position, oldPosition), Is.LessThan(0.01f),
                "Retirement must capture the old board geometry before reconciliation.");
            Assert.That(FindPresented(root, "two").parent, Is.SameAs(root.GetChild(2)));
            Assert.That(FindPresented(root, "three").parent, Is.SameAs(root.GetChild(3)));
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.That(FindPresented(root, "two").parent, Is.SameAs(root.GetChild(2)));
            yield return FinishEntryQueue(controller);
            Assert.That(FindPresented(root, "two").parent, Is.SameAs(root.GetChild(1)));
            Assert.That(FindPresented(root, "three").parent, Is.SameAs(root.GetChild(2)));
        }

        [UnityTest]
        public IEnumerator RaidRetirementKeepsBodyProxyAndHidesOutsideTop()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            CardSnapshot raid = Card("raid", "DEF/raid", null, 0, CardZone.FrontLine, 0,
                raid: new[] { Layer("body", "DEF/body", null, 0) }, printedBP: 4000);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0, front: Zone(raid)), Player(1)));
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0, outside: Zone(
                EntryCard("body", CardZone.Outside), EntryCard("raid", CardZone.Outside, 1))), Player(1)));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.True);
            UACombatPreparedSequence sequence = GetField<UACombatPreparedSequence>(controller, "current");
            Assert.That(sequence.Cues.Count, Is.EqualTo(1));
            Assert.That(sequence.Cues.Single().Proxies.Single().Rect.Find("Retirement Stack/RaidLayers/body"), Is.Not.Null);
            CanvasGroup top = FindPresented(fixture.PlayerOutside, "raid").GetComponent<CanvasGroup>();
            Assert.That(top.alpha, Is.Zero);
            yield return FinishEntryQueue(controller);
            Assert.That(top.alpha, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator OpponentRaidRetirementWaitsForNonTopBodyArt()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            CardSnapshot raid = Card("raid", "DEF/raid", null, 1,
                CardZone.FrontLine, 0,
                raid: new[] { Layer("body", "DEF/body", null, 1) },
                printedBP: 4000);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0), Player(1, front: Zone(raid))));
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite topSprite = Track(Sprite.Create(texture,
                new Rect(0, 0, 2, 2), Vector2.one));
            Sprite bodySprite = Track(Sprite.Create(texture,
                new Rect(0, 0, 2, 2), Vector2.zero));
            FindPresented(fixture.OpponentFront, "raid").Find("Front")
                .GetComponent<Image>().sprite = topSprite;
            GameObject body = FindPresented(fixture.OpponentFront, "body").gameObject;
            Image face = body.transform.Find("Front").GetComponent<Image>();
            CardArtBinder binder = face.gameObject.AddComponent<CardArtBinder>();
            var loader = new DeferredArtLoader();
            SetField(binder, "provider", new CardSpriteProvider(
                loader));
            binder.Bind(face, "retirement-body-art");

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0), Player(1, outside: Zone(
                    EntryCard("body", CardZone.Outside, owner: 1),
                    EntryCard("raid", CardZone.Outside, 1, 1)))));

            Assert.That(binder.IsLoading, Is.True);
            Assert.That(body.activeInHierarchy, Is.True,
                "A pending Raid Body binder must remain active with its hidden source root.");
            Assert.That(FindPresented(fixture.OpponentOutside, "raid")
                .GetComponent<CanvasGroup>().alpha, Is.Zero);
            UACombatAnimationController controller = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            UACombatVisualProxy proxy = GetField<UACombatPreparedSequence>(
                controller, "current").Cues.Single().Proxies.Single();
            Vector2 start = proxy.Rect.anchoredPosition;
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(proxy.Rect.anchoredPosition, Is.EqualTo(start));
            Assert.That(proxy.Rect.gameObject.activeSelf, Is.False);
            loader.Succeed("retirement-body-art", bodySprite);
            for (int frame = 0; frame < 30 &&
                 !proxy.Rect.gameObject.activeSelf; frame++)
                yield return null;
            Assert.That(proxy.Rect.gameObject.activeSelf, Is.True);
            Assert.That(proxy.Rect.Find("Retirement Stack/RaidLayers/body/Front")
                .GetComponent<Image>().sprite, Is.SameAs(bodySprite));
            Assert.That(proxy.Rect.Find("Retirement Stack/Front")
                .GetComponent<Image>().sprite, Is.SameAs(topSprite));
            yield return FinishEntryQueue(controller);
            Assert.That(body.activeSelf, Is.False,
                "The retained Body must leave the preview after its cue.");
        }

        [UnityTest]
        public IEnumerator BlockDefeatPrecedesEntryDrawWithoutDuplicateRetirement()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView panel = BindDrawEffectView(fixture);
            var attack = new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1), "attacker", null, 1);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(EntryCard("attacker", CardZone.FrontLine)),
                    hand: Zone(EntryCard("entering", CardZone.Hand)),
                    deck: new ZoneSnapshot(20, Array.Empty<CardSnapshot>())),
                Player(1, front: Zone(EntryCard("blocker", CardZone.FrontLine, owner: 1))),
                pendingAttack: attack, attackStep: AttackStep.SelectingBlocker));
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(EntryCard("attacker", CardZone.FrontLine),
                        EntryCard("entering", CardZone.FrontLine, 1)),
                    hand: Zone(EntryCard("drawn", CardZone.Hand)),
                    deck: new ZoneSnapshot(19, Array.Empty<CardSnapshot>())),
                Player(1, outside: Zone(EntryCard("blocker", CardZone.Outside, owner: 1))),
                effectSession: DrawEffect("latest"), attackStep: AttackStep.AttackEnd));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            Assert.That(GetField<UACombatPreparedSequence>(controller, "current").Cues
                .Select(item => item.Cue.Type), Is.EqualTo(new[] { UACombatAnimationCueType.Block }));
            Assert.That(GetField<Queue<UACombatPreparedSequence>>(controller, "queue")
                .Single().Cues.Select(item => item.Cue.Type), Is.EqualTo(new[]
                { UACombatAnimationCueType.Entry, UACombatAnimationCueType.Draw }));
            CanvasGroup outside = FindPresented(fixture.OpponentOutside, "blocker").GetComponent<CanvasGroup>();
            Assert.That(outside.alpha, Is.Zero);
            Assert.That(panel.IsOpen, Is.False);
            yield return FinishRetirementQueue(controller);
            Assert.That(outside.alpha, Is.EqualTo(1f));
            Assert.That(panel.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator OpponentRaidBlockWaitsForTopAndBodyArtOnlyAtResult()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            fixture.PlayerFront.GetChild(0).localPosition = new Vector3(-120f, -60f);
            fixture.OpponentFront.GetChild(0).localPosition = new Vector3(120f, 60f);
            var attack = new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1), "attacker", null, 1);
            CardSnapshot raid = Card("raid", "DEF/raid", null, 1, CardZone.FrontLine, 0,
                raid: new[] { Layer("body", "DEF/body", null, 1) }, printedBP: 4000);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(EntryCard("attacker", CardZone.FrontLine))),
                Player(1, front: Zone(raid)), pendingAttack: attack, attackStep: AttackStep.SelectingBlocker));
            Image top = FindPresented(fixture.OpponentFront, "raid").Find("Front").GetComponent<Image>();
            Image body = FindPresented(fixture.OpponentFront, "body").Find("Front").GetComponent<Image>();
            var loader = new DeferredArtLoader();
            var provider = new CardSpriteProvider(loader);
            foreach (Image image in new[] { top, body })
            {
                CardArtBinder binder = image.gameObject.AddComponent<CardArtBinder>();
                SetField(binder, "provider", provider);
                binder.Bind(image, image == top ? "block-top" : "block-body");
            }
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite topFace = Track(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one));
            Sprite bodyFace = Track(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero));
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0,
                front: Zone(EntryCard("attacker", CardZone.FrontLine))), Player(1, outside: Zone(
                EntryCard("body", CardZone.Outside, owner: 1), EntryCard("raid", CardZone.Outside, 1, 1))),
                attackStep: AttackStep.AttackEnd));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence sequence = GetField<UACombatPreparedSequence>(controller, "current");
            Assert.That(sequence.Cues.Select(item => item.Cue.Type), Is.EqualTo(new[] { UACombatAnimationCueType.Block }));
            Assert.That(GetField<Queue<UACombatPreparedSequence>>(controller, "queue"), Is.Empty);
            UACombatVisualProxy loser = sequence.Cues.Single().Proxies.Last();
            Vector2 sourcePosition = loser.Rect.anchoredPosition;
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(Vector2.Distance(loser.Rect.anchoredPosition, sourcePosition), Is.GreaterThan(1f),
                "Art loading must not delay charge or intercept.");
            yield return new WaitForSecondsRealtime(0.9f);
            Assert.That(loser.Group.alpha, Is.EqualTo(1f), "The result must wait for the public top and Body.");
            Vector2 impactPosition = loser.Rect.anchoredPosition;
            loader.Succeed("block-top", topFace);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(loser.Rect.anchoredPosition, Is.EqualTo(impactPosition), "A ready top must still wait for Body.");
            Assert.That(body.GetComponent<CardArtBinder>().IsLoading, Is.True);
            Assert.That(body.gameObject.activeInHierarchy, Is.True);
            loader.Succeed("block-body", bodyFace);
            for (int frame = 0; frame < 30 && body.GetComponent<CardArtBinder>().IsLoading; frame++) yield return null;
            yield return null;
            Assert.That(loser.Image.sprite, Is.SameAs(topFace));
            Assert.That(loser.Rect.Find("Retirement Stack/RaidLayers/body/Front").GetComponent<Image>().sprite,
                Is.SameAs(bodyFace));
            yield return FinishRetirementQueue(controller);
            Assert.That(body.transform.parent.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator CompletedRetirementSidelineFaceClickOpensZoneViewer() => CheckRetirementSidelineClick(false);

        [UnityTest]
        public IEnumerator CancelledRetirementSidelineFaceClickOpensZoneViewer() => CheckRetirementSidelineClick(true);

        private IEnumerator CheckRetirementSidelineClick(bool cancel)
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            GameObject canvas = fixture.Presenter.transform.parent.gameObject;
            canvas.AddComponent<GraphicRaycaster>();
            Component modal = CreateDefinitionViewer(canvas.transform);
            modal.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(modal, null);
            Component panel = CreateZonePanel("Player", modal, out Button graveyard, out Button removed);
            panel.transform.SetParent(canvas.transform, false);
            removed.gameObject.SetActive(false);
            fixture.PlayerOutside = graveyard.transform;
            SetField(fixture.Presenter, "playerOutside", fixture.PlayerOutside);
            ((RectTransform)graveyard.transform).sizeDelta = new Vector2(120f, 170f);
            SetField(fixture.Presenter, "localZonePanel", (IUAAuthoritativeZonePanelView)panel);
            ApplyRetirementBefore(fixture);
            fixture.Presenter.ApplySnapshot(RetirementAfter(2, null));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            if (cancel) controller.CancelAll();
            else yield return FinishEntryQueue(controller);
            yield return null;
            CanvasGroup preview = FindPresented(fixture.PlayerOutside, "retiring").GetComponent<CanvasGroup>();
            Assert.That(preview.blocksRaycasts, Is.False);
            Assert.That(preview.interactable, Is.False);
            EventSystem eventSystem = Track(new GameObject("Retirement Click Events", typeof(EventSystem))).GetComponent<EventSystem>();
            Canvas.ForceUpdateCanvases();
            var pointer = new PointerEventData(eventSystem)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, graveyard.transform.position),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            canvas.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            Assert.That(handler, Is.SameAs(graveyard.gameObject), "The region button must receive a click on the preview face.");
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.pointerClickHandler);
            Assert.That(modal.GetType().GetProperty("CurrentViewerKey").GetValue(modal), Is.EqualTo("Player:graveyard"));
            Assert.That(ViewerDefinitionIds(modal), Is.EqualTo(new[] { "DEF/retiring" }));
        }

        [UnityTest]
        public IEnumerator BlockThenRetirementKeepsCompletedSidelinePreviewUntilNextCue()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView panel = BindDrawEffectView(fixture);
            var attack = new PendingAttackSnapshot(new PlayerId(0), new PlayerId(1), "attacker", null, 1);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(EntryCard("attacker", CardZone.FrontLine))),
                Player(1, front: Zone(EntryCard("first", CardZone.FrontLine, owner: 1),
                    EntryCard("second", CardZone.FrontLine, 1, 1))),
                pendingAttack: attack, attackStep: AttackStep.SelectingBlocker));
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite firstFace = Track(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one));
            FindPresented(fixture.OpponentFront, "first").Find("Front").GetComponent<Image>().sprite = firstFace;
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(EntryCard("attacker", CardZone.FrontLine))),
                Player(1, outside: Zone(EntryCard("first", CardZone.Outside, owner: 1),
                    EntryCard("second", CardZone.Outside, 1, 1))),
                attackStep: AttackStep.AttackEnd, effectSession: DrawEffect("latest")));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence block = GetField<UACombatPreparedSequence>(controller, "current");
            Assert.That(block.Cues.Single().Cue.Type, Is.EqualTo(UACombatAnimationCueType.Block));
            Assert.That(GetField<Queue<UACombatPreparedSequence>>(controller, "queue").Single()
                .Cues.Single().Cue.Type, Is.EqualTo(UACombatAnimationCueType.Retirement));
            float deadline = Time.realtimeSinceStartup + 4f;
            while (GetField<UACombatPreparedSequence>(controller, "current") == block &&
                Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(VisibleSidelineFaces(fixture.OpponentOutside), Is.EqualTo(new[] { firstFace }));
            Assert.That(panel.IsOpen, Is.False);
            Assert.That(FindPresented(fixture.OpponentOutside, "second").GetComponent<CanvasGroup>().alpha, Is.Zero);
            yield return FinishRetirementQueue(controller);
            Assert.That(VisibleSidelineFaces(fixture.OpponentOutside), Is.EqualTo(new[] {
                FindPresented(fixture.OpponentOutside, "second").Find("Front").GetComponent<Image>().sprite }));
            Assert.That(panel.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RetirementMissingSourceStillDefersPanelForFullDuration()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView panel = BindDrawEffectView(fixture);
            ApplyRetirementBefore(fixture);
            GameObject source = GetField<Dictionary<string, GameObject>>(fixture.Presenter, "visuals")["instance:retiring"];
            UnityEngine.Object.DestroyImmediate(source);
            fixture.Presenter.ApplySnapshot(RetirementAfter(2, "latest"));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.True);
            Assert.That(GetField<UACombatPreparedSequence>(controller, "current").Cues.Single().Proxies, Is.Empty);
            yield return new WaitForSecondsRealtime(0.9f);
            Assert.That(panel.IsOpen, Is.False);
            yield return FinishEntryQueue(controller);
            Assert.That(panel.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MultipleOpponentRetirementsKeepLoadingNonTopSourceAlive()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1, front: Zone(
                EntryCard("cold", CardZone.FrontLine, owner: 1),
                EntryCard("top", CardZone.FrontLine, 1, 1)))));
            GameObject source = FindPresented(fixture.OpponentFront, "cold").gameObject;
            Image face = source.transform.Find("Front").GetComponent<Image>();
            var loader = new DeferredArtLoader();
            CardArtBinder binder = face.gameObject.AddComponent<CardArtBinder>();
            SetField(binder, "provider", new CardSpriteProvider(loader));
            binder.Bind(face, "retirement-cold-art");
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite loaded = Track(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero));
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1, outside: Zone(
                EntryCard("cold", CardZone.Outside, owner: 1),
                EntryCard("top", CardZone.Outside, 1, 1)))));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.True);
            UACombatVisualProxy proxy = GetField<UACombatPreparedSequence>(controller, "current")
                .Cues.First().Proxies.Single();
            Assert.That(proxy.SourceImage, Is.SameAs(face));
            Assert.That(source.activeInHierarchy, Is.True, "Reconciliation must retain the pending art source.");
            Assert.That(binder.IsLoading, Is.True);
            Assert.That(source.GetComponent<CanvasGroup>().alpha, Is.Zero);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(proxy.Rect.gameObject.activeSelf, Is.False);
            loader.Succeed("retirement-cold-art", loaded);
            for (int frame = 0; frame < 30 && !proxy.Rect.gameObject.activeSelf; frame++)
                yield return null;
            Assert.That(proxy.Image.sprite, Is.SameAs(loaded));
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.That(source.GetComponent<CanvasGroup>().alpha, Is.Zero,
                "A completed non-top source must stay hidden while its public preview owns the art.");
            Assert.That(loader.ReleaseCount, Is.Zero, "The cue preview must retain its public Sprite lease.");
            yield return FinishEntryQueue(controller);
            Assert.That(source.activeSelf, Is.False);
            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public void InitialSameRevisionAndRecoverySnapshotsDoNotReplayRetirement()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            fixture.Presenter.ApplySnapshot(RetirementAfter(1, null));
            fixture.Presenter.ApplySnapshot(RetirementAfter(1, null));
            fixture.Presenter.ApplyRecoverySnapshot(RetirementAfter(2, null));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.False);
            ApplyRetirementBefore(fixture, 3);
            fixture.Presenter.BeginRecovery();
            fixture.Presenter.ApplyRecoverySnapshot(RetirementAfter(4, null));
            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(controller.LiveProxyCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator OldRetirementCallbacksCannotRevealNewOwner() => CheckRetirementOwnership(false);

        [UnityTest]
        public IEnumerator RetirementCompletionWithoutCueCallbackReleasesOwnedVisual() => CheckRetirementOwnership(true);

        private IEnumerator CheckRetirementOwnership(bool skipLatestCue)
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView panel = BindDrawEffectView(fixture);
            ApplyRetirementBefore(fixture);
            fixture.Presenter.ApplySnapshot(RetirementAfter(2, "stale"));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.True);
            UACombatPreparedSequence old = GetField<UACombatPreparedSequence>(controller, "current");
            Action oldCompletion = old.Completion;
            Action oldCancellation = old.Cancellation;
            Action<UACombatAnimationCue> oldCue = old.CueCompletion;
            CanvasGroup group = FindPresented(fixture.PlayerOutside, "retiring").GetComponent<CanvasGroup>();
            ApplyRetirementBefore(fixture, 3);
            fixture.Presenter.ApplySnapshot(RetirementAfter(4, "latest"));
            UACombatPreparedSequence latest = GetField<Queue<UACombatPreparedSequence>>(controller, "queue").Last();
            CanvasGroup clone = latest.Cues.Single().Proxies.Single().Rect
                .Find("Retirement Stack").GetComponent<CanvasGroup>();
            Assert.That(clone.alpha, Is.EqualTo(1f),
                "A new retirement proxy must not inherit the old owner's hidden alpha.");
            if (skipLatestCue)
                latest.CueCompletion = null;
            oldCue(old.Cues.Single().Cue);
            oldCompletion();
            oldCancellation();
            Assert.That(group.alpha, Is.Zero);
            Assert.That(GetField<UACombatPreparedSequence>(fixture.Presenter, "deferredRetirementSequence"), Is.SameAs(latest));
            Assert.That(panel.IsOpen, Is.False);
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.That(group.alpha, Is.Zero);
            yield return FinishEntryQueue(controller);
            Assert.That(group.alpha, Is.EqualTo(1f));
            Assert.That(panel.Request.SessionId, Is.EqualTo("latest"));
            Assert.That(panel.OpenCount, Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator CancelAllRestoresRetirement() => CheckRetirementLifecycle("cancel");
        [UnityTest] public IEnumerator PresenterDisableRestoresRetirement() => CheckRetirementLifecycle("disable");
        [UnityTest] public IEnumerator ControllerDisableRestoresRetirement() => CheckRetirementLifecycle("controller-disable");
        [UnityTest] public IEnumerator BeginRecoveryRestoresRetirement() => CheckRetirementLifecycle("recovery");
        [UnityTest] public IEnumerator RecoverySnapshotRestoresRetirement() => CheckRetirementLifecycle("recovery-snapshot");
        [UnityTest] public IEnumerator NewMatchRestoresRetirementBeforeDestroyingVisuals() => CheckRetirementLifecycle("match");
        [UnityTest] public IEnumerator DestroyRestoresRetirement() => CheckRetirementLifecycle("destroy");

        private IEnumerator CheckRetirementLifecycle(string action)
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            RecordingEffectCardView panel = BindDrawEffectView(fixture);
            ApplyRetirementBefore(fixture);
            fixture.Presenter.ApplySnapshot(RetirementAfter(2, "stale"));
            UACombatAnimationController controller = fixture.Presenter.GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.True);
            UACombatPreparedSequence sequence = GetField<UACombatPreparedSequence>(controller, "current");
            Action complete = sequence.Completion;
            Action cancel = sequence.Cancellation;
            CanvasGroup group = FindPresented(fixture.PlayerOutside, "retiring").GetComponent<CanvasGroup>();
            Assert.That(group.alpha, Is.Zero);
            fixture.Presenter.ApplySnapshot(RetirementAfter(3, "latest"));
            bool restoredBeforeDestroy = false;
            if (action == "match")
            {
                sequence.Cancellation = () =>
                {
                    cancel();
                    Assert.That(group.alpha, Is.EqualTo(1f));
                    Assert.That(group.blocksRaycasts, Is.False);
                    Assert.That(group.interactable, Is.False);
                    restoredBeforeDestroy = true;
                };
                fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1), matchId: "new-retirement-match"));
            }
            else if (action == "cancel") controller.CancelAll();
            else if (action == "disable") fixture.Presenter.enabled = false;
            else if (action == "controller-disable") controller.enabled = false;
            else if (action == "recovery") fixture.Presenter.BeginRecovery();
            else if (action == "recovery-snapshot") fixture.Presenter.ApplyRecoverySnapshot(RetirementAfter(3, "latest"));
            else UnityEngine.Object.Destroy(fixture.Presenter);
            if (action == "destroy") yield return null;
            if (action == "match") Assert.That(restoredBeforeDestroy, Is.True);
            else
            {
                Assert.That(group.alpha, Is.EqualTo(1f));
                Assert.That(group.blocksRaycasts, Is.False);
                Assert.That(group.interactable, Is.False);
            }
            Assert.That(GetField<UACombatPreparedSequence>(fixture.Presenter, "deferredRetirementSequence"), Is.Null);
            Assert.That(GetField<Dictionary<CanvasGroup, UACombatPreparedSequence>>(fixture.Presenter, "retirementVisualOwners"), Is.Empty);
            complete();
            cancel();
            if (action == "disable" || action == "recovery" || action == "match" || action == "destroy")
                Assert.That(panel.OpenCount, Is.Zero);
            yield return null;
            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(controller.LiveProxyCount, Is.Zero);
            if (action == "disable") fixture.Presenter.enabled = true;
            if (action == "recovery") fixture.Presenter.ApplyRecoverySnapshot(RetirementAfter(3, "latest"));
            if (action == "match" || action == "destroy") Assert.That(panel.OpenCount, Is.Zero);
            else
            {
                Assert.That(panel.Request.SessionId, Is.EqualTo("latest"));
                Assert.That(panel.OpenCount, Is.EqualTo(1));
            }
        }

        private static IEnumerator FinishRetirementQueue(UACombatAnimationController controller)
        {
            float deadline = Time.realtimeSinceStartup + 7f;
            while (controller.IsPlaying && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(controller.IsPlaying, Is.False, "Retirement queue exceeded the 7 second deadline.");
            Assert.That(controller.LiveProxyCount, Is.Zero);
        }

        [Test]
        public void ReturnEventsCacheExactRevisionAndMergeOwnersWithoutIdentityData()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            string localPayload = UAReturnToDeckEventCodec.Encode(new[]
            {
                new UAReturnToDeckEventItem(0,
                    UAReturnToDeckSourceKind.FrontLine, 0,
                    UAReturnToDeckDestination.Top, 0)
            });
            string remotePayload = UAReturnToDeckEventCodec.Encode(new[]
            {
                new UAReturnToDeckEventItem(1,
                    UAReturnToDeckSourceKind.Hand, 0,
                    UAReturnToDeckDestination.Bottom, 0)
            });

            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(7, 1, MatchEventType.CardsReturnedToDeck,
                    localPayload),
                new MatchEvent(7, 2, MatchEventType.CardsReturnedToDeck,
                    remotePayload)
            });

            var cached = GetField<IDictionary>(fixture.Presenter,
                "returnToDeckEvents");
            Assert.That(cached.Keys, Is.EqualTo(new[] { 7L }));
            object batch = cached[7L];
            PropertyInfo revision = batch.GetType().GetProperty(
                "EventRevision", BindingFlags.Instance |
                BindingFlags.Public | BindingFlags.NonPublic);
            PropertyInfo items = batch.GetType().GetProperty(
                "Items", BindingFlags.Instance |
                BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(revision, Is.Not.Null,
                "The cached value must retain the authoritative event revision.");
            Assert.That(revision.GetValue(batch), Is.EqualTo(7L));
            Assert.That(items, Is.Not.Null);
            var decoded = ((IEnumerable)items.GetValue(batch))
                .Cast<UAReturnToDeckEventItem>().ToArray();
            Assert.That(decoded.Select(item => item.OwnerSeat),
                Is.EqualTo(new[] { 0, 1 }));
            Assert.That(string.Join("|", decoded),
                Does.Not.Contain("instance").And.Not.Contain("DEF/")
                    .And.Not.Contain("candidate"));
        }

        [Test]
        public void MalformedReturnEventWarnsAndDoesNotEnterCache()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            LogAssert.Expect(LogType.Warning,
                "[UABattlePresenter] Ignored malformed " +
                "CardsReturnedToDeck event payload.");

            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(3, 0,
                    MatchEventType.CardsReturnedToDeck,
                    "owner=0;items=Hand:secret:Top:0")
            });

            Assert.That(GetField<IDictionary>(fixture.Presenter,
                "returnToDeckEvents"), Is.Empty);
        }

        [Test]
        public void ReturnBatchRevisionMismatchCannotStartAnimation()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, deck: new ZoneSnapshot(20,
                        Array.Empty<CardSnapshot>()),
                    front: Zone(EntryCard("returning",
                        CardZone.FrontLine))), Player(1)));
            Type batchType = typeof(UABattlePresenter).Assembly.GetType(
                "UAReturnToDeckEventBatch");
            Assert.That(batchType, Is.Not.Null,
                "The event cache must use an explicit revision-bearing batch.");
            var hints = new[]
            {
                new UAReturnToDeckEventItem(0,
                    UAReturnToDeckSourceKind.FrontLine, 0,
                    UAReturnToDeckDestination.Top, 0)
            };
            object mismatched = Activator.CreateInstance(batchType,
                BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.NonPublic, null,
                new object[] { 99L, hints }, null);
            IDictionary cache = GetField<IDictionary>(fixture.Presenter,
                "returnToDeckEvents");
            cache[2L] = mismatched;

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, deck: new ZoneSnapshot(21,
                    Array.Empty<CardSnapshot>())), Player(1)));

            Assert.That(GetField<UACombatPreparedSequence>(
                fixture.Presenter, "deferredReturnToDeckSequence"), Is.Null);
            Assert.That(fixture.Presenter.GetComponent<
                UACombatAnimationController>().IsPlaying, Is.False);
        }

        [UnityTest]
        public IEnumerator ReturnAnimationFreezesSourceDeckCountPanelAndInput()
        {
            var setup = CreateReturnPresenterFixture();
            var zonePanel = new RecordingZonePanel();
            SetField(setup.Fixture.Presenter, "localZonePanel", zonePanel);
            CardSnapshot returning = EntryCard("returning",
                CardZone.FrontLine, 0);
            CardSnapshot untouched = EntryCard("untouched",
                CardZone.FrontLine, 1);
            setup.Fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, deck: new ZoneSnapshot(20,
                        Array.Empty<CardSnapshot>()),
                    front: Zone(returning, untouched)), Player(1)));
            Transform untouchedVisual = FindPresented(
                setup.Fixture.PlayerFront, "untouched");
            Transform untouchedParent = untouchedVisual.parent;
            Vector3 untouchedPosition = untouchedVisual.localPosition;
            setup.Fixture.Presenter.ApplyEvents(new[]
            {
                ReturnEvent(2, 0, UAReturnToDeckSourceKind.FrontLine, 0,
                    UAReturnToDeckDestination.Top)
            });

            setup.Fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, deck: new ZoneSnapshot(21,
                        Array.Empty<CardSnapshot>()),
                    front: Zone(untouched)), Player(1),
                effectSession: DrawEffect("after-return")));

            UACombatAnimationController controller = setup.Fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            CanvasGroup retained = FindPresented(setup.Fixture.PlayerFront,
                "returning").GetComponent<CanvasGroup>();
            CanvasGroup deck = FindPresented(setup.Fixture.PlayerDeck,
                "deck-back:0").GetComponent<CanvasGroup>();
            Assert.That(controller.IsPlaying, Is.True);
            Assert.That(retained.gameObject.activeSelf, Is.True);
            Assert.That(retained.alpha, Is.Zero);
            Assert.That(deck.alpha, Is.Zero,
                "The final deck display must remain hidden behind its animation proxy.");
            Assert.That(untouchedVisual.parent, Is.SameAs(untouchedParent));
            Assert.That(untouchedVisual.localPosition,
                Is.EqualTo(untouchedPosition));
            Assert.That(zonePanel.Last.DeckCount, Is.EqualTo(20),
                "The authoritative deck count must not publish before the return finishes.");
            Assert.That(setup.View.IsOpen, Is.False);
            Assert.That(setup.Adapter.InputEnabled, Is.False);

            yield return FinishEntryQueue(controller);

            Assert.That(retained.gameObject.activeSelf, Is.False);
            Assert.That(deck.alpha, Is.EqualTo(1f));
            Assert.That(zonePanel.Last.DeckCount, Is.EqualTo(21));
            Assert.That(setup.View.IsOpen, Is.True);
            Assert.That(setup.View.Request.SessionId,
                Is.EqualTo("after-return"));
            Assert.That(setup.Adapter.InputEnabled, Is.True);
        }

        [UnityTest]
        public IEnumerator BindingDoesNotReopenInteractionDuringReturnAnimation()
        {
            var setup = CreateReturnPresenterFixture();
            var transport = new RejectionBindingTransport();
            using var coordinator = new UANetworkCoordinator(transport, null);
            Assert.That(coordinator.StartClient("127.0.0.1", 7777), Is.True);
            using var binding = new UANetworkBattleBinding(coordinator,
                new PlayerId(0), setup.Fixture.Presenter, setup.Adapter,
                setup.Fixture.Presenter.GetComponent<
                    UAEffectSessionPresenter>(), null, _ => { });
            transport.ReceiveSnapshot(Snapshot(1,
                Player(0, deck: new ZoneSnapshot(20,
                        Array.Empty<CardSnapshot>()),
                    front: Zone(EntryCard("returning",
                        CardZone.FrontLine))), Player(1)));

            transport.ReceiveSnapshot(Snapshot(2,
                    Player(0, deck: new ZoneSnapshot(21,
                        Array.Empty<CardSnapshot>())), Player(1),
                    effectSession: DrawEffect("after-return")),
                new[]
                {
                    ReturnEvent(2, 0,
                        UAReturnToDeckSourceKind.FrontLine, 0,
                        UAReturnToDeckDestination.Top)
                });

            UACombatAnimationController controller = setup.Fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            UAEffectSessionPresenter effect = setup.Fixture.Presenter
                .GetComponent<UAEffectSessionPresenter>();
            Assert.That(controller.IsPlaying, Is.True);
            Assert.That(setup.Adapter.InputEnabled, Is.False,
                "The binding must honor the presenter's animation lock immediately.");
            Assert.That(effect.InteractionEnabled, Is.False);

            yield return FinishEntryQueue(controller);

            Assert.That(setup.Adapter.InputEnabled, Is.True);
            Assert.That(effect.InteractionEnabled, Is.True);
            Assert.That(setup.View.Request.SessionId,
                Is.EqualTo("after-return"));
        }

        [UnityTest]
        public IEnumerator BindingSnapshotWhilePresenterDisabledSkipsReturnAndRestoresOnEnable()
        {
            var setup = CreateReturnPresenterFixture();
            var transport = new RejectionBindingTransport();
            using var coordinator = new UANetworkCoordinator(transport, null);
            Assert.That(coordinator.StartClient("127.0.0.1", 7777), Is.True);
            UAEffectSessionPresenter effect = setup.Fixture.Presenter
                .GetComponent<UAEffectSessionPresenter>();
            using var binding = new UANetworkBattleBinding(coordinator,
                new PlayerId(0), setup.Fixture.Presenter, setup.Adapter,
                effect, null, _ => { });
            transport.ReceiveSnapshot(Snapshot(1,
                Player(0, deck: new ZoneSnapshot(20,
                        Array.Empty<CardSnapshot>()),
                    front: Zone(EntryCard("returning",
                        CardZone.FrontLine))), Player(1)));
            setup.Fixture.Presenter.enabled = false;

            transport.ReceiveSnapshot(Snapshot(2,
                    Player(0, deck: new ZoneSnapshot(21,
                        Array.Empty<CardSnapshot>())), Player(1),
                    effectSession: DrawEffect("while-disabled")),
                new[]
                {
                    ReturnEvent(2, 0,
                        UAReturnToDeckSourceKind.FrontLine, 0,
                        UAReturnToDeckDestination.Top)
                });

            UACombatAnimationController controller = setup.Fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(controller.LiveProxyCount, Is.Zero);
            Assert.That(setup.Adapter.InputEnabled, Is.False);
            Assert.That(effect.InteractionEnabled, Is.False);
            Assert.That(setup.View.IsOpen, Is.False);

            setup.Fixture.Presenter.enabled = true;
            yield return null;

            Assert.That(setup.View.IsOpen, Is.True);
            Assert.That(setup.View.Request.SessionId,
                Is.EqualTo("while-disabled"));
            Assert.That(setup.Adapter.InputEnabled, Is.True);
            Assert.That(effect.InteractionEnabled, Is.True);
        }

        [UnityTest]
        public IEnumerator ReturnAnimationCapturesConfirmedSelectionBeforePanelCloses()
        {
            var setup = CreateReturnPresenterFixture(selectionAnimation: true);
            EffectSessionSnapshot order = new EffectSessionSnapshot(
                "return-order", "return-rule", null, new PlayerId(0), 0,
                "top", EffectChoiceKind.OrderCards, 1, 1, false, null,
                new[]
                {
                    new EffectSessionCandidateSnapshot("candidate-0",
                        "DEF/ORDERED", "Ordered card")
                });
            setup.Fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, deck: new ZoneSnapshot(20,
                    Array.Empty<CardSnapshot>())), Player(1),
                effectSession: order));
            setup.AnimationView.Confirm(new[] { "candidate-0" });
            GameObject selectionVisual = setup.AnimationView.Visuals[
                "candidate-0"];
            setup.Fixture.Presenter.ApplyEvents(new[]
            {
                ReturnEvent(2, 0,
                    UAReturnToDeckSourceKind.EffectSelection, 0,
                    UAReturnToDeckDestination.Top)
            });

            setup.Fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, deck: new ZoneSnapshot(21,
                    Array.Empty<CardSnapshot>())), Player(1),
                effectSession: DrawEffect("next-panel")));

            UACombatAnimationController controller = setup.Fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence sequence = GetField<
                UACombatPreparedSequence>(setup.Fixture.Presenter,
                "deferredReturnToDeckSequence");
            UACombatVisualProxy proxy = sequence.Cues.Single().Proxies.Single(
                item => item.Key ==
                    "return-selection:return-order:0");
            Assert.That(controller.IsPlaying, Is.True);
            Assert.That(proxy.SourceRect,
                Is.SameAs(selectionVisual.transform as RectTransform));
            Assert.That(setup.AnimationView.Confirm, Is.Null,
                "The old selection panel may close only after its visual was cloned.");
            Assert.That(setup.AnimationView.IsOpen, Is.False);

            yield return FinishEntryQueue(controller);

            Assert.That(setup.AnimationView.Request.SessionId,
                Is.EqualTo("next-panel"));
        }

        [UnityTest]
        public IEnumerator RecoveryCancelsReturnWithoutReplayingOrOpeningStalePanel()
        {
            var setup = CreateReturnPresenterFixture();
            setup.Fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, deck: new ZoneSnapshot(20,
                        Array.Empty<CardSnapshot>()),
                    front: Zone(EntryCard("returning",
                        CardZone.FrontLine))), Player(1)));
            setup.Fixture.Presenter.ApplyEvents(new[]
            {
                ReturnEvent(2, 0, UAReturnToDeckSourceKind.FrontLine, 0,
                    UAReturnToDeckDestination.Top)
            });
            setup.Fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, deck: new ZoneSnapshot(21,
                    Array.Empty<CardSnapshot>())), Player(1),
                effectSession: DrawEffect("stale")));
            Assert.That(setup.Fixture.Presenter.GetComponent<
                UACombatAnimationController>().IsPlaying, Is.True);

            setup.Fixture.Presenter.BeginRecovery();
            setup.Fixture.Presenter.ApplyRecoverySnapshot(Snapshot(3,
                Player(0, deck: new ZoneSnapshot(21,
                    Array.Empty<CardSnapshot>())), Player(1),
                effectSession: DrawEffect("recovered")));

            UACombatAnimationController controller = setup.Fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(controller.LiveProxyCount, Is.Zero);
            Assert.That(GetField<IDictionary>(
                setup.Fixture.Presenter, "returnToDeckEvents"), Is.Empty);
            Assert.That(setup.View.OpenCount, Is.EqualTo(1));
            Assert.That(setup.View.Request.SessionId,
                Is.EqualTo("recovered"));
            Assert.That(setup.Adapter.InputEnabled, Is.True);
            yield return new WaitForSecondsRealtime(2f);
            Assert.That(setup.View.OpenCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator StaleReturnCallbackCannotReleaseNewSequenceSource()
        {
            var setup = CreateReturnPresenterFixture();
            setup.Fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, deck: new ZoneSnapshot(20,
                        Array.Empty<CardSnapshot>()),
                    front: Zone(
                        EntryCard("first", CardZone.FrontLine),
                        EntryCard("second", CardZone.FrontLine, 1))),
                Player(1)));
            setup.Fixture.Presenter.ApplyEvents(new[]
            {
                ReturnEvent(2, 0, UAReturnToDeckSourceKind.FrontLine, 0,
                    UAReturnToDeckDestination.Top)
            });
            setup.Fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, deck: new ZoneSnapshot(21,
                        Array.Empty<CardSnapshot>()),
                    front: Zone(EntryCard("second",
                        CardZone.FrontLine, 1))), Player(1),
                effectSession: DrawEffect("stale")));
            UACombatAnimationController controller = setup.Fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            UACombatPreparedSequence oldSequence = GetField<
                UACombatPreparedSequence>(controller, "current");
            Action oldComplete = oldSequence.Completion;
            Action oldCancel = oldSequence.Cancellation;
            setup.Fixture.Presenter.ApplyEvents(new[]
            {
                ReturnEvent(3, 0, UAReturnToDeckSourceKind.FrontLine, 1,
                    UAReturnToDeckDestination.Bottom)
            });
            setup.Fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, deck: new ZoneSnapshot(22,
                    Array.Empty<CardSnapshot>())), Player(1),
                effectSession: DrawEffect("latest")));
            UACombatPreparedSequence latest = GetField<
                UACombatPreparedSequence>(setup.Fixture.Presenter,
                "deferredReturnToDeckSequence");
            CanvasGroup second = FindPresented(setup.Fixture.PlayerFront,
                "second").GetComponent<CanvasGroup>();

            oldComplete();
            oldCancel();
            oldCancel();

            Assert.That(second.alpha, Is.Zero);
            Assert.That(second.gameObject.activeSelf, Is.True);
            Assert.That(GetField<UACombatPreparedSequence>(
                setup.Fixture.Presenter, "deferredReturnToDeckSequence"),
                Is.SameAs(latest));
            Assert.That(setup.View.IsOpen, Is.False);
            controller.CancelAll();
            yield return null;
            Assert.That(second.gameObject.activeSelf, Is.False);
            Assert.That(setup.View.Request.SessionId, Is.EqualTo("latest"));
        }

        [UnityTest]
        public IEnumerator DisabledReturnPresenterRestoresLatestPanelOnEnable()
        {
            var setup = CreateReturnPresenterFixture();
            setup.Fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, deck: new ZoneSnapshot(20,
                        Array.Empty<CardSnapshot>()),
                    front: Zone(EntryCard("returning",
                        CardZone.FrontLine))), Player(1)));
            setup.Fixture.Presenter.ApplyEvents(new[]
            {
                ReturnEvent(2, 0, UAReturnToDeckSourceKind.FrontLine, 0,
                    UAReturnToDeckDestination.Top)
            });
            setup.Fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, deck: new ZoneSnapshot(21,
                    Array.Empty<CardSnapshot>())), Player(1),
                effectSession: DrawEffect("latest")));

            setup.Fixture.Presenter.enabled = false;

            UACombatAnimationController controller = setup.Fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            Assert.That(controller.IsPlaying, Is.False);
            Assert.That(controller.LiveProxyCount, Is.Zero);
            Assert.That(setup.View.IsOpen, Is.False);
            setup.Fixture.Presenter.enabled = true;
            yield return null;
            Assert.That(setup.View.Request.SessionId, Is.EqualTo("latest"));
            Assert.That(setup.Adapter.InputEnabled, Is.True);
        }

        private static MatchEvent ReturnEvent(long revision, int owner,
            UAReturnToDeckSourceKind source, int sourceIndex,
            UAReturnToDeckDestination destination, int finalOrder = 0) =>
            new MatchEvent(revision, 0,
                MatchEventType.CardsReturnedToDeck,
                UAReturnToDeckEventCodec.Encode(new[]
                {
                    new UAReturnToDeckEventItem(owner, source, sourceIndex,
                        destination, finalOrder)
                }));

        private (PresenterFixture Fixture, UAInputCommandAdapter Adapter,
            RecordingEffectCardView View,
            RecordingEffectCardAnimationView AnimationView)
            CreateReturnPresenterFixture(bool selectionAnimation = false)
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            GameObject canvas = Track(new GameObject("Return Presenter Canvas",
                typeof(RectTransform), typeof(Canvas)));
            fixture.Presenter.transform.SetParent(canvas.transform, false);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            adapter.Configure(_ => { }, 0);
            var view = new RecordingEffectCardView();
            UAEffectSessionPresenter effect = fixture.Presenter.gameObject
                .AddComponent<UAEffectSessionPresenter>();
            SetField(effect, "inputAdapter", adapter);
            RecordingEffectCardAnimationView animationView = null;
            if (selectionAnimation)
            {
                Transform selectionRoot = RectChild(canvas,
                    "Return Selection Root");
                animationView = new RecordingEffectCardAnimationView(
                    selectionRoot, token =>
                    {
                        GameObject visual = Track(new GameObject(
                            "selection-" + token, typeof(RectTransform),
                            typeof(CanvasRenderer), typeof(Image)));
                        visual.transform.SetParent(selectionRoot, false);
                        return visual;
                    });
                SetField(effect, "cardSelectionView", animationView);
            }
            else
            {
                SetField(effect, "cardSelectionView", view);
            }
            SetField(fixture.Presenter, "inputAdapter", adapter);
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            return (fixture, adapter, view, animationView);
        }

        private static void ApplyRetirementBefore(PresenterFixture fixture, long revision = 1) =>
            fixture.Presenter.ApplySnapshot(Snapshot(revision,
                Player(0, front: Zone(EntryCard("retiring", CardZone.FrontLine))), Player(1)));

        private static PlayerSnapshot RetirementAfter(long revision, string session) =>
            Snapshot(revision, Player(0, outside: Zone(EntryCard("retiring", CardZone.Outside))), Player(1),
                effectSession: session == null ? null : DrawEffect(session));

        private PresenterFixture CreateEntryPresenterFixture()
        {
            PresenterFixture fixture = CreateDrawPresenterFixture();
            GameObject canvas = Track(new GameObject("Entry Canvas",
                typeof(RectTransform), typeof(Canvas)));
            fixture.Presenter.transform.SetParent(canvas.transform, false);
            fixture.PlayerHand.localPosition = new Vector3(-200f, -180f);
            fixture.OpponentHand.localPosition = new Vector3(200f, 180f);
            ((RectTransform)fixture.PlayerOutside).anchoredPosition = new Vector2(-300f, 20f);
            ((RectTransform)fixture.PlayerRemoved).anchoredPosition = new Vector2(300f, 20f);
            Texture2D texture = Track(new Texture2D(2, 2));
            Sprite face = Track(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero));
            GetField<GameObject>(fixture.Presenter, "cardPrefab")
                .transform.Find("Front").GetComponent<Image>().sprite = face;
            return fixture;
        }

        private static CardSnapshot EntryCard(string id, CardZone zone,
            int slot = 0, int owner = 0) => Card(id, "DEF/" + id, null, owner,
                zone, slot, printedBP: 4000, currentBP: 4000);

        private static Image EntryFace(PresenterFixture fixture) =>
            FindPresented(fixture.PlayerFront, "entry").Find("Front").GetComponent<Image>();

        private static void ApplyEntryBefore(PresenterFixture fixture, bool draw = false) =>
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(EntryCard("entry", CardZone.Hand)),
                    deck: new ZoneSnapshot(draw ? 20 : 0, Array.Empty<CardSnapshot>())),
                Player(1)));

        private static PlayerSnapshot EntryAfter(long revision, string session, bool draw = false) =>
            Snapshot(revision, Player(0, front: Zone(EntryCard("entry", CardZone.FrontLine)),
                hand: draw ? Zone(Card("drawn", "DEF/drawn", null, 0, CardZone.Hand, 0)) : null,
                deck: new ZoneSnapshot(draw ? 19 : 0, Array.Empty<CardSnapshot>())),
                Player(1), effectSession: session == null ? null : DrawEffect(session));

        private static IEnumerator FinishEntryQueue(UACombatAnimationController controller)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (controller.IsPlaying && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(controller.IsPlaying, Is.False, "Entry queue exceeded the 5 second deadline.");
            Assert.That(controller.LiveProxyCount, Is.Zero);
        }

        private PresenterFixture CreateDrawPresenterFixture()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseActionMenuCardPrefab(fixture.Presenter);
            GetField<GameObject>(fixture.Presenter, "cardPrefab")
                .AddComponent<CanvasGroup>();
            return fixture;
        }

        private RecordingEffectCardView BindDrawEffectView(PresenterFixture fixture)
        {
            UAEffectSessionPresenter effect = fixture.Presenter.gameObject
                .AddComponent<UAEffectSessionPresenter>();
            var view = new RecordingEffectCardView();
            SetField(effect, "cardSelectionView", view);
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            return view;
        }

        private static PlayerStateSnapshot DrawPlayer(int deck, params string[] hand) =>
            Player(0, deck: new ZoneSnapshot(deck, Array.Empty<CardSnapshot>()),
                hand: Zone(hand.Select((id, slot) => Card(id, "DEF/" + id, null,
                    0, CardZone.Hand, slot)).ToArray()));

        private static PlayerSnapshot DrawSnapshot(long revision, int deck,
            params string[] hand) => Snapshot(revision, DrawPlayer(deck, hand),
                Player(1), UAPhase.Draw, decision: revision == 1 ? null :
                    new PendingDecisionSnapshot(DecisionKind.ExtraDraw, new PlayerId(0)));

        private static EffectSessionSnapshot DrawEffect(string id) =>
            CreateCardSession(id, EffectSessionKind.Generic,
                new EffectSessionCandidateSnapshot("candidate", "DEF/A", "A"));

        private static PlayerSnapshot DrawEffectSnapshot(long revision, string session) =>
            Snapshot(revision, DrawPlayer(19, "old", "drawn"), Player(1),
                effectSession: DrawEffect(session));

        [Test]
        public void LocalExtraDrawShowsPromptAndYesEmitsDrawCommand()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            GameObject buttonObject = Track(new GameObject("AP Draw Button",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(Button)));
            Button legacyButton = buttonObject.GetComponent<Button>();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            SetField(fixture.Presenter, "apDrawCardButton", legacyButton);

            var extraDraw = new PendingDecisionSnapshot(
                DecisionKind.ExtraDraw, new PlayerId(0));
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, 3, 2, new ZoneSnapshot(20,
                    Array.Empty<CardSnapshot>())), Player(1), UAPhase.Draw,
                decision: extraDraw));

            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    "extraDrawDialog");
            Assert.That(legacyButton.gameObject.activeSelf, Is.False);
            Assert.That(dialog.gameObject.activeSelf, Is.True);
            Assert.That(GetField<TMP_Text>(dialog, "titleText").text,
                Is.EqualTo("AP draw"));
            Assert.That(GetField<TMP_Text>(dialog, "descriptionText").text,
                Is.EqualTo("Pay 1 AP to draw 1 extra card?"));
            Assert.That(GetField<TMP_Text>(dialog, "yesButtonText").text,
                Is.EqualTo("Yes"));
            Assert.That(GetField<TMP_Text>(dialog, "noButtonText").text,
                Is.EqualTo("No"));
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<DecideExtraDrawCommand>());
            Assert.That(((DecideExtraDrawCommand)commands[0]).Draw, Is.True);
        }

        [Test]
        public void LocalExtraDrawPromptNoEmitsSkipCommand()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);

            var extraDraw = new PendingDecisionSnapshot(
                DecisionKind.ExtraDraw, new PlayerId(0));
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, 3, 2, new ZoneSnapshot(20,
                    Array.Empty<CardSnapshot>())), Player(1), UAPhase.Draw,
                decision: extraDraw));

            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    "extraDrawDialog");
            GetField<Button>(dialog, "noButton").onClick.Invoke();

            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<DecideExtraDrawCommand>());
            Assert.That(((DecideExtraDrawCommand)commands[0]).Draw, Is.False);
        }

        [Test]
        public void OpponentExtraDrawDoesNotShowActionablePrompt()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var localDecision = new PendingDecisionSnapshot(
                DecisionKind.ExtraDraw, new PlayerId(0));
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, 3, 2, new ZoneSnapshot(20,
                    Array.Empty<CardSnapshot>())), Player(1), UAPhase.Draw,
                decision: localDecision));
            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    "extraDrawDialog");

            var opponentDecision = new PendingDecisionSnapshot(
                DecisionKind.ExtraDraw, new PlayerId(1));
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0),
                Player(1), UAPhase.Draw, decision: opponentDecision));

            Assert.That(dialog.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void RecoverySnapshotRestoresLocalExtraDrawPrompt()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Move));
            fixture.Presenter.BeginRecovery();
            var extraDraw = new PendingDecisionSnapshot(
                DecisionKind.ExtraDraw, new PlayerId(0));

            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(2,
                Player(0, 3, 2, new ZoneSnapshot(20,
                    Array.Empty<CardSnapshot>())), Player(1), UAPhase.Draw,
                decision: extraDraw));

            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    "extraDrawDialog");
            Assert.That(dialog.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void BeginRecoveryHidesExtraDrawPromptUntilRecoverySnapshot()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            var extraDraw = new PendingDecisionSnapshot(
                DecisionKind.ExtraDraw, new PlayerId(0));
            PlayerSnapshot snapshot = Snapshot(1,
                Player(0, 3, 2, new ZoneSnapshot(20,
                    Array.Empty<CardSnapshot>())), Player(1), UAPhase.Draw,
                decision: extraDraw);
            fixture.Presenter.ApplySnapshot(snapshot);
            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    "extraDrawDialog");
            Assert.That(dialog.gameObject.activeSelf, Is.True);

            fixture.Presenter.BeginRecovery();

            Assert.That(dialog.gameObject.activeSelf, Is.False);
            GetField<Button>(dialog, "noButton").onClick.Invoke();
            Assert.That(commands, Is.Empty);
            Assert.That(dialog.gameObject.activeSelf, Is.False);

            fixture.Presenter.ApplyRecoverySnapshot(snapshot);

            Assert.That(dialog.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void RecoveryKeepsPromptHiddenUntilAcceptedRecoverySnapshot()
        {
            GameObject canvasObject = Track(new GameObject(
                "recovery-presenter-canvas", typeof(RectTransform),
                typeof(Canvas)));
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.transform.SetParent(canvasObject.transform, false);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            var extraDraw = new PendingDecisionSnapshot(
                DecisionKind.ExtraDraw, new PlayerId(0));
            PlayerSnapshot initial = Snapshot(1,
                Player(0, 3, 2, new ZoneSnapshot(20,
                    Array.Empty<CardSnapshot>())), Player(1), UAPhase.Draw,
                decision: extraDraw);
            PlayerSnapshot latest = Snapshot(3,
                Player(0, 3, 2, new ZoneSnapshot(19,
                    Array.Empty<CardSnapshot>())), Player(1), UAPhase.Draw,
                decision: extraDraw);
            PlayerSnapshot older = Snapshot(2,
                Player(0), Player(1), UAPhase.Move);

            fixture.Presenter.ApplySnapshot(initial);
            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    "extraDrawDialog");
            Assert.That(dialog.gameObject.activeSelf, Is.True);

            fixture.Presenter.BeginRecovery();
            Assert.That(dialog.gameObject.activeSelf, Is.False);
            Assert.That(adapter.InputEnabled, Is.False);

            fixture.Presenter.enabled = false;
            fixture.Presenter.enabled = true;

            Assert.That(dialog.gameObject.activeSelf, Is.False,
                "Re-enabling the presenter must not end recovery.");
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Is.Empty);

            fixture.Presenter.ApplySnapshot(latest);
            Assert.That(dialog.gameObject.activeSelf, Is.False,
                "Ordinary snapshots may be retained but cannot end recovery.");
            Assert.That(adapter.InputEnabled, Is.False);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Is.Empty);

            fixture.Presenter.ApplySnapshot(older);
            fixture.Presenter.ApplyRecoverySnapshot(older);
            Assert.That(dialog.gameObject.activeSelf, Is.False,
                "A rejected recovery snapshot must not end recovery.");
            Assert.That(adapter.InputEnabled, Is.False);

            fixture.Presenter.ApplyRecoverySnapshot(latest);

            Assert.That(dialog.gameObject.activeSelf, Is.True);
            Assert.That(adapter.InputEnabled, Is.True);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<DecideExtraDrawCommand>());
            Assert.That(((DecideExtraDrawCommand)commands[0]).Draw, Is.True);
        }

        [UnityTest]
        public IEnumerator PersistentCanvasExtraDrawDialogFollowsPresenterLifecycle()
        {
            GameObject canvasObject = Track(new GameObject("persistent-canvas",
                typeof(RectTransform), typeof(Canvas)));
            GameObject unrelated = new GameObject("unrelated-canvas-ui");
            unrelated.transform.SetParent(canvasObject.transform, false);
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.transform.SetParent(canvasObject.transform, false);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            var extraDraw = new PendingDecisionSnapshot(
                DecisionKind.ExtraDraw, new PlayerId(0));

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, 3, 2, new ZoneSnapshot(20,
                    Array.Empty<CardSnapshot>())), Player(1), UAPhase.Draw,
                decision: extraDraw));
            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    "extraDrawDialog");
            Assert.That(dialog.transform.parent,
                Is.SameAs(canvasObject.transform));
            Assert.That(dialog.gameObject.activeSelf, Is.True);

            fixture.Presenter.gameObject.SetActive(false);

            Assert.That(dialog.gameObject.activeSelf, Is.False);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Is.Empty,
                "Disabling the owner must clear the detached dialog callback.");

            fixture.Presenter.gameObject.SetActive(true);
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, 3, 2, new ZoneSnapshot(20,
                    Array.Empty<CardSnapshot>())), Player(1), UAPhase.Draw,
                decision: extraDraw));
            Assert.That(dialog.gameObject.activeSelf, Is.True,
                "A later authoritative snapshot must restore the prompt.");
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Has.Count.EqualTo(1));

            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, 3, 2, new ZoneSnapshot(20,
                    Array.Empty<CardSnapshot>())), Player(1), UAPhase.Draw,
                decision: extraDraw));
            Assert.That(dialog.gameObject.activeSelf, Is.True);
            UnityEngine.Object.Destroy(fixture.Presenter.gameObject);
            yield return null;

            Assert.That(dialog == null, Is.True,
                "Destroying the owner must destroy its detached dialog only.");
            Assert.That(unrelated, Is.Not.Null);
            Assert.That(unrelated.activeSelf, Is.True);
            Assert.That(commands, Has.Count.EqualTo(1));
        }

        [Test]
        public void DisabledPresenterRetainsLatestExtraDrawUntilReenabled()
        {
            GameObject canvasObject = Track(new GameObject(
                "disabled-presenter-canvas", typeof(RectTransform),
                typeof(Canvas)));
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.transform.SetParent(canvasObject.transform, false);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            var extraDraw = new PendingDecisionSnapshot(
                DecisionKind.ExtraDraw, new PlayerId(0));

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, 3, 2, new ZoneSnapshot(20,
                    Array.Empty<CardSnapshot>())), Player(1), UAPhase.Draw,
                decision: extraDraw));
            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    "extraDrawDialog");
            Assert.That(dialog.gameObject.activeSelf, Is.True);

            fixture.Presenter.enabled = false;
            Assert.That(dialog.gameObject.activeSelf, Is.False);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Is.Empty);

            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, 3, 2, new ZoneSnapshot(19,
                    Array.Empty<CardSnapshot>())), Player(1), UAPhase.Draw,
                decision: extraDraw));
            Assert.That(dialog.gameObject.activeSelf, Is.False,
                "A disabled component must not show its detached dialog.");
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Is.Empty,
                "A disabled update must not restore a stale callback.");

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0), Player(1), UAPhase.Move));
            fixture.Presenter.enabled = true;

            Assert.That(dialog.gameObject.activeSelf, Is.True,
                "OnEnable must restore the latest accepted pending decision.");
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<DecideExtraDrawCommand>());
            Assert.That(((DecideExtraDrawCommand)commands[0]).Draw, Is.True);
        }

        [UnityTest]
        public IEnumerator NewMatchResetsSnapshotEventAndVisualCursors()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.ApplySnapshot(Snapshot(5,
                Player(0, hand: Zone(Card("old", "DEF/OLD", null, 0,
                    CardZone.Hand, 0))), Player(1), matchId: "match-a"));
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(5, 0, MatchEventType.CardPlayed, "old-event")
            });
            Transform oldVisual = FindPresented(fixture.PlayerHand, "old");

            fixture.Presenter.ApplySnapshot(Snapshot(0,
                Player(0, hand: Zone(Card("new", "DEF/NEW", null, 0,
                    CardZone.Hand, 0))), Player(1), matchId: "match-b"));
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(0, 0, MatchEventType.CommandApplied, "new-event")
            });
            yield return null;

            Assert.That(FindPresented(fixture.PlayerHand, "new"), Is.Not.Null);
            Assert.That(oldVisual == null, Is.True,
                "Cross-match visual keys must be released, not retained.");
            Assert.That(GetDictionaryCount(fixture.Presenter, "visuals"),
                Is.EqualTo(1));
            Assert.That(fixture.EventLog.text, Is.Empty);
            Assert.That(fixture.EventLog.gameObject.activeSelf, Is.False);
            Assert.That(GetField<List<string>>(fixture.Presenter,
                "acceptedEventLines"), Has.Count.EqualTo(1));
        }

        [Test]
        public void SnapshotDrivesEveryZoneOrientationRaidAttachmentsAndStatus()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            CardSnapshot front = Card("front", "DEF/FRONT", null, 0,
                CardZone.FrontLine, 0, CardOrientation.Rested,
                new[] { Layer("raid-layer", "DEF/RAID", null, 0) },
                new[] { Layer(null, null, "attachment-back", 0) });
            PlayerSnapshot snapshot = Snapshot(4,
                Player(0, 5, 2,
                    hand: Zone(Card("hand", "DEF/HAND", null, 0,
                        CardZone.Hand, 0)),
                    life: Zone(Card(null, null, "life-back", 0,
                        CardZone.Life, 0)),
                    revealed: Zone(Card("revealed", "DEF/REVEALED", null, 0,
                        CardZone.RevealedLife, 0)),
                    front: Zone(front),
                    energy: Zone(Card("energy", "DEF/ENERGY", null, 0,
                        CardZone.EnergyLine, 0)),
                    outside: Zone(Card("outside", "DEF/OUTSIDE", null, 0,
                        CardZone.Outside, 0)),
                    removed: Zone(Card("removed", "DEF/REMOVED", null, 0,
                        CardZone.Removed, 0)), generatedEnergyTotal: 5),
                Player(1, 4, 1,
                    hand: Zone(Card(null, null, "enemy-hand", 1,
                        CardZone.Hand, 0)),
                    life: Zone(Card(null, null, "enemy-life", 1,
                        CardZone.Life, 0)),
                    front: Zone(Card("enemy-front", "DEF/ENEMY", null, 1,
                        CardZone.FrontLine, 0))),
                UAPhase.Attack, new PlayerId(1), MatchOutcome.PlayerOneWon,
                new PlayerId(1),
                new PendingDecisionSnapshot(DecisionKind.ExtraDraw,
                    new PlayerId(1)));

            fixture.Presenter.ApplySnapshot(snapshot);

            AssertZoneHas(fixture.PlayerHand, "hand");
            AssertZoneHas(fixture.PlayerLife, "life-back");
            AssertZoneHas(fixture.PlayerRevealed, "revealed");
            AssertZoneHas(fixture.PlayerFront, "front");
            AssertZoneHas(fixture.PlayerEnergy, "energy");
            AssertZoneHas(fixture.PlayerOutside, "outside");
            AssertZoneHas(fixture.PlayerRemoved, "removed");
            AssertZoneHas(fixture.OpponentHand, "enemy-hand");
            AssertZoneHas(fixture.OpponentLife, "enemy-life");
            AssertZoneHas(fixture.OpponentFront, "enemy-front");
            Transform frontVisual = FindPresented(fixture.PlayerFront, "front");
            Assert.That(frontVisual.Find("RaidLayers/raid-layer"), Is.Not.Null);
            Assert.That(frontVisual.Find("Attachments/attachment-back"),
                Is.Not.Null);
            Assert.That(fixture.LocalAp.text, Is.EqualTo("AP 2/5"));
            Assert.That(fixture.LocalEnergy.text, Is.EqualTo("Energy: 5"));
            Assert.That(fixture.OpponentAp.text,
                Is.EqualTo("Opponent AP 1/4"));
            Assert.That(fixture.Status.text, Does.Contain("Attack"));
            Assert.That(fixture.Status.text, Does.Contain("Player 1"));
            Assert.That(fixture.Status.text, Does.Contain("Extra draw"));
            Assert.That(fixture.Status.text, Does.Contain("won"));
        }

        [Test]
        public void OpponentHiddenCardsUseOnlyBackTokenWithoutCatalogLookup()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var resolver = new RecordingArtResolver();
            SetField(fixture.Presenter, "definitionArtResolver", resolver);

            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0),
                Player(1,
                    hand: Zone(Card(null, null, "opaque-hand", 1,
                        CardZone.Hand, 0)),
                    life: Zone(Card(null, null, "opaque-life", 1,
                        CardZone.Life, 0)))));

            Assert.That(resolver.Requests, Is.Empty);
            Assert.That(FindPresented(fixture.OpponentHand, "opaque-hand")
                .Find("Back").gameObject.activeSelf, Is.True);
            Assert.That(FindPresented(fixture.OpponentLife, "opaque-life")
                .Find("Back").gameObject.activeSelf, Is.True);
        }

        [Test]
        public void UnchangedVisibleIdentityDoesNotRestartCardArtBinding()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var resolver = new RecordingArtResolver { Address = "-" };
            SetField(fixture.Presenter, "definitionArtResolver", resolver);
            GameObject prefab = Track(new GameObject("ArtCardPrefab"));
            new GameObject("Front", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image)).transform
                .SetParent(prefab.transform);
            new GameObject("Back").transform.SetParent(prefab.transform);
            SetField(fixture.Presenter, "cardPrefab", prefab);
            CardSnapshot card = Card("visible", "DEF/VISIBLE", null, 0,
                CardZone.Hand, 0);

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(card)), Player(1)));
            Transform visual = FindPresented(fixture.PlayerHand, "visible");
            Type binderType = Type.GetType(
                "FYP.CardContent.CardArtBinder, FYP.CardContent.Runtime");
            Assert.That(binderType, Is.Not.Null);
            Component binder = visual.Find("Front").GetComponent(binderType);
            Assert.That(binder, Is.Not.Null);
            int firstVersion = GetField<int>(binder, "requestVersion");

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, hand: Zone(card)), Player(1)));

            Assert.That(GetField<int>(binder, "requestVersion"),
                Is.EqualTo(firstVersion));
        }

        [UnityTest]
        public IEnumerator CachedPresenterAddressDoesNotBlockBinderReenableRecovery()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var resolver = new RecordingArtResolver { Address = "-" };
            SetField(fixture.Presenter, "definitionArtResolver", resolver);
            GameObject prefab = Track(new GameObject("ArtLifecyclePrefab"));
            new GameObject("Front", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image)).transform
                .SetParent(prefab.transform);
            new GameObject("Back").transform.SetParent(prefab.transform);
            SetField(fixture.Presenter, "cardPrefab", prefab);
            CardSnapshot card = Card("visible", "DEF/VISIBLE", null, 0,
                CardZone.Hand, 0);

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(card)), Player(1)));
            Transform visual = FindPresented(fixture.PlayerHand, "visible");
            Image image = visual.Find("Front").GetComponent<Image>();
            CardArtBinder binder = image.GetComponent<CardArtBinder>();
            var loader = new DeferredArtLoader();
            SetField(binder, "provider", new CardSpriteProvider(loader));
            const string address = "cards/presenter";
            GetField<Dictionary<string, string>>(fixture.Presenter, "artCache")
                ["DEF/VISIBLE"] = address;
            GetField<Dictionary<Image, string>>(fixture.Presenter,
                "boundArtAddresses")[image] = address;
            Texture2D firstTexture = Track(new Texture2D(1, 1));
            Texture2D secondTexture = Track(new Texture2D(1, 1));
            Sprite firstSprite = Track(Sprite.Create(firstTexture,
                new Rect(0, 0, 1, 1), Vector2.zero));
            Sprite secondSprite = Track(Sprite.Create(secondTexture,
                new Rect(0, 0, 1, 1), Vector2.zero));

            binder.Bind(image, address);
            loader.Succeed(address, firstSprite);
            yield return WaitUntil(() => image.sprite == firstSprite);

            visual.gameObject.SetActive(false);
            Assert.That(loader.ReleaseCount, Is.EqualTo(1));
            visual.gameObject.SetActive(true);
            Assert.That(loader.LoadCount(address), Is.EqualTo(2));
            int reenableVersion = GetField<int>(binder, "requestVersion");

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, hand: Zone(card)), Player(1)));

            Assert.That(loader.LoadCount(address), Is.EqualTo(2));
            Assert.That(GetField<int>(binder, "requestVersion"),
                Is.EqualTo(reenableVersion));
            loader.Succeed(address, secondSprite, requestIndex: 1);
            yield return WaitUntil(() => image.sprite == secondSprite);
        }

        [Test]
        public void VisiblePresentedCardHoverShowsDetailAndLocalHandLifts()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var details = new RecordingDetailPresenter();
            SetField(fixture.Presenter, "cardDetailPresenter", details);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(Card("visible-hand", "DEF/VISIBLE", null,
                    0, CardZone.Hand, 0))), Player(1)));

            Transform card = FindPresented(fixture.PlayerHand, "visible-hand");
            Vector3 originalPosition = card.localPosition;
            Vector3 originalScale = card.localScale;
            ExecuteEvents.Execute(card.gameObject, new PointerEventData(null),
                ExecuteEvents.pointerEnterHandler);

            Assert.That(details.Requests, Is.EqualTo(new[] { "DEF/VISIBLE" }));
            Assert.That(card.localPosition.y, Is.GreaterThan(originalPosition.y));
            Assert.That(card.localScale.x, Is.GreaterThan(originalScale.x));

            ExecuteEvents.Execute(card.gameObject, new PointerEventData(null),
                ExecuteEvents.pointerExitHandler);
            Assert.That(card.localPosition, Is.EqualTo(originalPosition));
            Assert.That(card.localScale, Is.EqualTo(originalScale));
        }

        [Test]
        public void HiddenOpponentCardHoverNeverShowsDetail()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var details = new RecordingDetailPresenter();
            SetField(fixture.Presenter, "cardDetailPresenter", details);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0),
                Player(1, hand: Zone(Card(null, null, "hidden-token", 1,
                    CardZone.Hand, 0)))));

            Transform card = FindPresented(fixture.OpponentHand, "hidden-token");
            ExecuteEvents.Execute(card.gameObject, new PointerEventData(null),
                ExecuteEvents.pointerEnterHandler);

            Assert.That(details.Requests, Is.Empty);
            Assert.That(card.localScale, Is.EqualTo(Vector3.one));
        }

        [Test]
        public void HoveredHandCardMovedBySnapshotUsesNewZoneOrigin()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var details = new RecordingDetailPresenter();
            SetField(fixture.Presenter, "cardDetailPresenter", details);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(Card("moving-hover", "DEF/MOVE", null,
                    0, CardZone.Hand, 0))), Player(1)));

            Transform card = FindPresented(fixture.PlayerHand, "moving-hover");
            card.localPosition = new Vector3(45f, 10f, 0f);
            ExecuteEvents.Execute(card.gameObject, new PointerEventData(null),
                ExecuteEvents.pointerEnterHandler);
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(Card("moving-hover", "DEF/MOVE", null,
                    0, CardZone.FrontLine, 0))), Player(1)));

            Transform moved = FindPresented(fixture.PlayerFront,
                "moving-hover");
            Assert.That(moved, Is.SameAs(card));
            Assert.That(moved.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(moved.localScale, Is.EqualTo(Vector3.one));
        }

        [Test]
        public void EventsRemainDeduplicatedWhileVisibleLogStaysHidden()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1)));
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(2, 1, MatchEventType.CardPlayed, "second"),
                new MatchEvent(1, 0, MatchEventType.PhaseAdvanced, "old"),
                new MatchEvent(2, 0, MatchEventType.CommandApplied, "first"),
                new MatchEvent(2, 1, MatchEventType.CardPlayed, "duplicate")
            });

            Assert.That(fixture.EventLog.text, Is.Empty);
            Assert.That(fixture.EventLog.gameObject.activeSelf, Is.False);
            Assert.That(GetField<List<string>>(fixture.Presenter,
                "acceptedEventLines"), Is.EqualTo(new[]
                {
                    "2:0 CommandApplied first",
                    "2:1 CardPlayed second"
                }));
            fixture.Presenter.ApplyEvents(new[]
            {
                new MatchEvent(2, 0, MatchEventType.CommandApplied, "again"),
                new MatchEvent(1, 9, MatchEventType.MatchEnded, "older")
            });
            Assert.That(GetField<List<string>>(fixture.Presenter,
                "acceptedEventLines"), Is.EqualTo(new[]
                {
                    "2:0 CommandApplied first",
                    "2:1 CardPlayed second"
                }));
        }

        [Test]
        public void ForgetRevealedIdentityClearsArtAndIdentityCache()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var resolver = new RecordingArtResolver();
            SetField(fixture.Presenter, "definitionArtResolver", resolver);
            var reveal = new RevealedIdentitySnapshot(new PlayerId(1),
                "identity-token", "DEF/SECRET", RevealAudience.AllPlayers,
                RevealLifetime.CurrentRevision, 1);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0),
                Player(1, hand: Zone(Card(null, null, "identity-token", 1,
                    CardZone.Hand, 0))), revealedIdentities: new[] { reveal }));
            Assert.That(resolver.Requests, Is.EqualTo(new[] { "DEF/SECRET" }));

            var forget = new PlayerSnapshotEvent(2, 0,
                PlayerSnapshotEventType.ForgetRevealedIdentity,
                "identity-token", RevealAudience.AllPlayers);
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0),
                Player(1, hand: Zone(Card(null, null, "identity-token", 1,
                    CardZone.Hand, 0))), events: new[] { forget }));

            Transform hidden = FindPresented(fixture.OpponentHand,
                "identity-token");
            Assert.That(hidden.Find("Back").gameObject.activeSelf, Is.True);
            Assert.That(hidden.Find("Front").gameObject.activeSelf, Is.False);
            Assert.That(GetDictionaryCount(fixture.Presenter, "identityCache"),
                Is.Zero);
            Assert.That(GetDictionaryCount(fixture.Presenter, "artCache"),
                Is.Zero);
        }

        [Test]
        public void InputAdapterSendsOneSelectPhaseCommandWithTarget()
        {
            UAInputCommandAdapter adapter = Track(
                new GameObject("select-phase-adapter"))
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);

            adapter.RequestSelectPhase(UAPhase.Attack);

            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<SelectPhaseCommand>());
            Assert.That(((SelectPhaseCommand)commands[0]).TargetPhase,
                Is.EqualTo(UAPhase.Attack));
        }

        [Test]
        public void InputAdapterEmitsIntentWithoutMutatingCanonicalState()
        {
            GameObject owner = Track(new GameObject("adapter"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, configuredLocalSeat: 1);
            PlayerSnapshot canonical = Snapshot(8,
                Player(0, 3, 2), Player(1, 4, 3));
            string before = SnapshotFingerprint(canonical);
            adapter.ApplySnapshot(canonical);
            Assert.That(adapter.CurrentSnapshot, Is.SameAs(canonical));

            adapter.RequestInitialization();
            adapter.RequestExtraDraw(true);
            adapter.RequestPlayCharacter("hand-1", CardZone.FrontLine);
            adapter.RequestRaid("raid-1", "target-1");
            adapter.RequestMove("move-1", CardZone.EnergyLine);
            adapter.RequestAdvancePhase();
            adapter.RequestAttack("attacker-1");
            adapter.RequestBeginBlockSelection();
            adapter.RequestBlock("blocker-1");
            adapter.RequestPassBlock();
            adapter.RequestSelectLifeCards("session-life", new[] { "life-1" });
            adapter.RequestOrderLifeTriggers("session-order", new[] { "life-2" });
            adapter.RequestResolveTriggerTarget("session-target", "target-1");
            adapter.RequestResolveRaidTrigger("session-raid", "raid-choice");
            adapter.RequestEffectOption("session-1", "choice-1");

            Assert.That(commands.Select(item => item.CommandType),
                Is.EqualTo(new[]
                {
                    MatchCommandType.DecideMulligan,
                    MatchCommandType.DecideExtraDraw,
                    MatchCommandType.PlayCharacter,
                    MatchCommandType.Raid,
                    MatchCommandType.MoveCards,
                    MatchCommandType.AdvancePhase,
                    MatchCommandType.DeclareAttack,
                    MatchCommandType.BeginBlockSelection,
                    MatchCommandType.DeclareBlock,
                    MatchCommandType.PassBlock,
                    MatchCommandType.SelectLifeCards,
                    MatchCommandType.OrderLifeTriggers,
                    MatchCommandType.ResolveTriggerTarget,
                    MatchCommandType.ResolveRaidTrigger,
                    MatchCommandType.ChooseOption
                }));
            Assert.That(adapter.LocalPlayer, Is.EqualTo(new PlayerId(1)));
            Assert.That(SnapshotFingerprint(canonical), Is.EqualTo(before));
        }

        [Test]
        public void InputAdapterEmitsBothExtraDrawChoices()
        {
            GameObject owner = Track(new GameObject("adapter-extra-draw"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, configuredLocalSeat: 1);

            adapter.RequestExtraDraw(true);
            adapter.RequestExtraDraw(false);

            Assert.That(commands, Has.Count.EqualTo(2));
            Assert.That(commands.OfType<DecideExtraDrawCommand>()
                .Select(command => command.Draw), Is.EqualTo(new[]
                {
                    true,
                    false
                }));
        }

        [Test]
        public void CollapsedAdapterStillReportsBlockerClickWithoutCommand()
        {
            UAInputCommandAdapter adapter = Track(new GameObject("block-click"))
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            var clicked = new List<string>();
            adapter.Configure(commands.Add, 1);
            adapter.CardClicked += clicked.Add;
            SetField(adapter, "localCardTypeResolver",
                new RecordingCardTypeResolver(new Dictionary<string, CardType>
                {
                    ["DEF/BLOCKER"] = CardType.Character
                }));
            CardSnapshot blocker = Card("blocker", "DEF/BLOCKER", null,
                1, CardZone.FrontLine, 0);
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1);
            adapter.ApplySnapshot(Snapshot(1, Player(0),
                Player(1, front: Zone(blocker)), UAPhase.Attack,
                new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.SelectingBlocker));
            adapter.SetInputEnabled(false);

            adapter.ReportCardClick("instance:blocker");

            Assert.That(clicked, Is.EqualTo(new[] { "instance:blocker" }));
            Assert.That(commands, Is.Empty);
        }

        [Test]
        public void CollapsedBlockerClickOnlyOpensInspection()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseActionMenuCardPrefab(fixture.Presenter);
            UACollapsiblePanel panel = CreateReadOnlyPanel(fixture.Presenter,
                out RecordingReadOnlyInspector inspector);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 1);
            SetField(adapter, "localCardTypeResolver",
                new RecordingCardTypeResolver(new Dictionary<string, CardType>
                {
                    ["DEF/BLOCKER"] = CardType.Character
                }));
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(1));
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot blocker = Card("blocker-1", "DEF/BLOCKER", null,
                1, CardZone.FrontLine, 0, CardOrientation.Active,
                new[] { Layer("under", "DEF/UNDER", null, 1) });
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0),
                Player(1, front: Zone(blocker)), UAPhase.Attack,
                new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.SelectingBlocker));
            panel.BeginOperation("block", "Choose blocker");
            panel.Collapse();
            int clicks = 0;
            adapter.CardClicked += _ => clicks++;

            adapter.ReportCardClick("instance:blocker-1");
            adapter.ReportDropIntent("instance:blocker-1", CardZone.EnergyLine);

            Assert.That(commands, Is.Empty);
            Assert.That(clicks, Is.EqualTo(1));
            Assert.That(ActionButton(fixture.Presenter.transform.parent,
                "View Details").activeSelf,
                Is.True);
            Assert.That(ActionButton(fixture.Presenter.transform.parent,
                "Inspect Under Cards")
                .activeSelf, Is.True);
            ActionButton(fixture.Presenter.transform.parent,
                "Inspect Under Cards")
                .GetComponent<Button>().onClick.Invoke();
            Assert.That(inspector.IsOpen, Is.True);
            Assert.That(inspector.UnderCards.Select(item => item.DefinitionId),
                Is.EqualTo(new[] { "DEF/UNDER" }));
            Assert.That(commands, Is.Empty);
        }

        [Test]
        public void CollapsedEffectPanelOffersOnlyViewActionsAndRejectsCommands()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseActionMenuCardPrefab(fixture.Presenter);
            UACollapsiblePanel panel = CreateReadOnlyPanel(fixture.Presenter,
                out RecordingReadOnlyInspector inspector);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot card = Card("main-1", "DEF/MAIN", null, 0,
                CardZone.FrontLine, 0, CardOrientation.Active,
                new[] { Layer("under", "DEF/UNDER", null, 0) });
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(card)), Player(1),
                activatableMain: new[] { "main-1" }));
            panel.BeginOperation("effect", "Choose effect");
            panel.Collapse();

            adapter.ReportCardClick("instance:main-1");
            Assert.That(ActionButton(fixture.Presenter.transform.parent,
                "View Details").activeSelf,
                Is.True);
            Assert.That(ActionButton(fixture.Presenter.transform.parent,
                "Inspect Under Cards")
                .activeSelf, Is.True);
            Assert.That(ActionButton(fixture.Presenter.transform.parent,
                "Activate Main")
                .activeSelf, Is.False);
            Assert.That(ActionButton(fixture.Presenter.transform.parent,
                "Attack").activeSelf,
                Is.False);
            ActionButton(fixture.Presenter.transform.parent, "View Details")
                .GetComponent<Button>().onClick.Invoke();
            Assert.That(inspector.DetailId, Is.EqualTo("DEF/MAIN"));
            adapter.RequestActivateMain("main-1");
            adapter.RequestAttack("main-1");
            Assert.That(commands, Is.Empty);
        }

        [Test]
        public void OrdinarySnapshotEndingCollapsedDecisionClosesInspector()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            CreateReadOnlyPanel(fixture.Presenter,
                out RecordingReadOnlyInspector inspector);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Draw, decision: new PendingDecisionSnapshot(
                    DecisionKind.ExtraDraw, new PlayerId(0))));
            UAYesNoConfirmationDialog dialog = GetField<UAYesNoConfirmationDialog>(
                fixture.Presenter, "extraDrawDialog");
            UACollapsiblePanel panel = ConfirmationPanel(dialog);
            panel.Collapse();
            inspector.OpenDefinitions("Player:graveyard", "Graveyard",
                new[] { "DEF/CARD" });
            Assert.That(inspector.IsOpen, Is.True);

            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
                UAPhase.Draw));

            Assert.That(panel.IsOpen, Is.False);
            Assert.That(inspector.IsOpen, Is.False);
        }

        [Test]
        public void CollapsedWithoutInspectorFallsBackToDetailsOnly()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseActionMenuCardPrefab(fixture.Presenter);
            UACollapsiblePanel panel = CreateReadOnlyPanel(fixture.Presenter,
                out _);
            SetField(fixture.Presenter, "readOnlyInspectorProvider", null);
            RecordingReadOnlyDetailPresenter details = Track(new GameObject(
                "fallback-details")).AddComponent<RecordingReadOnlyDetailPresenter>();
            SetField(fixture.Presenter, "cardDetailPresenter", details);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot card = Card("host", "DEF/HOST", null, 0,
                CardZone.FrontLine, 0, CardOrientation.Active,
                new[] { Layer("under", "DEF/UNDER", null, 0) });
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(card)), Player(1),
                activatableMain: new[] { "host" }));
            panel.BeginOperation("effect", "Choose effect");
            panel.Collapse();

            adapter.ReportCardClick("instance:host");

            Assert.That(ActionButton(fixture.Presenter.transform.parent,
                "View Details").activeSelf, Is.True);
            Assert.That(ActionButton(fixture.Presenter.transform.parent,
                "Inspect Under Cards").activeSelf, Is.False);
            Assert.That(ActionButton(fixture.Presenter.transform.parent,
                "Activate Main").activeSelf, Is.False);
            ActionButton(fixture.Presenter.transform.parent,
                "View Details").GetComponent<Button>().onClick.Invoke();
            Assert.That(details.Requests, Is.EqualTo(new[] { "DEF/HOST" }));
            Assert.That(commands, Is.Empty);
        }

        [Test]
        public void CollapsedWithoutAnyDetailViewerDoesNotOfferEmptyAction()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseActionMenuCardPrefab(fixture.Presenter);
            UACollapsiblePanel panel = CreateReadOnlyPanel(fixture.Presenter,
                out _);
            SetField(fixture.Presenter, "readOnlyInspectorProvider", null);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            adapter.Configure(_ => { }, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot card = Card("host", "DEF/HOST", null, 0,
                CardZone.FrontLine, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(card)), Player(1)));
            panel.BeginOperation("effect", "Choose effect");
            panel.Collapse();

            adapter.ReportCardClick("instance:host");

            Assert.That(GetField<UAFieldCardActionMenu>(fixture.Presenter,
                "fieldActionMenu"), Is.Null);
        }

        [Test]
        public void CollapsedPanelRejectsDropMovePhaseAndDecisionRequests()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UACollapsiblePanel panel = CreateReadOnlyPanel(fixture.Presenter,
                out _);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot hand = Card("hand-1", "DEF/HAND", null, 0,
                CardZone.Hand, 0);
            CardSnapshot front = Card("front-1", "DEF/FRONT", null, 0,
                CardZone.FrontLine, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(hand), front: Zone(front)), Player(1)));
            panel.BeginOperation("decision", "Choose");
            panel.Collapse();

            adapter.ReportDropIntent("instance:hand-1", CardZone.FrontLine);
            adapter.ReportDropIntent("instance:front-1", CardZone.EnergyLine);
            adapter.RequestMove("front-1", CardZone.EnergyLine);
            adapter.RequestAdvancePhase();
            adapter.RequestEffectOption("session", "choice");
            adapter.RequestCancelOptionalEffect("session");
            adapter.RequestExtraDraw(true);

            Assert.That(adapter.InputEnabled, Is.False);
            Assert.That(commands, Is.Empty);
        }

        [Test]
        public void CollapsedZonesUseDedicatedInspectorWithPublicDefinitionsOnly()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UACollapsiblePanel panel = CreateReadOnlyPanel(fixture.Presenter,
                out _);
            IUAReadOnlyCardInspector inspector = CreateReadOnlyInspector(
                out Component viewer);
            SetField(fixture.Presenter, "readOnlyInspectorProvider",
                (MonoBehaviour)inspector);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            Component ordinaryModal = CreateDefinitionViewer(
                fixture.Presenter.transform);
            ordinaryModal.gameObject.SetActive(false);
            Component local = CreateZonePanel("Player", ordinaryModal,
                out Button graveyard, out Button removed);
            SetField(local, "battlePresenter", fixture.Presenter);
            SetField(local, "readOnlyInspectorProvider", (MonoBehaviour)inspector);
            Component opponent = CreateZonePanel("Opponent", ordinaryModal,
                out Button opposingGraveyard, out _);
            SetField(opponent, "battlePresenter", fixture.Presenter);
            SetField(opponent, "readOnlyInspectorProvider", (MonoBehaviour)inspector);
            CardSnapshot localDead = Card("secret-local", "DEF/LOCAL", null,
                0, CardZone.Outside, 0);
            CardSnapshot remoteDead = Card("secret-remote", "DEF/REMOTE", null,
                1, CardZone.Outside, 0);
            CardSnapshot removedCard = Card("secret-removed", "DEF/REMOVED",
                null, 0, CardZone.Removed, 0);
            var localView = new UAPublicZonePanelView(0, 1, 1,
                new[] { new UAPublicZoneCardView(localDead.InstanceId,
                    localDead.DefinitionId, true) },
                new[] { removedCard.DefinitionId });
            ((IUAAuthoritativeZonePanelView)local).Apply(localView);
            ((IUAAuthoritativeZonePanelView)opponent).Apply(
                new UAPublicZonePanelView(0, 1, 0,
                    new[] { new UAPublicZoneCardView(remoteDead.InstanceId,
                        remoteDead.DefinitionId, false) },
                    Array.Empty<string>()));
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, outside: Zone(localDead), removed: Zone(removedCard)),
                Player(1, outside: Zone(remoteDead)),
                activatableMain: new[] { localDead.InstanceId }));
            panel.BeginOperation("effect", "Choose effect");
            panel.Collapse();

            graveyard.onClick.Invoke();
            Assert.That(inspector.IsOpen, Is.True);
            Assert.That(inspector.ViewerKey, Is.EqualTo("Player:graveyard"));
            Assert.That(ViewerDefinitionIds(viewer),
                Is.EqualTo(new[] { "DEF/LOCAL" }));
            Assert.That(viewer.GetComponentsInChildren<Button>(true)
                .Where(button => button.gameObject.activeSelf &&
                    button.interactable).Select(button => button.name),
                Is.EquivalentTo(new[] { "Cancel" }));
            removed.onClick.Invoke();
            Assert.That(ViewerDefinitionIds(viewer),
                Is.EqualTo(new[] { "DEF/REMOVED" }));
            opposingGraveyard.onClick.Invoke();
            Assert.That(ViewerDefinitionIds(viewer),
                Is.EqualTo(new[] { "DEF/REMOTE" }));
            Assert.That(ordinaryModal.gameObject.activeSelf, Is.False);
            Assert.That(commands, Is.Empty);
        }

        [Test]
        public void CollapsedStatusSurvivesInspectionAndExpandClosesItFirst()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UACollapsiblePanel panel = CreateReadOnlyPanel(fixture.Presenter,
                out RecordingReadOnlyInspector inspector);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            adapter.Configure(_ => { }, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            panel.BeginOperation("effect", "Choose effect");
            panel.Collapse();
            inspector.OpenDefinitions("Player:removed", "Removed",
                new[] { "DEF/REMOVED" });
            Transform status = panel.transform.Find("Collapsed Status Bar");
            Assert.That(status.gameObject.activeSelf, Is.True);
            bool closedBeforeExpanded = false;
            void Observe(UACollapsiblePanel source, bool collapsed)
            {
                if (source == panel && !collapsed)
                    closedBeforeExpanded = !inspector.IsOpen;
            }
            UACollapsiblePanel.GlobalCollapseStateChanged += Observe;
            try { panel.Expand(); }
            finally { UACollapsiblePanel.GlobalCollapseStateChanged -= Observe; }

            Assert.That(closedBeforeExpanded, Is.True);
            Assert.That(inspector.IsOpen, Is.False);
            Assert.That(status.gameObject.activeSelf, Is.False);
            Assert.That(adapter.InputEnabled, Is.True);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void CollapsedDisableEnableRestoresOnlyPriorInput(bool initiallyEnabled)
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UACollapsiblePanel panel = CreateReadOnlyPanel(fixture.Presenter,
                out RecordingReadOnlyInspector inspector);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            adapter.SetInputEnabled(initiallyEnabled);
            panel.BeginOperation("effect", "Choose effect");
            panel.Collapse();
            inspector.OpenDefinitions("Player:removed", "Removed",
                new[] { "DEF/REMOVED" });
            Assert.That(adapter.InputEnabled, Is.False);

            fixture.Presenter.enabled = false;
            Assert.That(inspector.IsOpen, Is.False);
            Assert.That(panel.IsOpen, Is.False);
            Assert.That(panel.transform.Find("Collapsed Status Bar")
                .gameObject.activeSelf, Is.False);
            fixture.Presenter.enabled = true;

            Assert.That(adapter.InputEnabled, Is.EqualTo(initiallyEnabled));
            adapter.RequestAdvancePhase();
            Assert.That(commands.Count, Is.EqualTo(initiallyEnabled ? 1 : 0));
        }

        [TestCase("operation")]
        [TestCase("recovery")]
        [TestCase("snapshot")]
        [TestCase("match")]
        [TestCase("disable")]
        public void CollapsedLifecycleClearsInspectorMenuAndOldStatus(string action)
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseActionMenuCardPrefab(fixture.Presenter);
            UACollapsiblePanel panel = CreateReadOnlyPanel(fixture.Presenter,
                out RecordingReadOnlyInspector inspector);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot card = Card("host", "DEF/HOST", null, 0,
                CardZone.FrontLine, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(card)), Player(1)));
            panel.BeginOperation("old", "Old operation");
            panel.Collapse();
            adapter.ReportCardClick("instance:host");
            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.True);
            inspector.OpenDefinitions("Player:graveyard", "Graveyard",
                new[] { "DEF/HOST" });

            switch (action)
            {
                case "operation":
                    CreateReadOnlyPanelRoot(fixture.Presenter.transform.parent)
                        .BeginOperation("new", "New operation");
                    break;
                case "recovery":
                    fixture.Presenter.BeginRecovery();
                    break;
                case "snapshot":
                    fixture.Presenter.ApplyRecoverySnapshot(Snapshot(2,
                        Player(0, front: Zone(card)), Player(1)));
                    break;
                case "match":
                    fixture.Presenter.ApplySnapshot(Snapshot(2,
                        Player(0, front: Zone(card)), Player(1),
                        matchId: "next-match"));
                    break;
                case "disable":
                    fixture.Presenter.enabled = false;
                    break;
            }

            Assert.That(inspector.IsOpen, Is.False);
            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
            Assert.That(panel.IsOpen, Is.False);
            Assert.That(panel.transform.Find("Collapsed Status Bar")
                .gameObject.activeSelf, Is.False);
            Assert.That(commands, Is.Empty);
        }

        [Test]
        public void OtherCanvasCollapseCannotDisableThisPresentersCommands()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UACollapsiblePanel ownPanel = CreateReadOnlyPanel(fixture.Presenter,
                out _);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            GameObject otherCanvas = Track(new GameObject("other-canvas",
                typeof(RectTransform), typeof(Canvas)));
            UACollapsiblePanel foreign = CreateReadOnlyPanelRoot(
                otherCanvas.transform);
            foreign.BeginOperation("foreign", "Foreign");
            foreign.Collapse();

            Assert.That(adapter.InputEnabled, Is.True);
            adapter.RequestAdvancePhase();
            Assert.That(commands.Single(), Is.TypeOf<AdvancePhaseCommand>());
            Assert.That(ownPanel.IsOpen, Is.False);
        }

        [Test]
        public void FieldClickShowsApplicableActionsWithoutSendingCommand()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseActionMenuCardPrefab(fixture.Presenter);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(adapter, "localCardTypeResolver",
                new RecordingCardTypeResolver(new Dictionary<string, CardType>
                {
                    ["DEF/RAID"] = CardType.Character
                }));
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot card = Card("raid-host", "DEF/RAID", null, 0,
                CardZone.FrontLine, 0, CardOrientation.Active,
                new[] { Layer("under-card", "DEF/UNDER", null, 0) });
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(card)), Player(1),
                activatableMain: new[] { "raid-host" }));

            Transform host = FindPresented(fixture.PlayerFront, "raid-host");
            ExecuteEvents.Execute(host.gameObject, new PointerEventData(null),
                ExecuteEvents.pointerClickHandler);

            Assert.That(commands, Is.Empty);
            GameObject inspect =
                ActionButton(fixture.Presenter, "Inspect Under Cards");
            GameObject activate =
                ActionButton(fixture.Presenter, "Activate Main");
            GameObject attack =
                ActionButton(fixture.Presenter, "Attack");
            Assert.That(inspect.activeSelf, Is.True);
            Assert.That(activate.activeSelf, Is.True);
            Assert.That(attack.activeSelf, Is.False);
            Assert.That(inspect.GetComponentInChildren<TMP_Text>(true).text,
                Is.EqualTo("Inspect under cards"));
            Assert.That(activate.GetComponentInChildren<TMP_Text>(true).text,
                Is.EqualTo("Activate main"));
            Assert.That(attack.GetComponentInChildren<TMP_Text>(true).text,
                Is.EqualTo("Attack"));
            ActionButton(fixture.Presenter, "Activate Main")
                .GetComponent<Button>().onClick.Invoke();
            Assert.That(commands.Single(), Is.TypeOf<ActivateMainCommand>());
        }

        [Test]
        public void FieldActionMenuClosesWhenSelectionBecomesStaleOrInputBlocks()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseActionMenuCardPrefab(fixture.Presenter);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(adapter, "localCardTypeResolver",
                new RecordingCardTypeResolver(new Dictionary<string, CardType>
                {
                    ["DEF/RAID"] = CardType.Character
                }));
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot card = Card("raid-host", "DEF/RAID", null, 0,
                CardZone.FrontLine, 0,
                raid: new[] { Layer("under-card", "DEF/UNDER", null, 0) });

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(card)), Player(1),
                activatableMain: new[] { "raid-host" }));
            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
                "raid-host").gameObject, new PointerEventData(null),
                ExecuteEvents.pointerClickHandler);
            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.True);

            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1)));
            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);

            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, front: Zone(card)), Player(1),
                activatableMain: new[] { "raid-host" }));
            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
                "raid-host").gameObject, new PointerEventData(null),
                ExecuteEvents.pointerClickHandler);
            fixture.Presenter.BeginRecovery();
            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
                "raid-host").gameObject, new PointerEventData(null),
                ExecuteEvents.pointerClickHandler);
            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
            Assert.That(commands, Is.Empty);

            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(4,
                Player(0, front: Zone(card)), Player(1),
                activatableMain: new[] { "raid-host" }));
            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
                "raid-host").gameObject, new PointerEventData(null),
                ExecuteEvents.pointerClickHandler);
            fixture.Presenter.ApplySnapshot(Snapshot(5,
                Player(0, front: Zone(card)), Player(1),
                decision: new PendingDecisionSnapshot(
                    DecisionKind.ExtraDraw, new PlayerId(0)),
                activatableMain: new[] { "raid-host" }));
            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
                "raid-host").gameObject, new PointerEventData(null),
                ExecuteEvents.pointerClickHandler);
            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
            Assert.That(commands, Is.Empty);

            fixture.Presenter.ApplySnapshot(Snapshot(6,
                Player(0, front: Zone(card)), Player(1),
                activatableMain: new[] { "raid-host" }));
            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
                "raid-host").gameObject, new PointerEventData(null),
                ExecuteEvents.pointerClickHandler);
            fixture.Presenter.enabled = false;
            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront,
                "raid-host").gameObject, new PointerEventData(null),
                ExecuteEvents.pointerClickHandler);
            Assert.That(ActionMenuRoot(fixture.Presenter).activeSelf, Is.False);
            Assert.That(commands, Is.Empty);
        }

        [Test]
        public void FieldActionMenuLabelsFitTheirButtonsAfterLayoutRebuild()
        {
            GameObject canvas = Track(new GameObject("action-menu-canvas",
                typeof(RectTransform), typeof(Canvas)));
            UAFieldCardActionMenu menu = UAFieldCardActionMenu.Create(
                canvas.transform);
            menu.gameObject.SetActive(true);

            LayoutRebuilder.ForceRebuildLayoutImmediate(
                menu.GetComponent<RectTransform>());
            Canvas.ForceUpdateCanvases();

            foreach (Button button in menu.GetComponentsInChildren<Button>(true))
            {
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                Assert.That(label, Is.Not.Null);
                Assert.That(label.enableAutoSizing, Is.True);
                Assert.That(label.textBounds.size.x,
                    Is.LessThanOrEqualTo(button.GetComponent<RectTransform>()
                        .rect.width + 0.01f));
                Assert.That(label.textBounds.size.y,
                    Is.LessThanOrEqualTo(button.GetComponent<RectTransform>()
                        .rect.height + 0.01f));
            }
        }

        [Test]
        public void UnderCardViewerShowsAttachmentFrontOnlyToController()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseActionMenuCardPrefab(fixture.Presenter);
            GameObject canvas = Track(new GameObject("viewer-canvas",
                typeof(RectTransform), typeof(Canvas)));
            fixture.Presenter.transform.SetParent(canvas.transform, false);
            Component modal = CreateDefinitionViewer(canvas.transform);
            GameObject overlay = Track(new GameObject("later-overlay",
                typeof(RectTransform)));
            overlay.transform.SetParent(canvas.transform, false);
            EnsureCardDefinitions("TASK4/BASE", "TASK4/PRIVATE");
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            adapter.Configure(_ => { }, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot local = Card("top", "TASK4/TOP", null, 0,
                CardZone.FrontLine, 0, CardOrientation.Active,
                new[]
                {
                    Layer("base", "TASK4/BASE", null, 0),
                    Layer("top", "TASK4/TOP", null, 0)
                },
                new[] { Layer("private", "TASK4/PRIVATE", null, 0) });

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(local)), Player(1)));
            ExecuteEvents.Execute(FindPresented(fixture.PlayerFront, "top")
                .gameObject, new PointerEventData(null),
                ExecuteEvents.pointerClickHandler);
            ActionButton(canvas.transform, "Inspect Under Cards")
                .GetComponent<Button>().onClick.Invoke();

            Assert.That(modal.transform.GetSiblingIndex(),
                Is.EqualTo(canvas.transform.childCount - 1),
                "The reused selection panel must open above later UI.");
            object[] localOptions = ViewerOptions(modal);
            Assert.That(localOptions, Has.Length.EqualTo(2));
            Assert.That(ViewerDefinitionIds(modal),
                Is.EqualTo(new[] { "TASK4/BASE", "TASK4/PRIVATE" }));
            Assert.That(localOptions.Select(option =>
                GetField<object>(option, "viewCardData")),
                Is.All.Not.Null,
                "The controller sees the RAID body and attachment fronts.");
            Assert.That(localOptions.Select(option =>
                    ((Component)option).GetComponent<CardArtBinder>()),
                Is.All.Not.Null,
                "Each visible front must bind its definition art.");

            CardSnapshot opponent = Card("opponent-top", "TASK4/TOP", null,
                1, CardZone.FrontLine, 0, CardOrientation.Active,
                new[]
                {
                    Layer("opponent-base", "TASK4/BASE", null, 1),
                    Layer("opponent-top", "TASK4/TOP", null, 1)
                },
                new[] { Layer(null, null, "opaque-private", 1) });
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0),
                Player(1, front: Zone(opponent))));
            ExecuteEvents.Execute(FindPresented(fixture.OpponentFront,
                "opponent-top").gameObject, new PointerEventData(null),
                ExecuteEvents.pointerClickHandler);
            ActionButton(canvas.transform, "Inspect Under Cards")
                .GetComponent<Button>().onClick.Invoke();

            object[] opponentOptions = ViewerOptions(modal);
            Assert.That(opponentOptions, Has.Length.EqualTo(2),
                "Every under-card has its own viewer item.");
            Assert.That(ViewerDefinitionIds(modal),
                Is.EqualTo(new string[] { "TASK4/BASE", null }));
            Assert.That(GetField<object>(opponentOptions[0], "viewCardData"),
                Is.Not.Null, "The public RAID body stays face-up.");
            Assert.That(((Component)opponentOptions[0])
                .GetComponent<CardArtBinder>(), Is.Not.Null,
                "The public RAID body must bind front art for both viewers.");
            Assert.That(GetField<object>(opponentOptions[1], "viewCardData"),
                Is.Null,
                "A card-back item must not retain hover-detail front data.");
            Assert.That(((Component)opponentOptions[1])
                .GetComponent<CardArtBinder>(), Is.Null,
                "A hidden attachment must never bind front art.");
            Image hiddenImage = GetField<Image>(opponentOptions[1],
                "cardImage");
            Assert.That(hiddenImage.sprite, Is.SameAs(
                GetField<Sprite>(opponentOptions[1], "unresolvedCardBack")));
            Assert.That(opponentOptions.Select(option =>
                    ((Component)option).GetComponent<Button>().interactable),
                Is.All.False, "The under-card viewer is read-only.");
        }

        [Test]
        public void OpponentHiddenAttachmentAloneOffersCardBackViewer()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseActionMenuCardPrefab(fixture.Presenter);
            GameObject canvas = Track(new GameObject("viewer-canvas",
                typeof(RectTransform), typeof(Canvas)));
            fixture.Presenter.transform.SetParent(canvas.transform, false);
            Component modal = CreateDefinitionViewer(canvas.transform);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            adapter.Configure(_ => { }, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot opponent = Card("opponent-top", "DEF/TOP", null,
                1, CardZone.FrontLine, 0, CardOrientation.Active, null,
                new[] { Layer(null, null, "opaque-private", 1) });

            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0),
                Player(1, front: Zone(opponent))));
            ExecuteEvents.Execute(FindPresented(fixture.OpponentFront,
                "opponent-top").gameObject, new PointerEventData(null),
                ExecuteEvents.pointerClickHandler);

            ActionButton(canvas.transform, "Inspect Under Cards")
                .GetComponent<Button>().onClick.Invoke();
            Assert.That(ViewerOptions(modal), Has.Length.EqualTo(1));

            Type adapterType = Type.GetType(
                "UAAuthoritativeSelectionViewAdapter, Assembly-CSharp", true);
            Component viewAdapter = modal.gameObject.AddComponent(adapterType);
            SetField(viewAdapter, "modalUI", modal);
            ((IUAEffectCardSelectionView)viewAdapter).Close();
            Assert.That(modal.gameObject.activeSelf, Is.False,
                "Effect/reset lifecycle close must dismiss a stale viewer.");
        }

        [Test]
        public void AttackButtonSendsOneDeclareAttackCommand()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseActionMenuCardPrefab(fixture.Presenter);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(adapter, "localCardTypeResolver",
                new RecordingCardTypeResolver(new Dictionary<string, CardType>
                {
                    ["DEF/ATTACKER"] = CardType.Character
                }));
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot card = Card("attacker", "DEF/ATTACKER", null, 0,
                CardZone.FrontLine, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(card)), Player(1), UAPhase.Attack,
                new PlayerId(0)));

            Transform host = FindPresented(fixture.PlayerFront, "attacker");
            ExecuteEvents.Execute(host.gameObject, new PointerEventData(null),
                ExecuteEvents.pointerClickHandler);

            Assert.That(commands, Is.Empty);
            Assert.That(ActionButton(fixture.Presenter, "Attack").activeSelf,
                Is.True);
            ActionButton(fixture.Presenter, "Attack")
                .GetComponent<Button>().onClick.Invoke();
            Assert.That(commands.Single(), Is.TypeOf<DeclareAttackCommand>());
        }

        [Test]
        public void CharacterClickCannotBlockBeforeYesAndOnlyActiveCharacterBlocks()
        {
            GameObject owner = Track(new GameObject("adapter-click"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 1);
            SetField(adapter, "localCardTypeResolver",
                new RecordingCardTypeResolver(new Dictionary<string, CardType>
                {
                    ["DEF/ACTIVE"] = CardType.Character,
                    ["DEF/RESTED"] = CardType.Character,
                    ["DEF/FIELD"] = CardType.Field
                }));
            CardSnapshot active = Card("active", "DEF/ACTIVE", null, 1,
                CardZone.FrontLine, 0);
            CardSnapshot rested = Card("rested", "DEF/RESTED", null, 1,
                CardZone.FrontLine, 1, CardOrientation.Rested);
            CardSnapshot field = Card("field", "DEF/FIELD", null, 1,
                CardZone.FrontLine, 2);
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "enemy-attacker", null, 1);

            adapter.ApplySnapshot(Snapshot(1, Player(0),
                Player(1, front: Zone(active, rested, field)),
                UAPhase.Attack, new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.AwaitingBlockDecision));
            adapter.ReportCardClick("instance:active");

            adapter.ApplySnapshot(Snapshot(2,
                Player(0), Player(1, front: Zone(active, rested, field)),
                UAPhase.Attack, new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.SelectingBlocker));
            adapter.ReportCardClick("instance:rested");
            adapter.ReportCardClick("instance:field");
            adapter.ReportCardClick("instance:active");

            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands.Single(), Is.TypeOf<DeclareBlockCommand>());
            Assert.That(((DeclareBlockCommand)commands.Single()).BlockerInstanceId,
                Is.EqualTo("active"));
        }

        [Test]
        public void SynchronousAcceptedBlockIntentKeepsNewerSnapshotActionable()
        {
            GameObject owner = Track(new GameObject("adapter-sync-block"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "enemy-attacker", null, 1);
            PlayerSnapshot decision = Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.AwaitingBlockDecision);
            PlayerSnapshot selecting = Snapshot(2, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.SelectingBlocker);
            adapter.Configure(_ => adapter.ApplySnapshot(selecting), 1);
            adapter.ApplySnapshot(decision);

            adapter.RequestBeginBlockSelection();

            Assert.That(adapter.AttackIntentPending, Is.False,
                "The synchronous newer snapshot must win over the old submit latch.");
        }

        [Test]
        public void OrdinaryEqualSnapshotAndInputEnableDoNotClearAttackIntent()
        {
            GameObject owner = Track(new GameObject("adapter-equal-block"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            adapter.Configure(_ => { }, 1);
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "enemy-attacker", null, 1);
            PlayerSnapshot decision = Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.AwaitingBlockDecision);
            adapter.ApplySnapshot(decision);
            adapter.RequestBeginBlockSelection();

            adapter.ApplySnapshot(decision);
            adapter.SetInputEnabled(true);

            Assert.That(adapter.AttackIntentPending, Is.True,
                "Only a newer snapshot or explicit equal recovery may retry.");
        }

        [Test]
        public void ThrownBlockIntentSinkRestoresControlsForRetry()
        {
            GameObject owner = Track(new GameObject("adapter-thrown-block"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            adapter.Configure(_ => throw new InvalidOperationException(
                "simulated transport failure"), 1);
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "enemy-attacker", null, 1);
            adapter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.AwaitingBlockDecision));

            Assert.Throws<InvalidOperationException>(() =>
                adapter.RequestBeginBlockSelection());

            Assert.That(adapter.AttackIntentPending, Is.False);
        }

        [Test]
        public void DefenderSeesEnglishBlockDialogAndYesNoEmitExactCommands()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 1);
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(1));
            SetField(fixture.Presenter, "inputAdapter", adapter);

            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.AwaitingBlockDecision));

            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    "blockDecisionDialog");
            Assert.That(dialog.gameObject.activeSelf, Is.True);
            Assert.That(GetField<TMP_Text>(dialog, "titleText").text,
                Is.EqualTo("Block"));
            Assert.That(GetField<TMP_Text>(dialog, "descriptionText").text,
                Is.EqualTo("Block this attack?"));
            Assert.That(GetField<TMP_Text>(dialog, "yesButtonText").text,
                Is.EqualTo("Yes"));
            Assert.That(GetField<TMP_Text>(dialog, "noButtonText").text,
                Is.EqualTo("No"));
            GetField<Button>(dialog, "yesButton").onClick.Invoke();

            Assert.That(commands.Single(),
                Is.TypeOf<BeginBlockSelectionCommand>());
            Assert.That(dialog.gameObject.activeSelf, Is.False);

            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.AwaitingBlockDecision));
            Assert.That(dialog.gameObject.activeSelf, Is.True,
                "A newer unchanged authoritative state must allow retry.");
            GetField<Button>(dialog, "noButton").onClick.Invoke();

            Assert.That(commands.Last(), Is.TypeOf<PassBlockCommand>());
        }

        [Test]
        public void AttackerDoesNotSeeBlockDecisionDialog()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1);

            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.AwaitingBlockDecision));

            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    "blockDecisionDialog");
            Assert.That(dialog == null || !dialog.gameObject.activeSelf,
                Is.True);
        }

        [Test]
        public void DestroyedCanvasBlockDialogDoesNotThrowWhenPresenterDisables()
        {
            GameObject canvasObject = Track(new GameObject(
                "block-dialog-lifecycle-canvas", typeof(RectTransform),
                typeof(Canvas)));
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.transform.SetParent(canvasObject.transform,
                false);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            adapter.Configure(_ => { }, 1);
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(1));
            SetField(fixture.Presenter, "inputAdapter", adapter);
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.AwaitingBlockDecision));
            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    "blockDecisionDialog");
            Assert.That(dialog.transform.parent,
                Is.SameAs(canvasObject.transform));

            UnityEngine.Object.DestroyImmediate(dialog.gameObject);

            Assert.DoesNotThrow(() =>
                fixture.Presenter.gameObject.SetActive(false));
        }

        [Test]
        public void DestroyedCanvasExtraDrawDialogDoesNotThrowWhenPresenterDisables()
        {
            GameObject canvasObject = Track(new GameObject(
                "extra-draw-dialog-lifecycle-canvas", typeof(RectTransform),
                typeof(Canvas)));
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.transform.SetParent(canvasObject.transform,
                false);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Draw, decision: new PendingDecisionSnapshot(
                    DecisionKind.ExtraDraw, new PlayerId(0))));
            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    "extraDrawDialog");
            Assert.That(dialog.transform.parent,
                Is.SameAs(canvasObject.transform));

            UnityEngine.Object.DestroyImmediate(dialog.gameObject);

            Assert.DoesNotThrow(() =>
                fixture.Presenter.gameObject.SetActive(false));
        }

        [Test]
        public void SelectingBlockerMarksOnlyActiveCharactersAndCancelPasses()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseProductionBattleCardPrefab(fixture.Presenter);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 1);
            SetField(adapter, "localCardTypeResolver",
                new RecordingCardTypeResolver(new Dictionary<string, CardType>
                {
                    ["DEF/ACTIVE"] = CardType.Character,
                    ["DEF/RESTED"] = CardType.Character,
                    ["DEF/FIELD"] = CardType.Field
                }));
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(1));
            SetField(fixture.Presenter, "inputAdapter", adapter);
            Button cancel = ButtonChild(fixture.Presenter.gameObject,
                "Cancel blocking");
            Text caption = TextChild(cancel.gameObject, "Label");
            SetField(fixture.Presenter, "passBlockButton", cancel);
            CardSnapshot active = Card("active", "DEF/ACTIVE", null, 1,
                CardZone.FrontLine, 0);
            CardSnapshot rested = Card("rested", "DEF/RESTED", null, 1,
                CardZone.FrontLine, 1, CardOrientation.Rested);
            CardSnapshot field = Card("field", "DEF/FIELD", null, 1,
                CardZone.FrontLine, 2);
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1);

            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0),
                Player(1, front: Zone(active, rested, field)), UAPhase.Attack,
                new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.SelectingBlocker));

            Transform activeVisual = FindPresented(fixture.PlayerFront,
                "active");
            Transform restedVisual = FindPresented(fixture.PlayerFront,
                "rested");
            Transform fieldVisual = FindPresented(fixture.PlayerFront,
                "field");
            Assert.That(activeVisual.GetComponent<Outline>(), Is.Null,
                "A root without a Graphic cannot render an Outline.");
            Assert.That(activeVisual.Find("Image").GetComponent<Outline>()
                ?.enabled ?? false, Is.True);
            Assert.That(activeVisual.GetComponent<CanvasGroup>().interactable,
                Is.True);
            Assert.That(restedVisual.Find("Image").GetComponent<Outline>()
                ?.enabled ?? false, Is.False);
            Assert.That(restedVisual.GetComponent<CanvasGroup>().interactable,
                Is.False);
            Assert.That(fieldVisual.Find("Image").GetComponent<Outline>()
                ?.enabled ?? false, Is.False);
            Assert.That(fieldVisual.GetComponent<CanvasGroup>().interactable,
                Is.False);
            Assert.That(caption.text, Is.EqualTo("Cancel blocking"));
            Assert.That(cancel.interactable, Is.True);
            cancel.onClick.Invoke();

            Assert.That(commands.Single(), Is.TypeOf<PassBlockCommand>());
            Assert.That(cancel.interactable, Is.False);
            Assert.That(activeVisual.GetComponent<CanvasGroup>().interactable,
                Is.False);
        }

        [Test]
        public void LeavingBlockerSelectionRestoresCardInteractions()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseProductionBattleCardPrefab(fixture.Presenter);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            adapter.Configure(_ => { }, 1);
            SetField(adapter, "localCardTypeResolver",
                new RecordingCardTypeResolver(new Dictionary<string, CardType>
                {
                    ["DEF/ACTIVE"] = CardType.Character,
                    ["DEF/RESTED"] = CardType.Character
                }));
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(1));
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot active = Card("active", "DEF/ACTIVE", null, 1,
                CardZone.FrontLine, 0);
            CardSnapshot rested = Card("rested", "DEF/RESTED", null, 1,
                CardZone.FrontLine, 1, CardOrientation.Rested);
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1);

            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0),
                Player(1, front: Zone(active, rested)), UAPhase.Attack,
                new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.SelectingBlocker));
            Transform activeVisual = FindPresented(fixture.PlayerFront,
                "active");
            Transform restedVisual = FindPresented(fixture.PlayerFront,
                "rested");
            Assert.That(activeVisual.GetComponent<CanvasGroup>().interactable,
                Is.True);
            Assert.That(restedVisual.GetComponent<CanvasGroup>().interactable,
                Is.False);

            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0),
                Player(1, front: Zone(active, rested)), UAPhase.Attack,
                new PlayerId(0), attackStep: AttackStep.AttackEnd));

            Assert.That(activeVisual.GetComponent<CanvasGroup>().interactable,
                Is.True);
            Assert.That(activeVisual.GetComponent<CanvasGroup>().blocksRaycasts,
                Is.True);
            Assert.That(restedVisual.GetComponent<CanvasGroup>().interactable,
                Is.True);
            Assert.That(restedVisual.GetComponent<CanvasGroup>().blocksRaycasts,
                Is.True);
        }

        [Test]
        public void RecoveryAtSameRevisionRebuildsBlockDialogAndSelectionMode()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseProductionBattleCardPrefab(fixture.Presenter);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 1);
            SetField(adapter, "localCardTypeResolver",
                new RecordingCardTypeResolver(new Dictionary<string, CardType>
                {
                    ["DEF/ACTIVE"] = CardType.Character
                }));
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(1));
            SetField(fixture.Presenter, "inputAdapter", adapter);
            CardSnapshot active = Card("active", "DEF/ACTIVE", null, 1,
                CardZone.FrontLine, 0);
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1);
            PlayerSnapshot decision = Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.AwaitingBlockDecision);
            fixture.Presenter.ApplySnapshot(decision);
            UAYesNoConfirmationDialog dialog =
                GetField<UAYesNoConfirmationDialog>(fixture.Presenter,
                    "blockDecisionDialog");
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            fixture.Presenter.BeginRecovery();
            fixture.Presenter.ApplyRecoverySnapshot(decision);
            Assert.That(dialog.gameObject.activeSelf, Is.True);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands.OfType<BeginBlockSelectionCommand>().Count(),
                Is.EqualTo(2));

            PlayerSnapshot selecting = Snapshot(2, Player(0),
                Player(1, front: Zone(active)), UAPhase.Attack,
                new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.SelectingBlocker);
            fixture.Presenter.ApplySnapshot(selecting);
            adapter.ReportCardClick("instance:active");
            Transform visual = FindPresented(fixture.PlayerFront, "active");
            Assert.That(visual.GetComponent<CanvasGroup>().interactable,
                Is.False);
            fixture.Presenter.BeginRecovery();
            fixture.Presenter.ApplyRecoverySnapshot(selecting);
            Assert.That(visual.Find("Image").GetComponent<Outline>()
                ?.enabled ?? false, Is.True);
            Assert.That(visual.GetComponent<CanvasGroup>().interactable,
                Is.True);
        }

        [Test]
        public void LifeInstructionsAreExactAndSnapshotDerived()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var initial = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 0,
                directHitTargetCount: 2);
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), pendingAttack: initial,
                effectSession: CreateCardSession("initial",
                    EffectSessionKind.LifeDamageSelection,
                    new EffectSessionCandidateSnapshot("a", null, null),
                    new EffectSessionCandidateSnapshot("b", null, null)),
                attackStep: AttackStep.SelectingInitialLife));
            Assert.That(fixture.Status.text,
                Does.Contain("Choose 2 life cards"));
            Assert.That(fixture.Status.text, Does.Not.Contain("Legacy"));

            var expanding = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 0,
                new[] { "reserved-a" }, directHitTargetCount: 1,
                effectiveImpactTargetCount: 3);
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), pendingAttack: expanding,
                effectSession: CreateCardSession("expand",
                    EffectSessionKind.LifeDamageSelection,
                    new EffectSessionCandidateSnapshot("a", null, null),
                    new EffectSessionCandidateSnapshot("b", null, null)),
                attackStep: AttackStep.AdjustingImpactLife));
            Assert.That(fixture.Status.text,
                Does.Contain("Choose 2 more life cards for impact (3)"));

            var reducing = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 0,
                new[] { "reserved-a", "reserved-b" },
                directHitTargetCount: 2, effectiveImpactTargetCount: 1);
            fixture.Presenter.ApplySnapshot(Snapshot(3, Player(0), Player(1),
                UAPhase.Attack, new PlayerId(0), pendingAttack: reducing,
                effectSession: CreateCardSession("reduce",
                    EffectSessionKind.LifeDamageSelection,
                    new EffectSessionCandidateSnapshot("a", null, null)),
                attackStep: AttackStep.AdjustingImpactLife));
            Assert.That(fixture.Status.text, Does.Contain(
                "Choose 1 of the previously selected life cards for impact (1)"));
        }

        [Test]
        public void SpecialTriggerStatusUsesPlayerFacingTargetCopy()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            EffectSessionSnapshot session = CreateCardSession(
                "special-target", EffectSessionKind.SpecialTriggerTarget,
                new EffectSessionCandidateSnapshot(
                    "target", "DEF/TARGET", "Target"));

            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                UAPhase.Main, new PlayerId(0), effectSession: session));

            Assert.That(fixture.Status.text,
                Does.Contain("Choose a special trigger target"));
            Assert.That(fixture.Status.text, Does.Not.Contain("Legacy"));
        }

        [Test]
        public void ReservationOutlinesUseOpaqueBackTokensForEitherSeat()
        {
            PresenterFixture attackerView = CreatePresenterFixture();
            UseProductionBattleCardPrefab(attackerView.Presenter);
            var pending = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 0,
                new[] { "reserved-back" }, directHitTargetCount: 1);
            PlayerStateSnapshot defender = Player(1, life: Zone(
                Card(null, null, "reserved-back", 1, CardZone.Life, 0)));
            PlayerSnapshot snapshot = Snapshot(1, Player(0), defender,
                UAPhase.Attack, new PlayerId(0), pendingAttack: pending,
                attackStep: AttackStep.AwaitingBlockDecision);

            attackerView.Presenter.ApplySnapshot(snapshot);
            Transform opponentBack = FindPresented(attackerView.OpponentLife,
                "reserved-back");
            Assert.That(opponentBack.GetComponent<Outline>(), Is.Null);
            Assert.That(opponentBack.Find("CardBack").GetComponent<Outline>()
                ?.enabled ?? false, Is.True);
            Assert.That(opponentBack.Find("CardBack").gameObject.activeSelf,
                Is.True);
            Assert.That(opponentBack.Find("Image").gameObject.activeSelf,
                Is.False);

            PresenterFixture defenderView = CreatePresenterFixture();
            UseProductionBattleCardPrefab(defenderView.Presenter);
            defenderView.Presenter.ConfigureLocalPlayer(new PlayerId(1));
            defenderView.Presenter.ApplySnapshot(snapshot);
            Transform localBack = FindPresented(defenderView.PlayerLife,
                "reserved-back");
            Assert.That(localBack.Find("CardBack").GetComponent<Outline>()
                ?.enabled ?? false, Is.True);
            Assert.That(localBack.Find("CardBack").gameObject.activeSelf,
                Is.True);
            Assert.That(localBack.Find("Image").gameObject.activeSelf,
                Is.False);
        }

        [Test]
        public void HandDropUsesVisibleDefinitionToEmitCharacterFieldOrEvent()
        {
            GameObject owner = Track(new GameObject("typed-drop-adapter"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(adapter, "localCardTypeResolver",
                new RecordingCardTypeResolver(new Dictionary<string, CardType>
                {
                    ["DEF/CHARACTER"] = CardType.Character,
                    ["DEF/FIELD"] = CardType.Field,
                    ["DEF/EVENT"] = CardType.Event
                }));
            adapter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(
                    Card("character", "DEF/CHARACTER", null, 0,
                        CardZone.Hand, 0),
                    Card("field", "DEF/FIELD", null, 0,
                        CardZone.Hand, 1),
                    Card("event", "DEF/EVENT", null, 0,
                        CardZone.Hand, 2))), Player(1)));

            adapter.ReportDropIntent("instance:character",
                CardZone.FrontLine);
            adapter.ReportDropIntent("instance:field", CardZone.EnergyLine);
            adapter.ReportDropIntent("instance:event", CardZone.FrontLine);

            Assert.That(commands.Select(item => item.CommandType),
                Is.EqualTo(new[]
                {
                    MatchCommandType.PlayCharacter,
                    MatchCommandType.PlayField,
                    MatchCommandType.PlayEvent
                }));
        }

        [Test]
        public void UnknownOrMissingCardTypeResolverFailsClosed()
        {
            GameObject owner = Track(new GameObject("unknown-drop-adapter"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            adapter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(Card("unknown", "DEF/UNKNOWN", null, 0,
                    CardZone.Hand, 0))), Player(1)));

            adapter.ReportDropIntent("instance:unknown", CardZone.FrontLine);
            Assert.That(commands, Is.Empty);
            PropertyInfo statusProperty = typeof(UAInputCommandAdapter)
                .GetProperty("LastRejectionReason");
            Assert.That(statusProperty, Is.Not.Null,
                "Fail-closed drops need a stable user-visible status seam.");
            string missingResolverStatus =
                statusProperty?.GetValue(adapter) as string;

            SetField(adapter, "localCardTypeResolver",
                new RecordingCardTypeResolver(
                    new Dictionary<string, CardType>
                    {
                        ["DEF/UNKNOWN"] = CardType.Unknown
                    }));
            adapter.ReportDropIntent("instance:unknown", CardZone.FrontLine);

            Assert.That(commands, Is.Empty);
            Assert.That(statusProperty?.GetValue(adapter),
                Is.EqualTo(missingResolverStatus).And.Not.Empty);
        }

        [Test]
        public void EffectPresenterShowsCandidatesAndEmitsEveryEffectIntent()
        {
            GameObject owner = Track(new GameObject("effect-presenter"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            GameObject sessionRoot = Track(new GameObject("session-root"));
            GameObject candidateRoot = Track(new GameObject("candidates"));
            Button submitButton = Track(new GameObject("submit")
                .AddComponent<Button>());
            Button cancelButton = Track(new GameObject("cancel")
                .AddComponent<Button>());
            var commands = new List<MatchCommand>();
            var cardView = new RecordingEffectCardView();
            adapter.Configure(commands.Add, 0);
            SetField(presenter, "inputAdapter", adapter);
            SetField(presenter, "sessionRoot", sessionRoot);
            SetField(presenter, "candidateRoot", candidateRoot.transform);
            SetField(presenter, "submitButton", submitButton);
            SetField(presenter, "cancelButton", cancelButton);
            SetField(presenter, "cardSelectionView", cardView);

            var state = new EffectSessionState("effect-session",
                new PlayerId(0), 1, new[] { "candidate-a", "candidate-b" },
                EffectSessionKind.LifeDamageSelection);
            EffectSessionCandidateSnapshot[] candidates = state.CandidateTokens
                .Select((token, index) => new EffectSessionCandidateSnapshot(
                    token, string.Empty, $"Candidate {index}"))
                .ToArray();
            var view = new EffectSessionView(state,
                candidates.Select(item => new EffectSessionCandidateView(
                    item.Token, item.DefinitionId, item.DisplayText)));
            var snapshot = new EffectSessionSnapshot(view, null, candidates);

            presenter.ApplySnapshot(snapshot, new PlayerId(0));
            Assert.That(sessionRoot.activeSelf, Is.False);
            Assert.That(cardView.Request.Candidates,
                Has.Count.EqualTo(candidates.Length));
            cardView.Confirm(new[] { candidates[0].Token });
            presenter.ChooseCards(new[] { candidates[0].Token });
            presenter.OrderCards(candidates.Select(item => item.Token));
            presenter.OrderLifeTriggers(candidates.Select(item => item.Token));
            presenter.ResolveTriggerTarget(candidates[0].Token);
            presenter.ResolveRaidTrigger(candidates[1].Token);

            Assert.That(commands.Select(item => item.CommandType),
                Is.EqualTo(new[]
                {
                    MatchCommandType.SelectLifeCards,
                    MatchCommandType.ChooseCards,
                    MatchCommandType.OrderCards,
                    MatchCommandType.OrderLifeTriggers,
                    MatchCommandType.ResolveTriggerTarget,
                    MatchCommandType.ResolveRaidTrigger
                }));

            commands.Clear();
            var flexible = new EffectSessionState("flexible-session",
                new PlayerId(0), 1, new[] { "one", "two" });
            SetAutoProperty(flexible, "MaximumSelections", 2);
            SetAutoProperty(flexible, "IsOptional", true);
            EffectSessionCandidateSnapshot[] flexibleCandidates =
                flexible.CandidateTokens.Select((token, index) =>
                    new EffectSessionCandidateSnapshot(token, string.Empty,
                        $"Flexible {index}")).ToArray();
            var flexibleView = new EffectSessionView(flexible,
                flexibleCandidates.Select(item =>
                    new EffectSessionCandidateView(item.Token,
                        item.DefinitionId, item.DisplayText)));
            presenter.ApplySnapshot(new EffectSessionSnapshot(flexibleView,
                null, flexibleCandidates), new PlayerId(0));
            Assert.That(commands, Is.Empty,
                "min<max choices wait for explicit confirmation.");
            cardView.Confirm(new[] { flexibleCandidates[0].Token });
            presenter.CancelOptional();
            Assert.That(commands.Select(item => item.CommandType),
                Is.EqualTo(new[]
                {
                    MatchCommandType.ChooseCards,
                    MatchCommandType.CancelOptionalChoice
                }));
        }

        [Test]
        public void PerCardLifeSelectionUsesMandatoryCardPanelAndChooseCards()
        {
            GameObject owner = Track(new GameObject("life-card-presenter"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            var cardView = new RecordingEffectCardView();
            var optionView = new RecordingEffectOptionView();
            adapter.Configure(commands.Add, 0);
            SetField(presenter, "inputAdapter", adapter);
            SetField(presenter, "cardSelectionView", cardView);
            SetField(presenter, "optionSelectionView", optionView);
            EffectSessionSnapshot session = CreateCardSession(
                "life-card-choice", EffectSessionKind.Generic, "card",
                EffectChoiceKind.Cards, false,
                new EffectSessionCandidateSnapshot("life-a", "DEF/A", "Life card"),
                new EffectSessionCandidateSnapshot("life-b", "DEF/B", "Life card"));
            SetAutoProperty(session, "RuleId", UATriggerEngine.LifeCardChoiceRuleId);

            presenter.ApplySnapshot(session, new PlayerId(0));

            Assert.That(cardView.IsOpen, Is.True);
            Assert.That(optionView.IsOpen, Is.False);
            Assert.That(cardView.Request.Title, Is.EqualTo("Choose a life card"));
            Assert.That(cardView.Request.Description,
                Is.EqualTo("Choose 1 card to resolve"));
            Assert.That(cardView.Request.MinimumSelections, Is.EqualTo(1));
            Assert.That(cardView.Request.MaximumSelections, Is.EqualTo(1));
            Assert.That(cardView.Request.AllowCancel, Is.False);
            Assert.That(cardView.Request.ShowSelectionOrder, Is.False);
            cardView.Cancel();
            Assert.That(commands, Is.Empty);
            cardView.Confirm(new[] { "life-b" });

            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<ChooseCardsCommand>());
            Assert.That(((ChooseCardsCommand)commands[0]).EffectSessionId,
                Is.EqualTo(session.Id));
            Assert.That(((ChooseCardsCommand)commands[0]).CandidateTokens,
                Is.EqualTo(new[] { "life-b" }));
            Assert.That(commands.OfType<OrderLifeTriggersCommand>(), Is.Empty);
        }

        [TestCase(UATriggerEngine.LifeCardSidelineRuleId, false, false,
            "Resolve life card", "Confirm")]
        [TestCase(UATriggerEngine.LifeTriggerActivationRuleId, true, false,
            "Trigger effect: cancel skips this card", "Activate trigger")]
        [TestCase(UATriggerEngine.LifeTriggerActivationRuleId, true, true,
            "Trigger effect: cancel skips this card", "Activate trigger")]
        public void PerCardLifeConfirmationUsesOptionPanelAndExpectedCommand(
            string ruleId, bool optional, bool cancel, string title, string action)
        {
            GameObject owner = Track(new GameObject("life-confirm-presenter"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            var cardView = new RecordingEffectCardView();
            var optionView = new RecordingEffectOptionView();
            adapter.Configure(commands.Add, 0);
            SetField(presenter, "inputAdapter", adapter);
            SetField(presenter, "cardSelectionView", cardView);
            SetField(presenter, "optionSelectionView", optionView);
            string token = optional ? "opaque-activate" : "opaque-confirm";
            EffectSessionSnapshot session = CreateCardSession(
                "life-confirm", EffectSessionKind.Generic, "confirm",
                EffectChoiceKind.Option, optional,
                new EffectSessionCandidateSnapshot(token, string.Empty,
                    optional ? "activate" : "confirm"));
            SetAutoProperty(session, "RuleId", ruleId);
            SetAutoProperty(session, "MinimumSelections", 0);

            presenter.ApplySnapshot(session, new PlayerId(0));

            Assert.That(optionView.IsOpen, Is.True);
            Assert.That(cardView.IsOpen, Is.False);
            Assert.That(optionView.Request.Title, Is.EqualTo(title));
            Assert.That(optionView.Request.Options, Has.Count.EqualTo(1));
            Assert.That(optionView.Request.Options[0].Text, Is.EqualTo(action));
            Assert.That(optionView.Request.AllowCancel, Is.EqualTo(optional));
            if (!optional)
            {
                optionView.Cancel();
                Assert.That(commands, Is.Empty);
            }
            if (cancel)
                optionView.Cancel();
            else
                optionView.Choose(token);

            Assert.That(commands, Has.Count.EqualTo(1));
            if (cancel)
            {
                Assert.That(commands[0], Is.TypeOf<CancelOptionalChoiceCommand>());
                Assert.That(((CancelOptionalChoiceCommand)commands[0]).EffectSessionId,
                    Is.EqualTo(session.Id));
            }
            else
            {
                Assert.That(commands[0], Is.TypeOf<ChooseOptionCommand>());
                Assert.That(((ChooseOptionCommand)commands[0]).EffectSessionId,
                    Is.EqualTo(session.Id));
                Assert.That(((ChooseOptionCommand)commands[0]).OptionToken,
                    Is.EqualTo(token));
            }
            Assert.That(commands.OfType<OrderLifeTriggersCommand>(), Is.Empty);
            Assert.That(optionView.InteractionEnabled, Is.False);
        }

        [Test]
        public void LifeTriggerOrderAllowsSelectingARevealedTrigger()
        {
            GameObject owner = Track(new GameObject("trigger-presenter"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            var cardView = new RecordingEffectCardView();
            adapter.Configure(commands.Add, 1);
            SetField(presenter, "inputAdapter", adapter);
            SetField(presenter, "cardSelectionView", cardView);

            var state = new EffectSessionState("trigger-order",
                new PlayerId(1), 0,
                new[] { "draw-trigger", "raid-trigger" },
                EffectSessionKind.LifeTriggerOrder);
            EffectSessionCandidateSnapshot[] candidates = state.CandidateTokens
                .Select((token, index) =>
                    new EffectSessionCandidateSnapshot(token,
                        "DEF/" + index, "Trigger " + index)).ToArray();
            var view = new EffectSessionView(state, candidates.Select(item =>
                new EffectSessionCandidateView(item.Token, item.DefinitionId,
                    item.DisplayText)));

            presenter.ApplySnapshot(new EffectSessionSnapshot(view, null,
                candidates), new PlayerId(1));
            Assert.That(cardView.Request.Title, Is.EqualTo("Trigger Effect"));
            Assert.That(cardView.Request.MinimumSelections, Is.EqualTo(1));
            Assert.That(cardView.Request.MaximumSelections, Is.EqualTo(1));
            Assert.That(cardView.Request.AllowCancel, Is.True);
            cardView.Confirm(new[]
            {
                candidates[1].Token,
                candidates[0].Token
            });
            Assert.That(commands, Is.Empty);
            cardView.Confirm(new[] { candidates[1].Token });

            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<OrderLifeTriggersCommand>());
            Assert.That(((OrderLifeTriggersCommand)commands[0])
                .OrderedCandidateTokens, Is.EqualTo(new[]
                {
                    candidates[1].Token
                }));
        }

        [Test]
        public void CancellingLifeTriggerOrderDeclinesAllTriggers()
        {
            GameObject owner = Track(new GameObject("trigger-presenter"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            var cardView = new RecordingEffectCardView();
            adapter.Configure(commands.Add, 1);
            SetField(presenter, "inputAdapter", adapter);
            SetField(presenter, "cardSelectionView", cardView);

            var state = new EffectSessionState("trigger-order",
                new PlayerId(1), 0, new[] { "draw-trigger", "final-trigger" },
                EffectSessionKind.LifeTriggerOrder);
            EffectSessionCandidateSnapshot[] candidates = state.CandidateTokens
                .Select((token, index) => new EffectSessionCandidateSnapshot(
                    token, "DEF/" + index, "Trigger " + index)).ToArray();
            var view = new EffectSessionView(state, candidates.Select(item =>
                new EffectSessionCandidateView(item.Token,
                    item.DefinitionId, item.DisplayText)));

            presenter.ApplySnapshot(new EffectSessionSnapshot(view, null,
                candidates), new PlayerId(1));
            cardView.Cancel();

            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<OrderLifeTriggersCommand>());
            Assert.That(((OrderLifeTriggersCommand)commands[0])
                .OrderedCandidateTokens, Is.Empty);
        }

        [Test]
        public void RaidTriggerStartsWithThreeWayOptionAndHidesLegacyUi()
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(false, 0);
            Assert.That(ui.OptionView.Request, Is.Not.Null);
            Assert.That(ui.OptionView.Request.Title,
                Is.EqualTo("Choose Raid trigger effect"));
            Assert.That(ui.OptionView.Request.Options.Select(x => x.Text),
                Is.EqualTo(new[]
                {
                    "Raid",
                    "Add to hand",
                    "Skip trigger and move to sideline"
                }));
            Assert.That(ui.OptionView.Request.Options[0].Token,
                Is.EqualTo("raid"));
            Assert.That(ui.CardView.Request, Is.Null);
            Assert.That(ui.SessionRoot.activeSelf, Is.False);
            Assert.That(ui.CandidateRoot.childCount, Is.Zero);
        }

        [Test]
        public void RaidTriggerWithoutEligibleBodyOmitsRaidOption()
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(false, 0);
            ui.Apply(RaidSession("no-body", RaidToken(RaidTriggerChoice.AddToHand),
                RaidToken(RaidTriggerChoice.SendToSideline)));
            Assert.That(ui.OptionView.Request, Is.Not.Null);
            Assert.That(ui.OptionView.Request.Options.Select(x => x.Text),
                Is.EqualTo(new[]
                {
                    "Add to hand",
                    "Skip trigger and move to sideline"
                }));
        }

        [TestCase(false, false, 0)]
        [TestCase(true, false, 0)]
        [TestCase(true, true, 3)]
        [TestCase(true, true, 4)]
        public void RaidWizardSubmitsOnlyTheServerCandidateChosenByItsSteps(
            bool energyBody, bool move, int frontCount)
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(energyBody, frontCount);
            ui.OptionView.Choose("raid");
            Assert.That(ui.CardView.Request, Is.Not.Null);
            Assert.That(ui.CardView.Request.Title,
                Is.EqualTo("Choose Raid base character"));
            Assert.That(ui.CardView.Request.Candidates.Select(x => x.Token),
                Is.EqualTo(new[] { "body" }));
            Assert.That(ui.CardView.Request.Candidates.Single().DefinitionId,
                Is.EqualTo("DEF/BODY"));
            string bodyDisplayText = ui.CardView.Request.Candidates.Single().DisplayText;
            Assert.That(ui.Commands, Is.Empty);
            Assert.That(ui.SessionRoot.activeSelf, Is.False);
            ui.CardView.Confirm(new[] { "body" });
            if (energyBody)
            {
                Assert.That(ui.Commands, Is.Empty);
                Assert.That(ui.OptionView.Request.Title,
                    Is.EqualTo("Choose a position after Raid"));
                Assert.That(ui.OptionView.Request.Options.Select(x => x.Text),
                    Is.EqualTo(new[]
                    {
                        "Stay on the energy line",
                        "Move to the front line"
                    }));
                ui.OptionView.Choose(move ? "move" : "stay");
            }
            if (energyBody && move && frontCount == 4)
            {
                Assert.That(ui.Commands, Is.Empty);
                Assert.That(ui.CardView.Request.Title,
                    Is.EqualTo(
                        "Choose a front line character for the sideline"));
                Assert.That(ui.CardView.Request.Candidates.Select(x => x.DefinitionId),
                    Is.EqualTo(Enumerable.Range(0, 4).Select(i => "DEF/FRONT-" + i)));
                Assert.That(ui.CardView.Request.Candidates.Select(x => x.Token),
                    Is.EqualTo(Enumerable.Range(0, 4).Select(i => "replacement-" + i)));
                Assert.That(ui.CardView.Request.Candidates.Select(x => x.DisplayText),
                    Is.EqualTo(Enumerable.Repeat("Front line", 4)));
                ui.CardView.Confirm(new[] { "replacement-2" });
            }
            Assert.That(bodyDisplayText,
                Is.EqualTo(energyBody ? "Energy line" : "Front line"));
            Assert.That(ui.Commands, Has.Count.EqualTo(1));
            Assert.That(((ResolveRaidTriggerCommand)ui.Commands.Single()).CandidateToken,
                Is.EqualTo(RaidToken(move ? RaidTriggerChoice.PerformRaidMoveToFront
                    : RaidTriggerChoice.PerformRaidStay, "body",
                    move && frontCount == 4 ? "replacement-2" : null)));
            ui.Presenter.SetInteractionEnabled(true);
            ui.Apply(ui.Session);
            ui.CardView.Confirm(new[] { "body" });
            ui.OptionView.Choose(move ? "move" : "stay");
            Assert.That(ui.Commands, Has.Count.EqualTo(1));
        }

        [TestCase("hand", RaidTriggerChoice.AddToHand)]
        [TestCase("sideline", RaidTriggerChoice.SendToSideline)]
        public void RaidRootSubmitsOriginalToken(string option, RaidTriggerChoice choice)
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(false, 0);
            ui.OptionView.Choose(option);
            ui.OptionView.Choose(option);
            Assert.That(ui.Commands, Has.Count.EqualTo(1));
            Assert.That(((ResolveRaidTriggerCommand)ui.Commands.Single()).CandidateToken,
                Is.EqualTo(RaidToken(choice)));
            Assert.That(ui.OptionView.InteractionEnabled, Is.False);
        }

        [Test]
        public void RaidRecoverySnapshotReopensSameSessionAndInvalidatesOldCallback()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter effect = fixture.Presenter.gameObject
                .AddComponent<UAEffectSessionPresenter>();
            var optionView = new RecordingEffectOptionView();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            SetField(effect, "inputAdapter", adapter);
            SetField(effect, "cardSelectionView", new RecordingEffectCardView());
            SetField(effect, "optionSelectionView", optionView);
            EffectSessionSnapshot session = RaidSession("recovery-raid",
                RaidToken(RaidTriggerChoice.AddToHand),
                RaidToken(RaidTriggerChoice.SendToSideline));
            PlayerSnapshot snapshot = Snapshot(1, Player(0), Player(1),
                effectSession: session);

            fixture.Presenter.ApplySnapshot(snapshot);
            Action<string> oldChoose = optionView.ChooseCallback;
            optionView.Choose("hand");
            optionView.Choose("hand");
            Assert.That(commands, Has.Count.EqualTo(1),
                "An ordinary repeated choice must remain blocked.");

            fixture.Presenter.BeginRecovery();
            fixture.Presenter.ApplyRecoverySnapshot(snapshot);

            Assert.That(optionView.OpenCount, Is.EqualTo(2));
            Assert.That(optionView.InteractionEnabled, Is.True);
            oldChoose("sideline");
            Assert.That(commands, Has.Count.EqualTo(1),
                "The callback from before recovery must be invalidated.");
            optionView.Choose("sideline");
            Assert.That(commands, Has.Count.EqualTo(2));
            Assert.That(((ResolveRaidTriggerCommand)commands.Last()).CandidateToken,
                Is.EqualTo(RaidToken(RaidTriggerChoice.SendToSideline)));
        }

        [Test]
        public void RaidWizardKeepsMoveCandidatesGroupedBySelectedBody()
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(true, 4);
            PlayerStateSnapshot player = ui.Board.Players[0];
            CardSnapshot secondBody = Card("body-2", "DEF/BODY-2", null, 0,
                CardZone.EnergyLine, 1);
            ui.Board = Snapshot(1, Player(0,
                    front: player.FrontLine,
                    energy: new ZoneSnapshot(2, new[]
                    {
                        player.EnergyLine.Cards.Single(), secondBody
                    })),
                Player(1));
            string expected = "0" + RaidToken(
                RaidTriggerChoice.PerformRaidMoveToFront,
                "body-2", "replacement-1");
            ui.Apply(RaidSession("two-bodies",
                RaidToken(RaidTriggerChoice.AddToHand),
                RaidToken(RaidTriggerChoice.SendToSideline),
                RaidToken(RaidTriggerChoice.PerformRaidStay, "body"),
                RaidToken(RaidTriggerChoice.PerformRaidMoveToFront,
                    "body", "replacement-0"),
                RaidToken(RaidTriggerChoice.PerformRaidStay, "body-2"),
                expected));

            ui.OptionView.Choose("raid");
            Assert.That(ui.CardView.Request.Candidates.Select(x => x.Token),
                Is.EqualTo(new[] { "body", "body-2" }));
            ui.CardView.Confirm(new[] { "body-2" });
            ui.OptionView.Choose("move");
            Assert.That(ui.CardView.Request.Candidates.Select(x => x.Token),
                Is.EqualTo(new[] { "replacement-1" }));
            ui.CardView.Confirm(new[] { "replacement-1" });

            Assert.That(ui.Commands, Has.Count.EqualTo(1));
            Assert.That(((ResolveRaidTriggerCommand)ui.Commands.Single())
                .CandidateToken, Is.EqualTo(expected));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RaidWizardChangedSessionOrCandidatesRestartsAndRejectsOldCallbacks(bool changeId)
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(true, 4);
            ui.OptionView.Choose("raid");
            Assert.That(ui.CardView.Request, Is.Not.Null);
            Action<IReadOnlyList<string>> oldConfirm = ui.CardView.Confirm;
            int opened = ui.OptionView.OpenCount + ui.CardView.OpenCount;
            ui.Apply(ui.Session);
            Assert.That(ui.OptionView.OpenCount + ui.CardView.OpenCount, Is.EqualTo(opened));
            var next = RaidSession(changeId ? "new-id" : ui.Session.Id,
                RaidToken(RaidTriggerChoice.AddToHand),
                RaidToken(RaidTriggerChoice.SendToSideline));
            ui.Apply(next);
            Assert.That(ui.OptionView.OpenCount, Is.EqualTo(2));
            Assert.That(ui.CardView.CloseCount, Is.GreaterThan(0));
            oldConfirm(new[] { "body" });
            Assert.That(ui.Commands, Is.Empty);
            Assert.That(ui.OptionView.Request.Options.Select(x => x.Token),
                Is.EqualTo(new[] { "hand", "sideline" }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RaidWizardClearOrResetInvalidatesCallbacks(bool reset)
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(true, 4);
            ui.OptionView.Choose("raid");
            Assert.That(ui.CardView.Request, Is.Not.Null);
            Action<IReadOnlyList<string>> oldConfirm = ui.CardView.Confirm;
            if (reset) ui.Presenter.ResetForNewMatch();
            else ui.Apply(null);
            oldConfirm(new[] { "body" });
            ui.OptionView.Choose("hand");
            Assert.That(ui.Commands, Is.Empty);
            Assert.That(ui.SessionRoot.activeSelf, Is.False);
            Assert.That(ui.CandidateRoot.childCount, Is.Zero);
            ui.Apply(ui.Session);
            oldConfirm(new[] { "body" });
            Assert.That(ui.OptionView.OpenCount, Is.EqualTo(2));
            Assert.That(ui.Commands, Is.Empty);
        }

        [Test]
        public void DisabledRaidPresenterClosesPanelsAndWaitsForNewSnapshot()
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(true, 0);
            ui.OptionView.Choose("raid");
            Action<IReadOnlyList<string>> oldConfirm = ui.CardView.Confirm;
            Action<string> oldChoose = ui.OptionView.ChooseCallback;
            int cardCloses = ui.CardView.CloseCount;
            int optionCloses = ui.OptionView.CloseCount;
            int opens = ui.CardView.OpenCount + ui.OptionView.OpenCount;

            ui.Presenter.enabled = false;

            Assert.That(ui.CardView.CloseCount, Is.GreaterThan(cardCloses));
            Assert.That(ui.OptionView.CloseCount, Is.GreaterThan(optionCloses));
            Assert.That(ui.CardView.IsOpen, Is.False);
            Assert.That(ui.OptionView.IsOpen, Is.False);
            Assert.That(GetField<EffectSessionSnapshot>(ui.Presenter,
                "currentSession"), Is.Null);
            Assert.That(GetField<PlayerSnapshot>(ui.Presenter,
                "currentSnapshot"), Is.Null);
            Assert.That(GetField<string>(ui.Presenter,
                "presentedRaidFingerprint"), Is.Null);
            Assert.That(GetField<string>(ui.Presenter,
                "presentedCardFingerprint"), Is.Null);
            Assert.That(GetField<string>(ui.Presenter,
                "presentedOptionFingerprint"), Is.Null);
            Assert.That(GetField<Array>(ui.Presenter, "raidCandidates").Length,
                Is.Zero);
            Assert.That(GetField<string>(ui.Presenter, "selectedRaidBody"),
                Is.Null);
            Assert.That(GetField<bool?>(ui.Presenter, "selectedRaidMove"),
                Is.Null);
            Assert.That(GetField<bool>(ui.Presenter, "awaitingRaidSnapshot"),
                Is.False);

            oldConfirm(new[] { "body" });
            oldChoose("hand");
            ui.Presenter.enabled = true;
            Assert.That(ui.CardView.OpenCount + ui.OptionView.OpenCount,
                Is.EqualTo(opens),
                "Re-enabling waits for the next authoritative snapshot.");
            Assert.That(ui.Commands, Is.Empty);

            ui.Apply(ui.Session);
            ui.OptionView.Choose("hand");
            Assert.That(ui.Commands, Has.Count.EqualTo(1));
        }

        [Test]
        public void DestroyedRaidPresenterClosesPanelsAndInvalidatesCallbacks()
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(true, 0);
            Action<string> oldChoose = ui.OptionView.ChooseCallback;
            int cardCloses = ui.CardView.CloseCount;
            int optionCloses = ui.OptionView.CloseCount;
            int opens = ui.CardView.OpenCount + ui.OptionView.OpenCount;

            UnityEngine.Object.DestroyImmediate(ui.Presenter.gameObject);

            Assert.That(ui.CardView.CloseCount, Is.GreaterThan(cardCloses));
            Assert.That(ui.OptionView.CloseCount, Is.GreaterThan(optionCloses));
            Assert.That(ui.CardView.IsOpen, Is.False);
            Assert.That(ui.OptionView.IsOpen, Is.False);
            oldChoose("hand");
            Assert.That(ui.Commands, Is.Empty);
            Assert.That(ui.CardView.OpenCount + ui.OptionView.OpenCount,
                Is.EqualTo(opens));
        }

        [Test]
        public void Eva085OptionSessionUsesOptionModalAndEmitsChosenToken()
        {
            GameObject owner = Track(new GameObject("eva-085-presenter"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            var optionView = new RecordingEffectOptionView();
            adapter.Configure(commands.Add, 0);
            SetField(presenter, "inputAdapter", adapter);
            SetField(presenter, "optionSelectionView", optionView);
            EffectSessionSnapshot session = CreateCardSession(
                "eva-085-options", EffectSessionKind.Generic, "option",
                EffectChoiceKind.Option, false,
                new EffectSessionCandidateSnapshot("opaque-buff", string.Empty,
                    "buff"),
                new EffectSessionCandidateSnapshot("opaque-move", string.Empty,
                    "move"));
            SetAutoProperty(session, "RuleId", "eva.085.on-play.option");

            presenter.ApplySnapshot(session, new PlayerId(0));

            Assert.That(optionView.Request.Title,
                Is.EqualTo("Choose EVA-1-085 effect"));
            Assert.That(optionView.Request.Options.Select(item => item.Text),
                Is.EqualTo(new[]
                {
                    "Effect 1: Give another character +1000 BP until end of turn.",
                    "Effect 2: Move a character between the front line and energy line."
                }));
            optionView.Choose("opaque-buff");

            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<ChooseOptionCommand>());
            Assert.That(((ChooseOptionCommand)commands[0]).OptionToken,
                Is.EqualTo("opaque-buff"));
            Assert.That(optionView.InteractionEnabled, Is.False);

            presenter.SetInteractionEnabled(true);
            presenter.ApplySnapshot(session, new PlayerId(0));

            Assert.That(optionView.OpenCount, Is.EqualTo(1),
                "An unchanged recovery snapshot must reuse the visible modal.");
            Assert.That(optionView.CloseCount, Is.Zero);
            Assert.That(optionView.InteractionEnabled, Is.True);
            optionView.Choose("opaque-move");
            Assert.That(commands, Has.Count.EqualTo(2));
            Assert.That(((ChooseOptionCommand)commands[1]).OptionToken,
                Is.EqualTo("opaque-move"));
        }

        [TestCase("stay")]
        [TestCase("move")]
        public void NormalRaidPositionPanelOffersBothLinesAndSubmitsOnce(string option)
        {
            GameObject owner = Track(new GameObject("normal-raid-position"));
            UAInputCommandAdapter adapter = owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter presenter = owner.AddComponent<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            var view = new RecordingEffectOptionView();
            adapter.Configure(commands.Add, 0);
            SetField(presenter, "inputAdapter", adapter);
            SetField(presenter, "optionSelectionView", view);
            EffectSessionSnapshot session = CreateCardSession("normal-raid",
                EffectSessionKind.Generic, "position", EffectChoiceKind.Option,
                false, new EffectSessionCandidateSnapshot("opaque-stay", null, "stay"),
                new EffectSessionCandidateSnapshot("opaque-move", null, "move"));
            SetAutoProperty(session, "RuleId", "system.raid.position");

            presenter.ApplySnapshot(session, new PlayerId(0));

            Assert.That(view.Request.Title, Is.EqualTo("Choose a position after Raid"));
            Assert.That(view.Request.Options.Select(item => item.Text),
                Is.EqualTo(new[] { "Stay on the Energy Line", "Move to the Front Line" }));
            Assert.That(view.Request.AllowCancel, Is.False);
            Assert.That(commands, Is.Empty);
            view.Choose("opaque-" + option);
            view.Choose("opaque-" + option);
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(((ChooseOptionCommand)commands.Single()).OptionToken,
                Is.EqualTo("opaque-" + option));
        }

        [Test]
        public void EveryOptionSessionUsesOptionModalWithoutLegacyCandidates()
        {
            GameObject owner = Track(new GameObject("other-option-presenter"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            GameObject candidatesRoot = Track(new GameObject("candidates"));
            GameObject sessionRoot = Track(new GameObject("session-root"));
            var cardView = new RecordingEffectCardView();
            var optionView = new RecordingEffectOptionView();
            cardView.Open(new UAEffectCardSelectionRequest("viewer", "Graveyard",
                0, 0, false, false, Array.Empty<UAEffectCardCandidate>()),
                _ => { }, () => { });
            SetField(presenter, "candidateRoot", candidatesRoot.transform);
            SetField(presenter, "inputAdapter", adapter);
            SetField(presenter, "sessionRoot", sessionRoot);
            SetField(presenter, "cardSelectionView", cardView);
            SetField(presenter, "optionSelectionView", optionView);
            EffectSessionSnapshot session = CreateCardSession(
                "other-options", EffectSessionKind.Generic, "option",
                EffectChoiceKind.Option, false,
                new EffectSessionCandidateSnapshot("front-token", string.Empty,
                    "front"),
                new EffectSessionCandidateSnapshot("energy-token", string.Empty,
                    "energy"));
            SetAutoProperty(session, "RuleId", "eva.105.when-sidelined.line");

            presenter.ApplySnapshot(session, new PlayerId(0));

            Assert.That(optionView.Request, Is.Not.Null);
            Assert.That(optionView.Request.Options.Select(item => item.Text),
                Is.EqualTo(new[] { "Front line", "Energy line" }));
            Assert.That(optionView.Request.Options.Select(item => item.Token),
                Is.EqualTo(new[] { "front-token", "energy-token" }));
            Assert.That(cardView.IsOpen, Is.False,
                "An authoritative option must replace an existing card viewer.");
            Assert.That(optionView.IsOpen, Is.True);
            Assert.That(sessionRoot.activeSelf, Is.False);
            Assert.That(candidatesRoot.transform.childCount, Is.Zero);
            optionView.Choose("front-token");
            Assert.That(((ChooseOptionCommand)commands.Single()).OptionToken,
                Is.EqualTo("front-token"));
        }

        [Test]
        public void CardEffectUsesImageSelectionViewAndSubmitsOnlyOnce()
        {
            GameObject owner = Track(new GameObject("effect-card-view"));
            UAInputCommandAdapter adapter = owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            var view = new RecordingEffectCardView();
            adapter.Configure(commands.Add, 0);
            SetField(presenter, "inputAdapter", adapter);
            SetField(presenter, "cardSelectionView", view);
            EffectSessionSnapshot session = CreateCardSession(
                "eva-084-discard", EffectSessionKind.Generic,
                new EffectSessionCandidateSnapshot("hand-a", "DEF/A", "A"),
                new EffectSessionCandidateSnapshot("hand-b", "DEF/B", "B"));

            presenter.ApplySnapshot(session, new PlayerId(0));
            view.Confirm(new[] { "hand-b" });
            view.Confirm(new[] { "hand-b" });

            Assert.That(view.Request.Candidates.Select(item => item.DefinitionId),
                Is.EqualTo(new[] { "DEF/A", "DEF/B" }));
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(view.InteractionEnabled, Is.False);
            presenter.SetInteractionEnabled(false);
            presenter.SetInteractionEnabled(true);
            view.Confirm(new[] { "hand-b" });
            Assert.That(commands, Has.Count.EqualTo(2),
                "Recovery must allow retrying a still-pending server session.");
            presenter.ApplySnapshot(null, new PlayerId(0));
            Assert.That(view.CloseCount, Is.EqualTo(1));
        }

        [Test]
        public void MatchStatusHumanizesDecisionAttackAndEffectSteps()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                decision: new PendingDecisionSnapshot(DecisionKind.ExtraDraw,
                    new PlayerId(0))));
            Assert.That(fixture.Status.text,
                Is.EqualTo("Main - Player 0 | Extra draw"));

            var attack = new PendingAttackSnapshot(new PlayerId(0),
                new PlayerId(1), "attacker", null, 1);
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
                UAPhase.Attack, pendingAttack: attack,
                attackStep: AttackStep.SelectingBlocker));
            Assert.That(fixture.Status.text,
                Is.EqualTo("Attack phase - Player 0 | Selecting blocker"));

            EffectSessionSnapshot effect = CreateCardSession("status-target",
                EffectSessionKind.Generic, "target", EffectChoiceKind.Cards,
                false, new EffectSessionCandidateSnapshot("target-card",
                    "DEF/TARGET", "Target card"));
            fixture.Presenter.ApplySnapshot(Snapshot(3, Player(0), Player(1),
                effectSession: effect));
            Assert.That(fixture.Status.text,
                Is.EqualTo("Main - Player 0 | Target"));
        }

        [TestCase("target", EffectChoiceKind.Cards, 1, 1,
            "Choose a target", "Choose 1 card(s)", "Confirm")]
        [TestCase("discard", EffectChoiceKind.Cards, 2, 2,
            "Discard cards", "Choose 2 card(s) to move to the sideline",
            "Discard")]
        [TestCase("outside", EffectChoiceKind.Cards, 0, 2,
            "Choose cards from the top of the deck",
            "Choose up to 2 card(s) for the sideline",
            "Confirm")]
        [TestCase("top", EffectChoiceKind.OrderCards, 2, 2,
            "Order cards on top of the deck",
            "Select cards in top-to-bottom order", "Confirm order")]
        [TestCase("add", EffectChoiceKind.Cards, 0, 1,
            "Choose a character to add to your hand",
            "Choose up to 1 card(s) from the top of the deck",
            "Confirm")]
        [TestCase("bottom", EffectChoiceKind.OrderCards, 2, 2,
            "Order cards on the bottom of the deck",
            "Select cards in top-to-bottom order on the bottom of the deck",
            "Confirm bottom order")]
        public void CardEffectSelectionCopyUsesEnglishMatrixForKnownSteps(
            string stepId, EffectChoiceKind choiceKind, int minimumSelections,
            int maximumSelections, string title, string description,
            string confirmText)
        {
            GameObject owner = Track(new GameObject(
                "effect-card-copy-view"));
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var view = new RecordingEffectCardView();
            SetField(presenter, "cardSelectionView", view);
            EffectSessionSnapshot session = CreateCardSession(
                "copy-" + stepId, EffectSessionKind.Generic, stepId,
                choiceKind, false,
                new EffectSessionCandidateSnapshot("card-a", "DEF/A", "A"),
                new EffectSessionCandidateSnapshot("card-b", "DEF/B", "B"));
            SetAutoProperty(session, "MinimumSelections", minimumSelections);
            SetAutoProperty(session, "MaximumSelections", maximumSelections);

            presenter.ApplySnapshot(session, new PlayerId(0));

            Assert.That(view.Request.Title, Is.EqualTo(title));
            Assert.That(view.Request.Description, Is.EqualTo(description));
            Assert.That(view.Request.ConfirmText, Is.EqualTo(confirmText));
            Assert.That(view.Request.CancelText, Is.EqualTo("Cancel"));
        }

        [Test]
        public void SameEffectSessionIdReopensCardViewForNextStep()
        {
            GameObject owner = Track(new GameObject("multi-step-effect-view"));
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var view = new RecordingEffectCardView();
            SetField(presenter, "cardSelectionView", view);
            EffectSessionSnapshot choose = CreateCardSession("same-session",
                EffectSessionKind.Generic, "Choose", EffectChoiceKind.Cards,
                false,
                new EffectSessionCandidateSnapshot("choose-a", "DEF/A", "A"));
            EffectSessionSnapshot order = CreateCardSession("same-session",
                EffectSessionKind.Generic, "Order", EffectChoiceKind.OrderCards,
                false,
                new EffectSessionCandidateSnapshot("order-b", "DEF/B", "B"),
                new EffectSessionCandidateSnapshot("order-c", "DEF/C", "C"));

            presenter.ApplySnapshot(choose, new PlayerId(0));
            presenter.ApplySnapshot(order, new PlayerId(0));

            Assert.That(view.OpenCount, Is.EqualTo(2));
            Assert.That(view.Request.Title, Is.EqualTo("Order"));
            Assert.That(view.Request.ShowSelectionOrder, Is.True);
            Assert.That(view.Request.Candidates.Select(item => item.Token),
                Is.EqualTo(new[] { "order-b", "order-c" }));
        }

        [Test]
        public void NewMatchReopensCardViewWhenSessionIdIsReused()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter effect = fixture.Presenter.gameObject
                .AddComponent<UAEffectSessionPresenter>();
            var view = new RecordingEffectCardView();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            SetField(effect, "cardSelectionView", view);
            SetField(effect, "inputAdapter", adapter);
            EffectSessionSnapshot first = CreateCardSession("reused-session",
                EffectSessionKind.Generic, "legacy", EffectChoiceKind.Cards,
                true,
                new EffectSessionCandidateSnapshot(
                    "same-token", "DEF/FIRST", "First"));
            EffectSessionSnapshot second = CreateCardSession("reused-session",
                EffectSessionKind.Generic, "legacy", EffectChoiceKind.Cards,
                true,
                new EffectSessionCandidateSnapshot(
                    "same-token", "DEF/FIRST", "First"));

            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                effectSession: first, matchId: "match-one"));
            Action<IReadOnlyList<string>> oldConfirm = view.Confirm;
            Action oldCancel = view.Cancel;
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                effectSession: second, matchId: "match-two"));

            Assert.That(view.OpenCount, Is.EqualTo(2));
            Assert.That(view.Request.Candidates.Single().Token,
                Is.EqualTo("same-token"));
            oldConfirm(new[] { "same-token" });
            oldCancel();
            Assert.That(commands, Is.Empty,
                "Callbacks retained from the previous match must be inert.");
            view.Confirm(new[] { "same-token" });
            Assert.That(commands, Has.Count.EqualTo(1));
        }

        [Test]
        public void CardEffectWithDuplicateTokenFailsClosed()
        {
            GameObject owner = Track(new GameObject("invalid-effect-card-view"));
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var view = new RecordingEffectCardView();
            SetField(presenter, "cardSelectionView", view);
            EffectSessionSnapshot invalid = CreateCardSession("invalid",
                EffectSessionKind.Generic,
                new EffectSessionCandidateSnapshot("duplicate", "DEF/A", "A"),
                new EffectSessionCandidateSnapshot("duplicate", "DEF/B", "B"));

            LogAssert.Expect(LogType.Error,
                "Effect session contains a duplicate token.");
            presenter.ApplySnapshot(invalid, new PlayerId(0));

            Assert.That(view.Request, Is.Null);
            Assert.That(view.CloseCount, Is.EqualTo(1));
        }

        [Test]
        public void Eva093DisplayOnlyCandidatesOpenCardViewAndSubmitEligibleToken()
        {
            GameObject owner = Track(new GameObject("eva-093-effect-view"));
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            var view = new RecordingEffectCardView();
            SetField(presenter, "cardSelectionView", view);
            SetField(presenter, "inputAdapter", adapter);
            EffectSessionSnapshot session = CreateCardSession("093",
                EffectSessionKind.Generic, "add", EffectChoiceKind.Cards, true,
                new EffectSessionCandidateSnapshot("", "DEF/OTHER", "Other"),
                new EffectSessionCandidateSnapshot(
                    "eligible-token", "DEF/UNIT", "Unit"));

            presenter.ApplySnapshot(session, new PlayerId(0));

            Assert.That(view.Request, Is.Not.Null);
            Assert.That(view.Request.Candidates.Select(candidate =>
                candidate.Token), Is.EqualTo(new[] { "", "eligible-token" }));
            view.Confirm(new[] { "" });
            Assert.That(commands, Is.Empty);
            view.Confirm(new[] { "eligible-token" });
            Assert.That(commands.OfType<ChooseCardsCommand>().Count(),
                Is.EqualTo(1));
        }

        [Test]
        public void Eva093DisplayOnlyCandidatesRemainDisabledInRealModal()
        {
            Component modal = CreateDefinitionViewer(Track(new GameObject(
                "canvas", typeof(RectTransform))).transform);
            var request = new UAEffectCardSelectionRequest("093", "Choose cards",
                0, 1, true, false, new[]
                {
                    new UAEffectCardCandidate("", "DEF/OTHER", "Other"),
                    new UAEffectCardCandidate(
                        "eligible-token", "DEF/UNIT", "Unit")
                });
            IReadOnlyList<string> submitted = null;

            modal.GetType().GetMethod("OpenAuthoritative").Invoke(modal,
                new object[] { request,
                    new Action<IReadOnlyList<string>>(
                        tokens => submitted = tokens),
                    new Action(() => { }) });

            Type optionType = Type.GetType(
                "UACardSelectionOptionUI, Assembly-CSharp", true);
            Component[] options = modal.GetComponentsInChildren(
                optionType, true);
            Assert.That(options, Has.Length.EqualTo(2));
            Assert.That(options[0].GetComponent<Button>().interactable,
                Is.False);
            modal.GetType().GetMethod("SetAuthoritativeInteractionEnabled")
                .Invoke(modal, new object[] { true });
            Assert.That(options[0].GetComponent<Button>().interactable,
                Is.False);
            modal.GetType().GetMethod("ToggleSelection")
                .Invoke(modal, new object[] { options[0] });
            Assert.That(GetField<TMP_Text>(modal, "selectedCountText").text,
                Is.EqualTo("0 / 1"));
            modal.GetType().GetMethod("ToggleSelection")
                .Invoke(modal, new object[] { options[1] });
            modal.GetType().GetMethod("Confirm", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(modal, null);
            Assert.That(submitted, Is.EqualTo(new[] { "eligible-token" }));
        }

        [Test]
        public void AuthoritativeCardOptionsShowExactFieldLineLabels()
        {
            Component modal = CreateDefinitionViewer(Track(new GameObject(
                "line-label-canvas", typeof(RectTransform))).transform);
            var request = new UAEffectCardSelectionRequest(
                "line-labels", "Choose cards", 1, 1, false, false,
                new[]
                {
                    new UAEffectCardCandidate(
                        "front-token", "DEF/SAME", "Front line"),
                    new UAEffectCardCandidate(
                        "energy-token", "DEF/SAME", "Energy line"),
                    new UAEffectCardCandidate(
                        "hand-token", "DEF/SAME", string.Empty)
                });

            modal.GetType().GetMethod("OpenAuthoritative").Invoke(modal,
                new object[]
                {
                    request,
                    new Action<IReadOnlyList<string>>(_ => { }),
                    new Action(() => { })
                });

            Type optionType = Type.GetType(
                "UACardSelectionOptionUI, Assembly-CSharp", true);
            Component[] options = modal.GetComponentsInChildren(
                optionType, true);
            Assert.That(options, Has.Length.EqualTo(3));
            TMP_Text front = options[0].transform.Find("ZoneLabel")
                ?.GetComponent<TMP_Text>();
            TMP_Text energy = options[1].transform.Find("ZoneLabel")
                ?.GetComponent<TMP_Text>();
            TMP_Text hand = options[2].transform.Find("ZoneLabel")
                ?.GetComponent<TMP_Text>();
            Assert.That(front, Is.Not.Null);
            Assert.That(front.text, Is.EqualTo("Front line"));
            Assert.That(front.gameObject.activeSelf, Is.True);
            Assert.That(front.enableWordWrapping, Is.False);
            Assert.That(front.raycastTarget, Is.False);
            Assert.That(energy, Is.Not.Null);
            Assert.That(energy.text, Is.EqualTo("Energy line"));
            Assert.That(energy.gameObject.activeSelf, Is.True);
            Assert.That(hand, Is.Not.Null);
            Assert.That(hand.text, Is.Empty);
            Assert.That(hand.gameObject.activeSelf, Is.False);
        }

#if UNITY_EDITOR
        [Test]
        public void AuthoritativeSelectionReplacesViewerAndWaitsForServerClose()
        {
            Type databaseType = Type.GetType(
                "UACardDatabase, Assembly-CSharp");
            if (databaseType.GetProperty("Instance",
                    BindingFlags.Static | BindingFlags.Public)
                .GetValue(null) == null)
            {
                Track(new GameObject("card-database"))
                    .AddComponent(databaseType);
            }
            Type modalType = Type.GetType(
                "UACardSelectionModalUI, Assembly-CSharp");
            Type optionType = Type.GetType(
                "UACardSelectionOptionUI, Assembly-CSharp");
            Type adapterType = Type.GetType(
                "UAAuthoritativeSelectionViewAdapter, Assembly-CSharp");
            GameObject root = Track(new GameObject("modal",
                typeof(RectTransform), typeof(CanvasGroup)));
            Component modal = root.AddComponent(modalType);
            SetField(modal, "canvasGroup", root.GetComponent<CanvasGroup>());
            SetField(modal, "titleText", TmpChild(root, "Title"));
            SetField(modal, "descriptionText", TmpChild(root, "Description"));
            SetField(modal, "selectedCountText", TmpChild(root, "Count"));
            SetField(modal, "cardGridContent", Child(root, "Cards"));
            Button cancel = ButtonChild(root, "Cancel");
            Button confirm = ButtonChild(root, "Confirm");
            SetField(modal, "cancelButton", cancel);
            SetField(modal, "confirmButton", confirm);
            SetField(modal, "confirmButtonText", TmpChild(confirm.gameObject,
                "ConfirmText"));
            SetField(modal, "cancelButtonText", TmpChild(cancel.gameObject,
                "CancelText"));
            modalType.GetMethod("Awake", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(modal, null);
            GameObject optionObject = Track(new GameObject("OptionPrefab",
                typeof(RectTransform), typeof(Image), typeof(Button)));
            Component optionPrefab = optionObject.AddComponent(optionType);
            SetField(optionPrefab, "cardImage",
                optionObject.GetComponent<Image>());
            SetField(optionPrefab, "button",
                optionObject.GetComponent<Button>());
            Sprite sleeve = AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/Resources/UA-Cards/sleeve/" +
                "Screenshot 2026-06-08 155226.png");
            Assert.That(sleeve, Is.Not.Null);
            SetField(optionPrefab, "unresolvedCardBack", sleeve);
            SetField(modal, "optionPrefab", optionPrefab);
            Component adapter = root.AddComponent(adapterType);
            SetField(adapter, "modalUI", modal);
            var view = (IUAEffectCardSelectionView)adapter;

            modalType.GetMethod("OpenDefinitionViewer").Invoke(modal,
                new object[] { "Player:graveyard", "Player Graveyard",
                    Array.Empty<string>() });
            IReadOnlyList<string> confirmedTokens = null;
            bool cancelled = false;
            var request = new UAEffectCardSelectionRequest("session",
                "Discard cards",
                1, 1, false, false, new[]
                {
                    new UAEffectCardCandidate(
                        "token", "DEF/MISSING", "Missing"),
                    new UAEffectCardCandidate(
                        "hidden-token", null, "Hidden")
                },
                description: "Choose 1 card(s) to move to the sideline",
                confirmText: "Discard",
                cancelText: "Cancel");
            view.Open(request, tokens => confirmedTokens = tokens,
                () => cancelled = true);

            Assert.That(modalType.GetProperty("CurrentViewerKey")
                .GetValue(modal), Is.Null,
                "Forced selection must replace the ordinary viewer.");
            cancel.onClick.Invoke();
            Assert.That(root.activeSelf, Is.True,
                "Mandatory selection cannot be dismissed through Cancel.");
            Assert.That(cancelled, Is.False,
                "Cancel must not submit the mandatory request's callback.");
            Assert.That(confirmedTokens, Is.Null);
            Assert.That(GetField<TMP_Text>(modal, "titleText").text,
                Is.EqualTo("Discard cards"));
            Assert.That(GetField<TMP_Text>(modal, "descriptionText").text,
                Is.EqualTo("Choose 1 card(s) to move to the sideline"));
            Assert.That(GetField<TMP_Text>(modal, "confirmButtonText").text,
                Is.EqualTo("Discard"));
            Assert.That(GetField<TMP_Text>(modal, "cancelButtonText").text,
                Is.EqualTo("Cancel"));
            Component[] options = modal.GetComponentsInChildren(optionType, true);
            Assert.That(options, Has.Length.EqualTo(2));
            foreach (Component option in options)
            {
                TMP_Text fallback = option.transform.Find("MissingArtLabel")
                    .GetComponent<TMP_Text>();
                Assert.That(fallback.gameObject.activeSelf, Is.False);
                Assert.That(fallback.text, Is.Empty);
                Assert.That(GetField<Image>(option, "cardImage").sprite,
                    Is.SameAs(sleeve));
            }
            options[1].GetComponent<Button>().onClick.Invoke();
            modalType.GetMethod("Confirm", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(modal, null);
            Assert.That(confirmedTokens, Is.EqualTo(new[] { "hidden-token" }));
            view.SetInteractionEnabled(false);
            Assert.That(confirm.interactable, Is.False);
            Assert.That(root.activeSelf, Is.True,
                "The modal waits for a server snapshot instead of closing locally.");
            view.Close();
            Assert.That(root.activeSelf, Is.False);
        }
#endif

        [TestCase("Player:graveyard")]
        [TestCase("Player:removed")]
        [TestCase("Opponent:graveyard")]
        [TestCase("Opponent:removed")]
        [TestCase("field:under-cards")]
        public void SharedSelectionViewerCloseStaysUsableWhenInputIsBlocked(
            string viewerKey)
        {
            Component modal = CreateDefinitionViewer(Track(new GameObject(
                "shared-viewer-canvas", typeof(RectTransform))).transform);
            Type modalType = modal.GetType();
            modalType.GetMethod("Awake", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(modal, null);
            var cards = new[]
            {
                new UAPublicZoneCardView("instance", "DEF/CARD", true)
            };

            modalType.GetMethod("OpenDefinitionSelectionViewer").Invoke(modal,
                new object[]
                {
                    viewerKey,
                    "Viewer",
                    cards,
                    new Action<string>(_ => { })
                });
            modalType.GetMethod("SetAuthoritativeInteractionEnabled").Invoke(
                modal, new object[] { false });

            Button close = GetField<Button>(modal, "cancelButton");
            Assert.That(close.interactable, Is.True,
                "Viewer dismissal is local and must not be command-gated.");
            close.onClick.Invoke();
            Assert.That(modal.gameObject.activeSelf, Is.False);
            Assert.That(modalType.GetProperty("CurrentViewerKey").GetValue(modal),
                Is.Null);
        }

        [Test]
        public void SelectionModalButtonsStaySingleLineAndSizeToTheirLabels()
        {
            Type modalType = Type.GetType(
                "UACardSelectionModalUI, Assembly-CSharp", true);
            GameObject root = Track(new GameObject("selection-modal",
                typeof(RectTransform), typeof(CanvasGroup)));
            Component modal = root.AddComponent(modalType);
            SetField(modal, "canvasGroup", root.GetComponent<CanvasGroup>());
            SetField(modal, "cardGridContent", Child(root, "Cards"));
            GameObject footer = Track(new GameObject("Footer",
                typeof(RectTransform), typeof(HorizontalLayoutGroup)));
            footer.transform.SetParent(root.transform, false);
            HorizontalLayoutGroup group =
                footer.GetComponent<HorizontalLayoutGroup>();
            group.spacing = 12f;
            Button cancel = ButtonChild(footer, "Cancel");
            Button confirm = ButtonChild(footer, "Confirm");
            LayoutElement cancelLayout =
                cancel.gameObject.AddComponent<LayoutElement>();
            LayoutElement confirmLayout =
                confirm.gameObject.AddComponent<LayoutElement>();
            TMP_Text cancelLabel = TmpChild(cancel.gameObject, "CancelText");
            TMP_Text confirmLabel =
                TmpChild(confirm.gameObject, "ConfirmText");
            SetField(modal, "cancelButton", cancel);
            SetField(modal, "confirmButton", confirm);
            SetField(modal, "cancelButtonText", cancelLabel);
            SetField(modal, "confirmButtonText", confirmLabel);

            var request = new UAEffectCardSelectionRequest(
                "layout", "Order cards", 0, 0, true, true,
                Array.Empty<UAEffectCardCandidate>(),
                confirmText: "Confirm bottom order", cancelText: "Cancel");
            modalType.GetMethod("OpenAuthoritative").Invoke(modal,
                new object[]
                {
                    request,
                    new Action<IReadOnlyList<string>>(_ => { }),
                    new Action(() => { })
                });

            Assert.That(confirmLabel.enableWordWrapping, Is.False);
            Assert.That(cancelLabel.enableWordWrapping, Is.False);
            Assert.That(confirmLayout.preferredWidth,
                Is.EqualTo(Mathf.Max(160f,
                    confirmLabel.preferredWidth + 32f)).Within(0.01f));
            Assert.That(cancelLayout.preferredWidth,
                Is.EqualTo(Mathf.Max(160f,
                    cancelLabel.preferredWidth + 32f)).Within(0.01f));
            Assert.That(confirmLayout.preferredWidth,
                Is.GreaterThanOrEqualTo(160f));
            Assert.That(cancelLayout.preferredWidth,
                Is.GreaterThanOrEqualTo(160f));
            Assert.That(group.spacing, Is.EqualTo(12f));
        }

        [Test]
        public void Eva093AuthoritativeSelectionOpensAboveLaterUiSiblings()
        {
            GameObject canvas = Track(new GameObject("canvas",
                typeof(RectTransform)));
            Component modal = CreateDefinitionViewer(canvas.transform);
            GameObject overlay = Track(new GameObject("later-overlay",
                typeof(RectTransform)));
            overlay.transform.SetParent(canvas.transform, false);
            var request = new UAEffectCardSelectionRequest(
                "eva-093-search", "EVA 093 Search", 0, 1, true, false,
                new[]
                {
                    new UAEffectCardCandidate(
                        "opaque-card", "DEF/EVA-093-TARGET", "Target")
                });

            modal.GetType().GetMethod("OpenAuthoritative").Invoke(modal,
                new object[]
                {
                    request,
                    new Action<IReadOnlyList<string>>(_ => { }),
                    new Action(() => { })
                });

            CanvasGroup canvasGroup = modal.GetComponent<CanvasGroup>();
            Assert.That(modal.transform.GetSiblingIndex(),
                Is.EqualTo(canvas.transform.childCount - 1));
            Assert.That(modal.gameObject.activeSelf, Is.True);
            Assert.That(canvasGroup.alpha, Is.EqualTo(1f));
            Assert.That(canvasGroup.blocksRaycasts, Is.True);
        }

        [Test]
        public void SnapshotHudUsesConfiguredSeatFitsLargeHandsAndRejectsStaleUpdates()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(1));
            UABattleHud hud = fixture.Presenter.gameObject.AddComponent<UABattleHud>();
            hud.localSummary = Track(new GameObject("local-hud", typeof(RectTransform), typeof(TextMeshProUGUI))).GetComponent<TMP_Text>();
            hud.opponentSummary = Track(new GameObject("opponent-hud", typeof(RectTransform), typeof(TextMeshProUGUI))).GetComponent<TMP_Text>();
            hud.opponentEnergy = Track(new GameObject("opponent-energy", typeof(RectTransform), typeof(TextMeshProUGUI))).GetComponent<TMP_Text>();
            hud.logText = Track(new GameObject("phase-log", typeof(RectTransform), typeof(TextMeshProUGUI))).GetComponent<TMP_Text>();
            hud.handRoot = Track(new GameObject("hand-layout", typeof(RectTransform), typeof(HorizontalLayoutGroup))).GetComponent<RectTransform>();
            hud.handRoot.sizeDelta = new Vector2(1060, 140);
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0, hand: new ZoneSnapshot(2, Array.Empty<CardSnapshot>()), generatedEnergyTotal: 6),
                Player(1, hand: new ZoneSnapshot(14, Array.Empty<CardSnapshot>()), generatedEnergyTotal: 4), active: new PlayerId(1)));
            Assert.That(hud.localSummary.text, Does.Contain("Hand  14"));
            Assert.That(hud.opponentSummary.text, Does.Contain("Hand  2"));
            Assert.That(hud.opponentEnergy.text, Is.EqualTo("Energy: 6"));
            Assert.That(fixture.LocalEnergy.text, Is.EqualTo("Energy: 4"));
            Assert.That(hud.handRoot.GetComponent<HorizontalLayoutGroup>().spacing, Is.LessThan(0));
            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            Assert.That(hud.localSummary.text, Does.Contain("Hand  14"));
            fixture.Presenter.ApplySnapshot(Snapshot(3, Player(0), Player(1), phase: UAPhase.End, matchId: "new-hud-match"));
            Assert.That(hud.logText.text, Does.Contain("End"));
            Assert.That(hud.logText.text, Does.Not.Contain("Main"));
        }

        [Test]
        public void CountOnlyPublicZonesKeepCountsWithoutCreatingCardPreviews()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            SetField(fixture.Presenter, "showPublicZonePreviews", false);
            var local = new RecordingZonePanel();
            var opponent = new RecordingZonePanel();
            SetField(fixture.Presenter, "localZonePanel", local);
            SetField(fixture.Presenter, "opponentZonePanel", opponent);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, outside: Zone(Card("local-g", "DEF/LG", null, 0, CardZone.Outside, 0)),
                    removed: Zone(Card("local-r", "DEF/LR", null, 0, CardZone.Removed, 0))),
                Player(1, outside: Zone(Card("enemy-g", "DEF/EG", null, 1, CardZone.Outside, 0)),
                    removed: Zone(Card("enemy-r", "DEF/ER", null, 1, CardZone.Removed, 0)))));
            foreach (Transform area in new[] { fixture.PlayerOutside, fixture.PlayerRemoved, fixture.OpponentOutside, fixture.OpponentRemoved })
                Assert.That(ActivePreviewCount(area), Is.Zero);
            Assert.That(local.Last.GraveyardCount, Is.EqualTo(1));
            Assert.That(opponent.Last.RemovedCount, Is.EqualTo(1));
            Assert.That(opponent.Last.GraveyardDefinitionIds, Is.EqualTo(new[] { "DEF/EG" }));
        }

        [Test]
        public void PhaseHistoryKeepsEarlierEntriesAndResetsForNewMatch()
        {
            var hud = Track(new GameObject("history-hud")).AddComponent<UABattleHud>();
            hud.logText = Track(new GameObject("phase-history", typeof(RectTransform), typeof(TextMeshProUGUI))).GetComponent<TMP_Text>();
            foreach (UAPhase phase in new[] { UAPhase.Start, UAPhase.Draw, UAPhase.Move, UAPhase.Main, UAPhase.Attack, UAPhase.End })
                hud.Apply(Snapshot(1, Player(0), Player(1), phase: phase), 0);
            Assert.That(hud.logText.text, Does.Contain("Start"));
            Assert.That(hud.logText.text, Does.Contain("End"));
            hud.Apply(Snapshot(2, Player(0), Player(1), phase: UAPhase.Main, matchId: "next-history-match"), 0);
            Assert.That(hud.logText.text, Does.Not.Contain("Start"));
        }

        [UnityTest]
        public IEnumerator SceneHistoryScrollbarScrollsOverflowWithoutBattleCommands()
        {
            yield return LoadBattleScene();
            UABattleHud hud = UnityEngine.Object.FindFirstObjectByType<UABattleHud>();
            ScrollRect scroll = hud.logText.GetComponentInParent<ScrollRect>();
            var commands = new List<MatchCommand>();
            UnityEngine.Object.FindFirstObjectByType<UAInputCommandAdapter>().Configure(commands.Add, 0);
            hud.logText.text = string.Join("\n\n", Enumerable.Range(1, 16).Select(index => $"Turn {index:00} · Your turn · Main"));
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)scroll.transform);
            yield return null;
            Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
            scroll.verticalScrollbar.value = 0;
            yield return null;
            Assert.That(scroll.content.anchoredPosition.y, Is.GreaterThan(0));
            Assert.That(scroll.verticalNormalizedPosition, Is.EqualTo(0).Within(.01));
            Assert.That(commands, Is.Empty);
        }

        [Test]
        public void SnapshotProjectsBothPlayersPublicZoneCountsAndDefinitions()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var localPanel = new RecordingZonePanel();
            var opponentPanel = new RecordingZonePanel();
            SetField(fixture.Presenter, "localZonePanel", localPanel);
            SetField(fixture.Presenter, "opponentZonePanel", opponentPanel);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, deck: new ZoneSnapshot(31,
                        Array.Empty<CardSnapshot>()),
                    outside: new ZoneSnapshot(4, new[] { Card("local-g",
                        "DEF/LG", null, 0, CardZone.Outside, 0) }),
                    removed: new ZoneSnapshot(3, new[] { Card("local-r",
                        "DEF/LR", null, 0, CardZone.Removed, 0) })),
                Player(1, deck: new ZoneSnapshot(27,
                        Array.Empty<CardSnapshot>()),
                    outside: new ZoneSnapshot(6, new[] { Card("opponent-g",
                        "DEF/OG", null, 1, CardZone.Outside, 0) }),
                    removed: new ZoneSnapshot(5, new[] { Card("opponent-r",
                        "DEF/OR", null, 1, CardZone.Removed, 0) }))));

            Assert.That(localPanel.Last.DeckCount, Is.EqualTo(31));
            Assert.That(localPanel.Last.GraveyardCount, Is.EqualTo(4));
            Assert.That(localPanel.Last.RemovedCount, Is.EqualTo(3));
            Assert.That(localPanel.Last.GraveyardDefinitionIds,
                Is.EqualTo(new[] { "DEF/LG" }));
            Assert.That(opponentPanel.Last.DeckCount, Is.EqualTo(27));
            Assert.That(opponentPanel.Last.GraveyardCount, Is.EqualTo(6));
            Assert.That(opponentPanel.Last.RemovedCount, Is.EqualTo(5));
            Assert.That(opponentPanel.Last.RemovedDefinitionIds,
                Is.EqualTo(new[] { "DEF/OR" }));
        }

        [Test]
        public void SnapshotProjectsOwnerOnlyActivatableGraveyardItems()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var localPanel = new RecordingZonePanel();
            var opponentPanel = new RecordingZonePanel();
            SetField(fixture.Presenter, "localZonePanel", localPanel);
            SetField(fixture.Presenter, "opponentZonePanel", opponentPanel);
            CardSnapshot local = Card("local-main", "DEF/LOCAL", null, 0,
                CardZone.Outside, 0);
            CardSnapshot opponent = Card("opponent-main", "DEF/OPPONENT",
                null, 1, CardZone.Outside, 0);

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, outside: Zone(local)),
                Player(1, outside: Zone(opponent)),
                activatableMain: new[] { local.InstanceId }));

            PropertyInfo cardsProperty = typeof(UAPublicZonePanelView)
                .GetProperty("GraveyardCards");
            Assert.That(cardsProperty, Is.Not.Null);
            object localItem = ((IEnumerable)cardsProperty
                    .GetValue(localPanel.Last)).Cast<object>().Single();
            object opponentItem = ((IEnumerable)cardsProperty
                    .GetValue(opponentPanel.Last)).Cast<object>().Single();
            Assert.That(localItem.GetType().GetProperty("InstanceId")
                ?.GetValue(localItem), Is.EqualTo(local.InstanceId));
            Assert.That(localItem.GetType().GetProperty("DefinitionId")
                ?.GetValue(localItem), Is.EqualTo(local.DefinitionId));
            Assert.That(localItem.GetType().GetProperty("CanActivate")
                ?.GetValue(localItem), Is.EqualTo(true));
            Assert.That(opponentItem.GetType().GetProperty("CanActivate")
                ?.GetValue(opponentItem), Is.EqualTo(false));
        }

        [UnityTest]
        public IEnumerator LocalSidelineCloseSurvivesOpponentDecisionRefresh()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            GameObject canvas = Track(new GameObject("local-decision-canvas",
                typeof(RectTransform)));
            Component modal = CreateDefinitionViewer(canvas.transform);
            modal.GetType().GetMethod("Awake", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(modal, null);
            Component panel = CreateZonePanel("Player", modal,
                out Button graveyard, out _);
            SetField(fixture.Presenter, "localZonePanel",
                (IUAAuthoritativeZonePanelView)panel);
            CardSnapshot before = Card("local-before", "DEF/LOCAL-BEFORE",
                null, 0, CardZone.Outside, 0);

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, outside: Zone(before)), Player(1), UAPhase.Draw,
                new PlayerId(1), decision: new PendingDecisionSnapshot(
                    DecisionKind.ExtraDraw, new PlayerId(1))));
            graveyard.onClick.Invoke();

            Assert.That(modal.gameObject.activeSelf, Is.True);
            Assert.That(modal.GetType().GetProperty("CurrentViewerKey")
                .GetValue(modal), Is.EqualTo("Player:graveyard"));
            Assert.That(ViewerDefinitionIds(modal),
                Is.EqualTo(new[] { "DEF/LOCAL-BEFORE" }));

            CardSnapshot after = Card("local-after", "DEF/LOCAL-AFTER",
                null, 0, CardZone.Outside, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, outside: Zone(after)), Player(1), UAPhase.Main,
                new PlayerId(0),
                activatableMain: new[] { after.InstanceId }));
            yield return null;

            Assert.That(modal.gameObject.activeSelf, Is.True);
            Assert.That(modal.GetType().GetProperty("CurrentViewerKey")
                .GetValue(modal), Is.EqualTo("Player:graveyard"));
            Assert.That(ViewerDefinitionIds(modal),
                Is.EqualTo(new[] { "DEF/LOCAL-AFTER" }));
            Button close = GetField<Button>(modal, "cancelButton");
            Assert.That(close.interactable, Is.True);
            close.onClick.Invoke();
            Assert.That(modal.gameObject.activeSelf, Is.False);
            Assert.That(modal.GetType().GetProperty("CurrentViewerKey")
                .GetValue(modal), Is.Null);

            fixture.Presenter.ApplySnapshot(Snapshot(3,
                Player(0, outside: Zone(after)), Player(1), UAPhase.Main,
                new PlayerId(0),
                activatableMain: new[] { after.InstanceId }));
            yield return null;
            Assert.That(modal.gameObject.activeSelf, Is.False,
                "A dismissed viewer must not reopen on a later snapshot.");
        }

        [UnityTest]
        public IEnumerator OpponentSidelineCloseSurvivesApDrawDecisionRefresh()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            GameObject canvas = Track(new GameObject("opponent-ap-draw-canvas",
                typeof(RectTransform)));
            Component modal = CreateDefinitionViewer(canvas.transform);
            modal.GetType().GetMethod("Awake", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(modal, null);
            Type adapterType = Type.GetType(
                "UAAuthoritativeSelectionViewAdapter, Assembly-CSharp", true);
            Component selectionAdapter = modal.gameObject.AddComponent(
                adapterType);
            SetField(selectionAdapter, "modalUI", modal);
            UAEffectSessionPresenter effectPresenter = fixture.Presenter
                .gameObject.AddComponent<UAEffectSessionPresenter>();
            SetField(effectPresenter, "cardSelectionView", selectionAdapter);
            SetField(effectPresenter, "sessionRoot", modal.gameObject);
            SetField(effectPresenter, "submitButton",
                GetField<Button>(modal, "confirmButton"));
            SetField(effectPresenter, "cancelButton",
                GetField<Button>(modal, "cancelButton"));
            SetField(fixture.Presenter, "effectSessionPresenter",
                effectPresenter);
            Component panel = CreateZonePanel("Opponent", modal,
                out Button graveyard, out _);
            SetField(fixture.Presenter, "opponentZonePanel",
                (IUAAuthoritativeZonePanelView)panel);
            CardSnapshot before = Card("before", "DEF/BEFORE", null, 1,
                CardZone.Outside, 0);

            fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0),
                Player(1, outside: Zone(before)), UAPhase.Draw,
                new PlayerId(1), decision: new PendingDecisionSnapshot(
                    DecisionKind.ExtraDraw, new PlayerId(1))));
            graveyard.onClick.Invoke();

            Assert.That(modal.gameObject.activeSelf, Is.True);
            Assert.That(ViewerDefinitionIds(modal),
                Is.EqualTo(new[] { "DEF/BEFORE" }));

            CardSnapshot after = Card("after", "DEF/AFTER", null, 1,
                CardZone.Outside, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(2, Player(0),
                Player(1, outside: Zone(after)), UAPhase.Move,
                new PlayerId(1)));
            effectPresenter.SetInteractionEnabled(true);
            yield return null;

            Assert.That(modal.gameObject.activeSelf, Is.True);
            Assert.That(modal.GetType().GetProperty("CurrentViewerKey")
                .GetValue(modal), Is.EqualTo("Opponent:graveyard"));
            Assert.That(ViewerDefinitionIds(modal),
                Is.EqualTo(new[] { "DEF/AFTER" }));
            Button close = GetField<Button>(modal, "cancelButton");
            Assert.That(close.interactable, Is.True);
            close.onClick.Invoke();
            Assert.That(modal.gameObject.activeSelf, Is.False);
            Assert.That(modal.GetType().GetProperty("CurrentViewerKey")
                .GetValue(modal), Is.Null);
        }

        [UnityTest]
        public IEnumerator OpponentRemoveAreaCloseSurvivesRemoteEffectResolution()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(1));
            GameObject canvas = Track(new GameObject("opponent-effect-canvas",
                typeof(RectTransform)));
            Component modal = CreateDefinitionViewer(canvas.transform);
            modal.GetType().GetMethod("Awake", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(modal, null);
            Type adapterType = Type.GetType(
                "UAAuthoritativeSelectionViewAdapter, Assembly-CSharp", true);
            Component selectionAdapter = modal.gameObject.AddComponent(
                adapterType);
            SetField(selectionAdapter, "modalUI", modal);
            UAEffectSessionPresenter effectPresenter = fixture.Presenter
                .gameObject.AddComponent<UAEffectSessionPresenter>();
            SetField(effectPresenter, "cardSelectionView", selectionAdapter);
            SetField(fixture.Presenter, "effectSessionPresenter",
                effectPresenter);
            Component panel = CreateZonePanel("Opponent", modal,
                out _, out Button removed);
            SetField(fixture.Presenter, "opponentZonePanel",
                (IUAAuthoritativeZonePanelView)panel);
            CardSnapshot before = Card("removed-before", "DEF/REMOVED-BEFORE",
                null, 0, CardZone.Removed, 0);
            EffectSessionSnapshot effect = CreateCardSession("remote-effect",
                EffectSessionKind.Generic, new EffectSessionCandidateSnapshot(
                    "remote-token", "DEF/TARGET", "Target"));

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, removed: Zone(before)), Player(1), UAPhase.Main,
                new PlayerId(0), effectSession: effect));
            removed.onClick.Invoke();
            effectPresenter.SetInteractionEnabled(false);

            Assert.That(ViewerDefinitionIds(modal),
                Is.EqualTo(new[] { "DEF/REMOVED-BEFORE" }));
            Button close = GetField<Button>(modal, "cancelButton");
            Assert.That(close.interactable, Is.True);

            CardSnapshot after = Card("removed-after", "DEF/REMOVED-AFTER",
                null, 0, CardZone.Removed, 0);
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, removed: Zone(after)), Player(1), UAPhase.Main,
                new PlayerId(0)));
            yield return null;

            Assert.That(modal.gameObject.activeSelf, Is.True);
            Assert.That(modal.GetType().GetProperty("CurrentViewerKey")
                .GetValue(modal), Is.EqualTo("Opponent:removed"));
            Assert.That(ViewerDefinitionIds(modal),
                Is.EqualTo(new[] { "DEF/REMOVED-AFTER" }));
            Assert.That(close.interactable, Is.True);
            close.onClick.Invoke();
            Assert.That(modal.gameObject.activeSelf, Is.False);
            Assert.That(modal.GetType().GetProperty("CurrentViewerKey")
                .GetValue(modal), Is.Null);
        }

        [UnityTest]
        public IEnumerator ActivatableGraveyardUsesGoldSelectionAndConfirmCommand()
        {
            GameObject canvas = Track(new GameObject("sideline-canvas",
                typeof(RectTransform)));
            Component modal = CreateDefinitionViewer(canvas.transform);
            GameObject panelObject = Track(new GameObject("sideline-panel"));
            Type panelType = Type.GetType(
                "UAAuthoritativeZonePanelUI, Assembly-CSharp", true);
            Component panel = panelObject.AddComponent(panelType);
            UAInputCommandAdapter adapter = panelObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            Button graveyard = ButtonChild(panelObject, "Graveyard");
            SetField(panel, "panelKey", "Player");
            SetField(panel, "modalUI", modal);
            SetField(panel, "graveyardButton", graveyard);
            SetField(panel, "inputAdapter", adapter);
            panelType.GetMethod("Awake", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(panel, null);
            var first = new UAPublicZonePanelView(0, 3, 0, new[]
            {
                new UAPublicZoneCardView("view-a", "DEF/A", false),
                new UAPublicZoneCardView("activate", "DEF/ACTIVE", true),
                new UAPublicZoneCardView("view-b", "DEF/B", false)
            }, Array.Empty<string>());

            ((IUAAuthoritativeZonePanelView)panel).Apply(first);

            Outline outline = graveyard.targetGraphic.GetComponent<Outline>();
            Assert.That(outline, Is.Not.Null);
            Assert.That(outline.enabled, Is.True);
            Assert.That(outline.effectColor,
                Is.EqualTo((Color)new Color32(255, 196, 64, 255)));
            graveyard.onClick.Invoke();
            Type optionType = Type.GetType(
                "UACardSelectionOptionUI, Assembly-CSharp", true);
            Component[] options = modal.GetComponentsInChildren(optionType,
                true).Cast<Component>().ToArray();
            Assert.That(options, Has.Length.EqualTo(3));
            Assert.That(optionType.GetProperty("AuthoritativeToken")
                .GetValue(options[0]), Is.EqualTo("activate"));
            Assert.That(options[0].GetComponent<Button>().interactable,
                Is.True);
            Assert.That(options.Skip(1).All(option =>
                !option.GetComponent<Button>().interactable), Is.True);

            options[0].GetComponent<Button>().onClick.Invoke();
            Assert.That(commands, Is.Empty);
            modal.GetType().GetMethod("Confirm", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(modal, null);
            Assert.That(commands.OfType<ActivateMainCommand>()
                .Select(command => command.SourceInstanceId),
                Is.EqualTo(new[] { "activate" }));

            ((IUAAuthoritativeZonePanelView)panel).Apply(
                new UAPublicZonePanelView(0, 3, 0, new[]
                {
                    new UAPublicZoneCardView("view-a", "DEF/A", false),
                    new UAPublicZoneCardView("activate", "DEF/ACTIVE", false),
                    new UAPublicZoneCardView("view-b", "DEF/B", false)
                }, Array.Empty<string>()));
            yield return null;

            Assert.That(outline.enabled, Is.False);
            options = modal.GetComponentsInChildren(optionType, true)
                .Cast<Component>().ToArray();
            Assert.That(options, Has.Length.EqualTo(3));
            Assert.That(options.All(option =>
                !option.GetComponent<Button>().interactable), Is.True);
            Assert.That(GetField<Button>(modal, "confirmButton")
                .gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator OpenGraveyardRefreshesActionabilityBeforeConfirmation()
        {
            GameObject canvas = Track(new GameObject("live-sideline-canvas",
                typeof(RectTransform)));
            Component modal = CreateDefinitionViewer(canvas.transform);
            modal.GetType().GetMethod("Awake", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(modal, null);
            GameObject panelObject = Track(new GameObject("live-sideline-panel"));
            Type panelType = Type.GetType(
                "UAAuthoritativeZonePanelUI, Assembly-CSharp", true);
            Component panel = panelObject.AddComponent(panelType);
            UAInputCommandAdapter adapter = panelObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            Button graveyard = ButtonChild(panelObject, "Graveyard");
            SetField(panel, "panelKey", "Player");
            SetField(panel, "modalUI", modal);
            SetField(panel, "graveyardButton", graveyard);
            SetField(panel, "inputAdapter", adapter);
            panelType.GetMethod("Awake", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(panel, null);
            IUAAuthoritativeZonePanelView view =
                (IUAAuthoritativeZonePanelView)panel;
            view.Apply(new UAPublicZonePanelView(0, 3, 0, new[]
            {
                new UAPublicZoneCardView("a", "DEF/A", false),
                new UAPublicZoneCardView("b", "DEF/B", true),
                new UAPublicZoneCardView("c", "DEF/C", false)
            }, Array.Empty<string>()));
            graveyard.onClick.Invoke();
            Type optionType = Type.GetType(
                "UACardSelectionOptionUI, Assembly-CSharp", true);
            Component[] options = modal.GetComponentsInChildren(optionType,
                true).Cast<Component>().ToArray();
            Assert.That(optionType.GetProperty("AuthoritativeToken")
                .GetValue(options[0]), Is.EqualTo("b"));
            Assert.That(options[0].GetComponent<Button>().interactable,
                Is.True);

            view.Apply(new UAPublicZonePanelView(0, 3, 0, new[]
            {
                new UAPublicZoneCardView("a", "DEF/A", true),
                new UAPublicZoneCardView("b", "DEF/B", false),
                new UAPublicZoneCardView("c", "DEF/C", false)
            }, Array.Empty<string>()));
            yield return null;

            Outline outline = graveyard.targetGraphic.GetComponent<Outline>();
            options = modal.GetComponentsInChildren(optionType, true)
                .Cast<Component>().ToArray();
            Assert.That(modal.GetType().GetProperty("CurrentViewerKey")
                .GetValue(modal), Is.EqualTo("Player:graveyard"));
            Assert.That(outline.enabled, Is.True);
            Assert.That(options, Has.Length.EqualTo(3));
            Assert.That(optionType.GetProperty("AuthoritativeToken")
                .GetValue(options[0]), Is.EqualTo("a"));
            Assert.That(options[0].GetComponent<Button>().interactable,
                Is.True);
            Assert.That(options.Skip(1).All(option =>
                !option.GetComponent<Button>().interactable), Is.True);
            Assert.That(GetField<Button>(modal, "confirmButton").interactable,
                Is.False);
            Assert.That(commands, Is.Empty);

            view.Apply(new UAPublicZonePanelView(0, 3, 0, new[]
            {
                new UAPublicZoneCardView("a", "DEF/A", false),
                new UAPublicZoneCardView("b", "DEF/B", false),
                new UAPublicZoneCardView("c", "DEF/C", false)
            }, Array.Empty<string>()));
            yield return null;

            options = modal.GetComponentsInChildren(optionType, true)
                .Cast<Component>().ToArray();
            Assert.That(outline.enabled, Is.False);
            Assert.That(options.All(option =>
                !option.GetComponent<Button>().interactable), Is.True);
            Assert.That(GetField<Button>(modal, "confirmButton")
                .gameObject.activeSelf, Is.False);
            Assert.That(commands, Is.Empty);

            view.Apply(new UAPublicZonePanelView(0, 3, 0, new[]
            {
                new UAPublicZoneCardView("a", "DEF/A", false),
                new UAPublicZoneCardView("b", "DEF/B", false),
                new UAPublicZoneCardView("c", "DEF/C", true)
            }, Array.Empty<string>()));
            yield return null;

            options = modal.GetComponentsInChildren(optionType, true)
                .Cast<Component>().ToArray();
            Assert.That(outline.enabled, Is.True);
            Assert.That(optionType.GetProperty("AuthoritativeToken")
                .GetValue(options[0]), Is.EqualTo("c"));
            Assert.That(options[0].GetComponent<Button>().interactable,
                Is.True);
            options[0].GetComponent<Button>().onClick.Invoke();
            Assert.That(GetField<Button>(modal, "confirmButton").interactable,
                Is.True);
            modal.GetType().GetMethod("Confirm", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(modal, null);
            Assert.That(commands.OfType<ActivateMainCommand>()
                .Select(command => command.SourceInstanceId),
                Is.EqualTo(new[] { "c" }));

            GetField<Button>(modal, "cancelButton").onClick.Invoke();
            Assert.That(modal.gameObject.activeSelf, Is.False);
            Assert.That(modal.GetType().GetProperty("CurrentViewerKey")
                .GetValue(modal), Is.Null);

            view.Apply(new UAPublicZonePanelView(0, 3, 0, new[]
            {
                new UAPublicZoneCardView("a", "DEF/A", true),
                new UAPublicZoneCardView("b", "DEF/B", false),
                new UAPublicZoneCardView("c", "DEF/C", false)
            }, Array.Empty<string>()));
            yield return null;

            Assert.That(modal.gameObject.activeSelf, Is.False,
                "A later snapshot must not reopen a dismissed viewer.");
            Assert.That(modal.GetType().GetProperty("CurrentViewerKey")
                .GetValue(modal), Is.Null);
        }

        [Test]
        public void Eva084PostDrawHandSelectsOneImageCandidateThenUpdatesGraveyard()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter effect = fixture.Presenter.gameObject
                .AddComponent<UAEffectSessionPresenter>();
            var selectionView = new RecordingEffectCardView();
            var localZonePanel = new RecordingZonePanel();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            SetField(fixture.Presenter, "localZonePanel", localZonePanel);
            SetField(effect, "inputAdapter", adapter);
            SetField(effect, "cardSelectionView", selectionView);

            CardSnapshot[] postDrawHand = Enumerable.Range(0, 7)
                .Select(index => Card("hand-" + index, "DEF/HAND-" + index,
                    null, 0, CardZone.Hand, index)).ToArray();
            EffectSessionCandidateSnapshot[] candidates = postDrawHand
                .Select(card => new EffectSessionCandidateSnapshot(
                    "token:" + card.InstanceId, card.DefinitionId,
                    card.DefinitionId)).ToArray();
            EffectSessionSnapshot session = CreateCardSession(
                "eva.084.on-play.discard", EffectSessionKind.Generic,
                candidates);

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(postDrawHand)), Player(1),
                effectSession: session));

            Assert.That(selectionView.Request.Candidates,
                Has.Count.EqualTo(7));
            Assert.That(selectionView.Request.Candidates.All(candidate =>
                !string.IsNullOrWhiteSpace(candidate.DefinitionId)), Is.True);
            UAEffectCardCandidate discarded =
                selectionView.Request.Candidates[3];
            selectionView.Confirm(new[] { discarded.Token });
            Assert.That(commands.OfType<ChooseCardsCommand>().Count(),
                Is.EqualTo(1));

            CardSnapshot discardedCard = postDrawHand[3];
            CardSnapshot[] remaining = postDrawHand
                .Where(card => card.InstanceId != discardedCard.InstanceId)
                .ToArray();
            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, hand: Zone(remaining), outside: Zone(Card(
                    discardedCard.InstanceId, discardedCard.DefinitionId,
                    null, 0, CardZone.Outside, 0))), Player(1)));

            Assert.That(selectionView.CloseCount, Is.EqualTo(1));
            Assert.That(localZonePanel.Last.GraveyardDefinitionIds,
                Does.Contain(discardedCard.DefinitionId));
        }

        [Test]
        public void CardSelectionViewPreservesPointerChoiceOrder()
        {
            GameObject owner = Track(new GameObject("effect-presenter"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var commands = new List<MatchCommand>();
            var cardView = new RecordingEffectCardView();
            adapter.Configure(commands.Add, 0);
            SetField(presenter, "inputAdapter", adapter);
            SetField(presenter, "cardSelectionView", cardView);

            string[] tokens = { "first", "second", "third" };
            var state = new EffectSessionState("ordered", new PlayerId(0),
                tokens.Length, tokens);
            SetAutoProperty(state, "ChoiceKind", EffectChoiceKind.OrderCards);
            EffectSessionCandidateSnapshot[] candidates = tokens.Select(token =>
                new EffectSessionCandidateSnapshot(token, string.Empty,
                    token)).ToArray();
            var view = new EffectSessionView(state, candidates.Select(item =>
                new EffectSessionCandidateView(item.Token, item.DefinitionId,
                    item.DisplayText)));
            presenter.ApplySnapshot(new EffectSessionSnapshot(view, null,
                candidates), new PlayerId(0));

            string[] selected = new[] { 2, 0, 1 }
                .Select(index => cardView.Request.Candidates[index].Token)
                .ToArray();
            cardView.Confirm(selected);

            Assert.That(commands, Has.Count.EqualTo(1));
            var command = commands[0] as OrderCardsCommand;
            Assert.That(command, Is.Not.Null);
            Assert.That(command.CandidateTokens,
                Is.EqualTo(new[] { "third", "first", "second" }));
        }

        [Test]
        public void OrderedSelectionKeepsCandidateVisualsUntilNextSnapshot()
        {
            GameObject owner = Track(new GameObject(
                "ordered-selection-animation-source"));
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var cardView = new RecordingEffectCardAnimationView(
                Track(new GameObject("selection-animation-root")).transform,
                token => Track(new GameObject("visual-" + token)));
            SetField(presenter, "cardSelectionView", cardView);
            EffectSessionSnapshot session = CreateCardSession(
                "ordered-animation", EffectSessionKind.Generic, "bottom",
                EffectChoiceKind.OrderCards, false,
                new EffectSessionCandidateSnapshot("token-a", "DEF/A", "A"),
                new EffectSessionCandidateSnapshot("token-b", "DEF/B", "B"));

            presenter.ApplySnapshot(session, new PlayerId(0));
            cardView.Confirm(new[] { "token-b", "token-a" });

            IReadOnlyList<UAReturnToDeckSelectionVisual> captured =
                presenter.CaptureReturnToDeckSelectionVisuals();
            Assert.That(captured.Select(item => item.CandidateIndex),
                Is.EqualTo(new[] { 0, 1 }));
            Assert.That(captured.Select(item => item.PresentationKey),
                Is.EqualTo(new[]
                {
                    "return-selection:ordered-animation:0",
                    "return-selection:ordered-animation:1"
                }));
            Assert.That(captured.Select(item => item.Visual),
                Is.EqualTo(new[]
                {
                    cardView.Visuals["token-a"],
                    cardView.Visuals["token-b"]
                }));
            Assert.That(cardView.InteractionEnabled, Is.False);

            presenter.ApplySnapshot(null, new PlayerId(0));

            Assert.That(presenter.CaptureReturnToDeckSelectionVisuals(),
                Is.Empty);
        }

        [Test]
        public void CancelledAndUnsupportedSelectionsExposeNoAnimationVisuals()
        {
            GameObject owner = Track(new GameObject(
                "cancelled-selection-animation-source"));
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            var cardView = new RecordingEffectCardAnimationView(
                Track(new GameObject("cancel-animation-root")).transform,
                token => Track(new GameObject("cancel-visual-" + token)));
            SetField(presenter, "cardSelectionView", cardView);
            EffectSessionSnapshot session = CreateCardSession(
                "cancelled-animation", EffectSessionKind.Generic, "bottom",
                EffectChoiceKind.OrderCards, true,
                new EffectSessionCandidateSnapshot("token-a", "DEF/A", "A"));

            presenter.ApplySnapshot(session, new PlayerId(0));
            cardView.Cancel();

            Assert.That(presenter.CaptureReturnToDeckSelectionVisuals(),
                Is.Empty);

            SetField(presenter, "cardSelectionView",
                new RecordingEffectCardView());
            presenter.SetInteractionEnabled(true);
            presenter.ApplySnapshot(session, new PlayerId(0));
            Assert.That(presenter.CaptureReturnToDeckSelectionVisuals(),
                Is.Empty);
        }

        [Test]
        public void RaidWizardNeverExposesOrderAnimationVisuals()
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(true, 1);

            ui.OptionView.Choose("raid");
            ui.CardView.Confirm(new[] { "body" });

            Assert.That(ui.Presenter.CaptureReturnToDeckSelectionVisuals(),
                Is.Empty);
        }

        [Test]
        public void ReadOnlyInspectorOpensDefinitionsWithoutCommandCapability()
        {
            IUAReadOnlyCardInspector inspector = CreateReadOnlyInspector(
                out Component viewer);
            inspector.OpenDefinitions("Player:graveyard", "Player Graveyard",
                new[] { "UA01BT-001", "UA01BT-002" });

            Assert.That(inspector.IsOpen, Is.True);
            Assert.That(inspector.ViewerKey, Is.EqualTo("Player:graveyard"));
            Assert.That(viewer.GetComponentsInChildren<Button>(true)
                .Where(button => button.gameObject.activeSelf &&
                    button.interactable)
                .Select(button => button.name),
                Is.EquivalentTo(new[] { "Cancel" }));
            Assert.That(inspector.GetType().GetMethods(
                    BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.DeclaredOnly).Select(method => method.Name),
                Is.EquivalentTo(new[]
                {
                    "OpenDefinitions", "OpenUnderCards", "ShowDetail", "Close",
                    "get_IsOpen", "get_ViewerKey"
                }));
            Assert.That(viewer.GetComponent(
                Type.GetType("UAAuthoritativeSelectionViewAdapter, Assembly-CSharp",
                    true)), Is.Null);
        }

        [Test]
        public void OpeningReadOnlyInspectorPreservesPendingSelection()
        {
            Component pending = CreateDefinitionViewer(Track(new GameObject(
                "pending-canvas", typeof(RectTransform))).transform);
            var request = new UAEffectCardSelectionRequest("session", "Choose",
                1, 2, true, true, new[]
                {
                    new UAEffectCardCandidate("candidate-a", "DEF/A", "A"),
                    new UAEffectCardCandidate("candidate-b", "DEF/B", "B")
                });
            Action<IReadOnlyList<string>> confirm = _ => { };
            Action cancel = () => { };
            pending.GetType().GetMethod("OpenAuthoritative").Invoke(pending,
                new object[] { request, confirm, cancel });
            Type optionType = Type.GetType(
                "UACardSelectionOptionUI, Assembly-CSharp", true);
            Component[] options = pending.GetComponentsInChildren(optionType,
                true);
            Component first = options[0];
            pending.GetType().GetMethod("ToggleSelection").Invoke(pending,
                new object[] { first });
            pending.GetType().GetMethod("ToggleSelection").Invoke(pending,
                new object[] { options[1] });
            string countBefore = GetField<TMP_Text>(pending,
                "selectedCountText").text;
            object selection = GetField<object>(pending, "selectedOptions");
            IEnumerable selected = (IEnumerable)selection.GetType()
                .GetProperty("Items").GetValue(selection);
            string[] tokensBefore = selected.Cast<Component>()
                .Select(option => (string)option.GetType()
                    .GetProperty("AuthoritativeToken").GetValue(option))
                .ToArray();

            IUAReadOnlyCardInspector inspector = CreateReadOnlyInspector(
                out Component dedicated);
            inspector.OpenDefinitions("Player:graveyard", "Player Graveyard",
                new[] { "UA01BT-001" });
            inspector.Close();

            Assert.That(dedicated, Is.Not.SameAs(pending));
            Assert.That(GetField<TMP_Text>(pending, "selectedCountText").text,
                Is.EqualTo(countBefore));
            Assert.That(GetField<object>(pending, "authoritativeRequest"),
                Is.SameAs(request));
            Assert.That(selected.Cast<Component>().Select(option =>
                (string)option.GetType().GetProperty("AuthoritativeToken")
                    .GetValue(option)), Is.EqualTo(tokensBefore));
            Assert.That(GetField<object>(pending, "authoritativeConfirm"),
                Is.SameAs(confirm));
            Assert.That(GetField<object>(pending, "authoritativeCancel"),
                Is.SameAs(cancel));
            Assert.That(pending.GetType().GetProperty("CurrentViewerKey")
                .GetValue(pending), Is.Null);
            Assert.That(pending.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void ReadOnlyInspectorKeepsUnknownUnderCardFaceDown()
        {
            IUAReadOnlyCardInspector inspector = CreateReadOnlyInspector(
                out Component viewer);
            inspector.OpenUnderCards("under:1", "Under Cards", new[]
            {
                new UAUnderCardViewerItem("SECRET", true)
            });

            Type optionType = Type.GetType(
                "UACardSelectionOptionUI, Assembly-CSharp", true);
            Component option = viewer.GetComponentsInChildren(optionType, true)
                .Single();
            Sprite back = GetField<Sprite>(GetField<Component>(viewer,
                "optionPrefab"), "unresolvedCardBack");
            Assert.That(GetField<Image>(option, "cardImage").sprite,
                Is.SameAs(back));
            Assert.That(option.GetComponent<Button>().interactable, Is.False);
        }

        [Test]
        public void ReadOnlyInspectorDetailsAndCloseHaveNoSelectionCallbacks()
        {
            RecordingReadOnlyDetailPresenter details = Track(new GameObject(
                "detail-provider")).AddComponent<RecordingReadOnlyDetailPresenter>();
            IUAReadOnlyCardInspector inspector = CreateReadOnlyInspector(
                out Component viewer, details);
            inspector.OpenDefinitions("Player:removed", "Removed",
                new[] { "UA01BT-001" });
            inspector.ShowDetail("UA01BT-001");
            inspector.ShowDetail(" ");
            inspector.Close();
            inspector.Close();

            Assert.That(details.Requests, Is.EqualTo(new[] { "UA01BT-001" }));
            Assert.That(inspector.IsOpen, Is.False);
            Assert.That(inspector.ViewerKey, Is.Null);
            Assert.That(GetField<object>(viewer, "authoritativeConfirm"),
                Is.Null);
            Assert.That(GetField<object>(viewer, "authoritativeCancel"),
                Is.Null);
        }

        [Test]
        public void AuthoritativeAdapterForwardsSelectionAnimationSource()
        {
            Type modalType = Type.GetType(
                "UACardSelectionModalUI, Assembly-CSharp", true);
            Type optionType = Type.GetType(
                "UACardSelectionOptionUI, Assembly-CSharp", true);
            Type adapterType = Type.GetType(
                "UAAuthoritativeSelectionViewAdapter, Assembly-CSharp", true);
            GameObject root = Track(new GameObject("animation-modal",
                typeof(RectTransform), typeof(CanvasGroup)));
            Component modal = root.AddComponent(modalType);
            Transform cards = Child(root, "Cards");
            SetField(modal, "canvasGroup", root.GetComponent<CanvasGroup>());
            SetField(modal, "cardGridContent", cards);
            GameObject optionObject = Track(new GameObject(
                "AnimationOptionPrefab", typeof(RectTransform), typeof(Image),
                typeof(Button)));
            Component optionPrefab = optionObject.AddComponent(optionType);
            SetField(optionPrefab, "cardImage",
                optionObject.GetComponent<Image>());
            SetField(optionPrefab, "button", optionObject.GetComponent<Button>());
            SetField(modal, "optionPrefab", optionPrefab);
            Component adapter = root.AddComponent(adapterType);
            SetField(adapter, "modalUI", modal);
            var view = (IUAEffectCardSelectionView)adapter;
            var source = (IUAEffectCardSelectionAnimationSource)adapter;
            view.Open(new UAEffectCardSelectionRequest(
                    "adapter-animation", "Order", 1, 1, false, true,
                    new[]
                    {
                        new UAEffectCardCandidate(
                            "authoritative-token", null, "Hidden"),
                        new UAEffectCardCandidate(
                            string.Empty, null, "Display only")
                    }),
                _ => { }, () => { });

            Assert.That(source.AnimationRoot, Is.SameAs(cards));
            Assert.That(source.TryGetCandidateVisual(
                "authoritative-token", out GameObject visual), Is.True);
            Assert.That(visual, Is.SameAs(cards.GetChild(0).gameObject));
            Assert.That(source.TryGetCandidateVisual(
                "missing-token", out GameObject missing), Is.False);
            Assert.That(missing, Is.Null);
            Assert.That(source.TryGetCandidateVisual(
                string.Empty, out GameObject tokenless), Is.False);
            Assert.That(tokenless, Is.Null);

            view.SetInteractionEnabled(false);
            Assert.That(source.TryGetCandidateVisual(
                "authoritative-token", out GameObject retained), Is.True);
            Assert.That(retained, Is.SameAs(visual));
        }

        [Test]
        public void HandLimitSessionEmitsDedicatedResolveCommand()
        {
            GameObject owner = Track(new GameObject("hand-limit-presenter"));
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            GameObject candidatesRoot = Track(new GameObject("candidates"));
            var commands = new List<MatchCommand>();
            var cardView = new RecordingEffectCardView();
            adapter.Configure(commands.Add, 0);
            SetField(presenter, "inputAdapter", adapter);
            SetField(presenter, "candidateRoot", candidatesRoot.transform);
            SetField(presenter, "cardSelectionView", cardView);

            var state = new EffectSessionState("hand-limit", new PlayerId(0),
                1, new[] { "discard-instance" }, EffectSessionKind.HandLimit);
            var candidates = new[]
            {
                new EffectSessionCandidateSnapshot(state.CandidateTokens[0],
                    "DEF/DISCARD", "Discard")
            };
            var view = new EffectSessionView(state, candidates.Select(item =>
                new EffectSessionCandidateView(item.Token, item.DefinitionId,
                    item.DisplayText)));

            presenter.ApplySnapshot(new EffectSessionSnapshot(view, null,
                candidates), new PlayerId(0));
            cardView.Confirm(new[] { candidates[0].Token });

            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<ResolveHandLimitCommand>());
        }

        [Test]
        public void RealPrefabNamesAndLayerCardsAreReconciled()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            var details = new RecordingDetailPresenter();
            SetField(fixture.Presenter, "cardDetailPresenter", details);
            GameObject prefab = Track(new GameObject("LegacyCardPrefab"));
            GameObject image = new GameObject("Image", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image));
            image.transform.SetParent(prefab.transform);
            GameObject cardBack = new GameObject("CardBack");
            cardBack.transform.SetParent(prefab.transform);
            SetField(fixture.Presenter, "cardPrefab", prefab);
            CardSnapshot card = Card("host", "DEF/HOST", null, 0,
                CardZone.FrontLine, 0, CardOrientation.Active,
                new[] { Layer("raid", "DEF/RAID", null, 0) },
                new[] { Layer(null, null, "hidden-layer", 0) });

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(card)), Player(1)));

            Transform host = FindPresented(fixture.PlayerFront, "host");
            Assert.That(host.Find("Image").gameObject.activeSelf, Is.True);
            Assert.That(host.Find("CardBack").gameObject.activeSelf, Is.False);
            Assert.That(host.Find("Front"), Is.Null,
                "The presenter must use the actual prefab face hierarchy.");
            Transform raid = host.Find("RaidLayers/raid");
            Transform attachment = host.Find("Attachments/hidden-layer");
            Assert.That(raid.Find("Image"), Is.Not.Null);
            Assert.That(attachment.Find("CardBack").gameObject.activeSelf,
                Is.True);
            ExecuteEvents.Execute(raid.gameObject,
                new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
            ExecuteEvents.Execute(attachment.gameObject,
                new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
            Assert.That(details.Requests, Is.EqualTo(new[] { "DEF/RAID" }),
                "Only a public layer may expose hover details.");

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(card)), Player(1)));
            Assert.That(host.Find("RaidLayers/raid"), Is.SameAs(raid),
                "Raid layers must reconcile by their safe visual key.");
            Assert.That(host.Find("Attachments/hidden-layer"),
                Is.SameAs(attachment),
                "Face-down attachments must reconcile by back token.");
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(false, true)]
        public void Eva094AttachmentStaysFaceDownDespiteKnownIdentity(
            bool identityVisible, bool identityRemembered)
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UseActionMenuCardPrefab(fixture.Presenter);
            const string reiDefinition = "UA44BT/EVA-1-069C";
            var details = new RecordingDetailPresenter();
            SetField(fixture.Presenter, "cardDetailPresenter", details);
            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, outside: Zone(Card("rei", reiDefinition, null,
                    0, CardZone.Outside, 0))), Player(1),
                revealedIdentities: identityRemembered
                    ? new[] { new RevealedIdentitySnapshot(new PlayerId(0),
                        "rei-back", reiDefinition, RevealAudience.AllPlayers,
                        RevealLifetime.CurrentRevision, 1) }
                    : Array.Empty<RevealedIdentitySnapshot>()));
            CardSnapshot shinji = Card("shinji", "UA44BT/EVA-1-074U", null,
                0, CardZone.FrontLine, 0,
                raid: new[] { Layer("raid-body", "DEF/RAID-BODY", null, 0) },
                attachments: new[] { identityVisible
                    ? Layer("rei", reiDefinition, null, 0)
                    : Layer(null, null, "rei-back", 0) });

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(shinji)), Player(1)));

            Transform host = FindPresented(fixture.PlayerFront, "shinji");
            Transform attachment = host.Find("Attachments").GetChild(0);
            Assert.That(attachment.Find("Front").gameObject.activeSelf,
                Is.False, "A face-down attachment must not show Rei's front.");
            Assert.That(attachment.Find("Back").gameObject.activeSelf, Is.True);
            Assert.That(host.Find("RaidLayers/raid-body/Front")
                .gameObject.activeSelf, Is.True,
                "A public RAID body must retain its face-up presentation.");
            Assert.That(attachment.parent.GetSiblingIndex(),
                Is.LessThan(host.Find("Front").GetSiblingIndex()));
            ExecuteEvents.Execute(attachment.gameObject,
                new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
            Assert.That(details.Requests, Is.Empty,
                "Hovering a face-down attachment must not reveal its front.");
        }

        [Test]
        public void RaidBodyAndFaceDownAttachmentsFullyOverlapTopCardForBothViews()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            GameObject prefab = Track(new GameObject("LayerGeometryPrefab"));
            new GameObject("Image").transform.SetParent(prefab.transform);
            new GameObject("CardBack").transform.SetParent(prefab.transform);
            SetField(fixture.Presenter, "cardPrefab", prefab);

            CardSnapshot localHost = Card("local-host", "DEF/LOCAL", null, 0,
                CardZone.FrontLine, 0, CardOrientation.Rested,
                new[]
                {
                    Layer("local-base", "DEF/LOCAL-BASE", null, 0),
                    Layer("local-middle", "DEF/LOCAL-MIDDLE", null, 0),
                    Layer("local-top", "DEF/LOCAL-TOP", null, 0)
                },
                new[]
                {
                    Layer(null, null, "local-attachment-a", 0),
                    Layer(null, null, "local-attachment-b", 0)
                });
            CardSnapshot opponentHost = Card("opponent-host", "DEF/OPPONENT",
                null, 1, CardZone.FrontLine, 0, CardOrientation.Rested,
                new[]
                {
                    Layer("opponent-base", "DEF/OPPONENT-BASE", null, 1),
                    Layer("opponent-middle", "DEF/OPPONENT-MIDDLE", null, 1),
                    Layer("opponent-top", "DEF/OPPONENT-TOP", null, 1)
                },
                new[]
                {
                    Layer(null, null, "opponent-attachment-a", 1),
                    Layer(null, null, "opponent-attachment-b", 1)
                });

            fixture.Presenter.ApplySnapshot(Snapshot(1,
                Player(0, front: Zone(localHost)),
                Player(1, front: Zone(opponentHost))));

            Transform localHostVisual = FindPresented(fixture.PlayerFront,
                "local-host");
            Transform localBase = localHostVisual.Find("RaidLayers/local-base");
            Assert.That(localHostVisual.localRotation.eulerAngles.z,
                Is.EqualTo(90f).Within(0.1f));
            Assert.That(localBase.rotation.eulerAngles.z,
                Is.EqualTo(0f).Within(0.1f));
            Assert.That(localHostVisual.Find("RaidLayers").Cast<Transform>()
                    .Concat(localHostVisual.Find("Attachments")
                        .Cast<Transform>())
                    .Select(layer => layer.localPosition),
                Is.All.EqualTo(Vector3.zero));
            Assert.That(localBase.parent.GetSiblingIndex(),
                Is.LessThan(localHostVisual.Find("Image").GetSiblingIndex()));

            Transform opponentHostVisual = FindPresented(fixture.OpponentFront,
                "opponent-host");
            Transform opponentBase = opponentHostVisual.Find(
                "RaidLayers/opponent-base");
            Assert.That(opponentBase.rotation.eulerAngles.z,
                Is.EqualTo(0f).Within(0.1f));
            Assert.That(opponentHostVisual.Find("RaidLayers").Cast<Transform>()
                    .Concat(opponentHostVisual.Find("Attachments")
                        .Cast<Transform>())
                    .Select(layer => layer.localPosition),
                Is.All.EqualTo(Vector3.zero));
        }

        [Test]
        public void LegacyCardAndSlotExposeIntentWithoutMovingVisuals()
        {
            GameObject adapterObject = Track(new GameObject("adapter"));
            UAInputCommandAdapter adapter =
                adapterObject.AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(adapter, "localCardTypeResolver",
                new RecordingCardTypeResolver(
                    new Dictionary<string, CardType>
                    {
                        ["DEF/HAND"] = CardType.Character
                    }));
            adapter.ApplySnapshot(Snapshot(1,
                Player(0, hand: Zone(Card("hand-card", "DEF/HAND", null, 0,
                    CardZone.Hand, 0))), Player(1)));

            Type cardType = Type.GetType("UABattleCardUI, Assembly-CSharp");
            Type slotType = Type.GetType("UAFieldSlot, Assembly-CSharp");
            Type managerType = Type.GetType("UABattleManager, Assembly-CSharp");
            Assert.That(cardType, Is.Not.Null);
            Assert.That(slotType, Is.Not.Null);
            Assert.That(managerType, Is.Not.Null);

            GameObject originalParent = Track(new GameObject("original-parent"));
            GameObject cardObject = Track(new GameObject("legacy-card"));
            cardObject.transform.SetParent(originalParent.transform);
            Component card = cardObject.AddComponent(cardType);
            cardType.GetMethod("SetPresentationKey")?.Invoke(card,
                new object[] { "instance:hand-card" });
            int clickCount = 0;
            int beginCount = 0;
            Subscribe(card, "ClickIntent", () => clickCount++);
            Subscribe(card, "BeginDragIntent", () => beginCount++);
            var pointer = new PointerEventData(null)
            {
                position = new Vector2(40f, 50f)
            };
            cardType.GetMethod("OnPointerClick")?.Invoke(card,
                new object[] { pointer });
            cardType.GetMethod("OnBeginDrag")?.Invoke(card,
                new object[] { pointer });
            Assert.That(clickCount, Is.EqualTo(1));
            Assert.That(beginCount, Is.EqualTo(1));
            Assert.That(cardObject.transform.parent,
                Is.SameAs(originalParent.transform));

            GameObject managerObject = Track(new GameObject("manager"));
            Component manager = managerObject.AddComponent(managerType);
            SetField(manager, "inputCommandAdapter", adapter);
            GameObject slotLine = Track(new GameObject("front-line"));
            new GameObject("empty-slot-zero").transform.SetParent(
                slotLine.transform);
            GameObject slotObject = Track(new GameObject("slot"));
            slotObject.transform.SetParent(slotLine.transform);
            Component slot = slotObject.AddComponent(slotType);
            SetField(slot, "battleManager", manager);
            SetField(slot, "targetZone", CardZone.FrontLine);
            int dropCount = 0;
            Subscribe(slot, "DropIntent", () => dropCount++);
            pointer.pointerDrag = cardObject;
            slotType.GetMethod("OnDrop")?.Invoke(slot,
                new object[] { pointer });

            Assert.That(dropCount, Is.EqualTo(1));
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(commands[0], Is.TypeOf<PlayCharacterCommand>());
            Assert.That(((PlayCharacterCommand)commands[0]).TargetZone,
                Is.EqualTo(CardZone.FrontLine));
            Assert.That(((PlayCharacterCommand)commands[0]).TargetSlot,
                Is.EqualTo(1));
            Assert.That(cardObject.transform.parent,
                Is.SameAs(originalParent.transform));

            GameObject energyLine = Track(new GameObject("EnergyLine Panel"));
            GameObject energySlotObject = Track(new GameObject("energy-slot"));
            energySlotObject.transform.SetParent(energyLine.transform);
            Component energySlot = energySlotObject.AddComponent(slotType);
            SetField(energySlot, "battleManager", manager);
            slotType.GetMethod("OnDrop")?.Invoke(energySlot,
                new object[] { pointer });
            Assert.That(commands, Has.Count.EqualTo(2));
            Assert.That(((PlayCharacterCommand)commands[1]).TargetZone,
                Is.EqualTo(CardZone.EnergyLine));
        }

        private Component CreatePhaseSection(out Button selectButton, Transform parent = null)
        {
            Type phaseType = Type.GetType("UAPhaseSectionUI, Assembly-CSharp", true);
            GameObject root = Track(new GameObject("phase-section", typeof(RectTransform)));
            if (parent != null)
                root.transform.SetParent(parent, false);
            selectButton = new GameObject("Select Phase Button", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(Button)).GetComponent<Button>();
            selectButton.transform.SetParent(root.transform, false);
            ((RectTransform)selectButton.transform).sizeDelta = new Vector2(120f, 40f);
            new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(TextMeshProUGUI)).transform.SetParent(selectButton.transform, false);
            Component section = root.AddComponent(phaseType);
            SetField(section, "nextPhaseButton", selectButton);
            phaseType.GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(section, null);
            return section;
        }

        private void WithLocalPhaseRules(Action<Component> check)
        {
            Type managerType = Type.GetType("UABattleManager, Assembly-CSharp", true);
            Component ambientManager = UnityEngine.Object.FindFirstObjectByType(managerType)
                as Component;
            UAInputCommandAdapter ambientAdapter = ambientManager == null ? null
                : GetField<UAInputCommandAdapter>(ambientManager, "inputCommandAdapter");
            Type ruleType = Type.GetType("UARuleManager, Assembly-CSharp", true);
            FieldInfo instance = ruleType.GetField("Instance");
            object previousRule = instance.GetValue(null);
            try
            {
                if (ambientManager != null)
                    SetField(ambientManager, "inputCommandAdapter", null);
                instance.SetValue(null, null);
                Component rule = Track(new GameObject("local-rules")).AddComponent(ruleType);
                Assert.That(instance.GetValue(null), Is.SameAs(rule));
                check(rule);
            }
            finally
            {
                instance.SetValue(null, previousRule);
                if (ambientManager != null)
                    SetField(ambientManager, "inputCommandAdapter", ambientAdapter);
            }
        }

        private UAInputCommandAdapter CreatePhaseAdapter(List<MatchCommand> commands,
            UAPhase phase = UAPhase.Move)
        {
            UAInputCommandAdapter adapter = Track(new GameObject("phase-adapter"))
                .AddComponent<UAInputCommandAdapter>();
            adapter.Configure(commands.Add, 0);
            adapter.ApplySnapshot(Snapshot(1, Player(0), Player(1), phase));
            Component manager = Track(new GameObject("phase-manager"))
                .AddComponent(Type.GetType("UABattleManager, Assembly-CSharp", true));
            SetField(manager, "inputCommandAdapter", adapter);
            return adapter;
        }

        private static Button PhaseChoice(Component section, string caption) =>
            GetField<GameObject>(section, "phaseMenu").GetComponentsInChildren<Button>(true)
                .Single(button => button.name == caption + " Phase Button");

        private static void OpenEndPhase(Component section, Button selectButton)
        {
            selectButton.onClick.Invoke();
            PhaseChoice(section, "END").onClick.Invoke();
        }

        [TestCase("MAIN", UAPhase.Main)]
        [TestCase("BATTLE", UAPhase.Attack)]
        public void PhaseButtonOpensHorizontalMenuAndSendsTargetWithoutConfirmation(
            string caption, UAPhase target)
        {
            var commands = new List<MatchCommand>();
            CreatePhaseAdapter(commands);
            Component section = CreatePhaseSection(out Button selectButton);
            Assert.That(GetField<GameObject>(section, "phaseMenu")?.activeSelf, Is.Not.True);
            Assert.That(selectButton.GetComponentInChildren<TMP_Text>().text,
                Is.EqualTo("Select Phase"));
            selectButton.onClick.Invoke();
            GameObject menu = GetField<GameObject>(section, "phaseMenu");
            Assert.That(menu.activeSelf, Is.True);
            Assert.That(menu.GetComponent<HorizontalLayoutGroup>(), Is.Not.Null);
            Assert.That(menu.GetComponentsInChildren<Button>().Select(button => button.name),
                Is.EqualTo(new[] { "DRAW Phase Button", "MOVE Phase Button",
                    "MAIN Phase Button", "BATTLE Phase Button", "END Phase Button" }));
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)menu.transform);
            RectTransform first = (RectTransform)PhaseChoice(section, "DRAW").transform;
            RectTransform last = (RectTransform)PhaseChoice(section, "END").transform;
            Assert.That(first.position.x, Is.LessThan(last.position.x));
            Assert.That(((RectTransform)menu.transform).rect.width,
                Is.GreaterThanOrEqualTo(first.rect.width * 5f));
            Assert.That(PhaseChoice(section, "DRAW").interactable, Is.False);
            Assert.That(PhaseChoice(section, "MOVE").interactable, Is.False);
            Assert.That(PhaseChoice(section, "MOVE").image.color,
                Is.EqualTo(new Color(0.1f, 0.75f, 1f, 1f)));
            PhaseChoice(section, caption).onClick.Invoke();
            Assert.That(commands, Has.Count.EqualTo(1));
            Assert.That(((SelectPhaseCommand)commands[0]).TargetPhase, Is.EqualTo(target));
            Assert.That(menu.activeSelf, Is.False);
            Assert.That(GetField<UAYesNoConfirmationDialog>(section,
                "phaseConfirmationDialog"), Is.Null);
            PhaseChoice(section, caption).onClick.Invoke();
            Assert.That(commands, Has.Count.EqualTo(1), "Hidden menu callbacks are stale.");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void EndRequiresConfirmationAndOnlyYesSends(bool accepted)
        {
            var commands = new List<MatchCommand>();
            CreatePhaseAdapter(commands, UAPhase.Main);
            Component section = CreatePhaseSection(out Button selectButton);
            OpenEndPhase(section, selectButton);
            Assert.That(commands, Is.Empty);
            Assert.That(GetField<GameObject>(section, "phaseMenu").activeSelf, Is.False);
            UAYesNoConfirmationDialog dialog = GetField<UAYesNoConfirmationDialog>(
                section, "phaseConfirmationDialog");
            Assert.That(dialog.gameObject.activeSelf, Is.True);
            Assert.That(GetField<TMP_Text>(dialog, "titleText").text,
                Is.EqualTo("Phase confirmation"));
            Assert.That(GetField<TMP_Text>(dialog, "descriptionText").text,
                Is.EqualTo("End the current turn?"));
            GetField<Button>(dialog, accepted ? "yesButton" : "noButton").onClick.Invoke();
            Assert.That(commands.Count, Is.EqualTo(accepted ? 1 : 0));
            if (accepted)
                Assert.That(((SelectPhaseCommand)commands.Single()).TargetPhase,
                    Is.EqualTo(UAPhase.End));
            Assert.That(dialog.gameObject.activeSelf, Is.False);
        }

        [TestCase("extra-draw")]
        [TestCase("opponent")]
        [TestCase("finished")]
        [TestCase("input-disabled")]
        [TestCase("effect")]
        [TestCase("attack")]
        public void BlockedPhaseMenuDisablesEveryChoice(string reason)
        {
            var commands = new List<MatchCommand>();
            UAInputCommandAdapter adapter = CreatePhaseAdapter(commands);
            adapter.ApplySnapshot(Snapshot(2, Player(0), Player(1),
                reason == "extra-draw" ? UAPhase.Draw : UAPhase.Main,
                active: new PlayerId(reason == "opponent" ? 1 : 0),
                outcome: reason == "finished" ? MatchOutcome.PlayerZeroWon : MatchOutcome.InProgress,
                decision: reason == "extra-draw" ? new PendingDecisionSnapshot(
                    DecisionKind.ExtraDraw, new PlayerId(0)) : null,
                effectSession: reason == "effect" ? RaidSession("phase-effect", "candidate") : null,
                pendingAttack: reason == "attack" ? new PendingAttackSnapshot(
                    new PlayerId(0), new PlayerId(1), "attacker", null, 1) : null));
            if (reason == "input-disabled")
                adapter.SetInputEnabled(false);
            Component section = CreatePhaseSection(out Button selectButton);
            selectButton.onClick.Invoke();
            foreach (Button button in GetField<GameObject>(section, "phaseMenu")
                .GetComponentsInChildren<Button>(true))
            {
                Assert.That(button.interactable, Is.False);
                button.onClick.Invoke();
            }
            Assert.That(commands, Is.Empty);
        }

        [Test]
        public void EndConfirmationCannotSubmitAfterSnapshotChanges()
        {
            var commands = new List<MatchCommand>();
            UAInputCommandAdapter adapter = CreatePhaseAdapter(commands);
            Component section = CreatePhaseSection(out Button selectButton);
            OpenEndPhase(section, selectButton);
            UAYesNoConfirmationDialog dialog = GetField<UAYesNoConfirmationDialog>(
                section, "phaseConfirmationDialog");
            adapter.ApplySnapshot(Snapshot(2, Player(0), Player(1), UAPhase.Main));
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Is.Empty);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void PhaseMenuDistinguishesPendingAttackEndFromCompletedAttack(bool pendingEnd)
        {
            var commands = new List<MatchCommand>();
            UAInputCommandAdapter adapter = CreatePhaseAdapter(commands);
            adapter.ApplySnapshot(Snapshot(2, Player(0), Player(1), UAPhase.Attack,
                pendingAttack: new PendingAttackSnapshot(new PlayerId(0),
                    new PlayerId(1), "attacker", null, 1),
                attackStep: AttackStep.AttackEnd,
                pendingAttackEnd: pendingEnd ? new AttackEndQueueSnapshot(
                    new PlayerId(0), new[] { "attacker" }, null) : null));
            Component section = CreatePhaseSection(out Button selectButton);
            selectButton.onClick.Invoke();

            foreach (string caption in new[] { "DRAW", "MOVE", "MAIN", "BATTLE" })
                Assert.That(PhaseChoice(section, caption).interactable, Is.False);
            Assert.That(PhaseChoice(section, "END").interactable, Is.EqualTo(!pendingEnd));
            PhaseChoice(section, "END").onClick.Invoke();
            UAYesNoConfirmationDialog dialog = GetField<UAYesNoConfirmationDialog>(
                section, "phaseConfirmationDialog");
            if (pendingEnd)
                Assert.That(dialog, Is.Null);
            else
            {
                Assert.That(dialog.gameObject.activeSelf, Is.True);
                GetField<Button>(dialog, "yesButton").onClick.Invoke();
            }
            Assert.That(commands.Count, Is.EqualTo(pendingEnd ? 0 : 1));
            if (!pendingEnd)
                Assert.That(((SelectPhaseCommand)commands.Single()).TargetPhase,
                    Is.EqualTo(UAPhase.End));
        }

        [TestCase("recovery", false)]
        [TestCase("recovery", true)]
        [TestCase("new-match", false)]
        [TestCase("new-match", true)]
        [TestCase("disable", false)]
        [TestCase("disable", true)]
        public void PresenterLifecycleClosesOpenPhaseMenuAndInvalidatesOldChoices(
            string lifecycle, bool useEventLogCanvas)
        {
            PresenterFixture fixture = CreatePresenterFixture();
            GameObject canvas = Track(new GameObject("open-phase-lifecycle-canvas",
                typeof(RectTransform), typeof(Canvas)));
            fixture.Status.transform.SetParent(canvas.transform, false);
            fixture.EventLog.transform.SetParent(canvas.transform, false);
            if (useEventLogCanvas)
                SetField(fixture.Presenter, "matchStatusText", null);
            Assert.That(fixture.Presenter.transform.parent, Is.Null,
                "Production presenter is a root object, outside the HUD Canvas.");
            var commands = new List<MatchCommand>();
            UAInputCommandAdapter adapter = CreatePhaseAdapter(commands);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            fixture.Presenter.ApplySnapshot(adapter.CurrentSnapshot);
            Component section = CreatePhaseSection(out Button selectButton, canvas.transform);
            selectButton.onClick.Invoke();
            GameObject menu = GetField<GameObject>(section, "phaseMenu");
            Button main = PhaseChoice(section, "MAIN");
            Button end = PhaseChoice(section, "END");
            Assert.That(menu.activeSelf, Is.True);
            Assert.That(main.interactable, Is.True);

            switch (lifecycle)
            {
                case "recovery":
                    fixture.Presenter.BeginRecovery();
                    break;
                case "new-match":
                    fixture.Presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1),
                        UAPhase.Move, matchId: "replacement-phase-match"));
                    break;
                case "disable":
                    fixture.Presenter.enabled = false;
                    break;
            }

            Assert.That(menu.activeSelf, Is.False);
            // Re-enable input so the old callback is tested independently of recovery's gate.
            adapter.SetInputEnabled(true);
            main.onClick.Invoke();
            end.onClick.Invoke();
            Assert.That(commands, Is.Empty);
            Assert.That(GetField<UAYesNoConfirmationDialog>(section,
                "phaseConfirmationDialog"), Is.Null);
        }

        [TestCase("recovery")]
        [TestCase("disable")]
        public void PresenterLifecycleToleratesDestroyedBoundHud(string lifecycle)
        {
            PresenterFixture fixture = CreatePresenterFixture();
            GameObject canvas = Track(new GameObject("destroyed-hud-canvas",
                typeof(RectTransform), typeof(Canvas)));
            TextMeshProUGUI status = new GameObject("destroyed-status",
                typeof(RectTransform), typeof(TextMeshProUGUI))
                .GetComponent<TextMeshProUGUI>();
            TextMeshProUGUI eventLog = new GameObject("destroyed-events",
                typeof(RectTransform), typeof(TextMeshProUGUI))
                .GetComponent<TextMeshProUGUI>();
            status.transform.SetParent(canvas.transform, false);
            eventLog.transform.SetParent(canvas.transform, false);
            SetField(fixture.Presenter, "matchStatusText", status);
            SetField(fixture.Presenter, "eventLogText", eventLog);

            UnityEngine.Object.DestroyImmediate(canvas);
            Assert.That(status == null && eventLog == null, Is.True);
            Assert.That(ReferenceEquals(status, null) || ReferenceEquals(eventLog, null),
                Is.False, "Destroyed Unity objects retain their managed references.");
            Assert.DoesNotThrow(() =>
            {
                if (lifecycle == "recovery")
                    fixture.Presenter.BeginRecovery();
                else
                    fixture.Presenter.enabled = false;
            });
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator PersistentCanvasPhaseMenuAndDialogFollowSectionLifecycle()
        {
            var commands = new List<MatchCommand>();
            CreatePhaseAdapter(commands);
            GameObject canvas = Track(new GameObject("phase-canvas",
                typeof(RectTransform), typeof(Canvas)));
            GameObject unrelated = new GameObject("unrelated");
            unrelated.transform.SetParent(canvas.transform, false);
            Component section = CreatePhaseSection(out Button selectButton, canvas.transform);
            selectButton.onClick.Invoke();
            GameObject menu = GetField<GameObject>(section, "phaseMenu");
            Button main = PhaseChoice(section, "MAIN");
            Assert.That(menu.transform.parent, Is.SameAs(canvas.transform));
            selectButton.onClick.Invoke();
            Assert.That(menu.activeSelf, Is.False, "A second click toggles the menu closed.");
            main.onClick.Invoke();
            Assert.That(commands, Is.Empty);
            selectButton.onClick.Invoke();
            ((Behaviour)section).enabled = false;
            Assert.That(menu.activeSelf, Is.False);
            main.onClick.Invoke();
            selectButton.onClick.Invoke();
            Assert.That(menu.activeSelf, Is.False);
            ((Behaviour)section).enabled = true;
            main.onClick.Invoke();
            Assert.That(commands, Is.Empty);
            OpenEndPhase(section, selectButton);
            UAYesNoConfirmationDialog dialog = GetField<UAYesNoConfirmationDialog>(
                section, "phaseConfirmationDialog");
            Assert.That(dialog.transform.parent, Is.SameAs(canvas.transform));
            dialog.CollapsiblePanel.Collapse();
            ((Behaviour)section).enabled = false;
            Assert.That(dialog.gameObject.activeSelf, Is.False);
            Assert.That(dialog.OperationId, Is.Null);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Is.Empty);
            ((Behaviour)section).enabled = true;
            OpenEndPhase(section, selectButton);
            Assert.That(dialog.CollapsiblePanel.IsCollapsed, Is.False);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Has.Count.EqualTo(1));
            selectButton.onClick.Invoke();
            UnityEngine.Object.Destroy(section.gameObject);
            yield return null;
            Assert.That(menu == null, Is.True);
            Assert.That(dialog == null, Is.True);
            Assert.That(unrelated.activeSelf, Is.True);
            Assert.That(commands, Has.Count.EqualTo(1));
        }

        [Test]
        public void LocalSelectionTraversesIntermediatePhasesAndEndReturnsToDraw()
        {
            WithLocalPhaseRules(CheckLocalPhaseTraversal);
        }

        private void CheckLocalPhaseTraversal(Component rule)
        {
            Type ruleType = Type.GetType("UARuleManager, Assembly-CSharp", true);
            Component section = CreatePhaseSection(out Button selectButton);
            var phases = new List<string>();
            Type phaseType = Type.GetType("UAPhase, Assembly-CSharp", true);
            ParameterExpression value = Expression.Parameter(phaseType, "phase");
            FieldInfo changed = ruleType.GetField("OnPhaseChanged");
            changed.SetValue(rule, Expression.Lambda(changed.FieldType,
                Expression.Call(Expression.Constant(phases), typeof(List<string>).GetMethod("Add"),
                    Expression.Call(value, phaseType.GetMethod("ToString", Type.EmptyTypes))),
                value).Compile());
            selectButton.onClick.Invoke();
            PhaseChoice(section, "MAIN").onClick.Invoke();
            Assert.That(phases, Is.EqualTo(new[] { "Move", "Main" }));
            OpenEndPhase(section, selectButton);
            GetField<Button>(GetField<UAYesNoConfirmationDialog>(section,
                "phaseConfirmationDialog"), "yesButton").onClick.Invoke();
            Assert.That(phases, Is.EqualTo(new[] { "Move", "Main", "Battle", "End", "Draw" }));
        }

        [TestCase("recovery", false)]
        [TestCase("recovery", true)]
        [TestCase("new-match", false)]
        [TestCase("new-match", true)]
        [TestCase("disable", false)]
        [TestCase("disable", true)]
        public void PresenterLifecycleClosesPhaseConfirmationAndOldYes(
            string lifecycle, bool collapsed)
        {
            PresenterFixture fixture = CreatePresenterFixture();
            GameObject canvas = Track(new GameObject("phase-lifecycle-canvas",
                typeof(RectTransform), typeof(Canvas)));
            fixture.Status.transform.SetParent(canvas.transform, false);
            fixture.EventLog.transform.SetParent(canvas.transform, false);
            Assert.That(fixture.Presenter.transform.parent, Is.Null,
                "Production presenter is a root object, outside the HUD Canvas.");
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            Type managerType = Type.GetType("UABattleManager, Assembly-CSharp", true);
            Component manager = Track(new GameObject("phase-lifecycle-manager"))
                .AddComponent(managerType);
            SetField(manager, "inputCommandAdapter", adapter);
            adapter.ApplySnapshot(Snapshot(1, Player(0), Player(1), UAPhase.Main));
            Component section = CreatePhaseSection(out Button selectButton, canvas.transform);
            OpenEndPhase(section, selectButton);
            UAYesNoConfirmationDialog dialog = GetField<UAYesNoConfirmationDialog>(
                section, "phaseConfirmationDialog");
            UACollapsiblePanel panel = ConfirmationPanel(dialog);
            Assert.That(dialog.gameObject.activeSelf, Is.True);
            if (collapsed)
                panel.Collapse();

            switch (lifecycle)
            {
                case "recovery":
                    fixture.Presenter.BeginRecovery();
                    break;
                case "new-match":
                    typeof(UABattlePresenter).GetMethod("ResetForNewMatch",
                        BindingFlags.Instance | BindingFlags.NonPublic)
                        .Invoke(fixture.Presenter, null);
                    break;
                case "disable":
                    fixture.Presenter.enabled = false;
                    break;
            }

            Assert.That(dialog.gameObject.activeSelf, Is.False);
            Assert.That(panel.IsOpen, Is.False);
            Assert.That(panel.OperationId, Is.Null);
            Assert.That(GetField<Action>(dialog, "onYes"), Is.Null);
            Assert.That(GetField<UAPhase?>(section, "pendingTarget"), Is.Null);
            Assert.That(GetField<string>(section, "pendingOperationId"), Is.Null);
            GetField<Button>(dialog, "yesButton").onClick.Invoke();
            Assert.That(commands, Is.Empty);
        }

        [Test]
        public void AuthoritativeDrawSingleCardDoesNotEmitCommand()
        {
            Type managerType = Type.GetType("UABattleManager, Assembly-CSharp");
            Assert.That(managerType, Is.Not.Null);
            GameObject adapterObject = Track(new GameObject("draw-adapter"));
            UAInputCommandAdapter adapter =
                adapterObject.AddComponent<UAInputCommandAdapter>();
            var commands = new List<MatchCommand>();
            adapter.Configure(commands.Add, 0);
            GameObject managerObject = Track(new GameObject("draw-manager"));
            Component manager = managerObject.AddComponent(managerType);
            SetField(manager, "inputCommandAdapter", adapter);

            managerType.GetMethod("DrawSingleCard")?.Invoke(manager, null);

            Assert.That(commands, Is.Empty,
                "Authoritative draw requires an explicit dialog decision.");
        }

        [UnityTest]
        public IEnumerator SceneHasAuthoritativePresentationWiringAndNoMissingScripts()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/UA/UA Battle Zone.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("UA Battle Zone",
                LoadSceneMode.Single);
#endif
            yield return null;
            UABattlePresenter presenter =
                UnityEngine.Object.FindFirstObjectByType<UABattlePresenter>();
            UAInputCommandAdapter adapter =
                UnityEngine.Object.FindFirstObjectByType<UAInputCommandAdapter>();
            UAEffectSessionPresenter effect =
                UnityEngine.Object.FindFirstObjectByType<UAEffectSessionPresenter>();
            UAInMemoryMatchHost host =
                UnityEngine.Object.FindFirstObjectByType<UAInMemoryMatchHost>();
            Assert.That(presenter, Is.Not.Null);
            Assert.That(adapter, Is.Not.Null);
            Assert.That(effect, Is.Not.Null);
            Assert.That(host, Is.Not.Null,
                "The legacy smoke host remains available for non-network tests.");
            Assert.That(host.enabled, Is.False,
                "Production network authority must bypass the in-memory host.");
            Assert.That(host.LastSnapshot, Is.Null,
                "Authoritative network scene must never publish fake state in Awake.");
            Assert.That(GetField<GameObject>(presenter, "cardPrefab"), Is.Not.Null);
            Assert.That(GetField<Transform>(presenter, "playerHand"), Is.Not.Null);
            Assert.That(GetField<Transform>(presenter, "opponentHand"), Is.Not.Null);
            Assert.That(GetField<Transform>(presenter, "opponentOutside"),
                Is.Not.SameAs(GetField<Transform>(presenter, "playerOutside")));
            Assert.That(GetField<Transform>(presenter, "opponentRemoved"),
                Is.Not.SameAs(GetField<Transform>(presenter, "playerRemoved")));
            Assert.That(GetField<UnityEngine.Object>(presenter,
                "opponentActionPointsText"), Is.Not.Null);
            Assert.That(GetField<UnityEngine.Object>(presenter,
                "eventLogText"), Is.Not.Null);
            Assert.That(GetField<UAInputCommandAdapter>(presenter,
                "inputAdapter"), Is.SameAs(adapter));
            Assert.That(GetField<UAEffectSessionPresenter>(presenter,
                "effectSessionPresenter"), Is.SameAs(effect));
            Button passBlock = GetField<Button>(presenter, "passBlockButton");
            Assert.That(passBlock, Is.Not.Null);
            Assert.That(passBlock.name, Is.EqualTo("Pass Block Button"));
            Assert.That(passBlock.transform.parent.name,
                Is.EqualTo("Phase Section"),
                "Pass-block belongs in the phase controls, not on the board.");
            Button apDraw = GetField<Button>(presenter, "apDrawCardButton");
            Assert.That(apDraw, Is.Not.Null);
            Assert.That(apDraw.name, Is.EqualTo("AP Draw Button"));
            Assert.That(apDraw.transform.parent,
                Is.SameAs(passBlock.transform.parent));
            Assert.That(((RectTransform)apDraw.transform).anchoredPosition.x,
                Is.LessThan(((RectTransform)passBlock.transform).anchoredPosition.x),
                "The web blueprint places AP draw before skip-block in the horizontal footer.");
            Assert.That(GetField<MonoBehaviour>(presenter,
                "definitionArtResolverProvider"), Is.Not.Null,
                "Visible cards need the scene catalog art adapter.");
            MonoBehaviour sceneArtResolver = GetField<MonoBehaviour>(
                presenter, "definitionArtResolverProvider");
            Assert.That(GetField<MonoBehaviour>(presenter,
                "cardDetailPresenterProvider"), Is.SameAs(sceneArtResolver));
            Assert.That(GetField<MonoBehaviour>(presenter,
                "localZonePanelProvider"), Is.Not.Null);
            Assert.That(GetField<MonoBehaviour>(presenter,
                "opponentZonePanelProvider"), Is.Not.Null);
            Assert.That(GetField<MonoBehaviour>(effect,
                "cardSelectionViewProvider"), Is.Not.Null);
            MonoBehaviour optionProvider = GetField<MonoBehaviour>(effect,
                "optionSelectionViewProvider");
            Assert.That(optionProvider,
                Is.AssignableTo<IUAEffectOptionSelectionView>());
            Assert.That(GetField<IUAEffectOptionSelectionView>(effect,
                "optionSelectionView"), Is.SameAs(optionProvider));
            EffectSessionSnapshot optionSession = CreateCardSession(
                "scene-eva-085-options", EffectSessionKind.Generic, "option",
                EffectChoiceKind.Option, false,
                new EffectSessionCandidateSnapshot("scene-buff", string.Empty,
                    "buff"),
                new EffectSessionCandidateSnapshot("scene-move", string.Empty,
                    "move"));
            SetAutoProperty(optionSession, "RuleId",
                "eva.085.on-play.option");
            effect.ApplySnapshot(optionSession, new PlayerId(0));
            Assert.That(optionProvider.gameObject.activeSelf, Is.True);
            Assert.That(GetField<TMP_Text>(optionProvider, "effectText").text,
                Does.StartWith("Effect 1:"));
            Transform tabContent = GetField<Transform>(optionProvider,
                "tabContent");
            Assert.That(tabContent.childCount, Is.EqualTo(2));
            tabContent.GetChild(1).GetComponent<Button>().onClick.Invoke();
            Assert.That(GetField<TMP_Text>(optionProvider, "effectText").text,
                Does.StartWith("Effect 2:"));
            var optionCommands = new List<MatchCommand>();
            adapter.Configure(optionCommands.Add, 0);
            GetField<Button>(optionProvider, "okButton").onClick.Invoke();
            Assert.That(optionCommands, Has.Count.EqualTo(1));
            Assert.That(((ChooseOptionCommand)optionCommands[0]).OptionToken,
                Is.EqualTo("scene-move"));
            Assert.That(GetField<CanvasGroup>(optionProvider,
                "canvasGroup").alpha, Is.EqualTo(1f));
            Assert.That(GetField<Button>(optionProvider, "okButton").interactable,
                Is.False,
                "The modal stays visible but disabled until the snapshot advances.");
            effect.ApplySnapshot(null, new PlayerId(0));

            var triggerCommands = new List<MatchCommand>();
            adapter.Configure(triggerCommands.Add, 0);
            var triggerState = new EffectSessionState("scene-trigger-order",
                new PlayerId(0), 0, new[] { "scene-draw-trigger" },
                EffectSessionKind.LifeTriggerOrder);
            var triggerCandidate = new EffectSessionCandidateSnapshot(
                triggerState.CandidateTokens[0], "DEF/MISSING",
                "Draw Trigger");
            var triggerView = new EffectSessionView(triggerState, new[]
            {
                new EffectSessionCandidateView(triggerCandidate.Token,
                    triggerCandidate.DefinitionId,
                    triggerCandidate.DisplayText)
            });
            effect.ApplySnapshot(new EffectSessionSnapshot(triggerView, null,
                new[] { triggerCandidate }), new PlayerId(0));
            GetField<Button>(FindBattleCardSelectionModal(),
                "cancelButton").onClick.Invoke();
            Assert.That(triggerCommands, Has.Count.EqualTo(1),
                "The main selection modal Cancel button must emit one command.");
            Assert.That(triggerCommands[0],
                Is.TypeOf<OrderLifeTriggersCommand>());
            Assert.That(((OrderLifeTriggersCommand)triggerCommands[0])
                .OrderedCandidateTokens, Is.Empty);
            effect.ApplySnapshot(null, new PlayerId(0));

            SetField(effect, "cardSelectionView", null);
            SetField(effect, "optionSelectionView", null);
            var inlineCommands = new List<MatchCommand>();
            adapter.Configure(inlineCommands.Add, 0);
            effect.ApplySnapshot(CreateCardSession("scene-inline-optional",
                EffectSessionKind.Generic, "inline", EffectChoiceKind.Cards,
                true, new EffectSessionCandidateSnapshot("scene-inline-card",
                    "DEF/MISSING", "Card")), new PlayerId(0));
            GetField<Button>(effect, "cancelButton").onClick.Invoke();
            Assert.That(inlineCommands, Has.Count.EqualTo(1));
            Assert.That(inlineCommands[0],
                Is.TypeOf<CancelOptionalChoiceCommand>());
            effect.ApplySnapshot(null, new PlayerId(0));

            string smokeAddress = sceneArtResolver.GetType().GetMethod("Resolve")
                ?.Invoke(sceneArtResolver, new object[] { "UA44BT/EVA-1-001C" })
                as string;
            Assert.That(smokeAddress,
                Is.EqualTo("images/UA44BT_EVA-1-001C"),
                "The scene catalog adapter must resolve the card art address.");
            Transform sceneCandidateRoot =
                GetField<Transform>(effect, "candidateRoot");
            Assert.That(sceneCandidateRoot, Is.Not.Null);
            Assert.That(sceneCandidateRoot.GetComponent<LayoutGroup>(),
                Is.Not.Null, "The real candidate root needs a usable layout.");
            Assert.That(GetField<Button>(effect, "submitButton"), Is.Not.Null);
            Assert.That(GetField<Button>(effect, "cancelButton"), Is.Not.Null);
            UnityEngine.Object localApTarget = GetField<UnityEngine.Object>(
                presenter, "localActionPointsText");
            UnityEngine.Object opponentApTarget = GetField<UnityEngine.Object>(
                presenter, "opponentActionPointsText");
            Assert.That(opponentApTarget, Is.Not.SameAs(localApTarget));
            Assert.That(opponentApTarget.name,
                Is.EqualTo("Opponent Action Points"));
            Component opponentApComponent = opponentApTarget as Component;
            Assert.That(opponentApComponent.transform.parent.name,
                Is.EqualTo("Modern Opponent Summary"),
                "The web blueprint groups opponent AP with the opponent's public status.");
            Type layoutType = Type.GetType(
                "UABattleRelativeLayout, Assembly-CSharp");
            Assert.That(layoutType, Is.Not.Null);
            Assert.That(SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren(
                    layoutType, true)), Is.Empty);

            Type infoType = Type.GetType("UABattleInfoUI, Assembly-CSharp");
            Component info = SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren(infoType, true))
                .First();
            Assert.That(opponentApTarget,
                Is.Not.SameAs(infoType.GetField("energyText")?.GetValue(info)));
            Assert.That(((Component)opponentApTarget).transform.parent,
                Is.Not.EqualTo(info.transform),
                "Opponent AP must not appear as a duplicate under local Energy.");
            Assert.That(ReadText(opponentApTarget),
                Does.StartWith("AP "));

            Type phaseType = Type.GetType("UAPhaseSectionUI, Assembly-CSharp");
            Component phaseUi = SceneManager.GetActiveScene()
                .GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren(
                    phaseType, true)).First();
            Button nextPhaseButton = GetField<Button>(phaseUi,
                "nextPhaseButton");
            Assert.That(nextPhaseButton.GetComponentInChildren<TextMeshProUGUI>(
                true).text, Is.EqualTo("Select Phase"));
            UnityEngine.Object phaseText = GetField<UnityEngine.Object>(
                phaseUi, "phaseText");
            string authoritativePhase = ReadText(phaseText);
            Type legacyPhaseType = Type.GetType("UAPhase, Assembly-CSharp");
            phaseType.GetMethod("Refresh",
                BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(
                phaseUi, new[] { Enum.Parse(legacyPhaseType, "Move") });
            Assert.That(ReadText(phaseText), Is.EqualTo(authoritativePhase),
                "Legacy phase refresh must not overwrite snapshot status.");
            presenter.ApplySnapshot(Snapshot(1, Player(0), Player(1)));
            Type legacyCardType = Type.GetType(
                "UABattleCardUI, Assembly-CSharp");
            foreach (string rootField in new[]
            {
                "playerHand", "playerLife", "playerFrontLine",
                "playerEnergyLine", "opponentHand", "opponentLife",
                "opponentFrontLine", "opponentEnergyLine"
            })
            {
                Transform zone = GetField<Transform>(presenter, rootField);
                Component[] legacyCards = zone.GetComponentsInChildren(
                    legacyCardType, true);
                Assert.That(legacyCards.All(item =>
                    !item.gameObject.activeSelf ||
                    !((Behaviour)item).enabled), Is.True,
                    $"Legacy mutation behaviour remained active in {rootField}.");
            }
            Component[] components = SceneManager.GetActiveScene()
                .GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Component>(true))
                .ToArray();
            Assert.That(components.Any(component => component == null), Is.False,
                "Scene contains a missing MonoBehaviour reference.");
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator UnresolvedAuthoritativeCandidateUsesSleeveWithoutFallback()
        {
            yield return LoadBattleScene();

            Component modal = FindBattleCardSelectionModal();
            OpenAuthoritativeCandidate(modal, null);

            Component option = FindSingleAuthoritativeOption(modal);
            Image image = GetField<Image>(option, "cardImage");
            Sprite sleeve = AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/Resources/UA-Cards/sleeve/" +
                "Screenshot 2026-06-08 155226.png");
            TMP_Text fallback = option.transform.Find("MissingArtLabel")
                ?.GetComponent<TMP_Text>();

            Assert.That(sleeve, Is.Not.Null);
            Assert.That(GetField<Component>(modal, "optionPrefab").gameObject,
                Is.SameAs(AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/Prefab/CardPrefab Option.prefab")));
            Assert.That(image.sprite, Is.SameAs(sleeve));
            Assert.That(fallback == null || !fallback.gameObject.activeSelf,
                Is.True);

            modal.GetType().GetMethod("CloseAuthoritative").Invoke(modal, null);
        }
#endif

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator ResolvableAuthoritativeCandidateBindsPublicFaceArt()
        {
            yield return LoadBattleScene();

            Component modal = FindBattleCardSelectionModal();
            SetPublicCandidateArtAddress("UA44BT/EVA-1-084C", "-");
            OpenAuthoritativeCandidate(modal, "UA44BT/EVA-1-084C");

            Component option = FindSingleAuthoritativeOption(modal);
            Image image = GetField<Image>(option, "cardImage");
            CardArtBinder binder = image.GetComponent<CardArtBinder>();
            Sprite sleeve = AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/Resources/UA-Cards/sleeve/" +
                "Screenshot 2026-06-08 155226.png");
            var loader = new DeferredArtLoader();
            SetField(binder, "provider", new CardSpriteProvider(loader));
            Texture2D texture = Track(new Texture2D(1, 1));
            Sprite face = Track(Sprite.Create(texture, new Rect(0, 0, 1, 1),
                Vector2.zero));

            Assert.That(binder, Is.Not.Null);
            Assert.That(GetField<string>(binder, "boundAddress"), Is.Not.Empty);
            binder.Bind(image, "tests/public-face");
            loader.Succeed("tests/public-face", face);
            yield return WaitUntil(() => image.sprite == face);

            Assert.That(image.sprite, Is.Not.SameAs(sleeve));
            Assert.That(option.transform.Find("MissingArtLabel")
                ?.gameObject.activeSelf ?? false, Is.False);

            modal.GetType().GetMethod("CloseAuthoritative").Invoke(modal, null);
        }
#endif

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator FailedPublicArtLoadFallsBackToSleeveWithoutFallback()
        {
            yield return LoadBattleScene();

            Component modal = FindBattleCardSelectionModal();
            SetPublicCandidateArtAddress("UA44BT/EVA-1-084C", "-");
            OpenAuthoritativeCandidate(modal, "UA44BT/EVA-1-084C");

            Component option = FindSingleAuthoritativeOption(modal);
            Image image = GetField<Image>(option, "cardImage");
            CardArtBinder binder = image.GetComponent<CardArtBinder>();
            Sprite sleeve = AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/Resources/UA-Cards/sleeve/" +
                "Screenshot 2026-06-08 155226.png");
            var loader = new DeferredArtLoader();
            SetField(binder, "provider", new CardSpriteProvider(loader));

            binder.Bind(image, "tests/failing-public-face");
            LogAssert.Expect(LogType.Warning, new Regex(
                "Failed to load card art 'tests/failing-public-face': " +
                "Test sprite failure\\."));
            loader.Fail("tests/failing-public-face");
            yield return null;

            Assert.That(image.sprite, Is.SameAs(sleeve));
            Assert.That(option.transform.Find("MissingArtLabel")
                ?.gameObject.activeSelf ?? false, Is.False);

            modal.GetType().GetMethod("CloseAuthoritative").Invoke(modal, null);
        }
#endif

        [UnityTest]
        public IEnumerator AuthoritativeSelectionCandidateHoverUpdatesMainDetailPanel()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("UA Battle Zone");
            while (!load.isDone)
                yield return null;

            Type modalType = Type.GetType(
                "UACardSelectionModalUI, Assembly-CSharp");
            Type optionType = Type.GetType(
                "UACardSelectionOptionUI, Assembly-CSharp");
            Type detailType = Type.GetType(
                "UABattleDetailPanel, Assembly-CSharp");
            Component modal = FindBattleCardSelectionModal();
            SetPublicCandidateArtAddress("UA44BT/EVA-1-084C", "-");
            var request = new UAEffectCardSelectionRequest("hover-session",
                "Choose", 1, 1, false, false, new[]
                {
                    new UAEffectCardCandidate("hover-token",
                        "UA44BT/EVA-1-084C", "EVA-1-084C")
                });
            modalType.GetMethod("OpenAuthoritative").Invoke(modal,
                new object[]
                {
                    request,
                    new Action<IReadOnlyList<string>>(_ => { }),
                    new Action(() => { })
                });

            Component option = modal.GetComponentsInChildren(optionType, true)
                .Single();
            ExecuteEvents.Execute(option.gameObject, new PointerEventData(
                EventSystem.current), ExecuteEvents.pointerEnterHandler);
            Component detail = SceneManager.GetActiveScene()
                .GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren(detailType, true)).Single();
            Image bigImage = detailType.GetField("bigCardImage")
                .GetValue(detail) as Image;
            TMP_Text effectText = detailType.GetField("effectText")
                .GetValue(detail) as TMP_Text;

            Type binderType = Type.GetType(
                "FYP.CardContent.CardArtBinder, FYP.CardContent.Runtime");
            Assert.That(detail.GetComponent(binderType), Is.Not.Null,
                "Hover detail art must be bound asynchronously.");
            Assert.That(effectText.text,
                Is.Not.Empty.And.Not.EqualTo("New Text"));
            modalType.GetMethod("CloseAuthoritative").Invoke(modal, null);
        }

        private UABattleAudioController ConfigureAudio(UABattleAudioController audio)
        {
            AudioClip bgm = Track(AudioClip.Create("bgm", 32, 1, 8000, false));
            AudioClip draw = Track(AudioClip.Create("draw", 32, 1, 8000, false));
            AudioClip play = Track(AudioClip.Create("play", 32, 1, 8000, false));
            audio.ConfigureForTests(bgm, draw, play);
            audio.ResetPresentation();
            return audio;
        }

        private PresenterFixture CreatePresenterFixture()
        {
            GameObject root = Track(new GameObject("PresenterFixture"));
            root.AddComponent<UABattleAudioController>();
            UABattlePresenter presenter = root.AddComponent<UABattlePresenter>();
            SetField(presenter, "battleAudio", root.GetComponent<UABattleAudioController>());
            PresenterFixture fixture = new PresenterFixture
            {
                Presenter = presenter,
                PlayerHand = Child(root, "PlayerHand"),
                PlayerLife = Child(root, "PlayerLife"),
                PlayerRevealed = Child(root, "PlayerRevealed"),
                PlayerFront = Child(root, "PlayerFront", 4),
                PlayerEnergy = Child(root, "PlayerEnergy", 4),
                PlayerDeck = RectChild(root, "PlayerDeck"),
                PlayerOutside = RectChild(root, "PlayerOutside"),
                PlayerRemoved = RectChild(root, "PlayerRemoved"),
                OpponentHand = Child(root, "OpponentHand"),
                OpponentLife = Child(root, "OpponentLife"),
                OpponentRevealed = Child(root, "OpponentRevealed"),
                OpponentFront = Child(root, "OpponentFront", 4),
                OpponentEnergy = Child(root, "OpponentEnergy", 4),
                OpponentDeck = RectChild(root, "OpponentDeck"),
                OpponentOutside = RectChild(root, "OpponentOutside"),
                OpponentRemoved = RectChild(root, "OpponentRemoved"),
                LocalAp = TextChild(root, "LocalAP"),
                LocalEnergy = TextChild(root, "LocalEnergy"),
                OpponentAp = TextChild(root, "OpponentAP"),
                Status = TextChild(root, "Status"),
                EventLog = TextChild(root, "Events")
            };
            GameObject prefab = Track(new GameObject("CardPrefab"));
            new GameObject("Front").transform.SetParent(prefab.transform);
            new GameObject("Back").transform.SetParent(prefab.transform);
            SetField(presenter, "cardPrefab", prefab);
            SetField(presenter, "localPlayerSeat", 0);
            foreach ((string name, object value) in fixture.Bindings())
                SetField(presenter, name, value);
            return fixture;
        }

        private static void UseProductionBattleCardPrefab(
            UABattlePresenter presenter)
        {
#if UNITY_EDITOR
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefab/CardPrefab in BattleZone.prefab");
            Assert.That(prefab, Is.Not.Null,
                "The production Battle Zone card prefab must be loadable.");
            SetField(presenter, "cardPrefab", prefab);
#else
            Assert.Ignore("Production prefab validation requires Unity Editor.");
#endif
        }

        private void UseGraphicCardPrefab(UABattlePresenter presenter)
        {
            GameObject prefab = Track(new GameObject("GraphicCardPrefab"));
            foreach (string name in new[] { "Front", "Back" })
            {
                GameObject face = new GameObject(name, typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image));
                face.transform.SetParent(prefab.transform, false);
            }
            SetField(presenter, "cardPrefab", prefab);
        }

        private void UseActionMenuCardPrefab(UABattlePresenter presenter)
        {
            GameObject prefab = Track(new GameObject("ActionMenuCardPrefab",
                typeof(RectTransform)));
            foreach (string name in new[] { "Front", "Back" })
            {
                GameObject face = new GameObject(name, typeof(RectTransform),
                    typeof(CanvasRenderer), typeof(Image));
                face.transform.SetParent(prefab.transform, false);
            }
            SetField(presenter, "cardPrefab", prefab);
        }

        private UACollapsiblePanel CreateReadOnlyPanel(
            UABattlePresenter presenter,
            out RecordingReadOnlyInspector inspector)
        {
            GameObject canvas = Track(new GameObject("read-only-canvas",
                typeof(RectTransform), typeof(Canvas)));
            presenter.transform.SetParent(canvas.transform, false);
            inspector = Track(new GameObject("recording-inspector"))
                .AddComponent<RecordingReadOnlyInspector>();
            SetField(presenter, "readOnlyInspectorProvider", inspector);
            return CreateReadOnlyPanelRoot(canvas.transform);
        }

        private UACollapsiblePanel CreateReadOnlyPanelRoot(Transform parent)
        {
            GameObject root = Track(new GameObject("operation-panel",
                typeof(RectTransform)));
            root.transform.SetParent(parent, false);
            GameObject content = Track(new GameObject("operation-content",
                typeof(RectTransform), typeof(CanvasGroup)));
            content.transform.SetParent(root.transform, false);
            return UACollapsiblePanel.Attach(root, content, null);
        }

        private IUAReadOnlyCardInspector CreateReadOnlyInspector(
            out Component viewer, MonoBehaviour detailProvider = null)
        {
            GameObject canvas = Track(new GameObject("inspector-canvas",
                typeof(RectTransform)));
            viewer = CreateDefinitionViewer(canvas.transform);
            GameObject root = Track(new GameObject("read-only-inspector"));
            Type inspectorType = Type.GetType(
                "UAReadOnlyCardInspector, Assembly-CSharp", true);
            Component inspector = root.AddComponent(inspectorType);
            SetField(inspector, "viewerModal", viewer);
            SetField(inspector, "detailPresenterProvider", detailProvider);
            inspectorType.GetMethod("Awake", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(inspector, null);
            return (IUAReadOnlyCardInspector)inspector;
        }

        private Component CreateDefinitionViewer(Transform parent)
        {
            GameObject root = Track(new GameObject("Under Card Viewer",
                typeof(RectTransform), typeof(CanvasGroup)));
            root.transform.SetParent(parent, false);
            Type modalType = Type.GetType(
                "UACardSelectionModalUI, Assembly-CSharp");
            Type optionType = Type.GetType(
                "UACardSelectionOptionUI, Assembly-CSharp");
            Assert.That(modalType, Is.Not.Null);
            Assert.That(optionType, Is.Not.Null);
            Component modal = root.AddComponent(modalType);
            SetField(modal, "canvasGroup", root.GetComponent<CanvasGroup>());
            SetField(modal, "titleText", TmpChild(root, "Title"));
            SetField(modal, "descriptionText", TmpChild(root, "Description"));
            SetField(modal, "selectedCountText", TmpChild(root, "Count"));
            SetField(modal, "cardGridContent", Child(root, "Cards"));
            SetField(modal, "cancelButton", ButtonChild(root, "Cancel"));
            SetField(modal, "confirmButton", ButtonChild(root, "Confirm"));
            GameObject option = Track(new GameObject("Viewer Option",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                typeof(Button)));
            Component optionPrefab = option.AddComponent(optionType);
            SetField(optionPrefab, "cardImage", option.GetComponent<Image>());
            SetField(optionPrefab, "button", option.GetComponent<Button>());
            Texture2D texture = Track(new Texture2D(1, 1));
            Sprite cardBack = Track(Sprite.Create(texture,
                new Rect(0, 0, 1, 1), Vector2.zero));
            SetField(optionPrefab, "unresolvedCardBack", cardBack);
            SetField(modal, "optionPrefab", optionPrefab);
            return modal;
        }

        private Component CreateZonePanel(string panelKey, Component modal,
            out Button graveyard, out Button removed)
        {
            GameObject root = Track(new GameObject(panelKey + " Zone Panel"));
            Type panelType = Type.GetType(
                "UAAuthoritativeZonePanelUI, Assembly-CSharp", true);
            Component panel = root.AddComponent(panelType);
            graveyard = ButtonChild(root, "Graveyard");
            removed = ButtonChild(root, "Removed");
            SetField(panel, "panelKey", panelKey);
            SetField(panel, "modalUI", modal);
            SetField(panel, "graveyardButton", graveyard);
            SetField(panel, "removeAreaButton", removed);
            panelType.GetMethod("Awake", BindingFlags.Instance |
                BindingFlags.NonPublic).Invoke(panel, null);
            return panel;
        }

        private void EnsureCardDefinitions(params string[] definitionIds)
        {
            Type databaseType = Type.GetType(
                "UACardDatabase, Assembly-CSharp", true);
            Component database = databaseType.GetProperty("Instance",
                    BindingFlags.Static | BindingFlags.Public)
                .GetValue(null) as Component;
            if (database == null)
            {
                database = Track(new GameObject("task-4-card-database"))
                    .AddComponent(databaseType);
            }
            FieldInfo templatesField = databaseType.GetField("Templates",
                BindingFlags.Instance | BindingFlags.Public |
                BindingFlags.FlattenHierarchy);
            var templates = (System.Collections.IDictionary)
                templatesField.GetValue(database);
            Type cardType = Type.GetType(
                "UACardTemplate, Assembly-CSharp", true);
            foreach (string definitionId in definitionIds)
            {
                object card = Activator.CreateInstance(cardType);
                cardType.GetField("CardId",
                        BindingFlags.Instance | BindingFlags.Public |
                        BindingFlags.FlattenHierarchy)
                    .SetValue(card, definitionId);
                cardType.GetField("ImageUrl",
                        BindingFlags.Instance | BindingFlags.Public |
                        BindingFlags.FlattenHierarchy)
                    .SetValue(card, "-");
                templates[definitionId] = card;
            }
        }

        private static object[] ViewerOptions(Component modal)
        {
            return ((System.Collections.IEnumerable)GetField<object>(modal,
                "optionUIs")).Cast<object>().ToArray();
        }

        private static IReadOnlyList<string> ViewerDefinitionIds(Component modal)
        {
            return ViewerOptions(modal)
                .Select(option => GetField<string>(option,
                    "authoritativeDefinitionId"))
                .ToArray();
        }

        private T Track<T>(T item) where T : UnityEngine.Object
        {
            cleanup.Add(item);
            return item;
        }

        private static Transform Child(GameObject parent, string name,
            int slots = 0)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(parent.transform);
            for (int index = 0; index < slots; index++)
            {
                GameObject slot = new GameObject("Slot" + index);
                slot.transform.SetParent(child.transform);
            }
            return child.transform;
        }

        private static RectTransform RectChild(GameObject parent, string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent.transform, false);
            return child.GetComponent<RectTransform>();
        }

        private static Text TextChild(GameObject parent, string name)
        {
            GameObject child = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Text));
            child.transform.SetParent(parent.transform);
            return child.GetComponent<Text>();
        }

        private static TMP_Text TmpChild(GameObject parent, string name)
        {
            GameObject child = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            child.transform.SetParent(parent.transform, false);
            return child.GetComponent<TMP_Text>();
        }

        private static Button ButtonChild(GameObject parent, string name)
        {
            GameObject child = new GameObject(name, typeof(RectTransform),
                typeof(CanvasRenderer), typeof(Image), typeof(Button));
            child.transform.SetParent(parent.transform, false);
            return child.GetComponent<Button>();
        }

        private static void AssertZoneHas(Transform root, string safeKey)
        {
            Assert.That(FindPresented(root, safeKey), Is.Not.Null,
                $"Expected {safeKey} below {root.name}.");
        }

        private static void AssertBadge(Transform root, int slot,
            string text, Color color)
        {
            UABoardBpBadge badge = root.GetChild(slot)
                .GetComponentInChildren<UABoardBpBadge>(true);
            Assert.That(badge, Is.Not.Null);
            TMP_Text label = badge.GetComponentInChildren<TMP_Text>(true);
            Assert.That(label.text, Is.EqualTo(text));
            Assert.That(label.color, Is.EqualTo(color));
            Assert.That(badge.transform.localRotation,
                Is.EqualTo(Quaternion.identity));
        }

        private static int ActiveHandVisuals(Transform root, string prefix)
        {
            return root.GetComponentsInChildren<Transform>(true)
                .Count(item => item.gameObject.activeSelf &&
                    item.name.StartsWith(prefix, StringComparison.Ordinal));
        }

        private static int ActivePreviewCount(Transform root)
        {
            return root.Cast<Transform>().Count(item =>
                item.gameObject.activeSelf && item.name != "Label" &&
                item.name != "Count");
        }

        private static void PointerClick(EventSystem eventSystem,
            RectTransform target)
        {
            var pointer = new PointerEventData(eventSystem)
            {
                position = RectTransformUtility.WorldToScreenPoint(null,
                    target.TransformPoint(target.rect.center)),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            eventSystem.RaycastAll(pointer, hits);
            GameObject first = hits.FirstOrDefault().gameObject;
            GameObject handler = first != null
                ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(first)
                : null;
            bool reachedTarget = handler != null &&
                (handler == target.gameObject ||
                 handler.transform.IsChildOf(target));
            Assert.That(reachedTarget, Is.True,
                $"The first UI raycast did not reach " +
                $"{target.gameObject.name}. Hits: " +
                string.Join(" > ", hits.Select(item =>
                    item.gameObject.name)));
            ExecuteEvents.Execute(handler, pointer,
                ExecuteEvents.pointerClickHandler);
        }

        private static Transform FindPresented(Transform root, string safeKey)
        {
            return root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(item => item.name == safeKey);
        }

        private static GameObject ActionButton(UABattlePresenter presenter,
            string name)
        {
            return ActionButton(presenter.transform, name);
        }

        private static GameObject ActionMenuRoot(UABattlePresenter presenter)
        {
            UAFieldCardActionMenu menu = GetField<UAFieldCardActionMenu>(
                presenter, "fieldActionMenu");
            Assert.That(menu, Is.Not.Null, "Action menu was not created.");
            return menu.gameObject;
        }

        private static GameObject ActionButton(Transform root, string name)
        {
            Button button = root.GetComponentsInChildren<Button>(true)
                .FirstOrDefault(item => item.name == name);
            Assert.That(button, Is.Not.Null, $"Missing action button {name}.");
            return button.gameObject;
        }

        private static ZoneSnapshot Zone(params CardSnapshot[] cards)
        {
            return new ZoneSnapshot(cards.Length, cards);
        }

        private static ZoneSnapshot EmptyZone()
        {
            return new ZoneSnapshot(0, Array.Empty<CardSnapshot>());
        }

        private static bool EnabledOutline(Transform visual)
        {
            Image border = visual?.Find("ActionableOutline")
                ?.GetComponent<Image>();
            return border != null && border.enabled;
        }

        private static void AssertActionableOutline(Transform root,
            string key, Color expectedColor)
        {
            Transform visual = FindPresented(root, key);
            Assert.That(visual, Is.Not.Null);
            Transform borderTransform = visual.Find("ActionableOutline");
            Assert.That(borderTransform, Is.Not.Null);
            Image border = borderTransform.GetComponent<Image>();
            Assert.That(border, Is.Not.Null);
            Assert.That(border.enabled, Is.True);
            Assert.That(border.color, Is.EqualTo(expectedColor));
            Assert.That(border.raycastTarget, Is.False);
            Assert.That(borderTransform.GetSiblingIndex(), Is.Zero);
            RectTransform rect = (RectTransform)borderTransform;
            Assert.That(rect.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(rect.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(rect.offsetMin,
                Is.EqualTo(new Vector2(-5f, -5f)));
            Assert.That(rect.offsetMax,
                Is.EqualTo(new Vector2(5f, 5f)));
        }

        [TestCase(0, "VICTORY")]
        [TestCase(1, "DEFEAT")]
        public void TerminalSnapshotUsesLocalSeatPerspective(int winner,
            string expectedTitle)
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAMatchResultDialog dialog =
                UAMatchResultDialogFixtureFactory.Create();
            Track(dialog.gameObject);
            SetField(fixture.Presenter, "matchResultDialog", dialog);
            fixture.Presenter.ConfigureLocalPlayer(new PlayerId(0));

            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(1, Player(0),
                Player(1), outcome: winner == 0
                    ? MatchOutcome.PlayerZeroWon
                    : MatchOutcome.PlayerOneWon,
                winner: new PlayerId(winner)));

            Assert.That(dialog.IsShowing, Is.True);
            Assert.That(GetField<TMP_Text>(dialog, "titleText").text,
                Is.EqualTo(expectedTitle));
            Assert.That(fixture.Presenter.AllowsInteraction, Is.False);
        }

        [Test]
        public void TerminalSnapshotWithoutWinnerLocksAndDoesNotGuess()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAMatchResultDialog dialog =
                UAMatchResultDialogFixtureFactory.Create();
            Track(dialog.gameObject);
            SetField(fixture.Presenter, "matchResultDialog", dialog);
            UAInputCommandAdapter adapter = fixture.Presenter.gameObject
                .AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter effect = fixture.Presenter.gameObject
                .AddComponent<UAEffectSessionPresenter>();
            SetField(fixture.Presenter, "inputAdapter", adapter);
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            adapter.SetInputEnabled(true);
            effect.SetInteractionEnabled(true);
            LogAssert.Expect(LogType.Error,
                "[UABattlePresenter] Terminal snapshot has no winner.");

            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(1, Player(0),
                Player(1), outcome: MatchOutcome.PlayerZeroWon,
                winner: null));

            Assert.That(adapter.InputEnabled, Is.False);
            Assert.That(effect.InteractionEnabled, Is.False);
            Assert.That(dialog.IsShowing, Is.False);
        }

        [UnityTest]
        public IEnumerator TerminalResultWaitsForFinalAnimationAndShowsOnce()
        {
            PresenterFixture fixture = CreateEntryPresenterFixture();
            UAMatchResultDialog dialog =
                UAMatchResultDialogFixtureFactory.Create();
            Track(dialog.gameObject);
            SetField(fixture.Presenter, "matchResultDialog", dialog);
            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(1,
                Player(0, hand: Zone(EntryCard("final-entry", CardZone.Hand))),
                Player(1)));

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(EntryCard("final-entry",
                    CardZone.FrontLine))), Player(1),
                outcome: MatchOutcome.PlayerOneWon,
                winner: new PlayerId(1)));

            UACombatAnimationController animation = fixture.Presenter
                .GetComponent<UACombatAnimationController>();
            Assert.That(animation.IsPlaying, Is.True);
            Assert.That(dialog.IsShowing, Is.False);
            yield return FinishEntryQueue(animation);
            Assert.That(dialog.IsShowing, Is.True);
            dialog.CollapsiblePanel.Collapse();

            fixture.Presenter.ApplySnapshot(Snapshot(2,
                Player(0, front: Zone(EntryCard("final-entry",
                    CardZone.FrontLine))), Player(1),
                outcome: MatchOutcome.PlayerOneWon,
                winner: new PlayerId(1)));

            Assert.That(dialog.CollapsiblePanel.IsCollapsed, Is.True);
        }

        [Test]
        public void MatchResultHidesForNewMatchAndPresenterLifecycle()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAMatchResultDialog dialog =
                UAMatchResultDialogFixtureFactory.Create();
            Track(dialog.gameObject);
            SetField(fixture.Presenter, "matchResultDialog", dialog);
            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(1, Player(0),
                Player(1), outcome: MatchOutcome.PlayerZeroWon,
                winner: new PlayerId(0), matchId: "finished"));
            Assert.That(dialog.IsShowing, Is.True);

            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(1, Player(0),
                Player(1), matchId: "next"));
            Assert.That(dialog.IsShowing, Is.False);

            fixture.Presenter.ApplyRecoverySnapshot(Snapshot(2, Player(0),
                Player(1), outcome: MatchOutcome.PlayerZeroWon,
                winner: new PlayerId(0), matchId: "next"));
            fixture.Presenter.enabled = false;
            Assert.That(dialog.IsShowing, Is.False);
        }

        [Test]
        public void DestroyedResultDialogDoesNotLeakPresenterPanelHandlers()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            UAMatchResultDialog dialog =
                UAMatchResultDialogFixtureFactory.Create();
            Track(dialog.gameObject);
            SetField(fixture.Presenter, "matchResultDialog", dialog);

            UnityEngine.Object.DestroyImmediate(dialog.gameObject);
            UnityEngine.Object.DestroyImmediate(fixture.Presenter.gameObject);

            UAMatchResultDialog probe =
                UAMatchResultDialogFixtureFactory.Create();
            Track(probe.gameObject);
            Assert.DoesNotThrow(() => probe.CollapsiblePanel.BeginOperation(
                "probe", "Probe"));
        }

        [Test]
        public void ResetAndReconcileTolerateDestroyedAttackEndDialog()
        {
            UAEffectSessionPresenter presenter = Track(new GameObject(
                "effect-presenter")).AddComponent<UAEffectSessionPresenter>();
            UAYesNoConfirmationDialog dialog =
                UAYesNoConfirmationDialog.Create(Track(new GameObject(
                    "attack-end-host", typeof(RectTransform))).transform,
                    "Attack End");
            SetField(presenter, "attackEndDialog", dialog);

            UnityEngine.Object.DestroyImmediate(dialog.gameObject);

            Assert.DoesNotThrow(presenter.ResetForNewMatch);
            Assert.DoesNotThrow(() => presenter.ApplySnapshot(null,
                new PlayerId(0)));
        }

        [Test]
        public void SelectionAdapterCloseToleratesDestroyedModal()
        {
            Type adapterType = Type.GetType(
                "UAAuthoritativeSelectionViewAdapter, Assembly-CSharp", true);
            Type modalType = Type.GetType(
                "UACardSelectionModalUI, Assembly-CSharp", true);
            Component adapter = Track(new GameObject("selection-adapter"))
                .AddComponent(adapterType);
            Component modal = Track(new GameObject(
                    "selection-modal", typeof(RectTransform)))
                .AddComponent(modalType);
            SetField(adapter, "modalUI", modal);
            modalType.GetProperty("CurrentViewerKey")
                .SetValue(modal, "viewer");

            UnityEngine.Object.DestroyImmediate(modal.gameObject);

            Assert.DoesNotThrow(
                () => ((IUAEffectCardSelectionView)adapter).Close());
        }

        private static void AssertNoEnabledOutline(Transform root, string key)
        {
            Transform visual = FindPresented(root, key);
            Assert.That(visual, Is.Not.Null);
            Assert.That(EnabledOutline(visual), Is.False);
        }

        private static CardLayerSnapshot Layer(string instanceId,
            string definitionId, string backToken, int owner)
        {
            return new CardLayerSnapshot(instanceId, definitionId, backToken,
                new PlayerId(owner), new PlayerId(owner));
        }

        private static CardSnapshot Card(string instanceId, string definitionId,
            string backToken, int owner, CardZone zone, int slot,
            CardOrientation orientation = CardOrientation.Active,
            IEnumerable<CardLayerSnapshot> raid = null,
            IEnumerable<CardLayerSnapshot> attachments = null,
            int? printedBP = null, int? currentBP = null)
        {
            return new CardSnapshot(instanceId, definitionId, backToken,
                new PlayerId(owner), new PlayerId(owner), zone, slot,
                orientation, raid != null, raid, attachments,
                Array.Empty<CardModifierSnapshot>(), printedBP, currentBP);
        }

        private static PlayerStateSnapshot Player(int id, int maxAp = 3,
            int availableAp = 3, ZoneSnapshot deck = null,
            ZoneSnapshot hand = null, ZoneSnapshot life = null,
            ZoneSnapshot revealed = null, ZoneSnapshot front = null,
            ZoneSnapshot energy = null, ZoneSnapshot outside = null,
            ZoneSnapshot removed = null, int generatedEnergyTotal = 0)
        {
            return new PlayerStateSnapshot(new PlayerId(id), maxAp, availableAp,
                generatedEnergyTotal, 1, deck ?? EmptyZone(), hand ?? EmptyZone(),
                life ?? EmptyZone(), revealed ?? EmptyZone(),
                front ?? EmptyZone(), energy ?? EmptyZone(),
                outside ?? EmptyZone(), removed ?? EmptyZone());
        }

        private static PlayerSnapshot Snapshot(long revision,
            PlayerStateSnapshot zero, PlayerStateSnapshot one,
            UAPhase phase = UAPhase.Main, PlayerId? active = null,
            MatchOutcome outcome = MatchOutcome.InProgress,
            PlayerId? winner = null, PendingDecisionSnapshot decision = null,
            IEnumerable<RevealedIdentitySnapshot> revealedIdentities = null,
            IEnumerable<PlayerSnapshotEvent> events = null,
            PendingAttackSnapshot pendingAttack = null,
            EffectSessionSnapshot effectSession = null,
            AttackStep attackStep = AttackStep.None,
            string matchId = "presentation-test",
            IEnumerable<string> playableHand = null,
            IEnumerable<string> activatableMain = null,
            AttackEndQueueSnapshot pendingAttackEnd = null)
        {
            return new PlayerSnapshot(matchId, revision, 2,
                active ?? new PlayerId(0), phase, attackStep, outcome,
                winner, new[] { zero, one }, decision, pendingAttack, null,
                effectSession, Array.Empty<TimedEffectSnapshot>(),
                revealedIdentities, events, pendingAttackEnd, playableHand,
                activatableMain);
        }

        private static string RaidToken(RaidTriggerChoice choice,
            string body = null, string replacement = null) =>
            RaidTriggerChoiceTokenCodec.Encode(choice, body, replacement);

        private static EffectSessionSnapshot RaidSession(string id, params string[] tokens) =>
            CreateCardSession(id, EffectSessionKind.RaidTriggerChoice, "raid",
                EffectChoiceKind.Option, false, tokens.Select(token =>
                    new EffectSessionCandidateSnapshot(token, null, token)).ToArray());

        private RaidPresenterFixture CreateRaidWizardFixture(bool energyBody, int frontCount)
        {
            GameObject owner = Track(new GameObject("raid-presenter"));
            var ui = new RaidPresenterFixture
            {
                Presenter = owner.AddComponent<UAEffectSessionPresenter>(),
                SessionRoot = Track(new GameObject("session-root")),
                CandidateRoot = Track(new GameObject("candidates")).transform
            };
            UAInputCommandAdapter adapter = owner.AddComponent<UAInputCommandAdapter>();
            adapter.Configure(ui.Commands.Add, 0);
            SetField(ui.Presenter, "inputAdapter", adapter);
            SetField(ui.Presenter, "sessionRoot", ui.SessionRoot);
            SetField(ui.Presenter, "candidateRoot", ui.CandidateRoot);
            SetField(ui.Presenter, "cardSelectionView", ui.CardView);
            SetField(ui.Presenter, "optionSelectionView", ui.OptionView);
            var front = Enumerable.Range(0, frontCount).Select(i => Card(
                "replacement-" + i, "DEF/FRONT-" + i, null, 0, CardZone.FrontLine, i)).ToList();
            CardSnapshot body = Card("body", "DEF/BODY", null, 0,
                energyBody ? CardZone.EnergyLine : CardZone.FrontLine, 0);
            if (!energyBody) front.Add(body);
            ui.Board = Snapshot(1, Player(0, front: new ZoneSnapshot(front.Count, front),
                energy: energyBody ? new ZoneSnapshot(1, new[] { body }) : EmptyZone()), Player(1));
            var tokens = new List<string>
            {
                RaidToken(RaidTriggerChoice.AddToHand),
                RaidToken(RaidTriggerChoice.SendToSideline),
                RaidToken(RaidTriggerChoice.PerformRaidStay, "body")
            };
            if (energyBody)
            {
                if (frontCount == 4)
                    tokens.AddRange(front.Select(card => RaidToken(
                        RaidTriggerChoice.PerformRaidMoveToFront, "body", card.InstanceId)));
                else
                    tokens.Add(RaidToken(RaidTriggerChoice.PerformRaidMoveToFront, "body"));
            }
            ui.Session = RaidSession("raid-session", tokens.ToArray());
            ui.Apply(ui.Session);
            return ui;
        }

        [Test]
        public void ExistingOptionModalIsRaisedAboveOtherPanels()
        {
            GameObject root = Track(new GameObject("canvas-root"));
            GameObject modal = Track(new GameObject("multi-effect-panel"));
            modal.transform.SetParent(root.transform);
            var view = (IUAEffectOptionSelectionView)modal.AddComponent(
                Type.GetType("UAOptionSelectionModalUI, Assembly-CSharp", true));
            Track(new GameObject("other-panel")).transform.SetParent(root.transform);
            view.Open(new UAEffectOptionSelectionRequest("Choose an effect",
                Array.Empty<UAEffectOptionSelectionItem>(), false), _ => { }, () => { });
            Assert.That(modal.transform.GetSiblingIndex(), Is.EqualTo(root.transform.childCount - 1));
        }

        [Test]
        public void RaidSessionWithoutProvidersNeverCreatesLegacyCandidateState()
        {
            GameObject owner = Track(new GameObject("legacy-presenter"));
            var presenter = owner.AddComponent<UAEffectSessionPresenter>();
            GameObject root = Track(new GameObject("session-root"));
            GameObject candidates = Track(new GameObject("candidates"));
            SetField(presenter, "sessionRoot", root);
            SetField(presenter, "candidateRoot", candidates.transform);
            EffectSessionSnapshot session = RaidSession("old", RaidToken(RaidTriggerChoice.AddToHand));
            presenter.ApplySnapshot(session, new PlayerId(0));
            Assert.That(root.activeSelf, Is.False);
            Assert.That(candidates.transform.childCount, Is.Zero);
            Assert.That(GetDictionaryCount(presenter, "candidateViews"), Is.Zero);

            var optionView = new RecordingEffectOptionView();
            var cardView = new RecordingEffectCardView();
            SetField(presenter, "optionSelectionView", optionView);
            SetField(presenter, "cardSelectionView", cardView);
            presenter.ApplySnapshot(session, new PlayerId(0));
            Assert.That(root.activeSelf, Is.False);
            Assert.That(candidates.transform.childCount, Is.Zero);
            Assert.That(GetDictionaryCount(presenter, "candidateViews"), Is.Zero);
            Assert.That(optionView.OpenCount, Is.EqualTo(1));
            Assert.That(cardView.OpenCount, Is.Zero);
        }

        [Test]
        public void RaidWizardIgnoresMalformedAndAmbiguousServerCandidates()
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(false, 0);
            string stay = RaidToken(RaidTriggerChoice.PerformRaidStay, "body");
            ui.Apply(RaidSession("invalid", "invalid-token", stay, "0" + stay,
                RaidToken(RaidTriggerChoice.AddToHand), RaidToken(RaidTriggerChoice.SendToSideline)));
            Assert.That(ui.OptionView.Request, Is.Not.Null);
            Assert.That(ui.OptionView.Request.Options.Select(x => x.Token),
                Is.EqualTo(new[] { "hand", "sideline" }));
            ui.OptionView.Choose("raid");
            Assert.That(ui.CardView.Request, Is.Null);
            Assert.That(ui.Commands, Is.Empty);
        }

        [Test]
        public void RaidWizardRequiresStayMovePairForEnergyBody()
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(false, 0);
            ui.Apply(RaidSession("move-only",
                RaidToken(RaidTriggerChoice.AddToHand),
                RaidToken(RaidTriggerChoice.SendToSideline),
                RaidToken(RaidTriggerChoice.PerformRaidMoveToFront, "body")));

            Assert.That(ui.OptionView.Request.Options.Select(x => x.Token),
                Is.EqualTo(new[] { "hand", "sideline" }));
        }

        [Test]
        public void RaidWizardRejectsMoveCandidateForFrontLineBody()
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(false, 0);
            ui.Apply(RaidSession("front-cannot-move",
                RaidToken(RaidTriggerChoice.AddToHand),
                RaidToken(RaidTriggerChoice.SendToSideline),
                RaidToken(RaidTriggerChoice.PerformRaidStay, "body"),
                RaidToken(RaidTriggerChoice.PerformRaidMoveToFront, "body")));

            Assert.That(ui.OptionView.Request.Options.Select(x => x.Token),
                Is.EqualTo(new[] { "hand", "sideline" }));
            ui.OptionView.Choose("raid");
            Assert.That(ui.CardView.Request, Is.Null);
            Assert.That(ui.Commands, Is.Empty);
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(false, false)]
        public void RaidSessionWithoutBothProvidersFailsClosed(
            bool hasCardProvider, bool hasOptionProvider)
        {
            GameObject owner = Track(new GameObject("partial-raid-presenter"));
            UAEffectSessionPresenter presenter =
                owner.AddComponent<UAEffectSessionPresenter>();
            GameObject sessionRoot = Track(new GameObject("session-root"));
            Transform candidateRoot = Track(new GameObject("candidates")).transform;
            var cardView = new RecordingEffectCardView();
            var optionView = new RecordingEffectOptionView();
            SetField(presenter, "sessionRoot", sessionRoot);
            SetField(presenter, "candidateRoot", candidateRoot);
            if (hasCardProvider)
                SetField(presenter, "cardSelectionView", cardView);
            if (hasOptionProvider)
                SetField(presenter, "optionSelectionView", optionView);

            presenter.ApplySnapshot(RaidSession("partial-raid",
                RaidToken(RaidTriggerChoice.AddToHand),
                RaidToken(RaidTriggerChoice.SendToSideline)),
                new PlayerId(0), Snapshot(1, Player(0), Player(1)));

            Assert.That(sessionRoot.activeSelf, Is.False);
            Assert.That(candidateRoot.childCount, Is.Zero,
                "RAID codec metadata must never enter legacy candidate UI.");
            Assert.That(cardView.OpenCount, Is.Zero);
            Assert.That(optionView.OpenCount, Is.Zero);
        }

        [Test]
        public void BindingRejectionRetriesOnlyCurrentAwaitingPanel()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            GameObject owner = fixture.Presenter.gameObject;
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter effect =
                owner.AddComponent<UAEffectSessionPresenter>();
            var cardView = new RecordingEffectCardView();
            var optionView = new RecordingEffectOptionView();
            SetField(fixture.Presenter, "inputAdapter", adapter);
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            SetField(effect, "inputAdapter", adapter);
            SetField(effect, "cardSelectionView", cardView);
            SetField(effect, "optionSelectionView", optionView);
            var transport = new RejectionBindingTransport();
            using var coordinator = new UANetworkCoordinator(transport, null);
            Assert.That(coordinator.StartClient("127.0.0.1", 7777), Is.True);
            using var binding = new UANetworkBattleBinding(coordinator,
                new PlayerId(0), fixture.Presenter, adapter, effect, null,
                _ => { });
            EffectSessionSnapshot raid = RaidSession("binding-raid",
                RaidToken(RaidTriggerChoice.AddToHand),
                RaidToken(RaidTriggerChoice.SendToSideline));
            transport.ReceiveSnapshot(Snapshot(1, Player(0), Player(1),
                effectSession: raid));
            Action<string> staleRaidChoice = optionView.ChooseCallback;

            optionView.Choose("hand");
            Assert.That(transport.Commands, Has.Count.EqualTo(1));
            Assert.That(optionView.InteractionEnabled, Is.False);
            transport.ReceiveRejection(RejectReason.InvalidSelection);

            Assert.That(optionView.OpenCount, Is.EqualTo(2));
            Assert.That(optionView.InteractionEnabled, Is.True);
            staleRaidChoice("hand");
            Assert.That(transport.Commands, Has.Count.EqualTo(1),
                "The callback from the rejected presentation is stale.");
            transport.ReceiveRejection(RejectReason.InvalidSelection);
            Assert.That(optionView.OpenCount, Is.EqualTo(2),
                "A duplicate stale rejection cannot reopen again.");

            optionView.Choose("hand");
            Assert.That(transport.Commands, Has.Count.EqualTo(2));
            EffectSessionSnapshot ordinary = CreateCardSession(
                "replacement-option", EffectSessionKind.Generic, "option",
                EffectChoiceKind.Option, false,
                new EffectSessionCandidateSnapshot("ordinary", null, "Ordinary"));
            transport.ReceiveSnapshot(Snapshot(2, Player(0), Player(1),
                effectSession: ordinary));
            int replacementOpenCount = optionView.OpenCount;
            transport.ReceiveRejection(RejectReason.InvalidState);
            Assert.That(optionView.OpenCount, Is.EqualTo(replacementOpenCount),
                "A stale RAID rejection cannot restart a replacement session.");

            optionView.Choose("ordinary");
            Assert.That(optionView.InteractionEnabled, Is.False);
            transport.ReceiveRejection(RejectReason.InvalidSelection);
            Assert.That(optionView.InteractionEnabled, Is.True,
                "The rejected current Option panel must become actionable " +
                "again when no replacement snapshot follows.");
            Assert.That(optionView.OpenCount,
                Is.EqualTo(replacementOpenCount + 1));
        }

        [Test]
        public void BindingTerminalSnapshotLocksInputAndEffectSession()
        {
            PresenterFixture fixture = CreatePresenterFixture();
            GameObject owner = fixture.Presenter.gameObject;
            UAInputCommandAdapter adapter =
                owner.AddComponent<UAInputCommandAdapter>();
            UAEffectSessionPresenter effect =
                owner.AddComponent<UAEffectSessionPresenter>();
            var optionView = new RecordingEffectOptionView();
            UAMatchResultDialog dialog =
                UAMatchResultDialogFixtureFactory.Create();
            Track(dialog.gameObject);
            SetField(fixture.Presenter, "inputAdapter", adapter);
            SetField(fixture.Presenter, "effectSessionPresenter", effect);
            SetField(fixture.Presenter, "matchResultDialog", dialog);
            SetField(effect, "inputAdapter", adapter);
            SetField(effect, "optionSelectionView", optionView);
            var transport = new RejectionBindingTransport();
            using var coordinator = new UANetworkCoordinator(transport, null);
            Assert.That(coordinator.StartClient("127.0.0.1", 7777), Is.True);
            using var binding = new UANetworkBattleBinding(coordinator,
                new PlayerId(0), fixture.Presenter, adapter, effect, null,
                _ => { });
            EffectSessionSnapshot pending = CreateCardSession(
                "terminal-option", EffectSessionKind.Generic, "option",
                EffectChoiceKind.Option, false,
                new EffectSessionCandidateSnapshot("ordinary", null,
                    "Ordinary"));

            transport.ReceiveSnapshot(Snapshot(1, Player(0), Player(1),
                outcome: MatchOutcome.PlayerZeroWon,
                winner: new PlayerId(0), effectSession: pending));

            Assert.That(adapter.InputEnabled, Is.False);
            Assert.That(effect.InteractionEnabled, Is.False);
            Assert.That(optionView.OpenCount, Is.Zero);
            Assert.That(dialog.IsShowing, Is.True);
        }

        [Test]
        public void RaidWizardOmitsBodiesMissingFromPublicSnapshot()
        {
            RaidPresenterFixture ui = CreateRaidWizardFixture(false, 0);
            ui.Apply(RaidSession("missing-body",
                RaidToken(RaidTriggerChoice.AddToHand),
                RaidToken(RaidTriggerChoice.SendToSideline),
                RaidToken(RaidTriggerChoice.PerformRaidStay, "missing")));

            Assert.That(ui.OptionView.Request.Options.Select(x => x.Token),
                Is.EqualTo(new[] { "hand", "sideline" }));
        }

        private sealed class RaidPresenterFixture
        {
            internal UAEffectSessionPresenter Presenter;
            internal GameObject SessionRoot;
            internal Transform CandidateRoot;
            internal PlayerSnapshot Board;
            internal EffectSessionSnapshot Session;
            internal readonly RecordingEffectCardView CardView = new();
            internal readonly RecordingEffectOptionView OptionView = new();
            internal readonly List<MatchCommand> Commands = new();

            internal void Apply(EffectSessionSnapshot session)
            {
                Presenter.ApplySnapshot(session, new PlayerId(0), Board);
            }
        }

        private static EffectSessionSnapshot CreateCardSession(string id,
            EffectSessionKind kind,
            params EffectSessionCandidateSnapshot[] candidates)
        {
            return CreateCardSession(id, kind, "legacy",
                EffectChoiceKind.Cards, false, candidates);
        }

        private static EffectSessionSnapshot CreateCardSession(string id,
            EffectSessionKind kind, string stepId, EffectChoiceKind choiceKind,
            bool isOptional,
            params EffectSessionCandidateSnapshot[] candidates)
        {
            string[] stateCandidates = Enumerable.Range(0, candidates.Length)
                .Select(index => "candidate-" + index).ToArray();
            var state = new EffectSessionState(id, new PlayerId(0), 1,
                stateCandidates, kind);
            SetAutoProperty(state, "StepId", stepId);
            SetAutoProperty(state, "ChoiceKind", choiceKind);
            SetAutoProperty(state, "IsOptional", isOptional);
            if (choiceKind == EffectChoiceKind.OrderCards)
            {
                SetAutoProperty(state, "MinimumSelections", candidates.Length);
                SetAutoProperty(state, "MaximumSelections", candidates.Length);
            }
            var view = new EffectSessionView(state,
                candidates.Select(item => new EffectSessionCandidateView(
                    item.Token, item.DefinitionId, item.DisplayText)));
            return new EffectSessionSnapshot(view, null, candidates);
        }

        private static string SnapshotFingerprint(PlayerSnapshot snapshot)
        {
            return $"{snapshot.Revision}|{snapshot.ActivePlayer.Value}|" +
                $"{snapshot.Phase}|{snapshot.Players[0].AvailableActionPoints}|" +
                snapshot.Players[1].AvailableActionPoints;
        }

        private static int GetDictionaryCount(object target, string fieldName)
        {
            object value = GetField<object>(target, fieldName);
            return (int)value.GetType().GetProperty("Count")?.GetValue(value);
        }

        private static string ReadText(UnityEngine.Object target)
        {
            return target?.GetType().GetProperty("text")?.GetValue(target)
                as string;
        }

        private static IEnumerator WaitUntil(Func<bool> condition)
        {
            for (int frame = 0; frame < 100 && !condition(); frame++)
                yield return null;

            Assert.That(condition(), Is.True);
        }

        private static IEnumerator LoadBattleScene()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("UA Battle Zone");
            while (!load.isDone)
                yield return null;
        }

        private static Component FindBattleCardSelectionModal()
        {
            Type modalType = Type.GetType(
                "UACardSelectionModalUI, Assembly-CSharp");
            Assert.That(modalType, Is.Not.Null);
            Type inspectorType = Type.GetType(
                "UAReadOnlyCardInspector, Assembly-CSharp");
            Assert.That(inspectorType, Is.Not.Null);
            GameObject[] roots = SceneManager.GetActiveScene()
                .GetRootGameObjects();
            Component[] modals = roots
                .SelectMany(root => root.GetComponentsInChildren(modalType, true))
                .ToArray();
            Component inspector = roots.SelectMany(root =>
                root.GetComponentsInChildren(inspectorType, true))
                .Single();
            Component main = modals.Single(modal =>
                modal.name == "SelectionModalUI" &&
                !modal.transform.IsChildOf(inspector.transform));
            Component viewer = modals.Single(modal =>
                modal.transform.IsChildOf(inspector.transform));
            Assert.That(modals, Has.Length.EqualTo(2));
            Assert.That(viewer, Is.Not.SameAs(main));
            Assert.That(GetField<Component>(inspector,
                "viewerModal"), Is.SameAs(viewer));
            return main;
        }

        private static void OpenAuthoritativeCandidate(Component modal,
            string definitionId)
        {
            var request = new UAEffectCardSelectionRequest("sleeve-session",
                "Choose", 1, 1, false, false, new[]
                {
                    new UAEffectCardCandidate("opaque-choice", definitionId,
                        "must-not-render")
                });
            modal.GetType().GetMethod("OpenAuthoritative").Invoke(modal,
                new object[]
                {
                    request,
                    new Action<IReadOnlyList<string>>(_ => { }),
                    new Action(() => { })
                });
        }

        private static Component FindSingleAuthoritativeOption(Component modal)
        {
            Type optionType = Type.GetType(
                "UACardSelectionOptionUI, Assembly-CSharp");
            Assert.That(optionType, Is.Not.Null);
            return modal.GetComponentsInChildren(optionType, true).Single();
        }

        private static void SetPublicCandidateArtAddress(string definitionId,
            string imageUrl)
        {
            Type databaseType = Type.GetType("UACardDatabase, Assembly-CSharp");
            Assert.That(databaseType, Is.Not.Null);
            Component database = SceneManager.GetActiveScene()
                .GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren(databaseType, true)).Single();
            FieldInfo templatesField = databaseType.GetField("Templates",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.FlattenHierarchy);
            Assert.That(templatesField, Is.Not.Null);
            System.Collections.IDictionary templates =
                templatesField.GetValue(database) as System.Collections.IDictionary;
            object card = templates?[definitionId];
            Assert.That(card, Is.Not.Null);
            FieldInfo imageUrlField = card.GetType().GetField("ImageUrl",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.FlattenHierarchy);
            Assert.That(imageUrlField, Is.Not.Null);
            imageUrlField.SetValue(card, imageUrl);
        }

        private static void SetAutoProperty(object target, string property,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                $"<{property}>k__BackingField",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Missing property {property}");
            field.SetValue(target, value);
        }

        private static void Subscribe(object target, string eventName,
            Action callback)
        {
            EventInfo eventInfo = target.GetType().GetEvent(eventName);
            Assert.That(eventInfo, Is.Not.Null, $"Missing event {eventName}");
            ParameterExpression[] parameters = eventInfo.EventHandlerType
                .GetMethod("Invoke").GetParameters()
                .Select(item => Expression.Parameter(item.ParameterType))
                .ToArray();
            Delegate handler = Expression.Lambda(eventInfo.EventHandlerType,
                Expression.Invoke(Expression.Constant(callback)), parameters)
                .Compile();
            eventInfo.AddEventHandler(target, handler);
        }

        private static T GetField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Missing field {fieldName}");
            return (T)field.GetValue(target);
        }

        private static void SetField(object target, string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Missing field {fieldName}");
            field.SetValue(target, value);
        }

        private sealed class RecordingArtResolver : IUACardDefinitionArtResolver
        {
            public List<string> Requests { get; } = new();

            public string Address { get; set; }

            public string Resolve(string definitionId)
            {
                Requests.Add(definitionId);
                return Address;
            }
        }

        private sealed class DeferredArtLoader : IAddressableSpriteLoader
        {
            private readonly Dictionary<string,
                List<TaskCompletionSource<SpriteHandle>>> loads = new();

            public int ReleaseCount { get; private set; }

            public Task<SpriteHandle> LoadAsync(string address)
            {
                if (!loads.TryGetValue(address,
                    out List<TaskCompletionSource<SpriteHandle>> requests))
                {
                    requests = new List<TaskCompletionSource<SpriteHandle>>();
                    loads.Add(address, requests);
                }

                var completion = new TaskCompletionSource<SpriteHandle>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                requests.Add(completion);
                return completion.Task;
            }

            public void Release(SpriteHandle handle)
            {
                ReleaseCount++;
            }

            public int LoadCount(string address)
            {
                return loads.TryGetValue(address,
                    out List<TaskCompletionSource<SpriteHandle>> requests)
                    ? requests.Count
                    : 0;
            }

            public void Succeed(string address, Sprite sprite,
                int requestIndex = 0)
            {
                loads[address][requestIndex]
                    .TrySetResult(new SpriteHandle(sprite));
            }

            public void Fail(string address, int requestIndex = 0)
            {
                loads[address][requestIndex].TrySetException(
                    new InvalidOperationException("Test sprite failure."));
            }
        }

        private sealed class RecordingDetailPresenter : IUACardDetailPresenter
        {
            public List<string> Requests { get; } = new();

            public void ShowDetail(string definitionId) =>
                Requests.Add(definitionId);
        }

        private sealed class RecordingEffectCardView :
            IUAEffectCardSelectionView
        {
            public UAEffectCardSelectionRequest Request { get; private set; }
            public Action<IReadOnlyList<string>> Confirm { get; private set; }
            public Action Cancel { get; private set; }
            public int CloseCount { get; private set; }
            public bool InteractionEnabled { get; private set; } = true;
            public int OpenCount { get; private set; }
            public bool IsOpen { get; private set; }

            public void Open(UAEffectCardSelectionRequest request,
                Action<IReadOnlyList<string>> confirm, Action cancel)
            {
                OpenCount++;
                IsOpen = true;
                Request = request;
                Confirm = confirm;
                Cancel = cancel;
            }

            public void SetInteractionEnabled(bool enabled) =>
                InteractionEnabled = enabled;

            public void Close()
            {
                CloseCount++;
                IsOpen = false;
            }
        }

        private sealed class RecordingEffectCardAnimationView :
            IUAEffectCardSelectionView,
            IUAEffectCardSelectionAnimationSource
        {
            private readonly Func<string, GameObject> createVisual;

            internal RecordingEffectCardAnimationView(Transform animationRoot,
                Func<string, GameObject> createVisual)
            {
                AnimationRoot = animationRoot;
                this.createVisual = createVisual;
            }

            internal Dictionary<string, GameObject> Visuals { get; } =
                new(StringComparer.Ordinal);
            internal Action<IReadOnlyList<string>> Confirm { get; private set; }
            internal Action Cancel { get; private set; }
            internal bool InteractionEnabled { get; private set; } = true;
            internal UAEffectCardSelectionRequest Request { get; private set; }
            internal bool IsOpen { get; private set; }
            internal int OpenCount { get; private set; }
            public Transform AnimationRoot { get; }

            public void Open(UAEffectCardSelectionRequest request,
                Action<IReadOnlyList<string>> confirm, Action cancel)
            {
                Request = request;
                IsOpen = true;
                OpenCount++;
                Visuals.Clear();
                foreach (UAEffectCardCandidate candidate in request.Candidates)
                    Visuals[candidate.Token] = createVisual(candidate.Token);
                Confirm = confirm;
                Cancel = cancel;
                InteractionEnabled = true;
            }

            public void SetInteractionEnabled(bool enabled) =>
                InteractionEnabled = enabled;

            public void Close()
            {
                IsOpen = false;
                Visuals.Clear();
                Confirm = null;
                Cancel = null;
            }

            public bool TryGetCandidateVisual(string token,
                out GameObject visual) => Visuals.TryGetValue(token, out visual);
        }

        private sealed class RecordingEffectOptionView :
            IUAEffectOptionSelectionView
        {
            private Action<string> choose;
            private Action cancel;

            public UAEffectOptionSelectionRequest Request { get; private set; }
            public bool InteractionEnabled { get; private set; } = true;
            public int CloseCount { get; private set; }
            public int OpenCount { get; private set; }
            public Action<string> ChooseCallback => choose;
            public bool IsOpen { get; private set; }

            public void Open(UAEffectOptionSelectionRequest request,
                Action<string> onSelected, Action onCancel)
            {
                OpenCount++;
                IsOpen = true;
                Request = request;
                choose = onSelected;
                cancel = onCancel;
            }

            public void SetInteractionEnabled(bool enabled) =>
                InteractionEnabled = enabled;

            public void Close()
            {
                CloseCount++;
                IsOpen = false;
            }

            public void Choose(string token) => choose?.Invoke(token);
            public void Cancel() => cancel?.Invoke();
        }

        private sealed class RejectionBindingTransport : IUANetworkTransport
        {
            public bool AttachHost() => IsHost;
            public bool AttachClient() => IsClient;
            public void SetExternalReconnectHandler(Func<bool> handler) { }
            public ulong ServerClientId => 0;
            public bool IsHost => false;
            public bool IsClient { get; private set; }
            public List<byte[]> Commands { get; } = new();
            public event Action<ulong> ClientConnected;
            public event Action<ulong> ClientDisconnected;
            public event Action<ulong, byte[]> CommandReceived;
            public event Action<ulong, byte[]> SnapshotReceived;
            public event Action<ulong, byte[]> RejectionReceived;
            public event Action<ulong, UAReconnectMessage>
                ReconnectMessageReceived;

            public bool StartHost(ushort port) => false;

            public bool StartClient(string address, ushort port)
            {
                IsClient = !string.IsNullOrWhiteSpace(address) && port != 0;
                return IsClient;
            }

            public bool SendCommandToServer(byte[] payload)
            {
                Commands.Add(payload);
                return true;
            }

            public void SendSnapshot(ulong clientId, byte[] payload)
            {
            }

            public void SendRejection(ulong clientId, byte[] payload)
            {
            }

            public bool SendReconnectToServer(UAReconnectMessage message) =>
                false;

            public bool SendReconnect(ulong clientId,
                UAReconnectMessage message) => false;

            public bool RestartClient() => false;

            public void DisconnectClient(ulong clientId)
            {
            }

            public void ReceiveSnapshot(PlayerSnapshot snapshot,
                IReadOnlyList<MatchEvent> events = null) =>
                SnapshotReceived?.Invoke(ServerClientId,
                    NetworkDtoMapper.SerializeSnapshot(snapshot,
                        new PlayerId(0), events ?? Array.Empty<MatchEvent>()));

            public void ReceiveRejection(RejectReason reason) =>
                RejectionReceived?.Invoke(ServerClientId,
                    NetworkDtoMapper.SerializeRejection(reason));

            public void Dispose()
            {
            }
        }

        private sealed class RecordingZonePanel :
            IUAAuthoritativeZonePanelView
        {
            public UAPublicZonePanelView Last { get; private set; }

            public void Apply(UAPublicZonePanelView view) => Last = view;
        }

        private sealed class RecordingCardTypeResolver : IUALocalCardTypeResolver
        {
            private readonly IReadOnlyDictionary<string, CardType> types;

            public RecordingCardTypeResolver(
                IReadOnlyDictionary<string, CardType> types)
            {
                this.types = types;
            }

            public CardType ResolveCardType(string definitionId) =>
                types[definitionId];
        }

        private sealed class PresenterFixture
        {
            public UABattlePresenter Presenter;
            public Transform PlayerHand;
            public Transform PlayerLife;
            public Transform PlayerRevealed;
            public Transform PlayerFront;
            public Transform PlayerEnergy;
            public Transform PlayerDeck;
            public Transform PlayerOutside;
            public Transform PlayerRemoved;
            public Transform OpponentHand;
            public Transform OpponentLife;
            public Transform OpponentRevealed;
            public Transform OpponentFront;
            public Transform OpponentEnergy;
            public Transform OpponentDeck;
            public Transform OpponentOutside;
            public Transform OpponentRemoved;
            public Text LocalAp;
            public Text LocalEnergy;
            public Text OpponentAp;
            public Text Status;
            public Text EventLog;

            public IEnumerable<Transform> LineRoots()
            {
                yield return PlayerFront;
                yield return PlayerEnergy;
                yield return OpponentFront;
                yield return OpponentEnergy;
            }

            public IEnumerable<(string, object)> Bindings()
            {
                yield return ("playerHand", PlayerHand);
                yield return ("playerLife", PlayerLife);
                yield return ("playerRevealedLife", PlayerRevealed);
                yield return ("playerFrontLine", PlayerFront);
                yield return ("playerEnergyLine", PlayerEnergy);
                yield return ("playerDeck", PlayerDeck);
                yield return ("playerOutside", PlayerOutside);
                yield return ("playerRemoved", PlayerRemoved);
                yield return ("opponentHand", OpponentHand);
                yield return ("opponentLife", OpponentLife);
                yield return ("opponentRevealedLife", OpponentRevealed);
                yield return ("opponentFrontLine", OpponentFront);
                yield return ("opponentEnergyLine", OpponentEnergy);
                yield return ("opponentDeck", OpponentDeck);
                yield return ("opponentOutside", OpponentOutside);
                yield return ("opponentRemoved", OpponentRemoved);
                yield return ("localActionPointsText", LocalAp);
                yield return ("localEnergyText", LocalEnergy);
                yield return ("opponentActionPointsText", OpponentAp);
                yield return ("matchStatusText", Status);
                yield return ("eventLogText", EventLog);
            }
        }
    }
}
