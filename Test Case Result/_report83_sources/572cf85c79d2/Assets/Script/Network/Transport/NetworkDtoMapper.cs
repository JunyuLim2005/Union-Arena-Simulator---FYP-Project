using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using FYP.UA.MatchCore;
using Newtonsoft.Json;

namespace FYP.UA.Networking
{
    internal static class NetworkDtoMapper
    {
        public const int MaximumPayloadBytes = 256 * 1024;
        private const int WireVersion = 1;
        private const int MaximumStringLength = 8192;
        private const int MaximumCollectionCount = 512;
        private static readonly UTF8Encoding StrictUtf8 =
            new UTF8Encoding(false, true);
        private static readonly JsonSerializerSettings JsonSettings =
            new JsonSerializerSettings
            {
                CheckAdditionalContent = true,
                Culture = CultureInfo.InvariantCulture,
                DateParseHandling = DateParseHandling.None,
                FloatParseHandling = FloatParseHandling.Decimal,
                Formatting = Formatting.None,
                MaxDepth = 64,
                MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
                MissingMemberHandling = MissingMemberHandling.Error,
                TypeNameHandling = TypeNameHandling.None
            };

        public static byte[] SerializeCommand(MatchCommandEnvelope command)
        {
            if (command == null)
                throw new ArgumentNullException(nameof(command));
            MatchCommandWireDto dto = ToCommandDto(command);
            return SerializeBounded(dto);
        }

        public static bool TryDeserializeCommand(
            byte[] payload,
            out MatchCommandEnvelope command)
        {
            command = null;
            if (!TryDeserialize(payload, out MatchCommandWireDto dto))
                return false;
            try
            {
                if (dto.Version != WireVersion ||
                    !Required(dto.MatchId) || !Required(dto.ActionId) ||
                    dto.ExpectedRevision < 0 || dto.Payload == null ||
                    !Enum.IsDefined(typeof(MatchCommandWireType),
                        dto.CommandType))
                    return false;

                MatchCommand inner = ToCommand(
                    (MatchCommandWireType)dto.CommandType, dto.Payload);
                command = new MatchCommandEnvelope(dto.MatchId, dto.ActionId,
                    dto.ExpectedRevision, inner);
                return true;
            }
            catch (Exception exception) when (IsWireFailure(exception))
            {
                command = null;
                return false;
            }
        }

        public static byte[] SerializeSnapshot(
            PlayerSnapshot snapshot,
            PlayerId viewer,
            IReadOnlyList<MatchEvent> events)
        {
            if (snapshot == null)
                throw new ArgumentNullException(nameof(snapshot));
            var delivery = new SnapshotDeliveryDto
            {
                Version = WireVersion,
                ViewerSeat = viewer.Value,
                Snapshot = ToSnapshotDto(snapshot),
                Events = (events ?? Array.Empty<MatchEvent>())
                    .Select(ToEventDto).ToList()
            };
            ValidateSnapshotDelivery(delivery);
            return SerializeBounded(delivery);
        }

        public static bool TryDeserializeSnapshot(
            byte[] payload,
            out PlayerSnapshot snapshot,
            out IReadOnlyList<MatchEvent> events)
        {
            snapshot = null;
            events = Array.Empty<MatchEvent>();
            if (!TryDeserialize(payload, out SnapshotDeliveryDto dto))
                return false;
            try
            {
                ValidateSnapshotDelivery(dto);
                snapshot = ToSnapshot(dto.Snapshot);
                events = dto.Events.Select(ToEvent).ToArray();
                return true;
            }
            catch (Exception exception) when (IsWireFailure(exception))
            {
                snapshot = null;
                events = Array.Empty<MatchEvent>();
                return false;
            }
        }

        internal static byte[] SerializeRejection(RejectReason reason)
        {
            if (reason == RejectReason.None ||
                !Enum.IsDefined(typeof(RejectReason), reason))
                throw new ArgumentOutOfRangeException(nameof(reason));
            return SerializeBounded(new CommandRejectionDto
            {
                Version = WireVersion,
                Reason = (int)reason
            });
        }

        internal static bool TryDeserializeRejection(
            byte[] payload,
            out RejectReason reason)
        {
            reason = RejectReason.InvalidCommand;
            if (!TryDeserialize(payload, out CommandRejectionDto dto) ||
                dto.Version != WireVersion ||
                !Enum.IsDefined(typeof(RejectReason), dto.Reason) ||
                dto.Reason == (int)RejectReason.None)
                return false;
            reason = (RejectReason)dto.Reason;
            return true;
        }

