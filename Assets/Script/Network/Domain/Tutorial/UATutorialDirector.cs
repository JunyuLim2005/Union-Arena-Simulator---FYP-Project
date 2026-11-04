using System;
using System.Linq;

namespace FYP.UA.MatchCore
{
    public sealed class UATutorialDirector
    {
        private const string WrongAction = "Follow the highlighted step.";
        private static readonly PlayerId LocalPlayer = new PlayerId(0);
        private static readonly (string Title, string Body, string Recap)[] Lessons =
        {
            ("Win the Battle", "Reduce your opponent's Life to zero. Your Front Line attacks and blocks; your Energy Line provides energy.",
                "Reduce your opponent's Life to zero."),
            ("Turn Phases", "A turn follows Start, Movement, Main, Attack, then End. This game displays the automatic Start processing as Draw.",
                "Start → Movement → Main → Attack → End (Start displays as Draw)."),
            ("AP and Energy", "Play the highlighted character to your Energy Line. AP is spent; energy remains as a requirement.",
                "Spend AP; Energy Line energy remains a requirement."),
            ("Opponent Turn", "Opponent is taking a turn…", "Wait while your opponent acts."),
            ("Movement", "Move the highlighted character to your Front Line. It will stop providing Energy Line energy.",
                "Moving to the Front Line stops providing energy."),
            ("Main and Attack", "Play one Energy Line character, then attack with the highlighted Active Front Line character.",
                "Play cards, then attack with an Active Front Line character."),
            ("Trigger", "Choose No Block to see a Trigger. This tutorial will activate the Draw Trigger for you.",
                "Revealed Life can grant an effect; this Draw Trigger was activated for you."),
            ("Block and BP", "Block with the highlighted character. An attacker wins when its BP is greater than or equal to the blocker's BP.",
                "An attacker wins with greater or equal BP; the blocker retires.")
        };
        private static readonly (UATutorialTargetKind Kind, string Body)[] BoardTour =
        {
            (UATutorialTargetKind.FrontLine, Lessons[0].Body),
            (UATutorialTargetKind.EnergyLine, "Your Energy Line provides energy. Energy is a requirement; it is not spent when you play a card."),
            (UATutorialTargetKind.LocalLife, "Your Life protects you. Reduce your opponent's Life to zero to win the battle."),
            (UATutorialTargetKind.HandArea, "Your Hand holds the cards you can play during your Main Phase."),
            (UATutorialTargetKind.ActionPoints, "AP pays for playing cards. Your first turn begins with 1 AP.")
        };

        private PlayerSnapshot snapshot;
        private string firstCharacterId;
        private int rejects;
        private string feedback = string.Empty;

        public UATutorialDirector() : this(UATutorialStep.BoardOverview) { }

        internal UATutorialDirector(UATutorialStep initialStep)
        {
            CurrentStep = initialStep;
        }

        public UATutorialStep CurrentStep { get; private set; }
        public int BoardOverviewIndex { get; private set; }
        public static string CompletionPendingTitle => Lessons[7].Title;

        public UATutorialViewState View
        {
            get
            {
                int lesson = LessonNumber();
                UATutorialTargetKind target = TargetKind();
                string targetId = string.Empty;
                if (snapshot != null)
                {
                    if (target == UATutorialTargetKind.HandCard)
                        targetId = First069(Local(snapshot).Hand);
                    else if (target == UATutorialTargetKind.LocalFrontCard ||
                             CurrentStep == UATutorialStep.MoveToFront)
                        targetId = firstCharacterId;
                }

                bool introduction = CurrentStep == UATutorialStep.BoardOverview ||
                                    CurrentStep == UATutorialStep.PhaseOrder;
                bool blocked = introduction || rejects >= 3 ||
                    CurrentStep == UATutorialStep.OpponentFirstTurn ||
                    CurrentStep == UATutorialStep.ObserveDrawTrigger ||
                    CurrentStep == UATutorialStep.Complete ||
                    CurrentStep == UATutorialStep.Failed || WaitingForSystem();
                return new UATutorialViewState(lesson, 8,
                    CurrentStep == UATutorialStep.Complete ? "Tutorial Complete" :
                    CurrentStep == UATutorialStep.Failed ? "Tutorial cannot continue." : Lessons[lesson - 1].Title,
                    CurrentStep == UATutorialStep.Complete ? string.Join("\n", Lessons.Select((item, index) =>
                        $"{index + 1}. {item.Title}: {item.Recap}")) :
                    CurrentStep == UATutorialStep.BoardOverview ? BoardTour[BoardOverviewIndex].Body : Lessons[lesson - 1].Body,
                    "Need a hint? Look for the highlighted card.",
                    target, targetId ?? string.Empty, blocked, introduction,
                    rejects >= 3, false, CurrentStep == UATutorialStep.Complete, feedback);
            }
        }

