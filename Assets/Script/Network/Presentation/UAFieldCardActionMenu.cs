using System;
using FYP.UA.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UAFieldCardActionMenu : MonoBehaviour
{
    private const float ButtonWidth = 120f;
    private RectTransform selectedCard;
    private Button viewDetailsButton;
    private Button inspectButton;
    private Button activateButton;
    private Button attackButton;

    public bool IsShowing => gameObject.activeSelf;

    public RectTransform SelectedCard => selectedCard;

    public static UAFieldCardActionMenu Create(Transform parent)
    {
        if (parent == null)
            throw new ArgumentNullException(nameof(parent));

        GameObject root = new GameObject("Field Card Action Menu",
            typeof(RectTransform), typeof(HorizontalLayoutGroup),
            typeof(UAFieldCardActionMenu));
        RectTransform rect = (RectTransform)root.transform;
        rect.SetParent(parent, false);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(ButtonWidth * 4f, 48f);
        HorizontalLayoutGroup layout = root.GetComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.spacing = 4f;

        UAFieldCardActionMenu menu = root.GetComponent<UAFieldCardActionMenu>();
        menu.viewDetailsButton = menu.CreateButton("View Details",
            "View details");
        menu.inspectButton = menu.CreateButton("Inspect Under Cards",
            "Inspect under cards");
        menu.activateButton = menu.CreateButton("Activate Main",
            "Activate main");
        menu.attackButton = menu.CreateButton("Attack", "Attack");
        root.SetActive(false);
        return menu;
    }

    public void Show(RectTransform target, bool canViewDetails,
        bool canInspectUnderCards, bool canActivate, bool canAttack,
        Action viewDetails, Action inspectUnderCards,
        Action activate, Action attack)
    {
        if (target == null)
        {
            Hide();
            return;
        }

        selectedCard = target;
        SetAction(viewDetailsButton, canViewDetails, viewDetails);
        SetAction(inspectButton, canInspectUnderCards, inspectUnderCards);
        SetAction(activateButton, canActivate, activate);
        SetAction(attackButton, canAttack, attack);
        if (!canViewDetails && !canInspectUnderCards &&
            !canActivate && !canAttack)
        {
            Hide();
            return;
        }

        RectTransform rect = (RectTransform)transform;
        rect.position = target.TransformPoint(new Vector3(target.rect.center.x,
            target.rect.yMax, 0f));
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    public void Hide()
    {
        selectedCard = null;
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!Input.GetMouseButtonDown(0))
            return;

        RectTransform rect = (RectTransform)transform;
        if (!RectTransformUtility.RectangleContainsScreenPoint(rect,
                Input.mousePosition) &&
            (selectedCard == null ||
             !RectTransformUtility.RectangleContainsScreenPoint(selectedCard,
                Input.mousePosition)))
            Hide();
    }

    private Button CreateButton(string name, string caption)
    {
        GameObject item = new GameObject(name, typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image), typeof(Button));
        item.transform.SetParent(transform, false);
        RectTransform rect = (RectTransform)item.transform;
        rect.sizeDelta = new Vector2(ButtonWidth, 44f);
        Image image = item.GetComponent<Image>();
        image.color = new Color(1f, 0.74f, 0.12f, 1f);
        LayoutElement layout = item.AddComponent<LayoutElement>();
        layout.preferredWidth = ButtonWidth;
        layout.preferredHeight = 44f;

        GameObject label = new GameObject("Label", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        label.transform.SetParent(item.transform, false);
        RectTransform labelRect = (RectTransform)label.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;
        TextMeshProUGUI text = label.GetComponent<TextMeshProUGUI>();
        text.text = caption;
        text.alignment = TextAlignmentOptions.Center;
        text.enableAutoSizing = true;
        text.fontSizeMin = 12f;
        text.fontSizeMax = 24f;
        text.color = Color.black;
        text.raycastTarget = false;
        Button button = item.GetComponent<Button>();
        UAModernTheme.Button(button, name == "Attack" || name == "Activate Main");
        return button;
    }

    private void SetAction(Button button, bool available, Action action)
    {
        button.onClick.RemoveAllListeners();
        button.gameObject.SetActive(available);
        if (available)
            button.onClick.AddListener(() =>
            {
                Hide();
                action?.Invoke();
            });
    }
}
