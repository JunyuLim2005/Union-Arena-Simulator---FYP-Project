using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

public interface IUACardDetailPresenter
{
    void ShowDetail(string definitionId);
}

public readonly struct UAEffectCardCandidate
{
    public UAEffectCardCandidate(string token, string definitionId,
        string displayText)
    {
        Token = token;
        DefinitionId = definitionId;
        DisplayText = displayText;
    }

    public string Token { get; }
    public string DefinitionId { get; }
    public string DisplayText { get; }
}

public sealed class UAEffectCardSelectionRequest
{
    public UAEffectCardSelectionRequest(string sessionId, string title,
        int minimumSelections, int maximumSelections, bool allowCancel,
        bool showSelectionOrder,
        IEnumerable<UAEffectCardCandidate> candidates)
    {
        SessionId = sessionId;
        Title = title;
        MinimumSelections = minimumSelections;
        MaximumSelections = maximumSelections;
        AllowCancel = allowCancel;
        ShowSelectionOrder = showSelectionOrder;
        Candidates = new ReadOnlyCollection<UAEffectCardCandidate>(
            (candidates ?? Array.Empty<UAEffectCardCandidate>()).ToArray());
    }

    public string SessionId { get; }
    public string Title { get; }
    public int MinimumSelections { get; }
    public int MaximumSelections { get; }
    public bool AllowCancel { get; }
    public bool ShowSelectionOrder { get; }
    public IReadOnlyList<UAEffectCardCandidate> Candidates { get; }
}

public interface IUAEffectCardSelectionView
{
    void Open(UAEffectCardSelectionRequest request,
        Action<IReadOnlyList<string>> confirm, Action cancel);
    void SetInteractionEnabled(bool enabled);
    void Close();
}