        private static MatchCommandWireDto ToCommandDto(
            MatchCommandEnvelope envelope)
        {
            var payload = new MatchCommandPayloadDto();
            MatchCommandWireType type;
            switch (envelope.Command)
            {
                case AdvancePhaseCommand _:
                    type = MatchCommandWireType.AdvancePhase;
                    break;
                case SelectPhaseCommand command:
                    type = MatchCommandWireType.SelectPhase;
                    payload.TargetPhase = (int)command.TargetPhase;
                    break;
                case SubmitRpsChoiceCommand command:
                    type = MatchCommandWireType.SubmitRpsChoice;
                    payload.Round = command.Round;
                    payload.RpsChoice = (int)command.Choice;
                    break;
                case ChooseTurnOrderCommand command:
                    type = MatchCommandWireType.ChooseTurnOrder;
                    payload.BoolValue = command.GoFirst;
                    break;
                case DecideMulliganCommand command:
                    type = MatchCommandWireType.DecideMulligan;
                    payload.BoolValue = command.Redraw;
                    break;
                case DecideExtraDrawCommand command:
                    type = MatchCommandWireType.DecideExtraDraw;
                    payload.BoolValue = command.Draw;
                    break;
                case ResolveHandLimitCommand command:
                    type = MatchCommandWireType.ResolveHandLimit;
                    SessionTokens(payload, command.EffectSessionId,
                        command.CandidateTokens);
                    break;
                case PlayCharacterCommand command:
                    type = MatchCommandWireType.PlayCharacter;
                    PlayPayload(payload, command);
                    break;
                case PlayFieldCommand command:
                    type = MatchCommandWireType.PlayField;
                    PlayPayload(payload, command);
                    break;
                case PlayEventCommand command:
                    type = MatchCommandWireType.PlayEvent;
                    payload.HandInstanceId = command.HandInstanceId;
                    payload.TargetSlot = command.TargetSlot;
                    break;
                case RaidCommand command:
                    type = MatchCommandWireType.Raid;
                    payload.HandInstanceId = command.HandInstanceId;
                    payload.TargetTopInstanceId = command.TargetTopInstanceId;
                    payload.ReplacementInstanceId =
                        command.ReplacementFrontInstanceId;
                    break;
                case MoveCardsCommand command:
                    type = MatchCommandWireType.MoveCards;
                    payload.Moves = command.Moves.Select(item =>
                        new MoveSelectionDto
                        {
                            TopInstanceId = item.TopInstanceId,
                            TargetZone = (int)item.TargetZone,
                            TargetSlot = item.TargetSlot
                        }).ToList();
                    payload.ReplacementInstanceIds =
                        command.ReplacementInstanceIds.ToList();
                    break;
                case DeclareAttackCommand command:
                    type = MatchCommandWireType.DeclareAttack;
                    payload.AttackerInstanceId = command.AttackerInstanceId;
                    break;
                case DeclareBlockCommand command:
                    type = MatchCommandWireType.DeclareBlock;
                    payload.BlockerInstanceId = command.BlockerInstanceId;
                    break;
                case PassBlockCommand _:
                    type = MatchCommandWireType.PassBlock;
                    break;
                case BeginBlockSelectionCommand _:
                    type = MatchCommandWireType.BeginBlockSelection;
                    break;
                case SelectLifeCardsCommand command:
                    type = MatchCommandWireType.SelectLifeCards;
                    SessionTokens(payload, command.EffectSessionId,
                        command.CandidateTokens);
                    break;
                case OrderLifeTriggersCommand command:
                    type = MatchCommandWireType.OrderLifeTriggers;
                    SessionTokens(payload, command.EffectSessionId,
                        command.OrderedCandidateTokens);
                    break;
                case ResolveTriggerTargetCommand command:
                    type = MatchCommandWireType.ResolveTriggerTarget;
                    payload.EffectSessionId = command.EffectSessionId;
                    payload.TargetToken = command.TargetToken;
                    break;
                case ResolveRaidTriggerCommand command:
                    type = MatchCommandWireType.ResolveRaidTrigger;
                    payload.EffectSessionId = command.EffectSessionId;
                    payload.CandidateToken = command.CandidateToken;
                    break;
                case ActivateMainCommand command:
                    type = MatchCommandWireType.ActivateMain;
                    payload.SourceInstanceId = command.SourceInstanceId;
                    break;
                case ChooseOptionCommand command:
                    type = MatchCommandWireType.ChooseOption;
                    payload.EffectSessionId = command.EffectSessionId;
                    payload.OptionToken = command.OptionToken;
                    break;
                case ChooseCardsCommand command:
                    type = MatchCommandWireType.ChooseCards;
                    SessionTokens(payload, command.EffectSessionId,
                        command.CandidateTokens);
                    break;
                case OrderCardsCommand command:
                    type = MatchCommandWireType.OrderCards;
                    SessionTokens(payload, command.EffectSessionId,
                        command.CandidateTokens);
                    break;
                case CancelOptionalChoiceCommand command:
                    type = MatchCommandWireType.CancelOptionalChoice;
                    payload.EffectSessionId = command.EffectSessionId;
                    break;
                default:
                    throw new ArgumentException(
                        "Unsupported match command type.", nameof(envelope));
            }

            var dto = new MatchCommandWireDto
            {
                Version = WireVersion,
                MatchId = envelope.MatchId,
                ActionId = envelope.ActionId,
                ExpectedRevision = envelope.ExpectedRevision,
                CommandType = (int)type,
                Payload = payload
            };
            if (!TryValidateCommandDto(dto))
                throw new ArgumentException("The command is not wire-safe.",
                    nameof(envelope));
            return dto;
        }

        private static MatchCommand ToCommand(
            MatchCommandWireType type,
            MatchCommandPayloadDto payload)
        {
            if (!TryValidateCommandPayload(type, payload))
                throw new FormatException("Invalid command payload.");
            switch (type)
            {
                case MatchCommandWireType.AdvancePhase:
                    return new AdvancePhaseCommand();
                case MatchCommandWireType.SelectPhase:
                    return new SelectPhaseCommand((UAPhase)payload.TargetPhase.Value);
                case MatchCommandWireType.SubmitRpsChoice:
                    return new SubmitRpsChoiceCommand(payload.Round.Value, (RpsChoice)payload.RpsChoice.Value);
                case MatchCommandWireType.ChooseTurnOrder:
                    return new ChooseTurnOrderCommand(payload.BoolValue.Value);
                case MatchCommandWireType.DecideMulligan:
                    return new DecideMulliganCommand(payload.BoolValue.Value);
                case MatchCommandWireType.DecideExtraDraw:
                    return new DecideExtraDrawCommand(payload.BoolValue.Value);
                case MatchCommandWireType.ResolveHandLimit:
                    return new ResolveHandLimitCommand(payload.EffectSessionId,
                        payload.Tokens);
                case MatchCommandWireType.PlayCharacter:
                    return new PlayCharacterCommand(payload.HandInstanceId,
                        (CardZone)payload.TargetZone.Value,
                        payload.ReplacementInstanceId,
                        payload.TargetSlot.Value);
                case MatchCommandWireType.PlayField:
                    return new PlayFieldCommand(payload.HandInstanceId,
                        (CardZone)payload.TargetZone.Value,
                        payload.ReplacementInstanceId,
                        payload.TargetSlot.Value);
                case MatchCommandWireType.PlayEvent:
                    return new PlayEventCommand(payload.HandInstanceId,
                        payload.TargetSlot.Value);
                case MatchCommandWireType.Raid:
                    return new RaidCommand(payload.HandInstanceId,
                        payload.TargetTopInstanceId,
                        payload.ReplacementInstanceId);
                case MatchCommandWireType.MoveCards:
                    return new MoveCardsCommand(payload.Moves.Select(item =>
                        new MoveSelection(item.TopInstanceId,
                            (CardZone)item.TargetZone, item.TargetSlot)),
                        payload.ReplacementInstanceIds);
                case MatchCommandWireType.DeclareAttack:
                    return new DeclareAttackCommand(payload.AttackerInstanceId);
                case MatchCommandWireType.DeclareBlock:
                    return new DeclareBlockCommand(payload.BlockerInstanceId);
                case MatchCommandWireType.PassBlock:
                    return new PassBlockCommand();
                case MatchCommandWireType.BeginBlockSelection:
                    return new BeginBlockSelectionCommand();
                case MatchCommandWireType.SelectLifeCards:
                    return new SelectLifeCardsCommand(payload.EffectSessionId,
                        payload.Tokens);
                case MatchCommandWireType.OrderLifeTriggers:
                    return new OrderLifeTriggersCommand(payload.EffectSessionId,
                        payload.Tokens);
                case MatchCommandWireType.ResolveTriggerTarget:
                    return new ResolveTriggerTargetCommand(
                        payload.EffectSessionId, payload.TargetToken);
                case MatchCommandWireType.ResolveRaidTrigger:
                    return new ResolveRaidTriggerCommand(
                        payload.EffectSessionId, payload.CandidateToken);
                case MatchCommandWireType.ActivateMain:
                    return new ActivateMainCommand(payload.SourceInstanceId);
                case MatchCommandWireType.ChooseOption:
                    return new ChooseOptionCommand(payload.EffectSessionId,
                        payload.OptionToken);
                case MatchCommandWireType.ChooseCards:
                    return new ChooseCardsCommand(payload.EffectSessionId,
                        payload.Tokens);
                case MatchCommandWireType.OrderCards:
                    return new OrderCardsCommand(payload.EffectSessionId,
                        payload.Tokens);
                case MatchCommandWireType.CancelOptionalChoice:
                    return new CancelOptionalChoiceCommand(
                        payload.EffectSessionId);
                default:
                    throw new FormatException("Unknown command type.");
            }
        }

