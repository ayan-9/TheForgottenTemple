using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ForgottenTemple
{
    /// <summary>Victory panel: title, subtitle, explorer profile, final score, keys, boss status, time, best score.</summary>
    public class VictoryManager : MonoBehaviour
    {
        public CanvasGroup panel;
        public Text titleText, subtitleText, statsText, scoreText, bestText;
        public Button playAgainButton, mainMenuButton, exitButton;

        void Awake()
        {
            PanelAnim.Hide(panel);
            playAgainButton.onClick.AddListener(() => GameManager.Instance.PlayAgain());
            mainMenuButton.onClick.AddListener(() => GameManager.Instance.GoToMainMenu());
            exitButton.onClick.AddListener(() => GameManager.Instance.QuitGame());
        }

        public void Show(bool newBest)
        {
            titleText.text = "VICTORY!";
            subtitleText.text = "The Heart of Eternity Has Been Claimed!";
            statsText.text =
                $"Explorer:  {GameSession.PlayerName}\n" +
                $"Ancient Keys:  {GameSession.KeyCount} / 3\n" +
                $"Joker Guardian:  {(GameSession.BossDefeated ? "DEFEATED" : "Alive")}\n" +
                $"Time:  {SaveManager.FormatTime(GameSession.PlayTime)}\n" +
                $"Status:  EXPEDITION COMPLETE";
            bestText.text = newBest ? "NEW BEST SCORE!" : $"Best Score:  {SaveManager.BestScore:N0}";
            bestText.color = newBest ? UIStyle.Cyan : UIStyle.Parchment;
            StartCoroutine(Reveal());
        }

        IEnumerator Reveal()
        {
            yield return PanelAnim.Show(panel, 0.8f);
            // Count the score up.
            int target = GameSession.Score;
            for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime)
            {
                scoreText.text = $"FINAL SCORE  {Mathf.RoundToInt(Mathf.Lerp(0, target, t / 1.6f)):N0}";
                yield return null;
            }
            scoreText.text = $"FINAL SCORE  {target:N0}";
        }
    }
}
