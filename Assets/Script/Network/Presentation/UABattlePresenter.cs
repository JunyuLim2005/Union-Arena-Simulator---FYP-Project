using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FYP.CardContent;
using FYP.UA.MatchCore;
using FYP.UA.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public interface IUACardDefinitionArtResolver
{
    string Resolve(string definitionId);
}

public interface IUAPhaseSelectionLifecycle
{
    void ResetForLifecycle();
}

internal sealed class UAReturnToDeckEventBatch
{
    internal long EventRevision { get; }
    internal IReadOnlyList<UAReturnToDeckEventItem> Items { get; }

    internal UAReturnToDeckEventBatch(long eventRevision,
        IReadOnlyList<UAReturnToDeckEventItem> items)
    {
        EventRevision = eventRevision;
        Items = items ?? Array.Empty<UAReturnToDeckEventItem>();
    }
}

public sealed class UABattlePresenter : MonoBehaviour
{
    [Header("Authoritative Source")]
    [SerializeField] private int localPlayerSeat;
    [SerializeField] private UAInputCommandAdapter inputAdapter;
    [SerializeField] private UAEffectSessionPresenter effectSessionPresenter;
    [SerializeField] private GameObject cardPrefab;
    [SerializeField] private MonoBehaviour definitionArtResolverProvider;
    [SerializeField] private MonoBehaviour cardDetailPresenterProvider;
    [SerializeField] private MonoBehaviour readOnlyInspectorProvider;

    [Header("Local Zones")]
    [SerializeField] private Transform playerHand;
    [SerializeField] private Transform playerLife;
    [SerializeField] private Transform playerRevealedLife;
    [SerializeField] private Transform playerFrontLine;
    [SerializeField] private Transform playerEnergyLine;
    [SerializeField] private Transform playerDeck;
    [SerializeField] private Transform playerOutside;
    [SerializeField] private Transform playerRemoved;

    [Header("Opponent Zones")]
    [SerializeField] private Transform opponentHand;
    [SerializeField] private Transform opponentLife;
    [SerializeField] private Transform opponentRevealedLife;
    [SerializeField] private Transform opponentFrontLine;
    [SerializeField] private Transform opponentEnergyLine;
    [SerializeField] private Transform opponentDeck;
    [SerializeField] private Transform opponentOutside;
    [SerializeField] private Transform opponentRemoved;

    [Header("Authoritative Status")]
    [SerializeField] private UnityEngine.Object localActionPointsText;
    [SerializeField] private UnityEngine.Object localEnergyText;
    [SerializeField] private UnityEngine.Object opponentActionPointsText;
    [SerializeField] private UnityEngine.Object matchStatusText;
    [SerializeField] private UnityEngine.Object eventLogText;
    [SerializeField] private Button passBlockButton;
    [SerializeField] private Button apDrawCardButton;
    [SerializeField] private UAMatchResultDialog matchResultDialog;

    [Header("Authoritative Public Zones")]
    [SerializeField] private bool showPublicZonePreviews = true;
    [SerializeField] private MonoBehaviour localZonePanelProvider;
    [SerializeField] private MonoBehaviour opponentZonePanelProvider;

    private readonly Dictionary<string, GameObject> visuals = new();
    private readonly Dictionary<string, string> identityCache = new();
    private readonly Dictionary<string, string> artCache = new();
    private readonly Dictionary<Image, string> boundArtAddresses = new();
    private readonly Dictionary<Image, UACombatPreparedSequence> entryFaceOwners = new();
    private readonly Dictionary<CanvasGroup, UACombatPreparedSequence>
        retirementVisualOwners = new();
    private readonly Dictionary<CanvasGroup, UACombatPreparedSequence>
        returnToDeckVisualOwners = new();
    private readonly Dictionary<long, UAReturnToDeckEventBatch>
        returnToDeckEvents = new();
    private readonly HashSet<string> desiredVisualKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<GameObject, RectTransformGeometry>
        normalRectTransformGeometries = new();
    private readonly HashSet<GameObject> previewVisuals = new();
    private readonly List<string> acceptedEventLines = new();
    private readonly Dictionary<long, int> pendingPlayCardSounds = new();
    private long snapshotRevision = -1;
    private long eventRevision = -1;
    private int eventIndex = -1;
    private long declaredBlockEventRevision = -1;
    private long characterPlayedEventRevision = -1;
    private long raidPerformedEventRevision = -1;
    private string declaredBlockerInstanceId;
    private string currentMatchId;
    private PlayerSnapshot latestAcceptedSnapshot;
    private bool recoveryInProgress;
    private bool legacyVisualsRetired;
    private bool canPassBlock;
    private Button wiredPassBlockButton;
    private UAInputCommandAdapter wiredInputAdapter;
    private UAFieldCardActionMenu fieldActionMenu;
    private IUAReadOnlyCardInspector readOnlyInspector;
    private UACollapsiblePanel collapsedPanel;
    private bool inputWasEnabledBeforeCollapse;
    private bool restoreInputAfterInspection;
    private UAYesNoConfirmationDialog blockDecisionDialog;
    private UAYesNoConfirmationDialog extraDrawDialog;
    private GameObject mulliganDialog;
    private UAOpeningDuelPanel openingDuelPanel;
    private Button mulliganRedrawButton;
    private Button mulliganKeepButton;
    private UACollapsiblePanel mulliganCollapsiblePanel;
    private UACombatAnimationController combatAnimation;
    private UABattleAudioController battleAudio;
    private UACombatPreparedSequence deferredTriggerSequence;
    private UACombatPreparedSequence deferredDrawSequence;
    private UACombatPreparedSequence deferredEntrySequence;
    private readonly Dictionary<long, List<UACombatAnimationCue>> pendingCardPresentations = new();
    private UACombatPreparedSequence deferredBlockSequence;
    private UACombatPreparedSequence deferredRetirementSequence;
    private UACombatPreparedSequence deferredReturnToDeckSequence;
    private readonly Dictionary<UACombatPreparedSequence, int> retirementCueProgress = new();
    private readonly Dictionary<Transform, (GameObject Visual, UACombatPreparedSequence Owner,
        string Key, PlayerId Player)>
        retirementCuePreviews = new();
    private bool restoreAnimationPanelsOnEnable;
    private bool animationInteractionDeferred;
    private Func<Task> returnToLobby;

    [NonSerialized] internal IUACardDefinitionArtResolver
        definitionArtResolver;
    [NonSerialized] internal IUACardDetailPresenter cardDetailPresenter;
    [NonSerialized] internal IUAAuthoritativeZonePanelView localZonePanel;
    [NonSerialized] internal IUAAuthoritativeZonePanelView opponentZonePanel;

    public bool IsReadOnlyInspectionMode => collapsedPanel != null &&
        collapsedPanel.IsOpen && collapsedPanel.IsCollapsed;

    public bool AllowsInteraction => isActiveAndEnabled &&
        !recoveryInProgress && !animationInteractionDeferred &&
        !IsReadOnlyInspectionMode &&
        (latestAcceptedSnapshot == null ||
         latestAcceptedSnapshot.Outcome == MatchOutcome.InProgress);

    public bool AllowsTutorialInteraction => AllowsInteraction &&
        !HasDeferredAnimations() && (combatAnimation == null || !combatAnimation.IsPlaying);

    public bool IsTutorialPresentationReady => isActiveAndEnabled &&
        !recoveryInProgress && !animationInteractionDeferred &&
        !HasDeferredAnimations() && (combatAnimation == null || !combatAnimation.IsPlaying);

    public bool TryGetCardRect(string presentationKey, out RectTransform rect)
    {
        rect = null;
        if (string.IsNullOrWhiteSpace(presentationKey) ||
            !visuals.TryGetValue(presentationKey, out GameObject visual) ||
            visual == null)
            return false;
        rect = visual.transform as RectTransform;
        return rect != null;
    }

    private void Awake()
    {
        combatAnimation = GetComponent<UACombatAnimationController>() ??
            gameObject.AddComponent<UACombatAnimationController>();
        battleAudio = GetComponent<UABattleAudioController>() ??
            gameObject.AddComponent<UABattleAudioController>();
        ConfigureCombatAnimation();
        if (definitionArtResolverProvider != null)
            definitionArtResolver =
                definitionArtResolverProvider as IUACardDefinitionArtResolver;
        if (cardDetailPresenterProvider != null)
            cardDetailPresenter =
                cardDetailPresenterProvider as IUACardDetailPresenter;
        readOnlyInspector = readOnlyInspectorProvider as
            IUAReadOnlyCardInspector;
        if (localZonePanelProvider != null)
            localZonePanel =
                localZonePanelProvider as IUAAuthoritativeZonePanelView;
        if (opponentZonePanelProvider != null)
            opponentZonePanel =
                opponentZonePanelProvider as IUAAuthoritativeZonePanelView;
        HideEventLog();
        UpdateAttackPresentation(snapshot: null);
        if (apDrawCardButton != null)
            apDrawCardButton.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        pendingCardPresentations.Clear();
        if (openingDuelPanel != null)
        {
            if (Application.isPlaying) Destroy(openingDuelPanel); else DestroyImmediate(openingDuelPanel);
        }
        if (matchResultDialog != null)
            matchResultDialog.HideForLifecycle();
        returnToLobby = null;
        UnsubscribePanelEvents();
        ClearReadOnlyInspection();
        ClearDeferredReturnToDeck();
        ClearDeferredRetirement();
        characterPlayedEventRevision = -1;
        raidPerformedEventRevision = -1;
        deferredEntrySequence = null;
        deferredDrawSequence = null;
        deferredTriggerSequence = null;
        deferredBlockSequence = null;
        RestoreAllEntryFaces();
        combatAnimation?.CancelAll();
        if (fieldActionMenu != null) fieldActionMenu.Hide();
        if (wiredPassBlockButton != null)
            wiredPassBlockButton.onClick.RemoveListener(HandlePassBlock);
        if (wiredInputAdapter != null)
        {
            wiredInputAdapter.CardClicked -= HandleCardClicked;
            wiredInputAdapter.AttackIntentStateChanged -=
                HandleAttackIntentStateChanged;
        }
        DestroyBlockDecisionDialog();
        DestroyExtraDrawDialog();
        HideMulliganDialog();
        if (mulliganDialog != null)
        {
            if (Application.isPlaying)
                Destroy(mulliganDialog);
            else
                DestroyImmediate(mulliganDialog);
        }
    }

    private void OnDisable()
    {
        pendingCardPresentations.Clear();
        openingDuelPanel?.Hide();
        if (openingDuelPanel != null) openingDuelPanel.enabled = false;
        if (matchResultDialog != null)
            matchResultDialog.HideForLifecycle();
        bool restoreInputOnEnable = inputWasEnabledBeforeCollapse ||
            restoreInputAfterInspection;
        UnsubscribePanelEvents();
        ClearReadOnlyInspection();
        restoreAnimationPanelsOnEnable |= deferredEntrySequence != null ||
            deferredDrawSequence != null ||
            deferredBlockSequence != null || deferredRetirementSequence != null ||
            deferredReturnToDeckSequence != null;
        ClearDeferredReturnToDeck();
        ClearDeferredRetirement();
        characterPlayedEventRevision = -1;
        raidPerformedEventRevision = -1;
        deferredEntrySequence = null;
        deferredDrawSequence = null;
        deferredTriggerSequence = null;
        deferredBlockSequence = null;
        RestoreAllEntryFaces();
        combatAnimation?.CancelAll();
        if (fieldActionMenu != null) fieldActionMenu.Hide();
        effectSessionPresenter?.ApplySnapshot(null, new PlayerId(localPlayerSeat));
        ResetConfirmationPanelsForLifecycle();
        restoreInputAfterInspection = restoreInputOnEnable;
    }

    private void OnEnable()
    {
        UACollapsiblePanel.GlobalCollapseStateChanged +=
            HandlePanelCollapseStateChanged;
        UACollapsiblePanel.GlobalExpandRequested +=
            HandlePanelExpandRequested;
        UACollapsiblePanel.GlobalOperationBegan +=
            HandlePanelOperationBegan;
        HideEventLog();
        if (!recoveryInProgress && latestAcceptedSnapshot != null)
        {
            if (restoreAnimationPanelsOnEnable ||
                latestAcceptedSnapshot.PendingTriggerCheck != null &&
                latestAcceptedSnapshot.PendingEffectSession != null)
                PresentLatestPanelsAfterAnimations();
            else
                UpdateExtraDrawDialog(latestAcceptedSnapshot);
            UpdateMulliganDialog(latestAcceptedSnapshot, false);
            restoreAnimationPanelsOnEnable = false;
            RefreshPresentation();
        }
    }

    private void UnsubscribePanelEvents()
    {
        UACollapsiblePanel.GlobalCollapseStateChanged -=
            HandlePanelCollapseStateChanged;
        UACollapsiblePanel.GlobalExpandRequested -=
            HandlePanelExpandRequested;
        UACollapsiblePanel.GlobalOperationBegan -=
            HandlePanelOperationBegan;
    }

