using System;
using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;
using UnityEngine;

/// <summary>
/// Looks up the printed type for a definition which was already disclosed in
/// the local player's authoritative snapshot. It is deliberately not a
/// general presentation-key resolver: opaque back tokens never reach it.
/// </summary>
public interface IUALocalCardTypeResolver
{
    CardType ResolveCardType(string definitionId);
}

public sealed class UAInputCommandAdapter : MonoBehaviour
{
    private const string UnknownCardTypeRejection =
        "Card type is unavailable; play intent was not sent.";
    [SerializeField] private bool authoritativeMode = true;
    [SerializeField, Range(0, 1)] private int configuredLocalSeat;
    [SerializeField] private MonoBehaviour localCardTypeResolverProvider;

    private readonly Dictionary<string, CardSnapshot> localCards = new();
    private Action<MatchCommand> commandSink;
    private PlayerSnapshot currentSnapshot;
    private bool inputEnabled = true;
    private bool attackIntentPending;
    [NonSerialized] private IUALocalCardTypeResolver localCardTypeResolver;

    public static bool IsAuthoritativeScene { get; private set; }

    public bool AuthoritativeMode => authoritativeMode;

    public bool InputEnabled => inputEnabled;

    public bool AttackIntentPending => attackIntentPending;

    public PlayerSnapshot CurrentSnapshot => currentSnapshot;

    public PlayerId LocalPlayer => new PlayerId(configuredLocalSeat);

    public string LastRejectionReason { get; private set; } = string.Empty;

    public event Action<string> CardClicked;
    public event Action<string> CardDragStarted;
    public event Action<string> CardDragged;
    public event Action<string> CardDragEnded;
    public event Action<string> IntentRejected;
    public event Action AttackIntentStateChanged;

    private void Awake()
    {
        localCardTypeResolver = localCardTypeResolverProvider as
            IUALocalCardTypeResolver;
    }

    private void OnEnable()
    {
        if (authoritativeMode)
            IsAuthoritativeScene = true;
    }

    private void OnDisable()
    {
        if (authoritativeMode)
            IsAuthoritativeScene = false;
    }

    public void Configure(Action<MatchCommand> sink, int configuredLocalSeat)
    {
        if (configuredLocalSeat < 0 || configuredLocalSeat > 1)
            throw new ArgumentOutOfRangeException(nameof(configuredLocalSeat));
        commandSink = sink ?? throw new ArgumentNullException(nameof(sink));
        this.configuredLocalSeat = configuredLocalSeat;
    }

    public void ApplySnapshot(PlayerSnapshot snapshot,
        bool authoritativeRecovery = false)
    {
        if (snapshot == null)
            throw new ArgumentNullException(nameof(snapshot));
        if (currentSnapshot == null ||
            !string.Equals(currentSnapshot.MatchId, snapshot.MatchId,
                StringComparison.Ordinal) ||
            snapshot.Revision > currentSnapshot.Revision ||
            authoritativeRecovery &&
            snapshot.Revision == currentSnapshot.Revision)
        {
            attackIntentPending = false;
        }
        currentSnapshot = snapshot;
        localCards.Clear();
        foreach (PlayerStateSnapshot player in snapshot.Players)
        {
            if (player.Id != LocalPlayer)
                continue;
            Index(player.Hand);
            Index(player.RevealedLife);
            Index(player.FrontLine);
            Index(player.EnergyLine);
            Index(player.Outside);
            Index(player.Removed);
        }
    }

    public void SetInputEnabled(bool enabled)
    {
        inputEnabled = enabled;
        AttackIntentStateChanged?.Invoke();
    }

    public void NotifyCommandRejected(RejectReason reason)
    {
        bool wasPending = attackIntentPending;
        attackIntentPending = false;
        RejectIntent(reason.ToString());
        if (wasPending)
            AttackIntentStateChanged?.Invoke();
    }

