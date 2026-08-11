using UnityEngine;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine.UI;
using FYP.UA.MatchCore;

public class UABattleManager : BaseBattleManager<UACardTemplate>
{
    [Header("Authoritative Presentation")]
    [SerializeField] private UAInputCommandAdapter inputCommandAdapter;

    public UAInputCommandAdapter InputCommandAdapter => inputCommandAdapter;

    public bool IsAuthoritativePresentation =>
        inputCommandAdapter != null && inputCommandAdapter.AuthoritativeMode;

    [Header("UA 核心组件接入")]
    public UADeckManager uaDeckManager;      // 拖入场景中的 UADeckManager 组件
    public string deckNameToLoad = "我的主打卡组"; // 你在组卡界面保存的卡组 JSON 文件名（不需要加 .json 后缀）
    public Transform playerLifeArea; // 【新绑定的血区/生命区】

    [Header("战场运行时数据")]
    [SerializeField] private List<string> runtimeDeck = new List<string>(); // 战场上实际用来抽牌的洗牌后卡组
    private UATopDeckTransaction topDeckTransaction;

    [Header("Runtime Zones")]
    [SerializeField] private List<UACardTemplate> graveyardCards = new();
    [SerializeField] private List<UACardTemplate> removeAreaCards = new();

    public event System.Action OnZoneChanged;

    public int DeckCount => runtimeDeck.Count;
    public int GraveyardCount => graveyardCards.Count;
    public int RemoveAreaCount => removeAreaCards.Count;

    protected override void Update()
    {
        if (IsAuthoritativePresentation)
        {
            if (Input.GetKeyDown(KeyCode.Return))
                inputCommandAdapter.RequestInitialization();
            if (Input.GetKeyDown(KeyCode.Space))
                inputCommandAdapter.RequestDraw();
            return;
        }

        // 【按回车键 Enter】：初始化对战
        if (Input.GetKeyDown(KeyCode.Return))
        {
            InitializeMatch();
        }

        // 【按空格键 Space】：回合常规抽牌
        if (Input.GetKeyDown(KeyCode.Space))
        {
            DrawSingleCard();
        }
    }

    /// <summary>
    /// 初始化比赛：加载、洗牌、发开局手牌
    /// </summary>
    public void InitializeMatch()
    {
        if (IsAuthoritativePresentation)
        {
            inputCommandAdapter.RequestInitialization();
            return;
        }

        if (uaDeckManager == null)
        {
            Debug.LogError("[战场] 未绑定 UADeckManager，无法加载真实卡组！");
            return;
        }

        bool loadSuccess = false;
        string errorMessage = "";

        // 1. 【核心修复】：优先读取你在项目工程里手动存放的 Assets/Decks/UA/ 文件夹
        string editorDeckPath = Path.Combine(Application.dataPath, "Decks", "UA", deckNameToLoad + ".json");

        if (File.Exists(editorDeckPath))
        {
            try
            {
                string json = File.ReadAllText(editorDeckPath);
                DeckSaveData saveData = JsonConvert.DeserializeObject<DeckSaveData>(json);

                if (saveData != null && saveData.CardIds != null)
                {
                    // 将读取到的真实卡牌ID列表强行注入给 uaDeckManager
                    uaDeckManager.deckList = new List<string>(saveData.CardIds);
                    Debug.Log($"[战场] 成功从项目工程 [Assets] 路径成功加载真实卡组【{deckNameToLoad}】，共 {uaDeckManager.deckList.Count} 张牌！");
                    loadSuccess = true;
                }
            }
            catch (System.Exception e)
            {
                errorMessage = $"解析 Assets 卡组 JSON 失败: {e.Message}";
            }
        }

        // 2. 如果在 Assets 文件夹里没找到（比如未来打包发布后），则走原本的系统存盘路径
        if (!loadSuccess)
        {
            loadSuccess = uaDeckManager.LoadDeck(deckNameToLoad, out errorMessage);
        }

        // 3. 只有成功拿到卡牌数据，才允许洗牌发牌
        if (loadSuccess && uaDeckManager.deckList.Count > 0)
        {
            // 克隆一份到运行时的卡组容器，防止破坏原卡组数据
            runtimeDeck = new List<string>(uaDeckManager.deckList);

            // 洗牌
            ShuffleDeck(runtimeDeck);
            topDeckTransaction = new UATopDeckTransaction(runtimeDeck);

            // 发开局 7 张手牌
            GenerateStartingHand();
            //抽取 7 张牌作为血区
            GenerateLifeCards(7);
            OnZoneChanged?.Invoke();
        }
        else
        {
            Debug.LogError($"[战场] 加载卡组失败或卡组内牌数为0！错误原因: {errorMessage}。当前 uaDeckManager 牌数: {uaDeckManager.deckList.Count}");
        }
    }

