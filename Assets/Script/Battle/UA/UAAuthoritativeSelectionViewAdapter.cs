using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class UAAuthoritativeSelectionViewAdapter : MonoBehaviour,
    IUAEffectCardSelectionView
{
    [SerializeField] private UACardSelectionModalUI modalUI;

    public void Open(UAEffectCardSelectionRequest request,
        Action<IReadOnlyList<string>> confirm, Action cancel) =>
        modalUI?.OpenAuthoritative(request, confirm, cancel);

    public void SetInteractionEnabled(bool enabled) =>
        modalUI?.SetAuthoritativeInteractionEnabled(enabled);

    public void Close() => modalUI?.CloseAuthoritative();
}