        private static bool TryValidateCommandDto(MatchCommandWireDto dto)
        {
            return dto != null && dto.Version == WireVersion &&
                Required(dto.MatchId) && Required(dto.ActionId) &&
                dto.ExpectedRevision >= 0 && dto.Payload != null &&
                Enum.IsDefined(typeof(MatchCommandWireType), dto.CommandType) &&
                TryValidateCommandPayload(
                    (MatchCommandWireType)dto.CommandType, dto.Payload);
        }

        private static bool TryValidateCommandPayload(
            MatchCommandWireType type,
            MatchCommandPayloadDto payload)
        {
            if (payload == null)
                return false;
            switch (type)
            {
                case MatchCommandWireType.AdvancePhase:
                case MatchCommandWireType.PassBlock:
                case MatchCommandWireType.BeginBlockSelection:
                    return true;
                case MatchCommandWireType.SelectPhase:
                    return ValidEnum<UAPhase>(payload.TargetPhase) &&
                        payload.TargetPhase.Value != (int)UAPhase.Start &&
                        payload.TargetPhase.Value != (int)UAPhase.Draw;
                case MatchCommandWireType.DecideMulligan:
                case MatchCommandWireType.DecideExtraDraw:
                case MatchCommandWireType.ChooseTurnOrder:
                    return payload.BoolValue.HasValue;
                case MatchCommandWireType.SubmitRpsChoice:
                    return payload.Round > 0 && ValidEnum<RpsChoice>(payload.RpsChoice);
                case MatchCommandWireType.ResolveHandLimit:
                case MatchCommandWireType.SelectLifeCards:
                case MatchCommandWireType.OrderLifeTriggers:
                case MatchCommandWireType.ChooseCards:
                case MatchCommandWireType.OrderCards:
                    return Required(payload.EffectSessionId) &&
                        ValidStrings(payload.Tokens, true);
                case MatchCommandWireType.PlayCharacter:
                case MatchCommandWireType.PlayField:
                    return Required(payload.HandInstanceId) &&
                        ValidEnum<CardZone>(payload.TargetZone) &&
                        ValidSlot(payload.TargetSlot);
                case MatchCommandWireType.PlayEvent:
                    return Required(payload.HandInstanceId) &&
                        ValidSlot(payload.TargetSlot);
                case MatchCommandWireType.Raid:
                    return Required(payload.HandInstanceId) &&
                        Required(payload.TargetTopInstanceId) &&
                        Optional(payload.ReplacementInstanceId);
                case MatchCommandWireType.MoveCards:
                    return ValidCollection(payload.Moves) &&
                        payload.Moves.All(item => item != null &&
                            Required(item.TopInstanceId) &&
                            Enum.IsDefined(typeof(CardZone), item.TargetZone) &&
                            item.TargetSlot >= -1 && item.TargetSlot <= 3) &&
                        ValidStrings(payload.ReplacementInstanceIds, true);
                case MatchCommandWireType.DeclareAttack:
                    return Required(payload.AttackerInstanceId);
                case MatchCommandWireType.DeclareBlock:
                    return Required(payload.BlockerInstanceId);
                case MatchCommandWireType.ResolveTriggerTarget:
                    return Required(payload.EffectSessionId) &&
                        Required(payload.TargetToken);
                case MatchCommandWireType.ResolveRaidTrigger:
                    return Required(payload.EffectSessionId) &&
                        Required(payload.CandidateToken);
                case MatchCommandWireType.ActivateMain:
                    return Required(payload.SourceInstanceId);
                case MatchCommandWireType.ChooseOption:
                    return Required(payload.EffectSessionId) &&
                        Required(payload.OptionToken);
                case MatchCommandWireType.CancelOptionalChoice:
                    return Required(payload.EffectSessionId);
                default:
                    return false;
            }
        }

        private static void PlayPayload(MatchCommandPayloadDto payload,
            PlayFromHandCommand command)
        {
            payload.HandInstanceId = command.HandInstanceId;
            payload.TargetZone = (int)command.TargetZone;
            payload.ReplacementInstanceId = command.ReplacementInstanceId;
            payload.TargetSlot = command.TargetSlot;
        }

        private static void SessionTokens(MatchCommandPayloadDto payload,
            string sessionId, IEnumerable<string> tokens)
        {
            payload.EffectSessionId = sessionId;
            payload.Tokens = tokens.ToList();
        }

        private static PlayerSnapshotDto ToSnapshotDto(PlayerSnapshot source)
        {
            return new PlayerSnapshotDto
            {
                MatchId = source.MatchId,
                Revision = source.Revision,
                TurnNumber = source.TurnNumber,
                ActiveSeat = source.ActivePlayer.Value,
                FirstSeat = source.FirstPlayer.Value,
                OpeningDuel = source.OpeningDuel == null ? null : new OpeningDuelDto
                {
                    Phase = (int)source.OpeningDuel.Phase, Round = source.OpeningDuel.Round,
                    OwnChoice = (int?)source.OpeningDuel.OwnChoice,
                    OpponentLocked = source.OpeningDuel.OpponentLocked,
                    RevealedZero = (int?)source.OpeningDuel.RevealedZero,
                    RevealedOne = (int?)source.OpeningDuel.RevealedOne,
                    WinnerSeat = source.OpeningDuel.Winner?.Value
                },
                Phase = (int)source.Phase,
                AttackStep = (int)source.AttackStep,
                Outcome = (int)source.Outcome,
                WinnerSeat = source.WinnerPlayer?.Value,
                Players = source.Players.Select(ToPlayerDto).ToList(),
                PendingDecision = source.PendingDecision == null ? null :
                    new PendingDecisionDto
                    {
                        Kind = (int)source.PendingDecision.Kind,
                        Seat = source.PendingDecision.Player.Value
                    },
                PendingAttack = ToPendingAttackDto(source.PendingAttack),
                PendingTriggerCheck = ToTriggerDto(
                    source.PendingTriggerCheck),
                PendingEffectSession = ToEffectSessionDto(
                    source.PendingEffectSession),
                TimedEffects = source.TimedEffects.Select(item =>
                    new TimedEffectDto
                    {
                        Id = item.Id,
                        OwnerSeat = item.Owner.Value,
                        Expiry = (int)item.Expiry
                    }).ToList(),
                RevealedIdentities = source.RevealedIdentities.Select(item =>
                    new RevealedIdentityDto
                    {
                        OwnerSeat = item.Owner.Value,
                        IdentityToken = item.IdentityToken,
                        DefinitionId = item.DefinitionId,
                        Audience = (int)item.Audience,
                        Lifetime = (int)item.Lifetime,
                        Revision = item.Revision
                    }).ToList(),
                Events = source.Events.Select(item =>
                    new PlayerSnapshotEventDto
                    {
                        Revision = item.Revision,
                        EventIndex = item.EventIndex,
                        Type = (int)item.Type,
                        IdentityToken = item.IdentityToken,
                        Audience = (int)item.Audience
                    }).ToList(),
                PendingAttackEnd = ToAttackEndQueueDto(source.PendingAttackEnd),
                PlayableHandInstanceIds = source.PlayableHandInstanceIds.ToList(),
                ActivatableMainInstanceIds = source.ActivatableMainInstanceIds.ToList()
            };
        }

