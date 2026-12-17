using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ForgottenTemple
{
    /// <summary>
    /// Main menu: START GAME (opens the explorer profile / name entry), SETTINGS, EXIT GAME.
    /// The profile panel shows the saved best score, total play time and completions.
    /// </summary>
    public class MainMenuManager : MonoBehaviour
    {
        public CanvasGroup mainPanel, profilePanel, titleGroup;
        public Button startButton, settingsButton, exitButton;
        public Button beginButton, backButton;
        public InputField nameInput;
        public Text profileStatsText, footerText;
        public SettingsMenu settings;

        void Awake()
        {
            Time.timeScale = 1f;
            GameManager.SetCursorLocked(false);
            PanelAnim.Hide(profilePanel);
            startButton.onClick.AddListener(OpenProfile);
            settingsButton.onClick.AddListener(() => { PanelAnim.Hide(mainPanel); settings.Open(mainPanel); });
            exitButton.onClick.AddListener(Quit);
            beginButton.onClick.AddListener(Begin);
            backButton.onClick.AddListener(() => { PanelAnim.Hide(profilePanel); StartCoroutine(PanelAnim.Show(mainPanel)); });
            nameInput.characterLimit = 18;
        }

        void Start()
        {
            AudioManager.Instance.PlayMusic("Menu", 2f);
            footerText.text = SaveManager.BestScore > 0
                ? $"Welcome back, {SaveManager.PlayerName}   |   Best Score {SaveManager.BestScore:N0}"
                : "Fundamentals of Game Development  -  CT-267";
            StartCoroutine(Intro());
        }

        IEnumerator Intro()
        {
            titleGroup.alpha = 0; mainPanel.alpha = 0;
            yield return new WaitForSecondsRealtime(0.3f);
            for (float t = 0; t < 1.5f; t += Time.unscaledDeltaTime) { titleGroup.alpha = t / 1.5f; yield return null; }
            titleGroup.alpha = 1;
            yield return PanelAnim.Show(mainPanel, 0.6f);
        }

        void OpenProfile()
        {
            nameInput.text = SaveManager.PlayerName;
            profileStatsText.text =
                $"Best Score\n<color=#E8B84A><size=34>{SaveManager.BestScore:N0}</size></color>\n\n" +
                $"Last Score:  {SaveManager.LastScore:N0}\n" +
                $"Expeditions:  {SaveManager.Runs}\n" +
                $"Completions:  {SaveManager.Completions}\n" +
                $"Total Play Time:  {SaveManager.FormatTime(SaveManager.TotalPlayTime)}";
            PanelAnim.Hide(mainPanel);
            StartCoroutine(PanelAnim.Show(profilePanel));
            nameInput.Select();
        }

        void Begin()
        {
            string n = string.IsNullOrWhiteSpace(nameInput.text) ? "Explorer" : nameInput.text.Trim();
            SaveManager.PlayerName = n;
            SaveManager.RegisterRunStarted();
            GameSession.NewRun(n);
            beginButton.interactable = false;
            SceneLoader.Load(Scenes.Area1, "The Temple Entrance");
        }

        void Quit()
        {
            SaveManager.Flush();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
