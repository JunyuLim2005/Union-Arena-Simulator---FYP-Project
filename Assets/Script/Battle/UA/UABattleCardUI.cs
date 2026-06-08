using UnityEngine;

public class UABattleCardUI : BaseBattleCardUI<UACardTemplate>
{
    protected override void NotifyDetailPanel(UACardTemplate data)
    {
        // 通知 UA 专属的左侧详情面板
        if (UABattleDetailPanel.Instance != null)
        {
            UABattleDetailPanel.Instance.ShowDetail(data);
        }
    }
}