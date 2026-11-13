using System.Collections.Generic;
using System.Linq;
using FYP.UA.MatchCore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FYP.UA.Presentation
{
    // Public snapshot data only; the existing presenter owns commands and card visibility.
    public sealed class UABattleHud : MonoBehaviour
    {
        public TMP_Text turnText;
        public TMP_Text localSummary;
        public TMP_Text opponentSummary;
        public TMP_Text opponentEnergy;
        public TMP_Text localLife;
        public TMP_Text opponentLife;
        public TMP_Text handText;
        public TMP_Text logText;
        public RectTransform handRoot;
        public Image[] phaseSurfaces;
        public TMP_Text[] phaseLabels;
        private readonly Queue<string> recent = new Queue<string>();
        private string matchId;
        private string phaseKey;
        private static readonly UAPhase[] PhaseOrder = {
            UAPhase.Start, UAPhase.Draw, UAPhase.Move,
            UAPhase.Main, UAPhase.Attack, UAPhase.End };

        public void Apply(PlayerSnapshot snapshot, int localSeat)
        {
            if (snapshot == null) return;
            if (matchId != snapshot.MatchId)
            {
                matchId = snapshot.MatchId;
                phaseKey = null;
                recent.Clear();
            }
            PlayerStateSnapshot local = snapshot.Players.FirstOrDefault(player => player.Id.Value == localSeat);
            PlayerStateSnapshot opponent = snapshot.Players.FirstOrDefault(player => player.Id.Value != localSeat);
            Set(localSummary, Summary(local));
            Set(opponentSummary, Summary(opponent));
            Set(opponentEnergy, $"Energy: {opponent?.GeneratedEnergyTotal ?? 0}");
            Set(localLife, "Life  " + (local?.Life.Count ?? 0));
            Set(opponentLife, "Life  " + (opponent?.Life.Count ?? 0));
            Set(handText, "Your hand  /  " + (local?.Hand.Count ?? 0));
            if (handRoot != null && handRoot.TryGetComponent(out HorizontalLayoutGroup handLayout))
            {
                int count = local?.Hand.Count ?? 0;
                handLayout.spacing = count <= 1 ? 8f : Mathf.Min(8f, (handRoot.rect.width - count * 100f) / (count - 1));
            }
            if (snapshot.OpeningDuel?.IsActive == true)
            {
                Set(turnText, $"Opening duel  /  Round {snapshot.OpeningDuel.Round}");
                return;
            }
            if (snapshot.PendingDecision?.Kind == DecisionKind.Mulligan)
            {
                Set(turnText, (snapshot.FirstPlayer.Value == localSeat ? "You go first" : "You go second") + "  /  Opening hand");
                return;
            }
            string active = snapshot.ActivePlayer.Value == localSeat ? "Your turn" : "Opponent's turn";
            string phase = snapshot.Phase == UAPhase.Attack ? "Battle" : snapshot.Phase.ToString();
            Set(turnText, $"Turn {snapshot.TurnNumber:00}  /  {active}  /  {phase}");
            string next = snapshot.TurnNumber + ":" + snapshot.ActivePlayer.Value + ":" + snapshot.Phase;
            if (phaseKey != next)
            {
                phaseKey = next;
                recent.Enqueue($"{snapshot.TurnNumber:00}  {active} · {phase}");
                while (recent.Count > 64) recent.Dequeue();
                Set(logText, string.Join("\n\n", recent.Reverse()));
            }
            for (int index = 0; index < PhaseOrder.Length; index++)
            {
                bool activePhase = snapshot.Phase == PhaseOrder[index];
                if (phaseSurfaces != null && index < phaseSurfaces.Length && phaseSurfaces[index] != null)
                    phaseSurfaces[index].color = activePhase ? new Color32(32, 52, 56, 255) : UAModernTheme.Panel;
                if (phaseLabels != null && index < phaseLabels.Length && phaseLabels[index] != null)
                    phaseLabels[index].color = activePhase ? UAModernTheme.Accent : UAModernTheme.SecondaryText;
            }
        }

        private static string Summary(PlayerStateSnapshot player) => player == null ?
            "Hand  —     Deck  —" : $"Hand  {player.Hand.Count}     Deck  {player.Deck.Count}";
        private static void Set(TMP_Text label, string value) { if (label != null) label.text = value; }
    }
}