        public bool TryContinue(PlayerSnapshot acceptedSnapshot)
        {
            Remember(acceptedSnapshot);
            if (CurrentStep == UATutorialStep.BoardOverview)
            {
                if (BoardOverviewIndex < BoardTour.Length - 1)
                {
                    BoardOverviewIndex++;
                    RetryStep();
                }
                else SetStep(UATutorialStep.PhaseOrder);
            }
            else if (CurrentStep == UATutorialStep.PhaseOrder)
                SetStep(UATutorialStep.PlayFirstEnergy);
            else
                return false;
            return true;
        }

        public UATutorialCommandDecision EvaluatePlayerCommand(
            MatchCommand command, PlayerSnapshot currentSnapshot)
        {
            Remember(currentSnapshot);
            bool allowed = false;
            bool localTurn = snapshot.ActivePlayer == LocalPlayer;
            switch (CurrentStep)
            {
                case UATutorialStep.PlayFirstEnergy:
                case UATutorialStep.PlaySecondEnergy:
                    allowed = localTurn && (snapshot.Phase == UAPhase.Move
                        ? AdvancesTo(command, UAPhase.Main)
                        : snapshot.Phase == UAPhase.Main &&
                          command is PlayCharacterCommand play &&
                          play.HandInstanceId == First069(Local(snapshot).Hand) &&
                          play.TargetZone == CardZone.EnergyLine);
                    break;
                case UATutorialStep.EndFirstTurn:
                    allowed = localTurn && Stable(snapshot) &&
                        command is SelectPhaseCommand end && end.TargetPhase == UAPhase.End;
                    break;
                case UATutorialStep.MoveToFront:
                    allowed = localTurn && (snapshot.PendingDecision != null
                        ? snapshot.PendingDecision.Kind == DecisionKind.ExtraDraw &&
                          snapshot.PendingDecision.Player == LocalPlayer &&
                          command is DecideExtraDrawCommand draw && !draw.Draw
                        : snapshot.Phase == UAPhase.Move && command is MoveCardsCommand move &&
                          move.Moves.Count == 1 && move.ReplacementInstanceIds.Count == 0 &&
                          move.Moves[0].TopInstanceId == firstCharacterId &&
                          move.Moves[0].TargetZone == CardZone.FrontLine);
                    break;
                case UATutorialStep.PlayerAttack:
                    allowed = localTurn && EvaluateAttack(command);
                    break;
                case UATutorialStep.OpponentDirectAttack:
                    allowed = IsLocalBlockDecision() && command is PassBlockCommand;
                    break;
                case UATutorialStep.OpponentBlockAttack:
                    allowed = IsLocalBlockDecision() && command is BeginBlockSelectionCommand ||
                        snapshot.PendingAttack?.DefendingPlayer == LocalPlayer &&
                        snapshot.AttackStep == AttackStep.SelectingBlocker &&
                        command is DeclareBlockCommand block && block.BlockerInstanceId == firstCharacterId;
                    break;
            }

            return allowed && rejects < 3
                ? UATutorialCommandDecision.Allow()
                : UATutorialCommandDecision.Deny(WrongAction);
        }

