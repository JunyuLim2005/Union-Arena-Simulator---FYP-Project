using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using FYP.CardContent;
using FYP.UA.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class UAMyDecksUI : MonoBehaviour
{
    public TMP_InputField searchInput;
    public TMP_Dropdown seriesFilter;
    public TMP_Dropdown statusFilter;
    public TMP_Dropdown sortDropdown;
    public TMP_Text totalText;
    public TMP_Text resultText;
    public TMP_Text emptyText;
    public RectTransform grid;
    public Button tileTemplate;
    public Button createButton;
    public Button backButton;
    public Button refreshButton;
    public GameObject managementPanel;
    public Image managementArt;
    public TMP_Text managementTitle;
    public TMP_Text managementDetails;
    public Button editButton;
    public Button deleteButton;
    public Button closeButton;

    private sealed class SavedDeck
    {
        public string FileName;
        public DeckSaveData Data;
        public string Error;
        public string Series;
        public DateTime Updated;
        public UACardTemplate Cover;
        public string Name => string.IsNullOrWhiteSpace(Data?.DeckName) ? FileName : Data.DeckName;
        public int Count => Data?.CardIds?.Count ?? 0;
        public bool Complete => Error == null && Count == 50;
    }

    private readonly List<SavedDeck> decks = new List<SavedDeck>();
    private SavedDeck selected;
    private UAYesNoConfirmationDialog confirmation;
    private Action<string> loadScene = SceneManager.LoadScene;

    private void Start()
    {
        searchInput.onValueChanged.AddListener(_ => RenderDecks());
        seriesFilter.onValueChanged.AddListener(_ => RenderDecks());
        statusFilter.onValueChanged.AddListener(_ => RenderDecks());
        sortDropdown.onValueChanged.AddListener(_ => RenderDecks());
        createButton.onClick.AddListener(CreateDeck);
        backButton.onClick.AddListener(() => loadScene(UAMainMenuUI.SceneName));
        refreshButton.onClick.AddListener(Reload);
        closeButton.onClick.AddListener(CloseManagement);
        editButton.onClick.AddListener(EditSelected);
        deleteButton.onClick.AddListener(ConfirmDelete);
        Reload();
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        if (confirmation != null && confirmation.gameObject.activeSelf)
            confirmation.Hide();
        else if (managementPanel.activeSelf)
            CloseManagement();
    }

    public void Reload()
    {
        CloseManagement();
        decks.Clear();
        try
        {
            foreach (string name in UADeckFileStore.GetAllDeckNames())
                decks.Add(ReadDeck(name));
            string previousSeries = seriesFilter.options.Count == 0 ? "All series" : seriesFilter.options[seriesFilter.value].text;
            var series = new List<string> { "All series" };
            series.AddRange(decks.Select(deck => deck.Series).Where(value => !string.IsNullOrEmpty(value)).Distinct().OrderBy(value => value));
            seriesFilter.ClearOptions();
            seriesFilter.AddOptions(series);
            seriesFilter.SetValueWithoutNotify(Mathf.Max(0, series.IndexOf(previousSeries)));
            totalText.text = decks.Count.ToString("00") + "  SAVED DECKS";
            RenderDecks();
        }
        catch (Exception exception)
        {
            RenderDecks();
            emptyText.text = "Saved decks could not be read.\nCheck folder access, then select Refresh.";
            emptyText.gameObject.SetActive(true);
            ShowMessage("Saved decks unavailable", exception.Message);
        }
    }

    private SavedDeck ReadDeck(string name)
    {
        var deck = new SavedDeck { FileName = name };
        if (!UADeckFileStore.TryRead(name, out deck.Data, out string error))
            deck.Error = error;
        else if (deck.Data.GameType != "UA" || deck.Data.CardIds == null || deck.Data.CardIds.Any(string.IsNullOrWhiteSpace))
            deck.Error = "This file contains an incompatible or missing card list.";

        List<string> ids = deck.Data?.CardIds;
        if (ids != null)
        {
            string coverId = ids.Contains(deck.Data.CoverCardId) ? deck.Data.CoverCardId : ids.FirstOrDefault(id => !string.IsNullOrWhiteSpace(id));
            if (!string.IsNullOrEmpty(coverId)) deck.Cover = UACardDatabase.Instance?.GetCardData(coverId);
            string seriesId = ids.FirstOrDefault(id => !string.IsNullOrWhiteSpace(id));
            Match match = Regex.Match(seriesId ?? "", @"/([A-Z0-9]+)-");
            deck.Series = match.Success ? match.Groups[1].Value : "Unknown series";
        }
        deck.Updated = File.GetLastWriteTime(Path.Combine(UADeckFileStore.ResolveFolder(), name + ".json"));
        return deck;
    }

    public void RenderDecks()
    {
        foreach (Transform child in grid.Cast<Transform>().ToArray())
        {
            child.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }
        string query = searchInput.text.Trim();
        string series = seriesFilter.options.Count > 0 ? seriesFilter.options[seriesFilter.value].text : "All series";
        IEnumerable<SavedDeck> filtered = decks.Where(deck =>
            deck.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 &&
            (series == "All series" || series == deck.Series) &&
            (statusFilter.value == 0 || deck.Complete == (statusFilter.value == 1)));
        filtered = sortDropdown.value == 1
            ? filtered.OrderBy(deck => deck.Name, StringComparer.OrdinalIgnoreCase)
            : filtered.OrderByDescending(deck => deck.Updated).ThenBy(deck => deck.Name);
        List<SavedDeck> visible = filtered.ToList();
        resultText.text = visible.Count + (visible.Count == 1 ? " deck" : " decks") + " in your collection";
        totalText.text = decks.Count.ToString("00") + "  SAVED DECKS";
        emptyText.gameObject.SetActive(visible.Count == 0);
        emptyText.text = decks.Count == 0 ? "Your next deck starts here.\nSelect CREATE NEW DECK to begin." : "No matching decks.\nTry another name or change your filters.";
        foreach (SavedDeck deck in visible)
        {
            Button tile = Instantiate(tileTemplate, grid);
            tile.gameObject.name = "Deck - " + deck.FileName;
            tile.gameObject.SetActive(true);
            tile.transform.Find("Title").GetComponent<TMP_Text>().text = deck.Name;
            TMP_Text status = tile.transform.Find("Status").GetComponent<TMP_Text>();
            status.text = deck.Error != null ? "UNAVAILABLE" : deck.Complete ? "COMPLETE" : "INCOMPLETE";
            status.color = deck.Complete ? UAModernTheme.Accent : UAModernTheme.Danger;
            tile.transform.Find("Count").GetComponent<TMP_Text>().text = deck.Count + " / 50 cards";
            tile.transform.Find("Series").GetComponent<TMP_Text>().text = deck.Series ?? "SAVED DECK";
            tile.transform.Find("Updated").GetComponent<TMP_Text>().text = deck.Updated.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
            BindArt(tile.transform.Find("Art frame/Art").GetComponent<Image>(), deck.Cover);
            tile.onClick.AddListener(() => OpenDeck(deck.FileName));
        }
    }

    public void OpenDeck(string fileName)
    {
        selected = decks.Find(deck => deck.FileName == fileName);
        if (selected == null) return;
        managementPanel.SetActive(true);
        managementPanel.transform.SetAsLastSibling();
        managementTitle.text = selected.Name;
        managementDetails.text = selected.Error ??
            $"{selected.Count} / 50 cards\n{selected.Series}\nUpdated " + selected.Updated.ToString("dd MMM yyyy  HH:mm", CultureInfo.InvariantCulture) +
            "\n\nOpen the deck builder to edit your name, cover and card list.";
        editButton.interactable = selected.Error == null;
        BindArt(managementArt, selected.Cover);
        closeButton.Select();
    }

    private static void BindArt(Image image, UACardTemplate cover)
    {
        if (!Application.isPlaying) return;
        image.gameObject.SetActive(cover != null);
        if (cover == null) return;
        image.color = Color.white;
        CardArtBinder binder = image.GetComponent<CardArtBinder>() ?? image.gameObject.AddComponent<CardArtBinder>();
        binder.Bind(image, cover.ImageUrl);
    }

    public void CreateDeck()
    {
        UADeckEditorNavigation.Select(null);
        loadScene(UAMainMenuUI.DeckBuilderSceneName);
    }

    private void EditSelected()
    {
        if (selected == null || selected.Error != null) return;
        // Recheck the file before navigation in case it was removed while the popup was open.
        if (!UADeckFileStore.TryRead(selected.FileName, out _, out string error))
        {
            ShowMessage("Deck not loaded", error);
            return;
        }
        UADeckEditorNavigation.Select(selected.FileName);
        loadScene(UAMainMenuUI.DeckBuilderSceneName);
    }

    private void ConfirmDelete()
    {
        if (selected == null) return;
        string fileName = selected.FileName;
        EnsureConfirmation();
        confirmation.Show("Delete this deck?", "Delete \"" + selected.Name + "\" from My decks? This action cannot be undone.",
            "Delete deck", "Cancel", () =>
            {
                if (UADeckFileStore.TryDelete(fileName, out string error)) Reload();
                else ShowMessage("Deck not deleted", error);
            }, null);
    }

    private void CloseManagement()
    {
        managementPanel.SetActive(false);
        selected = null;
    }

    private void ShowMessage(string title, string message)
    {
        EnsureConfirmation();
        confirmation.ShowMessage(title, message);
    }

    private void EnsureConfirmation()
    {
        if (confirmation != null) return;
        confirmation = UAYesNoConfirmationDialog.Create(transform, "Deck confirmation");
        Transform collapse = confirmation.transform.Find("Panel/Collapse Button");
        if (collapse != null) collapse.gameObject.SetActive(false);
    }
}
