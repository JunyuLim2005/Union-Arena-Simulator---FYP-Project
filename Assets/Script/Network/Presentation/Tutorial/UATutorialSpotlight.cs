using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Four raycast blockers leave only the current tutorial target exposed.</summary>
public sealed class UATutorialSpotlight : MonoBehaviour
{
    [SerializeField] private RectTransform[] blockers = new RectTransform[4];
    [SerializeField] private RectTransform border;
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

    public void Render(RectTransform target, RectTransform coach)
    {
        Rect bounds = ((RectTransform)transform).rect;
        if (coach != null)
        {
            Vector2 size = Vector2.Min(new Vector2(500, 430), bounds.size - Vector2.one * 48);
            float x = bounds.xMin + 24;
            if (target != null && !target.IsChildOf(coach) &&
                transform.InverseTransformPoint(target.position).x < bounds.center.x)
                x = bounds.xMax - 24 - size.x;
            Place(coach, new Rect(x, bounds.yMax - 24 - size.y, size.x, size.y));
        }
        border.gameObject.SetActive(target != null);
        if (target == null)
        {
            Place(blockers[0], bounds);
            for (int i = 1; i < blockers.Length; i++) blockers[i].gameObject.SetActive(false);
        }
        else
        {
            var corners = new Vector3[4];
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
            Place(blockers[0], Rect.MinMaxRect(bounds.xMin, bounds.yMin, min.x, bounds.yMax));
            Place(blockers[1], Rect.MinMaxRect(max.x, bounds.yMin, bounds.xMax, bounds.yMax));
            Place(blockers[2], Rect.MinMaxRect(min.x, max.y, max.x, bounds.yMax));
            Place(blockers[3], Rect.MinMaxRect(min.x, bounds.yMin, max.x, min.y));
            Place(border, Rect.MinMaxRect(min.x - 8, min.y - 8, max.x + 8, max.y + 8));
        }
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