        private static PlayerStateDto ToPlayerDto(PlayerStateSnapshot source)
        {
            return new PlayerStateDto
            {
                Seat = source.Id.Value,
                MaximumActionPoints = source.MaximumActionPoints,
                AvailableActionPoints = source.AvailableActionPoints,
                GeneratedEnergyTotal = source.GeneratedEnergyTotal,
                TurnsStarted = source.TurnsStarted,
                Deck = ToZoneDto(source.Deck),
                Hand = ToZoneDto(source.Hand),
                Life = ToZoneDto(source.Life),
                RevealedLife = ToZoneDto(source.RevealedLife),
                FrontLine = ToZoneDto(source.FrontLine),
                EnergyLine = ToZoneDto(source.EnergyLine),
                Outside = ToZoneDto(source.Outside),
                Removed = ToZoneDto(source.Removed)
            };
        }

        private static ZoneDto ToZoneDto(ZoneSnapshot source)
        {
            return new ZoneDto
            {
                Count = source.Count,
                Cards = source.Cards.Select(ToCardDto).ToList()
            };
        }

        private static CardDto ToCardDto(CardSnapshot source)
        {
            return new CardDto
            {
                InstanceId = source.InstanceId,
                DefinitionId = source.DefinitionId,
                BackToken = source.BackToken,
                OwnerSeat = source.Owner.Value,
                ControllerSeat = source.Controller.Value,
                Zone = (int)source.Zone,
                Slot = source.Slot,
                Orientation = (int)source.Orientation,
                RaidAbilitiesEnabled = source.RaidAbilitiesEnabled,
                RaidLayers = source.RaidLayers.Select(ToLayerDto).ToList(),
                FaceDownAttachments = source.FaceDownAttachments
                    .Select(ToLayerDto).ToList(),
                Modifiers = source.Modifiers.Select(ToModifierDto).ToList(),
                PrintedBP = source.PrintedBP,
                CurrentBP = source.CurrentBP
            };
        }

        private static CardLayerDto ToLayerDto(CardLayerSnapshot source)
        {
            return new CardLayerDto
            {
                InstanceId = source.InstanceId,
                DefinitionId = source.DefinitionId,
                BackToken = source.BackToken,
                OwnerSeat = source.Owner.Value,
                ControllerSeat = source.Controller.Value
            };
        }

        private static CardModifierDto ToModifierDto(
            CardModifierSnapshot source)
        {
            return new CardModifierDto
            {
                Id = source.Id,
                BPDelta = source.BPDelta,
                GeneratedEnergyTotal = source.GeneratedEnergyTotal,
                GeneratedEnergyColors = source.GeneratedEnergyColors.Select(
                    item => new EnergyColorDto
                    {
                        Color = (int)item.Color,
                        Amount = item.Amount
                    }).ToList(),
                GrantedKeywords = source.GrantedKeywords.Select(item =>
                    (int)item).ToList(),
                Expiry = (int)source.Expiry
            };
        }

        private static PendingAttackDto ToPendingAttackDto(
            PendingAttackSnapshot source)
        {
            return source == null ? null : new PendingAttackDto
            {
                AttackingSeat = source.AttackingPlayer.Value,
                DefendingSeat = source.DefendingPlayer.Value,
                AttackerInstanceId = source.AttackerInstanceId,
                BlockerInstanceId = source.BlockerInstanceId,
                DamageAmount = source.DamageAmount,
                ReservedLifeBackTokens = source.ReservedLifeBackTokens.ToList(),
                DirectHitTargetCount = source.DirectHitTargetCount,
                EffectiveImpactTargetCount =
                    source.EffectiveImpactTargetCount
            };
        }

        private static AttackEndQueueDto ToAttackEndQueueDto(
            AttackEndQueueSnapshot source)
        {
            return source == null ? null : new AttackEndQueueDto
            {
                OwnerSeat = source.Owner.Value,
                CandidateInstanceIds = source.CandidateInstanceIds.ToList(),
                CurrentSourceInstanceId = source.CurrentSourceInstanceId
            };
        }

        private static TriggerCheckDto ToTriggerDto(
            TriggerCheckSnapshot source)
        {
            return source == null ? null : new TriggerCheckDto
            {
                DamageSourceSeat = source.DamageSourcePlayer.Value,
                DamagedSeat = source.DamagedPlayer.Value,
                RevealedInstanceIds = source.RevealedInstanceIds.ToList(),
                OrderedTriggerInstanceIds =
                    source.OrderedTriggerInstanceIds.ToList(),
                NextTriggerIndex = source.NextTriggerIndex,
                CurrentTriggerInstanceId = source.CurrentTriggerInstanceId
            };
        }

        private static EffectSessionDto ToEffectSessionDto(
            EffectSessionSnapshot source)
        {
            return source == null ? null : new EffectSessionDto
            {
                Id = source.Id,
                RuleId = source.RuleId,
                SourceInstanceId = source.SourceInstanceId,
                OwnerSeat = source.Owner.Value,
                Step = source.Step,
                StepId = source.StepId,
                ChoiceKind = (int)source.ChoiceKind,
                MinimumSelections = source.MinimumSelections,
                MaximumSelections = source.MaximumSelections,
                IsOptional = source.IsOptional,
                DeadlineUtcTicks = source.DeadlineUtcTicks,
                Candidates = source.Candidates.Select(item =>
                    new EffectSessionCandidateDto
                    {
                        Token = item.Token,
                        DefinitionId = item.DefinitionId,
                        DisplayText = item.DisplayText
                    }).ToList()
            };
        }