        public void ObserveAcceptedSnapshot(PlayerSnapshot acceptedSnapshot)
        {
            Remember(acceptedSnapshot);
            RetryStep();
            PlayerStateSnapshot local = Local(snapshot);
            bool localTurn = snapshot.ActivePlayer == LocalPlayer;
            switch (CurrentStep)
            {
                case UATutorialStep.PlayFirstEnergy:
                    if (localTurn && snapshot.Phase == UAPhase.Main &&
                        local.AvailableActionPoints == 0 && Has(local.EnergyLine, firstCharacterId))
                        SetStep(UATutorialStep.EndFirstTurn);
                    break;
                case UATutorialStep.EndFirstTurn:
                    if (!localTurn)
                        SetStep(UATutorialStep.OpponentFirstTurn);
                    break;
                case UATutorialStep.OpponentFirstTurn:
                    if (localTurn && local.TurnsStarted == 2)
                        SetStep(UATutorialStep.MoveToFront);
                    break;
                case UATutorialStep.MoveToFront:
                    if (localTurn && snapshot.Phase == UAPhase.Move &&
                        Has(local.FrontLine, firstCharacterId) && !Has(local.EnergyLine, firstCharacterId))
                        SetStep(UATutorialStep.PlaySecondEnergy);
                    break;
                case UATutorialStep.PlaySecondEnergy:
                    if (localTurn && snapshot.Phase == UAPhase.Main &&
                        local.AvailableActionPoints == 1 && Has(local.FrontLine, firstCharacterId) &&
                        First069(local.EnergyLine) != null)
                        SetStep(UATutorialStep.PlayerAttack);
                    break;
                case UATutorialStep.PlayerAttack:
                    if (!localTurn && Opponent(snapshot).Life.Count == 6 && Stable(snapshot))
                        SetStep(UATutorialStep.OpponentDirectAttack);
                    break;
                case UATutorialStep.OpponentDirectAttack:
                    if (!localTurn && local.Life.Count == 6 &&
                        snapshot.PendingTriggerCheck?.DamagedPlayer == LocalPlayer)
                        SetStep(UATutorialStep.ObserveDrawTrigger);
                    break;
                case UATutorialStep.ObserveDrawTrigger:
                    if (local.Life.Count == 6 && local.Hand.Cards.Count(card =>
                            card.DefinitionId == UATutorialDeckOrder.Eva074) == 2 && Stable(snapshot))
                        SetStep(UATutorialStep.OpponentBlockAttack);
                    break;
                case UATutorialStep.OpponentBlockAttack:
                    if (Has(local.Outside, firstCharacterId) && Stable(snapshot))
                        SetStep(UATutorialStep.Complete);
                    break;
            }
        }

        public void NotifyRejected()
        {
            rejects++;
            feedback = WrongAction;
        }

        public void Fail()
        {
            SetStep(UATutorialStep.Failed);
        }

        public void RetryStep()
        {
            rejects = 0;
            feedback = string.Empty;
        }

        private bool EvaluateAttack(MatchCommand command)
        {
            if (snapshot.Phase == UAPhase.Main)
                return AdvancesTo(command, UAPhase.Attack);
            if (snapshot.Phase != UAPhase.Attack)
                return false;
            if (snapshot.AttackStep == AttackStep.SelectingInitialLife &&
                snapshot.PendingAttack?.AttackingPlayer == LocalPlayer)
            {
                EffectSessionSnapshot session = snapshot.PendingEffectSession;
                // Life identities stay private; ordered setup puts the lesson target first.
                return session != null && session.Owner == LocalPlayer &&
                    session.MinimumSelections == 1 && session.MaximumSelections == 1 &&
                    command is SelectLifeCardsCommand life && life.EffectSessionId == session.Id &&
                    life.CandidateTokens.Count == 1 && session.Candidates.Count > 0 &&
                    life.CandidateTokens[0] == session.Candidates[0].Token;
            }
            if (!Stable(snapshot))
                return false;
            if (Opponent(snapshot).Life.Count == 6)
                return command is SelectPhaseCommand end && end.TargetPhase == UAPhase.End;
            return command is DeclareAttackCommand attack && attack.AttackerInstanceId == firstCharacterId;
        }

        private void Remember(PlayerSnapshot currentSnapshot)
        {
            snapshot = currentSnapshot ?? throw new ArgumentNullException(nameof(currentSnapshot));
            PlayerStateSnapshot local = Local(snapshot);
            if (firstCharacterId == null)
                firstCharacterId = First069(local.FrontLine) ?? First069(local.EnergyLine) ??
                    First069(local.Outside) ?? First069(local.Hand);
        }

        private void SetStep(UATutorialStep step)
        {
            CurrentStep = step;
            RetryStep();
        }