    public void ReportUnavailableAction(RejectReason fallback = RejectReason.InvalidState)
    {
        RejectReason reason = fallback;
        if (currentSnapshot == null || currentSnapshot.Outcome != MatchOutcome.InProgress)
            reason = RejectReason.InvalidState;
        else if (currentSnapshot.OpeningDuel?.IsActive == true)
            reason = RejectReason.PendingDecision;
        else if (currentSnapshot.ActivePlayer != LocalPlayer)
            reason = RejectReason.WrongPlayer;
        else if (currentSnapshot.PendingDecision != null)
            reason = RejectReason.PendingDecision;
        else if (currentSnapshot.PendingEffectSession != null || currentSnapshot.PendingAttackEnd != null)
            reason = RejectReason.PendingEffectSession;
        else if (!inputEnabled || attackIntentPending)
            reason = RejectReason.InvalidState;
        RejectIntent(reason.ToString());
    }

    public bool TryBeginCardDrag(string presentationKey)
    {
        if (CanDragCard(presentationKey)) return true;
        string id = InstanceIdFromKey(presentationKey);
        ReportUnavailableAction(id != null && localCards.ContainsKey(id)
            ? RejectReason.WrongPhase : RejectReason.InvalidTarget);
        return false;
    }

    public void RequestInitialization(bool redraw = false) =>
        Emit(new DecideMulliganCommand(redraw));

    public void RequestExtraDraw(bool draw) =>
        Emit(new DecideExtraDrawCommand(draw));

    public void RequestPlayCharacter(string instanceId, CardZone targetZone,
        string replacementInstanceId = null, int targetSlot = -1) =>
        Emit(new PlayCharacterCommand(instanceId, targetZone,
            replacementInstanceId, targetSlot));

    public void RequestPlayField(string instanceId, CardZone targetZone,
        string replacementInstanceId = null, int targetSlot = -1) =>
        Emit(new PlayFieldCommand(instanceId, targetZone,
            replacementInstanceId, targetSlot));

    public void RequestPlayEvent(string instanceId, int targetSlot = -1) =>
        Emit(new PlayEventCommand(instanceId, targetSlot));

    public void RequestRaid(string instanceId, string targetInstanceId,
        string replacementInstanceId = null) =>
        Emit(new RaidCommand(instanceId, targetInstanceId,
            replacementInstanceId));

    public void RequestMove(string instanceId, CardZone targetZone,
        IEnumerable<string> replacementInstanceIds = null,
        int targetSlot = -1) =>
        Emit(new MoveCardsCommand(
            new[] { new MoveSelection(instanceId, targetZone, targetSlot) },
            replacementInstanceIds));

    public void RequestAdvancePhase() => Emit(new AdvancePhaseCommand());

    public void RequestRpsChoice(int round, RpsChoice choice) => Emit(new SubmitRpsChoiceCommand(round, choice));
    public void RequestTurnOrder(bool goFirst) => Emit(new ChooseTurnOrderCommand(goFirst));

    public void RequestSelectPhase(UAPhase targetPhase) =>
        Emit(new SelectPhaseCommand(targetPhase));

    public void RequestAttack(string instanceId) =>
        Emit(new DeclareAttackCommand(instanceId));

    public void RequestActivateMain(string instanceId) =>
        Emit(new ActivateMainCommand(instanceId));

    public void RequestBeginBlockSelection() =>
        EmitAttackIntent(new BeginBlockSelectionCommand(),
            AttackStep.AwaitingBlockDecision);

    public void RequestBlock(string instanceId) => EmitAttackIntent(
        new DeclareBlockCommand(instanceId), AttackStep.SelectingBlocker);

    public void RequestPassBlock() => EmitAttackIntent(
        new PassBlockCommand(), AttackStep.AwaitingBlockDecision,
        AttackStep.SelectingBlocker);

    public void RequestSelectLifeCards(string sessionId,
        IEnumerable<string> candidateTokens) =>
        Emit(new SelectLifeCardsCommand(sessionId, candidateTokens));

    public void RequestResolveHandLimit(string sessionId,
        IEnumerable<string> candidateTokens) =>
        Emit(new ResolveHandLimitCommand(sessionId, candidateTokens));

    public void RequestOrderLifeTriggers(string sessionId,
        IEnumerable<string> candidateTokens) =>
        Emit(new OrderLifeTriggersCommand(sessionId, candidateTokens));