        private static MatchEventDto ToEventDto(MatchEvent source)
        {
            return new MatchEventDto
            {
                Revision = source.Revision,
                EventIndex = source.EventIndex,
                Type = (int)source.EventType,
                Payload = source.Payload
            };
        }

        private static PlayerSnapshot ToSnapshot(PlayerSnapshotDto dto)
        {
            return new PlayerSnapshot(dto.MatchId, dto.Revision,
                dto.TurnNumber, new PlayerId(dto.ActiveSeat),
                (UAPhase)dto.Phase, (AttackStep)dto.AttackStep,
                (MatchOutcome)dto.Outcome,
                dto.WinnerSeat.HasValue
                    ? new PlayerId?(new PlayerId(dto.WinnerSeat.Value))
                    : null,
                dto.Players.Select(ToPlayer),
                dto.PendingDecision == null ? null :
                    new PendingDecisionSnapshot(
                        (DecisionKind)dto.PendingDecision.Kind,
                        new PlayerId(dto.PendingDecision.Seat)),
                ToPendingAttack(dto.PendingAttack),
                ToTrigger(dto.PendingTriggerCheck),
                ToEffectSession(dto.PendingEffectSession),
                dto.TimedEffects.Select(item => new TimedEffectSnapshot(
                    item.Id, new PlayerId(item.OwnerSeat),
                    (EffectExpiry)item.Expiry)),
                dto.RevealedIdentities.Select(item =>
                    new RevealedIdentitySnapshot(
                        new PlayerId(item.OwnerSeat), item.IdentityToken,
                        item.DefinitionId, (RevealAudience)item.Audience,
                        (RevealLifetime)item.Lifetime, item.Revision)),
                dto.Events.Select(item => new PlayerSnapshotEvent(
                    item.Revision, item.EventIndex,
                    (PlayerSnapshotEventType)item.Type,
                    item.IdentityToken, (RevealAudience)item.Audience)),
                ToAttackEndQueue(dto.PendingAttackEnd),
                dto.PlayableHandInstanceIds,
                dto.ActivatableMainInstanceIds,
                new PlayerId(dto.FirstSeat),
                dto.OpeningDuel == null ? null : new OpeningDuelSnapshot(
                    (OpeningDuelPhase)dto.OpeningDuel.Phase, dto.OpeningDuel.Round,
                    (RpsChoice?)dto.OpeningDuel.OwnChoice, dto.OpeningDuel.OpponentLocked,
                    (RpsChoice?)dto.OpeningDuel.RevealedZero, (RpsChoice?)dto.OpeningDuel.RevealedOne,
                    dto.OpeningDuel.WinnerSeat.HasValue ? new PlayerId?(new PlayerId(dto.OpeningDuel.WinnerSeat.Value)) : null));
        }

        private static PlayerStateSnapshot ToPlayer(PlayerStateDto dto)
        {
            return new PlayerStateSnapshot(new PlayerId(dto.Seat),
                dto.MaximumActionPoints, dto.AvailableActionPoints,
                dto.GeneratedEnergyTotal, dto.TurnsStarted,
                ToZone(dto.Deck), ToZone(dto.Hand),
                ToZone(dto.Life), ToZone(dto.RevealedLife),
                ToZone(dto.FrontLine), ToZone(dto.EnergyLine),
                ToZone(dto.Outside), ToZone(dto.Removed));
        }

        private static ZoneSnapshot ToZone(ZoneDto dto)
        {
            return new ZoneSnapshot(dto.Count, dto.Cards.Select(ToCard));
        }

        private static CardSnapshot ToCard(CardDto dto)
        {
            return new CardSnapshot(dto.InstanceId, dto.DefinitionId,
                dto.BackToken, new PlayerId(dto.OwnerSeat),
                new PlayerId(dto.ControllerSeat), (CardZone)dto.Zone,
                dto.Slot, (CardOrientation)dto.Orientation,
                dto.RaidAbilitiesEnabled, dto.RaidLayers.Select(ToLayer),
                dto.FaceDownAttachments.Select(ToLayer),
                dto.Modifiers.Select(ToModifier), dto.PrintedBP, dto.CurrentBP);
        }

        private static CardLayerSnapshot ToLayer(CardLayerDto dto)
        {
            return new CardLayerSnapshot(dto.InstanceId, dto.DefinitionId,
                dto.BackToken, new PlayerId(dto.OwnerSeat),
                new PlayerId(dto.ControllerSeat));
        }

        private static CardModifierSnapshot ToModifier(CardModifierDto dto)
        {
            return new CardModifierSnapshot(dto.Id, dto.BPDelta,
                dto.GeneratedEnergyTotal,
                dto.GeneratedEnergyColors.Select(item =>
                    new EnergyColorSnapshot((UAColor)item.Color, item.Amount)),
                dto.GrantedKeywords.Select(item => (Keyword)item),
                (EffectExpiry)dto.Expiry);
        }

        private static PendingAttackSnapshot ToPendingAttack(
            PendingAttackDto dto)
        {
            return dto == null ? null : new PendingAttackSnapshot(
                new PlayerId(dto.AttackingSeat),
                new PlayerId(dto.DefendingSeat), dto.AttackerInstanceId,
                dto.BlockerInstanceId, dto.DamageAmount,
                dto.ReservedLifeBackTokens, dto.DirectHitTargetCount,
                dto.EffectiveImpactTargetCount);
        }

        private static AttackEndQueueSnapshot ToAttackEndQueue(
            AttackEndQueueDto dto)
        {
            return dto == null ? null : new AttackEndQueueSnapshot(
                new PlayerId(dto.OwnerSeat), dto.CandidateInstanceIds,
                dto.CurrentSourceInstanceId);
        }

        private static TriggerCheckSnapshot ToTrigger(TriggerCheckDto dto)
        {
            return dto == null ? null : new TriggerCheckSnapshot(
                new PlayerId(dto.DamageSourceSeat),
                new PlayerId(dto.DamagedSeat), dto.RevealedInstanceIds,
                dto.OrderedTriggerInstanceIds, dto.NextTriggerIndex,
                dto.CurrentTriggerInstanceId);
        }

        private static EffectSessionSnapshot ToEffectSession(
            EffectSessionDto dto)
        {
            return dto == null ? null : new EffectSessionSnapshot(dto.Id,
                dto.RuleId, dto.SourceInstanceId,
                new PlayerId(dto.OwnerSeat), dto.Step, dto.StepId,
                (EffectChoiceKind)dto.ChoiceKind, dto.MinimumSelections,
                dto.MaximumSelections, dto.IsOptional, dto.DeadlineUtcTicks,
                dto.Candidates.Select(item =>
                    new EffectSessionCandidateSnapshot(item.Token,
                        item.DefinitionId, item.DisplayText)));
        }

