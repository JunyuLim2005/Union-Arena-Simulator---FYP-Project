using UnityEngine;
using System.Collections.Generic;
using TMPro;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine.UI;

public class UADeckBuilderUI : BaseDeckBuilderUI<UACardTemplate>
{
    [Header("UA filters")]
    public TMP_Dropdown typeDropdown;
    public TMP_Dropdown colorDropdown;
    public TMP_Dropdown energyDropdown;
    public TMP_Dropdown apDropdown;
    public TMP_Dropdown triggerDropdown;
    public TMP_Dropdown seriesDropdown;
    public TMP_Dropdown traitsDropdown;

    public UADeckManager deckManager;

    [Header("Saved decks")]
    public TMP_InputField deckNameInput;
    public Button saveDeckButton;
    public Button deleteDeckButton;
    public TMP_Dropdown savedDecksDropdown;

    private readonly List<string> seriesTokens = new List<string> { "All" };
    private readonly List<string> traitTokens = new List<string> { "All" };
    private readonly Dictionary<string, string> traitAliases = new Dictionary<string, string>();

    private bool isDeckModified = false;
    private UAYesNoConfirmationDialog saveErrorDialog;

    private void OnDestroy()
    {
        if (saveErrorDialog == null) return;
        if (Application.isPlaying)
            Destroy(saveErrorDialog.gameObject);
        else
            DestroyImmediate(saveErrorDialog.gameObject);
    }

    protected override void OnInit()
    {
        if (seriesDropdown != null)
            seriesDropdown.onValueChanged.AddListener(delegate { UpdateTraitsDropdown(); });
        InitDynamicDropdowns();

        if (saveDeckButton != null) saveDeckButton.onClick.AddListener(OnSaveDeck);

        // 删掉 loadDeckButton 的 listener，改成 dropdown 监听
        if (savedDecksDropdown != null)
            savedDecksDropdown.onValueChanged.AddListener(delegate { OnLoadDeck(); SyncDeckNameToInput(); });
        if (deleteDeckButton != null) deleteDeckButton.onClick.AddListener(OnDeleteDeck);

        RefreshSavedDecksList();
    }

    protected override IEnumerable<UACardTemplate> GetCardTemplates() => UACardDatabase.Instance.Templates.Values;

    protected override string GetFormattedEffect(UACardTemplate data)
    {
        // 1. 先把 1 到 10 的效果文本和 Trigger 完整拼接起来
        string fullEffect = "";

        if (!string.IsNullOrEmpty(data.EffectText1)) fullEffect += data.EffectText1 + "\n";
        if (!string.IsNullOrEmpty(data.EffectText2)) fullEffect += data.EffectText2 + "\n";
        if (!string.IsNullOrEmpty(data.EffectText3)) fullEffect += data.EffectText3 + "\n";
        if (!string.IsNullOrEmpty(data.EffectText4)) fullEffect += data.EffectText4 + "\n";
        if (!string.IsNullOrEmpty(data.EffectText5)) fullEffect += data.EffectText5 + "\n";
        if (!string.IsNullOrEmpty(data.EffectText6)) fullEffect += data.EffectText6 + "\n";
        if (!string.IsNullOrEmpty(data.EffectText7)) fullEffect += data.EffectText7 + "\n";
        if (!string.IsNullOrEmpty(data.EffectText8)) fullEffect += data.EffectText8 + "\n";
        if (!string.IsNullOrEmpty(data.EffectText9)) fullEffect += data.EffectText9 + "\n";
        if (!string.IsNullOrEmpty(data.EffectText10)) fullEffect += data.EffectText10 + "\n";

        if (!string.IsNullOrEmpty(data.TriggerEffect))
        {
            fullEffect += "\n[Trigger] " + data.TriggerEffect;
        }

        fullEffect = fullEffect.TrimEnd();

        // 2. 【核心合并】：组合卡牌基础信息（名字、BP、能量需求、AP消耗）与上面拼好的效果
        // 这样组卡界面的大图文本框就会和战斗面板长得一模一样了！
        string finalDisplay = $"<b>【{data.Name}】</b>\n" +
                              $"BP: {data.BP} | Energy requirement: {data.EnergyReq} | Cost: {data.APConsumption}\n\n" +
                              $"[Effect]\n{fullEffect}";

        return finalDisplay;
    }

    protected override void SetupCardUI(GameObject cardObj, UACardTemplate data)
    {
        UACardUI uiScript = cardObj.GetComponent<UACardUI>();
        if (uiScript != null) uiScript.SetupCard(data, this);
    }

