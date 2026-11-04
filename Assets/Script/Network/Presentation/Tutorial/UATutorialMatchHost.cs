using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;

public interface IUATutorialBattleView
{
    bool AllowsInteraction { get; }
    void ConfigureLocalPlayer(PlayerId player);
    void ApplyEvents(IReadOnlyList<MatchEvent> events);
    void ApplySnapshot(PlayerSnapshot snapshot, bool recovery);
    void SetInteractionEnabled(bool enabled);
}

/// <summary>Offline tutorial authority. Every action crosses the normal command processor.</summary>
public sealed class UATutorialMatchHost : IDisposable
{
    private static readonly PlayerId LocalPlayer = new PlayerId(0);
    private readonly MatchState state;
    private readonly UATutorialDirector director;
    private readonly UATutorialOpponent opponent;
    private readonly IUATutorialBattleView view;
    private readonly Action<string> logError;
    private readonly MatchCommandProcessor processor = new();
    private readonly string actionPrefix = "tutorial-" + Guid.NewGuid().ToString("N");
    private long actionSequence;
    private bool paused;
    private bool disposed;
    private bool submitting;

    public UATutorialMatchHost(MatchState state, UABattlePresenter presenter,
        UAInputCommandAdapter inputAdapter, UAEffectSessionPresenter effectPresenter,
        UAInMemoryMatchHost inMemoryHost)
        : this(state, new UATutorialDirector(), new UATutorialOpponent(),
            new BattleView(presenter, inputAdapter, effectPresenter, inMemoryHost),
            sink => inputAdapter.Configure(sink, 0))
    {
        CommandRejected += inputAdapter.NotifyCommandRejected;
        CommandRejected += effectPresenter.NotifyCommandRejected;
    }

    internal UATutorialMatchHost(MatchState state, UATutorialDirector director,
        UATutorialOpponent opponent, IUATutorialBattleView view,
        Action<Action<MatchCommand>> configureCommandSink, Action<string> logError = null)
    {
        this.state = state ?? throw new ArgumentNullException(nameof(state));
        this.director = director ?? throw new ArgumentNullException(nameof(director));
        this.opponent = opponent ?? throw new ArgumentNullException(nameof(opponent));
        this.view = view ?? throw new ArgumentNullException(nameof(view));
        this.logError = logError ?? (message => UnityEngine.Debug.LogError(message));
        if (configureCommandSink == null)
            throw new ArgumentNullException(nameof(configureCommandSink));
        view.ConfigureLocalPlayer(LocalPlayer);
        configureCommandSink(SubmitPlayer);
        LastSnapshot = PlayerSnapshotBuilder.Build(state, LocalPlayer);
        director.ObserveAcceptedSnapshot(LastSnapshot);
        Publish(Array.Empty<MatchEvent>(), recovery: true);
    }

    public PlayerSnapshot LastSnapshot { get; private set; }
    public UATutorialViewState CurrentView => director.View;
    public event Action<UATutorialViewState> ViewChanged;
    public event Action<string> FeedbackRequested;
    public event Action<RejectReason> CommandRejected;

    public void SubmitPlayer(MatchCommand command)
    {
        if (disposed || paused || submitting || Terminal || !view.AllowsInteraction)
            return;
        UATutorialCommandDecision gate = director.EvaluatePlayerCommand(command, LastSnapshot);
        if (!gate.Allowed)
        {
            Publish(Array.Empty<MatchEvent>(), recovery: true);
            FeedbackRequested?.Invoke(gate.Feedback);
            return;
        }
        Submit(LocalPlayer, command, system: false);
    }

    public void ContinueLesson()
    {
        if (disposed || paused || submitting || Terminal)
            return;
        director.TryContinue(LastSnapshot);
        PublishView();
    }

    public void RetryCurrentStep()
    {
        if (disposed || paused || submitting)
            return;
        director.RetryStep();
        Publish(Array.Empty<MatchEvent>(), recovery: true);
    }

    public void SetPaused(bool value)
    {
        if (disposed)
            return;
        paused = value;
        PublishView();
    }

    public void Tick(bool presentationReady)
    {
        if (disposed)
            return;
        RefreshInteraction(director.View);
        if (paused || submitting || Terminal || !presentationReady ||
            !view.AllowsInteraction)
            return;

        // Seat 0 tutorial decisions are system actions, never player-gate exceptions.
        MatchCommand command = LocalAutomation();
        PlayerId actor = LocalPlayer;
        if (command == null)
        {
            if (!director.View.InputBlocked || director.View.ShowRecovery || director.View.ShowContinue)
                return;
            actor = new PlayerId(1);
            try
            {
                command = opponent.NextCommand(state, director.CurrentStep);
            }
            catch (InvalidOperationException error)
            {
                FailSystem(null, error.ToString());
                Publish(Array.Empty<MatchEvent>(), recovery: true);
                return;
            }
        }
        if (command != null)
            Submit(actor, command, system: true);
        else
            PublishView();
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        view.SetInteractionEnabled(false);
        ViewChanged = null;
        FeedbackRequested = null;
        CommandRejected = null;
    }

