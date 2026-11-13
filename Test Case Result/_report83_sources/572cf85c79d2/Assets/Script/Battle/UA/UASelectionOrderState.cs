using System;
using System.Collections.Generic;

public sealed class UASelectionOrderState<T>
{
    private readonly List<T> items = new();

    public IReadOnlyList<T> Items => items;
    public int Count => items.Count;

    public bool Toggle(T item, int maxCount)
    {
        int existingIndex = items.IndexOf(item);
        if (existingIndex >= 0)
        {
            items.RemoveAt(existingIndex);
            return false;
        }

        if (maxCount <= 0)
            return false;

        if (items.Count >= maxCount)
            items.RemoveAt(0);

        items.Add(item);
        return true;
    }

    public int GetOrder(T item)
    {
        int index = items.IndexOf(item);
        return index < 0 ? 0 : index + 1;
    }

    public void Clear()
    {
        items.Clear();
    }
}