        private static MatchEvent ToEvent(MatchEventDto dto)
        {
            return new MatchEvent(dto.Revision, dto.EventIndex,
                (MatchEventType)dto.Type, dto.Payload);
        }

        private static void ValidateSnapshotDelivery(SnapshotDeliveryDto dto)
        {
            if (dto == null || dto.Version != WireVersion ||
                dto.ViewerSeat < 0 || dto.ViewerSeat > 1 ||
                dto.Snapshot == null || !ValidCollection(dto.Events))
                throw new FormatException("Invalid snapshot delivery.");
            ValidateSnapshot(dto.Snapshot, dto.ViewerSeat);
            ValidateOrderedEvents(dto.Events,
                item => item.Revision, item => item.EventIndex);
            foreach (MatchEventDto item in dto.Events)
            {
                if (item == null || item.Revision < 0 || item.EventIndex < 0 ||
                    !Enum.IsDefined(typeof(MatchEventType), item.Type) ||
                    item.Payload == null || !Optional(item.Payload))
                    throw new FormatException("Invalid match event.");
            }
        }

        private static void ValidateSnapshot(PlayerSnapshotDto dto,
            int viewerSeat)
        {
            if (!Required(dto.MatchId) || dto.Revision < 0 ||
                dto.TurnNumber < 1 || dto.FirstSeat < 0 || dto.FirstSeat > 1 || dto.ActiveSeat < 0 ||
                dto.ActiveSeat > 1 || !Enum.IsDefined(typeof(UAPhase),
                    dto.Phase) || !Enum.IsDefined(typeof(AttackStep),
                    dto.AttackStep) || !Enum.IsDefined(typeof(MatchOutcome),
                    dto.Outcome) || (dto.WinnerSeat.HasValue &&
                    (dto.WinnerSeat < 0 || dto.WinnerSeat > 1)) ||
                dto.Players == null || dto.Players.Count != 2 ||
                dto.Players[0].Seat != 0 || dto.Players[1].Seat != 1 ||
                !ValidCollection(dto.TimedEffects) ||
                !ValidCollection(dto.RevealedIdentities) ||
                !ValidCollection(dto.Events))
                throw new FormatException("Invalid snapshot header.");

            foreach (PlayerStateDto player in dto.Players)
                ValidatePlayer(player, viewerSeat);
            ValidateOpeningDuel(dto, viewerSeat);
            ValidateDecision(dto.PendingDecision);
            ValidateAttack(dto.PendingAttack);
            ValidateAttackEndQueue(dto.PendingAttackEnd, dto.Players);
            ValidateMainActionAvailability(dto, viewerSeat);
            ValidateTrigger(dto.PendingTriggerCheck);
            ValidateEffectSession(dto.PendingEffectSession);
            foreach (TimedEffectDto effect in dto.TimedEffects)
            {
                if (effect == null || !Required(effect.Id) ||
                    effect.OwnerSeat < 0 || effect.OwnerSeat > 1 ||
                    !Enum.IsDefined(typeof(EffectExpiry), effect.Expiry))
                    throw new FormatException("Invalid timed effect.");
            }
            foreach (RevealedIdentityDto reveal in dto.RevealedIdentities)
            {
                if (reveal == null || reveal.OwnerSeat < 0 ||
                    reveal.OwnerSeat > 1 || !Required(reveal.IdentityToken) ||
                    !Required(reveal.DefinitionId) || reveal.Revision < 0 ||
                    !Enum.IsDefined(typeof(RevealAudience), reveal.Audience) ||
                    !Enum.IsDefined(typeof(RevealLifetime), reveal.Lifetime))
                    throw new FormatException("Invalid revealed identity.");
            }
            ValidateOrderedEvents(dto.Events,
                item => item.Revision, item => item.EventIndex);
            foreach (PlayerSnapshotEventDto item in dto.Events)
            {
                if (item == null || item.Revision < 0 || item.EventIndex < 0 ||
                    !Enum.IsDefined(typeof(PlayerSnapshotEventType),
                        item.Type) || !Required(item.IdentityToken) ||
                    !Enum.IsDefined(typeof(RevealAudience), item.Audience))
                    throw new FormatException("Invalid snapshot event.");
            }
        }

        private static void ValidateOpeningDuel(PlayerSnapshotDto snapshot, int viewerSeat)
        {
            OpeningDuelDto duel = snapshot.OpeningDuel;
            if (duel == null) return;
            bool validChoice(int? value) => !value.HasValue || ValidEnum<RpsChoice>(value);
            if (!Enum.IsDefined(typeof(OpeningDuelPhase), duel.Phase) || duel.Round < 1 ||
                !validChoice(duel.OwnChoice) || !validChoice(duel.RevealedZero) || !validChoice(duel.RevealedOne) ||
                duel.RevealedZero.HasValue != duel.RevealedOne.HasValue ||
                duel.WinnerSeat.HasValue && (duel.WinnerSeat < 0 || duel.WinnerSeat > 1))
                throw new FormatException("Invalid opening duel.");
            if (duel.Phase == (int)OpeningDuelPhase.Choosing)
            {
                if (duel.WinnerSeat.HasValue || duel.OwnChoice.HasValue && duel.OpponentLocked ||
                    (duel.Round == 1 ? duel.RevealedZero.HasValue : !duel.RevealedZero.HasValue || duel.RevealedZero != duel.RevealedOne))
                    throw new FormatException("Unresolved opening choices cannot be revealed.");
            }
            else
            {
                if (!duel.RevealedZero.HasValue || duel.RevealedZero == duel.RevealedOne || !duel.OpponentLocked ||
                    duel.OwnChoice != (viewerSeat == 0 ? duel.RevealedZero : duel.RevealedOne) ||
                    duel.WinnerSeat != ((duel.RevealedZero.Value - duel.RevealedOne.Value + 3) % 3 == 1 ? 0 : 1))
                    throw new FormatException("Resolved opening result is inconsistent.");
            }
            if (duel.Phase != (int)OpeningDuelPhase.Complete &&
                (snapshot.PendingDecision != null || snapshot.PendingEffectSession != null || snapshot.PendingAttack != null ||
                 snapshot.Phase != (int)UAPhase.Start || snapshot.Outcome != (int)MatchOutcome.InProgress ||
                 snapshot.Players.Any(player => player.Hand.Count != 0 || player.Life.Count != 0 || player.TurnsStarted != 0)))
                throw new FormatException("Opening duel must precede hands and turns.");
        }

