using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;


public class UABattleCardUI : BaseBattleCardUI<UACardTemplate>, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Battle BP UI")]
    [SerializeField] private GameObject bpBadge;
    [SerializeField] private TMP_Text currentBPText;

    private bool isOnField = false;

    [Header("卡背/里侧表示")]
    public GameObject cardBackObj; // 拖入刚才建的 CardBack 物体

    [Header("状态标记")]
    private bool isHiddenInfo = false; // 默认不是隐藏资料（手牌、场上牌默认公开）

    // 提供给 BattleManager 调用的方法
    public void SetIsHiddenInfo(bool isHidden)
    {
        isHiddenInfo = isHidden; //
        RefreshBPUI();
    }

    // 控制翻面的方法
    public void SetFaceDown(bool isFaceDown)
    {
        if (cardBackObj != null) //
        {
            cardBackObj.SetActive(isFaceDown); //
        }
    }

    // 【核心修改】：在真正的左侧面板通知方法里做死死拦截！
    protected override void NotifyDetailPanel(UACardTemplate data)
    {
        //  如果当前是隐藏资料（比如在血区），直接返回，绝对不把卡牌数据透露给左侧面板！
        if (isHiddenInfo)
        {
            return;
        }

        // 只有非隐藏资料（手牌或公开卡），才允许通知 UA 专属的左侧详情面板
        if (UABattleDetailPanel.Instance != null) //
        {
            UABattleDetailPanel.Instance.ShowDetail(data); //
        }
    }

    // 原本你写的 OnPointerEnter 可以保留或者直接删掉，因为上面的 NotifyDetailPanel 已经百分百拦截了数据源
    public void OnPointerEnter(PointerEventData eventData) //
    {
        if (isHiddenInfo) return; //
    }

    // --- 拖拽所需的内部变量 ---
    [HideInInspector] public Transform originalParent; // 记住拖拽前所在的父物体（手牌区）
    private CanvasGroup canvasGroup;
    private void Awake()
    {
        // 确保卡牌身上有 CanvasGroup 组件，没有就自动加一个
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }
    public void OnBeginDrag(PointerEventData eventData)
    {
        // 1. 如果是血区等隐藏卡，不允许拖拽
        if (isHiddenInfo) return;

        // 2. 记住原本的父级（手牌区）
        originalParent = transform.parent;

        // 3. 把卡牌丢到最外层 Canvas 下，这样它渲染层级最高，不会被其他 UI 遮挡
        transform.SetParent(transform.root);

        // 4. 🔥【最重要】关闭射线检测！如果不关，鼠标永远只点在卡牌上，无法检测到底下的格子！
        canvasGroup.blocksRaycasts = false;
    }
    public void OnDrag(PointerEventData eventData)
    {
        if (isHiddenInfo) return;

        // 5. 让卡牌跟着鼠标移动
        transform.position = eventData.position;
    }
    public void OnEndDrag(PointerEventData eventData)
    {
        if (isHiddenInfo) return;

        // 6. 拖拽结束，恢复射线检测
        canvasGroup.blocksRaycasts = true;

        // 7. 如果拖拽结束时，卡牌的父物体还是最外层 Canvas（说明没拖到合法的格子里），就退回手牌区
        if (transform.parent == transform.root)
        {
            transform.SetParent(originalParent);
            // 这里可以稍微调一下位置，Layout Group 会自动重新排版
        }
    }
    //  1. 自己建一个变量，存数据
    private UACardTemplate myCardData;
    //  2. 对外公开这个属性，让格子 UAFieldSlot 可以读取
    public UACardTemplate CardData
    {
        get { return myCardData; }
    }
    //  3. 写一个 UA 专属的截留方法（不用 override，绝对不会报错！）
    public void UAInit(UACardTemplate data)
    {
        myCardData = data;
        RefreshBPUI();
    }
    private readonly List<UABattleCardModifier> modifiers = new();
    public int BaseBP
    {
        get
        {
            return CardData != null ? CardData.BP : 0;
        }
    }
    public int CurrentBP
    {
        get
        {
            int bp = BaseBP;

            foreach (UABattleCardModifier modifier in modifiers)
            {
                if (modifier.Type == UABattleCardModifierType.ModifyBP)
                {
                    bp += modifier.Value;
                }
            }

            return bp;
        }
    }

    public void AddModifier(UABattleCardModifier modifier)
    {
        if (modifier == null)
            return;

        modifiers.Add(modifier);
        RefreshBPUI();
        Debug.Log($"[BattleCard] Add modifier: {modifier.Type}, Value: {modifier.Value}, CurrentBP: {CurrentBP}");
    }

    public void RemoveModifiersByDuration(UAEffectDuration duration)
    {
        modifiers.RemoveAll(modifier => modifier.Duration == duration);
        RefreshBPUI();
        Debug.Log($"[BattleCard] Remove modifiers by duration: {duration}, CurrentBP: {CurrentBP}");
    }

    //场上显示BP
    public void SetOnField(bool value)
    {
        isOnField = value;
        RefreshBPUI();
    }

    private void RefreshBPUI()
    {
        // 只有当卡牌在场上 (isOnField) 且不是隐藏状态 (!isHiddenInfo) 时，才显示 BP UI
        bool shouldShow = isOnField && !isHiddenInfo;

        if (bpBadge != null)
        {
            bpBadge.SetActive(shouldShow);
        }

        if (currentBPText != null)
        {
            // 实时获取 CurrentBP（它会自动计算 BaseBP + 所有 Modifier 的值）
            currentBPText.text = CurrentBP.ToString();
        }
    }
}