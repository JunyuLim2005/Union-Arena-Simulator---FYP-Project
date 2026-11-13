using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;
using UnityEngine;

public sealed class UAInMemorySmokeResult
{
    internal UAInMemorySmokeResult(bool accepted, string failure,
        bool playObserved, bool moveObserved, bool attackObserved,
        bool triggerStablePointObserved, long finalRevision)
    {
        Accepted = accepted;
        Failure = failure ?? string.Empty;
        PlayObserved = playObserved;
        MoveObserved = moveObserved;
        AttackObserved = attackObserved;
        TriggerStablePointObserved = triggerStablePointObserved;
        FinalRevision = finalRevision;
    }

    public bool Accepted { get; }
    public string Failure { get; }
    public bool PlayObserved { get; }
    public bool MoveObserved { get; }
    public bool AttackObserved { get; }
    public bool TriggerStablePointObserved { get; }
    public long FinalRevision { get; }
}

/// <summary>
/// Single-process authoritative adapter used by the UA Battle Zone until a
/// transport host replaces it. UI input crosses the same MatchCommand seam.
/// </summary>
public sealed class UAInMemoryMatchHost : MonoBehaviour
{
    [SerializeField] private UAInputCommandAdapter inputAdapter;
    [SerializeField] private UABattlePresenter battlePresenter;
    [SerializeField] private UAEffectSessionPresenter effectSessionPresenter;
    [SerializeField, Range(0, 1)] private int localPlayerSeat;
    [SerializeField] private bool allowInMemoryAuthority = true;

    private readonly MatchCommandProcessor processor = new();
    private readonly List<MatchEventType> observedEventTypes = new();
    private MatchState state;
    private long actionSequence;
    private string commandFailure;

    public PlayerSnapshot LastSnapshot { get; private set; }

    private void Awake()
    {
        if (!allowInMemoryAuthority)
            return;
        if (inputAdapter == null || battlePresenter == null)
            return;
        inputAdapter.Configure(HandleLocalCommand, localPlayerSeat);
        ResetMatch();
        Publish(Array.Empty<MatchEvent>());
    }

    public UAInMemorySmokeResult RunAutomatedSmoke()
    {
        if (inputAdapter == null || battlePresenter == null ||
            effectSessionPresenter == null)
            return Failure("Scene host references are incomplete.");

        ResetMatch();
        Publish(Array.Empty<MatchEvent>());
        if (!Local(() => inputAdapter.RequestInitialization()))
            return Failure(commandFailure);
        if (!Server(new PlayerId(1), new DecideMulliganCommand(false)))
            return Failure(commandFailure);

        if (!Local(() => inputAdapter.RequestExtraDraw(true)) ||
            !Local(() => inputAdapter.RequestAdvancePhase()))
            return Failure(commandFailure);

        string[] opening = state.Player(localPlayerSeat).Hand
            .Take(2).Select(card => card.InstanceId).ToArray();
        if (opening.Length != 2)
            return Failure("Smoke deck did not provide two opening cards.");
        if (!Local(() => inputAdapter.ReportDropIntent(
                "instance:" + opening[0], CardZone.FrontLine)) ||
            !Local(() => inputAdapter.ReportDropIntent(
                "instance:" + opening[1], CardZone.FrontLine)))
            return Failure(commandFailure);

        if (!Local(() => inputAdapter.RequestAdvancePhase()) ||
            !Local(() => inputAdapter.RequestAdvancePhase()) ||
            !Local(() => inputAdapter.RequestAdvancePhase()))
            return Failure(commandFailure);

        if (!Server(new PlayerId(1), new DecideExtraDrawCommand(false)) ||
            !Server(new PlayerId(1), new AdvancePhaseCommand()) ||
            !Server(new PlayerId(1), new AdvancePhaseCommand()) ||
            !Server(new PlayerId(1), new AdvancePhaseCommand()) ||
            !Server(new PlayerId(1), new AdvancePhaseCommand()))
            return Failure(commandFailure);

        if (!Local(() => inputAdapter.RequestExtraDraw(true)))
            return Failure(commandFailure);
        if (!Local(() => inputAdapter.ReportDropIntent(
                "instance:" + opening[0], CardZone.EnergyLine)) ||
            !Local(() => inputAdapter.RequestAdvancePhase()) ||
            !Local(() => inputAdapter.RequestAdvancePhase()))
            return Failure(commandFailure);

        inputAdapter.ReportCardClick("instance:" + opening[1]);
        if (!string.IsNullOrEmpty(commandFailure))
            return Failure(commandFailure);
        if (!Server(new PlayerId(1), new PassBlockCommand()))
            return Failure(commandFailure);

        EffectSessionState session = state.PendingEffectSession;
        if (session == null || session.CandidateTokens.Count == 0)
            return Failure("Attack did not open life selection.");
        commandFailure = null;
        effectSessionPresenter.SelectLifeCards(
            new[] { session.CandidateTokens[0] });
        if (!string.IsNullOrEmpty(commandFailure))
            return Failure(commandFailure);

        bool play = observedEventTypes.Contains(MatchEventType.CardPlayed);
        bool move = observedEventTypes.Contains(MatchEventType.CardsMoved);
        bool attack = observedEventTypes.Contains(MatchEventType.AttackDeclared);
        bool trigger = state.PendingTriggerCheck != null;
        return new UAInMemorySmokeResult(play && move && attack && trigger,
            trigger ? string.Empty : "Trigger stable point was not reached.",
            play, move, attack, trigger, state.Revision);
    }

