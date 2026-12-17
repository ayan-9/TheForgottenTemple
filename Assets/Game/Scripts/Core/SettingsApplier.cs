using UnityEngine;

namespace ForgottenTemple
{
    /// <summary>Applies saved settings (quality, fullscreen, volumes) once when the game boots.</summary>
    public static class SettingsApplier
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyOnBoot()
        {
            ApplyAll();
        }

        public static void ApplyAll()
        {
            int q = Mathf.Clamp(SaveManager.Quality, 0, QualitySettings.names.Length - 1);
            if (QualitySettings.GetQualityLevel() != q) QualitySettings.SetQualityLevel(q, true);
#if !UNITY_EDITOR
            Screen.fullScreenMode = SaveManager.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
#endif
            AudioManager.Instance.ApplyVolumes(SaveManager.MasterVolume, SaveManager.MusicVolume, SaveManager.SfxVolume);
        }
    }
}
