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
    public Button useCoverButton;

    [Header("Your deck")]
    public Image deckProgressFill;
    public TMP_Text deckCompletionText;
    public TMP_Text deckBreakdownText;
    public TMP_Text deckEmptyText;

    private readonly List<string> seriesTokens = new List<string> { "All" };
    private readonly List<string> traitTokens = new List<string> { "All" };
    private readonly Dictionary<string, string> traitAliases = new Dictionary<string, string>();

    private bool isDeckModified = false;
    private UAYesNoConfirmationDialog saveErrorDialog;
    private string loadedDeckName;
    private string originalDisplayName;
    private string coverCardId;
    private UACardTemplate selectedCard;
    private bool openedFromCollection;
    private System.Action<string> loadScene = UnityEngine.SceneManagement.SceneManager.LoadScene;

    private void OnDisable() => saveErrorDialog?.Hide();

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
            savedDecksDropdown.onValueChanged.AddListener(delegate { OnLoadDeck(); });
        if (deleteDeckButton != null) deleteDeckButton.onClick.AddListener(OnDeleteDeck);

        FYP.UA.Presentation.UASceneBackButton back = FindFirstObjectByType<FYP.UA.Presentation.UASceneBackButton>();
        if (back != null) back.BackRequested = ReturnToMyDecks;
        if (useCoverButton != null) useCoverButton.onClick.AddListener(UseSelectedCover);

        openedFromCollection = UADeckEditorNavigation.TryTake(out string requestedName);
        if (openedFromCollection)
        {
            if (savedDecksDropdown != null) savedDecksDropdown.gameObject.SetActive(false);
            if (deleteDeckButton != null) deleteDeckButton.gameObject.SetActive(false);
            if (requestedName != null)
                LoadDeckWithFeedback(requestedName);
            else
            {
                deckManager.deckList.Clear();
                loadedDeckName = null;
                originalDisplayName = "Untitled deck";
                deckNameInput.SetTextWithoutNotify(originalDisplayName);
                RefreshDeckUI();
            }
        }
        else RefreshSavedDecksList();
        UpdateCoverButton();
        if (selectedCard == null && bigCardImage != null) bigCardImage.color = Color.clear;
    }

    protected override IEnumerable<UACardTemplate> GetCardTemplates() => UACardDatabase.Instance.Templates.Values;

    protected override string GetFormattedEffect(UACardTemplate data) => UACardDisplayText.FormatDetails(data);

    public override void ShowCardDetail(UACardTemplate data)
    {
        selectedCard = data;
        base.ShowCardDetail(data);
        if (cardNameText != null) cardNameText.text = UACardDisplayText.Resolve(data).Name;
        UpdateCoverButton();
    }

    private void UseSelectedCover()
    {
        if (selectedCard == null) return;
        if (!deckManager.deckList.Contains(selectedCard.CardId))
        {
            ShowDeckMessage("Cover not changed", "Add this card to your deck before using it as the cover.");
            return;
        }
        coverCardId = selectedCard.CardId;
        isDeckModified = true;
        UpdateCoverButton();
    }

    private void UpdateCoverButton()
    {
        if (useCoverButton == null) return;
        useCoverButton.interactable = selectedCard != null;
        TMP_Text label = useCoverButton.GetComponentInChildren<TMP_Text>();
        if (label != null) label.text = selectedCard != null && selectedCard.CardId == coverCardId ? "Current cover" : "Use as cover";
    }

    public void ReturnToMyDecks()
    {
        bool nameChanged = deckNameInput != null && deckNameInput.text.Trim() != (originalDisplayName ?? loadedDeckName ?? "");
        if (!isDeckModified && !nameChanged)
        {
            loadScene(UADeckEditorNavigation.CollectionSceneName);
            return;
        }
        ShowDeckMessage("Leave without saving?", "Your changes have not been saved.", false);
        saveErrorDialog.Show("Leave without saving?", "Your changes have not been saved.",
            "Discard changes", "Keep editing", () => loadScene(UADeckEditorNavigation.CollectionSceneName), null);
        ((RectTransform)saveErrorDialog.transform.Find("Panel/Yes Button")).anchoredPosition = new Vector2(-178, -346);
        ((RectTransform)saveErrorDialog.transform.Find("Panel/No Button")).anchoredPosition = new Vector2(178, -346);
        Transform collapse = saveErrorDialog.transform.Find("Panel/Collapse Button");
        if (collapse != null) collapse.gameObject.SetActive(false);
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

        bool matchSearch = UACardDisplayText.MatchesName(cardData, searchKeyword);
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
        if (UACardDatabase.Instance == null || UACardDatabase.Instance.Templates == null ||
            UACardDatabase.Instance.Templates.Count == 0)
        {
            ShowDeckMessage("Card library unavailable", "The card database is unavailable. Reload Deck Builder and try again.");
            return;
        }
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

        RectTransform content = deckContentParent as RectTransform;
        Vector2 previousPosition = content != null ? content.anchoredPosition : Vector2.zero;
        foreach (Transform child in deckContentParent.Cast<Transform>().ToArray())
        {
            child.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }

        int characters = 0, events = 0, fields = 0;
        foreach (IGrouping<string, string> copies in deckManager.deckList.GroupBy(id => id))
        {
            UACardTemplate data = UACardDatabase.Instance?.GetCardData(copies.Key);
            int quantity = copies.Count();
            switch (data?.CardType)
            {
                case "キャラクター": case "Character": characters += quantity; break;
                case "イベント": case "Event": events += quantity; break;
                case "フィールド": case "Field": fields += quantity; break;
            }

            GameObject entry = Instantiate(deckCardPrefab, deckContentParent);
            entry.SetActive(true);
            UADeckEntryUI entryUI = entry.GetComponent<UADeckEntryUI>();
            if (entryUI != null)
            {
                if (data != null) entryUI.Setup(data, quantity, this);
                else entryUI.SetupUnavailable(copies.Key, quantity, this);
            }
        }

        int total = deckManager.deckList.Count;
        int remaining = deckManager.MaxDeckSize - total;
        if (deckCountText != null)
        {
            deckCountText.text = $"{total} / {deckManager.MaxDeckSize}";
            deckCountText.color = remaining == 0 ? FYP.UA.Presentation.UAModernTheme.Accent :
                remaining > 0 ? new Color32(225, 195, 123, 255) : FYP.UA.Presentation.UAModernTheme.Danger;
        }
        if (deckProgressFill != null)
        {
            deckProgressFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)total / deckManager.MaxDeckSize), 1);
            deckProgressFill.color = remaining < 0 ? FYP.UA.Presentation.UAModernTheme.Danger : FYP.UA.Presentation.UAModernTheme.Accent;
        }
        if (deckCompletionText != null)
            deckCompletionText.text = remaining == 0 ? $"{total} cards · Complete card list" :
                remaining > 0 ? $"Add {remaining} more cards to complete your deck" : $"Remove {-remaining} cards to reach {deckManager.MaxDeckSize}";
        if (deckBreakdownText != null)
            deckBreakdownText.text = $"{characters} Characters  ·  {events} Events  ·  {fields} Fields\nUp to {deckManager.MaxCopiesPerCard} copies of each card.";
        if (deckEmptyText != null) deckEmptyText.gameObject.SetActive(total == 0);

        if (content != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            ScrollRect scroll = content.GetComponentInParent<ScrollRect>();
            if (scroll != null && scroll.viewport != null)
                content.anchoredPosition = new Vector2(previousPosition.x,
                    Mathf.Clamp(previousPosition.y, 0, Mathf.Max(0, content.rect.height - scroll.viewport.rect.height)));
        }
    }

    // 双击加入时调用
    public override void AddCardToDeck(string cardId)
    {
        if (deckManager == null)
        {
            ShowDeckMessage("Card not added", "The deck is unavailable. Reload Deck Builder and try again.");
            return;
        }

        bool result = deckManager.TryAddCard(cardId, out string error);
        if (result) {
            if (string.IsNullOrEmpty(coverCardId)) coverCardId = cardId;
            isDeckModified = true;  // 新增
            RefreshDeckUI();
            UpdateCoverButton();
        }
        else ShowDeckMessage("Card not added", error);
    }

    // 右键移除时调用
    public override void RemoveCardFromDeck(string cardId)
    {
        if (deckManager != null)
        {
            deckManager.RemoveCard(cardId);
            if (!deckManager.deckList.Contains(coverCardId)) coverCardId = deckManager.deckList.FirstOrDefault();
            isDeckModified = true;
            RefreshDeckUI();
            UpdateCoverButton();
        }
    }

    private void OnSaveDeck()
    {
        if (deckNameInput == null || deckManager == null)
        {
            ShowDeckMessage("Deck not saved", "The deck or name field is unavailable. Reload Deck Builder and try again.");
            return;
        }
        string newName = deckNameInput.text.Trim();
        if (string.IsNullOrEmpty(newName))
        {
            ShowDeckMessage("Deck not saved", "Enter a deck name before saving.");
            return;
        }

        string currentName = loadedDeckName;

        bool isRenamed = newName != (originalDisplayName ?? currentName);
        bool needToSave = isDeckModified || isRenamed || currentName == null;

        if (!needToSave)
        {
            if (openedFromCollection)
            {
                loadScene(UADeckEditorNavigation.CollectionSceneName);
                return;
            }
            ShowDeckMessage("Deck already saved", "There are no changes to save for this deck.", false);
            return;
        }

        if (deckManager.SaveEditedDeck(currentName, newName, coverCardId, out string error))
        {
            saveErrorDialog?.Hide();
            Debug.Log($"[存档] 保存成功: {newName}");
            isDeckModified = false;
            loadedDeckName = newName;
            originalDisplayName = newName;
            if (openedFromCollection)
            {
                loadScene(UADeckEditorNavigation.CollectionSceneName);
                return;
            }
            UpdateSavedDecksList(newName, false);
        }
        else
        {
            Debug.LogWarning($"[存档] 失败: {error}");
            ShowDeckMessage("Deck not saved", error);
        }
    }

    private void ShowDeckMessage(string title, string description, bool error = true)
    {
        if (saveErrorDialog == null)
        {
            Canvas canvas = GetComponentInParent<Canvas>() ?? FindFirstObjectByType<Canvas>();
            saveErrorDialog = UAYesNoConfirmationDialog.Create(
                canvas != null ? canvas.rootCanvas.transform : transform, "Deck save error");
        }
        saveErrorDialog.ShowMessage(title, description);
        RectTransform panel = (RectTransform)saveErrorDialog.transform.Find("Panel");
        panel.sizeDelta = new Vector2(760, 440);
        TMP_Text heading = panel.Find("Title").GetComponent<TMP_Text>();
        heading.color = error ? FYP.UA.Presentation.UAModernTheme.Danger : FYP.UA.Presentation.UAModernTheme.Accent;
        TMP_Text body = panel.Find("Description").GetComponent<TMP_Text>();
        body.rectTransform.sizeDelta = new Vector2(-80, 210);
        body.enableAutoSizing = true;
        body.fontSizeMin = 18;
        body.fontSizeMax = 26;
        body.richText = false;
        ((RectTransform)panel.Find("Yes Button")).anchoredPosition = new Vector2(0, -346);
        Transform collapse = panel.Find("Collapse Button");
        if (collapse != null) collapse.gameObject.SetActive(false);
    }

    private bool isInitializingDropdown = false;
    private bool hasSavedDecks;
    private bool HasSavedSelection => hasSavedDecks && savedDecksDropdown != null &&
        savedDecksDropdown.value >= 0 && savedDecksDropdown.value < savedDecksDropdown.options.Count;

    private void RefreshSavedDecksList() => UpdateSavedDecksList(null, true);

    private void UpdateSavedDecksList(string selectedName, bool loadSelected)
    {
        if (savedDecksDropdown == null || deckManager == null) return;

        isInitializingDropdown = true;
        try
        {
            List<string> names = SortDeckNamesByDate(deckManager.GetAllDeckNames());
            hasSavedDecks = names.Count > 0;
            savedDecksDropdown.ClearOptions();
            savedDecksDropdown.AddOptions(hasSavedDecks ? names : new List<string> { "No saved decks" });
            int selected = selectedName != null ? names.IndexOf(selectedName) : 0;
            savedDecksDropdown.SetValueWithoutNotify(Mathf.Max(0, selected));
            savedDecksDropdown.RefreshShownValue();
            if (hasSavedDecks)
            {
                if (loadSelected && !LoadDeckWithFeedback(names[savedDecksDropdown.value]))
                    RestoreLoadedSelection();
            }
            else
            {
                deckManager.deckList.Clear();
                RefreshDeckUI();
                if (deckNameInput != null) deckNameInput.text = "";
                loadedDeckName = null;
                isDeckModified = false;
            }
        }
        catch (System.Exception exception) when (exception is System.IO.IOException ||
            exception is System.UnauthorizedAccessException || exception is System.Security.SecurityException)
        {
            ShowDeckMessage("Saved decks unavailable", "The saved deck folder could not be read. Check folder access and try again.\n\n" + exception.Message);
        }
        finally
        {
            isInitializingDropdown = false;
        }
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
        if (!HasSavedSelection || deckManager == null)
        {
            ShowDeckMessage("No saved deck selected", "Select a saved deck to load.", false);
            return;
        }
        if (!LoadDeckWithFeedback(savedDecksDropdown.options[savedDecksDropdown.value].text))
            RestoreLoadedSelection();
    }

    private bool LoadDeckWithFeedback(string name)
    {
        if (!deckManager.LoadDeck(name, out string error))
        {
            ShowDeckMessage("Deck not loaded", error);
            return false;
        }
        loadedDeckName = name;
        UADeckFileStore.TryRead(name, out DeckSaveData saved, out _);
        originalDisplayName = string.IsNullOrWhiteSpace(saved?.DeckName) ? name : saved.DeckName;
        coverCardId = saved?.CoverCardId ?? deckManager.deckList.FirstOrDefault();
        if (deckNameInput != null) deckNameInput.text = originalDisplayName;
        isDeckModified = false;
        RefreshDeckUI();
        UACardTemplate cover = string.IsNullOrEmpty(coverCardId) ? null : UACardDatabase.Instance?.GetCardData(coverCardId);
        if (cover != null) ShowCardDetail(cover);
        return true;
    }

    private void RestoreLoadedSelection()
    {
        int previous = savedDecksDropdown.options.FindIndex(option => option.text == loadedDeckName);
        savedDecksDropdown.SetValueWithoutNotify(Mathf.Max(0, previous));
        savedDecksDropdown.RefreshShownValue();
    }

    private void OnDeleteDeck()
    {
        if (!HasSavedSelection || deckManager == null)
        {
            ShowDeckMessage("No saved deck selected", "Select a saved deck to delete.", false);
            return;
        }
        string name = savedDecksDropdown.options[savedDecksDropdown.value].text;
        if (!deckManager.TryDeleteDeck(name, out string error))
        {
            ShowDeckMessage("Deck not deleted", error);
            return;
        }
        deckManager.deckList.Clear();
        loadedDeckName = null;
        isDeckModified = false;

        RefreshDeckUI();
        RefreshSavedDecksList();
    }

}
