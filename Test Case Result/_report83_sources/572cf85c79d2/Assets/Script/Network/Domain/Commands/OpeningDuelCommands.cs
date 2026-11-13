namespace FYP.UA.MatchCore
{
    public sealed class SubmitRpsChoiceCommand : MatchCommand
    {
        public SubmitRpsChoiceCommand(int round, RpsChoice choice) : base(MatchCommandType.SubmitRpsChoice)
        { Round = round; Choice = choice; }
        public int Round { get; }
        public RpsChoice Choice { get; }
    }
    public sealed class ChooseTurnOrderCommand : MatchCommand
    {
        public ChooseTurnOrderCommand(bool goFirst) : base(MatchCommandType.ChooseTurnOrder) { GoFirst = goFirst; }
        public bool GoFirst { get; }
    }
}