    private bool Owns(UACollapsiblePanel panel)
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        return panel != null && canvas != null &&
            panel.GetComponentInParent<Canvas>() == canvas;
    }

    private void HandlePanelCollapseStateChanged(UACollapsiblePanel panel,
        bool collapsed)
    {
        if (!Owns(panel))
            return;
        if (collapsed)
        {
            readOnlyInspector = readOnlyInspectorProvider as
                IUAReadOnlyCardInspector;
            collapsedPanel = panel;
            inputWasEnabledBeforeCollapse = inputAdapter?.InputEnabled == true;
            fieldActionMenu?.Hide();
            inputAdapter?.SetInputEnabled(false);
            RefreshPresentation();
        }
        else if (collapsedPanel == panel)
        {
            readOnlyInspector?.Close();
            collapsedPanel = null;
            restoreInputAfterInspection = inputWasEnabledBeforeCollapse;
            inputWasEnabledBeforeCollapse = false;
            RefreshPresentation();
        }
    }

    private void HandlePanelExpandRequested(UACollapsiblePanel panel)
    {
        if (Owns(panel) && collapsedPanel == panel)
            readOnlyInspector?.Close();
    }

    private void HandlePanelOperationBegan(UACollapsiblePanel panel)
    {
        if (!Owns(panel))
            return;
        if (collapsedPanel != null && collapsedPanel != panel)
        {
            bool restore = inputWasEnabledBeforeCollapse;
            ClearReadOnlyInspection();
            restoreInputAfterInspection = restore;
            RefreshPresentation();
        }
        else
        {
            readOnlyInspector?.Close();
            fieldActionMenu?.Hide();
        }
    }

    private void ClearReadOnlyInspection()
    {
        readOnlyInspector?.Close();
        if (fieldActionMenu != null) fieldActionMenu.Hide();
        UACollapsiblePanel oldPanel = collapsedPanel;
        collapsedPanel = null;
        inputWasEnabledBeforeCollapse = false;
        restoreInputAfterInspection = false;
        oldPanel?.ResetForLifecycle();
    }

    private void LateUpdate()
    {
        if (!animationInteractionDeferred || !HasDeferredAnimations())
            return;
        if (inputAdapter?.InputEnabled == true)
            inputAdapter.SetInputEnabled(false);
        if (effectSessionPresenter?.InteractionEnabled == true)
            effectSessionPresenter.SetInteractionEnabled(false);
    }

    private void DestroyExtraDrawDialog()
    {
        if (extraDrawDialog == null)
            return;

        extraDrawDialog.Hide();
        GameObject ownedDialog = extraDrawDialog.gameObject;
        extraDrawDialog = null;
        if (Application.isPlaying)
            Destroy(ownedDialog);
        else
            DestroyImmediate(ownedDialog);
    }

    private void DestroyBlockDecisionDialog()
    {
        if (blockDecisionDialog == null)
            return;

        blockDecisionDialog.Hide();
        GameObject ownedDialog = blockDecisionDialog.gameObject;
        blockDecisionDialog = null;
        if (Application.isPlaying)
            Destroy(ownedDialog);
        else
            DestroyImmediate(ownedDialog);
    }

    private void HideBlockDecisionDialog()
    {
        if (blockDecisionDialog != null)
            blockDecisionDialog.Hide();
    }

    private void ResetConfirmationPanelsForLifecycle()
    {
        Canvas canvas = CanvasOf(matchStatusText) ??
            CanvasOf(eventLogText) ?? GetComponentInParent<Canvas>();
        if (canvas != null)
            foreach (IUAPhaseSelectionLifecycle section in canvas
                         .GetComponentsInChildren<MonoBehaviour>(true)
                         .OfType<IUAPhaseSelectionLifecycle>())
                section.ResetForLifecycle();
        if (extraDrawDialog != null)
        {
            extraDrawDialog.CollapsiblePanel?.ResetForLifecycle();
            extraDrawDialog.Hide();
        }
        if (blockDecisionDialog != null)
        {
            blockDecisionDialog.CollapsiblePanel?.ResetForLifecycle();
            blockDecisionDialog.Hide();
        }
        if (mulliganCollapsiblePanel != null)
            mulliganCollapsiblePanel.ResetForLifecycle();
        HideMulliganDialog();
    }

    public void ApplySnapshot(PlayerSnapshot snapshot)
    {
        ApplySnapshot(snapshot, false);
    }

    public void ConfigureLocalPlayer(PlayerId player)
    {
        localPlayerSeat = player.Value;
        ConfigureCombatAnimation();
    }

    public void ConfigureReturnToLobby(Func<Task> action) =>
        returnToLobby = action;

    public void BeginRecovery()
    {
        pendingCardPresentations.Clear();
        ClearReadOnlyInspection();
        recoveryInProgress = true;
        animationInteractionDeferred = false;
        ClearDeferredReturnToDeck();
        ClearDeferredRetirement();
        characterPlayedEventRevision = -1;
        raidPerformedEventRevision = -1;
        deferredEntrySequence = null;
        deferredDrawSequence = null;
        deferredTriggerSequence = null;
        deferredBlockSequence = null;
        RestoreAllEntryFaces();
        combatAnimation?.CancelAll();
        ClearActionableOutlines();
        fieldActionMenu?.Hide();
        ResetConfirmationPanelsForLifecycle();
        inputAdapter?.SetInputEnabled(false);
        effectSessionPresenter?.SetInteractionEnabled(false);
        UpdateZonePanels(latestAcceptedSnapshot);
    }

    public void ShowConnectionStatus(string status)
    {
        SetText(matchStatusText, status ?? string.Empty);
    }

    public void ApplyRecoverySnapshot(PlayerSnapshot snapshot)
    {
        ApplySnapshot(snapshot, true);
    }

    private void ApplySnapshot(PlayerSnapshot snapshot, bool recovery)
    {
        if (snapshot == null)
            throw new ArgumentNullException(nameof(snapshot));
        if (recovery)
        {
            ClearReadOnlyInspection();
            ResetConfirmationPanelsForLifecycle();
            pendingPlayCardSounds.Clear();
            pendingCardPresentations.Clear();
            battleAudio?.ResetPresentation();
            animationInteractionDeferred = false;
            ClearDeferredReturnToDeck();
            ClearDeferredRetirement();
            declaredBlockEventRevision = -1;
            declaredBlockerInstanceId = null;
            characterPlayedEventRevision = -1;
            raidPerformedEventRevision = -1;
            deferredEntrySequence = null;
            deferredDrawSequence = null;
            deferredTriggerSequence = null;
            deferredBlockSequence = null;
            RestoreAllEntryFaces();
            combatAnimation?.CancelAll();
        }
        if (currentMatchId != null &&
            !string.Equals(currentMatchId, snapshot.MatchId,
                StringComparison.Ordinal))
            ResetForNewMatch();
        currentMatchId = snapshot.MatchId;
        if (!recovery && snapshot.Revision <= snapshotRevision ||
            recovery && snapshot.Revision < snapshotRevision)
            return;
        bool terminal = IsTerminal(snapshot);
        if (terminal)
            LockTerminalInteraction();
        bool canPrepareReturnToDeck = !recovery && !recoveryInProgress &&
            isActiveAndEnabled;
        if (!isActiveAndEnabled)
            restoreAnimationPanelsOnEnable = true;
        UACombatPreparedSequence preparedAnimation = null;
        UACombatPreparedSequence preparedRetirement = null;
        UACombatPreparedSequence preparedReturnToDeck = null;
        IReadOnlyList<UAReturnToDeckSelectionVisual> returnSelectionVisuals =
            canPrepareReturnToDeck
                ? effectSessionPresenter?.CaptureReturnToDeckSelectionVisuals() ??
                  Array.Empty<UAReturnToDeckSelectionVisual>()
                : Array.Empty<UAReturnToDeckSelectionVisual>();
        var returnSelectionByKey = returnSelectionVisuals
            .Where(item => item.Visual != null &&
                !string.IsNullOrWhiteSpace(item.PresentationKey))
            .GroupBy(item => item.PresentationKey, StringComparer.Ordinal)
            .ToDictionary(group => group.Key,
                group => group.First().Visual, StringComparer.Ordinal);
        returnToDeckEvents.TryGetValue(snapshot.Revision,
            out UAReturnToDeckEventBatch returnBatch);
        if (canPrepareReturnToDeck && latestAcceptedSnapshot != null &&
            returnBatch?.EventRevision == snapshot.Revision &&
            returnBatch.Items.Count > 0)
        {
            ConfigureCombatAnimation();
            IReadOnlyList<UACombatAnimationCue> returnCues = returnBatch.Items
                .GroupBy(item => item.OwnerSeat)
                .OrderBy(group => group.Key)
                .SelectMany(group => UAReturnToDeckAnimationPlanner.Build(
                    latestAcceptedSnapshot, snapshot,
                    new PlayerId(localPlayerSeat), returnBatch.EventRevision,
                    recovery, group.ToArray(), returnSelectionVisuals))
                .ToArray();
            preparedReturnToDeck = combatAnimation?.Prepare(returnCues,
                key => returnSelectionByKey.TryGetValue(key,
                    out GameObject selectionVisual)
                    ? selectionVisual : ResolveCombatVisual(key));
        }
        foreach (long revision in returnToDeckEvents.Keys
                     .Where(value => value <= snapshot.Revision).ToArray())
            returnToDeckEvents.Remove(revision);
        IReadOnlyList<UACombatAnimationCue> drawCues =
            Array.Empty<UACombatAnimationCue>();
        pendingCardPresentations.TryGetValue(snapshot.Revision, out List<UACombatAnimationCue> cardPresentations);
        UACombatAnimationCue[] cardCues = !recovery && latestAcceptedSnapshot != null &&
            isActiveAndEnabled && !recoveryInProgress && cardPresentations != null
                ? cardPresentations.ToArray() : Array.Empty<UACombatAnimationCue>();
        foreach (long revision in pendingCardPresentations.Keys.Where(value => value <= snapshot.Revision).ToArray())
            pendingCardPresentations.Remove(revision);
        IReadOnlyList<UACombatAnimationCue> entryCues = !recovery &&
            latestAcceptedSnapshot != null && isActiveAndEnabled &&
            !recoveryInProgress
                ? UAEntryAnimationPlanner.Build(latestAcceptedSnapshot,
                    snapshot, new PlayerId(localPlayerSeat),
                    characterPlayedEventRevision, raidPerformedEventRevision)
                : Array.Empty<UACombatAnimationCue>();
        if (!recovery && !recoveryInProgress && latestAcceptedSnapshot != null)
        {
            ConfigureCombatAnimation();
            IReadOnlyList<UACombatAnimationCue> animationCues =
                UACombatAnimationPlanner.Build(
                    latestAcceptedSnapshot, snapshot,
                    snapshot.Revision == declaredBlockEventRevision
                        ? declaredBlockerInstanceId : null);
            Debug.Log($"[UACombatAnimation] Revision {snapshot.Revision}: " +
                $"step {latestAcceptedSnapshot.AttackStep} -> " +
                $"{snapshot.AttackStep}, cues=" +
                string.Join(",", animationCues.Select(cue => cue.Type)));
            preparedAnimation = combatAnimation?.Prepare(animationCues,
                ResolveCombatVisual);
            if (isActiveAndEnabled)
            {
                string[] defeatedKeys = animationCues.Where(cue =>
                        cue.Type == UACombatAnimationCueType.Block &&
                        !string.IsNullOrWhiteSpace(cue.DefeatedKey))
                    .Select(cue => cue.DefeatedKey).ToArray();
                preparedRetirement = combatAnimation?.Prepare(
                    UARetirementAnimationPlanner.Build(latestAcceptedSnapshot,
                        snapshot, new PlayerId(localPlayerSeat), defeatedKeys),
                    ResolveCombatVisual);
                foreach (UACombatVisualProxy proxy in
                         (preparedAnimation?.Cues ?? Array.Empty<UACombatPreparedCue>())
                         .Concat(preparedRetirement?.Cues ?? Array.Empty<UACombatPreparedCue>())
                         .SelectMany(item => item.Proxies))
                {
                    // Visibility belongs to the new proxy, not an older
                    // sequence currently hiding the reusable source.
                    CanvasGroup clone = proxy.Rect.Find("Retirement Stack")?
                        .GetComponent<CanvasGroup>();
                    if (clone != null)
                        clone.alpha = 1f;
                }
            }
            Debug.Log($"[UACombatAnimation] Revision {snapshot.Revision}: " +
                $"prepared cues={preparedAnimation?.Cues.Count ?? 0}.");
            if (isActiveAndEnabled && !recoveryInProgress)
                drawCues = UADrawAnimationPlanner.Build(latestAcceptedSnapshot,
                    snapshot, new PlayerId(localPlayerSeat));
        }
        if (snapshot.Revision >= declaredBlockEventRevision)
        {
            declaredBlockEventRevision = -1;
            declaredBlockerInstanceId = null;
        }
        if (snapshot.Revision >= characterPlayedEventRevision)
            characterPlayedEventRevision = -1;
        if (snapshot.Revision >= raidPerformedEventRevision)
            raidPerformedEventRevision = -1;
        bool startsLifeDamageAnimation =
            preparedAnimation?.Contains(UACombatAnimationCueType.Attack) == true ||
            preparedAnimation?.Contains(UACombatAnimationCueType.LifeDamage) == true;
        bool revealsLifeAfterAnimation =
            preparedAnimation?.Contains(
                UACombatAnimationCueType.LifeDamage) == true;
        bool startsBlockAnimation =
            preparedAnimation?.Contains(UACombatAnimationCueType.Block) == true;
        if (startsBlockAnimation)
            deferredBlockSequence = preparedAnimation;
        if (preparedRetirement != null)
            deferredRetirementSequence = preparedRetirement;
        if (preparedReturnToDeck != null)
            deferredReturnToDeckSequence = preparedReturnToDeck;
        if (!IsLifeTriggerFlow(snapshot))
            deferredTriggerSequence = null;
        bool deferTriggerPanel = !recovery &&
            ShouldDeferLifeTriggerPanel(snapshot) &&
            (startsLifeDamageAnimation || deferredTriggerSequence != null);
        if (startsLifeDamageAnimation && deferTriggerPanel)
            deferredTriggerSequence = preparedAnimation;

        ClearActionableOutlines();
        RetireLegacyVisuals();
        inputAdapter?.ApplySnapshot(snapshot, recovery);
        ProcessSnapshotEvents(snapshot.Events);
        foreach (RevealedIdentitySnapshot revealed in
            snapshot.RevealedIdentities)
        {
            if (!string.IsNullOrWhiteSpace(revealed.IdentityToken) &&
                !string.IsNullOrWhiteSpace(revealed.DefinitionId))
            {
                identityCache[revealed.IdentityToken] = revealed.DefinitionId;
            }
        }

        ReconcileSnapshotVisuals(snapshot);
        HashSet<string> desired = desiredVisualKeys;
        UACombatPreparedSequence preparedCard = cardCues.Length == 0 ? null
            : combatAnimation?.Prepare(cardCues, ResolveCombatVisual);
        if (preparedCard != null) deferredEntrySequence = preparedCard;

        // Entry faces and hand destinations must be authoritative before
        // capture; retain the last deck back until this sequence is prepared.
        UACombatAnimationCue[] presentationCues = entryCues.Concat(drawCues).ToArray();
        UACombatPreparedSequence preparedPresentation = presentationCues.Length == 0
            ? null
            : combatAnimation?.Prepare(presentationCues, ResolveCombatVisual);
        // Keep non-top source binders alive until their proxy has consumed
        // the public art. Ownership hides these retained board visuals.
        HideRetirementDestinations(preparedAnimation);
        HideRetirementDestinations(preparedRetirement);
        HideReturnToDeckSources(preparedReturnToDeck,
            returnSelectionByKey);
        ValidateRetirementCuePreviews(snapshot);
        foreach (KeyValuePair<string, GameObject> pair in visuals)
        {
            if (desired.Contains(pair.Key) || pair.Value == null)
                continue;
            if (pair.Value.GetComponentsInParent<CanvasGroup>(true)
                .Any(retirementVisualOwners.ContainsKey))
                continue;
            if (pair.Value.GetComponentsInParent<CanvasGroup>(true)
                .Any(returnToDeckVisualOwners.ContainsKey))
                continue;
            ResetVisual(pair.Value);
            pair.Value.SetActive(false);
        }
        IReadOnlyDictionary<string, CanvasGroup> hiddenDrawCards =
            HideDrawnHandsUntilAnimation(drawCues);
        IReadOnlyDictionary<string, Image> hiddenEntries =
            HideEntryFaces(preparedPresentation);
        if (preparedPresentation?.Contains(UACombatAnimationCueType.Entry) == true)
            deferredEntrySequence = preparedPresentation;
        if (preparedPresentation?.Contains(UACombatAnimationCueType.Draw) == true)
            deferredDrawSequence = preparedPresentation;
        bool deferAnyPanel = !recovery &&
            (deferTriggerPanel || deferredEntrySequence != null ||
             deferredDrawSequence != null ||
             deferredBlockSequence != null || deferredRetirementSequence != null ||
             deferredReturnToDeckSequence != null);
        IReadOnlyList<CanvasGroup> deferredRevealedLife =
            revealsLifeAfterAnimation
                ? HideRevealedLifeUntilAnimation(snapshot)
                : Array.Empty<CanvasGroup>();

        snapshotRevision = snapshot.Revision;
        if (eventRevision < snapshot.Revision)
        {
            eventRevision = snapshot.Revision;
            eventIndex = -1;
        }
        UpdateStatus(snapshot);
        UpdateMulliganDialog(snapshot, recovery);
        if (recovery)
            recoveryInProgress = false;
        if (deferAnyPanel)
        {
            if (deferredReturnToDeckSequence != null || preparedCard != null)
            {
                animationInteractionDeferred = true;
                inputAdapter?.SetInputEnabled(false);
                effectSessionPresenter?.SetInteractionEnabled(false);
            }
            extraDrawDialog?.Hide();
        }
        else
            UpdateExtraDrawDialog(snapshot);
        if (!recovery)
            effectSessionPresenter?.ApplySnapshot(
                terminal || deferAnyPanel || !isActiveAndEnabled
                    ? null : snapshot.PendingEffectSession,
                new PlayerId(localPlayerSeat), snapshot);
        bool canPlayCardSounds = latestAcceptedSnapshot != null &&
            !recovery && !recoveryInProgress;
        latestAcceptedSnapshot = snapshot;
        GetComponent<UABattleHud>()?.Apply(snapshot, localPlayerSeat);
        if (!HasDeferredAnimations())
            PresentMatchResult(snapshot);
        PlayPendingCardSounds(snapshot.Revision, canPlayCardSounds);
        if (recovery)
        {
            bool interactionEnabled = isActiveAndEnabled && !terminal;
            effectSessionPresenter?.SetInteractionEnabled(interactionEnabled);
            effectSessionPresenter?.ApplyRecoverySnapshot(
                interactionEnabled ? snapshot.PendingEffectSession : null,
                new PlayerId(localPlayerSeat), snapshot);
            inputAdapter?.SetInputEnabled(interactionEnabled);
        }
        if (deferredReturnToDeckSequence == null)
            UpdateZonePanels(snapshot);
        RefreshPresentation();
        if (!recovery)
        {
            if (combatAnimation != null)
            {
                if (preparedCard != null)
                    combatAnimation.Enqueue(preparedCard,
                        () => CompleteCardPresentation(preparedCard),
                        () => CompleteCardPresentation(preparedCard));
                if (preparedAnimation != null)
                {
                    combatAnimation.Enqueue(preparedAnimation,
                        startsBlockAnimation || deferredRevealedLife.Count > 0 ||
                        startsLifeDamageAnimation && deferTriggerPanel
                            ? () => CompleteDeferredDamagePresentation(
                                preparedAnimation, deferredRevealedLife,
                                deferTriggerPanel)
                            : null,
                        startsBlockAnimation || deferredRevealedLife.Count > 0 ||
                        startsLifeDamageAnimation && deferTriggerPanel
                            ? () => CancelDeferredDamagePresentation(
                                preparedAnimation, deferredRevealedLife,
                                deferTriggerPanel)
                            : null,
                        cue => CompleteRetirementCue(preparedAnimation, cue));
                }
                if (preparedRetirement != null)
                    combatAnimation.Enqueue(preparedRetirement,
                        () => CompleteDeferredRetirement(preparedRetirement),
                        () => CancelDeferredRetirement(preparedRetirement),
                        cue => CompleteRetirementCue(preparedRetirement, cue));
                if (preparedReturnToDeck != null)
                    combatAnimation.Enqueue(preparedReturnToDeck,
                        () => CompleteDeferredReturnToDeck(
                            preparedReturnToDeck),
                        () => CancelDeferredReturnToDeck(
                            preparedReturnToDeck));
                if (preparedPresentation != null)
                {
                    combatAnimation.Enqueue(preparedPresentation,
                        () => CompleteDeferredPresentation(
                            preparedPresentation, hiddenEntries, hiddenDrawCards),
                        () => CancelDeferredPresentation(
                            preparedPresentation, hiddenEntries, hiddenDrawCards),
                        cue => CompletePresentationCue(preparedPresentation,
                            cue, hiddenEntries, hiddenDrawCards),
                        onCueStarted: cue => battleAudio?.PlayCue(cue));
                }
            }
            else
            {
                CancelDeferredDamagePresentation(preparedAnimation,
                    deferredRevealedLife, deferTriggerPanel);
                CancelDeferredRetirement(preparedRetirement);
                CancelDeferredReturnToDeck(preparedReturnToDeck);
                CancelDeferredPresentation(preparedPresentation,
                    hiddenEntries, hiddenDrawCards);
            }
        }
    }

    private static bool IsTerminal(PlayerSnapshot snapshot) =>
        snapshot != null && snapshot.Outcome != MatchOutcome.InProgress;

    private void LockTerminalInteraction()
    {
        inputAdapter?.SetInputEnabled(false);
        effectSessionPresenter?.SetInteractionEnabled(false);
        effectSessionPresenter?.ApplySnapshot(null,
            new PlayerId(localPlayerSeat));
        fieldActionMenu?.Hide();
        ClearActionableOutlines();
        ResetConfirmationPanelsForLifecycle();
    }

    private void PresentMatchResult(PlayerSnapshot snapshot)
    {
        if (!IsTerminal(snapshot) || matchResultDialog == null)
            return;
        LockTerminalInteraction();
        if (!snapshot.WinnerPlayer.HasValue)
        {
            Debug.LogError(
                "[UABattlePresenter] Terminal snapshot has no winner.");
            return;
        }
        UAMatchResultKind result = snapshot.WinnerPlayer.Value.Value ==
            localPlayerSeat ? UAMatchResultKind.Victory :
            UAMatchResultKind.Defeat;
        matchResultDialog.Show(snapshot.MatchId, result, returnToLobby);
    }

    private static bool IsLifeTriggerFlow(PlayerSnapshot snapshot)
    {
        return snapshot?.PendingTriggerCheck != null &&
            snapshot.PendingEffectSession != null;
    }

    private static bool ShouldDeferLifeTriggerPanel(PlayerSnapshot snapshot)
    {
        if (!IsLifeTriggerFlow(snapshot))
            return false;

        string ruleId = snapshot.PendingEffectSession.RuleId;
        return ruleId != UATriggerEngine.LifeCardSidelineRuleId &&
            ruleId != UATriggerEngine.LifeTriggerActivationRuleId;
    }

    private void ReconcileSnapshotVisuals(PlayerSnapshot snapshot)
    {
        desiredVisualKeys.Clear();
        ResetBoardBpBadges();
        foreach (PlayerStateSnapshot player in snapshot.Players)
            ReconcilePlayer(player, desiredVisualKeys);
    }

    private void HideReturnToDeckSources(
        UACombatPreparedSequence sequence,
        IReadOnlyDictionary<string, GameObject> selectionVisuals)
    {
        if (sequence == null)
            return;
        foreach (UAReturnToDeckAnimationItem item in sequence.Cues
                     .SelectMany(cue => cue.Cue.ReturnToDeckItems))
        {
            if (item.SourceKind ==
                UAReturnToDeckSourceKind.EffectSelection)
                continue;
            GameObject visual = selectionVisuals != null &&
                selectionVisuals.TryGetValue(item.SourceKey,
                    out GameObject selectionVisual)
                    ? selectionVisual : ResolveCombatVisual(item.SourceKey);
            if (visual == null)
                continue;
            CanvasGroup group = visual.GetComponent<CanvasGroup>() ??
                visual.AddComponent<CanvasGroup>();
            returnToDeckVisualOwners[group] = sequence;
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }
        foreach (UACombatPreparedCue prepared in sequence.Cues)
        {
            string deckKey = "deck-back:" +
                prepared.Cue.AttackingPlayer.Value;
            GameObject deckVisual = ResolveCombatVisual(deckKey);
            if (deckVisual == null)
                continue;
            CanvasGroup group = deckVisual.GetComponent<CanvasGroup>() ??
                deckVisual.AddComponent<CanvasGroup>();
            returnToDeckVisualOwners[group] = sequence;
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }
    }

    private void ReleaseReturnToDeckVisual(
        UACombatPreparedSequence sequence, CanvasGroup group)
    {
        if (group is null ||
            !returnToDeckVisualOwners.TryGetValue(group,
                out UACombatPreparedSequence owner) || owner != sequence)
            return;
        returnToDeckVisualOwners.Remove(group);
        if (group == null)
            return;
        group.alpha = 1f;
        group.blocksRaycasts = group.interactable =
            !previewVisuals.Contains(group.gameObject);
        string key = visuals.FirstOrDefault(pair =>
            pair.Value == group.gameObject).Key;
        if (key != null && !desiredVisualKeys.Contains(key))
        {
            ResetVisual(group.gameObject);
            group.gameObject.SetActive(false);
        }
    }

    private void CompleteDeferredReturnToDeck(
        UACombatPreparedSequence sequence)
    {
        if (sequence == null)
            return;
        foreach (CanvasGroup group in returnToDeckVisualOwners.Where(pair =>
                     pair.Value == sequence).Select(pair => pair.Key).ToArray())
            ReleaseReturnToDeckVisual(sequence, group);
        if (deferredReturnToDeckSequence != sequence)
            return;
        deferredReturnToDeckSequence = null;
        if (latestAcceptedSnapshot != null)
        {
            ReconcileSnapshotVisuals(latestAcceptedSnapshot);
            UpdateZonePanels(latestAcceptedSnapshot);
        }
        RefreshPresentation();
        PresentLatestPanelsAfterAnimations();
    }

    private void CancelDeferredReturnToDeck(
        UACombatPreparedSequence sequence)
    {
        if (sequence != null && deferredReturnToDeckSequence == sequence &&
            !isActiveAndEnabled)
            restoreAnimationPanelsOnEnable = true;
        CompleteDeferredReturnToDeck(sequence);
    }

    private void ClearDeferredReturnToDeck()
    {
        UACombatPreparedSequence sequence = deferredReturnToDeckSequence;
        deferredReturnToDeckSequence = null;
        foreach (KeyValuePair<CanvasGroup, UACombatPreparedSequence> pair in
                 returnToDeckVisualOwners.ToArray())
            ReleaseReturnToDeckVisual(pair.Value, pair.Key);
        returnToDeckEvents.Clear();
        if (sequence != null && latestAcceptedSnapshot != null)
            ReconcileSnapshotVisuals(latestAcceptedSnapshot);
    }

    private IReadOnlyDictionary<string, CanvasGroup> HideRetirementDestinations(
        UACombatPreparedSequence sequence)
    {
        var hidden = new Dictionary<string, CanvasGroup>(StringComparer.Ordinal);
        foreach (UACombatPreparedCue item in sequence?.Cues ??
                 Array.Empty<UACombatPreparedCue>())
        {
            string key = RetirementDestinationKey(item.Cue);
            if (key == null || !visuals.TryGetValue(key, out GameObject visual) ||
                visual == null)
                continue;
            CanvasGroup group = visual.GetComponent<CanvasGroup>() ??
                visual.AddComponent<CanvasGroup>();
            retirementVisualOwners[group] = sequence;
            retirementCueProgress.TryAdd(sequence, -1);
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            hidden[key] = group;
        }
        return hidden;
    }

    private static string RetirementDestinationKey(UACombatAnimationCue cue) =>
        cue?.Type == UACombatAnimationCueType.Retirement ? cue.DestinationKey :
        cue?.Type == UACombatAnimationCueType.Block ? cue.DefeatedKey : null;

    private void CompleteRetirementCue(UACombatPreparedSequence sequence,
        UACombatAnimationCue cue)
    {
        string key = RetirementDestinationKey(cue);
        if (key == null || !retirementCueProgress.TryGetValue(sequence, out int completedIndex))
            return;
        int cueIndex = 0;
        while (cueIndex < sequence.Cues.Count && sequence.Cues[cueIndex].Cue != cue)
            cueIndex++;
        if (cueIndex <= completedIndex || cueIndex == sequence.Cues.Count)
            return;
        retirementCueProgress[sequence] = cueIndex;
        if (visuals.TryGetValue(key, out GameObject visual) &&
            visual != null)
        {
            CanvasGroup group = visual.GetComponent<CanvasGroup>();
            if (group != null && retirementVisualOwners.TryGetValue(group, out var owner) &&
                owner == sequence && ShowCompletedRetirementPreview(sequence, cue, key))
                return;
            ReleaseRetirementVisual(sequence, group);
        }
    }

    private bool ShowCompletedRetirementPreview(UACombatPreparedSequence sequence,
        UACombatAnimationCue cue, string key)
    {
        if (!showPublicZonePreviews)
            return false;
        PlayerId owner = cue.Type == UACombatAnimationCueType.Block &&
            key != cue.SourceKeys.FirstOrDefault() ? cue.DefendingPlayer : cue.AttackingPlayer;
        ZoneSnapshot outside = latestAcceptedSnapshot?.Players.FirstOrDefault(player =>
            player.Id.Value == owner.Value)?.Outside;
        if (outside?.Cards.Any(card => SafeKey(card.InstanceId, card.BackToken) == key) != true)
            return false;
        Transform root = owner.Value == localPlayerSeat ? playerOutside : opponentOutside;
        if (root == null)
            return false;
        ClearRetirementCuePreview(root);
        CardSnapshot top = outside.Cards.LastOrDefault();
        if (SafeKey(top?.InstanceId, top?.BackToken) == key)
            return false;
        Image face = sequence.Cues.FirstOrDefault(item => item.Cue == cue)?.Proxies
            .FirstOrDefault(proxy => proxy.Key == key)?.Image;
        if (face == null)
            return false;
        // This preview belongs to the completed cue; retained authoritative
        // board sources stay in their original slots until reconciliation.
        var preview = new GameObject("Retirement Cue Preview", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
        var rect = (RectTransform)preview.transform;
        rect.SetParent(root, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.SetAsFirstSibling();
        Image image = preview.GetComponent<Image>();
        image.sprite = face.sprite;
        image.material = face.material;
        image.preserveAspect = face.preserveAspect;
        image.raycastTarget = false;
        CanvasGroup previewGroup = preview.GetComponent<CanvasGroup>();
        previewGroup.blocksRaycasts = previewGroup.interactable = false;
        retirementCuePreviews[root] = (preview, sequence, key, owner);
        return true;
    }

    private void ValidateRetirementCuePreviews(PlayerSnapshot snapshot)
    {
        foreach (var pair in retirementCuePreviews.ToArray())
        {
            var preview = pair.Value;
            bool stillPublic = snapshot.Players.Any(player =>
                player.Id.Value == preview.Player.Value && player.Outside.Cards.Any(card =>
                    SafeKey(card.InstanceId, card.BackToken) == preview.Key));
            CanvasGroup group = visuals.TryGetValue(preview.Key, out GameObject source) && source != null
                ? source.GetComponent<CanvasGroup>() : null;
            if (!stillPublic || preview.Visual == null || group == null ||
                !retirementVisualOwners.TryGetValue(group, out var owner) || owner != preview.Owner)
            {
                ClearRetirementCuePreview(pair.Key);
                ReleaseRetirementVisual(preview.Owner, group);
            }
            else
                preview.Visual.transform.SetAsFirstSibling();
        }
    }

    private void ClearRetirementCuePreview(Transform root)
    {
        if (!retirementCuePreviews.Remove(root, out var preview) || preview.Visual == null)
            return;
        preview.Visual.SetActive(false);
        if (Application.isPlaying)
            Destroy(preview.Visual);
        else
            DestroyImmediate(preview.Visual);
    }

    private void ClearRetirementCuePreviews(UACombatPreparedSequence sequence = null)
    {
        foreach (Transform root in retirementCuePreviews.Where(pair =>
                     sequence == null || pair.Value.Owner == sequence).Select(pair => pair.Key).ToArray())
            ClearRetirementCuePreview(root);
    }

    private void ReleaseRetirementVisual(UACombatPreparedSequence sequence,
        CanvasGroup group)
    {
        if (group is null ||
            !retirementVisualOwners.TryGetValue(group, out UACombatPreparedSequence owner) ||
            owner != sequence)
            return;
        retirementVisualOwners.Remove(group);
        if (group == null)
            return;
        group.alpha = 1f;
        group.blocksRaycasts = group.interactable = !previewVisuals.Contains(group.gameObject);
        foreach (KeyValuePair<string, GameObject> pair in visuals)
        {
            if (pair.Value == null || pair.Value == group.gameObject ||
                desiredVisualKeys.Contains(pair.Key) ||
                !pair.Value.transform.IsChildOf(group.transform))
                continue;
            ResetVisual(pair.Value);
            pair.Value.SetActive(false);
        }
        string key = visuals.FirstOrDefault(pair => pair.Value == group.gameObject).Key;
        if (key != null && !desiredVisualKeys.Contains(key))
        {
            ResetVisual(group.gameObject);
            group.gameObject.SetActive(false);
        }
    }

    private void CompleteDeferredRetirement(UACombatPreparedSequence sequence)
    {
        if (sequence == null)
            return;
        retirementCueProgress.Remove(sequence);
        // Keep the hidden art source (and its Sprite lease) alive while a
        // completed cue is still the public preview, including across Block.
        if (!retirementCuePreviews.Values.Any(preview => preview.Owner == sequence))
            foreach (CanvasGroup group in retirementVisualOwners.Where(pair =>
                         pair.Value == sequence).Select(pair => pair.Key).ToArray())
                ReleaseRetirementVisual(sequence, group);
        if (deferredRetirementSequence != sequence && deferredBlockSequence != sequence)
            return;
        if (deferredRetirementSequence == sequence)
            deferredRetirementSequence = null;
        if (deferredBlockSequence == sequence)
            deferredBlockSequence = null;
        if (deferredRetirementSequence == null && deferredBlockSequence == null)
        {
            ClearRetirementCuePreviews();
            foreach (var pair in retirementVisualOwners.ToArray())
                ReleaseRetirementVisual(pair.Value, pair.Key);
            ReconcileDeferredBoardLines();
        }
        PresentLatestPanelsAfterAnimations();
    }

    private void CancelDeferredRetirement(UACombatPreparedSequence sequence)
    {
        ClearRetirementCuePreviews(sequence);
        if (sequence != null && (deferredRetirementSequence == sequence ||
            deferredBlockSequence == sequence) && !isActiveAndEnabled)
            restoreAnimationPanelsOnEnable = true;
        CompleteDeferredRetirement(sequence);
    }

    private void ClearDeferredRetirement()
    {
        ClearRetirementCuePreviews();
        retirementCueProgress.Clear();
        if (deferredBlockSequence != null || deferredRetirementSequence != null)
            ReconcileDeferredBoardLines();
        deferredBlockSequence = null;
        deferredRetirementSequence = null;
        foreach (KeyValuePair<CanvasGroup, UACombatPreparedSequence> pair in
                 retirementVisualOwners.ToArray())
            ReleaseRetirementVisual(pair.Value, pair.Key);
    }

    private IReadOnlyDictionary<string, CanvasGroup> HideDrawnHandsUntilAnimation(
        IEnumerable<UACombatAnimationCue> cues)
    {
        var hidden = new Dictionary<string, CanvasGroup>(StringComparer.Ordinal);
        foreach (UACombatAnimationCue cue in cues.Where(item =>
                     item?.Type == UACombatAnimationCueType.Draw &&
                     !string.IsNullOrWhiteSpace(item.DestinationKey)))
        {
            if (!visuals.TryGetValue(cue.DestinationKey, out GameObject visual) ||
                visual == null)
                continue;
            CanvasGroup group = visual.GetComponent<CanvasGroup>();
            if (group == null)
                group = visual.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            hidden[cue.DestinationKey] = group;
        }
        return hidden;
    }

    private void CompleteDrawCue(UACombatAnimationCue cue,
        IReadOnlyDictionary<string, CanvasGroup> hidden)
    {
        if (cue?.Type == UACombatAnimationCueType.Draw &&
            cue.DestinationKey != null &&
            hidden.TryGetValue(cue.DestinationKey, out CanvasGroup group))
            RevealDrawGroup(group);
    }

    private IReadOnlyDictionary<string, Image> HideEntryFaces(
        UACombatPreparedSequence sequence)
    {
        var hidden = new Dictionary<string, Image>(StringComparer.Ordinal);
        foreach (UACombatPreparedCue item in sequence?.Cues ??
                 Array.Empty<UACombatPreparedCue>())
        {
            if (item.Cue.Type != UACombatAnimationCueType.Entry)
                continue;
            UACombatVisualProxy proxy = item.Proxies.FirstOrDefault(candidate =>
                candidate.Key == item.Cue.DestinationKey);
            if (proxy?.SourceImage == null)
                continue;
            entryFaceOwners[proxy.SourceImage] = sequence;
            proxy.SourceImage.enabled = false;
            hidden[item.Cue.DestinationKey] = proxy.SourceImage;
        }
        return hidden;
    }

    private void RevealEntryFace(UACombatPreparedSequence sequence, Image image)
    {
        if (image is null ||
            !entryFaceOwners.TryGetValue(image, out UACombatPreparedSequence owner) ||
            owner != sequence)
            return;
        entryFaceOwners.Remove(image);
        if (image != null)
            image.enabled = true;
    }

    private void RevealEntryFaces(UACombatPreparedSequence sequence,
        IEnumerable<Image> images)
    {
        foreach (Image image in images)
            RevealEntryFace(sequence, image);
    }

    private void RestoreAllEntryFaces()
    {
        foreach (Image image in entryFaceOwners.Keys)
        {
            if (image != null)
                image.enabled = true;
        }
        entryFaceOwners.Clear();
    }

    private void CompleteCardPresentation(UACombatPreparedSequence sequence)
    {
        if (deferredEntrySequence != sequence) return;
        deferredEntrySequence = null;
        PresentLatestPanelsAfterAnimations();
    }

    private void CompletePresentationCue(UACombatPreparedSequence sequence,
        UACombatAnimationCue cue,
        IReadOnlyDictionary<string, Image> entries,
        IReadOnlyDictionary<string, CanvasGroup> draws)
    {
        if (cue?.Type == UACombatAnimationCueType.Entry &&
            cue.DestinationKey != null &&
            entries.TryGetValue(cue.DestinationKey, out Image image))
            RevealEntryFace(sequence, image);
        CompleteDrawCue(cue, draws);
    }

    private void CompleteDeferredPresentation(UACombatPreparedSequence sequence,
        IReadOnlyDictionary<string, Image> entries,
        IReadOnlyDictionary<string, CanvasGroup> draws)
    {
        RevealEntryFaces(sequence, entries.Values);
        RevealDrawGroups(draws.Values);
        if (deferredEntrySequence != sequence && deferredDrawSequence != sequence)
            return;
        if (deferredEntrySequence == sequence)
            deferredEntrySequence = null;
        if (deferredDrawSequence == sequence)
            deferredDrawSequence = null;
        PresentLatestPanelsAfterAnimations();
    }

    private void CancelDeferredPresentation(UACombatPreparedSequence sequence,
        IReadOnlyDictionary<string, Image> entries,
        IReadOnlyDictionary<string, CanvasGroup> draws)
    {
        if ((deferredEntrySequence == sequence || deferredDrawSequence == sequence) &&
            !isActiveAndEnabled)
            restoreAnimationPanelsOnEnable = true;
        CompleteDeferredPresentation(sequence, entries, draws);
    }

    private void PresentLatestPanelsAfterAnimations()
    {
        if (recoveryInProgress || !isActiveAndEnabled ||
            latestAcceptedSnapshot == null || HasDeferredAnimations())
            return;
        if (IsTerminal(latestAcceptedSnapshot))
        {
            animationInteractionDeferred = false;
            restoreAnimationPanelsOnEnable = false;
            PresentMatchResult(latestAcceptedSnapshot);
            return;
        }
        if (animationInteractionDeferred || restoreAnimationPanelsOnEnable)
        {
            animationInteractionDeferred = false;
            effectSessionPresenter?.SetInteractionEnabled(true);
            inputAdapter?.SetInputEnabled(AllowsInteraction);
        }
        UpdateExtraDrawDialog(latestAcceptedSnapshot);
        effectSessionPresenter?.ApplySnapshot(
            latestAcceptedSnapshot.PendingEffectSession,
            new PlayerId(localPlayerSeat), latestAcceptedSnapshot);
    }

    private bool HasDeferredAnimations() =>
        deferredEntrySequence != null || deferredDrawSequence != null ||
        deferredTriggerSequence != null || deferredBlockSequence != null ||
        deferredRetirementSequence != null ||
        deferredReturnToDeckSequence != null;

    private IReadOnlyList<CanvasGroup> HideRevealedLifeUntilAnimation(
        PlayerSnapshot snapshot)
    {
        var hidden = new List<CanvasGroup>();
        foreach (string instanceId in snapshot.PendingTriggerCheck?
                     .RevealedInstanceIds ?? Array.Empty<string>())
        {
            string key = SafeKey(instanceId, null);
            if (key == null ||
                !visuals.TryGetValue(key, out GameObject visual) ||
                visual == null)
            {
                continue;
            }

            CanvasGroup group = visual.GetComponent<CanvasGroup>();
            if (group == null)
                group = visual.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            hidden.Add(group);
        }

        return hidden;
    }

    private void CompleteDeferredDamagePresentation(
        UACombatPreparedSequence sequence,
        IReadOnlyList<CanvasGroup> revealedLife,
        bool presentTriggerPanel)
    {
        RevealDrawGroups(revealedLife);
        CompleteDeferredRetirement(sequence);
        if (presentTriggerPanel)
            PresentDeferredTriggerPanel(sequence);
        PresentDeferredBlockPanel(sequence);
    }

    private void CancelDeferredDamagePresentation(
        UACombatPreparedSequence sequence,
        IReadOnlyList<CanvasGroup> revealedLife,
        bool cancelTriggerPanel)
    {
        if (deferredBlockSequence == sequence && !isActiveAndEnabled)
            restoreAnimationPanelsOnEnable = true;
        RevealDrawGroups(revealedLife);
        CompleteDeferredRetirement(sequence);
        if (cancelTriggerPanel)
            CancelDeferredTriggerPanel(sequence);
        PresentDeferredBlockPanel(sequence);
    }

    private void ReconcileDeferredBoardLines()
    {
        if (latestAcceptedSnapshot == null)
            return;
        ResetBoardBpBadges();
        var desired = new HashSet<string>(StringComparer.Ordinal);
        foreach (PlayerStateSnapshot player in latestAcceptedSnapshot.Players)
        {
            ReconcileZone(player.FrontLine,
                player.Id.Value == localPlayerSeat
                    ? playerFrontLine : opponentFrontLine, desired, false);
            ReconcileZone(player.EnergyLine,
                player.Id.Value == localPlayerSeat
                    ? playerEnergyLine : opponentEnergyLine, desired, false);
        }
    }

    private static void RevealDrawGroups(IEnumerable<CanvasGroup> groups)
    {
        foreach (CanvasGroup group in groups)
            RevealDrawGroup(group);
    }

    private static void RevealDrawGroup(CanvasGroup group)
    {
        if (group == null)
            return;
        group.alpha = 1f;
        group.blocksRaycasts = true;
        group.interactable = true;
    }

    private void PresentDeferredTriggerPanel(UACombatPreparedSequence sequence)
    {
        if (deferredTriggerSequence != sequence)
            return;
        deferredTriggerSequence = null;
        PresentLatestPanelsAfterAnimations();
    }

    private void CancelDeferredTriggerPanel(UACombatPreparedSequence sequence)
    {
        PresentDeferredTriggerPanel(sequence);
    }

    private void PresentDeferredBlockPanel(UACombatPreparedSequence sequence)
    {
        if (deferredBlockSequence != sequence)
            return;
        deferredBlockSequence = null;
        PresentLatestPanelsAfterAnimations();
    }

    private void ResetForNewMatch()
    {
        if (matchResultDialog != null)
            matchResultDialog.HideForLifecycle();
        ClearReadOnlyInspection();
        pendingPlayCardSounds.Clear();
        pendingCardPresentations.Clear();
        battleAudio?.ResetPresentation();
        animationInteractionDeferred = false;
        ClearDeferredReturnToDeck();
        ClearDeferredRetirement();
        declaredBlockEventRevision = -1;
        declaredBlockerInstanceId = null;
        characterPlayedEventRevision = -1;
        raidPerformedEventRevision = -1;
        restoreAnimationPanelsOnEnable = false;
        deferredEntrySequence = null;
        deferredDrawSequence = null;
        deferredTriggerSequence = null;
        deferredBlockSequence = null;
        RestoreAllEntryFaces();
        combatAnimation?.CancelAll();
        ClearActionableOutlines();
        fieldActionMenu?.Hide();
        effectSessionPresenter?.ResetForNewMatch();
        ResetConfirmationPanelsForLifecycle();
        foreach (GameObject visual in visuals.Values
            .Where(item => item != null).Distinct())
        {
            visual.transform.SetParent(null, false);
            if (Application.isPlaying)
                Destroy(visual);
            else
                DestroyImmediate(visual);
        }
        visuals.Clear();
        desiredVisualKeys.Clear();
        normalRectTransformGeometries.Clear();
        previewVisuals.Clear();
        identityCache.Clear();
        artCache.Clear();
        boundArtAddresses.Clear();
        acceptedEventLines.Clear();
        snapshotRevision = -1;
        eventRevision = -1;
        eventIndex = -1;
        latestAcceptedSnapshot = null;
        recoveryInProgress = false;
        HideEventLog();
        SetText(matchStatusText, string.Empty);
    }

    private void ConfigureCombatAnimation()
    {
        combatAnimation?.Configure(localPlayerSeat, playerRevealedLife,
            opponentRevealedLife);
        combatAnimation?.ConfigureEntryAnchors(playerHand, opponentHand,
            playerOutside, opponentOutside, playerRemoved, opponentRemoved);
        combatAnimation?.ConfigureCardArt(ResolveDefinitionArt);
        combatAnimation?.ConfigureReturnToDeckAnchors(
            playerDeck, opponentDeck, playerHand, opponentHand,
            playerFrontLine, opponentFrontLine,
            playerEnergyLine, opponentEnergyLine,
            playerOutside, opponentOutside, playerRemoved, opponentRemoved,
            effectSessionPresenter?.ReturnToDeckAnimationRoot);
    }

    private GameObject ResolveCombatVisual(string key)
    {
        return key != null && visuals.TryGetValue(key, out GameObject visual)
            ? visual
            : null;
    }

    public void ApplyEvents(IReadOnlyList<MatchEvent> events)
    {
        if (events == null)
            throw new ArgumentNullException(nameof(events));
        foreach (MatchEvent item in events
            .Where(item => item != null)
            .OrderBy(item => item.Revision)
            .ThenBy(item => item.EventIndex))
        {
            if (item.Revision < eventRevision ||
                (item.Revision == eventRevision && item.EventIndex <= eventIndex))
                continue;
            eventRevision = item.Revision;
            eventIndex = item.EventIndex;
            if (item.EventType == MatchEventType.CardPlayed)
            {
                bool eventPlay = PublicCardPresentationPayload.TryDecode(item.Payload, out _, out _);
                if (eventPlay || item.Payload == "field" || item.Payload == "event")
                {
                    pendingPlayCardSounds.TryGetValue(item.Revision, out int count);
                    pendingPlayCardSounds[item.Revision] = count + 1;
                }
            }
            if ((item.EventType == MatchEventType.CardPlayed || item.EventType == MatchEventType.TriggerActivated) &&
                PublicCardPresentationPayload.TryDecode(item.Payload, out int owner, out string definition))
            {
                bool trigger = item.EventType == MatchEventType.TriggerActivated;
                if (!trigger || owner != localPlayerSeat)
                {
                    if (!pendingCardPresentations.TryGetValue(item.Revision, out List<UACombatAnimationCue> presentations))
                        pendingCardPresentations[item.Revision] = presentations = new List<UACombatAnimationCue>();
                    presentations.Add(new UACombatAnimationCue(trigger
                            ? UACombatAnimationCueType.TriggerActivation : UACombatAnimationCueType.EventPlay,
                        new PlayerId(owner), new PlayerId(owner),
                        new[] { "card-presentation:" + item.Revision + ":" + item.EventIndex },
                        entrySourceZone: trigger ? CardZone.RevealedLife : CardZone.Hand,
                        presentedDefinitionId: definition));
                }
            }
            if (item.EventType == MatchEventType.BlockDeclared)
            {
                declaredBlockEventRevision = item.Revision;
                declaredBlockerInstanceId = item.Payload;
            }
            if (item.EventType == MatchEventType.CardPlayed &&
                string.Equals(item.Payload, "character", StringComparison.Ordinal))
                characterPlayedEventRevision = item.Revision;
            else if (item.EventType == MatchEventType.RaidPerformed)
                raidPerformedEventRevision = item.Revision;
            else if (item.EventType == MatchEventType.CardsReturnedToDeck)
            {
                if (!UAReturnToDeckEventCodec.TryDecode(item.Payload,
                        out IReadOnlyList<UAReturnToDeckEventItem> decoded))
                {
                    Debug.LogWarning("[UABattlePresenter] Ignored malformed " +
                        "CardsReturnedToDeck event payload.");
                }
                else
                {
                    var merged = new List<UAReturnToDeckEventItem>();
                    if (returnToDeckEvents.TryGetValue(item.Revision,
                            out UAReturnToDeckEventBatch existing))
                        merged.AddRange(existing.Items);
                    merged.AddRange(decoded);
                    returnToDeckEvents[item.Revision] =
                        new UAReturnToDeckEventBatch(item.Revision, merged);
                }
            }
            acceptedEventLines.Add(
                $"{item.Revision}:{item.EventIndex} {item.EventType} " +
                item.Payload);
        }
        HideEventLog();
    }

    private void PlayPendingCardSounds(long revision, bool canPlay)
    {
        pendingPlayCardSounds.TryGetValue(revision, out int count);
        foreach (long old in pendingPlayCardSounds.Keys
                     .Where(value => value <= revision).ToArray())
            pendingPlayCardSounds.Remove(old);
        if (!canPlay)
            return;
        for (int index = 0; index < count; index++)
            battleAudio?.PlayCard();
    }

    private void HideEventLog()
    {
        SetText(eventLogText, string.Empty);
        if (eventLogText is Component component)
            component.gameObject.SetActive(false);
        else if (eventLogText is GameObject gameObject)
            gameObject.SetActive(false);
    }

    private void ReconcilePlayer(PlayerStateSnapshot player,
        ISet<string> desired)
    {
        bool local = player.Id.Value == localPlayerSeat;
        bool preserveBoardSlots = deferredBlockSequence != null ||
            deferredRetirementSequence != null ||
            deferredReturnToDeckSequence != null;
        ReconcileZone(player.Hand, local ? playerHand : opponentHand, desired,
            local);
        ReconcileZone(player.Life, local ? playerLife : opponentLife, desired,
            false);
        ReconcileZone(player.RevealedLife,
            local ? playerRevealedLife : opponentRevealedLife, desired, false);
        ReconcileZone(player.FrontLine,
            local ? playerFrontLine : opponentFrontLine, desired, false,
            preserveBoardSlots);
        ReconcileZone(player.EnergyLine,
            local ? playerEnergyLine : opponentEnergyLine, desired, false,
            preserveBoardSlots);
        string side = player.Id.Value.ToString();
        ReconcileTopPreview(player.Deck,
            local ? playerDeck : opponentDeck, desired, "deck-back:" + side);
        if (showPublicZonePreviews)
        {
            ReconcileTopPreview(player.Outside,
                local ? playerOutside : opponentOutside, desired, null);
            ReconcileTopPreview(player.Removed,
                local ? playerRemoved : opponentRemoved, desired, null);
        }
    }

    private void ReconcileZone(ZoneSnapshot zone, Transform root,
        ISet<string> desired, bool liftOnHover,
        bool preserveExistingBoardSlot = false)
    {
        if (zone == null || root == null)
            return;
        foreach (CardSnapshot card in zone.Cards)
        {
            ReconcileCard(card, root, desired, liftOnHover, false,
                preserveExistingBoardSlot);
            if ((card.Zone == CardZone.FrontLine ||
                 card.Zone == CardZone.EnergyLine) &&
                card.Slot >= 0 && card.Slot < root.childCount)
            {
                Transform badgeSlot = root.GetChild(card.Slot);
                if (preserveExistingBoardSlot &&
                    visuals.TryGetValue(SafeKey(card.InstanceId, card.BackToken) ??
                        string.Empty, out GameObject visual) && visual != null &&
                    visual.transform.IsChildOf(root) &&
                    visual.transform.parent != root)
                    badgeSlot = visual.transform.parent;
                UABoardBpBadge.Ensure(badgeSlot)
                    .Apply(card.PrintedBP, card.CurrentBP);
            }
        }
    }

    private void ResetBoardBpBadges()
    {
        foreach (Transform root in new[]
        {
            playerFrontLine, playerEnergyLine,
            opponentFrontLine, opponentEnergyLine
        })
        {
            if (root == null)
                continue;
            for (int slot = 0; slot < Mathf.Min(4, root.childCount); slot++)
                UABoardBpBadge.Ensure(root.GetChild(slot)).Apply(null, null);
        }
    }

    private void ReconcileTopPreview(ZoneSnapshot zone, Transform root,
        ISet<string> desired, string deckBackKey)
    {
        if (zone == null || root == null || zone.Count <= 0)
            return;
        if (deckBackKey != null)
        {
            if (!desired.Add(deckBackKey))
                return;
            GameObject back = GetOrCreateVisual(deckBackKey);
            back.name = deckBackKey;
            PlaceZonePreview(back, root);
            ApplyIdentity(back, null);
            return;
        }
        CardSnapshot top = zone.Cards.LastOrDefault();
        if (top != null && !string.IsNullOrWhiteSpace(top.DefinitionId))
            ReconcileCard(top, root, desired, false, true);
    }

    private void ReconcileCard(CardSnapshot card, Transform root,
        ISet<string> desired, bool liftOnHover, bool preview,
        bool preserveExistingBoardSlot = false)
    {
        string safeKey = SafeKey(card.InstanceId, card.BackToken);
        if (safeKey == null || !desired.Add(safeKey))
            return;
        GameObject visual = GetOrCreateVisual(safeKey);
        UAPresentedCardIntentRelay relay =
            visual.GetComponent<UAPresentedCardIntentRelay>();
        relay?.ResetHover();
        if (preview)
        {
            PlaceZonePreview(visual, root);
        }
        else
        {
            if (previewVisuals.Remove(visual))
                RestoreNormalRectTransformGeometry(visual);
            Transform parent = preserveExistingBoardSlot &&
                (card.Zone == CardZone.FrontLine || card.Zone == CardZone.EnergyLine) &&
                visual.transform.IsChildOf(root) &&
                visual.transform.parent != root
                    ? visual.transform.parent
                    : ResolveParent(root, card.Slot,
                        card.Zone == CardZone.FrontLine ||
                        card.Zone == CardZone.EnergyLine);
            visual.transform.SetParent(parent, false);
            bool layoutControlled = parent.GetComponent<LayoutGroup>() != null;
            if (!layoutControlled)
                visual.transform.localPosition = Vector3.zero;
            visual.transform.localScale = Vector3.one;
            visual.transform.localRotation =
                card.Zone == CardZone.Life ||
                card.Zone == CardZone.RevealedLife
                    ? Quaternion.Euler(0f, 0f, -90f)
                    : card.Orientation == CardOrientation.Rested
                        ? Quaternion.Euler(0f, 0f, 90f)
                        : Quaternion.identity;
            CanvasGroup group = visual.GetComponent<CanvasGroup>();
            if (group != null)
            {
                bool acceptsInput = group.alpha > 0f;
                group.blocksRaycasts = acceptsInput;
                group.interactable = acceptsInput;
            }
        }
        visual.name = DisplayKey(card.InstanceId, card.BackToken);

        string visibleDefinition = card.DefinitionId;
        if (string.IsNullOrWhiteSpace(visibleDefinition) &&
            !string.IsNullOrWhiteSpace(card.BackToken))
            identityCache.TryGetValue(card.BackToken, out visibleDefinition);
        ApplyIdentity(visual, visibleDefinition);
        relay?.BindDetail(cardDetailPresenter, visibleDefinition, liftOnHover);
        int depth = ReconcileLayers(visual, "RaidLayers", card.RaidLayers,
            desired, 0);
        ReconcileLayers(visual, "Attachments", card.FaceDownAttachments,
            desired, depth, faceDown: true);
    }

    private void PlaceZonePreview(GameObject visual, Transform root)
    {
        if (previewVisuals.Add(visual))
            CaptureNormalRectTransformGeometry(visual);
        visual.transform.SetParent(root, false);
        if (visual.transform is RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
        else
        {
            visual.transform.localPosition = Vector3.zero;
        }
        visual.transform.localScale = Vector3.one;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.SetAsFirstSibling();
        CanvasGroup group = visual.GetComponent<CanvasGroup>();
        if (group == null)
            group = visual.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
    }

    private GameObject GetOrCreateVisual(string safeKey)
    {
        if (visuals.TryGetValue(safeKey, out GameObject existing) &&
            existing != null)
        {
            existing.SetActive(true);
            return existing;
        }
        GameObject visual = cardPrefab != null
            ? Instantiate(cardPrefab)
            : new GameObject("PresentedCard");
        visual.SetActive(true);
        CaptureNormalRectTransformGeometry(visual);
        DisableLegacyMutationBehaviour(visual);
        UAPresentedCardIntentRelay relay =
            visual.GetComponent<UAPresentedCardIntentRelay>();
        if (relay == null)
            relay = visual.AddComponent<UAPresentedCardIntentRelay>();
        if (visual.GetComponent<UAActionableCardOutline>() == null)
            visual.AddComponent<UAActionableCardOutline>();
        relay.Bind(inputAdapter, safeKey);
        visual.SendMessage("SetPresentationKey", safeKey,
            SendMessageOptions.DontRequireReceiver);
        FindFace(visual.transform, "Front", "Image");
        FindFace(visual.transform, "Back", "CardBack");
        visuals[safeKey] = visual;
        return visual;
    }

    private void CaptureNormalRectTransformGeometry(GameObject visual)
    {
        if (visual.transform is RectTransform rect)
            normalRectTransformGeometries[visual] =
                new RectTransformGeometry(rect);
    }

    private void RestoreNormalRectTransformGeometry(GameObject visual)
    {
        if (visual.transform is RectTransform rect &&
            normalRectTransformGeometries.TryGetValue(visual,
                out RectTransformGeometry geometry))
            geometry.ApplyTo(rect);
    }

    private void ApplyIdentity(GameObject visual, string definitionId)
    {
        bool faceUp = !string.IsNullOrWhiteSpace(definitionId);
        Transform front = FindFace(visual.transform, "Front", "Image");
        Transform back = FindFace(visual.transform, "Back", "CardBack");
        front.gameObject.SetActive(faceUp);
        back.gameObject.SetActive(!faceUp);
        Image image = front.GetComponent<Image>();
        if (!faceUp)
        {
            if (image != null)
                boundArtAddresses.Remove(image);
            return;
        }
        if (definitionArtResolver == null) return;
        string address = ResolveDefinitionArt(definitionId);
        if (image != null &&
            (!boundArtAddresses.TryGetValue(image, out string boundAddress) ||
             !string.Equals(boundAddress, address, StringComparison.Ordinal)))
        {
            CardArtBinder binder = front.GetComponent<CardArtBinder>() ??
                front.gameObject.AddComponent<CardArtBinder>();
            binder.Bind(image, address);
            boundArtAddresses[image] = address;
        }
    }

    private string ResolveDefinitionArt(string definitionId)
    {
        if (definitionArtResolver == null) return null;
        if (!artCache.TryGetValue(definitionId, out string address) ||
            string.IsNullOrWhiteSpace(address))
        {
            address = definitionArtResolver.Resolve(definitionId);
            if (!string.IsNullOrWhiteSpace(address))
                artCache[definitionId] = address;
        }
        return address;
    }

    private int ReconcileLayers(GameObject visual, string groupName,
        IReadOnlyList<CardLayerSnapshot> layers, ISet<string> desired,
        int depth, bool faceDown = false)
    {
        Transform group = EnsureMarker(visual.transform, groupName);
        group.SetAsFirstSibling();
        group.localPosition = Vector3.zero;
        group.localRotation = Quaternion.Inverse(visual.transform.localRotation);
        group.localScale = Vector3.one;
        foreach (CardLayerSnapshot layer in layers)
        {
            string safeKey = SafeKey(layer.InstanceId, layer.BackToken);
            string name = DisplayKey(layer.InstanceId, layer.BackToken);
            if (safeKey == null || name == null || !desired.Add(safeKey))
                continue;
            GameObject layerVisual = GetOrCreateVisual(safeKey);
            layerVisual.name = name;
            UAPresentedCardIntentRelay relay =
                layerVisual.GetComponent<UAPresentedCardIntentRelay>();
            relay?.ResetHover();
            if (previewVisuals.Remove(layerVisual))
                RestoreNormalRectTransformGeometry(layerVisual);
            layerVisual.transform.SetParent(group, false);
            layerVisual.transform.localPosition = Vector3.zero;
            depth++;
            layerVisual.transform.localRotation = Quaternion.identity;
            layerVisual.transform.localScale = Vector3.one;
            SetCardInteraction(layerVisual, false);
            string visibleDefinition = ApplyLayerIdentity(layerVisual, layer,
                faceDown);
            relay?.BindDetail(cardDetailPresenter, visibleDefinition, false);
        }
        return depth;
    }

    private string ApplyLayerIdentity(GameObject visual,
        CardLayerSnapshot layer, bool faceDown)
    {
        string visibleDefinition = faceDown ? null : layer.DefinitionId;
        if (!faceDown && string.IsNullOrWhiteSpace(visibleDefinition) &&
            !string.IsNullOrWhiteSpace(layer.BackToken))
            identityCache.TryGetValue(layer.BackToken, out visibleDefinition);
        ApplyIdentity(visual, visibleDefinition);
        return visibleDefinition;
    }

    private void ProcessSnapshotEvents(
        IReadOnlyList<PlayerSnapshotEvent> events)
    {
        foreach (PlayerSnapshotEvent item in events
            .OrderBy(item => item.Revision)
            .ThenBy(item => item.EventIndex))
        {
            if (item.Type != PlayerSnapshotEventType.ForgetRevealedIdentity ||
                string.IsNullOrWhiteSpace(item.IdentityToken))
                continue;
            if (identityCache.TryGetValue(item.IdentityToken,
                out string definitionId))
            {
                identityCache.Remove(item.IdentityToken);
                artCache.Remove(definitionId);
            }
        }
    }

    private void UpdateStatus(PlayerSnapshot snapshot)
    {
        PlayerStateSnapshot local = snapshot.Players.FirstOrDefault(item =>
            item.Id.Value == localPlayerSeat);
        PlayerStateSnapshot opponent = snapshot.Players.FirstOrDefault(item =>
            item.Id.Value != localPlayerSeat);
        if (local != null)
        {
            SetText(localActionPointsText,
                $"AP {local.AvailableActionPoints}/{local.MaximumActionPoints}");
            SetText(localEnergyText, $"Energy: {local.GeneratedEnergyTotal}");
        }
        if (opponent != null)
            SetText(opponentActionPointsText,
                (GetComponent<UABattleHud>() != null ? "AP " : "Opponent AP ") + $"{opponent.AvailableActionPoints}/" +
                opponent.MaximumActionPoints);
        if (matchStatusText == null)
            return;
        var parts = new List<string>
        {
            BuildPhaseStatus(snapshot)
        };
        if (snapshot.PendingDecision != null)
            parts.Add(HumanizeStatusToken(snapshot.PendingDecision.Kind.ToString()));
        if (snapshot.PendingAttack != null &&
            snapshot.AttackStep != AttackStep.AttackEnd)
            parts.Add(HumanizeStatusToken(snapshot.AttackStep.ToString()));
        if (snapshot.PendingEffectSession != null)
        {
            string effectStatus = UAEffectSessionPresenter
                .BuildPendingEffectStatus(snapshot.PendingEffectSession);
            if (!string.IsNullOrWhiteSpace(effectStatus))
                parts.Add(effectStatus);
        }
        string lifeInstruction = BuildLifeSelectionInstruction(snapshot,
            new PlayerId(localPlayerSeat));
        if (!string.IsNullOrWhiteSpace(lifeInstruction))
            parts.Add(lifeInstruction);
        if (snapshot.Outcome != MatchOutcome.InProgress)
        {
            parts.Add(snapshot.WinnerPlayer.HasValue
                ? $"Player {snapshot.WinnerPlayer.Value.Value} won"
                : snapshot.Outcome.ToString());
        }
        SetText(matchStatusText, string.Join(" | ", parts));
    }

    private static string HumanizeStatusToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return string.Empty;
        string words = System.Text.RegularExpressions.Regex.Replace(token,
            "(?<=[a-z])(?=[A-Z])|[_-]+", " ").Trim().ToLowerInvariant();
        return char.ToUpperInvariant(words[0]) + words.Substring(1);
    }

    private static string BuildPhaseStatus(PlayerSnapshot snapshot)
    {
        string phase = snapshot.Phase == UAPhase.Attack
            ? "Attack phase"
            : snapshot.Phase.ToString();
        return $"{phase} - Player {snapshot.ActivePlayer.Value}";
    }

    private void UpdateZonePanels(PlayerSnapshot snapshot)
    {
        PlayerStateSnapshot local = snapshot?.Players.FirstOrDefault(item =>
            item.Id.Value == localPlayerSeat);
        PlayerStateSnapshot opponent = snapshot?.Players.FirstOrDefault(item =>
            item.Id.Value != localPlayerSeat);
        ISet<string> activatable = CanPresentMainActions(snapshot)
            ? new HashSet<string>(snapshot.ActivatableMainInstanceIds,
                StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
        if (local != null)
            localZonePanel?.Apply(ToZonePanelView(local, activatable));
        if (opponent != null)
            opponentZonePanel?.Apply(ToZonePanelView(opponent,
                new HashSet<string>(StringComparer.Ordinal)));
    }

    private static UAPublicZonePanelView ToZonePanelView(
        PlayerStateSnapshot player, ISet<string> activatable) => new(
            player.Deck.Count,
            player.Outside.Count,
            player.Removed.Count,
            player.Outside.Cards.Select(card => new UAPublicZoneCardView(
                card.InstanceId, card.DefinitionId,
                activatable.Contains(card.InstanceId))),
            player.Removed.Cards.Select(card => card.DefinitionId));

    private bool CanPresentMainActions(PlayerSnapshot snapshot) =>
        isActiveAndEnabled && snapshot != null && !recoveryInProgress &&
        snapshot.Phase == UAPhase.Main &&
        snapshot.ActivePlayer.Value == localPlayerSeat &&
        snapshot.Outcome == MatchOutcome.InProgress &&
        snapshot.PendingDecision == null && snapshot.PendingAttack == null &&
        snapshot.PendingEffectSession == null &&
        snapshot.PendingTriggerCheck == null &&
        (inputAdapter == null || inputAdapter.InputEnabled);

    private void UpdateAttackPresentation(PlayerSnapshot snapshot)
    {
        WireInputAdapter();
        if (wiredPassBlockButton != passBlockButton)
        {
            if (wiredPassBlockButton != null)
                wiredPassBlockButton.onClick.RemoveListener(HandlePassBlock);
            wiredPassBlockButton = passBlockButton;
            if (wiredPassBlockButton != null)
                wiredPassBlockButton.onClick.AddListener(HandlePassBlock);
        }

        bool localDefender = snapshot != null &&
            snapshot.Outcome == MatchOutcome.InProgress &&
            snapshot.Phase == UAPhase.Attack &&
            snapshot.PendingAttack != null &&
            snapshot.PendingAttack.DefendingPlayer.Value == localPlayerSeat;
        bool inputAvailable = !recoveryInProgress &&
            (inputAdapter == null || inputAdapter.InputEnabled &&
             !inputAdapter.AttackIntentPending);
        bool awaitingDecision = localDefender &&
            snapshot.AttackStep == AttackStep.AwaitingBlockDecision;
        bool selectingBlocker = localDefender &&
            snapshot.AttackStep == AttackStep.SelectingBlocker;

        if (!(awaitingDecision && IsReadOnlyInspectionMode &&
              blockDecisionDialog?.CollapsiblePanel == collapsedPanel))
            UpdateBlockDecisionDialog(snapshot,
                awaitingDecision && inputAvailable);
        canPassBlock = selectingBlocker && inputAvailable;
        if (passBlockButton != null)
        {
            passBlockButton.gameObject.SetActive(selectingBlocker);
            passBlockButton.interactable = canPassBlock;
            if (selectingBlocker)
                SetButtonText(passBlockButton, "Cancel blocking");
        }

        UpdateAttackOutlinesAndCardIntents(snapshot, selectingBlocker,
            inputAvailable);
    }

    private void ClearActionableOutlines()
    {
        foreach (GameObject visual in visuals.Values.Where(item => item != null))
            visual.GetComponent<UAActionableCardOutline>()?.SetState(
                ActionableOutlineState.None);
    }

    private void RefreshPresentation()
    {
        if (restoreInputAfterInspection)
        {
            restoreInputAfterInspection = false;
            if (AllowsInteraction && latestAcceptedSnapshot != null &&
                !HasDeferredAnimations())
                inputAdapter?.SetInputEnabled(true);
        }
        UpdateAttackPresentation(latestAcceptedSnapshot);
        UpdateActionableOutlines(latestAcceptedSnapshot);
        UpdateFieldActionMenu(latestAcceptedSnapshot);
    }

    private void UpdateFieldActionMenu(PlayerSnapshot snapshot)
    {
        if (fieldActionMenu == null || !fieldActionMenu.IsShowing)
            return;
        if (!CanShowFieldActionMenu(snapshot))
        {
            fieldActionMenu.Hide();
            return;
        }

        RectTransform selected = fieldActionMenu.SelectedCard;
        string selectedKey = visuals.FirstOrDefault(item =>
            item.Value != null && item.Value.transform == selected).Key;
        if (string.IsNullOrWhiteSpace(selectedKey) ||
            FieldCardForKey(selectedKey) == null)
        {
            fieldActionMenu.Hide();
            return;
        }

        HandleCardClicked(selectedKey);
    }

    private bool CanShowFieldActionMenu(PlayerSnapshot snapshot)
    {
        return isActiveAndEnabled && snapshot != null &&
            !recoveryInProgress &&
            snapshot.Outcome == MatchOutcome.InProgress &&
            (IsReadOnlyInspectionMode ||
            snapshot.PendingDecision == null &&
            snapshot.PendingEffectSession == null &&
            snapshot.PendingTriggerCheck == null &&
            (inputAdapter == null || inputAdapter.InputEnabled));
    }

    private void UpdateActionableOutlines(PlayerSnapshot snapshot)
    {
        // Persistent card borders also identify the current attacker.
        // Blocker and life selections use their separate face outlines.
        ClearActionableOutlines();
        if (snapshot == null || !isActiveAndEnabled || recoveryInProgress ||
            snapshot.Outcome != MatchOutcome.InProgress)
            return;
        if (snapshot.Phase == UAPhase.Attack && snapshot.PendingAttack != null)
        {
            PendingAttackSnapshot attack = snapshot.PendingAttack;
            CardSnapshot attacker = snapshot.Players.FirstOrDefault(player =>
                player.Id == attack.AttackingPlayer)?.FrontLine.Cards.FirstOrDefault(card =>
                    card.InstanceId == attack.AttackerInstanceId);
            string key = SafeKey(attacker?.InstanceId, null);
            if (key != null && visuals.TryGetValue(key, out GameObject visual) && visual != null)
                visual.GetComponent<UAActionableCardOutline>()?.SetState(ActionableOutlineState.Attacking);
            return;
        }
        if (!CanPresentMainActions(snapshot))
            return;

        PlayerStateSnapshot local = snapshot.Players.FirstOrDefault(player =>
            player.Id.Value == localPlayerSeat);
        if (local == null)
            return;

        var localHand = new HashSet<string>(local.Hand.Cards.Select(card =>
            SafeKey(card.InstanceId, null)), StringComparer.Ordinal);
        var localMain = new HashSet<string>(local.FrontLine.Cards
            .Concat(local.EnergyLine.Cards)
            .Select(card => SafeKey(card.InstanceId, null)),
            StringComparer.Ordinal);
        foreach (string instanceId in snapshot.PlayableHandInstanceIds)
        {
            string key = SafeKey(instanceId, null);
            if (key == null || !localHand.Contains(key) ||
                !visuals.TryGetValue(key, out GameObject visual) || visual == null)
                continue;
            CardSnapshot card = local.Hand.Cards.First(candidate =>
                candidate.InstanceId == instanceId);
            visual.GetComponent<UAActionableCardOutline>()?.SetState(
                inputAdapter?.ResolveLocalCardType(card) == CardType.Event
                    ? ActionableOutlineState.PlayableEvent
                    : ActionableOutlineState.Playable);
        }
        foreach (string instanceId in snapshot.ActivatableMainInstanceIds)
        {
            string key = SafeKey(instanceId, null);
            if (key == null || !localMain.Contains(key) ||
                !visuals.TryGetValue(key, out GameObject visual) || visual == null)
                continue;
            visual.GetComponent<UAActionableCardOutline>()?.SetState(
                ActionableOutlineState.ActivatableMain);
        }
    }

    private void HandlePassBlock()
    {
        if (canPassBlock)
            inputAdapter?.RequestPassBlock();
    }

    private void HandleAttackIntentStateChanged()
    {
        if ((IsReadOnlyInspectionMode ||
             animationInteractionDeferred && HasDeferredAnimations()) &&
            inputAdapter?.InputEnabled == true)
        {
            inputAdapter.SetInputEnabled(false);
            return;
        }
        if (latestAcceptedSnapshot != null)
            RefreshPresentation();
    }

    private void WireInputAdapter()
    {
        if (wiredInputAdapter == inputAdapter)
            return;
        if (wiredInputAdapter != null)
        {
            wiredInputAdapter.CardClicked -= HandleCardClicked;
            wiredInputAdapter.AttackIntentStateChanged -=
                HandleAttackIntentStateChanged;
        }
        wiredInputAdapter = inputAdapter;
        if (wiredInputAdapter != null)
        {
            wiredInputAdapter.CardClicked += HandleCardClicked;
            wiredInputAdapter.AttackIntentStateChanged +=
                HandleAttackIntentStateChanged;
        }
    }

    private void HandleCardClicked(string presentationKey)
    {
        if (!CanShowFieldActionMenu(latestAcceptedSnapshot))
        {
            fieldActionMenu?.Hide();
            return;
        }

        CardSnapshot card = FieldCardForKey(presentationKey);
        if (card == null || !visuals.TryGetValue(presentationKey,
                out GameObject visual) || visual == null ||
            !(visual.transform is RectTransform target))
        {
            fieldActionMenu?.Hide();
            return;
        }

        bool readOnly = IsReadOnlyInspectionMode;
        bool canActivate = !readOnly &&
            latestAcceptedSnapshot.ActivatableMainInstanceIds
            .Contains(card.InstanceId);
        bool canAttack = !readOnly && inputAdapter != null &&
            inputAdapter.CanRequestAttack(card);
        IReadOnlyList<UAUnderCardViewerItem> underCards =
            UnderCardViewerItems(card);
        bool canInspect = underCards.Count > 0 &&
            (!readOnly || readOnlyInspector != null);
        bool canViewDetails = readOnly &&
            (readOnlyInspector != null || cardDetailPresenter != null);
        if (!canViewDetails && !canInspect && !canActivate && !canAttack)
        {
            fieldActionMenu?.Hide();
            return;
        }

        if (fieldActionMenu == null)
        {
            Canvas canvas = CanvasOf(matchStatusText) ??
                CanvasOf(eventLogText) ?? GetComponentInParent<Canvas>();
            fieldActionMenu = UAFieldCardActionMenu.Create(
                canvas != null ? canvas.transform : transform);
        }
        fieldActionMenu.Show(target, canViewDetails, canInspect,
            canActivate, canAttack,
            () =>
            {
                if (readOnlyInspector != null)
                    readOnlyInspector.ShowDetail(card.DefinitionId);
                else
                    cardDetailPresenter?.ShowDetail(card.DefinitionId);
            },
            () => OpenUnderCards(card),
            () => inputAdapter?.RequestActivateMain(card.InstanceId),
            () => inputAdapter?.RequestAttack(card.InstanceId));
    }

    private CardSnapshot FieldCardForKey(string presentationKey)
    {
        if (latestAcceptedSnapshot == null ||
            string.IsNullOrWhiteSpace(presentationKey))
            return null;

        return latestAcceptedSnapshot.Players.SelectMany(player =>
                player.FrontLine.Cards.Concat(player.EnergyLine.Cards))
            .FirstOrDefault(card => string.Equals(
                SafeKey(card.InstanceId, card.BackToken), presentationKey,
                StringComparison.Ordinal) &&
                !string.IsNullOrWhiteSpace(card.DefinitionId));
    }

    private IReadOnlyList<UAUnderCardViewerItem> UnderCardViewerItems(
        CardSnapshot card)
    {
        IEnumerable<UAUnderCardViewerItem> raidBodies = card.RaidLayers
            .Where(layer => !string.Equals(layer.InstanceId, card.InstanceId,
                StringComparison.Ordinal))
            .Select(layer => new UAUnderCardViewerItem(layer.DefinitionId,
                false));
        IEnumerable<UAUnderCardViewerItem> attachments =
            card.FaceDownAttachments.Select(layer =>
                new UAUnderCardViewerItem(layer.DefinitionId,
                    string.IsNullOrWhiteSpace(layer.DefinitionId)));
        return raidBodies.Concat(attachments).ToArray();
    }

    private void OpenUnderCards(CardSnapshot card)
    {
        if (IsReadOnlyInspectionMode)
        {
            readOnlyInspector?.OpenUnderCards("under-card:" + card.InstanceId,
                "Cards under this card", UnderCardViewerItems(card));
            return;
        }
        Canvas canvas = GetComponentInParent<Canvas>() ??
            CanvasOf(matchStatusText) ?? CanvasOf(eventLogText);
        Type modalType = Type.GetType(
            "UACardSelectionModalUI, Assembly-CSharp");
        Component modal = canvas == null || modalType == null
            ? null
            : canvas.GetComponentsInChildren(modalType, true)
                .FirstOrDefault();
        if (modal == null)
            return;
        modalType.GetMethod("OpenUnderCardViewer")?.Invoke(modal,
            new object[]
            {
                "under-card:" + card.InstanceId,
                "Cards under this card",
                UnderCardViewerItems(card)
            });
    }

    private void UpdateBlockDecisionDialog(PlayerSnapshot snapshot,
        bool shouldShow)
    {
        if (!isActiveAndEnabled || !shouldShow)
        {
            HideBlockDecisionDialog();
            return;
        }

        if (blockDecisionDialog == null)
        {
            Canvas canvas = CanvasOf(matchStatusText) ??
                CanvasOf(eventLogText) ??
                GetComponentInParent<Canvas>() ??
                FindFirstObjectByType<Canvas>();
            Transform host = canvas != null ? canvas.transform : transform;
            blockDecisionDialog = UAYesNoConfirmationDialog.Create(
                host, "Block Confirmation");
        }

        blockDecisionDialog.Show(
            $"block:{snapshot.MatchId}:{snapshot.PendingAttack.AttackerInstanceId}:{snapshot.PendingAttack.DefendingPlayer.Value}",
            "Block", "Block this attack?", "Yes", "No",
            () => inputAdapter?.RequestBeginBlockSelection(),
            () => inputAdapter?.RequestPassBlock());
    }

    private void UpdateAttackOutlinesAndCardIntents(PlayerSnapshot snapshot,
        bool selectingBlocker, bool inputAvailable)
    {
        foreach (GameObject visual in visuals.Values.Where(item => item != null))
        {
            foreach (Outline outline in
                visual.GetComponentsInChildren<Outline>(true))
            {
                outline.enabled = false;
            }
            if (selectingBlocker)
                SetCardInteraction(visual, false);
        }

        PendingAttackSnapshot attack = snapshot?.PendingAttack;
        if (attack == null)
            return;

        foreach (string token in attack.ReservedLifeBackTokens)
        {
            if (visuals.TryGetValue("back:" + token,
                out GameObject reserved) && reserved != null)
            {
                SetSelectionOutline(reserved, true);
            }
        }

        if (!selectingBlocker)
            return;
        PlayerStateSnapshot local = snapshot.Players.FirstOrDefault(player =>
            player.Id.Value == localPlayerSeat);
        if (local == null)
            return;
        foreach (CardSnapshot card in local.FrontLine.Cards)
        {
            string key = SafeKey(card.InstanceId, card.BackToken);
            if (key == null || !visuals.TryGetValue(key, out GameObject visual) ||
                visual == null || inputAdapter == null ||
                !inputAdapter.CanSelectBlocker(card))
                continue;
            SetSelectionOutline(visual, true);
            SetCardInteraction(visual, inputAvailable);
        }
    }

    private static void SetSelectionOutline(GameObject visual, bool selected)
    {
        SetFaceSelectionOutline(FindFace(visual.transform, "Front", "Image"),
            selected);
        SetFaceSelectionOutline(FindFace(visual.transform, "Back", "CardBack"),
            selected);
    }

    private static void SetFaceSelectionOutline(Transform face, bool selected)
    {
        if (face.GetComponent<Graphic>() == null)
            return;
        Outline outline = face.GetComponent<Outline>();
        if (outline == null)
            outline = face.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.74f, 0.12f, 1f);
        outline.effectDistance = new Vector2(5f, -5f);
        outline.enabled = selected && face.gameObject.activeSelf;
    }

    private static void SetCardInteraction(GameObject visual, bool enabled)
    {
        CanvasGroup group = visual.GetComponent<CanvasGroup>();
        if (group == null)
            group = visual.AddComponent<CanvasGroup>();
        group.interactable = enabled && group.alpha > 0f;
        group.blocksRaycasts = enabled && group.alpha > 0f;
    }

    private static void SetButtonText(Button button, string value)
    {
        TMP_Text tmp = button.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null)
        {
            tmp.text = value;
            return;
        }
        Text text = button.GetComponentInChildren<Text>(true);
        if (text != null)
            text.text = value;
    }

    private static string BuildLifeSelectionInstruction(
        PlayerSnapshot snapshot, PlayerId localPlayer)
    {
        PendingAttackSnapshot attack = snapshot?.PendingAttack;
        EffectSessionSnapshot session = snapshot?.PendingEffectSession;
        if (attack == null || session == null || session.Owner != localPlayer ||
            session.RuleId != EffectSessionKind.LifeDamageSelection.ToString())
            return null;

        if (snapshot.AttackStep == AttackStep.SelectingInitialLife)
        {
            int count = attack.DirectHitTargetCount;
            return count == 1
                ? "Choose 1 life card"
                : $"Choose {count} life cards";
        }

        if (snapshot.AttackStep != AttackStep.AdjustingImpactLife)
            return null;
        int reserved = attack.ReservedLifeBackTokens.Count;
        int impact = attack.EffectiveImpactTargetCount;
        if (impact > reserved)
        {
            return $"Choose {impact - reserved} more life cards for " +
                $"impact ({impact})";
        }
        if (impact < reserved)
        {
            return $"Choose {impact} of the previously selected life cards " +
                $"for impact ({impact})";
        }
        return null;
    }

    private void UpdateExtraDrawDialog(PlayerSnapshot snapshot)
    {
        if (apDrawCardButton != null)
            apDrawCardButton.gameObject.SetActive(false);
        if (!isActiveAndEnabled || recoveryInProgress)
        {
            extraDrawDialog?.Hide();
            return;
        }

        bool shouldShow = snapshot != null &&
            snapshot.Outcome == MatchOutcome.InProgress &&
            snapshot.Phase == UAPhase.Draw &&
            snapshot.PendingDecision != null &&
            snapshot.PendingDecision.Kind == DecisionKind.ExtraDraw &&
            snapshot.PendingDecision.Player.Value == localPlayerSeat;
        if (!shouldShow)
        {
            extraDrawDialog?.Hide();
            return;
        }

        if (extraDrawDialog == null)
        {
            Canvas canvas = CanvasOf(matchStatusText) ??
                CanvasOf(eventLogText) ??
                GetComponentInParent<Canvas>() ??
                FindFirstObjectByType<Canvas>();
            Transform host = canvas != null ? canvas.transform : transform;
            extraDrawDialog = UAYesNoConfirmationDialog.Create(
                host, "AP draw confirmation");
        }

        extraDrawDialog.Show(
            $"decision:{snapshot.MatchId}:ExtraDraw:{localPlayerSeat}",
            "AP draw",
            "Pay 1 AP to draw 1 extra card?",
            "Yes", "No",
            () => inputAdapter?.RequestExtraDraw(true),
            () => inputAdapter?.RequestExtraDraw(false));
    }

    private void UpdateMulliganDialog(PlayerSnapshot snapshot, bool recovery)
    {
        if (snapshot.OpeningDuel?.IsActive == true && openingDuelPanel == null)
        {
            openingDuelPanel = GetComponent<UAOpeningDuelPanel>() ?? gameObject.AddComponent<UAOpeningDuelPanel>();
            openingDuelPanel.HostCanvas = CanvasOf(matchStatusText) ?? CanvasOf(eventLogText) ??
                GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
        }
        if (openingDuelPanel != null) openingDuelPanel.enabled = isActiveAndEnabled;
        if (isActiveAndEnabled && (!recoveryInProgress || recovery))
        {
            if (recovery) openingDuelPanel?.RenderRecovery(snapshot, localPlayerSeat, inputAdapter);
            else openingDuelPanel?.Render(snapshot, localPlayerSeat, inputAdapter);
        }
        else openingDuelPanel?.Hide();
        bool shouldShow = isActiveAndEnabled && (!recoveryInProgress || recovery) &&
            snapshot.PendingDecision != null &&
            snapshot.PendingDecision.Kind == DecisionKind.Mulligan &&
            snapshot.PendingDecision.Player.Value == localPlayerSeat &&
            snapshot.Outcome == MatchOutcome.InProgress;
        if (shouldShow)
        {
            if (mulliganDialog == null)
                CreateMulliganDialog();
            if (mulliganDialog != null)
            {
                string operationId = $"decision:{snapshot.MatchId}:{localPlayerSeat}:Mulligan";
                if (!mulliganCollapsiblePanel.IsOpen ||
                    mulliganCollapsiblePanel.OperationId != operationId)
                {
                    mulliganRedrawButton.interactable = true;
                    mulliganKeepButton.interactable = true;
                    mulliganRedrawButton.onClick.RemoveAllListeners();
                    mulliganKeepButton.onClick.RemoveAllListeners();
                    mulliganRedrawButton.onClick.AddListener(
                        () => HandleMulliganChoice(true));
                    mulliganKeepButton.onClick.AddListener(
                        () => HandleMulliganChoice(false));
                }
                mulliganDialog.SetActive(true);
                mulliganCollapsiblePanel.BeginOperation(operationId,
                    "Redraw opening hand?");
                mulliganDialog.transform.SetAsLastSibling();
            }
        }
        else
            HideMulliganDialog();
    }

    private void HideMulliganDialog()
    {
        if (mulliganDialog == null)
            return;
        mulliganRedrawButton.interactable = false;
        mulliganKeepButton.interactable = false;
        mulliganRedrawButton.onClick.RemoveAllListeners();
        mulliganKeepButton.onClick.RemoveAllListeners();
        mulliganCollapsiblePanel.EndOperation();
        mulliganDialog.SetActive(false);
    }

    private void CreateMulliganDialog()
    {
        Canvas canvas = CanvasOf(matchStatusText) ??
            CanvasOf(eventLogText) ??
            GetComponentInParent<Canvas>() ??
            FindFirstObjectByType<Canvas>();
        Transform host = canvas != null ? canvas.transform : transform;

        mulliganDialog = new GameObject("Mulligan Dialog",
            typeof(RectTransform));
        RectTransform dialogRect = (RectTransform)mulliganDialog.transform;
        dialogRect.SetParent(host, false);
        dialogRect.anchorMin = Vector2.zero;
        dialogRect.anchorMax = Vector2.one;
        dialogRect.offsetMin = Vector2.zero;
        dialogRect.offsetMax = Vector2.zero;
        GameObject shade = new GameObject("BackgroundBlocker",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(CanvasGroup));
        RectTransform shadeRect = (RectTransform)shade.transform;
        shadeRect.SetParent(mulliganDialog.transform, false);
        shadeRect.anchorMin = Vector2.zero;
        shadeRect.anchorMax = Vector2.one;
        shadeRect.offsetMin = Vector2.zero;
        shadeRect.offsetMax = Vector2.zero;
        shade.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

        GameObject panel = new GameObject("Panel", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
        RectTransform panelRect = (RectTransform)panel.transform;
        panelRect.SetParent(mulliganDialog.transform, false);
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(700f, 420f);
        panel.GetComponent<Image>().color =
            new Color(0.10f, 0.12f, 0.18f, 1f);

        TextMeshProUGUI title = CreateDialogLabel(panel.transform, "Title");
        RectTransform titleRect = (RectTransform)title.transform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -28f);
        titleRect.sizeDelta = new Vector2(-32f, 58f);
        title.text = "Redraw opening hand?";
        title.fontSize = 40f;

        TextMeshProUGUI description = CreateDialogLabel(panel.transform,
            "Description");
        RectTransform descriptionRect = (RectTransform)description.transform;
        descriptionRect.anchorMin = new Vector2(0f, 1f);
        descriptionRect.anchorMax = new Vector2(1f, 1f);
        descriptionRect.pivot = new Vector2(0.5f, 1f);
        descriptionRect.anchoredPosition = new Vector2(0f, -110f);
        descriptionRect.sizeDelta = new Vector2(-64f, 130f);
        description.text = "Redraw seven cards\nKeep opening hand";
        description.fontSize = 28f;

        mulliganRedrawButton = CreateDialogButton(panel.transform,
            "Redraw Button", "Redraw",
            new Color(0.80f, 0.22f, 0.18f, 1f),
            new Vector2(-178f, -272f));
        mulliganKeepButton = CreateDialogButton(panel.transform,
            "Keep Button", "Keep",
            new Color(0.24f, 0.28f, 0.38f, 1f),
            new Vector2(178f, -272f));
        mulliganCollapsiblePanel = UACollapsiblePanel.Attach(mulliganDialog,
            panel, shade.GetComponent<Image>());
        UAModernTheme.ApplyHierarchy(mulliganDialog);
        UAModernTheme.Button(mulliganRedrawButton, true);
    }

    private void HandleMulliganChoice(bool redraw)
    {
        inputAdapter?.RequestInitialization(redraw);
    }

    private static Canvas CanvasOf(UnityEngine.Object target)
    {
        if (target == null)
            return null;
        if (target is Component component)
            return component.GetComponentInParent<Canvas>();
        if (target is GameObject gameObject)
            return gameObject.GetComponentInParent<Canvas>();
        return null;
    }

    private static TextMeshProUGUI CreateDialogLabel(
        Transform parent, string name)
    {
        GameObject labelObject = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(parent, false);
        TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;
        return label;
    }

    private static Button CreateDialogButton(Transform parent, string name,
        string caption, Color color, Vector2 anchoredPosition)
    {
        GameObject buttonObject = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)buttonObject.transform;
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(320f, 64f);
        buttonObject.GetComponent<Image>().color = color;
        TextMeshProUGUI label = CreateDialogLabel(buttonObject.transform,
            "Label");
        RectTransform labelRect = (RectTransform)label.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        label.text = caption;
        label.fontSize = 30f;
        return buttonObject.GetComponent<Button>();
    }

    private static Transform ResolveParent(Transform root, int slot,
        bool useSlots)
    {
        if (useSlots && slot >= 0 && slot < root.childCount)
            return root.GetChild(slot);
        return root;
    }

    private static string SafeKey(string instanceId, string backToken)
    {
        if (!string.IsNullOrWhiteSpace(instanceId))
            return "instance:" + instanceId;
        return string.IsNullOrWhiteSpace(backToken) ? null : "back:" + backToken;
    }

    private static string DisplayKey(string instanceId, string backToken)
    {
        if (!string.IsNullOrWhiteSpace(instanceId))
            return instanceId;
        return string.IsNullOrWhiteSpace(backToken) ? null : backToken;
    }

    private static Transform EnsureMarker(Transform root, string name)
    {
        Transform marker = root.Find(name);
        if (marker != null)
            return marker;
        var child = new GameObject(name);
        child.transform.SetParent(root, false);
        return child.transform;
    }

    private static Transform FindFace(Transform root, string markerName,
        string prefabName)
    {
        Transform face = root.Find(markerName) ?? root.Find(prefabName);
        return face ?? EnsureMarker(root, markerName);
    }

    private static void DisableLegacyMutationBehaviour(GameObject visual)
    {
        foreach (MonoBehaviour behaviour in
            visual.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour != null && behaviour.GetType().Name ==
                "UABattleCardUI")
                behaviour.enabled = false;
        }
    }

    private void RetireLegacyVisuals()
    {
        if (legacyVisualsRetired)
            return;

        legacyVisualsRetired = true;
        Transform[] roots =
        {
            playerHand, playerLife, playerRevealedLife, playerFrontLine,
            playerEnergyLine, playerDeck, playerOutside, playerRemoved,
            opponentHand,
            opponentLife, opponentRevealedLife, opponentFrontLine,
            opponentEnergyLine, opponentDeck, opponentOutside, opponentRemoved
        };
        foreach (Transform root in roots.Where(item => item != null).Distinct())
        {
            foreach (MonoBehaviour behaviour in
                root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (behaviour != null && behaviour.GetType().Name ==
                    "UABattleCardUI")
                    behaviour.gameObject.SetActive(false);
            }
        }
    }

    private void ResetVisual(GameObject visual)
    {
        Transform front = visual.transform.Find("Front") ??
            visual.transform.Find("Image");
        if (front == null)
            return;
        Image image = front.GetComponent<Image>();
        if (image != null)
        {
            boundArtAddresses.Remove(image);
            image.sprite = null;
        }
    }

    private static void SetText(UnityEngine.Object target, string value)
    {
        if (target == null)
            return;
        System.Reflection.PropertyInfo property = target.GetType()
            .GetProperty("text");
        if (property != null && property.CanWrite &&
            property.PropertyType == typeof(string))
            property.SetValue(target, value);
    }

    private readonly struct RectTransformGeometry
    {
        private readonly Vector2 anchorMin;
        private readonly Vector2 anchorMax;
        private readonly Vector2 pivot;
        private readonly Vector2 offsetMin;
        private readonly Vector2 offsetMax;

        public RectTransformGeometry(RectTransform rect)
        {
            anchorMin = rect.anchorMin;
            anchorMax = rect.anchorMax;
            pivot = rect.pivot;
            offsetMin = rect.offsetMin;
            offsetMax = rect.offsetMax;
        }

        public void ApplyTo(RectTransform rect)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }
    }
}

