using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ForgottenTemple
{
    /// <summary>
    /// Settings: master / music / sfx volume, mouse sensitivity, graphics quality and fullscreen.
    /// Every change is applied and saved immediately. Lives on an always-active object; 'panel' is the visual.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        public CanvasGroup panel;
        public Slider masterSlider, musicSlider, sfxSlider, sensitivitySlider;
        public Text masterValue, musicValue, sfxValue, sensitivityValue;
        public Dropdown qualityDropdown;
        public Toggle fullscreenToggle;
        public Button backButton;

        CanvasGroup returnTo;
        bool loading;
        public bool IsOpen => panel != null && panel.gameObject.activeSelf;

        void Awake()
        {
            PanelAnim.Hide(panel);
            qualityDropdown.ClearOptions();
            qualityDropdown.AddOptions(new List<string>(QualitySettings.names));
            masterSlider.onValueChanged.AddListener(_ => Apply());
            musicSlider.onValueChanged.AddListener(_ => Apply());
            sfxSlider.onValueChanged.AddListener(_ => Apply());
            sensitivitySlider.onValueChanged.AddListener(_ => Apply());
            qualityDropdown.onValueChanged.AddListener(q =>
            {
                if (loading) return;
                SaveManager.Quality = q; SaveManager.Flush();
                QualitySettings.SetQualityLevel(q, true);
            });
            fullscreenToggle.onValueChanged.AddListener(f =>
            {
                if (loading) return;
                SaveManager.Fullscreen = f; SaveManager.Flush();
                if (f) Screen.SetResolution(Screen.currentResolution.width, Screen.currentResolution.height, FullScreenMode.FullScreenWindow);
                else Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
            });
            backButton.onClick.AddListener(() => Close(true));
        }

        public void Open(CanvasGroup from)
        {
            returnTo = from;
            loading = true;
            masterSlider.value = SaveManager.MasterVolume;
            musicSlider.value = SaveManager.MusicVolume;
            sfxSlider.value = SaveManager.SfxVolume;
            sensitivitySlider.value = SaveManager.MouseSensitivity;
            qualityDropdown.value = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, QualitySettings.names.Length - 1);
            qualityDropdown.RefreshShownValue();
            fullscreenToggle.isOn = SaveManager.Fullscreen;
            loading = false;
            RefreshLabels();
            StartCoroutine(PanelAnim.Show(panel));
        }

        /// <summary>Closes settings; optionally re-opens the panel that opened it.</summary>
        public void Close(bool showPrevious)
        {
            PanelAnim.Hide(panel);
            if (showPrevious && returnTo != null) StartCoroutine(PanelAnim.Show(returnTo));
            returnTo = null;
        }

        void Apply()
        {
            if (loading) return;
            SaveManager.MasterVolume = masterSlider.value;
            SaveManager.MusicVolume = musicSlider.value;
            SaveManager.SfxVolume = sfxSlider.value;
            SaveManager.MouseSensitivity = sensitivitySlider.value;
            SaveManager.Flush();
            AudioManager.Instance.ApplyVolumes(masterSlider.value, musicSlider.value, sfxSlider.value);
            RefreshLabels();
        }

        void RefreshLabels()
        {
            masterValue.text = Mathf.RoundToInt(masterSlider.value * 100) + "%";
            musicValue.text = Mathf.RoundToInt(musicSlider.value * 100) + "%";
            sfxValue.text = Mathf.RoundToInt(sfxSlider.value * 100) + "%";
            sensitivityValue.text = sensitivitySlider.value.ToString("0.00") + "x";
        }
    }
}
