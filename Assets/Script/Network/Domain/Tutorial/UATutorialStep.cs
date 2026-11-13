namespace FYP.UA.MatchCore
{
    public enum UATutorialStep
    {
        BoardOverview,
        PhaseOrder,
        PlayFirstEnergy,
        EndFirstTurn,
        OpponentFirstTurn,
        MoveToFront,
        PlaySecondEnergy,
        PlayerAttack,
        OpponentDirectAttack,
        ObserveDrawTrigger,
        OpponentBlockAttack,
        Complete,
        Failed,
        DrawTriggerResult,
        CardAnatomy,
        RaidPractice,
        FreeChallenge
    }

    public enum UATutorialTargetKind
    {
        None,
        ContinueButton,
        PhaseBar,
        HandCard,
        EnergyLine,
        FrontLine,
        NextPhaseButton,
        OpponentLife,
        PassBlockButton,
        LocalFrontCard,
        LocalLife,
        HandArea,
        ActionPoints,
        EffectCardPanel,
        EffectOptionPanel,
        BlockConfirmationPanel,
        FrontAndEnergyLines,
        CardAnatomy
    }

    public sealed class UATutorialViewState
    {
        public UATutorialViewState(
            int lessonNumber,
            int lessonCount,
            string title,
            string body,
            string hint,
            UATutorialTargetKind targetKind,
            string targetInstanceId,
            bool inputBlocked,
            bool showContinue,
            bool showRecovery,
            bool showPause,
            bool showSummary,
            string feedback = "",
            string triggerSourceDefinitionId = "",
            string drawnDefinitionId = "",
            int cardAnatomyPart = -1,
            bool allowFreeInteraction = false)
        {
            AllowFreeInteraction = allowFreeInteraction;
            LessonNumber = lessonNumber;
            LessonCount = lessonCount;
            Title = title;
            Body = body;
            Hint = hint;
            TargetKind = targetKind;
            TargetInstanceId = targetInstanceId;
            InputBlocked = inputBlocked;
            ShowContinue = showContinue;
            ShowRecovery = showRecovery;
            ShowPause = showPause;
            ShowSummary = showSummary;
            Feedback = feedback ?? string.Empty;
            TriggerSourceDefinitionId = triggerSourceDefinitionId ?? string.Empty;
            DrawnDefinitionId = drawnDefinitionId ?? string.Empty;
            CardAnatomyPart = cardAnatomyPart;
        }

        public bool AllowFreeInteraction { get; }
        public int LessonNumber { get; }
        public int LessonCount { get; }
        public string Title { get; }
        public string Body { get; }
        public string Hint { get; }
        public UATutorialTargetKind TargetKind { get; }
        public string TargetInstanceId { get; }
        public bool InputBlocked { get; }
        public bool ShowContinue { get; }
        public bool ShowRecovery { get; }
        public bool ShowPause { get; }
        public bool ShowSummary { get; }
        public string Feedback { get; }
        public string TriggerSourceDefinitionId { get; }
        public string DrawnDefinitionId { get; }
        public int CardAnatomyPart { get; }
    }

    public sealed class UATutorialCommandDecision
    {
        private UATutorialCommandDecision(bool allowed, string feedback)
        {
            Allowed = allowed;
            Feedback = feedback ?? string.Empty;
        }

        public bool Allowed { get; }
        public string Feedback { get; }

        public static UATutorialCommandDecision Allow() =>
            new UATutorialCommandDecision(true, string.Empty);

        public static UATutorialCommandDecision Deny(string feedback) =>
            new UATutorialCommandDecision(false, feedback);
    }
}
