using System;
using System.Collections.Generic;

public sealed class UATopDeckSelectionItem
{
    public UATopDeckSelectionItem(
        UATopDeckCardRef cardRef,
        UACardTemplate cardData,
        bool isSelectable = true)
    {
        CardRef = cardRef;
        CardData = cardData;
        IsSelectable = isSelectable;
    }

    public UATopDeckCardRef CardRef { get; }
    public UACardTemplate CardData { get; }
    public bool IsSelectable { get; }
}

public sealed class UATopDeckSelectionRequest
{
    public string Title;
    public string Description;
    public string ConfirmText;
    public string CancelText;

    public int MinSelectCount = 1;
    public int MaxSelectCount = 1;

    public bool AllowCancel = true;
    public bool ShowSelectionOrder = false;

    public List<UATopDeckSelectionItem> Cards = new();

    public Action<List<UATopDeckSelectionItem>> OnConfirm;
    public Action OnCancel;
}
