using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public enum CardZone
    {
        Deck,
        Hand,
        Life,
        RevealedLife,
        FrontLine,
        EnergyLine,
        Outside,
        Removed
    }

    public enum CardOrientation
    {
        Active,
        Rested
    }

    public sealed class CardLayerState
    {
        internal CardLayerState(
            string instanceId,
            CardDefinition definition,
            PlayerId owner,
            PlayerId controller,
            string hiddenZoneToken = null,
            long fieldResidencyGeneration = 0)
        {
            if (string.IsNullOrWhiteSpace(instanceId))
            {
                throw new ArgumentException(
                    "A card layer instance id is required.",
                    nameof(instanceId));
            }

            InstanceId = instanceId;
            Definition = definition ??
                throw new ArgumentNullException(nameof(definition));
            Owner = owner;
            Controller = controller;
            HiddenZoneToken = hiddenZoneToken;
            FieldResidencyGeneration = fieldResidencyGeneration;
        }

        public string InstanceId { get; }

        public CardDefinition Definition { get; }

        public PlayerId Owner { get; }

        public PlayerId Controller { get; internal set; }

        internal string HiddenZoneToken { get; }

        internal long FieldResidencyGeneration { get; set; }
    }

    public sealed class CardModifierState
    {
        public CardModifierState(
            string id,
            int bpDelta,
            EnergyRequirement generatedEnergyBonus,
            IEnumerable<Keyword> grantedKeywords,
            EffectExpiry expiry)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException(
                    "A card modifier id is required.",
                    nameof(id));
            }

            if (!Enum.IsDefined(typeof(EffectExpiry), expiry))
            {
                throw new ArgumentOutOfRangeException(nameof(expiry));
            }

            Id = id;
            BPDelta = bpDelta;
            GeneratedEnergyBonus = generatedEnergyBonus ??
                throw new ArgumentNullException(nameof(generatedEnergyBonus));
            GrantedKeywords = new ReadOnlyCollection<Keyword>(
                (grantedKeywords ?? Enumerable.Empty<Keyword>())
                    .Distinct()
                    .ToArray());
            Expiry = expiry;
        }

        public string Id { get; }

        public int BPDelta { get; }

        public EnergyRequirement GeneratedEnergyBonus { get; }

        public IReadOnlyList<Keyword> GrantedKeywords { get; }

        public EffectExpiry Expiry { get; }
    }

    public sealed class CardState
    {
        private readonly List<CardLayerState> raidStack =
            new List<CardLayerState>();
        private readonly List<CardLayerState> faceDownCards =
            new List<CardLayerState>();
        private CardZone zone;
        private string hiddenZoneToken;

        public CardState(
            string instanceId,
            CardDefinition definition,
            PlayerId owner,
            CardZone zone)
        {
            if (string.IsNullOrWhiteSpace(instanceId))
            {
                throw new ArgumentException(
                    "A card instance id is required.",
                    nameof(instanceId));
            }

            Definition = definition ??
                throw new ArgumentNullException(nameof(definition));
            Owner = owner;
            Controller = owner;
            this.zone = zone;
            hiddenZoneToken = IsHiddenZone(zone)
                ? CreateOpaqueBackToken()
                : null;
            Orientation = CardOrientation.Active;
            raidStack.Add(new CardLayerState(
                instanceId,
                definition,
                owner,
                owner));
        }

        public string InstanceId => raidStack[0].InstanceId;

        public CardDefinition Definition { get; }

        public string DefinitionId => Definition.CardId;

        public PlayerId Owner { get; }

        public PlayerId Controller
        {
            get => raidStack[raidStack.Count - 1].Controller;
            set
            {
                foreach (CardLayerState layer in raidStack)
                {
                    layer.Controller = value;
                }

                foreach (CardLayerState layer in faceDownCards)
                {
                    layer.Controller = value;
                }
            }
        }

        public CardZone Zone
        {
            get => zone;
            set
            {
                if (zone == value)
                {
                    return;
                }

                if (IsFieldZone(zone) != IsFieldZone(value))
                {
                    IncrementFieldResidencyGeneration();
                }
                zone = value;
                hiddenZoneToken = IsHiddenZone(value)
                    ? CreateOpaqueBackToken()
                    : null;
            }
        }

        public int Slot { get; set; } = -1;

        public CardOrientation Orientation { get; set; }

        public IReadOnlyList<CardLayerState> RaidStack => raidStack;

        public IReadOnlyList<CardLayerState> FaceDownCards => faceDownCards;

        public string TopInstanceId => raidStack[raidStack.Count - 1].InstanceId;

        public CardDefinition TopDefinition =>
            raidStack[raidStack.Count - 1].Definition;

        public bool RaidAbilitiesEnabled { get; internal set; }

        public List<CardModifierState> Modifiers { get; } =
            new List<CardModifierState>();

        internal string HiddenZoneToken => hiddenZoneToken;

        internal long FieldResidencyGeneration =>
            raidStack[raidStack.Count - 1].FieldResidencyGeneration;

        internal void AddRaidLayer(CardState card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }

            if (raidStack.Count != 1 || RaidAbilitiesEnabled)
            {
                throw new InvalidOperationException(
                    "A Raid stack can contain exactly one base and one top card.");
            }

            CardDefinition baseDefinition = raidStack[0].Definition;
            if (baseDefinition.CardType != CardType.Character ||
                baseDefinition.HasKeyword(Keyword.Raid) ||
                baseDefinition.RaidRequirement != null)
            {
                throw new InvalidOperationException(
                    "A Raid base must be a non-Raid character.");
            }

            if (card.raidStack.Count != 1 ||
                card.TopDefinition.CardType != CardType.Character ||
                !card.TopDefinition.HasKeyword(Keyword.Raid) ||
                card.TopDefinition.RaidRequirement == null)
            {
                throw new InvalidOperationException(
                    "A Raid top must be one typed Raid character.");
            }

            CardLayerState layer = card.raidStack[0];
            raidStack.Add(new CardLayerState(
                layer.InstanceId,
                layer.Definition,
                layer.Owner,
                layer.Controller,
                fieldResidencyGeneration: NextFieldResidencyGeneration(
                    layer.FieldResidencyGeneration,
                    card.Zone,
                    Zone)));
            RaidAbilitiesEnabled = true;
        }

        internal void AttachFaceDown(CardState card)
        {
            if (card == null)
            {
                throw new ArgumentNullException(nameof(card));
            }

            if ((Zone != CardZone.FrontLine &&
                 Zone != CardZone.EnergyLine) ||
                card.raidStack.Count != 1 ||
                card.faceDownCards.Count != 0)
            {
                throw new InvalidOperationException(
                    "Only a standalone card can be attached under a field card.");
            }

            CardLayerState layer = card.raidStack[0];
            faceDownCards.Add(new CardLayerState(
                layer.InstanceId,
                layer.Definition,
                layer.Owner,
                Controller,
                CreateOpaqueBackToken(),
                NextFieldResidencyGeneration(
                    layer.FieldResidencyGeneration,
                    card.Zone,
                    Zone)));
        }

        internal CardState DeepClone()
        {
            CardLayerState first = raidStack[0];
            var clone = new CardState(
                first.InstanceId,
                first.Definition,
                first.Owner,
                Zone)
            {
                Slot = Slot,
                Orientation = Orientation,
                RaidAbilitiesEnabled = RaidAbilitiesEnabled
            };

            clone.raidStack.Clear();
            clone.hiddenZoneToken = hiddenZoneToken;
            foreach (CardLayerState layer in raidStack)
            {
                clone.raidStack.Add(new CardLayerState(
                    layer.InstanceId,
                    layer.Definition,
                    layer.Owner,
                    layer.Controller,
                    layer.HiddenZoneToken,
                    layer.FieldResidencyGeneration));
            }

            foreach (CardLayerState layer in faceDownCards)
            {
                clone.faceDownCards.Add(new CardLayerState(
                    layer.InstanceId,
                    layer.Definition,
                    layer.Owner,
                    layer.Controller,
                    layer.HiddenZoneToken,
                    layer.FieldResidencyGeneration));
            }

            foreach (CardModifierState modifier in Modifiers)
            {
                clone.Modifiers.Add(new CardModifierState(
                    modifier.Id,
                    modifier.BPDelta,
                    new EnergyRequirement(
                        modifier.GeneratedEnergyBonus.Total,
                        modifier.GeneratedEnergyBonus.Colors),
                    modifier.GrantedKeywords,
                    modifier.Expiry));
            }

            return clone;
        }

        internal IReadOnlyList<CardState> DetachFaceDown(
            IEnumerable<string> instanceIds,
            CardZone destination)
        {
            if (instanceIds == null)
            {
                throw new ArgumentNullException(nameof(instanceIds));
            }

            string[] ids = instanceIds.ToArray();
            if (ids.Any(string.IsNullOrWhiteSpace) ||
                ids.Distinct(StringComparer.Ordinal).Count() != ids.Length ||
                ids.Any(id => faceDownCards.All(layer =>
                    !string.Equals(layer.InstanceId, id,
                        StringComparison.Ordinal))))
            {
                throw new InvalidOperationException(
                    "Every detached card must currently be under this host.");
            }

            var detached = new List<CardState>();
            foreach (string id in ids)
            {
                CardLayerState layer = faceDownCards.First(item =>
                    string.Equals(item.InstanceId, id,
                        StringComparison.Ordinal));
                faceDownCards.Remove(layer);
                detached.Add(CreateSplitCard(
                    layer,
                    destination,
                    layer.Owner));
            }

            return detached;
        }

        internal void ReorderFaceDown(IEnumerable<string> orderedInstanceIds)
        {
            if (orderedInstanceIds == null)
            {
                throw new ArgumentNullException(nameof(orderedInstanceIds));
            }

            string[] ordered = orderedInstanceIds.ToArray();
            if (ordered.Length != faceDownCards.Count ||
                ordered.Distinct(StringComparer.Ordinal).Count() !=
                    ordered.Length ||
                !new HashSet<string>(ordered, StringComparer.Ordinal)
                    .SetEquals(faceDownCards.Select(layer =>
                        layer.InstanceId)))
            {
                throw new InvalidOperationException(
                    "A face-down reorder must be an exact permutation.");
            }

            var byId = faceDownCards.ToDictionary(
                layer => layer.InstanceId, StringComparer.Ordinal);
            faceDownCards.Clear();
            faceDownCards.AddRange(ordered.Select(id => byId[id]));
        }

        internal IReadOnlyList<CardState> SplitRaidStack(CardZone topZone)
        {
            var cards = new List<CardState>();
            for (int index = 0; index < raidStack.Count; index++)
            {
                CardLayerState layer = raidStack[index];
                CardZone destination = index == raidStack.Count - 1
                    ? topZone
                    : CardZone.Outside;
                cards.Add(CreateSplitCard(
                    layer,
                    destination,
                    layer.Controller));
            }

            foreach (CardLayerState layer in faceDownCards)
            {
                cards.Add(CreateSplitCard(
                    layer,
                    CardZone.Outside,
                    layer.Owner));
            }

            return cards;
        }

        private CardState CreateSplitCard(
            CardLayerState layer,
            CardZone destination,
            PlayerId controller)
        {
            var card = new CardState(
                layer.InstanceId,
                layer.Definition,
                layer.Owner,
                destination)
            {
                Controller = controller,
                Orientation = CardOrientation.Active,
                Slot = -1
            };
            card.raidStack[0].FieldResidencyGeneration =
                NextFieldResidencyGeneration(
                    layer.FieldResidencyGeneration,
                    Zone,
                    destination);
            return card;
        }

        private void IncrementFieldResidencyGeneration()
        {
            foreach (CardLayerState layer in raidStack)
            {
                layer.FieldResidencyGeneration++;
            }

            foreach (CardLayerState layer in faceDownCards)
            {
                layer.FieldResidencyGeneration++;
            }
        }

        private static long NextFieldResidencyGeneration(
            long generation,
            CardZone source,
            CardZone destination)
        {
            return generation + (IsFieldZone(source) != IsFieldZone(destination)
                ? 1
                : 0);
        }

        private static bool IsHiddenZone(CardZone value)
        {
            return value == CardZone.Deck ||
                value == CardZone.Hand ||
                value == CardZone.Life;
        }

        private static bool IsFieldZone(CardZone value)
        {
            return value == CardZone.FrontLine ||
                value == CardZone.EnergyLine;
        }

        private static string CreateOpaqueBackToken()
        {
            return "back-" + Guid.NewGuid().ToString("N");
        }
    }
}
