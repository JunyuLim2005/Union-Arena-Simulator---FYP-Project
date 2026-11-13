using System;
using System.Collections;
using FYP.UA.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UACollapsiblePanel : MonoBehaviour
{
    public static event Action<UACollapsiblePanel, bool> GlobalCollapseStateChanged;
    public static event Action<UACollapsiblePanel> GlobalExpandRequested;
    public static event Action<UACollapsiblePanel> GlobalOperationBegan;

    public bool IsOpen { get; private set; }
    public bool IsCollapsed { get; private set; }
    public string OperationId { get; private set; }
    public RectTransform ContentRect => fullContent != null ? fullContent.transform as RectTransform : null;
    public RectTransform InteractionRect => IsCollapsed ? statusBar : ContentRect;

    [SerializeField] private GameObject fullContent;
    [SerializeField] private Graphic backdrop;
    private CanvasGroup contentGroup;
    private CanvasGroup backdropGroup;
    private RectTransform statusBar;
    private TMP_Text statusText;
    private Button collapseButton;
    private Button expandButton;
    private LayoutElement barLayout;
    private Coroutine transition;
    private string status = "Action pending";
    private bool interactionSuppressed;
    private bool contentInteractable;
    private bool contentBlocksRaycasts;
    private bool backdropInteractable;
    private bool backdropBlocksRaycasts;
    private bool contentWasActive;
    private float contentAlpha;
    private bool backdropWasEnabled;
    private bool backdropWasRaycastTarget;
    private float backdropAlpha;

    public static UACollapsiblePanel Attach(GameObject operationRoot,
        GameObject fullContent, Graphic backdrop)
    {
        if (operationRoot == null)
            throw new ArgumentNullException(nameof(operationRoot));
        if (fullContent == null)
            throw new ArgumentNullException(nameof(fullContent));
        UACollapsiblePanel panel = operationRoot.GetComponent<UACollapsiblePanel>();
        if (panel == null)
            panel = operationRoot.AddComponent<UACollapsiblePanel>();
        panel.fullContent = fullContent;
        panel.backdrop = backdrop;
        panel.InitializeBindings();
        return panel;
    }

    private void Awake()
    {
        if (fullContent != null)
            InitializeBindings();
    }

    private void InitializeBindings()
    {
        contentGroup = fullContent.GetComponent<CanvasGroup>();
        backdropGroup = backdrop != null ? backdrop.GetComponent<CanvasGroup>() : null;
        EnsureVisuals();
        ApplyCurrentState(false);
    }

    public void BeginOperation(string operationId, string title, string progressText = null)
    {
        string next = string.IsNullOrWhiteSpace(operationId)
            ? BuildFallbackOperationId(title) : operationId;
        bool sameOperation = IsOpen && string.Equals(OperationId, next, StringComparison.Ordinal);
        if (!IsOpen)
            CaptureCallerVisualState();
        IsOpen = true;
        OperationId = next;
        UpdateStatus(title, progressText);
        EnsureVisuals();
        if (!sameOperation)
        {
            SetCollapsed(false, false);
            GlobalOperationBegan?.Invoke(this);
        }
        ApplyCurrentState(false);
    }

    public void UpdateStatus(string title, string progressText = null)
    {
        status = string.IsNullOrWhiteSpace(title) ? "Action pending" : title;
        if (!string.IsNullOrWhiteSpace(progressText))
            status += " · " + progressText;
        if (statusText != null)
            statusText.text = status;
        UpdateBarWidth();
    }

    public void Collapse()
    {
        if (!IsOpen || IsCollapsed)
            return;
        SetCollapsed(true, true);
    }

    public void Expand()
    {
        if (!IsOpen || !IsCollapsed)
            return;
        GlobalExpandRequested?.Invoke(this);
        SetCollapsed(false, true);
    }

    public void EndOperation()
    {
        StopTransition();
        bool wasOpen = IsOpen;
        IsOpen = false;
        OperationId = null;
        SetCollapsed(false, false);
        if (wasOpen)
            RestoreCallerVisualState();
    }

    public void ResetForLifecycle() => EndOperation();

    private static string BuildFallbackOperationId(string title) =>
        "action:" + (string.IsNullOrWhiteSpace(title) ? "Action pending" : title);

    private void SetCollapsed(bool collapsed, bool animate)
    {
        bool changed = IsCollapsed != collapsed;
        IsCollapsed = collapsed;
        ApplyCurrentState(animate);
        if (changed)
            GlobalCollapseStateChanged?.Invoke(this, collapsed);
    }

    private void ApplyCurrentState(bool animate)
    {
        StopTransition();
        if (collapseButton != null)
            collapseButton.gameObject.SetActive(IsOpen);
        if (statusBar != null)
            statusBar.gameObject.SetActive(IsOpen && IsCollapsed);
        if (!IsOpen)
        {
            SetInteraction(contentGroup, false, interactionSuppressed,
                ref contentInteractable, ref contentBlocksRaycasts);
            SetInteraction(backdropGroup, false, interactionSuppressed,
                ref backdropInteractable, ref backdropBlocksRaycasts);
            interactionSuppressed = false;
            return;
        }
        if (fullContent == null)
            return;
        bool visible = IsOpen && !IsCollapsed;
        bool suppress = IsOpen && IsCollapsed;
        SetInteraction(contentGroup, suppress, interactionSuppressed,
            ref contentInteractable, ref contentBlocksRaycasts);
        SetInteraction(backdropGroup, suppress, interactionSuppressed,
            ref backdropInteractable, ref backdropBlocksRaycasts);
        interactionSuppressed = suppress;
        if (backdrop != null)
            backdrop.raycastTarget = visible;
        if (visible)
            fullContent.SetActive(true);
        if (animate && isActiveAndEnabled && contentGroup != null &&
            (backdrop == null || backdropGroup != null))
            transition = StartCoroutine(Transition(visible));
        else
            FinishTransition(visible);
    }

    private void CaptureCallerVisualState()
    {
        contentWasActive = fullContent != null && fullContent.activeSelf;
        contentAlpha = contentGroup != null ? contentGroup.alpha : 1f;
        if (backdrop == null)
            return;
        backdropWasEnabled = backdrop.enabled;
        backdropWasRaycastTarget = backdrop.raycastTarget;
        backdropAlpha = backdropGroup != null ? backdropGroup.alpha : 1f;
    }

    private void RestoreCallerVisualState()
    {
        if (contentGroup != null)
            contentGroup.alpha = contentAlpha;
        if (fullContent != null)
            fullContent.SetActive(contentWasActive);
        if (backdrop == null)
            return;
        if (backdropGroup != null)
            backdropGroup.alpha = backdropAlpha;
        backdrop.enabled = backdropWasEnabled;
        backdrop.raycastTarget = backdropWasRaycastTarget;
    }

    private IEnumerator Transition(bool visible)
    {
        float contentStart = contentGroup.alpha;
        float backdropStart = backdropGroup != null ? backdropGroup.alpha : 0f;
        float target = visible ? 1f : 0f;
        float elapsed = 0f;
        while (elapsed < 0.2f)
        {
            elapsed += Time.unscaledDeltaTime;
            contentGroup.alpha = Mathf.Lerp(contentStart, target, elapsed / 0.2f);
            if (backdropGroup != null)
                backdropGroup.alpha = Mathf.Lerp(backdropStart, target, elapsed / 0.2f);
            yield return null;
        }
        FinishTransition(visible);
        transition = null;
    }

    private void FinishTransition(bool visible)
    {
        if (contentGroup != null)
            contentGroup.alpha = visible ? 1f : 0f;
        if (backdropGroup != null)
            backdropGroup.alpha = visible ? 1f : 0f;
        else if (backdrop != null)
            backdrop.enabled = visible;
        fullContent.SetActive(visible);
    }

    private static void SetInteraction(CanvasGroup group, bool suppress,
        bool wasSuppressed, ref bool interactable, ref bool blocksRaycasts)
    {
        if (group == null)
            return;
        if (suppress && !wasSuppressed)
        {
            interactable = group.interactable;
            blocksRaycasts = group.blocksRaycasts;
        }
        if (suppress || wasSuppressed)
        {
            group.interactable = !suppress && interactable;
            group.blocksRaycasts = !suppress && blocksRaycasts;
        }
    }

    private void StopTransition()
    {
        if (transition != null)
            StopCoroutine(transition);
        transition = null;
    }

    private void OnDisable()
    {
        StopTransition();
        ApplyCurrentState(false);
    }

    private void OnDestroy()
    {
        StopTransition();
        if (collapseButton != null)
            collapseButton.onClick.RemoveListener(Collapse);
        if (expandButton != null)
            expandButton.onClick.RemoveListener(Expand);
    }

    private void EnsureVisuals()
    {
        if (fullContent == null)
            return;
        if (collapseButton == null)
        {
            Transform existing = fullContent.transform.Find("Collapse Button");
            bool generated = existing == null;
            collapseButton = generated
                ? CreateButton(fullContent.transform, "Collapse Button",
                    "Minimize")
                : existing.GetComponent<Button>();
            if (generated)
            {
                RectTransform rect = (RectTransform)collapseButton.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
                rect.anchoredPosition = new Vector2(-12f, -12f);
                rect.sizeDelta = new Vector2(120f, 40f);
            }
            collapseButton.onClick.AddListener(Collapse);
        }
        if (statusBar == null)
        {
            Transform existing = transform.Find("Collapsed Status Bar");
            bool generated = existing == null;
            if (existing == null)
            {
                var bar = new GameObject("Collapsed Status Bar", typeof(RectTransform),
                    typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement),
                    typeof(ContentSizeFitter));
                bar.transform.SetParent(transform, false);
                UAModernTheme.Surface(bar.GetComponent<Image>(), UAModernTheme.Raised);
                HorizontalLayoutGroup layout = bar.GetComponent<HorizontalLayoutGroup>();
                layout.padding = new RectOffset(12, 12, 6, 6);
                layout.spacing = 12f;
                layout.childAlignment = TextAnchor.MiddleCenter;
                layout.childControlHeight = layout.childControlWidth = true;
                layout.childForceExpandHeight = layout.childForceExpandWidth = false;
                TMP_Text text = CreateText(bar.transform, "Status", status);
                LayoutElement textLayout = text.gameObject.AddComponent<LayoutElement>();
                textLayout.minWidth = 0f;
                textLayout.flexibleWidth = 1f;
                CreateButton(bar.transform, "Expand Button", "Restore");
                ContentSizeFitter fitter = bar.GetComponent<ContentSizeFitter>();
                fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                existing = bar.transform;
            }
            statusBar = (RectTransform)existing;
            if (generated)
            {
                statusBar.anchorMin = statusBar.anchorMax = statusBar.pivot = new Vector2(0.5f, 1f);
                Canvas canvas = GetComponentInParent<Canvas>();
                statusBar.anchoredPosition = canvas != null && canvas.transform.Find("Modern Battle Header") != null
                    ? new Vector2(-36f, -104f) : new Vector2(0f, -12f);
            }
            statusText = statusBar.Find("Status").GetComponent<TMP_Text>();
            barLayout = statusBar.GetComponent<LayoutElement>();
            expandButton = statusBar.GetComponentInChildren<Button>(true);
            expandButton.onClick.AddListener(Expand);
        }
        statusText.text = status;
        UpdateBarWidth();
    }

    private void OnRectTransformDimensionsChange() => UpdateBarWidth();

    private void UpdateBarWidth()
    {
        if (barLayout == null || statusText == null)
            return;
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null)
            return;
        float maxWidth = ((RectTransform)canvas.transform).rect.width * 0.7f;
        barLayout.minWidth = 0f;
        barLayout.preferredWidth = Mathf.Min(statusText.preferredWidth + 144f, maxWidth);
        barLayout.flexibleWidth = 0f;
    }

    private static Button CreateButton(Transform parent, string name, string caption)
    {
        var item = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        item.transform.SetParent(parent, false);
        LayoutElement layout = item.GetComponent<LayoutElement>();
        layout.minWidth = layout.preferredWidth = 108f;
        layout.minHeight = layout.preferredHeight = 40f;
        TMP_Text text = CreateText(item.transform, "Label", caption);
        RectTransform rect = (RectTransform)text.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Button button = item.GetComponent<Button>();
        UAModernTheme.Button(button, name == "Expand Button");
        return button;
    }

    private static TMP_Text CreateText(Transform parent, string name, string text)
    {
        var item = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        item.transform.SetParent(parent, false);
        TMP_Text label = item.GetComponent<TMP_Text>();
        label.text = text;
        label.fontSize = 22f;
        if (UAModernTheme.BodyFont != null) label.font = UAModernTheme.BodyFont;
        label.color = UAModernTheme.PrimaryText;
        label.alignment = TextAlignmentOptions.Center;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }
}
