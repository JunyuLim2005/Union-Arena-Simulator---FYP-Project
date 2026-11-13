using TMPro;
using UnityEngine;

namespace FYP.UA.Presentation
{
    // TMP's fixed popup order (30000) is below the battle settings overlay.
    public sealed class UASettingsDropdown : TMP_Dropdown
    {
        protected override GameObject CreateDropdownList(GameObject template)
        {
            GameObject list = base.CreateDropdownList(template);
            Canvas parentCanvas = GetComponentInParent<Canvas>();
            list.GetComponent<Canvas>().sortingOrder = Mathf.Max(30000, parentCanvas.sortingOrder + 2);
            return list;
        }
    }
}
