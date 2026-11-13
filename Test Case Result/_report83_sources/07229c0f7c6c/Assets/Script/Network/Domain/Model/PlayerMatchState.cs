using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace FYP.UA.MatchCore
{
    public sealed class PlayerMatchState
    {
        private readonly List<string> freeHandPlayNamesThisTurn =
            new List<string>();

        public PlayerMatchState(PlayerId id)
        {
            Id = id;
        }

        public PlayerId Id { get; }

        public List<CardState> Deck { get; } = new List<CardState>();

        public List<CardState> Hand { get; } = new List<CardState>();

        public List<CardState> Life { get; } = new List<CardState>();

        public List<CardState> RevealedLife { get; } = new List<CardState>();

        public List<CardState> FrontLine { get; } = new List<CardState>();

        public List<CardState> EnergyLine { get; } = new List<CardState>();

        public List<CardState> Outside { get; } = new List<CardState>();

        public List<CardState> Removed { get; } = new List<CardState>();

        public int MaximumActionPoints { get; internal set; }

        public int AvailableActionPoints { get; internal set; }

        public int TurnsStarted { get; internal set; }

        public IReadOnlyList<string> FreeHandPlayNamesThisTurn =>
            new ReadOnlyCollection<string>(freeHandPlayNamesThisTurn);

        internal void RecordFreeHandPlay(string definitionName)
        {
            freeHandPlayNamesThisTurn.Add(definitionName);
        }

        internal void ClearFreeHandPlayNames()
        {
            freeHandPlayNamesThisTurn.Clear();
        }
    }
}
