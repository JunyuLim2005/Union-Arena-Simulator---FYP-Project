using System;
using System.Collections.Generic;

public class UACardSelectionRequest
{
    public string Title;
    public string Description;
    public string ConfirmText;
    public string CancelText;

    public int MinSelectCount = 1;
    public int MaxSelectCount = 1;

    public bool AllowCancel = true;

    public List<UABattleCardUI> Cards = new();

    public Action<List<UABattleCardUI>> OnConfirm;
    public Action OnCancel;
}