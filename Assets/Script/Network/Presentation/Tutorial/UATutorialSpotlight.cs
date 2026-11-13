using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Raycast blockers shade the board around one or two tutorial targets.</summary>
public sealed class UATutorialSpotlight : MonoBehaviour
{
    private static readonly Color DefaultBorderColor = new Color(.96f, .73f, .25f, 1);
    [SerializeField] private RectTransform[] blockers = new RectTransform[4];
    [SerializeField] private RectTransform border;
    private readonly List<RectTransform> extraBlockers = new();
    private readonly List<Rect> shadedAreas = new();
    private readonly Vector3[] corners = new Vector3[4];
    private RectTransform secondaryBorder;
    private bool raycastBlocking = true;
    public event Action ShadedClicked;

    private void Awake()
    {
        if (blockers == null || blockers.Length != 4 || border == null)
            throw new InvalidOperationException("Tutorial spotlight references are missing.");
        foreach (RectTransform blocker in blockers)
        {
            if (blocker == null || blocker.GetComponent<Button>() == null)
                throw new InvalidOperationException("Tutorial spotlight blocker is missing.");
            blocker.GetComponent<Button>().onClick.AddListener(() => ShadedClicked?.Invoke());
        }
    }

    public void Render(RectTransform target, RectTransform coach, RectTransform secondaryTarget = null,
        Color? focusColor = null, Color? secondaryFocusColor = null)
    {
        Rect bounds = ((RectTransform)transform).rect;
        if (coach != null)
        {
            Vector2 size = Vector2.Min(new Vector2(500, 620), bounds.size - Vector2.one * 48);
            float x = bounds.xMin + 24;
            if (target != null && !target.IsChildOf(coach) &&
                transform.InverseTransformPoint(target.position).x < bounds.center.x)
                x = bounds.xMax - 24 - size.x;
            Place(coach, new Rect(x, bounds.yMax - 24 - size.y, size.x, size.y));
        }
        border.gameObject.SetActive(target != null);
        if (secondaryBorder != null) secondaryBorder.gameObject.SetActive(false);
        foreach (RectTransform blocker in extraBlockers) blocker.gameObject.SetActive(false);
        if (target == null)
        {
            Place(blockers[0], bounds);
            for (int i = 1; i < blockers.Length; i++) blockers[i].gameObject.SetActive(false);
        }
        else
        {
            Rect focus = TargetRect(target, bounds);
            shadedAreas.Clear();
            shadedAreas.Add(Rect.MinMaxRect(bounds.xMin, bounds.yMin, focus.xMin, bounds.yMax));
            shadedAreas.Add(Rect.MinMaxRect(focus.xMax, bounds.yMin, bounds.xMax, bounds.yMax));
            shadedAreas.Add(Rect.MinMaxRect(focus.xMin, focus.yMax, focus.xMax, bounds.yMax));
            shadedAreas.Add(Rect.MinMaxRect(focus.xMin, bounds.yMin, focus.xMax, focus.yMin));
            PlaceBorder(border, focus, focusColor ?? DefaultBorderColor);
            if (secondaryTarget != null)
            {
                Rect second = TargetRect(secondaryTarget, bounds);
                // Subtract the second hole from the existing shade without overlapping masks.
                for (int i = shadedAreas.Count - 1; i >= 0; i--)
                {
                    Rect area = shadedAreas[i];
                    if (!area.Overlaps(second)) continue;
                    shadedAreas.RemoveAt(i);
                    float left = Mathf.Max(area.xMin, second.xMin);
                    float right = Mathf.Min(area.xMax, second.xMax);
                    float bottom = Mathf.Max(area.yMin, second.yMin);
                    float top = Mathf.Min(area.yMax, second.yMax);
                    shadedAreas.Add(Rect.MinMaxRect(area.xMin, area.yMin, left, area.yMax));
                    shadedAreas.Add(Rect.MinMaxRect(right, area.yMin, area.xMax, area.yMax));
                    shadedAreas.Add(Rect.MinMaxRect(left, area.yMin, right, bottom));
                    shadedAreas.Add(Rect.MinMaxRect(left, top, right, area.yMax));
                }
                if (secondaryBorder == null)
                {
                    secondaryBorder = Instantiate(border, transform);
                    secondaryBorder.name = "Secondary focus border";
                    secondaryBorder.SetSiblingIndex(border.GetSiblingIndex() + 1);
                }
                PlaceBorder(secondaryBorder, second, secondaryFocusColor ?? DefaultBorderColor);
            }
            for (int i = 0; i < shadedAreas.Count; i++)
            {
                int extra = i - blockers.Length;
                if (extra >= extraBlockers.Count && extra >= 0)
                {
                    RectTransform blocker = Instantiate(blockers[0], transform);
                    blocker.name = "Additional tutorial blocker " + extra;
                    blocker.SetSiblingIndex(border.GetSiblingIndex());
                    Button button = blocker.GetComponent<Button>();
                    button.onClick = new Button.ButtonClickedEvent();
                    button.onClick.AddListener(() => ShadedClicked?.Invoke());
                    extraBlockers.Add(blocker);
                }
                RectTransform shade = i < blockers.Length ? blockers[i] : extraBlockers[extra];
                Place(shade, shadedAreas[i]);
                shade.GetComponent<Image>().raycastTarget = raycastBlocking;
            }
            for (int i = shadedAreas.Count; i < blockers.Length; i++) blockers[i].gameObject.SetActive(false);
        }
    }

    public void SetRaycastBlocking(bool blocking)
    {
        raycastBlocking = blocking;
        foreach (RectTransform blocker in blockers)
            blocker.GetComponent<Image>().raycastTarget = blocking;
        foreach (RectTransform blocker in extraBlockers)
            blocker.GetComponent<Image>().raycastTarget = blocking;
    }

    public void RenderOpenBoard(RectTransform coach)
    {
        Render(null, coach);
        foreach (RectTransform blocker in blockers) blocker.gameObject.SetActive(false);
        foreach (RectTransform blocker in extraBlockers) blocker.gameObject.SetActive(false);
    }

    private Rect TargetRect(RectTransform target, Rect bounds)
    {
        target.GetWorldCorners(corners);
        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (Vector3 corner in corners)
        {
            Vector2 local = transform.InverseTransformPoint(corner);
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }
        min = Vector2.Max(bounds.min, Vector2.Min(bounds.max, min));
        max = Vector2.Max(min, Vector2.Min(bounds.max, max));
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private static void PlaceBorder(RectTransform outline, Rect focus, Color color)
    {
        Place(outline, Rect.MinMaxRect(focus.xMin - 8, focus.yMin - 8, focus.xMax + 8, focus.yMax + 8));
        foreach (Image edge in outline.GetComponentsInChildren<Image>(true))
            if (edge.transform != outline) edge.color = color;
    }

    private static void Place(RectTransform rect, Rect area)
    {
        rect.gameObject.SetActive(true);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = area.min - ((RectTransform)rect.parent).rect.center;
        rect.sizeDelta = area.size;
    }
}