        private static void ValidatePlayer(PlayerStateDto player,
            int viewerSeat)
        {
            if (player == null || player.Seat < 0 || player.Seat > 1 ||
                player.MaximumActionPoints < 0 ||
                player.AvailableActionPoints < 0 ||
                player.AvailableActionPoints > player.MaximumActionPoints ||
                player.TurnsStarted < 0)
                throw new FormatException("Invalid player snapshot.");
            ValidateZone(player.Deck, CardZone.Deck, false, true);
            ValidateZone(player.Hand, CardZone.Hand,
                player.Seat == viewerSeat, false);
            ValidateZone(player.Life, CardZone.Life, false, false);
            ValidateZone(player.RevealedLife, CardZone.RevealedLife,
                true, false);
            ValidateZone(player.FrontLine, CardZone.FrontLine, true, false);
            ValidateZone(player.EnergyLine, CardZone.EnergyLine, true, false);
            ValidateZone(player.Outside, CardZone.Outside, true, false);
            ValidateZone(player.Removed, CardZone.Removed, true, false);
        }

        private static void ValidateMainActionAvailability(
            PlayerSnapshotDto dto, int viewerSeat)
        {
            if (!ValidStrings(dto.PlayableHandInstanceIds, true) ||
                !ValidStrings(dto.ActivatableMainInstanceIds, true) ||
                dto.PlayableHandInstanceIds.Distinct(StringComparer.Ordinal)
                    .Count() != dto.PlayableHandInstanceIds.Count ||
                dto.ActivatableMainInstanceIds.Distinct(StringComparer.Ordinal)
                    .Count() != dto.ActivatableMainInstanceIds.Count)
                throw new FormatException("Invalid main action availability.");

            PlayerStateDto viewer = dto.Players[viewerSeat];
            ISet<string> visibleHand = new HashSet<string>(
                viewer.Hand.Cards.Where(card => card.InstanceId != null &&
                    card.DefinitionId != null && card.OwnerSeat == viewerSeat)
                    .Select(card => card.InstanceId), StringComparer.Ordinal);
            ISet<string> visibleMain = new HashSet<string>(
                viewer.FrontLine.Cards.Concat(viewer.EnergyLine.Cards)
                    .Concat(viewer.Outside.Cards)
                    .Where(card => card.InstanceId != null &&
                        card.DefinitionId != null &&
                        card.ControllerSeat == viewerSeat)
                    .Select(card => card.InstanceId), StringComparer.Ordinal);
            if (dto.PlayableHandInstanceIds.Any(id => !visibleHand.Contains(id)) ||
                dto.ActivatableMainInstanceIds.Any(id => !visibleMain.Contains(id)))
                throw new FormatException(
                    "Main action availability is not visible to viewer.");
        }

        private static void ValidateZone(ZoneDto zone, CardZone expected,
            bool identityVisible, bool deck)
        {
            if (zone == null || zone.Count < 0 ||
                !ValidCollection(zone.Cards) ||
                (deck && zone.Cards.Count != 0) ||
                (!deck && zone.Count != zone.Cards.Count))
                throw new FormatException("Invalid zone snapshot.");
            foreach (CardDto card in zone.Cards)
            {
                if (card == null || card.Zone != (int)expected ||
                    card.OwnerSeat < 0 || card.OwnerSeat > 1 ||
                    card.ControllerSeat < 0 || card.ControllerSeat > 1 ||
                    !Enum.IsDefined(typeof(CardOrientation),
                        card.Orientation) || card.Slot < -1 || card.Slot > 3 ||
                    !ValidCollection(card.RaidLayers) ||
                    !ValidCollection(card.FaceDownAttachments) ||
                    !ValidCollection(card.Modifiers) ||
                    card.PrintedBP.HasValue != card.CurrentBP.HasValue ||
                    (card.PrintedBP.HasValue && card.PrintedBP.Value < 0) ||
                    (expected != CardZone.FrontLine &&
                     expected != CardZone.EnergyLine &&
                     (card.PrintedBP.HasValue || card.CurrentBP.HasValue)))
                    throw new FormatException("Invalid card snapshot.");
                ValidateIdentity(card.InstanceId, card.DefinitionId,
                    card.BackToken, identityVisible);
                foreach (CardLayerDto layer in card.RaidLayers)
                    ValidateLayer(layer, true);
                foreach (CardLayerDto layer in card.FaceDownAttachments)
                    ValidateLayer(layer,
                        !string.IsNullOrWhiteSpace(layer?.InstanceId));
                foreach (CardModifierDto modifier in card.Modifiers)
                    ValidateModifier(modifier);
            }
        }

        private static void ValidateLayer(CardLayerDto layer, bool visible)
        {
            if (layer == null || layer.OwnerSeat < 0 || layer.OwnerSeat > 1 ||
                layer.ControllerSeat < 0 || layer.ControllerSeat > 1)
                throw new FormatException("Invalid card layer.");
            ValidateIdentity(layer.InstanceId, layer.DefinitionId,
                layer.BackToken, visible);
        }

        private static void ValidateIdentity(string instanceId,
            string definitionId, string backToken, bool visible)
        {
            if (visible)
            {
                if (!Required(instanceId) || !Required(definitionId) ||
                    backToken != null)
                    throw new FormatException("Visible identity is invalid.");
            }
            else if (instanceId != null || definitionId != null ||
                !Required(backToken))
            {
                throw new FormatException("Hidden identity is invalid.");
            }
        }

        private static void ValidateModifier(CardModifierDto modifier)
        {
            if (modifier == null || !Required(modifier.Id) ||
                modifier.GeneratedEnergyTotal < 0 ||
                !ValidCollection(modifier.GeneratedEnergyColors) ||
                !ValidCollection(modifier.GrantedKeywords) ||
                !Enum.IsDefined(typeof(EffectExpiry), modifier.Expiry) ||
                modifier.GrantedKeywords.Any(item =>
                    !Enum.IsDefined(typeof(Keyword), item)))
                throw new FormatException("Invalid card modifier.");
            foreach (EnergyColorDto color in modifier.GeneratedEnergyColors)
            {
                if (color == null || color.Amount <= 0 ||
                    !Enum.IsDefined(typeof(UAColor), color.Color))
                    throw new FormatException("Invalid energy color.");
            }
        }

        private static void ValidateDecision(PendingDecisionDto dto)
        {
            if (dto != null && (!Enum.IsDefined(typeof(DecisionKind),
                    dto.Kind) || dto.Seat < 0 || dto.Seat > 1))
                throw new FormatException("Invalid pending decision.");
        }

