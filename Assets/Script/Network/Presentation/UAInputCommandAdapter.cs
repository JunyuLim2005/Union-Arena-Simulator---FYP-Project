using System;
using System.Collections.Generic;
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
    [NonSerialized] private IUALocalCardTypeResolver localCardTypeResolver;

    public static bool IsAuthoritativeScene { get; private set; }

    public bool AuthoritativeMode => authoritativeMode;

    public bool InputEnabled => inputEnabled;

    public PlayerId LocalPlayer => new PlayerId(configuredLocalSeat);

    public string LastRejectionReason { get; private set; } = string.Empty;

    public event Action<string> CardClicked;
    public event Action<string> CardDragStarted;
    public event Action<string> CardDragged;
    public event Action<string> CardDragEnded;
    public event Action<string> IntentRejected;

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

    public void ApplySnapshot(PlayerSnapshot snapshot)
    {
        if (snapshot == null)
            throw new ArgumentNullException(nameof(snapshot));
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
    }

    public void RequestInitialization(bool redraw = false) =>
        Emit(new DecideMulliganCommand(redraw));

    public void RequestDraw() => Emit(new DecideExtraDrawCommand(true));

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

    public void RequestAdvancePhaseSkippingExtraDraw()
    {
        PendingDecisionSnapshot decision = currentSnapshot?.PendingDecision;
        if (decision != null &&
            decision.Kind == DecisionKind.ExtraDraw &&
            decision.Player == LocalPlayer)
        {
            Emit(new DecideExtraDrawCommand(false));
            return;
        }

        Emit(new AdvancePhaseCommand());
    }

    public void RequestAttack(string instanceId) =>
        Emit(new DeclareAttackCommand(instanceId));

    public void RequestBlock(string instanceId) =>
        Emit(new DeclareBlockCommand(instanceId));

    public void RequestPassBlock() => Emit(new PassBlockCommand());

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
        CardClicked?.Invoke(presentationKey);
        string instanceId = InstanceIdFromKey(presentationKey);
        if (instanceId == null || currentSnapshot == null ||
            !localCards.TryGetValue(instanceId, out CardSnapshot card) ||
            card.Zone != CardZone.FrontLine)
            return;

        PendingAttackSnapshot attack = currentSnapshot.PendingAttack;
        if (attack != null && attack.DefendingPlayer == LocalPlayer &&
            currentSnapshot.AttackStep == AttackStep.AwaitingBlock)
        {
            RequestBlock(instanceId);
        }
        else if (currentSnapshot.ActivePlayer == LocalPlayer &&
            currentSnapshot.Phase == UAPhase.Attack)
        {
            RequestAttack(instanceId);
        }
        else if (currentSnapshot.ActivePlayer == LocalPlayer &&
            currentSnapshot.Phase == UAPhase.Main)
        {
            Emit(new ActivateMainCommand(instanceId));
        }
    }

    public void ReportCardDragStarted(string presentationKey)
    {
        CardDragStarted?.Invoke(presentationKey);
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

    private void Emit(MatchCommand command)
    {
        if (inputEnabled)
            commandSink?.Invoke(command);
    }

    private void Index(ZoneSnapshot zone)
    {
        foreach (CardSnapshot card in zone.Cards)
        {
            if (!string.IsNullOrWhiteSpace(card.InstanceId))
                localCards[card.InstanceId] = card;
        }
    }

    private CardType ResolveLocalCardType(CardSnapshot source)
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
