using FYP.UA.MatchCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

public sealed class UAEffectSessionPresenter : MonoBehaviour
{
    private const string Eva085OptionRule = "eva.085.on-play.option";
    private const string AttackEndActivationRule =
        "system.attack-end.activation";
    private const string AttackEndSourceRule = "system.attack-end.source";

    [SerializeField] private GameObject sessionRoot;
    [SerializeField] private UACollapsiblePanel inlineCollapsiblePanel;
    [SerializeField] private UnityEngine.Object sessionSummaryText;
    [SerializeField] private UAInputCommandAdapter inputAdapter;
    [SerializeField] private Transform candidateRoot;
    [SerializeField] private Button submitButton;
    [SerializeField] private Button cancelButton;
    [SerializeField] private MonoBehaviour cardSelectionViewProvider;
    [SerializeField] private MonoBehaviour optionSelectionViewProvider;

    private EffectSessionSnapshot currentSession;
    private readonly List<string> selectedTokens = new();
    private readonly Dictionary<string, GameObject> candidateViews = new();
    private Button wiredSubmitButton;
    private Button wiredCancelButton;
    private bool interactionEnabled = true;
    [NonSerialized] internal IUAEffectCardSelectionView cardSelectionView;
    [NonSerialized] internal IUAEffectOptionSelectionView optionSelectionView;
    private string presentedCardFingerprint;
    private string presentedOptionFingerprint;
    private string presentedCardOperationId;
    private string presentedOptionOperationId;
    private long cardPresentationVersion;
    private long optionPresentationVersion;
    private bool awaitingCardSelectionSnapshot;
    private string confirmedReturnToDeckSessionId;
    private bool awaitingOptionSelectionSnapshot;
    private UAYesNoConfirmationDialog attackEndDialog;
    private string presentedAttackEndFingerprint;
    private long attackEndPresentationVersion;
    private bool awaitingAttackEndSnapshot;
    private PlayerSnapshot currentSnapshot;
    private string presentedRaidFingerprint;
    private long raidPresentationVersion;
    private bool awaitingRaidSnapshot;
    private RaidCandidate[] raidCandidates = Array.Empty<RaidCandidate>();
    private string selectedRaidBody;
    private bool? selectedRaidMove;

    internal bool InteractionEnabled => interactionEnabled;

    internal Transform ReturnToDeckAnimationRoot =>
        (cardSelectionView as IUAEffectCardSelectionAnimationSource)
        ?.AnimationRoot;

    private sealed class RaidCandidate
    {
        internal string Token;
        internal RaidTriggerChoice Choice;
        internal string TargetId;
        internal string ReplacementId;
    }

    private void Awake()
    {
        if (cardSelectionViewProvider != null)
            cardSelectionView =
                cardSelectionViewProvider as IUAEffectCardSelectionView;
        if (optionSelectionViewProvider != null)
            optionSelectionView =
                optionSelectionViewProvider as IUAEffectOptionSelectionView;
    }

    private void OnDisable()
    {
        ResetForNewMatch();
    }

    private void OnEnable()
    {
        ReconcileAttackEndDialog();
    }

    private void OnDestroy()
    {
        ResetForNewMatch();
        if (attackEndDialog == null)
            return;

        attackEndDialog.Hide();
        GameObject ownedDialog = attackEndDialog.gameObject;
        attackEndDialog = null;
        if (Application.isPlaying)
            Destroy(ownedDialog);
        else
            DestroyImmediate(ownedDialog);
    }

    internal void ApplySnapshot(EffectSessionSnapshot session,
        PlayerId localPlayer, PlayerSnapshot snapshot = null)
    {
        string previousOperationId = BuildOperationId(currentSession);
        currentSnapshot = snapshot;
        currentSession = session != null && session.Owner == localPlayer
            ? session
            : null;
        bool sameOperation = previousOperationId != null &&
            previousOperationId == BuildOperationId(currentSession);
        if (!sameOperation)
        {
            confirmedReturnToDeckSessionId = null;
            selectedTokens.Clear();
        }
        if (!UsesRaidTriggerWizard())
            ClearRaidWizard();
        if (sessionRoot != null)
            sessionRoot.SetActive(UsesInlineSelectionView());
        if (UsesInlineSelectionView())
            inlineCollapsiblePanel?.BeginOperation(BuildOperationId(currentSession),
                BuildPendingEffectStatus(currentSession),
                $"{selectedTokens.Count}/{currentSession.MaximumSelections}");
        else
            inlineCollapsiblePanel?.EndOperation();
        ReconcileCandidates();
        WireButtons();
        UpdateButtonState();
        string summary = BuildPendingEffectStatus(currentSession);
        SetText(string.IsNullOrWhiteSpace(summary)
            ? string.Empty
            : $"{summary} ({currentSession.MinimumSelections}-" +
              $"{currentSession.MaximumSelections})");
        ReconcileCardSelectionView();
        ReconcileOptionSelectionView();
        ReconcileAttackEndDialog();
        ReconcileRaidWizard();
    }

    internal void ApplyRecoverySnapshot(EffectSessionSnapshot session,
        PlayerId localPlayer, PlayerSnapshot snapshot = null)
    {
        ResetForNewMatch();
        ApplySnapshot(session, localPlayer, snapshot);
    }

    internal void ResetForNewMatch()
    {
        currentSession = null;
        currentSnapshot = null;
        ClearRaidWizard();
        selectedTokens.Clear();
        inlineCollapsiblePanel?.ResetForLifecycle();
        if (sessionRoot != null)
            sessionRoot.SetActive(false);
        ReconcileCandidates();
        presentedCardFingerprint = null;
        presentedOptionFingerprint = null;
        presentedCardOperationId = null;
        presentedOptionOperationId = null;
        cardPresentationVersion++;
        optionPresentationVersion++;
        awaitingCardSelectionSnapshot = false;
        confirmedReturnToDeckSessionId = null;
        awaitingOptionSelectionSnapshot = false;
        presentedAttackEndFingerprint = null;
        attackEndPresentationVersion++;
        awaitingAttackEndSnapshot = false;
        cardSelectionView?.Close();
        optionSelectionView?.Close();
        if (attackEndDialog != null)
        {
            attackEndDialog.CollapsiblePanel?.ResetForLifecycle();
            attackEndDialog.Hide();
        }
    }

