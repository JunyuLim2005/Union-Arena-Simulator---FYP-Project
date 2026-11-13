using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MatchPhase = FYP.UA.MatchCore.UAPhase;
using MatchOutcome = FYP.UA.MatchCore.MatchOutcome;
using PlayerSnapshot = FYP.UA.MatchCore.PlayerSnapshot;

public class UAPhaseSectionUI : MonoBehaviour, IUAPhaseSelectionLifecycle
{
    [SerializeField] private TMP_Text phaseText;
    [SerializeField] private Button nextPhaseButton;
    private UAYesNoConfirmationDialog phaseConfirmationDialog;
    private static readonly MatchPhase[] DisplayPhases =
    {
        MatchPhase.Draw, MatchPhase.Move, MatchPhase.Main,
        MatchPhase.Attack, MatchPhase.End
    };
    private readonly Dictionary<MatchPhase, Button> phaseButtons = new();
    private readonly Dictionary<MatchPhase, Color> phaseButtonColors = new();
    private GameObject phaseMenu;
    private MatchPhase? pendingTarget;
    private string pendingOperationId;

    private void Start()
    {
        if (nextPhaseButton != null)
        {
            TMP_Text label = nextPhaseButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.text = "Select Phase";
            nextPhaseButton.onClick.RemoveListener(TogglePhaseMenu);
            nextPhaseButton.onClick.AddListener(TogglePhaseMenu);
        }
        if (UARuleManager.Instance != null)
        {
            UARuleManager.Instance.OnPhaseChanged -= Refresh;
            UARuleManager.Instance.OnPhaseChanged += Refresh;
            Refresh(UARuleManager.Instance.CurrentPhase);
        }
    }