public sealed class UAPresentedCardIntentRelay : MonoBehaviour,
    IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler,
    IPointerEnterHandler, IPointerExitHandler
{
    private UAInputCommandAdapter adapter;
    private string presentationKey;
    private IUACardDetailPresenter detailPresenter;
    private string visibleDefinitionId;
    private bool liftOnHover;
    private bool hoverApplied;
    private Vector3 basePosition;
    private Vector3 baseScale;
    private UACardDragPreview dragPreview;

    internal void Bind(UAInputCommandAdapter value, string key)
    {
        if (adapter != value || presentationKey != key)
            ResetHover();
        adapter = value;
        presentationKey = key;
    }

    internal void BindDetail(IUACardDetailPresenter presenter,
        string definitionId, bool shouldLift)
    {
        if (!string.Equals(visibleDefinitionId, definitionId,
                StringComparison.Ordinal) || liftOnHover != shouldLift)
            ResetHover();
        detailPresenter = presenter;
        visibleDefinitionId = definitionId;
        liftOnHover = shouldLift;
    }

    internal void ResetHover()
    {
        if (dragPreview != null) dragPreview.Cancel(this);
        RestoreHover();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (string.IsNullOrWhiteSpace(visibleDefinitionId))
            return;
        detailPresenter?.ShowDetail(visibleDefinitionId);
        if (!liftOnHover || hoverApplied || dragPreview != null && dragPreview.Owns(this))
            return;
        hoverApplied = true;
        basePosition = transform.localPosition;
        baseScale = transform.localScale;
        transform.localPosition = basePosition + new Vector3(0f, 20f, 0f);
        transform.localScale = baseScale * 1.2f;
    }

    public void OnPointerExit(PointerEventData eventData) => RestoreHover();

    private void OnDisable() => ResetHover();

    private void RestoreHover()
    {
        if (!hoverApplied)
            return;
        transform.localPosition = basePosition;
        transform.localScale = baseScale;
        hoverApplied = false;
    }

    public void OnPointerClick(PointerEventData eventData) =>
        adapter?.ReportCardClick(presentationKey);

    public void OnBeginDrag(PointerEventData eventData)
    {
        Canvas canvas = GetComponentInParent<Canvas>()?.rootCanvas;
        Transform front = transform.Find("Front") ?? transform.Find("Image");
        Image face = front != null ? front.GetComponent<Image>() : null;
        bool permitted = eventData.button == PointerEventData.InputButton.Left &&
            adapter != null &&
            !string.IsNullOrEmpty(visibleDefinitionId) && canvas != null &&
            face != null && face.isActiveAndEnabled && adapter.TryBeginCardDrag(presentationKey);
        if (permitted)
        {
            dragPreview = canvas.GetComponent<UACardDragPreview>() ?? canvas.gameObject.AddComponent<UACardDragPreview>();
            permitted = dragPreview.Begin(this, adapter, presentationKey, face, eventData);
        }
        if (!permitted)
        {
            eventData.pointerDrag = null;
            return;
        }
        RestoreHover();
        adapter.ReportCardDragStarted(presentationKey);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (dragPreview != null) dragPreview.Move(this, eventData);
        adapter?.ReportCardDragged(presentationKey);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (dragPreview != null) dragPreview.End(this, eventData);
    }
}