    protected override bool IsCardMatchFilters(UACardTemplate cardData, string searchKeyword)
    {
        string selType = typeDropdown != null ? typeDropdown.options[typeDropdown.value].text.Trim() : "All";
        string selColor = colorDropdown != null ? colorDropdown.options[colorDropdown.value].text.Trim() : "All";
        string selEnergy = energyDropdown != null ? energyDropdown.options[energyDropdown.value].text.Trim() : "All";
        string selAP = apDropdown != null ? apDropdown.options[apDropdown.value].text.Trim() : "All";
        string selTrigger = triggerDropdown != null ? triggerDropdown.options[triggerDropdown.value].text.Trim() : "All";
        string selSeries = SelectedRawToken(seriesDropdown, seriesTokens);
        string selTrait = SelectedRawToken(traitsDropdown, traitTokens);

        string realTrigger = selTrigger.Contains("(") ? selTrigger.Split('(')[0].Trim() : selTrigger;
        string realType = selType.Contains("(") ? selType.Split('(')[0].Trim() : selType;
        string triggerToken = TriggerDataToken(realTrigger);
        string typeToken = CardTypeDataToken(realType);
        string colorToken = ColorDataToken(selColor);

        bool matchSearch = string.IsNullOrEmpty(searchKeyword) || (cardData.Name != null && cardData.Name.ToLower().Contains(searchKeyword));
        bool matchType = selType == "All" || (cardData.CardType != null && cardData.CardType.Contains(typeToken));
        bool matchSeries = selSeries == "All" || (cardData.Series != null && cardData.Series == selSeries);
        bool matchTrait = selTrait == "All" || (cardData.Traits != null &&
            cardData.Traits.Split('/').Any(trait => trait.Trim() == selTrait));

        string reqStr = cardData.EnergyReq ?? "";
        string cardColor = new string(reqStr.Where(c => !char.IsDigit(c)).ToArray());
        string cardEnergyNum = new string(reqStr.Where(char.IsDigit).ToArray());
        string cardTotalCost = new string(reqStr.TakeWhile(char.IsDigit).ToArray());
        bool matchEnergy = selEnergy == "All" || cardTotalCost == selEnergy;
        bool matchColor = selColor == "All" || cardColor.Contains(colorToken);
        bool matchAP = selAP == "All" || cardData.APConsumption.ToString() == selAP;

        bool matchTrigger = true;
        if (selTrigger != "All")
        {
            if (selTrigger == "None" || selTrigger == "No trigger" || selTrigger == "-") matchTrigger = string.IsNullOrEmpty(cardData.TriggerEffect) || cardData.TriggerEffect == "-";
            else matchTrigger = !string.IsNullOrEmpty(cardData.TriggerEffect) && cardData.TriggerEffect.Contains(triggerToken);
        }

        return matchSearch && matchType && matchColor && matchEnergy && matchAP && matchTrigger && matchSeries && matchTrait;
    }

    private static string CardTypeDataToken(string value)
    {
        switch (value)
        {
            case "Character": return "キャラクター";
            case "Field": return "フィールド";
            case "Event": return "イベント";
            case "Action point": return "アクションポイント";
            default: return value;
        }
    }

    private static string CardTypeDisplayName(string value)
    {
        switch (value)
        {
            case "キャラクター": return "Character";
            case "フィールド": return "Field";
            case "イベント": return "Event";
            case "アクションポイント": return "Action point";
            default: return value;
        }
    }

    private static string ColorDataToken(string value)
    {
        switch (value)
        {
            case "Red": return "赤";
            case "Blue": return "青";
            case "Yellow": return "黄";
            case "Purple": return "紫";
            case "Green": return "緑";
            default: return value;
        }
    }

    private static string TriggerDataToken(string value)
    {
        switch (value)
        {
            case "Get": return "ゲット";
            case "Draw": return "ドロー";
            case "Color": return "カラー";
            case "Raid": return "レイド";
            case "Special": return "スペシャル";
            case "Final": return "ファイナル";
            case "Active": return "アクティブ";
            default: return value;
        }
    }

