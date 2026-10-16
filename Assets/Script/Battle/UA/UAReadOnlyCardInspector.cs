using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class UAReadOnlyCardInspector : MonoBehaviour,
    IUAReadOnlyCardInspector
{
    [SerializeField] private UACardSelectionModalUI viewerModal;
    [SerializeField] private MonoBehaviour detailPresenterProvider;

    private IUACardDetailPresenter detailPresenter;

    public bool IsOpen => viewerModal != null &&
        viewerModal.gameObject.activeSelf &&
        viewerModal.CurrentViewerKey != null;
    public string ViewerKey => viewerModal == null
        ? null
        : viewerModal.CurrentViewerKey;

    private void Awake() => detailPresenter =
        detailPresenterProvider as IUACardDetailPresenter;

    public void OpenDefinitions(string viewerKey, string title,
        IReadOnlyList<string> definitionIds)
    {
        if (viewerModal != null)
            viewerModal.OpenDefinitionViewer(viewerKey, title,
                definitionIds ?? Array.Empty<string>());
    }

    public void OpenUnderCards(string viewerKey, string title,
        IReadOnlyList<UAUnderCardViewerItem> items)
    {
        if (viewerModal != null)
            viewerModal.OpenUnderCardViewer(viewerKey, title,
                items ?? Array.Empty<UAUnderCardViewerItem>());
    }

    public void ShowDetail(string definitionId)
    {
        if (!string.IsNullOrWhiteSpace(definitionId))
            detailPresenter?.ShowDetail(definitionId);
    }

    public void Close()
    {
        if (viewerModal != null)
            viewerModal.CloseAuthoritative();
    }

    private void OnDisable() => Close();
}
