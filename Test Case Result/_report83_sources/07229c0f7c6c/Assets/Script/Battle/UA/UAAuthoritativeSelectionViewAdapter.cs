using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class UAAuthoritativeSelectionViewAdapter : MonoBehaviour,
    IUAEffectCardSelectionView, IUAEffectCardSelectionAnimationSource
{
    [SerializeField] private UACardSelectionModalUI modalUI;

    public void Open(UAEffectCardSelectionRequest request,
        Action<IReadOnlyList<string>> confirm, Action cancel)
    {
        if (modalUI != null)
            modalUI.OpenAuthoritative(request, confirm, cancel);
    }

    public void SetInteractionEnabled(bool enabled)
    {
        if (modalUI != null)
            modalUI.SetAuthoritativeInteractionEnabled(enabled);
    }

    public void Close()
    {
        if (modalUI != null)
            modalUI.CloseAuthoritative();
    }

    public bool TryGetCandidateVisual(string token, out GameObject visual)
    {
        visual = null;
        return modalUI != null &&
            modalUI.TryGetCandidateVisual(token, out visual);
    }

    public Transform AnimationRoot =>
        modalUI != null ? modalUI.AnimationRoot : null;
}
