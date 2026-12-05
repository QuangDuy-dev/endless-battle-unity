using UnityEngine;

namespace EndlessBattle.Core
{
    /// <summary>
    /// Lightweight static state passing selected save slot and settings between MainMenu and Gameplay scenes.
    /// Game settings are stored separately from Save Game slots.
    /// </summary>
    public static class SaveSlotSelection
    {
        public static int SelectedSlotIndex { get; set; } = 0;
        public static bool IsNewGame { get; set; } = true;

        private const string PREF_MASTER_VOL = "EB_Setting_MasterVol";
        private const string PREF_LANGUAGE = "EB_Setting_Language";

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(PREF_MASTER_VOL, 0.8f);
            set
            {
                PlayerPrefs.SetFloat(PREF_MASTER_VOL, Mathf.Clamp01(value));
                PlayerPrefs.Save();
                AudioListener.volume = Mathf.Clamp01(value);
            }
        }

        public static string Language
        {
            get => PlayerPrefs.GetString(PREF_LANGUAGE, "vi");
            set
            {
                PlayerPrefs.SetString(PREF_LANGUAGE, string.IsNullOrEmpty(value) ? "vi" : value);
                PlayerPrefs.Save();
            }
        }

        public static void ApplySettings()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 1;
            AudioListener.volume = MasterVolume;
        }
    }
}
