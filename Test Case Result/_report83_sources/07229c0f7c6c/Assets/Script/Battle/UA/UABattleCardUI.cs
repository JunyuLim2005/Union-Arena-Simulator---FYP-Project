using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;
using System;


public class UABattleCardUI : BaseBattleCardUI<UACardTemplate>,
    IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Battle BP UI")]
    [SerializeField] private GameObject bpBadge;
    [SerializeField] private TMP_Text currentBPText;

    private bool isOnField = false;
    public bool IsRest = false;

    private bool canDragThisOperation = false;

    public event Action<UABattleCardUI> ClickIntent;
    public event Action<UABattleCardUI> BeginDragIntent;
    public event Action<UABattleCardUI> DragIntent;
    public event Action<UABattleCardUI> EndDragIntent;

    public string PresentationKey { get; private set; }

    public bool IsOnField => isOnField;

    [Header("卡背/里侧表示")]
    public GameObject cardBackObj; // 拖入刚才建的 CardBack 物体

    [Header("状态标记")]
    private bool isHiddenInfo = false; // 默认不是隐藏资料（手牌、场上牌默认公开）

    public bool MovedFromEnergyToFrontThisTurn { get; private set; }

    public bool IsActive => !IsRest;

    public void SetIsHiddenInfo(bool isHidden)
    {
        isHiddenInfo = isHidden; //
        RefreshBPUI();
    }

    public void SetFaceDown(bool isFaceDown)
    {
        if (cardBackObj != null) //
        {
            cardBackObj.SetActive(isFaceDown); //
        }
    }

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

    public override void OnPointerEnter(PointerEventData eventData)
    {
        if (isHiddenInfo)
            return;

        NotifyDetailPanel(CardData);

        if (isOnField)
            return;

        transform.localScale = new Vector3(1.2f, 1.2f, 1.2f);
        transform.localPosition += new Vector3(0f, 20f, 0f);
    }

    public override void OnPointerExit(PointerEventData eventData)
    {
        if (isHiddenInfo)
            return;

        if (isOnField)
        {
            transform.localScale = Vector3.one;
            return;
        }

        transform.localScale = Vector3.one;
        transform.localPosition -= new Vector3(0f, 20f, 0f);
    }
    [HideInInspector] public Transform originalParent; 
    private CanvasGroup canvasGroup;
    private void Awake()
    {
        // 确保卡牌身上有 CanvasGroup 组件，没有就自动加一个
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
    }

    public void SetPresentationKey(string presentationKey)
    {
        PresentationKey = presentationKey;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        ClickIntent?.Invoke(this);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        BeginDragIntent?.Invoke(this);
        if (UAInputCommandAdapter.IsAuthoritativeScene)
            return;

        canDragThisOperation = false;

        if (isHiddenInfo)
            return;

        if (isOnField && (UARuleManager.Instance == null || !UARuleManager.Instance.CanManualMoveFieldCard()))
        {
            Debug.Log("[Move] Field cards can only be moved during MOVE PHASE.");
            return;
        }

        canDragThisOperation = true;

        originalParent = transform.parent;
        transform.SetParent(transform.root);
        canvasGroup.blocksRaycasts = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        DragIntent?.Invoke(this);
        if (UAInputCommandAdapter.IsAuthoritativeScene)
            return;

        if (!canDragThisOperation)
            return;

        transform.position = eventData.position;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        EndDragIntent?.Invoke(this);
        if (UAInputCommandAdapter.IsAuthoritativeScene)
            return;

        if (!canDragThisOperation)
            return;

        canvasGroup.blocksRaycasts = true;

        if (transform.parent == transform.root)
        {
            transform.SetParent(originalParent);
            transform.localPosition = Vector3.zero;
        }

        canDragThisOperation = false;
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
        SetRestedVisual(false);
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

    public bool HasKeyword(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return false;

        bool hasKeyword = false;

        foreach (UABattleCardModifier modifier in modifiers)
        {
            if (modifier == null)
                continue;

            if (!string.Equals(modifier.Keyword, keyword, System.StringComparison.OrdinalIgnoreCase))
                continue;

            if (modifier.Type == UABattleCardModifierType.GainKeyword)
                hasKeyword = true;

            if (modifier.Type == UABattleCardModifierType.LoseKeyword)
                hasKeyword = false;
        }

        return hasKeyword;
    }

    public void GainKeyword(string keyword, UAEffectDuration duration, string sourceRuleId)
    {
        AddModifier(new UABattleCardModifier
        {
            Type = UABattleCardModifierType.GainKeyword,
            Keyword = keyword,
            Duration = duration,
            SourceRuleId = sourceRuleId
        });
    }

    public void LoseKeyword(string keyword, UAEffectDuration duration, string sourceRuleId)
    {
        AddModifier(new UABattleCardModifier
        {
            Type = UABattleCardModifierType.LoseKeyword,
            Keyword = keyword,
            Duration = duration,
            SourceRuleId = sourceRuleId
        });
    }

    public bool CanBlock(UABattleCardUI attacker)
    {
        foreach (UABattleCardModifier modifier in modifiers)
        {
            if (modifier == null)
                continue;

            if (modifier.Type != UABattleCardModifierType.BlockRestriction)
                continue;

            if (modifier.BlockRestrictionType == UABlockRestrictionType.CannotBlockAlways)
                return false;

            int attackerBP = attacker != null ? attacker.CurrentBP : 0;

            if (modifier.BlockRestrictionType == UABlockRestrictionType.CannotBlockIfAttackerBPAboveOrEqual &&
                modifier.MinBP >= 0 &&
                attackerBP >= modifier.MinBP)
            {
                return false;
            }

            if (modifier.BlockRestrictionType == UABlockRestrictionType.CannotBlockIfAttackerBPBelowOrEqual &&
                modifier.MaxBP >= 0 &&
                attackerBP <= modifier.MaxBP)
            {
                return false;
            }
        }

        return true;
    }

    public bool ShouldPreventNextActive()
    {
        foreach (UABattleCardModifier modifier in modifiers)
        {
            if (modifier != null && modifier.Type == UABattleCardModifierType.PreventNextActive)
                return true;
        }

        return false;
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

    public void SetRestedVisual(bool rested)
    {
        IsRest = rested;
        if (cardImage == null)
            return;

        RectTransform imageRect = cardImage.rectTransform;
        imageRect.localRotation = rested
            ? Quaternion.Euler(0f, 0f, 90f)
            : Quaternion.identity;
    }

    public List<UABattleCardUI> UnderneathCards = new List<UABattleCardUI>();

    /// <summary>
    /// 将目标卡牌压入本卡底部
    /// </summary>
    public void SetBaseCard(UABattleCardUI baseCard)
    {
        if (baseCard == null) return;

        // 应对连续突袭的情况：如果基底卡底下还有卡，一并继承过来
        if (baseCard.UnderneathCards.Count > 0)
        {
            UnderneathCards.AddRange(baseCard.UnderneathCards);
        }

        // 将当前的基底卡加入列表
        UnderneathCards.Add(baseCard);
    }

    public void MarkMovedFromEnergyToFront()
    {
        MovedFromEnergyToFrontThisTurn = true;
    }

    public void ClearTurnFlags()
    {
        MovedFromEnergyToFrontThisTurn = false;
    }

    public bool CanMoveFromFrontToEnergy()
    {
        if (!MovedFromEnergyToFrontThisTurn)
            return true;

        return HasKeyword("SlipStep");
    }
}