    private bool Terminal => director.CurrentStep == UATutorialStep.Complete ||
        director.CurrentStep == UATutorialStep.Failed;

    private MatchCommand LocalAutomation()
    {
        if (director.View.ShowRecovery)
            return null;
        if (director.CurrentStep == UATutorialStep.MoveToFront &&
            LastSnapshot.PendingDecision?.Player == LocalPlayer &&
            LastSnapshot.PendingDecision.Kind == DecisionKind.ExtraDraw &&
            LastSnapshot.Players.Single(player => player.Id == LocalPlayer).TurnsStarted == 2)
            return new DecideExtraDrawCommand(false);

        EffectSessionSnapshot session = LastSnapshot.PendingEffectSession;
        if (director.CurrentStep != UATutorialStep.ObserveDrawTrigger ||
            session == null || session.Owner != LocalPlayer || session.Candidates.Count != 1)
            return null;
        if (session.RuleId == "system.life-card.choose")
            return new ChooseCardsCommand(session.Id, new[] { session.Candidates[0].Token });
        if (session.RuleId == "system.life-trigger.confirm-activation")
            return new ChooseOptionCommand(session.Id, session.Candidates[0].Token);
        return null;
    }

    private void Submit(PlayerId actor, MatchCommand command, bool system)
    {
        submitting = true;
        try
        {
            var envelope = new MatchCommandEnvelope(state.MatchId,
                $"{actionPrefix}-{++actionSequence}", state.Revision, command);
            CommandResult result = processor.Process(state, actor, envelope);
            if (!result.Accepted)
            {
                if (system)
                    FailSystem(command, result.Reason.ToString());
                else
                    director.NotifyRejected();
                CommandRejected?.Invoke(result.Reason);
                Publish(Array.Empty<MatchEvent>(), recovery: true);
                return;
            }
            Publish(result.Events);
        }
        finally { submitting = false; }
    }

    private void FailSystem(MatchCommand command, string reason)
    {
        if (director.CurrentStep == UATutorialStep.Failed) return;
        logError($"TutorialFatal step={director.CurrentStep} revision={LastSnapshot.Revision} " +
            $"commandType={command?.CommandType.ToString() ?? "None"} reason={reason}");
        director.Fail();
    }

    private void Publish(IReadOnlyList<MatchEvent> events, bool recovery = false)
    {
        PlayerSnapshot snapshot = PlayerSnapshotBuilder.Build(state, LocalPlayer);
        view.ApplyEvents(events);
        LastSnapshot = snapshot;
        view.ApplySnapshot(snapshot, recovery);
        if (!recovery)
            director.ObserveAcceptedSnapshot(snapshot);
        PublishView();
    }

    private void PublishView()
    {
        UATutorialViewState lesson = director.View;
        RefreshInteraction(lesson);
        ViewChanged?.Invoke(lesson);
    }

    private void RefreshInteraction(UATutorialViewState lesson) =>
        view.SetInteractionEnabled(!disposed && !paused && !lesson.InputBlocked && view.AllowsInteraction);

    private sealed class BattleView : IUATutorialBattleView
    {
        private readonly UABattlePresenter presenter;
        private readonly UAInputCommandAdapter input;
        private readonly UAEffectSessionPresenter effects;

        internal BattleView(UABattlePresenter presenter, UAInputCommandAdapter input,
            UAEffectSessionPresenter effects, UAInMemoryMatchHost sceneHost)
        {
            this.presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
            this.input = input ?? throw new ArgumentNullException(nameof(input));
            this.effects = effects ?? throw new ArgumentNullException(nameof(effects));
            if (sceneHost != null)
                sceneHost.enabled = false;
        }

        public bool AllowsInteraction => presenter.AllowsTutorialInteraction;
        public void ConfigureLocalPlayer(PlayerId player) => presenter.ConfigureLocalPlayer(player);
        public void ApplyEvents(IReadOnlyList<MatchEvent> events) => presenter.ApplyEvents(events);
        public void ApplySnapshot(PlayerSnapshot snapshot, bool recovery)
        {
            if (recovery)
                presenter.ApplyRecoverySnapshot(snapshot);
            else
                presenter.ApplySnapshot(snapshot);
            input.ApplySnapshot(snapshot, recovery);
        }
        public void SetInteractionEnabled(bool enabled)
        {
            input.SetInputEnabled(enabled);
            effects.SetInteractionEnabled(enabled);
        }
    }
}