    private void InitDynamicDropdowns()
    {
        if (UACardDatabase.Instance == null || UACardDatabase.Instance.Templates == null) return;

        HashSet<string> allSeries = new HashSet<string>();
        var seriesCodes = new Dictionary<string, string>();
        var traitCodes = new Dictionary<string, string>();
        HashSet<string> allTypes = new HashSet<string>();
        HashSet<string> allEnergies = new HashSet<string>(); // 新增

        foreach (var data in UACardDatabase.Instance.Templates.Values)
        {
            if (data != null && !string.IsNullOrEmpty(data.Series))
            {
                allSeries.Add(data.Series.Trim());
                RememberCode(seriesCodes, data.Series.Trim(), data.CardId);
            }

            if (data != null && !string.IsNullOrWhiteSpace(data.Traits))
                foreach (string trait in data.Traits.Split('/'))
                    if (!string.IsNullOrWhiteSpace(trait) && trait.Trim() != "-")
                        RememberCode(traitCodes, trait.Trim(), data.CardId);

            if (data != null && !string.IsNullOrEmpty(data.CardType) && data.CardType != "-")
                allTypes.Add(CardTypeDisplayName(data.CardType.Trim()));

            // 新增：只提取 EnergyReq 里的数字部分
            if (data != null && !string.IsNullOrEmpty(data.EnergyReq) && data.EnergyReq != "0")
            {
                string numOnly = new string(data.EnergyReq.Where(char.IsDigit).FirstOrDefault().ToString().ToCharArray());
                // 取第一个数字（总费用）
                string totalCost = new string(data.EnergyReq.TakeWhile(char.IsDigit).ToArray());
                if (!string.IsNullOrEmpty(totalCost) && totalCost != "0")
                    allEnergies.Add(totalCost);
            }
        }

        List<string> rawSeries = allSeries.OrderBy(item => item,
            System.StringComparer.Ordinal).ToList();
        seriesTokens.Clear();
        seriesTokens.Add("All");
        seriesTokens.AddRange(rawSeries);
        if (seriesDropdown != null)
        {
            seriesDropdown.ClearOptions();
            seriesDropdown.AddOptions(new List<string> { "All" }.Concat(
                BuildAliases(rawSeries, seriesCodes, "series")).ToList());
        }
        traitAliases.Clear();
        List<string> rawTraits = traitCodes.Keys.OrderBy(item => item,
            System.StringComparer.Ordinal).ToList();
        List<string> displayTraits = BuildAliases(rawTraits, traitCodes, "trait");
        for (int index = 0; index < rawTraits.Count; index++)
            traitAliases[rawTraits[index]] = displayTraits[index];
        UpdateDropdownOptions(typeDropdown, allTypes.ToList());
        UpdateDropdownOptions(energyDropdown, allEnergies.ToList()); // 新增
        UpdateTraitsDropdown();
    }

    private void UpdateTraitsDropdown()
    {
        if (UACardDatabase.Instance == null || traitsDropdown == null) return;
        string selSeries = SelectedRawToken(seriesDropdown, seriesTokens);
        string currentSelectedTrait = SelectedRawToken(traitsDropdown, traitTokens);
        HashSet<string> validTraits = new HashSet<string>();

        foreach (var data in UACardDatabase.Instance.Templates.Values)
        {
            if (selSeries == "All" || (data.Series != null && data.Series.Trim() == selSeries))
            {
                if (!string.IsNullOrEmpty(data.Traits) && data.Traits.Trim() != "-")
                {
                    string[] splitTraits = data.Traits.Split(new[] { '/' }, System.StringSplitOptions.RemoveEmptyEntries);
                    foreach (var t in splitTraits) validTraits.Add(t.Trim());
                }
            }
        }
        traitsDropdown.ClearOptions();
        List<string> options = validTraits.ToList();
        options.Sort(System.StringComparer.Ordinal);
        List<string> finalOptions = new List<string> { "All" };
        finalOptions.AddRange(options.Select(raw => traitAliases.TryGetValue(raw,
            out string alias) ? alias : raw));
        traitsDropdown.AddOptions(finalOptions);

        traitTokens.Clear();
        traitTokens.Add("All");
        traitTokens.AddRange(options);
        int newIndex = traitTokens.IndexOf(currentSelectedTrait);
        traitsDropdown.value = newIndex >= 0 ? newIndex : 0;
        traitsDropdown.RefreshShownValue();
    }

    private static string SelectedRawToken(TMP_Dropdown dropdown,
        List<string> tokens) => dropdown != null && dropdown.value >= 0 &&
        dropdown.value < tokens.Count ? tokens[dropdown.value] : "All";

    private static void RememberCode(Dictionary<string, string> codes,
        string token, string cardId)
    {
        Match match = Regex.Match(cardId ?? string.Empty,
            @"/([A-Za-z0-9]+)-");
        string code = match.Success ? match.Groups[1].Value : "UA";
        if (!codes.TryGetValue(token, out string previous) ||
            string.CompareOrdinal(code, previous) < 0)
            codes[token] = code;
    }