        private bool IsLocalBlockDecision() => snapshot.PendingAttack?.DefendingPlayer == LocalPlayer &&
            snapshot.AttackStep == AttackStep.AwaitingBlockDecision;

        private static bool AdvancesTo(MatchCommand command, UAPhase phase) =>
            command is AdvancePhaseCommand || command is SelectPhaseCommand select && select.TargetPhase == phase;

        private static bool Stable(PlayerSnapshot state) =>
            state.PendingEffectSession == null && state.PendingTriggerCheck == null &&
            state.PendingAttackEnd == null &&
            (state.AttackStep == AttackStep.None || state.AttackStep == AttackStep.AttackEnd);

        private static PlayerStateSnapshot Local(PlayerSnapshot state) =>
            state.Players.Single(player => player.Id == LocalPlayer);

        private static PlayerStateSnapshot Opponent(PlayerSnapshot state) =>
            state.Players.Single(player => player.Id != LocalPlayer);

        private static string First069(ZoneSnapshot zone) =>
            zone.Cards.FirstOrDefault(card => card.DefinitionId == UATutorialDeckOrder.Eva069)?.InstanceId;

        private static bool Has(ZoneSnapshot zone, string instanceId) =>
            instanceId != null && zone.Cards.Any(card => card.InstanceId == instanceId &&
                card.DefinitionId == UATutorialDeckOrder.Eva069);

        private bool WaitingForSystem()
        {
            if (snapshot == null)
                return false;
            if (CurrentStep == UATutorialStep.PlayerAttack)
                return !Stable(snapshot) && !(snapshot.AttackStep == AttackStep.SelectingInitialLife &&
                    snapshot.PendingEffectSession?.Owner == LocalPlayer);
            if (CurrentStep == UATutorialStep.OpponentDirectAttack ||
                CurrentStep == UATutorialStep.OpponentBlockAttack)
                return !IsLocalBlockDecision() && snapshot.AttackStep != AttackStep.SelectingBlocker;
            return false;
        }

        private int LessonNumber()
        {
            switch (CurrentStep)
            {
                case UATutorialStep.BoardOverview: return 1;
                case UATutorialStep.PhaseOrder: return 2;
                case UATutorialStep.PlayFirstEnergy:
                case UATutorialStep.EndFirstTurn: return 3;
                case UATutorialStep.OpponentFirstTurn: return 4;
                case UATutorialStep.MoveToFront: return 5;
                case UATutorialStep.PlaySecondEnergy:
                case UATutorialStep.PlayerAttack: return 6;
                case UATutorialStep.OpponentDirectAttack:
                case UATutorialStep.ObserveDrawTrigger: return 7;
                default: return 8;
            }
        }

        private UATutorialTargetKind TargetKind()
        {
            switch (CurrentStep)
            {
                case UATutorialStep.BoardOverview: return BoardTour[BoardOverviewIndex].Kind;
                case UATutorialStep.PhaseOrder: return UATutorialTargetKind.PhaseBar;
                case UATutorialStep.PlayFirstEnergy:
                case UATutorialStep.PlaySecondEnergy:
                    return snapshot?.Phase == UAPhase.Move ? UATutorialTargetKind.NextPhaseButton : UATutorialTargetKind.HandCard;
                case UATutorialStep.EndFirstTurn: return UATutorialTargetKind.NextPhaseButton;
                case UATutorialStep.MoveToFront: return UATutorialTargetKind.EnergyLine;
                case UATutorialStep.PlayerAttack:
                    if (snapshot?.Phase == UAPhase.Main || snapshot?.Phase == UAPhase.End ||
                        snapshot != null && Opponent(snapshot).Life.Count == 6 && Stable(snapshot))
                        return UATutorialTargetKind.NextPhaseButton;
                    return snapshot?.AttackStep == AttackStep.SelectingInitialLife
                        ? UATutorialTargetKind.OpponentLife : UATutorialTargetKind.LocalFrontCard;
                case UATutorialStep.OpponentDirectAttack: return UATutorialTargetKind.PassBlockButton;
                case UATutorialStep.OpponentBlockAttack:
                    return snapshot?.AttackStep == AttackStep.SelectingBlocker
                        ? UATutorialTargetKind.LocalFrontCard : UATutorialTargetKind.None;
                default: return UATutorialTargetKind.None;
            }
        }
    }
}
