using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using UnityEngine;

public interface IUACardDetailPresenter
{
    void ShowDetail(string definitionId);
}

public interface IUAReadOnlyCardInspector
{
    bool IsOpen { get; }
    string ViewerKey { get; }
    void OpenDefinitions(string viewerKey, string title,
        IReadOnlyList<string> definitionIds);
    void OpenUnderCards(string viewerKey, string title,
        IReadOnlyList<UAUnderCardViewerItem> items);
    void ShowDetail(string definitionId);
    void Close();
}

public sealed class UAUnderCardViewerItem
{
    public UAUnderCardViewerItem(string definitionId, bool showCardBack)
    {
        DefinitionId = definitionId;
        ShowCardBack = showCardBack;
    }

    public string DefinitionId { get; }
    public bool ShowCardBack { get; }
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
        IEnumerable<UAEffectCardCandidate> candidates,
        string description = null, string confirmText = null,
        string cancelText = null, string operationId = null)
    {
        SessionId = sessionId;
        OperationId = string.IsNullOrWhiteSpace(operationId)
            ? sessionId : operationId;
        Title = title;
        Description = description ?? string.Empty;
        ConfirmText = confirmText ?? string.Empty;
        CancelText = cancelText ?? string.Empty;
        MinimumSelections = minimumSelections;
        MaximumSelections = maximumSelections;
        AllowCancel = allowCancel;
        ShowSelectionOrder = showSelectionOrder;
        Candidates = new ReadOnlyCollection<UAEffectCardCandidate>(
            (candidates ?? Array.Empty<UAEffectCardCandidate>()).ToArray());
    }

    public string SessionId { get; }
    public string OperationId { get; }
    public string Title { get; }
    public string Description { get; }
    public string ConfirmText { get; }
    public string CancelText { get; }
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

public interface IUAEffectCardSelectionAnimationSource
{
    bool TryGetCandidateVisual(string token, out GameObject visual);
    Transform AnimationRoot { get; }
}

internal readonly struct UAReturnToDeckSelectionVisual
{
    internal UAReturnToDeckSelectionVisual(int candidateIndex,
        string presentationKey, GameObject visual)
    {
        CandidateIndex = candidateIndex;
        PresentationKey = presentationKey;
        Visual = visual;
    }

    internal int CandidateIndex { get; }
    internal string PresentationKey { get; }
    internal GameObject Visual { get; }
}

public readonly struct UAEffectOptionSelectionItem
{
    public UAEffectOptionSelectionItem(string token, string text)
    {
        Token = token ?? string.Empty;
        Text = text ?? string.Empty;
    }

    public string Token { get; }
    public string Text { get; }
}

public sealed class UAEffectOptionSelectionRequest
{
    public UAEffectOptionSelectionRequest(string title,
        IEnumerable<UAEffectOptionSelectionItem> options, bool allowCancel,
        string operationId = null)
    {
        Title = title ?? string.Empty;
        Options = new ReadOnlyCollection<UAEffectOptionSelectionItem>(
            (options ?? Array.Empty<UAEffectOptionSelectionItem>()).ToArray());
        AllowCancel = allowCancel;
        OperationId = string.IsNullOrWhiteSpace(operationId)
            ? "option:" + string.Join("\u001e", Options.Select(option =>
                $"{option.Token?.Length ?? 0}:{option.Token}{option.Text?.Length ?? 0}:{option.Text}"))
            : operationId;
    }

    public string Title { get; }
    public string OperationId { get; }
    public IReadOnlyList<UAEffectOptionSelectionItem> Options { get; }
    public bool AllowCancel { get; }
}

public interface IUAEffectOptionSelectionView
{
    void Open(UAEffectOptionSelectionRequest request,
        Action<string> onSelected, Action onCancel);
    void SetInteractionEnabled(bool enabled);
    void Close();
}

public readonly struct UAPublicZoneCardView
{
    public UAPublicZoneCardView(string instanceId, string definitionId,
        bool canActivate)
    {
        InstanceId = instanceId;
        DefinitionId = definitionId;
        CanActivate = canActivate;
    }

    public string InstanceId { get; }
    public string DefinitionId { get; }
    public bool CanActivate { get; }
}

public sealed class UAPublicZonePanelView
{
    public UAPublicZonePanelView(int deckCount, int graveyardCount,
        int removedCount,
        IEnumerable<UAPublicZoneCardView> graveyardCards,
        IEnumerable<string> removedDefinitionIds)
    {
        DeckCount = deckCount;
        GraveyardCount = graveyardCount;
        RemovedCount = removedCount;
        GraveyardCards = new ReadOnlyCollection<UAPublicZoneCardView>(
            (graveyardCards ?? Array.Empty<UAPublicZoneCardView>()).ToArray());
        GraveyardDefinitionIds = Copy(GraveyardCards.Select(card =>
            card.DefinitionId));
        RemovedDefinitionIds = Copy(removedDefinitionIds);
    }

    public UAPublicZonePanelView(int deckCount, int graveyardCount,
        int removedCount,
        IEnumerable<string> graveyardDefinitionIds,
        IEnumerable<string> removedDefinitionIds)
        : this(deckCount, graveyardCount, removedCount,
            (graveyardDefinitionIds ?? Array.Empty<string>()).Select(
                definitionId => new UAPublicZoneCardView(
                    string.Empty, definitionId, false)),
            removedDefinitionIds)
    {
    }

    public int DeckCount { get; }
    public int GraveyardCount { get; }
    public int RemovedCount { get; }
    public IReadOnlyList<UAPublicZoneCardView> GraveyardCards { get; }
    public IReadOnlyList<string> GraveyardDefinitionIds { get; }
    public IReadOnlyList<string> RemovedDefinitionIds { get; }

    private static IReadOnlyList<string> Copy(IEnumerable<string> source) =>
        new ReadOnlyCollection<string>((source ?? Array.Empty<string>())
            .Where(value => !string.IsNullOrWhiteSpace(value)).ToArray());
}

public interface IUAAuthoritativeZonePanelView
{
    void Apply(UAPublicZonePanelView view);
}