    private void GenerateLifeCards(int amount)
    {
        // 清理原本的占位符
        foreach (Transform child in playerLifeArea) Destroy(child.gameObject);

        for (int i = 0; i < amount; i++)
        {
            if (runtimeDeck.Count == 0) break;

            string cardId = runtimeDeck[0];
            runtimeDeck.RemoveAt(0);

            UACardTemplate data = GetCardData(cardId);
            if (data == null) continue;

            // 生成新卡牌
            GameObject newCardObj = Instantiate(battleCardPrefab, playerLifeArea);

            // 1. 确保缩放正确
            newCardObj.transform.localScale = Vector3.one;

            // ??【核心新增】：将卡牌沿 Z 轴旋转 -90 度实现横置（如果想反向横置可以改为 90）
            newCardObj.transform.localRotation = Quaternion.Euler(0, 0, -90);

            UABattleCardUI cardUI = newCardObj.GetComponent<UABattleCardUI>();
            if (cardUI != null)
            {
                Sprite cardSprite = GetCardSprite(data);

                // --- 修改在这里 ---
                cardUI.Init(data, cardSprite);
                cardUI.UAInit(data); // 【核心新增】：把真实数据喂给卡牌的截留变量
                                     // ------------------

                cardUI.SetFaceDown(true); // 开启卡背

                // ??【核心新增】：告诉这张卡牌，你现在是隐藏资料，闭嘴别乱报信息！
                cardUI.SetIsHiddenInfo(true);
            }
        }
    }

    private void ShuffleDeck(List<string> deckListToShuffle)
    {
        for (int i = 0; i < deckListToShuffle.Count; i++)
        {
            string temp = deckListToShuffle[i];
            int randomIndex = Random.Range(i, deckListToShuffle.Count);
            deckListToShuffle[i] = deckListToShuffle[randomIndex];
            deckListToShuffle[randomIndex] = temp;
        }
        Debug.Log("[战场] 运行时卡组洗牌成功！");
    }

    private void GenerateStartingHand()
    {
        // 清理上一次对战可能残留在手牌区的 UI 物体
        foreach (Transform child in playerHandArea) Destroy(child.gameObject);

        // 严格抽取 7 张 
        for (int i = 0; i < 7; i++)
        {
            DrawSingleCard();
        }
    }

    /// <summary>
    /// 从当前卡组顶部抽一张牌放入手牌
    /// </summary>
    public void DrawSingleCard()
    {
        if (IsAuthoritativePresentation)
        {
            inputCommandAdapter.RequestDraw();
            return;
        }

        if (topDeckTransaction != null &&
            topDeckTransaction.HasActiveSession)
        {
            Debug.LogWarning("[战场] 正在处理牌库顶部效果，暂时不能抽牌。");
            return;
        }

        if (runtimeDeck.Count == 0)
        {
            Debug.LogWarning("[战场] 牌库已经抽空了！");
            return;
        }

        string cardId = runtimeDeck[0];
        UACardTemplate data = GetCardData(cardId);
        if (data == null)
        {
            Debug.LogError($"[战场] 核心数据库中找不到 ID 为 {cardId} 的卡牌数据！");
            return;
        }

        if (!TryCreateCardInPlayerHand(
                data,
                out _,
                out string creationError))
        {
            Debug.LogError(
                $"[战场] 无法将卡牌 {cardId} 加入手牌: {creationError}");
            return;
        }

        runtimeDeck.RemoveAt(0);
        OnZoneChanged?.Invoke();
    }