    private static List<string> BuildAliases(List<string> tokens,
        Dictionary<string, string> codes, string kind)
    {
        var aliases = new List<string>();
        var used = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        var ordinals = new Dictionary<string, int>();
        foreach (string raw in tokens)
        {
            string ascii = Regex.Replace(raw, @"[^\x20-\x7E]", " ");
            ascii = Regex.Replace(ascii, @"\s+", " ").Trim(' ', '-', '/');
            string code = codes[raw];
            string label = ascii;
            if (!Regex.IsMatch(ascii, "[A-Za-z]{2,}"))
            {
                if (kind == "trait")
                {
                    ordinals.TryGetValue(code, out int ordinal);
                    ordinals[code] = ++ordinal;
                    label = $"{code} trait {ordinal:00}";
                }
                else
                    label = code + " series";
            }
            string unique = label;
            for (int suffix = 2; !used.Add(unique); suffix++)
                unique = label + " " + suffix;
            aliases.Add(unique);
        }
        return aliases;
    }

    private void UpdateDropdownOptions(TMP_Dropdown dropdown, List<string> options)
    {
        if (dropdown == null) return;
        dropdown.ClearOptions();
        options.Sort((a, b) =>
        {
            int numA = int.TryParse(a, out int x) ? x : 999;
            int numB = int.TryParse(b, out int y) ? y : 999;
            return numA.CompareTo(numB);
        });
        List<string> finalOptions = new List<string> { "All" };
        finalOptions.AddRange(options);
        dropdown.AddOptions(finalOptions);
    }

    public override void ApplyFilters()
    {
        foreach (Transform child in libraryContentParent) Destroy(child.gameObject);

        string keyword = searchInput != null ? searchInput.text.ToLower().Trim() : "";

        // 判断是否选了具体系列
        bool isAllSeries = SelectedRawToken(seriesDropdown, seriesTokens) == "All";

        int count = 0;

        foreach (var data in GetCardTemplates())
        {
            if (IsCardMatchFilters(data, keyword))
            {
                // 只有在 All 状态下才限制150
                if (isAllSeries && count >= 150) break;

                GameObject newCard = Instantiate(cardPrefab, libraryContentParent);
                SetupCardUI(newCard, data);
                count++;
            }
        }
    }

    protected override void RefreshDeckUI()
    {
        if (deckContentParent == null || deckManager == null) return;

        foreach (Transform child in deckContentParent)
            Destroy(child.gameObject);

        // 直接遍历 deckList，每张卡单独一个格子
        foreach (string id in deckManager.deckList)
        {
            UACardTemplate data = UACardDatabase.Instance.GetCardData(id);
            if (data == null) continue;

            GameObject entry = Instantiate(deckCardPrefab, deckContentParent);
            UADeckEntryUI entryUI = entry.GetComponent<UADeckEntryUI>();
            if (entryUI != null)
                entryUI.Setup(data, 0, this);
        }

        if (deckCountText != null)
            deckCountText.text = $"{deckManager.deckList.Count} / {deckManager.MaxDeckSize}";
    }

    // 双击加入时调用
    public override void AddCardToDeck(string cardId)
    {
        if (deckManager == null) return;

        // 系列冲突检查，提前给出明确提示
        UACardTemplate newCard = UACardDatabase.Instance.GetCardData(cardId);
        string lockedSeries = deckManager.GetLockedSeries();

        if (newCard != null && lockedSeries != null && newCard.Series != lockedSeries)
        {
            Debug.Log($"卡组已锁定系列【{lockedSeries}】\n无法加入【{newCard.Series}】的卡牌！");
            return;
        }

        bool result = deckManager.TryAddCard(cardId);
        if (result) {
            isDeckModified = true;  // 新增
            RefreshDeckUI();
        }
        else Debug.Log("无法加入卡牌，已达上限或不符合规则");
    }

    // 右键移除时调用
    public override void RemoveCardFromDeck(string cardId)
    {
        if (deckManager != null)
        {
            deckManager.RemoveCard(cardId);
            isDeckModified = true;
            RefreshDeckUI();
        }
    }