    public void SetInteractionEnabled(bool enabled)
    {
        interactionEnabled = enabled;
        if (enabled)
        {
            awaitingCardSelectionSnapshot = false;
            awaitingOptionSelectionSnapshot = false;
            awaitingAttackEndSnapshot = false;
        }
        cardSelectionView?.SetInteractionEnabled(
            enabled && !awaitingCardSelectionSnapshot && !awaitingRaidSnapshot);
        optionSelectionView?.SetInteractionEnabled(
            enabled && !awaitingOptionSelectionSnapshot && !awaitingRaidSnapshot);
        foreach (GameObject candidate in candidateViews.Values)
        {
            Button button = candidate != null
                ? candidate.GetComponent<Button>()
                : null;
            if (button != null)
                button.interactable = enabled;
        }
        UpdateButtonState();
        ReconcileAttackEndDialog();
    }

    internal IReadOnlyList<UAReturnToDeckSelectionVisual>
        CaptureReturnToDeckSelectionVisuals()
    {
        if (currentSession == null ||
            currentSession.ChoiceKind != EffectChoiceKind.OrderCards ||
            confirmedReturnToDeckSessionId != currentSession.Id ||
            cardSelectionView is not IUAEffectCardSelectionAnimationSource
                source)
        {
            return Array.Empty<UAReturnToDeckSelectionVisual>();
        }

        var captured = new List<UAReturnToDeckSelectionVisual>();
        for (int index = 0; index < currentSession.Candidates.Count; index++)
        {
            string token = currentSession.Candidates[index].Token;
            if (string.IsNullOrWhiteSpace(token) ||
                !source.TryGetCandidateVisual(token, out GameObject visual) ||
                visual == null)
            {
                continue;
            }

            captured.Add(new UAReturnToDeckSelectionVisual(index,
                $"return-selection:{currentSession.Id}:{index}", visual));
        }
        return captured;
    }

    internal void NotifyCommandRejected(RejectReason reason)
    {
        if (awaitingRaidSnapshot && UsesRaidTriggerWizard() &&
            presentedRaidFingerprint ==
                BuildOptionPresentationFingerprint(currentSession) &&
            (reason == RejectReason.InvalidSelection ||
             reason == RejectReason.InvalidState))
        {
            ClearRaidWizard();
            ReconcileRaidWizard();
            return;
        }

        if (awaitingCardSelectionSnapshot)
        {
            awaitingCardSelectionSnapshot = false;
            presentedCardFingerprint = null;
            cardPresentationVersion++;
            ReconcileCardSelectionView();
        }
        if (awaitingOptionSelectionSnapshot)
        {
            awaitingOptionSelectionSnapshot = false;
            presentedOptionFingerprint = null;
            optionPresentationVersion++;
            ReconcileOptionSelectionView();
        }
        if (awaitingAttackEndSnapshot)
        {
            awaitingAttackEndSnapshot = false;
            presentedAttackEndFingerprint = null;
            ReconcileAttackEndDialog();
        }
    }

    public void ChooseOption(string candidateToken)
    {
        if (currentSession == null)
            return;
        inputAdapter?.RequestEffectOption(currentSession.Id, candidateToken);
    }

    public void CancelOptional()
    {
        if (currentSession == null || !currentSession.IsOptional)
            return;
        inputAdapter?.RequestCancelOptionalEffect(currentSession.Id);
    }

    public void ChooseCards(IEnumerable<string> candidateTokens)
    {
        if (currentSession != null)
            inputAdapter?.RequestEffectCards(currentSession.Id, candidateTokens);
    }

    public void OrderCards(IEnumerable<string> candidateTokens)
    {
        if (currentSession != null)
            inputAdapter?.RequestEffectOrder(currentSession.Id, candidateTokens);
    }

    public void SelectLifeCards(IEnumerable<string> candidateTokens)
    {
        if (currentSession != null)
            inputAdapter?.RequestSelectLifeCards(currentSession.Id,
                candidateTokens);
    }

    public void OrderLifeTriggers(IEnumerable<string> candidateTokens)
    {
        if (currentSession != null)
            inputAdapter?.RequestOrderLifeTriggers(currentSession.Id,
                candidateTokens);
    }

    public void ResolveTriggerTarget(string candidateToken)
    {
        if (currentSession != null)
            inputAdapter?.RequestResolveTriggerTarget(currentSession.Id,
                candidateToken);
    }

    public void ResolveRaidTrigger(string candidateToken)
    {
        if (currentSession != null)
            inputAdapter?.RequestResolveRaidTrigger(currentSession.Id,
                candidateToken);
    }

    public void SubmitSelection()
    {
        if (!CanSubmitSelection())
            return;

        DispatchSelection(selectedTokens);
    }

    private void DispatchSelection(IReadOnlyList<string> selected)
    {
        if (currentSession.RuleId ==
            EffectSessionKind.HandLimit.ToString())
        {
            inputAdapter?.RequestResolveHandLimit(currentSession.Id,
                selected);
        }
        else if (currentSession.RuleId ==
            EffectSessionKind.LifeDamageSelection.ToString())
        {
            SelectLifeCards(selected);
        }
        else if (currentSession.RuleId ==
            EffectSessionKind.LifeTriggerOrder.ToString())
        {
            OrderLifeTriggers(selected);
        }
        else if (currentSession.RuleId ==
            EffectSessionKind.ActiveTriggerTarget.ToString() ||
            currentSession.RuleId ==
            EffectSessionKind.ColorTriggerTarget.ToString() ||
            currentSession.RuleId ==
            EffectSessionKind.SpecialTriggerTarget.ToString())
        {
            ResolveTriggerTarget(selected[0]);
        }
        else if (currentSession.RuleId ==
            EffectSessionKind.RaidTriggerChoice.ToString())
        {
            ResolveRaidTrigger(selected[0]);
        }
        else if (currentSession.ChoiceKind == EffectChoiceKind.Option)
        {
            ChooseOption(selected[0]);
        }
        else if (currentSession.ChoiceKind == EffectChoiceKind.Cards)
        {
            ChooseCards(selected);
        }
        else if (currentSession.ChoiceKind == EffectChoiceKind.OrderCards)
        {
            OrderCards(selected);
        }
    }

