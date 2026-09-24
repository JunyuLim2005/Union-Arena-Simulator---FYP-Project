using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace FYP.UA.MatchCore
{
    public enum EffectChoiceKind
    {
        Option,
        Cards,
        OrderCards
    }

    public enum EffectCandidateQueryKind
    {
        FixedInstances,
        OwnerZone,
        OwnerDeckTop,
        RemainingFromStep,
        SelectedFromStep,
        FixedInstancesRemainingFromStep,
        FixedInstancesWhenStepSelected,
        OwnerFaceDownUnderSource,
        OwnerFaceDownRemainingFromStep
    }

    public sealed class EffectCandidateQuery
    {
        private EffectCandidateQuery(
            EffectCandidateQueryKind kind,
            CardZone zone,
            int count,
            IEnumerable<string> instanceIds,
            string sourceStepId)
        {
            Kind = kind;
            Zone = zone;
            Count = count;
            InstanceIds = new ReadOnlyCollection<string>(
                (instanceIds ?? Enumerable.Empty<string>()).ToArray());
            SourceStepId = sourceStepId;
        }

        public EffectCandidateQueryKind Kind { get; }

        public CardZone Zone { get; }

        public int Count { get; }

        public IReadOnlyList<string> InstanceIds { get; }

        public string SourceStepId { get; }

        public static EffectCandidateQuery FixedInstances(
            IEnumerable<string> instanceIds)
        {
            if (instanceIds == null)
            {
                throw new ArgumentNullException(nameof(instanceIds));
            }

            string[] copy = instanceIds.ToArray();
            ValidateUniqueIds(copy, nameof(instanceIds));
            return new EffectCandidateQuery(
                EffectCandidateQueryKind.FixedInstances,
                CardZone.Deck,
                0,
                copy,
                null);
        }

        public static EffectCandidateQuery OwnerZone(CardZone zone)
        {
            if (!Enum.IsDefined(typeof(CardZone), zone))
            {
                throw new ArgumentOutOfRangeException(nameof(zone));
            }

            return new EffectCandidateQuery(
                EffectCandidateQueryKind.OwnerZone,
                zone,
                0,
                null,
                null);
        }

        public static EffectCandidateQuery OwnerDeckTop(int count)
        {
            if (count <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            return new EffectCandidateQuery(
                EffectCandidateQueryKind.OwnerDeckTop,
                CardZone.Deck,
                count,
                null,
                null);
        }

        public static EffectCandidateQuery RemainingFromStep(
            string sourceStepId)
        {
            if (string.IsNullOrWhiteSpace(sourceStepId))
            {
                throw new ArgumentException(
                    "A source step id is required.",
                    nameof(sourceStepId));
            }

            return new EffectCandidateQuery(
                EffectCandidateQueryKind.RemainingFromStep,
                CardZone.Deck,
                0,
                null,
                sourceStepId);
        }

        public static EffectCandidateQuery SelectedFromStep(
            string sourceStepId)
        {
            if (string.IsNullOrWhiteSpace(sourceStepId))
            {
                throw new ArgumentException(
                    "A source step id is required.",
                    nameof(sourceStepId));
            }

            return new EffectCandidateQuery(
                EffectCandidateQueryKind.SelectedFromStep,
                CardZone.Deck,
                0,
                null,
                sourceStepId);
        }

        public static EffectCandidateQuery OwnerFaceDownUnderSource()
        {
            return new EffectCandidateQuery(
                EffectCandidateQueryKind.OwnerFaceDownUnderSource,
                CardZone.Outside,
                0,
                null,
                null);
        }

        public static EffectCandidateQuery OwnerFaceDownRemainingFromStep(
            string sourceStepId)
        {
            if (string.IsNullOrWhiteSpace(sourceStepId))
            {
                throw new ArgumentException(
                    "A source step id is required.",
                    nameof(sourceStepId));
            }

            return new EffectCandidateQuery(
                EffectCandidateQueryKind.OwnerFaceDownRemainingFromStep,
                CardZone.Outside,
                0,
                null,
                sourceStepId);
        }

        public static EffectCandidateQuery FixedInstancesRemainingFromStep(
            IEnumerable<string> instanceIds,
            string sourceStepId)
        {
            return FixedInstancesForPriorSelection(
                EffectCandidateQueryKind.FixedInstancesRemainingFromStep,
                instanceIds,
                sourceStepId);
        }

        public static EffectCandidateQuery FixedInstancesWhenStepSelected(
            IEnumerable<string> instanceIds,
            string sourceStepId)
        {
            return FixedInstancesForPriorSelection(
                EffectCandidateQueryKind.FixedInstancesWhenStepSelected,
                instanceIds,
                sourceStepId);
        }

        private static EffectCandidateQuery FixedInstancesForPriorSelection(
            EffectCandidateQueryKind kind,
            IEnumerable<string> instanceIds,
            string sourceStepId)
        {
            if (instanceIds == null)
            {
                throw new ArgumentNullException(nameof(instanceIds));
            }

            if (string.IsNullOrWhiteSpace(sourceStepId))
            {
                throw new ArgumentException(
                    "A source step id is required.", nameof(sourceStepId));
            }

            string[] copy = instanceIds.ToArray();
            ValidateUniqueIds(copy, nameof(instanceIds));
            return new EffectCandidateQuery(
                kind,
                CardZone.Deck,
                0,
                copy,
                sourceStepId);
        }

        private static void ValidateUniqueIds(
            IReadOnlyCollection<string> ids,
            string parameterName)
        {
            if (ids.Any(string.IsNullOrWhiteSpace) ||
                ids.Distinct(StringComparer.Ordinal).Count() != ids.Count)
            {
                throw new ArgumentException(
                    "Candidate instance ids must be non-empty and unique.",
                    parameterName);
            }
        }
    }

    public sealed class EffectChoiceStepDefinition
    {
        private EffectChoiceStepDefinition(
            string stepId,
            EffectChoiceKind kind,
            int minimumSelections,
            int maximumSelections,
            bool optional,
            EffectCandidateQuery query,
            EffectCandidateQuery displayQuery,
            IEnumerable<string> optionKeys)
        {
            if (string.IsNullOrWhiteSpace(stepId))
            {
                throw new ArgumentException(
                    "An effect step id is required.",
                    nameof(stepId));
            }

            if (minimumSelections < 0 ||
                maximumSelections < minimumSelections)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(minimumSelections));
            }

            string[] options = (optionKeys ?? Enumerable.Empty<string>())
                .ToArray();
            if (options.Any(string.IsNullOrWhiteSpace) ||
                options.Distinct(StringComparer.Ordinal).Count() !=
                    options.Length)
            {
                throw new ArgumentException(
                    "Option keys must be non-empty and unique.",
                    nameof(optionKeys));
            }

            StepId = stepId;
            Kind = kind;
            MinimumSelections = minimumSelections;
            MaximumSelections = maximumSelections;
            IsOptional = optional;
            Query = query;
            DisplayQuery = displayQuery;
            OptionKeys = new ReadOnlyCollection<string>(options);
        }

        public string StepId { get; }

        public EffectChoiceKind Kind { get; }

        public int MinimumSelections { get; }

        public int MaximumSelections { get; }

        public bool IsOptional { get; }

        public EffectCandidateQuery Query { get; }

        public EffectCandidateQuery DisplayQuery { get; }

        public IReadOnlyList<string> OptionKeys { get; }

        public static EffectChoiceStepDefinition ChooseCards(
            string stepId,
            int minimumSelections,
            int maximumSelections,
            bool optional,
            EffectCandidateQuery query,
            EffectCandidateQuery displayQuery = null)
        {
            return new EffectChoiceStepDefinition(
                stepId,
                EffectChoiceKind.Cards,
                minimumSelections,
                maximumSelections,
                optional,
                query ?? throw new ArgumentNullException(nameof(query)),
                displayQuery,
                null);
        }

        public static EffectChoiceStepDefinition OrderCards(
            string stepId,
            EffectCandidateQuery query)
        {
            return new EffectChoiceStepDefinition(
                stepId,
                EffectChoiceKind.OrderCards,
                0,
                int.MaxValue,
                false,
                query ?? throw new ArgumentNullException(nameof(query)),
                null,
                null);
        }

        public static EffectChoiceStepDefinition ChooseOption(
            string stepId,
            bool optional,
            IEnumerable<string> optionKeys)
        {
            if (optionKeys == null)
            {
                throw new ArgumentNullException(nameof(optionKeys));
            }

            string[] options = optionKeys.ToArray();
            if (options.Length == 0)
            {
                throw new ArgumentException(
                    "At least one option is required.",
                    nameof(optionKeys));
            }

            return new EffectChoiceStepDefinition(
                stepId,
                EffectChoiceKind.Option,
                optional ? 0 : 1,
                1,
                optional,
                null,
                null,
                options);
        }
    }

    public sealed class EffectChoiceRequest
    {
        public EffectChoiceRequest(
            string ruleId,
            string sourceInstanceId,
            PlayerId owner,
            EffectChoiceStepDefinition step,
            long? deadlineUtcTicks = null)
            : this(
                ruleId,
                sourceInstanceId,
                owner,
                new[] { step },
                deadlineUtcTicks)
        {
        }

        public EffectChoiceRequest(
            string ruleId,
            string sourceInstanceId,
            PlayerId owner,
            IEnumerable<EffectChoiceStepDefinition> steps,
            long? deadlineUtcTicks = null)
        {
            if (string.IsNullOrWhiteSpace(ruleId))
            {
                throw new ArgumentException(
                    "A rule id is required.",
                    nameof(ruleId));
            }

            if (string.IsNullOrWhiteSpace(sourceInstanceId))
            {
                throw new ArgumentException(
                    "A source instance id is required.",
                    nameof(sourceInstanceId));
            }

            if (steps == null)
            {
                throw new ArgumentNullException(nameof(steps));
            }

            EffectChoiceStepDefinition[] copy = steps.ToArray();
            if (copy.Length == 0 || copy.Any(item => item == null) ||
                copy.Select(item => item.StepId)
                    .Distinct(StringComparer.Ordinal).Count() != copy.Length)
            {
                throw new ArgumentException(
                    "Effect steps must be non-null and uniquely named.",
                    nameof(steps));
            }

            if (deadlineUtcTicks.HasValue && deadlineUtcTicks.Value <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(deadlineUtcTicks));
            }

            RuleId = ruleId;
            SourceInstanceId = sourceInstanceId;
            Owner = owner;
            Steps = new ReadOnlyCollection<EffectChoiceStepDefinition>(copy);
            DeadlineUtcTicks = deadlineUtcTicks;
        }

        public string RuleId { get; }

        public string SourceInstanceId { get; }

        public PlayerId Owner { get; }

        public IReadOnlyList<EffectChoiceStepDefinition> Steps { get; }

        public long? DeadlineUtcTicks { get; }
    }

    public sealed class EffectSessionCandidateView
    {
        internal EffectSessionCandidateView(
            string token,
            string definitionId,
            string displayText)
        {
            Token = token;
            DefinitionId = definitionId;
            DisplayText = displayText;
        }

        public string Token { get; }

        public string DefinitionId { get; }

        public string DisplayText { get; }
    }

    public sealed class EffectSessionView
    {
        internal EffectSessionView(
            EffectSessionState session,
            IEnumerable<EffectSessionCandidateView> candidates)
        {
            Id = session.Id;
            RuleId = session.RuleId;
            SourceInstanceId = session.SourceInstanceId;
            Owner = session.Owner;
            Step = session.Step;
            StepId = session.StepId;
            ChoiceKind = session.ChoiceKind;
            MinimumSelections = session.MinimumSelections;
            MaximumSelections = session.MaximumSelections;
            IsOptional = session.IsOptional;
            DeadlineUtcTicks = session.DeadlineUtcTicks;
            Candidates = new ReadOnlyCollection<EffectSessionCandidateView>(
                candidates.ToArray());
        }

        public string Id { get; }

        public string RuleId { get; }

        public string SourceInstanceId { get; }

        public PlayerId Owner { get; }

        public int Step { get; }

        public string StepId { get; }

        public EffectChoiceKind ChoiceKind { get; }

        public int MinimumSelections { get; }

        public int MaximumSelections { get; }

        public bool IsOptional { get; }

        public long? DeadlineUtcTicks { get; }

        public IReadOnlyList<EffectSessionCandidateView> Candidates { get; }
    }

    internal sealed class EffectSessionResolutionState
    {
        private readonly IReadOnlyDictionary<string, IReadOnlyList<string>>
            selections;

        internal EffectSessionResolutionState(
            string sessionId,
            string ruleId,
            string sourceInstanceId,
            PlayerId owner,
            IReadOnlyDictionary<string, IReadOnlyList<string>> selections,
            bool cancelled)
        {
            SessionId = sessionId;
            RuleId = ruleId;
            SourceInstanceId = sourceInstanceId;
            Owner = owner;
            Cancelled = cancelled;
            this.selections = new ReadOnlyDictionary<
                string,
                IReadOnlyList<string>>(
                selections.ToDictionary(
                    pair => pair.Key,
                    pair => (IReadOnlyList<string>)
                        new ReadOnlyCollection<string>(pair.Value.ToArray()),
                    StringComparer.Ordinal));
        }

        public string SessionId { get; }

        public string RuleId { get; }

        public string SourceInstanceId { get; }

        public PlayerId Owner { get; }

        public bool Cancelled { get; }

        public IReadOnlyDictionary<string, IReadOnlyList<string>> Selections =>
            selections;

        internal EffectSessionResolutionState DeepClone()
        {
            return new EffectSessionResolutionState(
                SessionId,
                RuleId,
                SourceInstanceId,
                Owner,
                selections,
                Cancelled);
        }
    }

    /// <summary>
    /// Host-authoritative, serializable effect input state. Candidate tokens
    /// are the only identifiers intended for a client. The token mapping and
    /// completed step data remain in host MatchState.
    /// </summary>
    public sealed class EffectSessionState
    {
        private readonly List<EffectChoiceStepDefinition> steps;
        private readonly Dictionary<string, string> tokenValues;
        private readonly Dictionary<string, string> tokenDefinitions;
        private readonly Dictionary<string, string> tokenDisplayTexts;
        private readonly Dictionary<string, List<string>> stepCandidates;
        private readonly Dictionary<string, List<string>> stepSelections;
        private IReadOnlyList<string> candidateTokens;
        private IReadOnlyList<string> candidateInstanceIds;
        private IReadOnlyList<string> displayInstanceIds;
        private IReadOnlyList<string> displayDefinitionIds;

        public EffectSessionState(
            string id,
            PlayerId owner,
            int requiredSelectionCount,
            IEnumerable<string> candidateInstanceIds,
            EffectSessionKind kind = EffectSessionKind.Generic)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException(
                    "An effect session id is required.",
                    nameof(id));
            }

            if (requiredSelectionCount < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(requiredSelectionCount));
            }

            if (candidateInstanceIds == null)
            {
                throw new ArgumentNullException(nameof(candidateInstanceIds));
            }

            string[] candidates = candidateInstanceIds.ToArray();
            ValidateCandidateValues(candidates);
            if (requiredSelectionCount > candidates.Length)
            {
                throw new ArgumentException(
                    "The required selection exceeds the candidates.",
                    nameof(requiredSelectionCount));
            }

            Id = id;
            Owner = owner;
            Kind = kind;
            RuleId = kind.ToString();
            SourceInstanceId = string.Empty;
            MinimumSelections = kind == EffectSessionKind.LifeTriggerOrder
                ? 1
                : requiredSelectionCount;
            MaximumSelections = kind == EffectSessionKind.LifeTriggerOrder
                ? 1
                : requiredSelectionCount;
            RequiredSelectionCount = requiredSelectionCount;
            IsOptional = kind == EffectSessionKind.LifeTriggerOrder;
            StepId = "legacy";
            ChoiceKind = EffectChoiceKind.Cards;
            steps = new List<EffectChoiceStepDefinition>();
            tokenValues = new Dictionary<string, string>(StringComparer.Ordinal);
            tokenDefinitions = new Dictionary<string, string>(StringComparer.Ordinal);
            tokenDisplayTexts = new Dictionary<string, string>(StringComparer.Ordinal);
            stepCandidates = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            stepSelections = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            SetCandidates(candidates, candidates.Select(item => string.Empty));
        }

        private EffectSessionState(
            string id,
            EffectChoiceRequest request)
        {
            Id = id;
            Owner = request.Owner;
            Kind = EffectSessionKind.Generic;
            RuleId = request.RuleId;
            SourceInstanceId = request.SourceInstanceId;
            DeadlineUtcTicks = request.DeadlineUtcTicks;
            steps = new List<EffectChoiceStepDefinition>(request.Steps);
            tokenValues = new Dictionary<string, string>(StringComparer.Ordinal);
            tokenDefinitions = new Dictionary<string, string>(StringComparer.Ordinal);
            tokenDisplayTexts = new Dictionary<string, string>(StringComparer.Ordinal);
            stepCandidates = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            stepSelections = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            candidateTokens = Array.Empty<string>();
            candidateInstanceIds = Array.Empty<string>();
            displayInstanceIds = Array.Empty<string>();
            displayDefinitionIds = Array.Empty<string>();
            ApplyCurrentStepMetadata();
        }

        private EffectSessionState(EffectSessionState source)
        {
            Id = source.Id;
            Owner = source.Owner;
            Kind = source.Kind;
            RuleId = source.RuleId;
            SourceInstanceId = source.SourceInstanceId;
            Step = source.Step;
            StepId = source.StepId;
            ChoiceKind = source.ChoiceKind;
            MinimumSelections = source.MinimumSelections;
            MaximumSelections = source.MaximumSelections;
            RequiredSelectionCount = source.RequiredSelectionCount;
            IsOptional = source.IsOptional;
            DeadlineUtcTicks = source.DeadlineUtcTicks;
            steps = new List<EffectChoiceStepDefinition>(source.steps);
            tokenValues = new Dictionary<string, string>(
                source.tokenValues,
                StringComparer.Ordinal);
            tokenDefinitions = new Dictionary<string, string>(
                source.tokenDefinitions,
                StringComparer.Ordinal);
            tokenDisplayTexts = new Dictionary<string, string>(
                source.tokenDisplayTexts,
                StringComparer.Ordinal);
            stepCandidates = source.stepCandidates.ToDictionary(
                pair => pair.Key,
                pair => new List<string>(pair.Value),
                StringComparer.Ordinal);
            stepSelections = source.stepSelections.ToDictionary(
                pair => pair.Key,
                pair => new List<string>(pair.Value),
                StringComparer.Ordinal);
            candidateTokens = new ReadOnlyCollection<string>(
                source.candidateTokens.ToArray());
            candidateInstanceIds = new ReadOnlyCollection<string>(
                source.candidateInstanceIds.ToArray());
            displayInstanceIds = new ReadOnlyCollection<string>(
                source.displayInstanceIds.ToArray());
            displayDefinitionIds = new ReadOnlyCollection<string>(
                source.displayDefinitionIds.ToArray());
        }

        public string Id { get; }

        public PlayerId Owner { get; }

        public EffectSessionKind Kind { get; }

        public string RuleId { get; }

        public string SourceInstanceId { get; }

        public int Step { get; private set; }

        public string StepId { get; private set; }

        public EffectChoiceKind ChoiceKind { get; private set; }

        public int MinimumSelections { get; private set; }

        public int MaximumSelections { get; private set; }

        public int RequiredSelectionCount { get; private set; }

        public bool IsOptional { get; private set; }

        public long? DeadlineUtcTicks { get; }

        public IReadOnlyList<string> CandidateTokens => candidateTokens;

        // Host-only compatibility surface for Task 3/6 engines. Snapshot code
        // must use EffectSessionView, which never contains instance ids.
        internal IReadOnlyList<string> CandidateInstanceIds =>
            candidateInstanceIds;

        internal IReadOnlyList<string> DisplayInstanceIds =>
            displayInstanceIds;

        internal bool HasNextStep => IsDeclarative && Step + 1 < steps.Count;

        internal bool IsDeclarative => steps.Count > 0;

        internal EffectChoiceStepDefinition CurrentStep =>
            IsDeclarative ? steps[Step] : null;

        internal static EffectSessionState Create(
            string id,
            EffectChoiceRequest request)
        {
            return new EffectSessionState(id, request);
        }

        internal void SetCandidates(
            IEnumerable<string> values,
            IEnumerable<string> definitionIds,
            IEnumerable<string> displayValues = null,
            IEnumerable<string> displayDefinitions = null,
            IEnumerable<string> displayTexts = null)
        {
            string[] valueArray = values.ToArray();
            string[] definitionArray = definitionIds.ToArray();
            ValidateCandidateValues(valueArray);
            if (definitionArray.Length != valueArray.Length)
            {
                throw new ArgumentException(
                    "Candidate display data must match candidate values.",
                    nameof(definitionIds));
            }

            string[] displayValueArray = (displayValues ?? valueArray).ToArray();
            string[] displayDefinitionArray =
                (displayDefinitions ?? definitionArray).ToArray();
            string[] displayTextArray = (displayTexts ??
                Enumerable.Repeat(string.Empty, valueArray.Length)).ToArray();
            ValidateCandidateValues(displayValueArray);
            if (displayDefinitionArray.Length != displayValueArray.Length ||
                displayTextArray.Length != valueArray.Length ||
                valueArray.Any(value => !displayValueArray.Contains(
                    value, StringComparer.Ordinal)))
            {
                throw new ArgumentException(
                    "Display candidates must include every selectable candidate.",
                    nameof(displayValues));
            }

            tokenValues.Clear();
            tokenDefinitions.Clear();
            tokenDisplayTexts.Clear();
            var tokens = new string[valueArray.Length];
            for (int index = 0; index < valueArray.Length; index++)
            {
                string token = CreateToken(Id, Step, index);
                tokens[index] = token;
                tokenValues[token] = valueArray[index];
                tokenDefinitions[token] = definitionArray[index] ?? string.Empty;
                tokenDisplayTexts[token] =
                    displayTextArray[index] ?? string.Empty;
            }

            candidateTokens = new ReadOnlyCollection<string>(tokens);
            candidateInstanceIds = ChoiceKind == EffectChoiceKind.Option
                ? (IReadOnlyList<string>)Array.Empty<string>()
                : new ReadOnlyCollection<string>(valueArray);
            displayInstanceIds = ChoiceKind == EffectChoiceKind.Option
                ? (IReadOnlyList<string>)Array.Empty<string>()
                : new ReadOnlyCollection<string>(displayValueArray);
            displayDefinitionIds = ChoiceKind == EffectChoiceKind.Option
                ? (IReadOnlyList<string>)Array.Empty<string>()
                : new ReadOnlyCollection<string>(displayDefinitionArray);
            if (ChoiceKind == EffectChoiceKind.OrderCards)
            {
                MinimumSelections = valueArray.Length;
                MaximumSelections = valueArray.Length;
                RequiredSelectionCount = valueArray.Length;
            }
            else if (ChoiceKind == EffectChoiceKind.Cards)
            {
                MaximumSelections = Math.Min(
                    MaximumSelections,
                    valueArray.Length);
            }

            if (IsDeclarative)
            {
                stepCandidates[StepId] = new List<string>(valueArray);
            }
        }

        internal bool TryResolveTokens(
            IEnumerable<string> tokens,
            out string[] values)
        {
            string[] tokenArray = tokens.ToArray();
            if (tokenArray.Any(string.IsNullOrWhiteSpace) ||
                tokenArray.Distinct(StringComparer.Ordinal).Count() !=
                    tokenArray.Length ||
                tokenArray.Any(token => !tokenValues.ContainsKey(token)))
            {
                values = Array.Empty<string>();
                return false;
            }

            values = tokenArray.Select(token => tokenValues[token]).ToArray();
            return true;
        }

        internal IReadOnlyList<string> CandidatesForStep(string stepId)
        {
            return stepCandidates.TryGetValue(stepId, out List<string> values)
                ? values
                : (IReadOnlyList<string>)Array.Empty<string>();
        }

        internal IReadOnlyList<string> SelectionsForStep(string stepId)
        {
            return stepSelections.TryGetValue(stepId, out List<string> values)
                ? values
                : (IReadOnlyList<string>)Array.Empty<string>();
        }

        internal bool CompleteStep(IEnumerable<string> values)
        {
            stepSelections[StepId] = new List<string>(values);
            if (Step + 1 >= steps.Count)
            {
                return true;
            }

            Step++;
            ApplyCurrentStepMetadata();
            return false;
        }

        internal IReadOnlyList<EffectSessionCandidateView> CreateCandidatesView()
        {
            if (ChoiceKind == EffectChoiceKind.Option)
            {
                return candidateTokens.Select(token =>
                    new EffectSessionCandidateView(
                        token,
                        tokenDefinitions[token],
                        tokenValues[token]))
                    .ToArray();
            }

            return displayInstanceIds.Select((value, index) =>
            {
                string token = tokenValues.FirstOrDefault(pair =>
                    string.Equals(pair.Value, value,
                        StringComparison.Ordinal)).Key ?? string.Empty;
                string definition = displayDefinitionIds[index];
                return new EffectSessionCandidateView(
                    token, definition, definition);
            }).ToArray();
        }

        internal IReadOnlyList<EffectSessionCandidateView>
            CreateLegacyChoiceCandidatesView()
        {
            return candidateTokens.Select(token =>
                new EffectSessionCandidateView(
                    token,
                    tokenDefinitions[token],
                    tokenValues[token])).ToArray();
        }

        internal EffectSessionState DeepClone()
        {
            return new EffectSessionState(this);
        }

        internal EffectSessionResolutionState CreateResolution(
            bool cancelled)
        {
            var copy = stepSelections.ToDictionary(
                pair => pair.Key,
                pair => (IReadOnlyList<string>)pair.Value,
                StringComparer.Ordinal);
            if (cancelled && !copy.ContainsKey(StepId))
            {
                copy[StepId] = Array.Empty<string>();
            }

            return new EffectSessionResolutionState(
                Id,
                RuleId,
                SourceInstanceId,
                Owner,
                copy,
                cancelled);
        }

        private void ApplyCurrentStepMetadata()
        {
            EffectChoiceStepDefinition current = steps[Step];
            StepId = current.StepId;
            ChoiceKind = current.Kind;
            MinimumSelections = current.MinimumSelections;
            MaximumSelections = current.MaximumSelections;
            RequiredSelectionCount = current.MinimumSelections;
            IsOptional = current.IsOptional;
            if (current.Query?.Kind ==
                    EffectCandidateQueryKind.FixedInstancesWhenStepSelected &&
                SelectionsForStep(current.Query.SourceStepId).Count == 0)
            {
                MinimumSelections = 0;
                MaximumSelections = 0;
                RequiredSelectionCount = 0;
                IsOptional = false;
            }
        }

        private static void ValidateCandidateValues(
            IReadOnlyCollection<string> values)
        {
            if (values.Any(string.IsNullOrWhiteSpace) ||
                values.Distinct(StringComparer.Ordinal).Count() != values.Count)
            {
                throw new ArgumentException(
                    "Candidate values must be non-empty and unique.");
            }
        }

        private static string CreateToken(
            string sessionId,
            int step,
            int ordinal)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = Encoding.UTF8.GetBytes(
                    sessionId + "|" + step + "|" + ordinal);
                return "ct_" + Convert.ToBase64String(sha.ComputeHash(bytes))
                    .TrimEnd('=')
                    .Replace('+', '-')
                    .Replace('/', '_');
            }
        }
    }
}
