using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ForgottenTemple
{
    public enum GameState { Playing, Paused, Cutscene, Victory, GameOver }

    /// <summary>
    /// One per gameplay scene. Owns the game state machine (playing / paused / cutscene / victory / game over),
    /// the area intro, objectives, notifications, area transitions, restart and player profile recording.
    /// Victory and Game Over are mutually exclusive: whichever happens first locks the state.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Area")]
        public int levelIndex = 1;
        public string areaTitle = "The Temple Entrance";
        public string areaSubtitle = "Area I";
        [TextArea] public string startObjective = "Explore the temple";
        public string music = "Dungeon";
        public bool showIntroBriefing;

        [Header("UI")]
        public PauseMenuManager pauseMenu;
        public VictoryManager victoryPanel;
        public GameOverManager gameOverPanel;

        public GameState State { get; private set; } = GameState.Playing;
        /// <summary>Set by the walkthrough recorder so a stray Esc cannot interrupt a recording.</summary>
        public static bool IgnorePauseKey;
        public bool IsPlaying => State == GameState.Playing;
        public string CurrentObjective { get; private set; }

        float recordedPlayTime;

        public const string BriefingText =
            "You have entered the Forgotten Temple. The entrance is sealed. Find three Ancient Keys, defeat the Guardian and claim the Heart of Eternity before the temple consumes its secrets forever.";

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            GameSession.EnsureForLevel(levelIndex);
            GameSession.SaveCheckpoint();
            recordedPlayTime = GameSession.PlayTime;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            SetCursorLocked(true);
            AudioManager.Instance.PlayMusic(music);
            SetObjective(startObjective);
            if (HUDManager.Instance != null) HUDManager.Instance.ShowAreaTitle(areaSubtitle, areaTitle);
            if (showIntroBriefing && !GameSession.IntroShown) StartCoroutine(BriefingRoutine());
        }

        IEnumerator BriefingRoutine()
        {
            State = GameState.Cutscene;
            GameSession.IntroShown = true;
            if (HUDManager.Instance != null) yield return HUDManager.Instance.ShowBriefing(BriefingText);
            if (State == GameState.Cutscene) State = GameState.Playing;
        }

        void Update()
        {
            if (State == GameState.Playing) GameSession.PlayTime += Time.deltaTime;

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !IgnorePauseKey)
            {
                if (State == GameState.Playing) Pause();
                else if (State == GameState.Paused && pauseMenu != null) pauseMenu.Back();
            }

            // Re-lock the cursor if the window regains focus while playing.
            if (State == GameState.Playing && Cursor.lockState != CursorLockMode.Locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);
        }

        public static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        // ------------------------------------------------------------- objectives & messages
        public void SetObjective(string text)
        {
            CurrentObjective = text;
            if (HUDManager.Instance != null) HUDManager.Instance.SetObjective(text);
        }

        public void Notify(string text, Color? color = null)
        {
            if (HUDManager.Instance != null) HUDManager.Instance.Notify(text, color ?? UIStyle.Gold);
        }

        // ------------------------------------------------------------- pause
        public void Pause()
        {
            if (State != GameState.Playing) return;
            State = GameState.Paused;
            Time.timeScale = 0f;
            SetCursorLocked(false);
            if (pauseMenu != null) pauseMenu.Show();
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            State = GameState.Playing;
            Time.timeScale = 1f;
            SetCursorLocked(true);
            if (pauseMenu != null) pauseMenu.Hide();
        }

        // ------------------------------------------------------------- cutscenes
        public void BeginCutscene()
        {
            if (State == GameState.Playing) State = GameState.Cutscene;
            if (HUDManager.Instance != null) HUDManager.Instance.SetPrompt(null);
        }

        public void EndCutscene()
        {
            if (State == GameState.Cutscene) State = GameState.Playing;
        }

        // ------------------------------------------------------------- flow
        /// <summary>Moves to the next area, keeping all progress.</summary>
        public void CompleteArea(string nextScene, string loadingTitle)
        {
            if (State == GameState.Victory || State == GameState.GameOver) return;
            State = GameState.Cutscene;
            RecordPlayTime(false, false);
            SceneLoader.Load(nextScene, loadingTitle);
        }

        /// <summary>Restarts the current area with the progress the player had when entering it.</summary>
        public void RestartArea()
        {
            RecordPlayTime(false, false);
            GameSession.RestoreCheckpoint();
            SceneLoader.Load(SceneManager.GetActiveScene().name, areaTitle);
        }

        public void PlayAgain()
        {
            GameSession.NewRun(GameSession.PlayerName);
            SaveManager.RegisterRunStarted();
            SceneLoader.Load(Scenes.Area1, "The Temple Entrance");
        }

        public void GoToMainMenu()
        {
            if (State != GameState.Victory && State != GameState.GameOver) RecordPlayTime(false, false);
            GameSession.EndRun();
            SceneLoader.Load(Scenes.MainMenu, "Secrets of the Jungle Temple");
        }

        public void QuitGame()
        {
            if (State != GameState.Victory && State != GameState.GameOver) RecordPlayTime(false, false);
            SaveManager.Flush();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void PlayerDied()
        {
            if (State == GameState.Victory || State == GameState.GameOver) return;
            State = GameState.GameOver;
            StartCoroutine(GameOverRoutine());
        }

        IEnumerator GameOverRoutine()
        {
            bool newBest = RecordPlayTime(false, true);
            AudioManager.Instance.FadeOutMusic(1.5f);
            yield return new WaitForSeconds(1.8f);
            AudioManager.Instance.Play("GameOver");
            SetCursorLocked(false);
            if (HUDManager.Instance != null) HUDManager.Instance.SetVisible(false);
            if (gameOverPanel != null) gameOverPanel.Show("The temple has claimed another soul...", newBest);
        }

        public void TriggerVictory()
        {
            if (State == GameState.Victory || State == GameState.GameOver) return;
            State = GameState.Victory;
            GameSession.ArtifactClaimed = true;
            bool newBest = RecordPlayTime(true, true);
            GameSession.EndRun();
            AudioManager.Instance.Play("Victory");
            SetCursorLocked(false);
            if (HUDManager.Instance != null) HUDManager.Instance.SetVisible(false);
            if (victoryPanel != null) victoryPanel.Show(newBest);
        }

        /// <summary>Adds play time to the profile; optionally records the score. Returns true on a new best score.</summary>
        bool RecordPlayTime(bool completed, bool recordScore)
        {
            float delta = Mathf.Max(0, GameSession.PlayTime - recordedPlayTime);
            recordedPlayTime = GameSession.PlayTime;
            return SaveManager.RecordRunEnd(recordScore ? GameSession.Score : 0, delta, completed);
        }
    }
}
