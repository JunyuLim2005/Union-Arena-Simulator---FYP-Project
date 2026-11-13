using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FYP.UA.Presentation
{
    public sealed class UASceneBackButton : MonoBehaviour
    {
        [SerializeField] private Button backButton;

        private Action<string> loadScene = SceneManager.LoadScene;
        private bool wired;
        public Action BackRequested { get; set; }

        private void Awake()
        {
            WireControl();
        }

        public void GoBack()
        {
            if (BackRequested != null)
            {
                BackRequested();
                return;
            }
            loadScene(UAMainMenuUI.SceneName);
        }

        private void WireControl()
        {
            if (wired || backButton == null)
                return;
            backButton.onClick.AddListener(GoBack);
            wired = true;
        }

        public void ConfigureForTests(Action<string> replacementSceneLoader)
        {
            loadScene = replacementSceneLoader ??
                throw new ArgumentNullException(nameof(replacementSceneLoader));
            WireControl();
        }
    }
}
