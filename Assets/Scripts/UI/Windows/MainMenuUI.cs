using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using EndlessBattle.Core;
using EndlessBattle.Persistence;
using EndlessBattle.Visuals;

namespace EndlessBattle.UI.Windows
{
    public class MainMenuUI : MonoBehaviour
    {
        [Header("Primary Actions")]
        [SerializeField] private Button playButton;
        [SerializeField] private TextMeshProUGUI playButtonLabel;
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        [Header("Save Slots (1-3)")]
        [SerializeField] private Button[] slotButtons = new Button[3];
        [SerializeField] private TextMeshProUGUI[] slotLabels = new TextMeshProUGUI[3];
        [SerializeField] private TextMeshProUGUI selectedSlotText;

        [Header("Settings Popup")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Button settingsCloseButton;
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Button languageToggleButton;
        [SerializeField] private TextMeshProUGUI languageToggleLabel;

        public int SelectedSlotIndex { get; private set; } = 0;
        private ISaveService saveService;

        public event Action<int> OnStartGameRequested;
        public event Action<int> OnSlotSelected;

        private void Awake()
        {
            saveService = new LocalJsonSaveService();
            if (playButton != null) playButton.onClick.AddListener(OnClickPlay);
            if (newGameButton != null) newGameButton.onClick.AddListener(OnClickNewGame);
            if (settingsButton != null) settingsButton.onClick.AddListener(() => SetSettingsVisible(true));
            if (settingsCloseButton != null) settingsCloseButton.onClick.AddListener(() => SetSettingsVisible(false));
            if (quitButton != null) quitButton.onClick.AddListener(OnClickQuit);

            if (slotButtons != null)
            {
                for (int i = 0; i < slotButtons.Length; i++)
                {
                    int slotIdx = i;
                    if (slotButtons[i] != null)
                    {
                        slotButtons[i].onClick.AddListener(() => SelectSlot(slotIdx));
                    }
                }
            }

            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.value = SaveSlotSelection.MasterVolume;
                masterVolumeSlider.onValueChanged.AddListener(val =>
                {
                    SaveSlotSelection.MasterVolume = val;
                    AudioListener.volume = val;
                });
            }

            EnsureLanguageToggleButton();
            if (languageToggleButton != null)
            {
                languageToggleButton.onClick.RemoveListener(OnClickToggleLanguage);
                languageToggleButton.onClick.AddListener(OnClickToggleLanguage);
            }

            SelectedSlotIndex = 0;
            SaveSlotSelection.SelectedSlotIndex = 0;
            SetSettingsVisible(false);
            RefreshSlotSummaries();
            SelectSlot(0);
            ApplyLocalization();
            var _ = ProceduralAudioService.Instance;
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += ApplyLocalization;
            ApplyLocalization();
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= ApplyLocalization;
        }

