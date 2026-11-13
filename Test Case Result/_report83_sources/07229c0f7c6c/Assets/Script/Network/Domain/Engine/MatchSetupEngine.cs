using System;
using System.Collections.Generic;

namespace FYP.UA.MatchCore
{
    public static class MatchSetupEngine
    {
        private const int OpeningHandSize = 7;
        private const int StartingLifeSize = 7;

        public static MatchState CreateForNetwork(string matchId,
            EvaRedDeckDefinition playerZeroDeck, EvaRedDeckDefinition playerOneDeck, int seed)
        {
            return CreateCore(matchId, playerZeroDeck, playerOneDeck, seed,
                shuffle: true, openingDuel: true);
        }

        public static MatchState Create(
            string matchId,
            EvaRedDeckDefinition playerZeroDeck,
            EvaRedDeckDefinition playerOneDeck,
            int seed)
        {
            return CreateCore(matchId, playerZeroDeck, playerOneDeck, seed,
                shuffle: true);
        }

        public static MatchState CreateOrdered(
            string matchId,
            EvaRedDeckDefinition playerZeroDeck,
            EvaRedDeckDefinition playerOneDeck,
            int seed)
        {
            return CreateCore(matchId, playerZeroDeck, playerOneDeck, seed,
                shuffle: false);
        }

        private static MatchState CreateCore(
            string matchId,
            EvaRedDeckDefinition playerZeroDeck,
            EvaRedDeckDefinition playerOneDeck,
            int seed,
            bool shuffle,
            bool openingDuel = false)
        {
            if (string.IsNullOrWhiteSpace(matchId))
            {
                throw new ArgumentException(
                    "A match id is required.",
                    nameof(matchId));
            }

            if (playerZeroDeck == null)
            {
                throw new ArgumentNullException(nameof(playerZeroDeck));
            }

            if (playerOneDeck == null)
            {
                throw new ArgumentNullException(nameof(playerOneDeck));
            }

            var playerZero = new PlayerMatchState(new PlayerId(0));
            var playerOne = new PlayerMatchState(new PlayerId(1));
            AddDeckInstances(playerZero, playerZeroDeck);
            AddDeckInstances(playerOne, playerOneDeck);

            var state = new MatchState(
                matchId,
                seed,
                playerZero,
                playerOne);
            if (shuffle)
            {
                Shuffle(state, playerZero.Deck);
                Shuffle(state, playerOne.Deck);
            }
            if (openingDuel) state.OpeningDuel = new OpeningDuelState();
            else DealOpeningHands(state);
            return state;
        }

        internal static void DealOpeningHands(MatchState state)
        {
            foreach (PlayerMatchState player in state.Players)
                DealTop(player, player.Hand, OpeningHandSize, CardZone.Hand);
            state.Player(state.FirstPlayer).TurnsStarted = 1;
            state.PendingDecision = new PendingDecisionState(
                DecisionKind.Mulligan,
                state.FirstPlayer);
        }

        public static SetupResult DecideMulligan(
            MatchState state,
            PlayerId player,
            bool redraw)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            PendingDecisionState pending = state.PendingDecision;
            if (pending == null || pending.Kind != DecisionKind.Mulligan)
            {
                return SetupResult.Reject(RejectReason.NoPendingDecision);
            }

            if (pending.Player != player)
            {
                return SetupResult.Reject(RejectReason.WrongPlayer);
            }

            PlayerMatchState playerState = state.Player(player);
            if (redraw)
            {
                ReturnHandAndRedraw(state, playerState);
            }

            if (player == state.FirstPlayer)
            {
                state.PendingDecision = new PendingDecisionState(
                    DecisionKind.Mulligan,
                    state.OpponentOf(state.FirstPlayer));
                return SetupResult.Accept();
            }

            state.PendingDecision = null;
            DealTop(
                state.Player(0),
                state.Player(0).Life,
                StartingLifeSize,
                CardZone.Life);
            DealTop(
                state.Player(1),
                state.Player(1).Life,
                StartingLifeSize,
                CardZone.Life);
            UAPhaseEngine.BeginTurn(state);
            return SetupResult.Accept();
        }

        public static int RequiredAp(PlayerId player, int turn)
            => RequiredAp(player, turn, new PlayerId(0));

        public static int RequiredAp(PlayerId player, int turn, PlayerId firstPlayer)
        {
            if (turn < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(turn));
            }

            int grownActionPoints = player == firstPlayer
                ? turn
                : Math.Max(2, turn);
            return Math.Min(3, grownActionPoints);
        }

        internal static bool DrawTop(PlayerMatchState player)
        {
            if (player.Deck.Count == 0)
            {
                return false;
            }

            DealTop(player, player.Hand, 1, CardZone.Hand);
            return true;
        }

        private static void AddDeckInstances(
            PlayerMatchState player,
            EvaRedDeckDefinition deck)
        {
            for (int ordinal = 0; ordinal < deck.CardIds.Count; ordinal++)
            {
                string definitionId = deck.CardIds[ordinal];
                if (!deck.Catalog.TryGetValue(
                        definitionId,
                        out CardDefinition definition))
                {
                    throw new ArgumentException(
                        $"Deck card '{definitionId}' is absent from its catalog.",
                        nameof(deck));
                }

                player.Deck.Add(new CardState(
                    $"p{player.Id.Value}-c{ordinal}",
                    definition,
                    player.Id,
                    CardZone.Deck));
            }
        }

        private static void ReturnHandAndRedraw(
            MatchState state,
            PlayerMatchState player)
        {
            var rejected = new List<CardState>(player.Hand);
            player.Hand.Clear();

            DealTop(player, player.Hand, OpeningHandSize, CardZone.Hand);

            foreach (CardState card in rejected)
            {
                card.Zone = CardZone.Deck;
                card.Slot = -1;
                player.Deck.Add(card);
            }

            Shuffle(state, player.Deck);
        }

        private static void Shuffle(MatchState state, IList<CardState> cards)
        {
            for (int index = cards.Count - 1; index > 0; index--)
            {
                int swapIndex = state.NextRandom(index + 1);
                CardState temporary = cards[index];
                cards[index] = cards[swapIndex];
                cards[swapIndex] = temporary;
            }
        }

        private static void DealTop(
            PlayerMatchState player,
            ICollection<CardState> destination,
            int count,
            CardZone zone)
        {
            if (player.Deck.Count < count)
            {
                throw new InvalidOperationException(
                    $"{player.Id} does not have {count} cards to deal.");
            }

            for (int dealt = 0; dealt < count; dealt++)
            {
                CardState card = player.Deck[0];
                player.Deck.RemoveAt(0);
                card.Zone = zone;
                card.Slot = -1;
                destination.Add(card);
            }
        }
    }
}
