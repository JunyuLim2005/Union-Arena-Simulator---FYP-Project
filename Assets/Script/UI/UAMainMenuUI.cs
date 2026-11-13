using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.UA.Presentation
{
    public sealed class UAMainMenuUI : MonoBehaviour
    {
        public const string SceneName = "UA Main Menu";
        public const string NetworkSceneName = "UA Network Bootstrap";
        public const string DeckBuilderSceneName = "UA Deck Builder Scene";
        public const string MyDecksSceneName = "UA My Decks";
        public const string SettingsSceneName = "UA Settings";
        public const string TutorialSceneName = "UA Tutorial Bootstrap";

        [SerializeField] private Button playButton;
        [SerializeField] private Button onlineBattleButton;
        [SerializeField] private Button tutorialButton;
        [SerializeField] private string onlineLobbySceneName = "UA Online Lobby";
        [SerializeField] private Button deckBuilderButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button exitButton;
        [SerializeField] private TMP_Text statusText;

        private Action<string> loadScene = SceneManager.LoadScene;
        private Action quit = QuitApplication;
        private bool wired;

        private void Awake()
        {
            WireControls();
        }

        private void WireControls()
        {
            if (wired || playButton == null || onlineBattleButton == null ||
                tutorialButton == null || deckBuilderButton == null ||
                settingsButton == null || exitButton == null)
                return;
            playButton.onClick.AddListener(() => loadScene(NetworkSceneName));
            tutorialButton.onClick.AddListener(() => loadScene(TutorialSceneName));
            onlineBattleButton.onClick.AddListener(() => loadScene(onlineLobbySceneName));
            deckBuilderButton.onClick.AddListener(
                () => loadScene(MyDecksSceneName));
            settingsButton.onClick.AddListener(() => loadScene(SettingsSceneName));
            exitButton.onClick.AddListener(() => quit());
            wired = true;
        }

        private static void QuitApplication()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void ConfigureForTests(Action<string> replacementSceneLoader,
            Action replacementQuitHandler)
        {
            loadScene = replacementSceneLoader ??
                throw new ArgumentNullException(nameof(replacementSceneLoader));
            quit = replacementQuitHandler ??
                throw new ArgumentNullException(nameof(replacementQuitHandler));
            WireControls();
        }
    }
}
