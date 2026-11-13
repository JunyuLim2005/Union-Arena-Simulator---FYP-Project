using UnityEngine;
using UnityEngine.EventSystems;

public class UACardUI : BaseCardUI<UACardTemplate>
{
    protected override void OnSetupCustomUI(UACardTemplate cardData) { }

    public override void OnPointerClick(PointerEventData eventData)
    {
        base.OnPointerClick(eventData);
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            // 如果你想做右键移除卡组功能可以写在这里
        }
    }
}