        private void EnsureLanguageToggleButton()
        {
            if (settingsPanel == null) return;

            if (languageToggleButton == null)
            {
                var existing = settingsPanel.transform.Find("LanguageToggleButton");
                if (existing != null)
                {
                    languageToggleButton = existing.GetComponent<Button>();
                    languageToggleLabel = existing.GetComponentInChildren<TextMeshProUGUI>(true);
                }
            }

            if (languageToggleButton == null && settingsCloseButton != null)
            {
                var clonedGo = Instantiate(settingsCloseButton.gameObject, settingsPanel.transform);
                clonedGo.name = "LanguageToggleButton";
                languageToggleButton = clonedGo.GetComponent<Button>();
                languageToggleButton.onClick = new Button.ButtonClickedEvent();
                languageToggleLabel = clonedGo.GetComponentInChildren<TextMeshProUGUI>(true);
                if (languageToggleLabel != null)
                {
                    languageToggleLabel.enableAutoSizing = true;
                    languageToggleLabel.fontSizeMin = 22f;
                    languageToggleLabel.fontSizeMax = 36f;
                    languageToggleLabel.fontSize = 34f;
                }
            }

            if (languageToggleButton != null && languageToggleLabel == null)
            {
                languageToggleLabel = languageToggleButton.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            LayoutSettingsPopupControls();
        }

        private void LayoutSettingsPopupControls()
        {
            if (settingsPanel == null) return;
            SetChildAnchors(settingsPanel.transform, "SettingsTitle", 0.08f, 0.80f, 0.92f, 0.94f);
            SetChildAnchors(settingsPanel.transform, "VolumeLabel", 0.08f, 0.64f, 0.92f, 0.76f);
            if (masterVolumeSlider != null)
            {
                SetRectAnchors(masterVolumeSlider.GetComponent<RectTransform>(), 0.08f, 0.53f, 0.92f, 0.62f);
            }
            if (languageToggleButton != null)
            {
                SetRectAnchors(languageToggleButton.GetComponent<RectTransform>(), 0.12f, 0.31f, 0.88f, 0.46f);
            }
            if (settingsCloseButton != null)
            {
                SetRectAnchors(settingsCloseButton.GetComponent<RectTransform>(), 0.22f, 0.10f, 0.78f, 0.25f);
            }
        }

        private static void SetChildAnchors(Transform root, string childName, float minX, float minY, float maxX, float maxY)
        {
            var t = root.Find(childName);
            if (t == null) return;
            SetRectAnchors(t.GetComponent<RectTransform>(), minX, minY, maxX, maxY);
        }

        private static void SetRectAnchors(RectTransform rt, float minX, float minY, float maxX, float maxY)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private void OnClickToggleLanguage()
        {
            LocalizationManager.ToggleLanguage();
            ProceduralAudioService.Instance?.PlayClick();
        }

        public void ApplyLocalization()
        {
            if (playButtonLabel != null) playButtonLabel.text = LocalizationManager.Get("mainmenu.play", "BẮT ĐẦU");
            SetButtonLabel(newGameButton, LocalizationManager.Get("mainmenu.new_game", "Chơi Mới"));
            SetButtonLabel(settingsButton, LocalizationManager.Get("mainmenu.settings", "Cài Đặt"));
            SetButtonLabel(quitButton, LocalizationManager.Get("mainmenu.quit", "Thoát"));

            if (languageToggleLabel != null)
            {
                languageToggleLabel.text = LocalizationManager.Get("lang.toggle_label", "Ngôn ngữ: Tiếng Việt");
                TuneButtonLabel(languageToggleLabel, 34f, 22f, 36f);
            }

            if (settingsPanel != null)
            {
                SetChildTmpText(settingsPanel.transform, "SettingsTitle", LocalizationManager.Get("settings.system_title", "CÀI ĐẶT HỆ THỐNG"));
                SetChildTmpText(settingsPanel.transform, "VolumeLabel", LocalizationManager.Get("settings.master_volume", "Âm lượng tổng:"));
            }
            SetButtonLabel(settingsCloseButton, LocalizationManager.Get("common.close", "Đóng"));
            if (settingsCloseButton != null)
            {
                TuneButtonLabel(settingsCloseButton.GetComponentInChildren<TextMeshProUGUI>(true), 36f, 24f, 38f);
            }

            RefreshSlotSummaries();
            UpdateSelectedSlotText();
        }

        private static void TuneButtonLabel(TextMeshProUGUI tmp, float preferred, float min, float max)
        {
            if (tmp == null) return;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = min;
            tmp.fontSizeMax = max;
            tmp.fontSize = preferred;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.margin = new Vector4(12f, 4f, 12f, 4f);
        }

        private static void SetButtonLabel(Button btn, string text)
        {
            if (btn == null) return;
            var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null) tmp.text = text;
        }

        private static void SetChildTmpText(Transform root, string childName, string text)
        {
            var t = root.Find(childName);
            if (t == null) return;
            var tmp = t.GetComponent<TextMeshProUGUI>() ?? t.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null) tmp.text = text;
        }

        public void RefreshSlotSummaries()
        {
            if (saveService == null) saveService = new LocalJsonSaveService();
            for (int i = 0; i < 3; i++)
            {
                if (saveService.HasSave(i))
                {
                    var data = saveService.Load(i);
                    if (data != null && data.PlayerStats != null && data.Progression != null)
                    {
                        SetSlotSummary(i, LocalizationManager.Format("mainmenu.slot_summary", "Slot {0}\nLv.{1} | R{2}-W{3}",
                            i + 1, data.PlayerStats.Level, data.Progression.CurrentRound, data.Progression.CurrentWave));
                    }
                    else
                    {
                        SetSlotSummary(i, LocalizationManager.Format("mainmenu.slot_corrupt", "Slot {0}\nDữ liệu lỗi", i + 1));
                    }
                }
                else
                {
                    SetSlotSummary(i, LocalizationManager.Format("mainmenu.slot_empty", "Slot {0}\nTrống (Mới)", i + 1));
                }
            }
        }