    private void CreatePhaseMenu()
    {
        if (phaseMenu != null || nextPhaseButton == null)
            return;
        Canvas canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
        Transform host = canvas != null ? canvas.transform : transform;
        phaseMenu = new GameObject("Phase Selection Menu",
            typeof(RectTransform), typeof(HorizontalLayoutGroup));
        RectTransform menuRect = (RectTransform)phaseMenu.transform;
        menuRect.SetParent(host, false);
        var layout = phaseMenu.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 4f;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        RectTransform source = (RectTransform)nextPhaseButton.transform;
        Vector2 buttonSize = Vector2.Scale(source.rect.size, new Vector2(
            source.lossyScale.x / host.lossyScale.x,
            source.lossyScale.y / host.lossyScale.y));
        menuRect.sizeDelta = new Vector2(buttonSize.x * DisplayPhases.Length +
            layout.spacing * (DisplayPhases.Length - 1), buttonSize.y);
        foreach (MatchPhase phase in DisplayPhases)
        {
            Button button = Instantiate(nextPhaseButton, menuRect);
            button.name = DisplayName(phase) + " Phase Button";
            RectTransform buttonRect = (RectTransform)button.transform;
            buttonRect.localScale = Vector3.one;
            buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0f, 1f);
            buttonRect.sizeDelta = buttonSize;
            button.onClick = new Button.ButtonClickedEvent();
            MatchPhase captured = phase;
            button.onClick.AddListener(() => SelectPhase(captured));
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.text = DisplayName(phase);
            phaseButtons.Add(phase, button);
            phaseButtonColors.Add(phase, button.image != null ? button.image.color : Color.white);
        }
        phaseMenu.SetActive(false);
    }

    private static string DisplayName(MatchPhase phase) => phase switch
    {
        MatchPhase.Attack => "BATTLE",
        _ => phase.ToString().ToUpperInvariant()
    };

    private void TogglePhaseMenu()
    {
        if (!isActiveAndEnabled)
            return;
        CreatePhaseMenu();
        if (phaseMenu == null)
            return;
        if (phaseMenu.activeSelf)
        {
            HidePhaseMenu();
            return;
        }
        RefreshMenu();
        bool hasAvailablePhase = false;
        foreach (Button button in phaseButtons.Values)
            hasAvailablePhase |= button.interactable;
        if (!hasAvailablePhase)
        {
            UABattleManager manager = FindFirstObjectByType<UABattleManager>();
            if (manager != null && manager.IsAuthoritativePresentation)
                manager.InputCommandAdapter.ReportUnavailableAction(FYP.UA.MatchCore.RejectReason.WrongPhase);
        }
        RectTransform source = (RectTransform)nextPhaseButton.transform;
        RectTransform menu = (RectTransform)phaseMenu.transform;
        menu.pivot = new Vector2(1f, 0.5f);
        menu.position = source.TransformPoint(new Vector3(
            source.rect.xMin - 8f, source.rect.center.y, 0f));
        phaseMenu.SetActive(true);
        phaseMenu.transform.SetAsLastSibling();
    }

    private void RefreshMenu()
    {
        UABattleManager manager = FindFirstObjectByType<UABattleManager>();
        MatchPhase? current = manager != null && manager.IsAuthoritativePresentation
            ? manager.InputCommandAdapter.CurrentSnapshot?.Phase
            : UARuleManager.Instance == null ? null
                : ToMatchPhase(UARuleManager.Instance.CurrentPhase);
        foreach (KeyValuePair<MatchPhase, Button> item in phaseButtons)
        {
            item.Value.interactable = CanSelect(item.Key);
            if (item.Value.image != null)
                item.Value.image.color = current == item.Key
                    ? new Color(0.1f, 0.75f, 1f, 1f) : phaseButtonColors[item.Key];
        }
    }

    private bool CanSelect(MatchPhase target)
    {
        UABattleManager manager = FindFirstObjectByType<UABattleManager>();
        if (manager != null && manager.IsAuthoritativePresentation)
        {
            UAInputCommandAdapter adapter = manager.InputCommandAdapter;
            PlayerSnapshot snapshot = adapter.CurrentSnapshot;
            return adapter.InputEnabled && snapshot != null &&
                snapshot.Outcome == MatchOutcome.InProgress &&
                snapshot.ActivePlayer == adapter.LocalPlayer &&
                snapshot.PendingDecision == null &&
                snapshot.PendingEffectSession == null &&
                snapshot.PendingAttackEnd == null &&
                (snapshot.PendingAttack == null ||
                 snapshot.AttackStep == FYP.UA.MatchCore.AttackStep.AttackEnd) &&
                ForwardOrder(snapshot.Phase) >= 0 &&
                ForwardOrder(target) > ForwardOrder(snapshot.Phase);
        }
        UARuleManager rules = UARuleManager.Instance;
        return rules != null && rules.CanSelectPhase(ToLegacyPhase(target));
    }

    private static int ForwardOrder(MatchPhase phase) => phase switch
    {
        MatchPhase.Move => 0,
        MatchPhase.Main => 1,
        MatchPhase.Attack => 2,
        MatchPhase.End => 3,
        _ => -1
    };

    private static global::UAPhase ToLegacyPhase(MatchPhase phase) => phase switch
    {
        MatchPhase.Draw => global::UAPhase.Draw,
        MatchPhase.Move => global::UAPhase.Move,
        MatchPhase.Main => global::UAPhase.Main,
        MatchPhase.Attack => global::UAPhase.Battle,
        MatchPhase.End => global::UAPhase.End,
        _ => throw new ArgumentOutOfRangeException(nameof(phase))
    };

    private static MatchPhase ToMatchPhase(global::UAPhase phase) => phase switch
    {
        global::UAPhase.Draw => MatchPhase.Draw,
        global::UAPhase.Move => MatchPhase.Move,
        global::UAPhase.Main => MatchPhase.Main,
        global::UAPhase.Battle => MatchPhase.Attack,
        global::UAPhase.End => MatchPhase.End,
        _ => throw new ArgumentOutOfRangeException(nameof(phase))
    };

    private void SelectPhase(MatchPhase target)
    {
        if (!isActiveAndEnabled || phaseMenu == null || !phaseMenu.activeSelf ||
            !CanSelect(target))
            return;
        HidePhaseMenu();
        if (target == MatchPhase.End)
        {
            pendingTarget = target;
            ShowEndConfirmation();
            return;
        }
        SubmitPhase(target);
    }

    private void SubmitPhase(MatchPhase target)
    {
        UABattleManager manager = FindFirstObjectByType<UABattleManager>();
        if (manager != null && manager.IsAuthoritativePresentation)
            manager.InputCommandAdapter.RequestSelectPhase(target);
        else
            SelectLocalPhase(ToLegacyPhase(target), manager);
    }

    private static void SelectLocalPhase(global::UAPhase target, UABattleManager manager)
    {
        UARuleManager rules = UARuleManager.Instance;
        if (rules == null || !rules.CanSelectPhase(target))
            return;
        do
        {
            rules.NextPhase();
            if (rules.CurrentPhase == global::UAPhase.End)
                manager?.RefreshAllFieldCardsAtEndPhase();
            if (rules.CurrentPhase == global::UAPhase.Draw)
                manager?.DrawSingleCard();
        }
        while (rules.CurrentPhase != target);
        if (target == global::UAPhase.End)
        {
            rules.NextPhase();
            manager?.DrawSingleCard();
        }
    }

    private string EndOperationId()
    {
        UABattleManager manager = FindFirstObjectByType<UABattleManager>();
        UAInputCommandAdapter adapter = manager != null && manager.IsAuthoritativePresentation
            ? manager.InputCommandAdapter : null;
        PlayerSnapshot snapshot = adapter?.CurrentSnapshot;
        return snapshot == null ? $"phase:local:{UARuleManager.Instance?.CurrentPhase}:End"
            : $"phase:{snapshot.MatchId}:{snapshot.Revision}:{adapter.LocalPlayer.Value}:End";
    }

    private void ShowEndConfirmation()
    {
        if (phaseConfirmationDialog == null)
        {
            Canvas canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
            Transform host = canvas != null ? canvas.transform : transform;
            phaseConfirmationDialog = UAYesNoConfirmationDialog.Create(
                host, "Phase advance confirmation");
        }
        pendingOperationId = EndOperationId();
        phaseConfirmationDialog.Show(pendingOperationId,
            "Phase confirmation", "End the current turn?", "Yes", "No",
            EndConfirmed, ClearPendingTarget);
    }

    private void EndConfirmed()
    {
        MatchPhase? target = pendingTarget;
        bool sameOperation = pendingOperationId == EndOperationId();
        ClearPendingTarget();
        if (target.HasValue && sameOperation && isActiveAndEnabled && CanSelect(target.Value))
            SubmitPhase(target.Value);
    }

    private void ClearPendingTarget()
    {
        pendingTarget = null;
        pendingOperationId = null;
    }

    private void HidePhaseMenu()
    {
        if (phaseMenu != null)
            phaseMenu.SetActive(false);
    }

    private void Update()
    {
        if (pendingTarget.HasValue && pendingOperationId != EndOperationId())
        {
            ClearPendingTarget();
            phaseConfirmationDialog?.Hide();
        }
        if (phaseMenu == null || !phaseMenu.activeSelf)
            return;
        RefreshMenu();
        if (!Input.GetMouseButtonDown(0))
            return;
        Canvas canvas = phaseMenu.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera : null;
        if (!RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)phaseMenu.transform, Input.mousePosition, camera) &&
            !RectTransformUtility.RectangleContainsScreenPoint(
                (RectTransform)nextPhaseButton.transform, Input.mousePosition, camera))
            HidePhaseMenu();
    }

    public void ResetForLifecycle()
    {
        HidePhaseMenu();
        ClearPendingTarget();
        if (phaseConfirmationDialog != null)
            phaseConfirmationDialog.CollapsiblePanel?.ResetForLifecycle();
        phaseConfirmationDialog?.Hide();
    }

    private void OnDisable() => ResetForLifecycle();

    private void OnDestroy()
    {
        if (UARuleManager.Instance != null)
            UARuleManager.Instance.OnPhaseChanged -= Refresh;
        if (nextPhaseButton != null)
            nextPhaseButton.onClick.RemoveListener(TogglePhaseMenu);
        DestroyPhaseMenu();
        DestroyPhaseConfirmationDialog();
    }

    private void DestroyPhaseMenu()
    {
        if (phaseMenu == null)
            return;
        HidePhaseMenu();
        foreach (Button button in phaseButtons.Values)
            if (button != null)
                button.onClick.RemoveAllListeners();
        GameObject ownedMenu = phaseMenu;
        phaseMenu = null;
        phaseButtons.Clear();
        phaseButtonColors.Clear();
        if (Application.isPlaying)
            Destroy(ownedMenu);
        else
            DestroyImmediate(ownedMenu);
    }

    private void DestroyPhaseConfirmationDialog()
    {
        if (phaseConfirmationDialog == null)
            return;
        phaseConfirmationDialog.Hide();
        GameObject ownedDialog = phaseConfirmationDialog.gameObject;
        phaseConfirmationDialog = null;
        if (Application.isPlaying)
            Destroy(ownedDialog);
        else
            DestroyImmediate(ownedDialog);
    }

    private void Refresh(UAPhase phase)
    {
        if (phaseMenu != null && phaseMenu.activeSelf)
            RefreshMenu();
        UABattleManager manager = FindFirstObjectByType<UABattleManager>();
        if (manager != null && manager.IsAuthoritativePresentation)
            return;
        if (phaseText != null && UARuleManager.Instance != null)
            phaseText.text = UARuleManager.Instance.GetPhaseDisplayText();
    }
}