    private void ReconcileCandidates()
    {
        if (candidateRoot == null)
            return;
        EnsureCandidateLayout();
        var desired = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<EffectSessionCandidateSnapshot> candidates =
            IsRaidTriggerSession() || UsesCardSelectionView() ||
            UsesOptionSelectionView() || UsesAttackEndDialog()
            ? Array.Empty<EffectSessionCandidateSnapshot>()
            : currentSession?.Candidates ??
            (IReadOnlyList<EffectSessionCandidateSnapshot>)
                Array.Empty<EffectSessionCandidateSnapshot>();
        for (int index = 0; index < candidates.Count; index++)
        {
            EffectSessionCandidateSnapshot candidate = candidates[index];
            if (string.IsNullOrWhiteSpace(candidate.Token) ||
                !desired.Add(candidate.Token))
                continue;
            if (!candidateViews.TryGetValue(candidate.Token,
                out GameObject item) || item == null)
            {
                item = CreateCandidateView(candidate.Token);
                candidateViews[candidate.Token] = item;
            }
            item.name = "Candidate:" + candidate.Token;
            item.transform.SetParent(candidateRoot, false);
            item.transform.SetSiblingIndex(index);
            Text label = item.transform.Find("Label").GetComponent<Text>();
            label.text = string.IsNullOrWhiteSpace(
                candidate.DisplayText)
                ? candidate.DefinitionId ?? string.Empty
                : candidate.DisplayText;
            string token = candidate.Token;
            Button button = item.GetComponent<Button>();
            button.interactable = interactionEnabled;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => SubmitSingleCandidate(token));
        }
        foreach (string stale in candidateViews.Keys
            .Where(key => !desired.Contains(key)).ToArray())
        {
            GameObject item = candidateViews[stale];
            candidateViews.Remove(stale);
            if (item == null)
                continue;
            item.GetComponent<Button>()?.onClick.RemoveAllListeners();
            item.SetActive(false);
            item.transform.SetParent(null, false);
            if (Application.isPlaying)
                Destroy(item);
            else
                DestroyImmediate(item);
        }
    }

    private void EnsureCandidateLayout()
    {
        if (!(candidateRoot is RectTransform))
            return;
        VerticalLayoutGroup layout =
            candidateRoot.GetComponent<VerticalLayoutGroup>();
        if (layout == null)
            layout = candidateRoot.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
    }

    private GameObject CreateCandidateView(string token)
    {
        var item = new GameObject("Candidate:" + token,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(Button), typeof(LayoutElement));
        item.transform.SetParent(candidateRoot, false);
        var rect = (RectTransform)item.transform;
        rect.sizeDelta = new Vector2(320f, 44f);
        LayoutElement element = item.GetComponent<LayoutElement>();
        element.preferredHeight = 44f;
        element.minHeight = 44f;
        var label = new GameObject("Label", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Text));
        label.transform.SetParent(item.transform, false);
        RectTransform labelRect = (RectTransform)label.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(8f, 4f);
        labelRect.offsetMax = new Vector2(-8f, -4f);
        Text text = label.GetComponent<Text>();
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return item;
    }

    private void SubmitSingleCandidate(string token)
    {
        if (currentSession == null)
            return;
        if (currentSession.RuleId ==
            EffectSessionKind.LifeDamageSelection.ToString())
        {
            AddSelection(token);
            TryAutoSubmit();
            return;
        }
        if (currentSession.RuleId ==
            EffectSessionKind.LifeTriggerOrder.ToString())
        {
            AddSelection(token);
            TryAutoSubmit();
            return;
        }
        if (currentSession.RuleId ==
            EffectSessionKind.ActiveTriggerTarget.ToString() ||
            currentSession.RuleId ==
            EffectSessionKind.ColorTriggerTarget.ToString() ||
            currentSession.RuleId ==
            EffectSessionKind.SpecialTriggerTarget.ToString())
        {
            ResolveTriggerTarget(token);
            return;
        }
        if (currentSession.RuleId ==
            EffectSessionKind.RaidTriggerChoice.ToString())
        {
            ResolveRaidTrigger(token);
            return;
        }
        if (currentSession.ChoiceKind == EffectChoiceKind.Option)
            ChooseOption(token);
        else if (currentSession.ChoiceKind == EffectChoiceKind.Cards)
        {
            AddSelection(token);
            TryAutoSubmit();
        }
        else if (currentSession.ChoiceKind == EffectChoiceKind.OrderCards)
        {
            AddSelection(token);
            TryAutoSubmit();
        }
    }

    private void AddSelection(string token)
    {
        if (string.IsNullOrWhiteSpace(token) || selectedTokens.Contains(token) ||
            currentSession == null || selectedTokens.Count >=
            currentSession.MaximumSelections)
            return;
        if (currentSession.Candidates.Any(candidate => candidate.Token == token))
            selectedTokens.Add(token);
        UpdateButtonState();
    }

    private void TryAutoSubmit()
    {
        if (currentSession == null)
            return;
        bool completeOrder = RequiresCompleteOrder() && selectedTokens.Count ==
            currentSession.Candidates.Count;
        bool fixedCount = currentSession.MinimumSelections ==
            currentSession.MaximumSelections && selectedTokens.Count ==
            currentSession.MaximumSelections;
        if (completeOrder || fixedCount)
            SubmitSelection();
    }

    private bool CanSubmitSelection()
    {
        if (currentSession == null || selectedTokens.Count <
            currentSession.MinimumSelections || selectedTokens.Count >
            currentSession.MaximumSelections)
            return false;
        return !RequiresCompleteOrder() || selectedTokens.Count ==
            currentSession.Candidates.Count;
    }

    private bool RequiresCompleteOrder() => currentSession != null &&
        (currentSession.ChoiceKind == EffectChoiceKind.OrderCards ||
         currentSession.RuleId == EffectSessionKind.LifeTriggerOrder.ToString());

    private bool IsRaidTriggerSession() => currentSession != null &&
        currentSession.RuleId == EffectSessionKind.RaidTriggerChoice.ToString();

    private bool UsesRaidTriggerWizard() => IsRaidTriggerSession() &&
        optionSelectionView != null && cardSelectionView != null;

    private bool UsesCardSelectionView() => currentSession != null &&
        !IsRaidTriggerSession() && !UsesAttackEndDialog() &&
        currentSession.ChoiceKind != EffectChoiceKind.Option &&
        cardSelectionView != null;

    private bool UsesOptionSelectionView() => currentSession != null &&
        !IsRaidTriggerSession() && !UsesAttackEndDialog() &&
        currentSession.ChoiceKind == EffectChoiceKind.Option &&
        optionSelectionView != null;

    private bool UsesAttackEndDialog() => currentSession != null &&
        currentSession.RuleId == AttackEndActivationRule;

    private bool UsesInlineSelectionView() => currentSession != null &&
        !IsRaidTriggerSession() && !UsesOptionSelectionView() &&
        !UsesCardSelectionView() && !UsesRaidTriggerWizard() &&
        !UsesAttackEndDialog();

    private void ClearRaidWizard()
    {
        if (presentedRaidFingerprint != null)
        {
            cardSelectionView?.Close();
            optionSelectionView?.Close();
        }
        presentedRaidFingerprint = null;
        raidCandidates = Array.Empty<RaidCandidate>();
        selectedRaidBody = null;
        selectedRaidMove = null;
        raidPresentationVersion++;
        awaitingRaidSnapshot = false;
    }

    private void ReconcileRaidWizard()
    {
        if (!UsesRaidTriggerWizard())
            return;
        string fingerprint = BuildOptionPresentationFingerprint(currentSession);
        if (presentedRaidFingerprint == fingerprint)
            return;
        ClearRaidWizard();
        presentedRaidFingerprint = fingerprint;
        PlayerStateSnapshot owner = currentSnapshot?.Players.FirstOrDefault(
            player => player.Id == currentSession.Owner);
        var boardIds = new HashSet<string>((owner == null
                ? Enumerable.Empty<CardSnapshot>()
                : owner.FrontLine.Cards.Concat(owner.EnergyLine.Cards))
            .Select(card => card.InstanceId), StringComparer.Ordinal);
        var energyIds = new HashSet<string>(owner?.EnergyLine.Cards
            .Select(card => card.InstanceId) ?? Enumerable.Empty<string>(),
            StringComparer.Ordinal);
        var frontIds = new HashSet<string>(owner?.FrontLine.Cards
            .Select(card => card.InstanceId) ?? Enumerable.Empty<string>(),
            StringComparer.Ordinal);
        var decoded = new List<RaidCandidate>();
        var invalidRaidTargets = new HashSet<string>(StringComparer.Ordinal);
        foreach (EffectSessionCandidateSnapshot candidate in currentSession.Candidates)
        {
            if (!RaidTriggerChoiceTokenCodec.TryDecode(
                    candidate.DisplayText, out var choice))
                continue;
            bool raid = choice.Choice == RaidTriggerChoice.PerformRaidStay ||
                choice.Choice == RaidTriggerChoice.PerformRaidMoveToFront;
            bool invalid = raid
                ? string.IsNullOrWhiteSpace(choice.TargetInstanceId) ||
                  !boardIds.Contains(choice.TargetInstanceId) ||
                  (choice.Choice == RaidTriggerChoice.PerformRaidMoveToFront &&
                   !energyIds.Contains(choice.TargetInstanceId)) ||
                  (choice.Choice == RaidTriggerChoice.PerformRaidStay &&
                   choice.ReplacementInstanceId != null) ||
                  (choice.ReplacementInstanceId != null &&
                   !frontIds.Contains(choice.ReplacementInstanceId))
                : choice.TargetInstanceId != null ||
                  choice.ReplacementInstanceId != null;
            if (invalid)
            {
                if (raid && !string.IsNullOrWhiteSpace(choice.TargetInstanceId))
                    invalidRaidTargets.Add(choice.TargetInstanceId);
                continue;
            }
            decoded.Add(new RaidCandidate
            {
                Token = candidate.Token,
                Choice = choice.Choice,
                TargetId = choice.TargetInstanceId,
                ReplacementId = choice.ReplacementInstanceId
            });
        }
        RaidCandidate[] unique = decoded.Where(candidate =>
                candidate.TargetId == null ||
                !invalidRaidTargets.Contains(candidate.TargetId))
            .GroupBy(candidate =>
                (candidate.Choice, candidate.TargetId, candidate.ReplacementId))
            .Where(group => group.Count() == 1).Select(group => group.Single()).ToArray();
        var stayTargets = new HashSet<string>(unique.Where(candidate =>
                candidate.Choice == RaidTriggerChoice.PerformRaidStay)
            .Select(candidate => candidate.TargetId), StringComparer.Ordinal);
        raidCandidates = unique.Where(candidate =>
            candidate.Choice != RaidTriggerChoice.PerformRaidMoveToFront ||
            stayTargets.Contains(candidate.TargetId)).ToArray();
        var options = new List<UAEffectOptionSelectionItem>();
        if (raidCandidates.Any(candidate => candidate.TargetId != null))
            options.Add(new UAEffectOptionSelectionItem("raid", "Raid"));
        if (raidCandidates.Any(candidate => candidate.Choice == RaidTriggerChoice.AddToHand))
            options.Add(new UAEffectOptionSelectionItem("hand", "Add to hand"));
        if (raidCandidates.Any(candidate => candidate.Choice == RaidTriggerChoice.SendToSideline))
            options.Add(new UAEffectOptionSelectionItem("sideline",
                "Skip trigger and move to sideline"));
        OpenRaidOptions("Choose Raid trigger effect", options, choice =>
        {
            if (choice == "raid")
                PresentRaidBodies();
            else
                SubmitUniqueRaidCandidate(choice == "hand" ? RaidTriggerChoice.AddToHand
                    : RaidTriggerChoice.SendToSideline, null, null);
        });
    }

    private void PresentRaidBodies()
    {
        OpenRaidCards("Choose Raid base character", ":raid-body", raidCandidates
            .Where(candidate => candidate.TargetId != null)
            .Select(candidate => candidate.TargetId), body =>
        {
            selectedRaidBody = body;
            bool canMove = raidCandidates.Any(candidate => candidate.TargetId == body &&
                candidate.Choice == RaidTriggerChoice.PerformRaidMoveToFront);
            if (!canMove)
            {
                selectedRaidMove = false;
                SubmitUniqueRaidCandidate(RaidTriggerChoice.PerformRaidStay, body, null);
                return;
            }
            var options = new List<UAEffectOptionSelectionItem>();
            if (raidCandidates.Any(candidate => candidate.TargetId == body &&
                candidate.Choice == RaidTriggerChoice.PerformRaidStay))
                options.Add(new UAEffectOptionSelectionItem("stay",
                    "Stay on the energy line"));
            options.Add(new UAEffectOptionSelectionItem("move",
                "Move to the front line"));
            OpenRaidOptions("Choose a position after Raid", options, choice =>
            {
                selectedRaidMove = choice == "move";
                if (selectedRaidMove == false)
                    SubmitUniqueRaidCandidate(RaidTriggerChoice.PerformRaidStay,
                        selectedRaidBody, null);
                else
                    PresentRaidMove();
            }, ":raid-position");
        });
    }

    private void PresentRaidMove()
    {
        if (selectedRaidMove != true || selectedRaidBody == null)
            return;
        RaidCandidate[] moves = raidCandidates.Where(candidate =>
            candidate.TargetId == selectedRaidBody &&
            candidate.Choice == RaidTriggerChoice.PerformRaidMoveToFront).ToArray();
        if (moves.Length == 1 && moves[0].ReplacementId == null)
        {
            SubmitUniqueRaidCandidate(RaidTriggerChoice.PerformRaidMoveToFront,
                selectedRaidBody, null);
            return;
        }
        OpenRaidCards("Choose a front line character for the sideline", ":raid-retire", moves
            .Where(candidate => candidate.ReplacementId != null)
            .Select(candidate => candidate.ReplacementId), replacement =>
                SubmitUniqueRaidCandidate(RaidTriggerChoice.PerformRaidMoveToFront,
                    selectedRaidBody, replacement));
    }

    private void OpenRaidOptions(string title,
        IEnumerable<UAEffectOptionSelectionItem> options, Action<string> selected,
        string operationSuffix = "")
    {
        cardSelectionView.Close();
        var request = new UAEffectOptionSelectionRequest(title, options, false,
            BuildOperationId(currentSession) + operationSuffix);
        string sessionId = currentSession.Id;
        long version = ++raidPresentationVersion;
        optionSelectionView.Open(request, token =>
        {
            if (CanResolveRaidStep(sessionId, version) &&
                request.Options.Any(option => option.Token == token))
                selected(token);
        }, () => { });
        optionSelectionView.SetInteractionEnabled(interactionEnabled);
    }

    private void OpenRaidCards(string title, string operationSuffix, IEnumerable<string> instanceIds,
        Action<string> selected)
    {
        optionSelectionView.Close();
        PlayerStateSnapshot owner = currentSnapshot?.Players.FirstOrDefault(
            player => player.Id == currentSession.Owner);
        CardSnapshot[] board = owner == null ? Array.Empty<CardSnapshot>()
            : owner.FrontLine.Cards.Concat(owner.EnergyLine.Cards).ToArray();
        var request = new UAEffectCardSelectionRequest(currentSession.Id,
            title, 1, 1, false, false, instanceIds.Distinct(StringComparer.Ordinal)
                .Select(id =>
                {
                    CardSnapshot card = board.FirstOrDefault(candidate =>
                        candidate.InstanceId == id);
                    string zoneLabel = card?.Zone == CardZone.FrontLine ? "Front line" :
                        card?.Zone == CardZone.EnergyLine ? "Energy line" : string.Empty;
                    return new UAEffectCardCandidate(id, card?.DefinitionId, zoneLabel);
                }), operationId: BuildOperationId(currentSession) + operationSuffix);
        long version = ++raidPresentationVersion;
        cardSelectionView.Open(request, tokens =>
        {
            if (CanResolveRaidStep(request.SessionId, version) &&
                tokens != null && tokens.Count == 1 &&
                request.Candidates.Any(candidate => candidate.Token == tokens[0]))
                selected(tokens[0]);
        }, () => { });
        cardSelectionView.SetInteractionEnabled(interactionEnabled);
    }

    private bool CanResolveRaidStep(string sessionId, long version) =>
        interactionEnabled && !awaitingRaidSnapshot && UsesRaidTriggerWizard() &&
        currentSession.Id == sessionId && version == raidPresentationVersion;

    private void SubmitUniqueRaidCandidate(RaidTriggerChoice choice,
        string body, string replacement)
    {
        RaidCandidate[] matching = raidCandidates.Where(candidate =>
            candidate.Choice == choice && candidate.TargetId == body &&
            candidate.ReplacementId == replacement).ToArray();
        if (matching.Length != 1)
            return;
        awaitingRaidSnapshot = true;
        cardSelectionView.SetInteractionEnabled(false);
        optionSelectionView.SetInteractionEnabled(false);
        ResolveRaidTrigger(matching[0].Token);
    }

    private void ReconcileCardSelectionView()
    {
        if (!UsesCardSelectionView())
        {
            if (presentedCardFingerprint != null)
                cardSelectionView?.Close();
            presentedCardFingerprint = null;
            presentedCardOperationId = null;
            cardPresentationVersion++;
            awaitingCardSelectionSnapshot = false;
            return;
        }
        string fingerprint = BuildCardPresentationFingerprint(currentSession);
        if (presentedCardFingerprint == fingerprint)
            return;

        presentedCardFingerprint = fingerprint;
        string operationId = BuildOperationId(currentSession);
        if (presentedCardOperationId != operationId)
        {
            presentedCardOperationId = operationId;
            cardPresentationVersion++;
            awaitingCardSelectionSnapshot = false;
        }
        long presentationVersion = cardPresentationVersion;
        EffectSessionCandidateSnapshot[] candidates =
            currentSession.Candidates.ToArray();
        bool invalidTokens = candidates
            .Where(candidate => !string.IsNullOrWhiteSpace(candidate.Token))
            .GroupBy(candidate => candidate.Token,
                StringComparer.Ordinal).Any(group => group.Count() != 1);
        if (invalidTokens)
        {
            Debug.LogError(
                "Effect session contains a duplicate token.");
            awaitingCardSelectionSnapshot = true;
            cardSelectionView?.Close();
            return;
        }

        var request = new UAEffectCardSelectionRequest(
            currentSession.Id, BuildCardTitle(currentSession),
            currentSession.MinimumSelections, currentSession.MaximumSelections,
            currentSession.IsOptional,
            currentSession.ChoiceKind == EffectChoiceKind.OrderCards ||
                currentSession.RuleId ==
                    EffectSessionKind.LifeTriggerOrder.ToString(),
            candidates.Select(candidate =>
                new UAEffectCardCandidate(candidate.Token,
                    candidate.DefinitionId, candidate.DisplayText)),
            BuildCardDescription(currentSession),
            BuildCardConfirmText(currentSession), "Cancel", operationId);
        cardSelectionView?.Open(request,
            tokens => SubmitCardViewSelection(request.SessionId,
                presentationVersion, tokens),
            () => CancelCardViewSelection(request.SessionId,
                presentationVersion));
        cardSelectionView?.SetInteractionEnabled(
            interactionEnabled && !awaitingCardSelectionSnapshot);
    }

    private void ReconcileOptionSelectionView()
    {
        if (!UsesOptionSelectionView())
        {
            if (presentedOptionFingerprint != null)
                optionSelectionView?.Close();
            presentedOptionFingerprint = null;
            presentedOptionOperationId = null;
            optionPresentationVersion++;
            awaitingOptionSelectionSnapshot = false;
            return;
        }

        string fingerprint = BuildOptionPresentationFingerprint(currentSession);
        if (presentedOptionFingerprint == fingerprint)
            return;

        presentedOptionFingerprint = fingerprint;
        string operationId = BuildOperationId(currentSession);
        if (presentedOptionOperationId != operationId)
        {
            presentedOptionOperationId = operationId;
            optionPresentationVersion++;
            awaitingOptionSelectionSnapshot = false;
        }
        long presentationVersion = optionPresentationVersion;
        UAEffectOptionSelectionItem[] options = currentSession.Candidates
            .Select((candidate, index) => new UAEffectOptionSelectionItem(
                candidate.Token,
                BuildOptionDisplayText(currentSession, candidate, index)))
            .ToArray();
        var request = new UAEffectOptionSelectionRequest(
            BuildOptionTitle(currentSession), options,
            currentSession.IsOptional, operationId);
        cardSelectionView?.Close();
        optionSelectionView.Open(request,
            token => SubmitOptionViewSelection(request, presentationVersion,
                token),
            () => CancelOptionViewSelection(request, presentationVersion));
        optionSelectionView.SetInteractionEnabled(
            interactionEnabled && !awaitingOptionSelectionSnapshot);
    }

    internal static string BuildOperationId(EffectSessionSnapshot session) =>
        session == null ? null : string.Join(":", "effect", session.Id,
            session.Step.ToString(), session.StepId ?? string.Empty);

    private static string BuildOptionPresentationFingerprint(
        EffectSessionSnapshot session)
    {
        string candidates = string.Join("\u001e", session.Candidates.Select(
            candidate => string.Join("\u001f", candidate.Token ?? string.Empty,
                candidate.DefinitionId ?? string.Empty,
                candidate.DisplayText ?? string.Empty)));
        return string.Join("\u001d", session.Id ?? string.Empty,
            session.RuleId ?? string.Empty, session.Step.ToString(),
            session.StepId ?? string.Empty, session.IsOptional.ToString(),
            candidates);
    }

    private static string BuildOptionTitle(EffectSessionSnapshot session) =>
        session.RuleId == UAPlayEngine.RaidPositionRuleId
            ? "Choose a position after Raid" :
        session.RuleId == UATriggerEngine.LifeCardSidelineRuleId
            ? "Resolve life card" :
        session.RuleId == UATriggerEngine.LifeTriggerActivationRuleId
            ? "Trigger effect: cancel skips this card" :
        session.RuleId == Eva085OptionRule
            ? "Choose EVA-1-085 effect"
            : "Choose an effect";

    private static bool IsLegacy(EffectSessionSnapshot session) =>
        string.Equals(session?.StepId, "legacy",
            StringComparison.OrdinalIgnoreCase);

    private static string BuildLegacyTitle(string ruleId) => ruleId switch
    {
        nameof(EffectSessionKind.HandLimit) => "Discard to hand limit",
        nameof(EffectSessionKind.LifeDamageSelection) => "Choose life cards",
        nameof(EffectSessionKind.LifeTriggerOrder) => "Trigger Effect",
        nameof(EffectSessionKind.ActiveTriggerTarget) =>
            "Choose an active trigger target",
        nameof(EffectSessionKind.ColorTriggerTarget) =>
            "Choose a color trigger target",
        nameof(EffectSessionKind.SpecialTriggerTarget) =>
            "Choose a special trigger target",
        _ => "Choose cards"
    };

    private static string BuildCardTitle(EffectSessionSnapshot session) =>
        IsLegacy(session) ? BuildLegacyTitle(session.RuleId) :
        session.RuleId == UAPlayEngine.RaidReplacementRuleId
            ? "Choose a Front Line card to replace" :
        session.RuleId == UATriggerEngine.LifeCardChoiceRuleId
            ? "Choose a life card" :
        session.RuleId == EffectSessionKind.LifeTriggerOrder.ToString()
            ? "Trigger Effect" :
        session.RuleId == AttackEndSourceRule ? "Choose an attack end effect" :
        session.StepId == "target" ? "Choose a target" :
        session.StepId == "discard" ? "Discard cards" :
        session.StepId == "outside" ? "Choose cards from the top of the deck" :
        session.StepId == "top" ? "Order cards on top of the deck" :
        session.StepId == "add" ? "Choose a character to add to your hand" :
        session.StepId == "bottom" ? "Order cards on the bottom of the deck" :
        session.StepId == "Order" ? "Order" :
        session.StepId == "Choose" ? "Choose" :
        "Choose cards";

    private static string BuildCardDescription(EffectSessionSnapshot session) =>
        session.RuleId == UATriggerEngine.LifeCardChoiceRuleId
            ? "Choose 1 card to resolve" :
        IsLegacy(session) &&
        session.RuleId == nameof(EffectSessionKind.HandLimit)
            ? $"Choose {session.MaximumSelections} card(s) to move to the sideline" :
        session.StepId == "discard"
            ? $"Choose {session.MaximumSelections} card(s) to move to the sideline" :
        session.StepId == "outside"
            ? $"Choose up to {session.MaximumSelections} card(s) for the sideline" :
        session.StepId == "top" ? "Select cards in top-to-bottom order" :
        session.StepId == "add"
            ? $"Choose up to {session.MaximumSelections} card(s) from the top of the deck" :
        session.StepId == "bottom"
            ? "Select cards in top-to-bottom order on the bottom of the deck" :
        $"Choose {session.MaximumSelections} card(s)";

    private static string BuildCardConfirmText(EffectSessionSnapshot session) =>
        IsLegacy(session) &&
        session.RuleId == nameof(EffectSessionKind.HandLimit) ? "Discard" :
        session.StepId == "discard" ? "Discard" :
        session.StepId == "top" ? "Confirm order" :
        session.StepId == "bottom" ? "Confirm bottom order" :
        "Confirm";

    internal static string BuildPendingEffectStatus(
        EffectSessionSnapshot session)
    {
        if (session == null || session.RuleId ==
            nameof(EffectSessionKind.LifeDamageSelection))
            return string.Empty;
        if (session.RuleId == UATriggerEngine.LifeCardChoiceRuleId)
            return "Choose a life card";
        if (session.RuleId == UATriggerEngine.LifeCardSidelineRuleId ||
            session.RuleId == UATriggerEngine.LifeTriggerActivationRuleId)
            return "Resolve life card";
        if (session.RuleId == nameof(EffectSessionKind.LifeTriggerOrder))
            return "Choose trigger order";
        if (session.RuleId == nameof(EffectSessionKind.RaidTriggerChoice))
            return "Choose a raid trigger effect";
        if (IsLegacy(session))
            return BuildLegacyTitle(session.RuleId);
        return session.StepId switch
        {
            "target" => "Target",
            "discard" => "Discard",
            "outside" => "Choose cards from the top of the deck",
            "top" => "Order cards on top of the deck",
            "add" => "Choose a character to add to your hand",
            "bottom" => "Order cards on the bottom of the deck",
            "Order" => "Order",
            "Choose" => "Choose",
            _ => "Choose cards"
        };
    }

    private void ReconcileAttackEndDialog()
    {
        if (!UsesAttackEndDialog())
        {
            presentedAttackEndFingerprint = null;
            attackEndPresentationVersion++;
            awaitingAttackEndSnapshot = false;
            if (attackEndDialog != null)
                attackEndDialog.Hide();
            return;
        }

        if (!interactionEnabled || awaitingAttackEndSnapshot)
        {
            if (attackEndDialog != null)
                attackEndDialog.Hide();
            return;
        }

        EffectSessionCandidateSnapshot[] candidates = currentSession.Candidates
            .Where(candidate => !string.IsNullOrWhiteSpace(candidate.Token))
            .ToArray();
        if (candidates.Length != 1 || !currentSession.IsOptional)
        {
            if (attackEndDialog != null)
                attackEndDialog.Hide();
            return;
        }

        CloseSelectionViewsForAttackEnd();
        string fingerprint = BuildOptionPresentationFingerprint(currentSession);
        if (presentedAttackEndFingerprint == fingerprint &&
            attackEndDialog != null && attackEndDialog.gameObject.activeSelf)
            return;

        presentedAttackEndFingerprint = fingerprint;
        long presentationVersion = ++attackEndPresentationVersion;
        if (attackEndDialog == null)
        {
            Canvas canvas = GetComponentInParent<Canvas>() ??
                FindFirstObjectByType<Canvas>();
            GraphicRaycaster raycaster = GetComponentsInParent<
                    GraphicRaycaster>(true)
                .FirstOrDefault(IsUsableRaycaster);
            if (raycaster == null)
            {
                raycaster = FindObjectsByType<GraphicRaycaster>(
                        FindObjectsInactive.Exclude,
                        FindObjectsSortMode.None)
                    .Where(IsUsableRaycaster)
                    .OrderByDescending(item => item.GetComponent<Canvas>().isRootCanvas)
                    .FirstOrDefault();
            }
            Transform host = raycaster != null
                ? raycaster.transform
                : canvas != null ? canvas.transform : transform;
            attackEndDialog = UAYesNoConfirmationDialog.Create(host,
                "Attack End Effect Confirmation");
        }

        string sessionId = currentSession.Id;
        string token = candidates[0].Token;
        attackEndDialog.Show(BuildOperationId(currentSession) + ":attack-end",
            "Attack end effect", "Activate this effect?",
            "Yes", "No",
            () => ResolveAttackEndDialog(sessionId, token,
                presentationVersion, true),
            () => ResolveAttackEndDialog(sessionId, token,
                presentationVersion, false));
    }

    private static bool IsUsableRaycaster(GraphicRaycaster raycaster)
    {
        Canvas canvas = raycaster != null
            ? raycaster.GetComponent<Canvas>()
            : null;
        return raycaster != null && raycaster.isActiveAndEnabled &&
            canvas != null && canvas.isActiveAndEnabled;
    }

    private void CloseSelectionViewsForAttackEnd()
    {
        presentedCardFingerprint = null;
        cardPresentationVersion++;
        awaitingCardSelectionSnapshot = false;
        cardSelectionView?.Close();
        presentedOptionFingerprint = null;
        optionPresentationVersion++;
        awaitingOptionSelectionSnapshot = false;
        optionSelectionView?.Close();
    }

    private void ResolveAttackEndDialog(string sessionId, string token,
        long presentationVersion, bool activate)
    {
        if (!interactionEnabled || awaitingAttackEndSnapshot ||
            presentationVersion != attackEndPresentationVersion ||
            currentSession == null || currentSession.Id != sessionId ||
            !UsesAttackEndDialog() || !currentSession.IsOptional ||
            currentSession.Candidates.Count != 1 ||
            currentSession.Candidates[0].Token != token)
            return;

        awaitingAttackEndSnapshot = true;
        if (activate)
            ChooseOption(token);
        else
            CancelOptional();
    }

    private static string BuildOptionDisplayText(
        EffectSessionSnapshot session,
        EffectSessionCandidateSnapshot candidate, int index)
    {
        if (session.RuleId == UAPlayEngine.RaidPositionRuleId)
            return candidate.DisplayText == "stay"
                ? "Stay on the Energy Line" : "Move to the Front Line";
        if (session.RuleId == UATriggerEngine.LifeCardSidelineRuleId)
            return "Confirm";
        if (session.RuleId == UATriggerEngine.LifeTriggerActivationRuleId)
            return "Activate trigger";
        if (session.RuleId == Eva085OptionRule)
        {
            if (candidate.DefinitionId == "buff" ||
                candidate.DisplayText == "buff")
            {
                return "Effect 1: Give another character +1000 BP until " +
                    "end of turn.";
            }
            if (candidate.DefinitionId == "move" ||
                candidate.DisplayText == "move")
            {
                return "Effect 2: Move a character between the front line " +
                    "and energy line.";
            }
        }

        string display = candidate.DisplayText?.Trim();
        if (IsEnglishSentenceCase(display))
            return display;
        if (display == "front" || candidate.DefinitionId == "front" ||
            candidate.Token == "front")
            return "Front line";
        if (display == "energy" || candidate.DefinitionId == "energy" ||
            candidate.Token == "energy")
            return "Energy line";
        return $"Option {index + 1}";
    }

    private static bool IsEnglishSentenceCase(string text)
    {
        if (string.IsNullOrWhiteSpace(text) ||
            text.Any(character => character < ' ' || character > '~' ||
                character == '_' || character == '/'))
            return false;
        int wordCount = 0;
        foreach (string sentence in Regex.Split(text, @"[.!?]+"))
        {
            MatchCollection words = Regex.Matches(sentence, @"\b[A-Za-z]+\b");
            wordCount += words.Count;
            if (words.Count == 0)
                continue;
            if (!char.IsUpper(words[0].Value[0]))
                return false;
            for (int index = 1; index < words.Count; index++)
            {
                string word = words[index].Value;
                if (char.IsUpper(word[0]) &&
                    word.Skip(1).Any(char.IsLower))
                    return false;
            }
        }
        return wordCount > 1;
    }

    private void SubmitOptionViewSelection(
        UAEffectOptionSelectionRequest request, long presentationVersion,
        string token)
    {
        if (!interactionEnabled || awaitingOptionSelectionSnapshot ||
            presentationVersion != optionPresentationVersion ||
            currentSession == null ||
            request.OperationId != BuildOperationId(currentSession) ||
            currentSession.Candidates.All(candidate => candidate.Token != token))
            return;
        awaitingOptionSelectionSnapshot = true;
        optionSelectionView?.SetInteractionEnabled(false);
        ChooseOption(token);
    }

    private void CancelOptionViewSelection(
        UAEffectOptionSelectionRequest request, long presentationVersion)
    {
        if (!interactionEnabled || awaitingOptionSelectionSnapshot ||
            presentationVersion != optionPresentationVersion ||
            currentSession == null || !currentSession.IsOptional ||
            request.OperationId != BuildOperationId(currentSession))
            return;
        awaitingOptionSelectionSnapshot = true;
        optionSelectionView?.SetInteractionEnabled(false);
        CancelOptional();
    }

    private static string BuildCardPresentationFingerprint(
        EffectSessionSnapshot session)
    {
        string candidates = string.Join("\u001e", session.Candidates.Select(
            candidate => string.Join("\u001f", candidate.Token ?? string.Empty,
                candidate.DefinitionId ?? string.Empty,
                candidate.DisplayText ?? string.Empty)));
        return string.Join("\u001d", session.Id ?? string.Empty,
            session.Step.ToString(), session.StepId ?? string.Empty,
            session.ChoiceKind.ToString(), session.MinimumSelections.ToString(),
            session.MaximumSelections.ToString(), session.IsOptional.ToString(),
            candidates);
    }

    private void SubmitCardViewSelection(string sessionId,
        long presentationVersion, IReadOnlyList<string> tokens)
    {
        if (!interactionEnabled || awaitingCardSelectionSnapshot ||
            presentationVersion != cardPresentationVersion ||
            currentSession == null || currentSession.Id != sessionId)
            return;
        string[] selected = (tokens ?? Array.Empty<string>())
            .Where(token => !string.IsNullOrWhiteSpace(token))
            .Distinct(StringComparer.Ordinal).ToArray();
        if (selected.Length < currentSession.MinimumSelections ||
            selected.Length > currentSession.MaximumSelections ||
            selected.Any(token => currentSession.Candidates.All(candidate =>
                candidate.Token != token)))
            return;
        awaitingCardSelectionSnapshot = true;
        confirmedReturnToDeckSessionId =
            currentSession.ChoiceKind == EffectChoiceKind.OrderCards
                ? currentSession.Id
                : null;
        cardSelectionView?.SetInteractionEnabled(false);
        DispatchSelection(selected);
    }

    private void CancelCardViewSelection(string sessionId,
        long presentationVersion)
    {
        if (!interactionEnabled || awaitingCardSelectionSnapshot ||
            presentationVersion != cardPresentationVersion ||
            currentSession == null || currentSession.Id != sessionId ||
            !currentSession.IsOptional)
            return;
        awaitingCardSelectionSnapshot = true;
        confirmedReturnToDeckSessionId = null;
        cardSelectionView?.SetInteractionEnabled(false);
        if (currentSession.RuleId ==
            EffectSessionKind.LifeTriggerOrder.ToString())
        {
            OrderLifeTriggers(Array.Empty<string>());
            return;
        }
        CancelOptional();
    }

    private void WireButtons()
    {
        if (wiredSubmitButton != submitButton)
        {
            if (wiredSubmitButton != null)
                wiredSubmitButton.onClick.RemoveListener(SubmitSelection);
            wiredSubmitButton = submitButton;
            if (wiredSubmitButton != null)
                wiredSubmitButton.onClick.AddListener(SubmitSelection);
        }
        if (wiredCancelButton != cancelButton)
        {
            if (wiredCancelButton != null)
                wiredCancelButton.onClick.RemoveListener(CancelOptional);
            wiredCancelButton = cancelButton;
            if (wiredCancelButton != null)
                wiredCancelButton.onClick.AddListener(CancelOptional);
        }
    }

    private void UpdateButtonState()
    {
        if (!UsesInlineSelectionView())
            return;
        inlineCollapsiblePanel?.UpdateStatus(BuildPendingEffectStatus(currentSession),
            $"{selectedTokens.Count}/{currentSession.MaximumSelections}");
        if (submitButton != null)
            submitButton.interactable = interactionEnabled &&
                CanSubmitSelection();
        if (cancelButton != null)
            cancelButton.interactable = interactionEnabled &&
                currentSession != null &&
                currentSession.IsOptional;
    }

    private void SetText(string value)
    {
        if (sessionSummaryText == null)
            return;
        System.Reflection.PropertyInfo property = sessionSummaryText.GetType()
            .GetProperty("text");
        if (property != null && property.CanWrite &&
            property.PropertyType == typeof(string))
            property.SetValue(sessionSummaryText, value);
    }
}