    public void RequestResolveTriggerTarget(string sessionId,
        string targetToken) =>
        Emit(new ResolveTriggerTargetCommand(sessionId, targetToken));

    public void RequestResolveRaidTrigger(string sessionId,
        string candidateToken) =>
        Emit(new ResolveRaidTriggerCommand(sessionId, candidateToken));

    public void RequestEffectOption(string sessionId, string candidateToken) =>
        Emit(new ChooseOptionCommand(sessionId, candidateToken));

    public void RequestEffectCards(string sessionId,
        IEnumerable<string> candidateTokens) =>
        Emit(new ChooseCardsCommand(sessionId, candidateTokens));

    public void RequestEffectOrder(string sessionId,
        IEnumerable<string> candidateTokens) =>
        Emit(new OrderCardsCommand(sessionId, candidateTokens));

    public void RequestCancelOptionalEffect(string sessionId) =>
        Emit(new CancelOptionalChoiceCommand(sessionId));

    public void ReportCardClick(string presentationKey)
    {
        string instanceId = InstanceIdFromKey(presentationKey);
        if (instanceId != null && currentSnapshot != null &&
            localCards.TryGetValue(instanceId, out CardSnapshot card) &&
            currentSnapshot.AttackStep == AttackStep.SelectingBlocker)
        {
            if (CanSelectBlocker(card))
                RequestBlock(instanceId);
            else
                CardClicked?.Invoke(presentationKey);
            return;
        }
        CardClicked?.Invoke(presentationKey);
    }

    public void ReportCardDragStarted(string presentationKey)
    {
        CardDragStarted?.Invoke(presentationKey);
    }

    public bool CanDragCard(string presentationKey)
    {
        string id = InstanceIdFromKey(presentationKey);
        if (!isActiveAndEnabled || !inputEnabled || currentSnapshot == null ||
            currentSnapshot.Outcome != MatchOutcome.InProgress ||
            currentSnapshot.ActivePlayer != LocalPlayer ||
            currentSnapshot.OpeningDuel?.IsActive == true ||
            currentSnapshot.PendingDecision != null ||
            currentSnapshot.PendingEffectSession != null ||
            currentSnapshot.PendingAttack != null ||
            currentSnapshot.PendingAttackEnd != null || attackIntentPending ||
            id == null || !localCards.TryGetValue(id, out CardSnapshot card) ||
            card.Controller != LocalPlayer || string.IsNullOrEmpty(card.DefinitionId))
            return false;
        return card.Zone == CardZone.Hand && currentSnapshot.Phase == UAPhase.Main ||
            (card.Zone == CardZone.FrontLine || card.Zone == CardZone.EnergyLine) &&
            currentSnapshot.Phase == UAPhase.Move;
    }

    public void ReportCardDragged(string presentationKey)
    {
        CardDragged?.Invoke(presentationKey);
    }

    public void ReportCardDragEnded(string presentationKey)
    {
        CardDragEnded?.Invoke(presentationKey);
    }

    public void ReportDropIntent(string presentationKey, CardZone targetZone,
        string occupiedPresentationKey = null, int targetSlot = -1)
    {
        if (currentSnapshot?.AttackStep == AttackStep.SelectingBlocker)
            return;
        string instanceId = InstanceIdFromKey(presentationKey);
        string occupiedId = InstanceIdFromKey(occupiedPresentationKey);
        if (instanceId == null || !localCards.TryGetValue(instanceId,
            out CardSnapshot source))
            return;
        if (source.Zone == CardZone.Hand)
        {
            CardType cardType = ResolveLocalCardType(source);
            if (cardType == CardType.Unknown)
            {
                RejectIntent(UnknownCardTypeRejection);
                return;
            }
            LastRejectionReason = string.Empty;
            switch (cardType)
            {
                case CardType.Character:
                    if (occupiedId != null)
                        RequestRaid(instanceId, occupiedId);
                    else
                        RequestPlayCharacter(instanceId, targetZone,
                            targetSlot: targetSlot);
                    break;
                case CardType.Field:
                    RequestPlayField(instanceId, targetZone,
                        targetSlot: targetSlot);
                    break;
                case CardType.Event:
                    RequestPlayEvent(instanceId);
                    break;
            }
            return;
        }
        if (source.Zone == CardZone.FrontLine ||
            source.Zone == CardZone.EnergyLine)
            RequestMove(instanceId, targetZone, targetSlot: targetSlot);
    }

