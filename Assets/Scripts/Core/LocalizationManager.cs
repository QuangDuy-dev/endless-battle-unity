using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace EndlessBattle.Core
{
    /// <summary>
    /// Lightweight runtime localization service backed by StreamingAssets/Localization/{vi,en}.json.
    /// Uses Newtonsoft.Json with safe built-in fallbacks and persists language via SaveSlotSelection.Language (PlayerPrefs).
    /// </summary>
    public static class LocalizationManager
    {
        private const string LocalizationFolder = "Localization";

        public static event Action OnLanguageChanged;

        private static string currentLanguage;
        private static Dictionary<string, string> activeTable;
        private static Dictionary<string, string> dynamicViToEn;
        private static bool isInitialized;

        public static string CurrentLanguage
        {
            get
            {
                EnsureInitialized();
                return currentLanguage;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnLanguageChanged = null;
            currentLanguage = null;
            activeTable = null;
            dynamicViToEn = null;
            isInitialized = false;
        }

        public static void EnsureInitialized()
        {
            if (isInitialized && activeTable != null) return;

            string saved = SaveSlotSelection.Language;
            currentLanguage = NormalizeLangCode(saved);
            activeTable = LoadLanguageTable(currentLanguage);
            isInitialized = true;
        }

        public static string Get(string key, string fallback = null)
        {
            if (string.IsNullOrEmpty(key))
            {
                return fallback ?? string.Empty;
            }

            EnsureInitialized();
            if (activeTable != null && activeTable.TryGetValue(key, out string value) && !string.IsNullOrEmpty(value))
            {
                return value;
            }

            return fallback ?? key;
        }

        public static string Format(string key, string fallbackFormat, params object[] args)
        {
            string fmt = Get(key, fallbackFormat);
            if (args == null || args.Length == 0) return fmt;
            try
            {
                return string.Format(fmt, args);
            }
            catch (FormatException)
            {
                return fmt;
            }
        }

        public static void SetLanguage(string langCode)
        {
            string normalized = NormalizeLangCode(langCode);
            bool alreadySame = isInitialized && string.Equals(currentLanguage, normalized, StringComparison.OrdinalIgnoreCase);

            currentLanguage = normalized;
            SaveSlotSelection.Language = normalized;
            activeTable = LoadLanguageTable(normalized);
            isInitialized = true;

            if (!alreadySame)
            {
                OnLanguageChanged?.Invoke();
            }
        }

        public static void ToggleLanguage()
        {
            string next = string.Equals(CurrentLanguage, "vi", StringComparison.OrdinalIgnoreCase) ? "en" : "vi";
            SetLanguage(next);
        }

        /// <summary>
        /// Translates a raw Vietnamese data display name (skill, equipment, dungeon, theme, element)
        /// into English when CurrentLanguage is "en", without mutating ScriptableObject assets.
        /// Returns rawText unchanged in Vietnamese mode or if no mapping exists.
        /// </summary>
        public static string TranslateDynamic(string rawText)
        {
            if (string.IsNullOrEmpty(rawText)) return rawText;
            EnsureInitialized();
            if (currentLanguage != "en") return rawText;

            EnsureDynamicMapLoaded();
            string trimmed = rawText.Trim();
            if (dynamicViToEn != null && dynamicViToEn.TryGetValue(trimmed, out string translated) && !string.IsNullOrEmpty(translated))
            {
                return translated;
            }

            return rawText;
        }

        private static void EnsureDynamicMapLoaded()
        {
            if (dynamicViToEn != null) return;
            dynamicViToEn = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var viTable = LoadJsonOnly("vi");
                var enTable = LoadJsonOnly("en");
                if (viTable != null && enTable != null)
                {
                    foreach (var kv in viTable)
                    {
                        if (!kv.Key.StartsWith("dyn.", StringComparison.OrdinalIgnoreCase)) continue;
                        if (string.IsNullOrEmpty(kv.Value)) continue;
                        if (enTable.TryGetValue(kv.Key, out string enVal) && !string.IsNullOrEmpty(enVal))
                        {
                            dynamicViToEn[kv.Value.Trim()] = enVal;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LocalizationManager] Failed to build dynamic VI->EN map: {ex.Message}");
            }

            // Ensure core fallback entries exist even if StreamingAssets JSON is absent
            void AddFallback(string vi, string en)
            {
                if (!dynamicViToEn.ContainsKey(vi)) dynamicViToEn[vi] = en;
            }
            AddFallback("Lôi Trảo Quét Mây", "Cloudsweeping Lightning Claw");
            AddFallback("Thánh Đường Boss Rush I (Lv 30)", "Cathedral Boss Rush I (Lv 30)");
            AddFallback("Thánh Đường Boss Rush II (Lv 60)", "Cathedral Boss Rush II (Lv 60)");
            AddFallback("Thánh Đường Boss Rush III (Lv 90)", "Cathedral Boss Rush III (Lv 90)");
            AddFallback("Hành Lang Thánh Đường", "Cathedral Nave");
        }

        private static Dictionary<string, string> LoadJsonOnly(string langCode)
        {
            string normalized = NormalizeLangCode(langCode);

            // 1. Prefer Resources/Localization/{lang}.json (works on Android APK & WebGL / itch.io)
            var textAsset = Resources.Load<TextAsset>($"{LocalizationFolder}/{normalized}");
            if (textAsset != null && !string.IsNullOrEmpty(textAsset.text))
            {
                return JsonConvert.DeserializeObject<Dictionary<string, string>>(textAsset.text);
            }

            // 2. Fallback to StreamingAssets/Localization/{lang}.json (Editor / Standalone desktop)
            string filePath = Path.Combine(Application.streamingAssetsPath, LocalizationFolder, $"{normalized}.json");
            if (!File.Exists(filePath)) return null;
            string json = File.ReadAllText(filePath);
            return JsonConvert.DeserializeObject<Dictionary<string, string>>(json);
        }

        private static string NormalizeLangCode(string langCode)
        {
            if (string.IsNullOrWhiteSpace(langCode)) return "vi";
            return langCode.Trim().ToLowerInvariant().StartsWith("en") ? "en" : "vi";
        }

        private static Dictionary<string, string> LoadLanguageTable(string langCode)
        {
            string normalized = NormalizeLangCode(langCode);
            var fallback = BuildFallbackTable(normalized);

            try
            {
                var parsed = LoadJsonOnly(normalized);
                if (parsed != null && parsed.Count > 0)
                {
                    foreach (var kv in parsed)
                    {
                        fallback[kv.Key] = kv.Value;
                    }
                    return fallback;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LocalizationManager] Failed to load '{normalized}.json': {ex.Message}. Using built-in fallback.");
            }

            return fallback;
        }

        private static Dictionary<string, string> BuildFallbackTable(string langCode)
        {
            if (langCode == "en")
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["lang.code"] = "en",
                    ["lang.toggle_label"] = "Language: English",
                    ["common.close"] = "Close",
                    ["mainmenu.play"] = "PLAY",
                    ["mainmenu.new_game"] = "New Game",
                    ["mainmenu.settings"] = "Settings",
                    ["mainmenu.quit"] = "Quit",
                    ["settings.system_title"] = "SYSTEM SETTINGS",
                    ["settings.options_header"] = "Options",
                    ["settings.audio_header"] = "Audio",
                    ["settings.master_volume"] = "Master Volume:",
                    ["settings.language"] = "Language: English",
                    ["settings.save_progress"] = "Save Progress",
                    ["settings.save_success"] = "Progress Saved!",
                    ["settings.pause"] = "Pause",
                    ["settings.resume"] = "Resume",
                    ["settings.back_to_menu"] = "Main Menu",
                    ["travelbook.hud_button"] = "BOOK",
                    ["travelbook.dungeon_button"] = "DUNGEONS",
                    ["travelbook.tab_bag"] = "EQUIPMENT",
                    ["travelbook.tab_talent"] = "TALENTS",
                    ["travelbook.tab_settings"] = "SETTINGS",
                    ["travelbook.tab_hero"] = "HERO INFO",
                    ["loading.transition_label"] = "Loading...",
                    ["loading.tap_to_continue"] = "Tap anywhere to start",
                    ["hud.gold"] = "Gold",
                    ["hud.hp"] = "HP",
                    ["hud.lv"] = "Lv"
                };
            }

            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["lang.code"] = "vi",
                ["lang.toggle_label"] = "Ngôn ngữ: Tiếng Việt",
                ["common.close"] = "Đóng",
                ["mainmenu.play"] = "BẮT ĐẦU",
                ["mainmenu.new_game"] = "Chơi Mới",
                ["mainmenu.settings"] = "Cài Đặt",
                ["mainmenu.quit"] = "Thoát",
                ["settings.system_title"] = "CÀI ĐẶT HỆ THỐNG",
                ["settings.options_header"] = "Tùy Chọn",
                ["settings.audio_header"] = "Âm Thanh",
                ["settings.master_volume"] = "Âm lượng tổng:",
                ["settings.language"] = "Ngôn ngữ: Tiếng Việt",
                ["settings.save_progress"] = "Lưu Tiến Trình",
                ["settings.save_success"] = "Đã lưu tiến trình!",
                ["settings.pause"] = "Tạm Dừng",
                ["settings.resume"] = "Tiếp Tục",
                ["settings.back_to_menu"] = "Về Menu Chính",
                ["travelbook.hud_button"] = "SỔ TAY",
                ["travelbook.dungeon_button"] = "PHỤ BẢN",
                ["travelbook.tab_bag"] = "TRANG BỊ",
                ["travelbook.tab_talent"] = "THIÊN PHÚ",
                ["travelbook.tab_settings"] = "CÀI ĐẶT",
                ["travelbook.tab_hero"] = "THÔNG TIN HERO",
                ["loading.transition_label"] = "Đang chuyển cảnh...",
                ["loading.tap_to_continue"] = "Nhấn bất kỳ để vào game",
                ["hud.gold"] = "Vàng",
                ["hud.hp"] = "HP",
                ["hud.lv"] = "Lv"
            };
        }
    }
}
