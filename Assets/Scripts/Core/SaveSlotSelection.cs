using UnityEngine;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Core
{
    /// <summary>
    /// Lightweight static state passing selected save slot, launch mode (Main vs Dungeon),
    /// and settings between MainMenu and Gameplay scenes.
    /// </summary>
    public static class SaveSlotSelection
    {
        public static int SelectedSlotIndex { get; set; } = 0;
        // Default false so pressing Play directly in Gameplay or Play on an existing slot resumes saved progress!
        public static bool IsNewGame { get; set; } = false;

        public static RoundModeType LaunchMode { get; set; } = RoundModeType.MainEndless;
        public static string SelectedDungeonRoundId { get; set; } = "";
        public static DungeonDifficultyTier SelectedDungeonDifficulty { get; set; } = DungeonDifficultyTier.Easy_Lv30;
        public static bool DungeonKeyConsumedOnEntry { get; set; } = false;

        public static void ResetToMainEndless()
        {
            LaunchMode = RoundModeType.MainEndless;
            SelectedDungeonRoundId = "";
            DungeonKeyConsumedOnEntry = false;
        }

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
