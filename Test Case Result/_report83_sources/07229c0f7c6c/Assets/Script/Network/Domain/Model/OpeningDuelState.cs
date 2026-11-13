using System;

namespace FYP.UA.MatchCore
{
    public enum RpsChoice { Rock = 0, Paper = 1, Scissors = 2 }
    public enum OpeningDuelPhase { Choosing = 0, ChoosingTurnOrder = 1, Complete = 2 }

    public sealed class OpeningDuelState
    {
        private readonly RpsChoice?[] choices = new RpsChoice?[2];
        public OpeningDuelPhase Phase { get; internal set; }
        public int Round { get; internal set; } = 1;
        public RpsChoice? RevealedZero { get; internal set; }
        public RpsChoice? RevealedOne { get; internal set; }
        public PlayerId? Winner { get; internal set; }
        public bool IsActive => Phase != OpeningDuelPhase.Complete;
        internal RpsChoice? Choice(PlayerId player) => choices[player.Value];
        internal void SetChoice(PlayerId player, RpsChoice? choice) => choices[player.Value] = choice;
        internal OpeningDuelState DeepClone()
        {
            var clone = new OpeningDuelState { Phase = Phase, Round = Round,
                RevealedZero = RevealedZero, RevealedOne = RevealedOne, Winner = Winner };
            Array.Copy(choices, clone.choices, choices.Length);
            return clone;
        }
    }

    // Per-viewer projection: the opponent's current choice is never included.
    public sealed class OpeningDuelSnapshot
    {
        public OpeningDuelSnapshot(OpeningDuelPhase phase, int round,
            RpsChoice? ownChoice, bool opponentLocked, RpsChoice? revealedZero,
            RpsChoice? revealedOne, PlayerId? winner)
        {
            Phase = phase; Round = round; OwnChoice = ownChoice;
            OpponentLocked = opponentLocked; RevealedZero = revealedZero;
            RevealedOne = revealedOne; Winner = winner;
        }
        public OpeningDuelPhase Phase { get; }
        public int Round { get; }
        public RpsChoice? OwnChoice { get; }
        public bool OpponentLocked { get; }
        public RpsChoice? RevealedZero { get; }
        public RpsChoice? RevealedOne { get; }
        public PlayerId? Winner { get; }
        public bool IsActive => Phase != OpeningDuelPhase.Complete;
    }
}
