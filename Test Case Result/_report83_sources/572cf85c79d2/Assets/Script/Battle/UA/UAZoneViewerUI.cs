using System.Collections.Generic;
using UnityEngine;

public class UAZoneViewerUI : MonoBehaviour
{
    [SerializeField] private UACardSelectionModalUI modalUI;

    public void Open(string title, IReadOnlyList<UACardTemplate> cards)
    {
        if (modalUI == null)
            return;

        modalUI.OpenViewer(title, cards);
    }
}