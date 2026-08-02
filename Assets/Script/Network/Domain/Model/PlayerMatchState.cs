using System.Collections.Generic;

namespace FYP.UA.MatchCore
{
    public sealed class PlayerMatchState
    {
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
    }
}
