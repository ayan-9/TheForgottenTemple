using UnityEngine;
using UnityEngine.UI;

namespace ForgottenTemple
{
    /// <summary>Game Over panel: message, final score, Retry (restart area), Main Menu, Exit.</summary>
    public class GameOverManager : MonoBehaviour
    {
        public CanvasGroup panel;
        public Text titleText, messageText, scoreText, bestText;
        public Button retryButton, mainMenuButton, exitButton;

        void Awake()
        {
            PanelAnim.Hide(panel);
            retryButton.onClick.AddListener(() => GameManager.Instance.RestartArea());
            mainMenuButton.onClick.AddListener(() => GameManager.Instance.GoToMainMenu());
            exitButton.onClick.AddListener(() => GameManager.Instance.QuitGame());
        }

        public void Show(string message, bool newBest)
        {
            titleText.text = "GAME OVER";
            messageText.text = message;
            scoreText.text = $"FINAL SCORE  {GameSession.Score:N0}\nKeys  {GameSession.KeyCount} / 3";
            bestText.text = newBest ? "NEW BEST SCORE!" : $"Best Score:  {SaveManager.BestScore:N0}";
            StartCoroutine(PanelAnim.Show(panel, 0.8f));
        }
    }
}
