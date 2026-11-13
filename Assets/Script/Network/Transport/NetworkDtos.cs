using System.Collections.Generic;
using Newtonsoft.Json;

namespace FYP.UA.Networking
{
    internal enum MatchCommandWireType
    {
        AdvancePhase = 1,
        DecideMulligan = 2,
        DecideExtraDraw = 3,
        ResolveHandLimit = 4,
        PlayCharacter = 5,
        PlayField = 6,
        PlayEvent = 7,
        Raid = 8,
        MoveCards = 9,
        DeclareAttack = 10,
        DeclareBlock = 11,
        PassBlock = 12,
        SelectLifeCards = 13,
        OrderLifeTriggers = 14,
        ResolveTriggerTarget = 15,
        ResolveRaidTrigger = 16,
        ActivateMain = 17,
        ChooseOption = 18,
        ChooseCards = 19,
        OrderCards = 20,
        CancelOptionalChoice = 21,
        BeginBlockSelection = 22,
        SelectPhase = 23,
        SubmitRpsChoice = 24,
        ChooseTurnOrder = 25
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class MatchCommandWireDto
    {
        [JsonProperty("version", Order = 0, Required = Required.Always)]
        public int Version;

        [JsonProperty("matchId", Order = 1, Required = Required.Always)]
        public string MatchId;

        [JsonProperty("actionId", Order = 2, Required = Required.Always)]
        public string ActionId;

        [JsonProperty("expectedRevision", Order = 3,
            Required = Required.Always)]
        public long ExpectedRevision;

        [JsonProperty("commandType", Order = 4, Required = Required.Always)]
        public int CommandType;

        [JsonProperty("payload", Order = 5, Required = Required.Always)]
        public MatchCommandPayloadDto Payload;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class MatchCommandPayloadDto
    {
        [JsonProperty("boolValue", Order = 0,
            NullValueHandling = NullValueHandling.Ignore)]
        public bool? BoolValue;

        [JsonProperty("handInstanceId", Order = 1,
            NullValueHandling = NullValueHandling.Ignore)]
        public string HandInstanceId;

        [JsonProperty("targetZone", Order = 2,
            NullValueHandling = NullValueHandling.Ignore)]
        public int? TargetZone;

        [JsonProperty("replacementInstanceId", Order = 3,
            NullValueHandling = NullValueHandling.Ignore)]
        public string ReplacementInstanceId;

        [JsonProperty("targetSlot", Order = 4,
            NullValueHandling = NullValueHandling.Ignore)]
        public int? TargetSlot;

        [JsonProperty("targetTopInstanceId", Order = 5,
            NullValueHandling = NullValueHandling.Ignore)]
        public string TargetTopInstanceId;

        [JsonProperty("moves", Order = 6,
            NullValueHandling = NullValueHandling.Ignore)]
        public List<MoveSelectionDto> Moves;

        [JsonProperty("replacementInstanceIds", Order = 7,
            NullValueHandling = NullValueHandling.Ignore)]
        public List<string> ReplacementInstanceIds;

        [JsonProperty("attackerInstanceId", Order = 8,
            NullValueHandling = NullValueHandling.Ignore)]
        public string AttackerInstanceId;

        [JsonProperty("blockerInstanceId", Order = 9,
            NullValueHandling = NullValueHandling.Ignore)]
        public string BlockerInstanceId;

        [JsonProperty("effectSessionId", Order = 10,
            NullValueHandling = NullValueHandling.Ignore)]
        public string EffectSessionId;

        [JsonProperty("tokens", Order = 11,
            NullValueHandling = NullValueHandling.Ignore)]
        public List<string> Tokens;

        [JsonProperty("targetToken", Order = 12,
            NullValueHandling = NullValueHandling.Ignore)]
        public string TargetToken;

        [JsonProperty("candidateToken", Order = 13,
            NullValueHandling = NullValueHandling.Ignore)]
        public string CandidateToken;

        [JsonProperty("sourceInstanceId", Order = 14,
            NullValueHandling = NullValueHandling.Ignore)]
        public string SourceInstanceId;

        [JsonProperty("optionToken", Order = 15,
            NullValueHandling = NullValueHandling.Ignore)]
        public string OptionToken;

        [JsonProperty("targetPhase", Order = 16,
            NullValueHandling = NullValueHandling.Ignore)]
        public int? TargetPhase;

        [JsonProperty("round", Order = 17, NullValueHandling = NullValueHandling.Ignore)]
        public int? Round;
        [JsonProperty("rpsChoice", Order = 18, NullValueHandling = NullValueHandling.Ignore)]
        public int? RpsChoice;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class MoveSelectionDto
    {
        [JsonProperty("topInstanceId", Order = 0, Required = Required.Always)]
        public string TopInstanceId;

        [JsonProperty("targetZone", Order = 1, Required = Required.Always)]
        public int TargetZone;

        [JsonProperty("targetSlot", Order = 2, Required = Required.Always)]
        public int TargetSlot;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class SnapshotDeliveryDto
    {
        [JsonProperty("version", Order = 0, Required = Required.Always)]
        public int Version;

        [JsonProperty("viewerSeat", Order = 1, Required = Required.Always)]
        public int ViewerSeat;

        [JsonProperty("snapshot", Order = 2, Required = Required.Always)]
        public PlayerSnapshotDto Snapshot;

        [JsonProperty("events", Order = 3, Required = Required.Always)]
        public List<MatchEventDto> Events;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class PlayerSnapshotDto
    {
        [JsonProperty("matchId", Order = 0, Required = Required.Always)]
        public string MatchId;
        [JsonProperty("revision", Order = 1, Required = Required.Always)]
        public long Revision;
        [JsonProperty("turnNumber", Order = 2, Required = Required.Always)]
        public int TurnNumber;
        [JsonProperty("activeSeat", Order = 3, Required = Required.Always)]
        public int ActiveSeat;
        [JsonProperty("phase", Order = 4, Required = Required.Always)]
        public int Phase;
        [JsonProperty("attackStep", Order = 5, Required = Required.Always)]
        public int AttackStep;
        [JsonProperty("outcome", Order = 6, Required = Required.Always)]
        public int Outcome;
        [JsonProperty("winnerSeat", Order = 7,
            NullValueHandling = NullValueHandling.Include)]
        public int? WinnerSeat;
        [JsonProperty("players", Order = 8, Required = Required.Always)]
        public List<PlayerStateDto> Players;
        [JsonProperty("pendingDecision", Order = 9,
            NullValueHandling = NullValueHandling.Include)]
        public PendingDecisionDto PendingDecision;
        [JsonProperty("pendingAttack", Order = 10,
            NullValueHandling = NullValueHandling.Include)]
        public PendingAttackDto PendingAttack;
        [JsonProperty("pendingTriggerCheck", Order = 11,
            NullValueHandling = NullValueHandling.Include)]
        public TriggerCheckDto PendingTriggerCheck;
        [JsonProperty("pendingEffectSession", Order = 12,
            NullValueHandling = NullValueHandling.Include)]
        public EffectSessionDto PendingEffectSession;
        [JsonProperty("timedEffects", Order = 13, Required = Required.Always)]
        public List<TimedEffectDto> TimedEffects;
        [JsonProperty("revealedIdentities", Order = 14,
            Required = Required.Always)]
        public List<RevealedIdentityDto> RevealedIdentities;
        [JsonProperty("events", Order = 15, Required = Required.Always)]
        public List<PlayerSnapshotEventDto> Events;
        [JsonProperty("pendingAttackEnd", Order = 16,
            NullValueHandling = NullValueHandling.Include)]
        public AttackEndQueueDto PendingAttackEnd;
        [JsonProperty("playableHandInstanceIds", Order = 17,
            Required = Required.Always)]
        public List<string> PlayableHandInstanceIds;
        [JsonProperty("activatableMainInstanceIds", Order = 18,
            Required = Required.Always)]
        public List<string> ActivatableMainInstanceIds;

        [JsonProperty("firstSeat", Order = 19, Required = Required.Always)]
        public int FirstSeat;
        [JsonProperty("openingDuel", Order = 20, NullValueHandling = NullValueHandling.Include)]
        public OpeningDuelDto OpeningDuel;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class OpeningDuelDto
    {
        [JsonProperty("phase", Required = Required.Always)] public int Phase;
        [JsonProperty("round", Required = Required.Always)] public int Round;
        [JsonProperty("ownChoice")] public int? OwnChoice;
        [JsonProperty("opponentLocked", Required = Required.Always)] public bool OpponentLocked;
        [JsonProperty("revealedZero")] public int? RevealedZero;
        [JsonProperty("revealedOne")] public int? RevealedOne;
        [JsonProperty("winnerSeat")] public int? WinnerSeat;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class PlayerStateDto
    {
        [JsonProperty("seat", Order = 0, Required = Required.Always)]
        public int Seat;
        [JsonProperty("maximumActionPoints", Order = 1,
            Required = Required.Always)]
        public int MaximumActionPoints;
        [JsonProperty("availableActionPoints", Order = 2,
            Required = Required.Always)]
        public int AvailableActionPoints;
        [JsonProperty("generatedEnergyTotal", Order = 3,
            Required = Required.Always)]
        public int GeneratedEnergyTotal;
        [JsonProperty("turnsStarted", Order = 4, Required = Required.Always)]
        public int TurnsStarted;
        [JsonProperty("deck", Order = 5, Required = Required.Always)]
        public ZoneDto Deck;
        [JsonProperty("hand", Order = 6, Required = Required.Always)]
        public ZoneDto Hand;
        [JsonProperty("life", Order = 7, Required = Required.Always)]
        public ZoneDto Life;
        [JsonProperty("revealedLife", Order = 8, Required = Required.Always)]
        public ZoneDto RevealedLife;
        [JsonProperty("frontLine", Order = 9, Required = Required.Always)]
        public ZoneDto FrontLine;
        [JsonProperty("energyLine", Order = 10, Required = Required.Always)]
        public ZoneDto EnergyLine;
        [JsonProperty("outside", Order = 11, Required = Required.Always)]
        public ZoneDto Outside;
        [JsonProperty("removed", Order = 12, Required = Required.Always)]
        public ZoneDto Removed;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class ZoneDto
    {
        [JsonProperty("count", Order = 0, Required = Required.Always)]
        public int Count;
        [JsonProperty("cards", Order = 1, Required = Required.Always)]
        public List<CardDto> Cards;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class CardDto
    {
        [JsonProperty("instanceId", Order = 0,
            NullValueHandling = NullValueHandling.Include)]
        public string InstanceId;
        [JsonProperty("definitionId", Order = 1,
            NullValueHandling = NullValueHandling.Include)]
        public string DefinitionId;
        [JsonProperty("backToken", Order = 2,
            NullValueHandling = NullValueHandling.Include)]
        public string BackToken;
        [JsonProperty("ownerSeat", Order = 3, Required = Required.Always)]
        public int OwnerSeat;
        [JsonProperty("controllerSeat", Order = 4,
            Required = Required.Always)]
        public int ControllerSeat;
        [JsonProperty("zone", Order = 5, Required = Required.Always)]
        public int Zone;
        [JsonProperty("slot", Order = 6, Required = Required.Always)]
        public int Slot;
        [JsonProperty("orientation", Order = 7, Required = Required.Always)]
        public int Orientation;
        [JsonProperty("raidAbilitiesEnabled", Order = 8,
            Required = Required.Always)]
        public bool RaidAbilitiesEnabled;
        [JsonProperty("raidLayers", Order = 9, Required = Required.Always)]
        public List<CardLayerDto> RaidLayers;
        [JsonProperty("faceDownAttachments", Order = 10,
            Required = Required.Always)]
        public List<CardLayerDto> FaceDownAttachments;
        [JsonProperty("modifiers", Order = 11, Required = Required.Always)]
        public List<CardModifierDto> Modifiers;
        [JsonProperty("printedBP", Order = 12,
            NullValueHandling = NullValueHandling.Include)]
        public int? PrintedBP;
        [JsonProperty("currentBP", Order = 13,
            NullValueHandling = NullValueHandling.Include)]
        public int? CurrentBP;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class CardLayerDto
    {
        [JsonProperty("instanceId", Order = 0,
            NullValueHandling = NullValueHandling.Include)]
        public string InstanceId;
        [JsonProperty("definitionId", Order = 1,
            NullValueHandling = NullValueHandling.Include)]
        public string DefinitionId;
        [JsonProperty("backToken", Order = 2,
            NullValueHandling = NullValueHandling.Include)]
        public string BackToken;
        [JsonProperty("ownerSeat", Order = 3, Required = Required.Always)]
        public int OwnerSeat;
        [JsonProperty("controllerSeat", Order = 4,
            Required = Required.Always)]
        public int ControllerSeat;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class CardModifierDto
    {
        [JsonProperty("id", Order = 0, Required = Required.Always)]
        public string Id;
        [JsonProperty("bpDelta", Order = 1, Required = Required.Always)]
        public int BPDelta;
        [JsonProperty("generatedEnergyTotal", Order = 2,
            Required = Required.Always)]
        public int GeneratedEnergyTotal;
        [JsonProperty("generatedEnergyColors", Order = 3,
            Required = Required.Always)]
        public List<EnergyColorDto> GeneratedEnergyColors;
        [JsonProperty("grantedKeywords", Order = 4,
            Required = Required.Always)]
        public List<int> GrantedKeywords;
        [JsonProperty("expiry", Order = 5, Required = Required.Always)]
        public int Expiry;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class EnergyColorDto
    {
        [JsonProperty("color", Order = 0, Required = Required.Always)]
        public int Color;
        [JsonProperty("amount", Order = 1, Required = Required.Always)]
        public int Amount;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class PendingDecisionDto
    {
        [JsonProperty("kind", Order = 0, Required = Required.Always)]
        public int Kind;
        [JsonProperty("seat", Order = 1, Required = Required.Always)]
        public int Seat;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class AttackEndQueueDto
    {
        [JsonProperty("ownerSeat", Order = 0, Required = Required.Always)]
        public int OwnerSeat;
        [JsonProperty("candidateInstanceIds", Order = 1,
            Required = Required.Always)]
        public List<string> CandidateInstanceIds;
        [JsonProperty("currentSourceInstanceId", Order = 2,
            NullValueHandling = NullValueHandling.Include)]
        public string CurrentSourceInstanceId;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class PendingAttackDto
    {
        [JsonProperty("attackingSeat", Order = 0,
            Required = Required.Always)]
        public int AttackingSeat;
        [JsonProperty("defendingSeat", Order = 1,
            Required = Required.Always)]
        public int DefendingSeat;
        [JsonProperty("attackerInstanceId", Order = 2,
            Required = Required.Always)]
        public string AttackerInstanceId;
        [JsonProperty("blockerInstanceId", Order = 3,
            NullValueHandling = NullValueHandling.Include)]
        public string BlockerInstanceId;
        [JsonProperty("damageAmount", Order = 4,
            Required = Required.Always)]
        public int DamageAmount;
        [JsonProperty("reservedLifeBackTokens", Order = 5,
            Required = Required.Always)]
        public List<string> ReservedLifeBackTokens;
        [JsonProperty("directHitTargetCount", Order = 6,
            Required = Required.Always)]
        public int DirectHitTargetCount;
        [JsonProperty("effectiveImpactTargetCount", Order = 7,
            Required = Required.Always)]
        public int EffectiveImpactTargetCount;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class TriggerCheckDto
    {
        [JsonProperty("damageSourceSeat", Order = 0,
            Required = Required.Always)]
        public int DamageSourceSeat;
        [JsonProperty("damagedSeat", Order = 1, Required = Required.Always)]
        public int DamagedSeat;
        [JsonProperty("revealedInstanceIds", Order = 2,
            Required = Required.Always)]
        public List<string> RevealedInstanceIds;
        [JsonProperty("orderedTriggerInstanceIds", Order = 3,
            Required = Required.Always)]
        public List<string> OrderedTriggerInstanceIds;
        [JsonProperty("nextTriggerIndex", Order = 4,
            Required = Required.Always)]
        public int NextTriggerIndex;
        [JsonProperty("currentTriggerInstanceId", Order = 5,
            NullValueHandling = NullValueHandling.Include)]
        public string CurrentTriggerInstanceId;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class EffectSessionDto
    {
        [JsonProperty("id", Order = 0, Required = Required.Always)]
        public string Id;
        [JsonProperty("ruleId", Order = 1, Required = Required.Always)]
        public string RuleId;
        [JsonProperty("sourceInstanceId", Order = 2,
            NullValueHandling = NullValueHandling.Include)]
        public string SourceInstanceId;
        [JsonProperty("ownerSeat", Order = 3, Required = Required.Always)]
        public int OwnerSeat;
        [JsonProperty("step", Order = 4, Required = Required.Always)]
        public int Step;
        [JsonProperty("stepId", Order = 5, Required = Required.Always)]
        public string StepId;
        [JsonProperty("choiceKind", Order = 6, Required = Required.Always)]
        public int ChoiceKind;
        [JsonProperty("minimumSelections", Order = 7,
            Required = Required.Always)]
        public int MinimumSelections;
        [JsonProperty("maximumSelections", Order = 8,
            Required = Required.Always)]
        public int MaximumSelections;
        [JsonProperty("isOptional", Order = 9, Required = Required.Always)]
        public bool IsOptional;
        [JsonProperty("deadlineUtcTicks", Order = 10,
            NullValueHandling = NullValueHandling.Include)]
        public long? DeadlineUtcTicks;
        [JsonProperty("candidates", Order = 11, Required = Required.Always)]
        public List<EffectSessionCandidateDto> Candidates;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class EffectSessionCandidateDto
    {
        [JsonProperty("token", Order = 0, Required = Required.Always)]
        public string Token;
        [JsonProperty("definitionId", Order = 1,
            NullValueHandling = NullValueHandling.Include)]
        public string DefinitionId;
        [JsonProperty("displayText", Order = 2,
            NullValueHandling = NullValueHandling.Include)]
        public string DisplayText;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class TimedEffectDto
    {
        [JsonProperty("id", Order = 0, Required = Required.Always)]
        public string Id;
        [JsonProperty("ownerSeat", Order = 1, Required = Required.Always)]
        public int OwnerSeat;
        [JsonProperty("expiry", Order = 2, Required = Required.Always)]
        public int Expiry;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class RevealedIdentityDto
    {
        [JsonProperty("ownerSeat", Order = 0, Required = Required.Always)]
        public int OwnerSeat;
        [JsonProperty("identityToken", Order = 1,
            Required = Required.Always)]
        public string IdentityToken;
        [JsonProperty("definitionId", Order = 2,
            Required = Required.Always)]
        public string DefinitionId;
        [JsonProperty("audience", Order = 3, Required = Required.Always)]
        public int Audience;
        [JsonProperty("lifetime", Order = 4, Required = Required.Always)]
        public int Lifetime;
        [JsonProperty("revision", Order = 5, Required = Required.Always)]
        public long Revision;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class PlayerSnapshotEventDto
    {
        [JsonProperty("revision", Order = 0, Required = Required.Always)]
        public long Revision;
        [JsonProperty("eventIndex", Order = 1, Required = Required.Always)]
        public int EventIndex;
        [JsonProperty("type", Order = 2, Required = Required.Always)]
        public int Type;
        [JsonProperty("identityToken", Order = 3,
            Required = Required.Always)]
        public string IdentityToken;
        [JsonProperty("audience", Order = 4, Required = Required.Always)]
        public int Audience;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class MatchEventDto
    {
        [JsonProperty("revision", Order = 0, Required = Required.Always)]
        public long Revision;
        [JsonProperty("eventIndex", Order = 1, Required = Required.Always)]
        public int EventIndex;
        [JsonProperty("type", Order = 2, Required = Required.Always)]
        public int Type;
        [JsonProperty("payload", Order = 3, Required = Required.Always)]
        public string Payload;
    }

    [JsonObject(MemberSerialization.OptIn)]
    internal sealed class CommandRejectionDto
    {
        [JsonProperty("version", Order = 0, Required = Required.Always)]
        public int Version;
        [JsonProperty("reason", Order = 1, Required = Required.Always)]
        public int Reason;
    }
}
