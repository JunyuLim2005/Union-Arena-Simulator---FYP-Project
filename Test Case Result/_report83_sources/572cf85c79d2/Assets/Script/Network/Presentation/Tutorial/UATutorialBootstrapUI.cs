using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FYP.UA.Presentation
{
    public sealed class UATutorialBootstrapUI : MonoBehaviour
    {
        public const string PreparingTitle = "Preparing Tutorial";
        public const string PreparingMessage = "Loading the fixed EVA lesson…";
        public const string FailureMessage = "Tutorial could not be prepared.";
        public const string BackLabel = "Back";

        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private Button backButton;
        [SerializeField] private TMP_Text backLabel;
        private Action backAction;
        private bool wired;

        private void Awake() => WireBack();

        public void ShowPreparing()
        {
            if (titleText != null) titleText.text = PreparingTitle;
            if (messageText != null) messageText.text = PreparingMessage;
            if (backLabel != null) backLabel.text = BackLabel;
        }

        public void ShowFailure(string message)
        {
            if (titleText != null) titleText.text = PreparingTitle;
            if (messageText != null) messageText.text = string.IsNullOrWhiteSpace(message)
                ? FailureMessage : message;
            if (backLabel != null) backLabel.text = BackLabel;
        }

        public void BindBack(Action action)
        {
            backAction = action ?? throw new ArgumentNullException(nameof(action));
            WireBack();
        }

        private void WireBack()
        {
            if (wired || backButton == null) return;
            backButton.onClick.AddListener(() => backAction?.Invoke());
            wired = true;
        }
    }
}