    private void OnSaveDeck()
    {
        if (deckNameInput == null || deckManager == null) return;
        string newName = deckNameInput.text.Trim();
        if (string.IsNullOrEmpty(newName)) return;

        string currentName = savedDecksDropdown != null && savedDecksDropdown.options.Count > 0
            ? savedDecksDropdown.options[savedDecksDropdown.value].text
            : "";

        bool isRenamed = newName != currentName && hasSavedDecks;
        bool needToSave = isDeckModified || isRenamed || !hasSavedDecks;

        if (!needToSave)
        {
            Debug.Log("[存档] 卡组未变更，无需保存");
            return;
        }

        if (deckManager.SaveDeck(newName, out string error))
        {
            saveErrorDialog?.Hide();
            Debug.Log($"[存档] 保存成功: {newName}");
            isDeckModified = false;
            RefreshSavedDecksList();

            // 保存后让 dropdown 定位到刚保存的卡组
            int index = deckManager.GetAllDeckNames().IndexOf(newName);
            if (index >= 0)
            {
                isInitializingDropdown = true;
                savedDecksDropdown.value = index;
                savedDecksDropdown.RefreshShownValue();
                isInitializingDropdown = false;
            }
        }
        else
        {
            Debug.LogWarning($"[存档] 失败: {error}");
            if (saveErrorDialog == null)
            {
                Canvas canvas = GetComponentInParent<Canvas>() ??
                    FindFirstObjectByType<Canvas>();
                saveErrorDialog = UAYesNoConfirmationDialog.Create(
                    canvas != null ? canvas.transform : transform,
                    "Deck save error");
            }
            saveErrorDialog.ShowMessage("Deck not saved", error);
        }
    }

    private bool isInitializingDropdown = false;
    private bool hasSavedDecks;

    private void RefreshSavedDecksList()
    {
        if (savedDecksDropdown == null || deckManager == null) return;

        isInitializingDropdown = true;

        List<string> names = deckManager.GetAllDeckNames();
        hasSavedDecks = names.Count > 0;

        // 按文件修改时间排序，最新的排第一
        names = SortDeckNamesByDate(names);

        savedDecksDropdown.ClearOptions();
        savedDecksDropdown.AddOptions(names.Count > 0 ? names : new List<string> { "No saved decks" });

        if (hasSavedDecks)
        {
            savedDecksDropdown.SetValueWithoutNotify(0);
            savedDecksDropdown.RefreshShownValue();

            SyncDeckNameToInput();

            if (deckManager.LoadDeck(names[0], out string error))
            {
                Debug.Log($"[读档] 自动加载最新卡组: {names[0]}");
                RefreshDeckUI();
            }
            else
            {
                Debug.LogWarning($"[读档] 自动加载失败: {error}");
            }
        }
        else
        {
            savedDecksDropdown.SetValueWithoutNotify(0);
            savedDecksDropdown.RefreshShownValue();

            deckManager.deckList.Clear();
            RefreshDeckUI();

            if (deckNameInput != null)
                deckNameInput.text = "";

            isDeckModified = false;
        }

        isInitializingDropdown = false;
    }
    private List<string> SortDeckNamesByDate(List<string> names)
    {
        string folder = UADeckFileStore.ResolveFolder();
        return names.OrderByDescending(name =>
        {
            string path = System.IO.Path.Combine(folder, name + ".json");
            return System.IO.File.Exists(path)
                ? System.IO.File.GetLastWriteTime(path)
                : System.DateTime.MinValue;
        }).ToList();
    }

    private void OnLoadDeck()
    {
        if (isInitializingDropdown) return;  // 初始化中不触发
        if (savedDecksDropdown == null || deckManager == null) return;

        string name = savedDecksDropdown.options[savedDecksDropdown.value].text;
        if (!hasSavedDecks) return;

        if (deckManager.LoadDeck(name, out string error))
        {
            Debug.Log($"[读档] 成功加载卡组: {name}");
            RefreshDeckUI();
        }
        else Debug.LogWarning($"读取失败：{error}");
    }

    private void OnDeleteDeck()
    {
        if (savedDecksDropdown == null || deckManager == null) return;
        string name = savedDecksDropdown.options[savedDecksDropdown.value].text;
        if (!hasSavedDecks) return;
        
        deckManager.DeleteDeck(name);
        deckManager.deckList.Clear();

        RefreshDeckUI();
        RefreshSavedDecksList();
    }

    private void SyncDeckNameToInput()
    {
        if (deckNameInput == null || savedDecksDropdown == null) return;
        string name = savedDecksDropdown.options[savedDecksDropdown.value].text;
        if (!hasSavedDecks) return;
        deckNameInput.text = name;
        isDeckModified = false;  // 刚加载，未修改
    }
}
