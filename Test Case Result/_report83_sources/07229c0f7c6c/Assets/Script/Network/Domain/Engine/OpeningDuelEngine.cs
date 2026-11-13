using System;

namespace FYP.UA.MatchCore
{
    public static class OpeningDuelEngine
    {
        public static SetupResult Submit(MatchState state, PlayerId actor, int round, RpsChoice choice)
        {
            OpeningDuelState duel = state.OpeningDuel;
            if (duel == null || duel.Phase != OpeningDuelPhase.Choosing)
                return SetupResult.Reject(RejectReason.WrongPhase);
            if (round != duel.Round || !Enum.IsDefined(typeof(RpsChoice), choice))
                return SetupResult.Reject(RejectReason.InvalidSelection);
            if (duel.Choice(actor).HasValue)
                return SetupResult.Reject(RejectReason.DuplicateAction);
            duel.SetChoice(actor, choice);
            RpsChoice? zero = duel.Choice(new PlayerId(0));
            RpsChoice? one = duel.Choice(new PlayerId(1));
            if (!zero.HasValue || !one.HasValue) return SetupResult.Accept();
            duel.RevealedZero = zero; duel.RevealedOne = one;
            if (zero == one)
            {
                duel.Round = checked(duel.Round + 1);
                duel.SetChoice(new PlayerId(0), null);
                duel.SetChoice(new PlayerId(1), null);
            }
            else
            {
                duel.Winner = new PlayerId(((int)zero.Value - (int)one.Value + 3) % 3 == 1 ? 0 : 1);
                duel.Phase = OpeningDuelPhase.ChoosingTurnOrder;
            }
            return SetupResult.Accept();
        }

        public static SetupResult ChooseTurnOrder(MatchState state, PlayerId actor, bool goFirst)
        {
            OpeningDuelState duel = state.OpeningDuel;
            if (duel == null || duel.Phase != OpeningDuelPhase.ChoosingTurnOrder)
                return SetupResult.Reject(RejectReason.WrongPhase);
            if (duel.Winner != actor) return SetupResult.Reject(RejectReason.WrongPlayer);
            state.FirstPlayer = goFirst ? actor : state.OpponentOf(actor);
            state.ActivePlayer = state.FirstPlayer;
            duel.Phase = OpeningDuelPhase.Complete;
            MatchSetupEngine.DealOpeningHands(state);
            return SetupResult.Accept();
        }
    }
}
