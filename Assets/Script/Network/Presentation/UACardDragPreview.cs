using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>A local image only; the source remains the native drop payload.</summary>
public sealed class UACardDragPreview : MonoBehaviour
{
    private RectTransform layer;
    private Image image;
    private UAPresentedCardIntentRelay source;
    private UAInputCommandAdapter adapter;
    private string key;
    private PointerEventData pointer;
    private CanvasGroup sourceGroup;
    private float sourceAlpha;
    private bool sourceRaycasts;
    private Camera eventCamera;
    private Vector2 grabOffset;

    internal bool Owns(UAPresentedCardIntentRelay card) => source == card && source != null;

    internal bool Begin(UAPresentedCardIntentRelay card, UAInputCommandAdapter input,
        string presentationKey, Image face, PointerEventData data)
    {
        if (source != null || !input.CanDragCard(presentationKey))
            return false;
        Canvas canvas = GetComponent<Canvas>();
        eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null : data.pressEventCamera ?? canvas.worldCamera;
        if (layer == null)
        {
            layer = (RectTransform)new GameObject("Card Drag Layer", typeof(RectTransform),
                typeof(CanvasGroup), typeof(Canvas)).transform;
            layer.SetParent(transform, false);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            Canvas overlay = layer.GetComponent<Canvas>();
            overlay.overrideSorting = true;
            overlay.sortingOrder = canvas.sortingOrder + 100;
            CanvasGroup group = layer.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            image = new GameObject("Card Drag Preview", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(layer, false);
            image.raycastTarget = false;
        }
        layer.SetAsLastSibling();
        Vector3[] corners = new Vector3[4];
        face.rectTransform.GetWorldCorners(corners);
        Vector3 bottomLeft = layer.InverseTransformPoint(corners[0]);
        Vector3 topLeft = layer.InverseTransformPoint(corners[1]);
        Vector3 topRight = layer.InverseTransformPoint(corners[2]);
        Vector2 center = (bottomLeft + topRight) * .5f;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.sizeDelta = new Vector2(Vector3.Distance(topLeft, topRight), Vector3.Distance(bottomLeft, topLeft));
        Vector3 right = topRight - topLeft;
        rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(right.y, right.x) * Mathf.Rad2Deg);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, data.pressPosition, eventCamera, out Vector2 press);
        grabOffset = center - press;
        image.sprite = face.sprite;
        image.color = face.color;
        image.material = face.material;
        image.preserveAspect = face.preserveAspect;
        image.type = face.type;
        source = card;
        adapter = input;
        key = presentationKey;
        pointer = data;
        sourceGroup = card.GetComponent<CanvasGroup>();
        if (sourceGroup != null)
        {
            sourceAlpha = sourceGroup.alpha;
            sourceRaycasts = sourceGroup.blocksRaycasts;
            sourceGroup.alpha *= .3f;
            sourceGroup.blocksRaycasts = false;
        }
        adapter.AttackIntentStateChanged += CheckEligibility;
        adapter.IntentRejected += OnRejected;
        image.gameObject.SetActive(true);
        Move(card, data);
        return true;
    }

    internal void Move(UAPresentedCardIntentRelay card, PointerEventData data)
    {
        if (!Owns(card) || data.pointerId != pointer.pointerId)
            return;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, data.position, eventCamera, out Vector2 point))
            image.rectTransform.localPosition = point + grabOffset;
    }

    internal void End(UAPresentedCardIntentRelay card, PointerEventData data)
    {
        if (Owns(card) && data.pointerId == pointer.pointerId)
            Release(false);
    }

    internal void Cancel(UAPresentedCardIntentRelay card)
    {
        if (Owns(card)) Release(true);
    }

    private void LateUpdate() => CheckEligibility();
    private void OnDisable() => Release(true);
    private void OnRejected(string reason) => Release(true);
    private void CheckEligibility()
    {
        if (pointer != null && (source == null || !source.isActiveAndEnabled ||
            adapter == null || !adapter.CanDragCard(key)))
            Release(true);
    }

    private void Release(bool cancel)
    {
        if (pointer == null) return;
        UAInputCommandAdapter input = adapter;
        string presentationKey = key;
        if (cancel && source != null && pointer.pointerDrag == source.gameObject)
            pointer.pointerDrag = null;
        if (sourceGroup != null)
        {
            sourceGroup.alpha = sourceAlpha;
            sourceGroup.blocksRaycasts = sourceRaycasts;
        }
        if (adapter != null)
        {
            adapter.AttackIntentStateChanged -= CheckEligibility;
            adapter.IntentRejected -= OnRejected;
        }
        if (image != null) image.gameObject.SetActive(false);
        source = null;
        adapter = null;
        sourceGroup = null;
        pointer = null;
        input?.ReportCardDragEnded(presentationKey);
    }
}