    public bool CanSelectBlocker(CardSnapshot card)
    {
        PendingAttackSnapshot attack = currentSnapshot?.PendingAttack;
        return inputEnabled && !attackIntentPending && card != null &&
            attack != null && attack.DefendingPlayer == LocalPlayer &&
            currentSnapshot.AttackStep == AttackStep.SelectingBlocker &&
            card.Controller == LocalPlayer &&
            card.Zone == CardZone.FrontLine &&
            card.Orientation == CardOrientation.Active &&
            ResolveLocalCardType(card) == CardType.Character;
    }

    public bool CanRequestAttack(CardSnapshot card)
    {
        return inputEnabled && !attackIntentPending && card != null &&
            currentSnapshot != null &&
            currentSnapshot.Outcome == MatchOutcome.InProgress &&
            currentSnapshot.ActivePlayer == LocalPlayer &&
            currentSnapshot.Phase == UAPhase.Attack &&
            currentSnapshot.PendingDecision == null &&
            currentSnapshot.PendingEffectSession == null &&
            currentSnapshot.PendingAttackEnd == null &&
            (currentSnapshot.PendingAttack == null ||
             currentSnapshot.AttackStep == AttackStep.AttackEnd) &&
            card.Controller == LocalPlayer &&
            card.Zone == CardZone.FrontLine &&
            card.Orientation == CardOrientation.Active &&
            ResolveLocalCardType(card) == CardType.Character;
    }

    private void EmitAttackIntent(MatchCommand command,
        params AttackStep[] authoritativeSteps)
    {
        PendingAttackSnapshot attack = currentSnapshot?.PendingAttack;
        bool authoritativeWindow = currentSnapshot != null &&
            currentSnapshot.Phase == UAPhase.Attack && attack != null &&
            attack.DefendingPlayer == LocalPlayer &&
            authoritativeSteps.Contains(currentSnapshot.AttackStep);
        if (!authoritativeWindow)
        {
            Emit(command);
            return;
        }
        if (attackIntentPending || !inputEnabled || commandSink == null)
            return;
        attackIntentPending = true;
        AttackIntentStateChanged?.Invoke();
        try
        {
            commandSink.Invoke(command);
        }
        catch
        {
            attackIntentPending = false;
            AttackIntentStateChanged?.Invoke();
            throw;
        }
    }

    private bool Emit(MatchCommand command)
    {
        if (!inputEnabled || commandSink == null)
            return false;
        if (currentSnapshot?.OpeningDuel?.IsActive == true &&
            !(command is SubmitRpsChoiceCommand) && !(command is ChooseTurnOrderCommand))
        {
            RejectIntent("Finish the opening duel before playing.");
            return false;
        }
        commandSink.Invoke(command);
        return true;
    }

    private void Index(ZoneSnapshot zone)
    {
        foreach (CardSnapshot card in zone.Cards)
        {
            if (!string.IsNullOrWhiteSpace(card.InstanceId))
                localCards[card.InstanceId] = card;
        }
    }

    internal CardType ResolveLocalCardType(CardSnapshot source)
    {
        if (string.IsNullOrWhiteSpace(source.DefinitionId))
            return CardType.Unknown;

        return localCardTypeResolver?.ResolveCardType(source.DefinitionId) ??
            CardType.Unknown;
    }

    private void RejectIntent(string reason)
    {
        LastRejectionReason = reason;
        IntentRejected?.Invoke(reason);
    }

    private static string InstanceIdFromKey(string presentationKey)
    {
        if (string.IsNullOrWhiteSpace(presentationKey))
            return null;
        const string prefix = "instance:";
        return presentationKey.StartsWith(prefix, StringComparison.Ordinal)
            ? presentationKey.Substring(prefix.Length)
            : null;
    }
}