        private void UpdateSelectedSlotText()
        {
            if (selectedSlotText == null) return;
            bool hasSave = saveService != null && saveService.HasSave(0);
            if (hasSave)
            {
                var d = saveService.Load(0);
                selectedSlotText.text = d != null && d.PlayerStats != null && d.Progression != null
                    ? LocalizationManager.Format("mainmenu.selected_summary", "Lv.{0} | Vòng {1}-{2} | {3} Vàng",
                        d.PlayerStats.Level, d.Progression.CurrentRound, d.Progression.CurrentWave, d.PlayerStats.Gold.ToString("N0"))
                    : LocalizationManager.Get("mainmenu.journey_saved", "Hành trình đang lưu");
            }
            else
            {
                selectedSlotText.text = LocalizationManager.Get("mainmenu.journey_new", "Hành trình mới");
            }
        }

        public void SelectSlot(int slotIndex)
        {
            // Mobile Single-Save standard: always operate on save slot 0 cleanly
            SelectedSlotIndex = 0;
            SaveSlotSelection.SelectedSlotIndex = 0;
            bool hasSave = saveService != null && saveService.HasSave(0);

            UpdateSelectedSlotText();

            if (playButtonLabel != null)
            {
                playButtonLabel.text = LocalizationManager.Get("mainmenu.play", "BẮT ĐẦU");
            }
            if (newGameButton != null)
            {
                newGameButton.interactable = hasSave;
            }

            Color activeCol = new Color(1f, 0.88f, 0.45f, 1f);
            Color idleCol = new Color(0.32f, 0.25f, 0.20f, 0.96f);
            if (slotButtons != null)
            {
                for (int i = 0; i < slotButtons.Length; i++)
                {
                    if (slotButtons[i] == null) continue;
                    var img = slotButtons[i].GetComponent<Image>();
                    if (img != null) img.color = (i == SelectedSlotIndex) ? activeCol : idleCol;
                    if (slotLabels != null && i < slotLabels.Length && slotLabels[i] != null)
                    {
                        slotLabels[i].color = (i == SelectedSlotIndex)
                            ? new Color(0.16f, 0.10f, 0.05f, 1f)
                            : new Color(1f, 0.95f, 0.84f, 1f);
                    }
                }
            }

            OnSlotSelected?.Invoke(SelectedSlotIndex);
        }

        public void SetSlotSummary(int slotIndex, string summary)
        {
            if (slotLabels != null && slotIndex >= 0 && slotIndex < slotLabels.Length && slotLabels[slotIndex] != null)
            {
                slotLabels[slotIndex].text = summary;
            }
        }

        public void SetSettingsVisible(bool visible)
        {
            if (settingsPanel == null) return;
            settingsPanel.SetActive(visible);
            if (visible && gameObject.activeInHierarchy)
            {
                ProceduralAudioService.Instance.PlayBookOpen();
                StartCoroutine(PopInPanel(settingsPanel));
            }
        }

        private static IEnumerator PopInPanel(GameObject panel)
        {
            var cg = panel.GetComponent<CanvasGroup>();
            if (cg == null) cg = panel.AddComponent<CanvasGroup>();
            float t = 0f;
            while (t < 0.18f)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / 0.18f);
                panel.transform.localScale = Vector3.one * Mathf.Lerp(0.90f, 1.0f, Mathf.Sin(p * Mathf.PI * 0.5f));
                cg.alpha = p;
                yield return null;
            }
            panel.transform.localScale = Vector3.one;
            cg.alpha = 1f;
        }

        private void OnClickPlay()
        {
            SaveSlotSelection.SelectedSlotIndex = SelectedSlotIndex;
            SaveSlotSelection.IsNewGame = false;
            SaveSlotSelection.ResetToMainEndless();
            ProceduralAudioService.Instance.PlayClick();
            if (OnStartGameRequested != null)
            {
                OnStartGameRequested.Invoke(SelectedSlotIndex);
            }
            else
            {
                SceneTransitionManager.LoadScene("Gameplay");
            }
        }

        private void OnClickNewGame()
        {
            SaveSlotSelection.SelectedSlotIndex = SelectedSlotIndex;
            SaveSlotSelection.IsNewGame = true;
            SaveSlotSelection.ResetToMainEndless();
            saveService?.DeleteSave(SelectedSlotIndex);
            ProceduralAudioService.Instance.PlayClick();
            if (OnStartGameRequested != null)
            {
                OnStartGameRequested.Invoke(SelectedSlotIndex);
            }
            else
            {
                SceneTransitionManager.LoadScene("Gameplay");
            }
        }

        private void OnClickQuit()
        {
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
        }
    }
}