    private bool TryCreateCardInPlayerHand(
        UACardTemplate data,
        out GameObject createdObject,
        out string error)
    {
        createdObject = null;
        error = null;

        if (data == null)
        {
            error = "Cannot add a null card to hand.";
            return false;
        }

        if (battleCardPrefab == null || playerHandArea == null)
        {
            error = "Battle card prefab or player hand area is not assigned.";
            return false;
        }

        try
        {
            createdObject = Instantiate(battleCardPrefab, playerHandArea);
            UABattleCardUI cardUI =
                createdObject.GetComponent<UABattleCardUI>();

            if (cardUI == null)
            {
                Destroy(createdObject);
                createdObject = null;
                error = "Battle card prefab has no UABattleCardUI.";
                return false;
            }

            Sprite cardSprite = GetCardSprite(data);
            cardUI.Init(data, cardSprite);
            cardUI.UAInit(data);
            return true;
        }
        catch (System.Exception exception)
        {
            if (createdObject != null)
                Destroy(createdObject);

            createdObject = null;
            error = exception.Message;
            return false;
        }
    }

    // --- 实现基类要求的抽象接口 ---
    protected override UACardTemplate GetCardData(string cardId)
    {
        return UACardDatabase.Instance.GetCardData(cardId);
    }

    public UACardTemplate GetRuntimeCardData(string cardId)
    {
        return GetCardData(cardId);
    }

    public bool IsTopDeckLookActive =>
        topDeckTransaction != null &&
        topDeckTransaction.HasActiveSession;

    public UATopDeckLookSession BeginTopDeckLook(int amount)
    {
        if (IsAuthoritativePresentation)
        {
            throw new System.InvalidOperationException(
                "Top-deck choices are driven by authoritative EffectSession commands.");
        }

        EnsureTopDeckTransaction();
        UATopDeckLookSession session = topDeckTransaction.Begin(amount);

        try
        {
            foreach (UATopDeckCardRef cardRef in session.Cards)
            {
                if (GetCardData(cardRef.CardId) != null)
                    continue;

                throw new System.InvalidOperationException(
                    $"牌库中的卡牌数据不存在: {cardRef.CardId}");
            }
        }
        catch
        {
            topDeckTransaction.Cancel(session);
            throw;
        }

        return session;
    }

    public bool TryCommitTopDeckLook(
        UATopDeckLookSession session,
        IReadOnlyList<UATopDeckCardRef> outsideCards,
        IReadOnlyList<UATopDeckCardRef> orderedTopCards,
        out string error)
    {
        if (IsAuthoritativePresentation)
        {
            error = "Top-deck choices are authoritative command intents.";
            return false;
        }

        EnsureTopDeckTransaction();

        if (!topDeckTransaction.TryCommit(
                session,
                outsideCards,
                orderedTopCards,
                out UATopDeckCommitResult result,
                out error))
        {
            return false;
        }

        foreach (string cardId in result.OutsideCardIds)
        {
            UACardTemplate cardData = GetCardData(cardId);
            if (cardData != null)
                graveyardCards.Add(cardData);
        }

        OnZoneChanged?.Invoke();
        return true;
    }

    public bool TryCommitTopDeckSearch(
        UATopDeckSearchCommitRequest request,
        out string error)
    {
        if (IsAuthoritativePresentation)
        {
            error = "Top-deck searches are authoritative command intents.";
            return false;
        }

        EnsureTopDeckTransaction();
        UATopDeckSearchCommitWorkflow workflow = new(
            runtimeDeck,
            topDeckTransaction,
            GetCardData,
            ValidateTopDeckSearchHandDependencies,
            CreateTopDeckSearchHandObject,
            DestroyTopDeckSearchHandObject);

        if (!workflow.TryCommit(request, out error))
            return false;

        OnZoneChanged?.Invoke();
        return true;
    }