        private static void ValidateAttack(PendingAttackDto dto)
        {
            if (dto != null && (dto.AttackingSeat < 0 ||
                    dto.AttackingSeat > 1 || dto.DefendingSeat < 0 ||
                    dto.DefendingSeat > 1 ||
                    !Required(dto.AttackerInstanceId) ||
                    !Optional(dto.BlockerInstanceId) || dto.DamageAmount < 0 ||
                    dto.DirectHitTargetCount < 0 ||
                    dto.EffectiveImpactTargetCount < 0 ||
                    !ValidStrings(dto.ReservedLifeBackTokens, true) ||
                    dto.ReservedLifeBackTokens
                        .Distinct(StringComparer.Ordinal).Count() !=
                        dto.ReservedLifeBackTokens.Count))
                throw new FormatException("Invalid pending attack.");
        }

        private static void ValidateAttackEndQueue(AttackEndQueueDto dto,
            IReadOnlyList<PlayerStateDto> players)
        {
            if (dto == null)
                return;
            if (dto.OwnerSeat < 0 || dto.OwnerSeat > 1 ||
                !ValidStrings(dto.CandidateInstanceIds, false) ||
                dto.CandidateInstanceIds.Distinct(StringComparer.Ordinal)
                    .Count() != dto.CandidateInstanceIds.Count ||
                (dto.CurrentSourceInstanceId != null &&
                 !Required(dto.CurrentSourceInstanceId)) ||
                (dto.CurrentSourceInstanceId != null &&
                 !dto.CandidateInstanceIds.Contains(
                    dto.CurrentSourceInstanceId, StringComparer.Ordinal)))
            {
                throw new FormatException("Invalid Attack End queue.");
            }

            ISet<string> publicSources = new HashSet<string>(
                players[dto.OwnerSeat].FrontLine.Cards.Concat(
                    players[dto.OwnerSeat].EnergyLine.Cards).Select(
                        card => card.InstanceId), StringComparer.Ordinal);
            if (dto.CandidateInstanceIds.Any(candidate =>
                    !publicSources.Contains(candidate)))
            {
                throw new FormatException("Attack End source is not public.");
            }
        }

        private static void ValidateTrigger(TriggerCheckDto dto)
        {
            if (dto == null)
                return;
            if (dto.DamageSourceSeat < 0 || dto.DamageSourceSeat > 1 ||
                dto.DamagedSeat < 0 || dto.DamagedSeat > 1 ||
                !ValidStrings(dto.RevealedInstanceIds, false) ||
                !ValidStrings(dto.OrderedTriggerInstanceIds, true) ||
                dto.NextTriggerIndex < 0 || dto.NextTriggerIndex >
                    dto.OrderedTriggerInstanceIds.Count ||
                !Optional(dto.CurrentTriggerInstanceId))
                throw new FormatException("Invalid trigger check.");
        }

        private static void ValidateEffectSession(EffectSessionDto dto)
        {
            if (dto == null)
                return;
            if (!Required(dto.Id) || !Required(dto.RuleId) ||
                !Optional(dto.SourceInstanceId) || dto.OwnerSeat < 0 ||
                dto.OwnerSeat > 1 || dto.Step < 0 || !Required(dto.StepId) ||
                !Enum.IsDefined(typeof(EffectChoiceKind), dto.ChoiceKind) ||
                dto.MinimumSelections < 0 || dto.MaximumSelections <
                    dto.MinimumSelections || !ValidCollection(dto.Candidates))
                throw new FormatException("Invalid effect session.");
            var selectableTokens = new HashSet<string>(StringComparer.Ordinal);
            foreach (EffectSessionCandidateDto candidate in dto.Candidates)
            {
                if (candidate == null || candidate.Token == null ||
                    candidate.Token.Length > MaximumStringLength ||
                    candidate.Token.Length > 0 && !Required(candidate.Token) ||
                    dto.ChoiceKind == (int)EffectChoiceKind.Option &&
                        candidate.Token.Length == 0 ||
                    !string.IsNullOrEmpty(candidate.Token) &&
                        !selectableTokens.Add(candidate.Token) ||
                    !Optional(candidate.DefinitionId) ||
                    !Optional(candidate.DisplayText))
                    throw new FormatException("Invalid effect candidate.");
            }
        }

        private static void ValidateOrderedEvents<T>(IReadOnlyList<T> events,
            Func<T, long> revision, Func<T, int> index)
        {
            long previousRevision = -1;
            int previousIndex = -1;
            foreach (T item in events)
            {
                if (item == null)
                    throw new FormatException("Null event.");
                long currentRevision = revision(item);
                int currentIndex = index(item);
                if (currentRevision < previousRevision ||
                    (currentRevision == previousRevision &&
                     currentIndex <= previousIndex))
                    throw new FormatException("Events are out of order.");
                previousRevision = currentRevision;
                previousIndex = currentIndex;
            }
        }

        private static byte[] SerializeBounded<T>(T dto)
        {
            byte[] bytes = StrictUtf8.GetBytes(JsonConvert.SerializeObject(
                dto, Formatting.None, JsonSettings));
            if (bytes.Length == 0 || bytes.Length > MaximumPayloadBytes)
                throw new InvalidOperationException(
                    "The wire payload exceeds the configured limit.");
            return bytes;
        }

        private static bool TryDeserialize<T>(byte[] payload, out T dto)
        {
            dto = default;
            if (payload == null || payload.Length == 0 ||
                payload.Length > MaximumPayloadBytes)
                return false;
            try
            {
                string json = StrictUtf8.GetString(payload);
                dto = JsonConvert.DeserializeObject<T>(json, JsonSettings);
                return dto != null;
            }
            catch (Exception exception) when (IsWireFailure(exception))
            {
                dto = default;
                return false;
            }
        }

        private static bool Required(string value)
        {
            return !string.IsNullOrWhiteSpace(value) &&
                value.Length <= MaximumStringLength;
        }

        private static bool Optional(string value)
        {
            return value == null || value.Length <= MaximumStringLength;
        }

        private static bool ValidStrings(IReadOnlyCollection<string> values,
            bool allowEmpty)
        {
            return values != null && values.Count <= MaximumCollectionCount &&
                (allowEmpty || values.Count > 0) && values.All(Required);
        }

        private static bool ValidCollection<T>(IReadOnlyCollection<T> values)
        {
            return values != null && values.Count <= MaximumCollectionCount;
        }

        private static bool ValidEnum<T>(int? value) where T : struct
        {
            return value.HasValue && Enum.IsDefined(typeof(T), value.Value);
        }

        private static bool ValidSlot(int? value)
        {
            return value.HasValue && value.Value >= -1 && value.Value <= 3;
        }

        private static bool IsWireFailure(Exception exception)
        {
            return exception is JsonException || exception is DecoderFallbackException ||
                exception is ArgumentException || exception is FormatException ||
                exception is InvalidOperationException ||
                exception is OverflowException;
        }
    }
}
