using UnityEngine;
using UnityEngine.UI;

namespace ForgottenTemple
{
    /// <summary>Pause menu (Escape): Resume, Restart, Settings, Main Menu. Lives on an always-active object.</summary>
    public class PauseMenuManager : MonoBehaviour
    {
        public CanvasGroup panel;
        public Button resumeButton, restartButton, settingsButton, mainMenuButton;
        public SettingsMenu settings;

        void Awake()
        {
            PanelAnim.Hide(panel);
            resumeButton.onClick.AddListener(() => GameManager.Instance.Resume());
            restartButton.onClick.AddListener(() => { Hide(); GameManager.Instance.RestartArea(); });
            settingsButton.onClick.AddListener(() => { PanelAnim.Hide(panel); settings.Open(panel); });
            mainMenuButton.onClick.AddListener(() => { Hide(); GameManager.Instance.GoToMainMenu(); });
        }

        public void Show() => StartCoroutine(PanelAnim.Show(panel));

        public void Hide()
        {
            PanelAnim.Hide(panel);
            if (settings != null && settings.IsOpen) settings.Close(false);
        }

        /// <summary>Escape while paused: close settings if open, otherwise resume.</summary>
        public void Back()
        {
            if (settings != null && settings.IsOpen) settings.Close(true);
            else GameManager.Instance.Resume();
        }
    }
}
