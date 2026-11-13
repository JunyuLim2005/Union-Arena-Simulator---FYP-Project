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
            ("Trigger", "Choose No in the block confirmation to see a Draw Trigger.",
                "Identify your revealed Life card and activate its Trigger."),
            ("Block and BP", "Block with the highlighted character. An attacker wins when its BP is greater than or equal to the blocker's BP.",
                "An attacker wins with greater or equal BP; the blocker retires.")
        };
        private static readonly (UATutorialTargetKind Kind, string Body)[] BoardTour =
        {
            (UATutorialTargetKind.FrontAndEnergyLines, Lessons[0].Body),
            (UATutorialTargetKind.EnergyLine, "Your Energy Line provides energy. Energy is a requirement; it is not spent when you play a card."),
            (UATutorialTargetKind.LocalLife, "Your Life protects you. Reduce your opponent's Life to zero to win the battle."),
            (UATutorialTargetKind.HandArea, "Your Hand holds the cards you can play during your Main Phase."),
            (UATutorialTargetKind.ActionPoints, "AP pays for playing cards. Your first turn begins with 1 AP.")
        };

        private static readonly string[] CardParts =
        {
            "Required energy\nLook at the number and color at the top left. Misato Katsuragi requires 0 energy, so you can play her without any Energy Line cards. Energy is a requirement and is not spent when playing a card.",
            "AP cost\nACTION 1 below the energy requirement means playing this card costs 1 AP. You must have enough available AP to pay this cost.",
            "Card name\nThe name across the top is Misato Katsuragi. Cards with the same name can have different costs and effects. This example is UA44BT/EVA-1-084C.",
            "Card effect\nThe text below the illustration describes the card's effect. This card's On Play effect draws 1 card, then puts 1 card from your Hand into your Sideline. Read the timing to know when an effect applies.",
            "Trigger\nThe separate strip near the bottom is the Trigger. This card has a Draw Trigger that draws 1 card when activated during a Life Trigger check. It is separate from the On Play effect. You will practice activating it later."
        };

        private bool systemFailed;
        private UATutorialLesson selectedLesson;
        private PlayerSnapshot snapshot;
        private string firstCharacterId;
        private string triggerSourceDefinitionId = string.Empty;
        private int rejects;
        private string feedback = string.Empty;

        public UATutorialDirector() : this(UATutorialStep.CardAnatomy) { }

        internal UATutorialDirector(UATutorialStep initialStep)
        {
            CurrentStep = initialStep;
        }

        internal void SelectLesson(UATutorialLesson lesson) { selectedLesson = lesson; }

        public UATutorialStep CurrentStep { get; private set; }
        public int BoardOverviewIndex { get; private set; }
        public int CardAnatomyIndex { get; private set; }
        public static string CompletionPendingTitle => Lessons[7].Title;

        public UATutorialViewState View
        {
            get
            {
                if (selectedLesson == UATutorialLesson.Raid || selectedLesson == UATutorialLesson.Challenge)
                    return AdvancedView();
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
                    else if (target == UATutorialTargetKind.EffectCardPanel)
                        targetId = snapshot.PendingEffectSession?.Candidates.FirstOrDefault()?.Token;
                }

                bool introduction = CurrentStep == UATutorialStep.CardAnatomy ||
                                    CurrentStep == UATutorialStep.BoardOverview ||
                                    CurrentStep == UATutorialStep.PhaseOrder;
                bool blocked = introduction || rejects >= 3 ||
                    CurrentStep == UATutorialStep.OpponentFirstTurn ||
                    CurrentStep == UATutorialStep.ObserveDrawTrigger && !HasPlayerTriggerChoice() ||
                    CurrentStep == UATutorialStep.DrawTriggerResult ||
                    CurrentStep == UATutorialStep.Complete ||
                    CurrentStep == UATutorialStep.Failed || WaitingForSystem();
                return new UATutorialViewState(selectedLesson == UATutorialLesson.FullBasics ? lesson : 1, selectedLesson == UATutorialLesson.FullBasics ? 8 : 1,
                    CurrentStep == UATutorialStep.CardAnatomy ? "Read a Card" :
                    CurrentStep == UATutorialStep.Complete ? "Tutorial Complete" :
                    CurrentStep == UATutorialStep.Failed ? "Tutorial cannot continue." : Lessons[lesson - 1].Title,
                    CurrentStep == UATutorialStep.Complete ? (selectedLesson == UATutorialLesson.FullBasics ? string.Join("\n", Lessons.Select((item, index) =>
                        $"{index + 1}. {item.Title}: {item.Recap}")) : UATutorialLessons.Get(selectedLesson).Description) :
                    StepBody(), StepHint(),
                    target, targetId ?? string.Empty, blocked,
                    introduction || CurrentStep == UATutorialStep.DrawTriggerResult,
                    rejects >= 3, false, CurrentStep == UATutorialStep.Complete, feedback,
                    CurrentStep == UATutorialStep.ObserveDrawTrigger || CurrentStep == UATutorialStep.DrawTriggerResult
                        ? triggerSourceDefinitionId : string.Empty,
                    CurrentStep == UATutorialStep.DrawTriggerResult ? UATutorialDeckOrder.Eva074 : string.Empty,
                    CurrentStep == UATutorialStep.CardAnatomy ? CardAnatomyIndex : -1);
            }
        }

        public bool TryContinue(PlayerSnapshot acceptedSnapshot)
        {
            Remember(acceptedSnapshot);
            if (CurrentStep == UATutorialStep.CardAnatomy)
            {
                if (CardAnatomyIndex < CardParts.Length - 1)
                {
                    CardAnatomyIndex++;
                    RetryStep();
                }
                else SetStep(UATutorialStep.BoardOverview);
            }
            else if (CurrentStep == UATutorialStep.BoardOverview)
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
            else if (CurrentStep == UATutorialStep.DrawTriggerResult && Stable(snapshot))
                SetStep(UATutorialStep.OpponentBlockAttack);
            else
                return false;
            return true;
        }

        public UATutorialCommandDecision EvaluatePlayerCommand(
            MatchCommand command, PlayerSnapshot currentSnapshot)
        {
            Remember(currentSnapshot);
            if (selectedLesson == UATutorialLesson.Challenge || selectedLesson == UATutorialLesson.Raid)
            {
                if (CurrentStep == UATutorialStep.Complete || CurrentStep == UATutorialStep.Failed)
                    return UATutorialCommandDecision.Deny("Restart this lesson to play again.");
                if (selectedLesson == UATutorialLesson.Raid)
                {
                    var session = snapshot.PendingEffectSession;
                    bool raidAction = session != null
                        ? session.Owner == LocalPlayer && command.EffectSessionId == session.Id
                        : command is RaidCommand raid &&
                          Local(snapshot).Hand.Cards.Any(card => card.InstanceId == raid.HandInstanceId && card.DefinitionId == UATutorialDeckOrder.Eva080) &&
                          Local(snapshot).EnergyLine.Cards.Any(card => card.InstanceId == raid.TargetTopInstanceId && card.DefinitionId == UATutorialDeckOrder.Eva069);
                    if (!raidAction) return UATutorialCommandDecision.Deny("Use Raid on EVA-1-080 and select the Energy Line Rei (069), then resolve the position choice.");
                }
                return UATutorialCommandDecision.Allow();
            }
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
                case UATutorialStep.ObserveDrawTrigger:
                    allowed = EvaluateTriggerChoice(command);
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
            if (selectedLesson == UATutorialLesson.Challenge)
            {
                if (snapshot.Outcome != MatchOutcome.InProgress)
                    SetStep(snapshot.WinnerPlayer == LocalPlayer ? UATutorialStep.Complete : UATutorialStep.Failed);
                return;
            }
            if (selectedLesson == UATutorialLesson.Raid)
            {
                if (Local(snapshot).FrontLine.Cards.Concat(Local(snapshot).EnergyLine.Cards)
                    .Any(card => card.RaidAbilitiesEnabled && card.RaidLayers.Count > 1) && Stable(snapshot))
                    SetStep(UATutorialStep.Complete);
                return;
            }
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
                        SetStep(UATutorialStep.DrawTriggerResult);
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
            feedback = selectedLesson == UATutorialLesson.Challenge || selectedLesson == UATutorialLesson.Raid
                ? "That action is not legal here. Check the phase, AP, required energy and any pending selection before trying again."
                : WrongAction;
        }

        public void Fail()
        {
            systemFailed = true;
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

        private bool HasPlayerTriggerChoice() => snapshot?.PendingEffectSession?.Owner == LocalPlayer &&
            (snapshot.PendingEffectSession.RuleId == "system.life-card.choose" ||
             snapshot.PendingEffectSession.RuleId == "system.life-trigger.confirm-activation");

        private bool EvaluateTriggerChoice(MatchCommand command)
        {
            if (!HasPlayerTriggerChoice()) return false;
            EffectSessionSnapshot session = snapshot.PendingEffectSession;
            CardSnapshot source = Local(snapshot).RevealedLife.Cards.SingleOrDefault(card =>
                card.DefinitionId == UATutorialDeckOrder.Eva084);
            if (source == null || session.Candidates.Count != 1 || command.EffectSessionId != session.Id)
                return false;
            if (session.RuleId == "system.life-card.choose")
                return command is ChooseCardsCommand cards && cards.CandidateTokens.Count == 1 &&
                    session.Candidates[0].DefinitionId == source.DefinitionId &&
                    cards.CandidateTokens[0] == session.Candidates[0].Token;
            return session.SourceInstanceId == source.InstanceId && command is ChooseOptionCommand option &&
                option.OptionToken == session.Candidates[0].Token;
        }

        private string StepBody()
        {
            switch (CurrentStep)
            {
                case UATutorialStep.CardAnatomy: return CardParts[CardAnatomyIndex];
                case UATutorialStep.BoardOverview: return BoardTour[BoardOverviewIndex].Body;
                case UATutorialStep.PhaseOrder:
                    return "A turn follows Start, Movement, Main, Attack, then End. This game shows turn-start processing as Draw and labels Attack as BATTLE.";
                case UATutorialStep.PlayFirstEnergy:
                case UATutorialStep.PlaySecondEnergy:
                    return snapshot?.Phase == UAPhase.Move
                        ? "Open the phase menu and choose MAIN to play a character."
                        : "Drag the highlighted character from your Hand to your Energy Line. It costs 1 AP and provides energy while in your Energy Line.";
                case UATutorialStep.EndFirstTurn:
                    return "Your AP is now 0. Open the phase menu and choose END to finish your first turn.";
                case UATutorialStep.OpponentFirstTurn:
                    if (snapshot?.PendingDecision != null) return "Your opponent is taking a turn and preparing their field.";
                    if (snapshot?.Phase == UAPhase.Move) return "Your opponent is entering Main Phase.";
                    if (snapshot?.PendingEffectSession != null) return "Your opponent is resolving their character's effect.";
                    if (snapshot != null && Opponent(snapshot).FrontLine.Count == 0)
                        return "Your opponent plays a character to their Front Line.";
                    if (snapshot != null && Opponent(snapshot).EnergyLine.Count == 0)
                        return "Your opponent plays a character to their Energy Line.";
                    return "Your opponent ends their turn. Your next turn is starting.";
                case UATutorialStep.MoveToFront:
                    return snapshot?.PendingDecision != null
                        ? "Your turn starts with a normal draw. This tutorial skips the optional extra draw so you can practice Movement next."
                        : "Drag the highlighted character from your Energy Line to your Front Line. It will stop providing Energy Line energy.";
                case UATutorialStep.PlayerAttack:
                    if (snapshot?.Phase == UAPhase.Main)
                        return "Open the phase menu and choose BATTLE to enter Attack Phase.";
                    if (snapshot?.AttackStep == AttackStep.SelectingInitialLife)
                        return "Select the leftmost Life card marked by the gold frame in the selection panel, then click Confirm. This tutorial uses that first card to keep the demonstration fixed. In a normal battle, the attacker can choose any opponent's Life card.";
                    if (snapshot != null && !Stable(snapshot))
                        return "Your opponent chooses not to block. The selected Life card is being revealed and resolved.";
                    if (snapshot != null && Opponent(snapshot).Life.Count == 6)
                        return "Your attack reduced your opponent's Life to 6. Open the phase menu and choose END.";
                    return "Click the highlighted Active Front Line character, then choose Attack. Attacking rests the character and costs no AP.";
                case UATutorialStep.OpponentDirectAttack:
                    if (IsLocalBlockDecision()) return "Choose No in the block confirmation to take this hit and see a Draw Trigger.";
                    if (snapshot?.Phase == UAPhase.Move) return "Your opponent moves their Energy Line character to the Front Line.";
                    if (snapshot?.AttackStep == AttackStep.SelectingInitialLife) return "Your opponent chooses a Life card for this attack.";
                    return "Your opponent is preparing an attack with their 069 character.";
                case UATutorialStep.ObserveDrawTrigger:
                    return snapshot?.PendingEffectSession?.RuleId == "system.life-card.choose"
                        ? "Your revealed Life is Misato Katsuragi (UA44BT/EVA-1-084C). Its Draw Trigger says: Draw 1 card. Select this card in the panel, then click Confirm."
                        : "This is Misato Katsuragi's Draw Trigger: Draw 1 card. Choose Activate trigger in the panel, then click Confirm.";
                case UATutorialStep.DrawTriggerResult:
                    return "EVA-1-084 was the Trigger source. EVA-1-074 is the card you drew. Click Continue to practice blocking.";
                case UATutorialStep.OpponentBlockAttack:
                    if (IsLocalBlockDecision()) return "Choose Yes in the block confirmation to select a blocker.";
                    return snapshot?.AttackStep == AttackStep.SelectingBlocker
                        ? "Select the highlighted 1000 BP Front Line character to block the 2000 BP attacker. Greater or equal attacking BP wins the battle."
                        : "Your opponent attacks again with their 2000 BP character.";
                case UATutorialStep.Failed:
                    return "The tutorial cannot continue. Restart the tutorial or return to the main menu.";
                default: return Lessons[LessonNumber() - 1].Body;
            }
        }

        private string StepHint()
        {
            switch (TargetKind())
            {
                case UATutorialTargetKind.NextPhaseButton:
                    if (CurrentStep == UATutorialStep.EndFirstTurn ||
                        CurrentStep == UATutorialStep.PlayerAttack && snapshot?.Phase == UAPhase.Attack)
                        return "Open the phase menu and click END.";
                    return CurrentStep == UATutorialStep.PlayerAttack
                        ? "Open the phase menu and click BATTLE." : "Open the phase menu and click MAIN.";
                case UATutorialTargetKind.EffectCardPanel:
                    return CurrentStep == UATutorialStep.PlayerAttack
                        ? "Select the leftmost Life card inside the small gold frame, then click Confirm."
                        : "Select the highlighted card in the panel, then click Confirm.";
                case UATutorialTargetKind.CardAnatomy: return "Read the highlighted part, then continue.";
                case UATutorialTargetKind.EffectOptionPanel: return "Read the Draw Trigger, then click Confirm with Activate trigger selected.";
                case UATutorialTargetKind.BlockConfirmationPanel:
                    return CurrentStep == UATutorialStep.OpponentDirectAttack
                        ? "Click No in the block confirmation." : "Click Yes in the block confirmation.";
                case UATutorialTargetKind.ContinueButton: return "Click Continue when you are ready.";
                default: return "Need a hint? Look for the highlighted card.";
            }
        }

        private void Remember(PlayerSnapshot currentSnapshot)
        {
            snapshot = currentSnapshot ?? throw new ArgumentNullException(nameof(currentSnapshot));
            PlayerStateSnapshot local = Local(snapshot);
            if (local.RevealedLife.Cards.Any(card => card.DefinitionId == UATutorialDeckOrder.Eva084))
                triggerSourceDefinitionId = UATutorialDeckOrder.Eva084;
            if (firstCharacterId == null)
                firstCharacterId = First069(local.FrontLine) ?? First069(local.EnergyLine) ??
                    First069(local.Outside) ?? First069(local.Hand);
        }

        private void SetStep(UATutorialStep step)
        {
            bool boundary = selectedLesson == UATutorialLesson.CardBasics && step == UATutorialStep.PhaseOrder ||
                selectedLesson == UATutorialLesson.TurnPhases && step == UATutorialStep.PlayFirstEnergy ||
                selectedLesson == UATutorialLesson.ApAndEnergy && step == UATutorialStep.EndFirstTurn ||
                selectedLesson == UATutorialLesson.OpponentTurn && step == UATutorialStep.MoveToFront ||
                selectedLesson == UATutorialLesson.Movement && step == UATutorialStep.PlaySecondEnergy ||
                selectedLesson == UATutorialLesson.MainAndAttack && step == UATutorialStep.OpponentDirectAttack ||
                selectedLesson == UATutorialLesson.Trigger && step == UATutorialStep.OpponentBlockAttack;
            CurrentStep = boundary ? UATutorialStep.Complete : step;
            RetryStep();
        }

        private UATutorialViewState AdvancedView()
        {
            bool challenge = selectedLesson == UATutorialLesson.Challenge;
            bool complete = CurrentStep == UATutorialStep.Complete;
            bool failed = CurrentStep == UATutorialStep.Failed;
            bool lost = failed && !systemFailed && snapshot?.Outcome != MatchOutcome.InProgress;
            return new UATutorialViewState(1, 1,
                complete ? "Lesson Complete" : failed ? (lost ? "Challenge lost" : "Tutorial cannot continue.") : UATutorialLessons.Get(selectedLesson).Title,
                complete ? (challenge ? "You won the battle through your own legal plays." : "Your Raid stack and position choice have resolved.") :
                failed ? (lost ? "Your opponent won this battle. Retry to try another plan." : "The tutorial encountered an internal error. Return to lessons and start again.") :
                challenge ? "Win the match. Your opponent has one Life left. Choose your own legal moves, plays, attacks and blocks." :
                "Drag EVA-1-080 from your Hand onto Rei (069) in your Energy Line to start a Raid. Choose whether to stay or move to the Front Line, then finish any choices.",
                challenge ? "Enter BATTLE, attack with an Active character, choose Life, and resolve the battle. You may also build your field or end your turn." :
                "Drag EVA-1-080 onto Energy Line Rei (069), then choose a position. Your four Energy Line cards provide 6 red energy.",
                UATutorialTargetKind.None, "", complete || failed || AdvancedWaitingForSystem(), false, lost || rejects >= 3 && !systemFailed, false, complete,
                feedback, allowFreeInteraction: true);
        }

        private bool AdvancedWaitingForSystem()
        {
            if (snapshot == null) return false;
            if (snapshot.PendingEffectSession != null)
                return snapshot.PendingEffectSession.Owner != LocalPlayer;
            if (snapshot.PendingDecision != null)
                return snapshot.PendingDecision.Player != LocalPlayer;
            // Opponent-owned choices are intentionally absent from our snapshot.
            if (snapshot.PendingTriggerCheck != null)
                return snapshot.PendingTriggerCheck.DamagedPlayer != LocalPlayer;
            if (snapshot.PendingAttackEnd != null)
                return snapshot.PendingAttackEnd.Owner != LocalPlayer;
            if (snapshot.AttackStep == AttackStep.AwaitingBlockDecision || snapshot.AttackStep == AttackStep.SelectingBlocker)
                return snapshot.PendingAttack?.DefendingPlayer != LocalPlayer;
            return snapshot.ActivePlayer != LocalPlayer;
        }

        private bool IsLocalBlockDecision() => snapshot?.PendingAttack?.DefendingPlayer == LocalPlayer &&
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
                case UATutorialStep.CardAnatomy: return 1;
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
                case UATutorialStep.DrawTriggerResult: return 7;
                default: return 8;
            }
        }

        private UATutorialTargetKind TargetKind()
        {
            switch (CurrentStep)
            {
                case UATutorialStep.CardAnatomy: return UATutorialTargetKind.CardAnatomy;
                case UATutorialStep.BoardOverview: return BoardTour[BoardOverviewIndex].Kind;
                case UATutorialStep.PhaseOrder: return UATutorialTargetKind.PhaseBar;
                case UATutorialStep.PlayFirstEnergy:
                case UATutorialStep.PlaySecondEnergy:
                    return snapshot?.Phase == UAPhase.Move ? UATutorialTargetKind.NextPhaseButton : UATutorialTargetKind.HandCard;
                case UATutorialStep.EndFirstTurn: return UATutorialTargetKind.NextPhaseButton;
                case UATutorialStep.MoveToFront: return UATutorialTargetKind.LocalFrontCard;
                case UATutorialStep.PlayerAttack:
                    if (snapshot?.Phase == UAPhase.Main || snapshot?.Phase == UAPhase.End ||
                        snapshot != null && Opponent(snapshot).Life.Count == 6 && Stable(snapshot))
                        return UATutorialTargetKind.NextPhaseButton;
                    return snapshot?.AttackStep == AttackStep.SelectingInitialLife
                        ? UATutorialTargetKind.EffectCardPanel : UATutorialTargetKind.LocalFrontCard;
                case UATutorialStep.ObserveDrawTrigger:
                    return snapshot?.PendingEffectSession?.RuleId == "system.life-card.choose"
                        ? UATutorialTargetKind.EffectCardPanel : UATutorialTargetKind.EffectOptionPanel;
                case UATutorialStep.DrawTriggerResult: return UATutorialTargetKind.ContinueButton;
                case UATutorialStep.OpponentDirectAttack: return UATutorialTargetKind.BlockConfirmationPanel;
                case UATutorialStep.OpponentBlockAttack:
                    return snapshot?.AttackStep == AttackStep.SelectingBlocker
                        ? UATutorialTargetKind.LocalFrontCard : UATutorialTargetKind.BlockConfirmationPanel;
                default: return UATutorialTargetKind.None;
            }
        }
    }
}