    private string ValidateTopDeckSearchHandDependencies()
    {
        if (battleCardPrefab == null || playerHandArea == null)
        {
            return
                "Battle card prefab or player hand area is not assigned.";
        }

        if (battleCardPrefab.GetComponent<UABattleCardUI>() == null)
            return "Battle card prefab has no UABattleCardUI.";

        return null;
    }

    private UATopDeckSearchHandObjectCreation
        CreateTopDeckSearchHandObject(UACardTemplate data)
    {
        if (TryCreateCardInPlayerHand(
                data,
                out GameObject createdObject,
                out string error))
        {
            return UATopDeckSearchHandObjectCreation.Succeeded(
                createdObject);
        }

        return UATopDeckSearchHandObjectCreation.Failed(
            error,
            createdObject);
    }

    private void DestroyTopDeckSearchHandObject(object createdObject)
    {
        if (createdObject is GameObject gameObject)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }

    public bool CancelTopDeckLook(UATopDeckLookSession session)
    {
        if (IsAuthoritativePresentation)
            return false;

        return topDeckTransaction != null &&
               topDeckTransaction.Cancel(session);
    }

    private void EnsureTopDeckTransaction()
    {
        if (topDeckTransaction == null)
            topDeckTransaction = new UATopDeckTransaction(runtimeDeck);
    }

    protected override Sprite GetCardSprite(UACardTemplate data)
    {
        return UACardDatabase.Instance.GetCardSprite(data.ImageUrl);
    }

    public List<UABattleCardUI> GetHandCards()
    {
        List<UABattleCardUI> handCards = new();

        foreach (Transform child in playerHandArea)
        {
            UABattleCardUI card = child.GetComponent<UABattleCardUI>();

            if (card != null)
                handCards.Add(card);
        }

        return handCards;
    }

    public void DiscardHandCard(UABattleCardUI card)
    {
        MoveHandCardToGraveyard(card);
    }

    public IReadOnlyList<UACardTemplate> GetGraveyardCards()
    {
        return graveyardCards;
    }

    public IReadOnlyList<UACardTemplate> GetRemoveAreaCards()
    {
        return removeAreaCards;
    }

    public void MoveHandCardToGraveyard(UABattleCardUI card)
    {
        if (IsAuthoritativePresentation)
            return;

        if (card == null || card.CardData == null)
            return;

        graveyardCards.Add(card.CardData);

        Debug.Log($"[Battle] Sent to Graveyard: {card.CardData.CardId} / {card.CardData.Name}");

        Destroy(card.gameObject);
        OnZoneChanged?.Invoke();
    }

    public void MoveCardToRemoveArea(UACardTemplate cardData)
    {
        if (IsAuthoritativePresentation)
            return;

        if (cardData == null)
            return;

        removeAreaCards.Add(cardData);

        Debug.Log($"[Battle] Sent to Remove Area: {cardData.CardId} / {cardData.Name}");

        OnZoneChanged?.Invoke();
    }

    public void NotifyZoneChanged()
    {
        if (IsAuthoritativePresentation)
            return;

        OnZoneChanged?.Invoke();
    }

    [SerializeField] private Transform playerFieldArea;
    [SerializeField] private Transform opponentFieldArea;
    public List<UABattleCardUI> GetFieldCards(UATargetOwner owner)
    {
        List<UABattleCardUI> cards = new();

        if (owner == UATargetOwner.Self || owner == UATargetOwner.Any)
            CollectFieldCards(playerFieldArea, cards);

        if (owner == UATargetOwner.Opponent || owner == UATargetOwner.Any)
            CollectFieldCards(opponentFieldArea, cards);

        return cards;
    }

