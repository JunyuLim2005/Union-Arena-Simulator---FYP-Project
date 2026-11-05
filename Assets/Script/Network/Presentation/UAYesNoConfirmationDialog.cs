using System;
using FYP.UA.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UAYesNoConfirmationDialog : MonoBehaviour
{
    private TMP_Text titleText;
    private TMP_Text descriptionText;
    private Button yesButton;
    private Button noButton;
    private TMP_Text yesButtonText;
    private TMP_Text noButtonText;
    private Action onYes;
    private Action onNo;
    private UACollapsiblePanel collapsiblePanel;

    public UACollapsiblePanel CollapsiblePanel => collapsiblePanel;
    public string OperationId => collapsiblePanel?.OperationId;

    public static UAYesNoConfirmationDialog Create(
        Transform host, string objectName)
    {
        if (host == null)
            throw new ArgumentNullException(nameof(host));

        GameObject root = new GameObject(objectName,
            typeof(RectTransform), typeof(UAYesNoConfirmationDialog));
        RectTransform rect = (RectTransform)root.transform;
        rect.SetParent(host, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        GameObject shade = new GameObject("BackgroundBlocker",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(CanvasGroup));
        RectTransform shadeRect = (RectTransform)shade.transform;
        shadeRect.SetParent(root.transform, false);
        shadeRect.anchorMin = Vector2.zero;
        shadeRect.anchorMax = Vector2.one;
        shadeRect.offsetMin = Vector2.zero;
        shadeRect.offsetMax = Vector2.zero;
        shade.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

        UAYesNoConfirmationDialog dialog =
            root.GetComponent<UAYesNoConfirmationDialog>();
        dialog.BuildVisuals();
        root.SetActive(false);
        return dialog;
    }

    public void Show(string title, string description,
        string yesCaption, string noCaption, Action yes, Action no)
    {
        Show(null, title, description, yesCaption, noCaption, yes, no);
    }

    public void Show(string operationId, string title, string description,
        string yesCaption, string noCaption, Action yes, Action no,
        string progressText = null)
    {
        string previousOperationId = collapsiblePanel.OperationId;
        bool wasOpen = collapsiblePanel.IsOpen;
        ((RectTransform)yesButton.transform).anchoredPosition =
            new Vector2(-178f, -250f);
        noButton.gameObject.SetActive(true);
        titleText.text = title ?? string.Empty;
        descriptionText.text = description ?? string.Empty;
        yesButtonText.text = yesCaption ?? string.Empty;
        noButtonText.text = noCaption ?? string.Empty;
        onYes = yes;
        onNo = no;
        gameObject.SetActive(true);
        collapsiblePanel.BeginOperation(operationId, title, progressText);
        if (!wasOpen || previousOperationId != collapsiblePanel.OperationId)
        {
            yesButton.interactable = true;
            noButton.interactable = true;
        }
        transform.SetAsLastSibling();
    }

    public void ShowMessage(string title, string description)
    {
        Show(title, description, "Close", string.Empty, null, null);
        noButton.gameObject.SetActive(false);
        ((RectTransform)yesButton.transform).anchoredPosition =
            new Vector2(0f, -250f);
    }

    public void Hide()
    {
        if (yesButton != null)
            yesButton.interactable = false;
        if (noButton != null)
            noButton.interactable = false;
        onYes = null;
        onNo = null;
        collapsiblePanel?.EndOperation();
        gameObject.SetActive(false);
    }

    private void OnDisable() => Hide();

    private void Resolve(bool accepted)
    {
        Action callback = accepted ? onYes : onNo;
        Hide();
        callback?.Invoke();
    }

    private void BuildVisuals()
    {
        GameObject panel = new GameObject("Panel", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
        RectTransform panelRect = (RectTransform)panel.transform;
        panelRect.SetParent(transform, false);
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.anchoredPosition = Vector2.zero;
        panelRect.sizeDelta = new Vector2(700f, 360f);
        panel.GetComponent<Image>().color =
            new Color(0.10f, 0.12f, 0.18f, 1f);

        titleText = CreateLabel(panel.transform, "Title",
            new Vector2(0f, -28f), new Vector2(-32f, 58f), 40f);
        descriptionText = CreateLabel(panel.transform, "Description",
            new Vector2(0f, -110f), new Vector2(-64f, 100f), 28f);
        yesButton = CreateButton(panel.transform, "Yes Button",
            new Color(0.24f, 0.50f, 0.30f, 1f),
            new Vector2(-178f, -250f), out yesButtonText);
        noButton = CreateButton(panel.transform, "No Button",
            new Color(0.24f, 0.28f, 0.38f, 1f),
            new Vector2(178f, -250f), out noButtonText);
        yesButton.onClick.AddListener(() => Resolve(true));
        noButton.onClick.AddListener(() => Resolve(false));
        collapsiblePanel = UACollapsiblePanel.Attach(gameObject, panel,
            transform.Find("BackgroundBlocker").GetComponent<Image>());
        UAModernTheme.ApplyHierarchy(gameObject);
    }

    private static TMP_Text CreateLabel(Transform parent, string name,
        Vector2 position, Vector2 size, float fontSize)
    {
        GameObject item = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        RectTransform rect = (RectTransform)item.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        TextMeshProUGUI label = item.GetComponent<TextMeshProUGUI>();
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.fontSize = fontSize;
        label.raycastTarget = false;
        return label;
    }

    private static Button CreateButton(Transform parent, string name,
        Color color, Vector2 position, out TMP_Text caption)
    {
        GameObject item = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image), typeof(Button));
        RectTransform rect = (RectTransform)item.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(320f, 64f);
        item.GetComponent<Image>().color = color;
        caption = CreateLabel(item.transform, "Label", Vector2.zero,
            Vector2.zero, 30f);
        RectTransform labelRect = (RectTransform)caption.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.pivot = new Vector2(0.5f, 0.5f);
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        return item.GetComponent<Button>();
    }
}