    private void HandleLocalCommand(MatchCommand command)
    {
        Submit(new PlayerId(localPlayerSeat), command);
    }

    private bool Local(Action request)
    {
        commandFailure = null;
        request();
        return string.IsNullOrEmpty(commandFailure);
    }

    private bool Server(PlayerId actor, MatchCommand command)
    {
        commandFailure = null;
        Submit(actor, command);
        return string.IsNullOrEmpty(commandFailure);
    }

    private void Submit(PlayerId actor, MatchCommand command)
    {
        if (state == null)
        {
            commandFailure = "Host state is unavailable.";
            return;
        }
        var envelope = new MatchCommandEnvelope(state.MatchId,
            $"scene-{++actionSequence}", state.Revision, command);
        CommandResult result = processor.Process(state, actor, envelope);
        if (!result.Accepted)
        {
            commandFailure = $"{command.CommandType} rejected: {result.Reason}";
            if (actor.Value == localPlayerSeat)
            {
                inputAdapter?.NotifyCommandRejected(result.Reason);
                effectSessionPresenter?.NotifyCommandRejected(result.Reason);
            }
            return;
        }
        observedEventTypes.AddRange(result.Events.Select(item => item.EventType));
        Publish(result.Events);
    }

    private void Publish(IReadOnlyList<MatchEvent> events)
    {
        LastSnapshot = PlayerSnapshotBuilder.Build(state,
            new PlayerId(localPlayerSeat));
        battlePresenter.ApplyEvents(events);
        battlePresenter.ApplySnapshot(LastSnapshot);
    }

    private void ResetMatch()
    {
        observedEventTypes.Clear();
        commandFailure = null;
        actionSequence = 0;
        // Keep the smoke-only rule metadata deterministic, but use a real
        // catalog definition id so the Scene presenter exercises its actual
        // art resolver rather than an unrenderable synthetic identifier.
        CardDefinition definition = new CardDefinition("UA44BT/EVA-1-001C",
            CardType.Character, 3000, 0, EnergyRequirement.None,
            EnergyRequirement.None, "-", "-", TriggerKind.Draw,
            string.Empty, new[] { Keyword.Step, Keyword.Damage },
            "Smoke Step Trigger", null, 0, 1);
        string[] ids = Enumerable.Repeat(definition.CardId, 30).ToArray();
        var catalog = new Dictionary<string, CardDefinition>
        {
            [definition.CardId] = definition
        };
        var deck = new EvaRedDeckDefinition(ids, catalog, "scene-smoke");
        state = MatchSetupEngine.Create("ua-scene-smoke", deck, deck, 12012);
    }

    private UAInMemorySmokeResult Failure(string failure)
    {
        return new UAInMemorySmokeResult(false, failure, false, false, false,
            false, state?.Revision ?? -1);
    }
}