    private void CollectFieldCards(Transform root, List<UABattleCardUI> cards)
    {
        if (root == null)
            return;

        // ? 核心修复：改用 GetComponentsInChildren（复数，带 s）
        // 它会强力搜索 root 节点下方所有的子孙物体，把所有的 UABattleCardUI 全部抓成一个数组
        UABattleCardUI[] foundCards = root.GetComponentsInChildren<UABattleCardUI>();

        if (foundCards != null)
        {
            // 一次性把数组里所有的卡牌全部加进你的总列表中
            cards.AddRange(foundCards);
        }
    }


    //移动卡牌

    [Header("Line Areas")]
    [SerializeField] private Transform playerFrontLineArea;
    [SerializeField] private Transform playerEnergyLineArea;
    [SerializeField] private Transform opponentFrontLineArea;
    [SerializeField] private Transform opponentEnergyLineArea;


    private void SnapCardToSlot(UABattleCardUI card, Transform slot)
    {
        if (card == null || slot == null)
            return;

        card.transform.SetParent(slot, false);
        card.transform.SetAsLastSibling();

        LayoutElement layoutElement = card.GetComponent<LayoutElement>();
        if (layoutElement != null)
        {
            layoutElement.ignoreLayout = true;
        }

        RectTransform cardRect = card.GetComponent<RectTransform>();

        if (cardRect != null)
        {
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);

            cardRect.anchoredPosition = Vector2.zero;
            cardRect.localPosition = Vector3.zero;
            cardRect.localScale = Vector3.one;
            cardRect.localRotation = Quaternion.identity;

            cardRect.sizeDelta = new Vector2(100f, 140f);
        }
        else
        {
            card.transform.localPosition = Vector3.zero;
            card.transform.localScale = Vector3.one;
            card.transform.localRotation = Quaternion.identity;
        }
        card.GetComponent<RectTransform>().anchoredPosition = Vector2.zero;
        card.SetOnField(true);
    }

    public void PlaceCardInSlot(UABattleCardUI card, Transform slot)
    {
        if (IsAuthoritativePresentation)
        {
            string instanceId = InstanceId(card);
            if (instanceId != null)
                inputCommandAdapter.RequestPlayCharacter(
                    instanceId, TargetZone(slot));
            return;
        }

        SnapCardToSlot(card, slot);
        RecalculatePlayerEnergy();
    }

    public bool TryMoveCardToOtherLine(UABattleCardUI card)
    {
        if (IsAuthoritativePresentation)
        {
            string instanceId = InstanceId(card);
            if (instanceId != null)
                inputCommandAdapter.RequestMove(instanceId,
                    OppositeZone(card != null ? card.transform : null));
            return false;
        }

        if (card == null)
            return false;

        Transform currentLine = GetCurrentLine(card.transform);

        if (currentLine == null)
        {
            Debug.LogWarning("[BattleManager] Card is not in a movable line.");
            return false;
        }

        Transform targetLine = GetOppositeLine(currentLine);

        if (targetLine == null)
        {
            Debug.LogWarning("[BattleManager] Opposite line not found.");
            return false;
        }

        Transform emptySlot = FindEmptySlot(targetLine);

        if (emptySlot == null)
        {
            Debug.LogWarning("[BattleManager] Target line is full.");
            return false;
        }

        SnapCardToSlot(card, emptySlot);
        RecalculatePlayerEnergy();
        Debug.Log($"[BattleManager] Moved {card.CardData.Name} to {targetLine.name}.");

        return true;
    }

    private Transform GetCurrentLine(Transform cardTransform)
    {
        if (cardTransform == null)
            return null;

        if (playerFrontLineArea != null && cardTransform.IsChildOf(playerFrontLineArea))
            return playerFrontLineArea;

        if (playerEnergyLineArea != null && cardTransform.IsChildOf(playerEnergyLineArea))
            return playerEnergyLineArea;

        if (opponentFrontLineArea != null && cardTransform.IsChildOf(opponentFrontLineArea))
            return opponentFrontLineArea;

        if (opponentEnergyLineArea != null && cardTransform.IsChildOf(opponentEnergyLineArea))
            return opponentEnergyLineArea;

        return null;
    }

    private Transform GetOppositeLine(Transform currentLine)
    {
        if (currentLine == playerFrontLineArea)
            return playerEnergyLineArea;

        if (currentLine == playerEnergyLineArea)
            return playerFrontLineArea;

        if (currentLine == opponentFrontLineArea)
            return opponentEnergyLineArea;

        if (currentLine == opponentEnergyLineArea)
            return opponentFrontLineArea;

        return null;
    }

    private Transform FindEmptySlot(Transform lineRoot)
    {
        if (lineRoot == null)
            return null;

        foreach (Transform slot in lineRoot)
        {
            UABattleCardUI cardInSlot = slot.GetComponentInChildren<UABattleCardUI>(true);

            if (cardInSlot == null)
                return slot;
        }

        return null;
    }

    public void PerformGenericRaid(UABattleCardUI raidCard, UABattleCardUI baseCard, System.Action onRaidCompleted = null)
    {
        if (IsAuthoritativePresentation)
        {
            string raidId = InstanceId(raidCard);
            string targetId = InstanceId(baseCard);
            if (raidId != null && targetId != null)
                inputCommandAdapter.RequestRaid(raidId, targetId);
            return;
        }

        if (raidCard == null || baseCard == null) return;

        // 1. 状态继承 (State Inheritance)
        // 突袭卡必须继承基底卡的横竖置状态
        raidCard.IsRest = baseCard.IsRest;
        raidCard.SetRestedVisual(raidCard.IsRest);

        // 2. 逻辑数据层面的堆叠 (Data Stacking)
        raidCard.SetBaseCard(baseCard);

        // 3. 物理与 UI 层面的槽位替换 (Slot Replacement)
        Transform targetSlot = baseCard.transform.parent;

        // 将突袭卡挂载到该槽位
        SnapCardToSlot(raidCard, targetSlot);
        RecalculatePlayerEnergy();

        // 4. 处理基底卡的 UI (隐藏并作为子物体)
        baseCard.gameObject.SetActive(false);
        baseCard.transform.SetParent(raidCard.transform);

        Debug.Log($"[BattleManager] 执行突袭登场: {raidCard.CardData.Name} 叠加在 {baseCard.CardData.Name} 之上。");

        // 5. 调用完成回调，触发后续 JSON 效果
        onRaidCompleted?.Invoke();
    }


    /// <summary>
    /// 将场上的卡牌弹回手牌
    /// </summary>
    public void ReturnFieldCardToHand(UABattleCardUI card)
    {
        if (IsAuthoritativePresentation)
            return;

        if (card == null) return;

        LayoutElement layoutElement = card.GetComponent<LayoutElement>();
        if (layoutElement != null)
        {
            layoutElement.ignoreLayout = false;
        }

        card.transform.SetParent(playerHandArea);
        card.transform.localScale = Vector3.one;
        card.transform.localRotation = Quaternion.identity;
        card.SetOnField(false);
        card.SetRestedVisual(false);
        card.SetFaceDown(false);
        card.SetIsHiddenInfo(false);
        RecalculatePlayerEnergy();
        OnZoneChanged?.Invoke();
        Debug.Log($"[BattleManager] 卡牌 {card.CardData.Name} 已返回手牌");
    }

    /// <summary>
    /// 将场上的卡牌送入墓地（退场）
    /// </summary>
    public void MoveFieldCardToGraveyard(UABattleCardUI card)
    {
        if (IsAuthoritativePresentation)
            return;

        if (card == null || card.CardData == null) return;

        graveyardCards.Add(card.CardData);
        Debug.Log($"[BattleManager] 场上卡牌退场送墓: {card.CardData.CardId} / {card.CardData.Name}");

        Destroy(card.gameObject);
        RecalculatePlayerEnergy();
        OnZoneChanged?.Invoke();
    }

    //Energy
    public void RecalculatePlayerEnergy()
    {
        if (IsAuthoritativePresentation)
            return;

        List<UACardTemplate> energyCards = new();

        if (playerEnergyLineArea != null)
        {
            foreach (Transform slot in playerEnergyLineArea)
            {
                UABattleCardUI card =
                    slot.GetComponentInChildren<UABattleCardUI>(false);

                if (card != null && card.CardData != null)
                    energyCards.Add(card.CardData);
            }
        }

        if (UARuleManager.Instance != null)
        {
            UARuleManager.Instance.SetCurrentEnergyCards(energyCards);

            Debug.Log(
                "[Energy] Recalculated from Energy Line: "
                + UARuleManager.Instance.GetEnergySummary()
            );
        }
    }


    public bool TryManualMoveCardToSlot(UABattleCardUI card, Transform targetSlot)
    {
        if (IsAuthoritativePresentation)
        {
            string instanceId = InstanceId(card);
            if (instanceId != null)
                inputCommandAdapter.RequestMove(instanceId,
                    TargetZone(targetSlot));
            return false;
        }

        if (card == null || targetSlot == null)
            return false;

        if (UARuleManager.Instance == null || !UARuleManager.Instance.CanManualMoveFieldCard())
        {
            Debug.LogWarning("[Move] Field cards can only be moved during MOVE PHASE.");
            return false;
        }

        Transform sourceTransform = card.originalParent != null ? card.originalParent : card.transform;

        Transform currentLine = GetCurrentLine(sourceTransform);
        Transform targetLine = GetCurrentLine(targetSlot);

        if (currentLine == null || targetLine == null)
        {
            Debug.LogWarning("[Move] Invalid line.");
            return false;
        }

        if (currentLine == targetLine)
        {
            Debug.LogWarning("[Move] Card is already in this line.");
            return false;
        }

        if (currentLine == playerEnergyLineArea && targetLine == playerFrontLineArea)
        {
            SnapCardToSlot(card, targetSlot);
            card.MarkMovedFromEnergyToFront();
            RecalculatePlayerEnergy();
            return true;
        }

        if (currentLine == playerFrontLineArea && targetLine == playerEnergyLineArea)
        {
            if (!card.CanMoveFromFrontToEnergy())
            {
                Debug.LogWarning("[Move] This card cannot move back to Energy Line unless it has SlipStep.");
                return false;
            }

            SnapCardToSlot(card, targetSlot);
            RecalculatePlayerEnergy();
            return true;
        }

        Debug.LogWarning("[Move] This move is not allowed.");
        return false;
    }

    public void RefreshAllFieldCardsAtEndPhase()
    {
        if (IsAuthoritativePresentation)
            return;

        List<UABattleCardUI> cards = GetFieldCards(UATargetOwner.Self);

        foreach (UABattleCardUI card in cards)
        {
            if (card == null)
                continue;

            card.SetRestedVisual(false);
            card.RemoveModifiersByDuration(UAEffectDuration.UntilEndOfTurn);
            card.ClearTurnFlags();
        }

        Debug.Log("[EndPhase] All field cards are active. End of turn modifiers cleared.");
    }

    public override void DrawStartingHand()
    {
        if (IsAuthoritativePresentation)
        {
            inputCommandAdapter.RequestInitialization();
            return;
        }
        base.DrawStartingHand();
    }

    private static string InstanceId(UABattleCardUI card)
    {
        if (card == null || string.IsNullOrWhiteSpace(card.PresentationKey))
            return null;
        const string prefix = "instance:";
        return card.PresentationKey.StartsWith(prefix,
            System.StringComparison.Ordinal)
            ? card.PresentationKey.Substring(prefix.Length)
            : null;
    }

    private CardZone TargetZone(Transform target)
    {
        Transform line = GetCurrentLine(target);
        return line == playerEnergyLineArea || line == opponentEnergyLineArea
            ? CardZone.EnergyLine
            : CardZone.FrontLine;
    }

    private CardZone OppositeZone(Transform card)
    {
        Transform line = GetCurrentLine(card);
        return line == playerFrontLineArea || line == opponentFrontLineArea
            ? CardZone.EnergyLine
            : CardZone.FrontLine;
    }
}
