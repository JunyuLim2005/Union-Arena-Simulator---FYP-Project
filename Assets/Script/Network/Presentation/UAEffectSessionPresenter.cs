using FYP.UA.MatchCore;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public sealed class UAEffectSessionPresenter : MonoBehaviour
{
    private const string Eva085OptionRule = "eva.085.on-play.option";
    private const string AttackEndActivationRule =
        "system.attack-end.activation";
    private const string AttackEndSourceRule = "system.attack-end.source";

    [SerializeField] private GameObject sessionRoot;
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
    private long cardPresentationVersion;
    private long optionPresentationVersion;
    private bool awaitingCardSelectionSnapshot;
    private bool awaitingOptionSelectionSnapshot;
    private UAYesNoConfirmationDialog attackEndDialog;
    private string presentedAttackEndFingerprint;
    private long attackEndPresentationVersion;
    private bool awaitingAttackEndSnapshot;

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
        attackEndDialog?.Hide();
    }

    private void OnEnable()
    {
        ReconcileAttackEndDialog();
    }

    private void OnDestroy()
    {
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
        PlayerId localPlayer)
    {
        currentSession = session != null && session.Owner == localPlayer
            ? session
            : null;
        selectedTokens.Clear();
        if (sessionRoot != null)
            sessionRoot.SetActive(currentSession != null &&
                !UsesOptionSelectionView() && !UsesAttackEndDialog());
        ReconcileCandidates();
        WireButtons();
        UpdateButtonState();
        SetText(currentSession == null
            ? string.Empty
            : $"{currentSession.StepId} " +
              $"({currentSession.MinimumSelections}-" +
              $"{currentSession.MaximumSelections})");
        ReconcileCardSelectionView();
        ReconcileOptionSelectionView();
        ReconcileAttackEndDialog();
    }

    internal void ResetForNewMatch()
    {
        currentSession = null;
        selectedTokens.Clear();
        presentedCardFingerprint = null;
        presentedOptionFingerprint = null;
        cardPresentationVersion++;
        optionPresentationVersion++;
        awaitingCardSelectionSnapshot = false;
        awaitingOptionSelectionSnapshot = false;
        presentedAttackEndFingerprint = null;
        attackEndPresentationVersion++;
        awaitingAttackEndSnapshot = false;
        cardSelectionView?.Close();
        optionSelectionView?.Close();
        attackEndDialog?.Hide();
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
            enabled && !awaitingCardSelectionSnapshot);
        optionSelectionView?.SetInteractionEnabled(
            enabled && !awaitingOptionSelectionSnapshot);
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
            UsesCardSelectionView() || UsesOptionSelectionView() ||
            UsesAttackEndDialog()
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

    private bool UsesCardSelectionView() => currentSession != null &&
        !UsesAttackEndDialog() &&
        currentSession.RuleId !=
            EffectSessionKind.RaidTriggerChoice.ToString() &&
        currentSession.ChoiceKind != EffectChoiceKind.Option;

    private bool UsesOptionSelectionView() => currentSession != null &&
        !UsesAttackEndDialog() &&
        currentSession.ChoiceKind == EffectChoiceKind.Option &&
        currentSession.RuleId == Eva085OptionRule &&
        optionSelectionView != null;

    private bool UsesAttackEndDialog() => currentSession != null &&
        currentSession.RuleId == AttackEndActivationRule;

    private void ReconcileCardSelectionView()
    {
        if (!UsesCardSelectionView())
        {
            if (presentedCardFingerprint != null)
                cardSelectionView?.Close();
            presentedCardFingerprint = null;
            cardPresentationVersion++;
            awaitingCardSelectionSnapshot = false;
            return;
        }
        string fingerprint = BuildCardPresentationFingerprint(currentSession);
        if (presentedCardFingerprint == fingerprint)
            return;

        presentedCardFingerprint = fingerprint;
        long presentationVersion = ++cardPresentationVersion;
        awaitingCardSelectionSnapshot = false;
        EffectSessionCandidateSnapshot[] candidates =
            currentSession.Candidates.ToArray();
        bool invalidTokens = candidates.Any(candidate =>
                string.IsNullOrWhiteSpace(candidate.Token)) ||
            candidates.GroupBy(candidate => candidate.Token,
                StringComparer.Ordinal).Any(group => group.Count() != 1);
        if (invalidTokens)
        {
            Debug.LogError(
                "Effect session contains an empty or duplicate token.");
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
                    candidate.DefinitionId, candidate.DisplayText)));
        cardSelectionView?.Open(request,
            tokens => SubmitCardViewSelection(request.SessionId,
                presentationVersion, tokens),
            () => CancelCardViewSelection(request.SessionId,
                presentationVersion));
        cardSelectionView?.SetInteractionEnabled(interactionEnabled);
    }

    private void ReconcileOptionSelectionView()
    {
        if (!UsesOptionSelectionView())
        {
            if (presentedOptionFingerprint != null)
                optionSelectionView?.Close();
            presentedOptionFingerprint = null;
            optionPresentationVersion++;
            awaitingOptionSelectionSnapshot = false;
            return;
        }

        string fingerprint = BuildOptionPresentationFingerprint(currentSession);
        if (presentedOptionFingerprint == fingerprint)
            return;

        presentedOptionFingerprint = fingerprint;
        long presentationVersion = ++optionPresentationVersion;
        awaitingOptionSelectionSnapshot = false;
        UAEffectOptionSelectionItem[] options = currentSession.Candidates
            .Select((candidate, index) => new UAEffectOptionSelectionItem(
                candidate.Token,
                BuildOptionDisplayText(currentSession, candidate, index)))
            .ToArray();
        var request = new UAEffectOptionSelectionRequest(
            BuildOptionTitle(currentSession), options,
            currentSession.IsOptional);
        optionSelectionView.Open(request,
            token => SubmitOptionViewSelection(request, presentationVersion,
                token),
            () => CancelOptionViewSelection(request, presentationVersion));
        optionSelectionView.SetInteractionEnabled(interactionEnabled);
    }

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
        session.RuleId == Eva085OptionRule
            ? "Choose EVA-1-085 Effect"
            : "Choose Effect";

    private static string BuildCardTitle(EffectSessionSnapshot session) =>
        session.RuleId == AttackEndSourceRule
            ? "Choose an Attack End Effect"
            : session.StepId;

    private void ReconcileAttackEndDialog()
    {
        if (!UsesAttackEndDialog())
        {
            presentedAttackEndFingerprint = null;
            attackEndPresentationVersion++;
            awaitingAttackEndSnapshot = false;
            attackEndDialog?.Hide();
            return;
        }

        if (!interactionEnabled || awaitingAttackEndSnapshot)
        {
            attackEndDialog?.Hide();
            return;
        }

        EffectSessionCandidateSnapshot[] candidates = currentSession.Candidates
            .Where(candidate => !string.IsNullOrWhiteSpace(candidate.Token))
            .ToArray();
        if (candidates.Length != 1 || !currentSession.IsOptional)
        {
            attackEndDialog?.Hide();
            return;
        }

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
            Transform host = canvas != null ? canvas.transform : transform;
            attackEndDialog = UAYesNoConfirmationDialog.Create(host,
                "Attack End Effect Confirmation");
        }

        string sessionId = currentSession.Id;
        string token = candidates[0].Token;
        attackEndDialog.Show("Attack End Effect", "Activate this effect?",
            "Yes", "No",
            () => ResolveAttackEndDialog(sessionId, token,
                presentationVersion, true),
            () => ResolveAttackEndDialog(sessionId, token,
                presentationVersion, false));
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
                return "Effect 2: Move a character between the Front Line " +
                    "and Energy Line.";
            }
        }

        string text = string.IsNullOrWhiteSpace(candidate.DisplayText)
            ? candidate.DefinitionId
            : candidate.DisplayText;
        return string.IsNullOrWhiteSpace(text)
            ? $"Effect {index + 1}"
            : text;
    }

    private void SubmitOptionViewSelection(
        UAEffectOptionSelectionRequest request, long presentationVersion,
        string token)
    {
        if (!interactionEnabled || awaitingOptionSelectionSnapshot ||
            presentationVersion != optionPresentationVersion ||
            currentSession == null ||
            request.Options.All(option => option.Token != token))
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
            currentSession == null || !request.AllowCancel)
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
