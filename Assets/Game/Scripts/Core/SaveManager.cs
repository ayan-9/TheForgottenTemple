using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>
    /// Thin wrapper around PlayerPrefs. Stores the player profile (name, best score, play time, completions)
    /// and all settings. Temporary gameplay state is never written here, so restarting is always clean.
    /// </summary>
    public static class SaveManager
    {
        const string K_Name = "FT_PlayerName", K_Best = "FT_BestScore", K_TotalTime = "FT_TotalPlayTime",
                     K_Completions = "FT_Completions", K_LastScore = "FT_LastScore", K_Runs = "FT_Runs",
                     K_Master = "FT_VolMaster", K_Music = "FT_VolMusic", K_Sfx = "FT_VolSfx",
                     K_Sens = "FT_MouseSens", K_Quality = "FT_Quality", K_Fullscreen = "FT_Fullscreen";

        public static string PlayerName
        {
            get => PlayerPrefs.GetString(K_Name, "Explorer");
            set { PlayerPrefs.SetString(K_Name, value); PlayerPrefs.Save(); }
        }
        public static int BestScore => PlayerPrefs.GetInt(K_Best, 0);
        public static int LastScore => PlayerPrefs.GetInt(K_LastScore, 0);
        public static float TotalPlayTime => PlayerPrefs.GetFloat(K_TotalTime, 0f);
        public static int Completions => PlayerPrefs.GetInt(K_Completions, 0);
        public static int Runs => PlayerPrefs.GetInt(K_Runs, 0);

        public static float MasterVolume { get => PlayerPrefs.GetFloat(K_Master, 0.9f); set => PlayerPrefs.SetFloat(K_Master, value); }
        public static float MusicVolume { get => PlayerPrefs.GetFloat(K_Music, 0.6f); set => PlayerPrefs.SetFloat(K_Music, value); }
        public static float SfxVolume { get => PlayerPrefs.GetFloat(K_Sfx, 0.85f); set => PlayerPrefs.SetFloat(K_Sfx, value); }
        public static float MouseSensitivity { get => PlayerPrefs.GetFloat(K_Sens, 1f); set => PlayerPrefs.SetFloat(K_Sens, value); }
        public static int Quality { get => PlayerPrefs.GetInt(K_Quality, QualitySettings.GetQualityLevel()); set => PlayerPrefs.SetInt(K_Quality, value); }
        public static bool Fullscreen { get => PlayerPrefs.GetInt(K_Fullscreen, 1) == 1; set => PlayerPrefs.SetInt(K_Fullscreen, value ? 1 : 0); }

        public static void RegisterRunStarted()
        {
            PlayerPrefs.SetInt(K_Runs, Runs + 1);
            PlayerPrefs.Save();
        }

        /// <summary>Records the end of a run. Returns true when the score is a new best.</summary>
        public static bool RecordRunEnd(int score, float playTime, bool completed)
        {
            bool newBest = score > BestScore;
            if (newBest) PlayerPrefs.SetInt(K_Best, score);
            if (score > 0) PlayerPrefs.SetInt(K_LastScore, score);
            PlayerPrefs.SetFloat(K_TotalTime, TotalPlayTime + playTime);
            if (completed) PlayerPrefs.SetInt(K_Completions, Completions + 1);
            PlayerPrefs.Save();
            return newBest;
        }

        public static void Flush() => PlayerPrefs.Save();

        public static string FormatTime(float seconds)
        {
            int s = Mathf.FloorToInt(seconds);
            return s >= 3600 ? $"{s / 3600}:{(s / 60) % 60:00}:{s % 60:00}" : $"{s / 60:00}:{s % 60:00}";
        }
    }
}
