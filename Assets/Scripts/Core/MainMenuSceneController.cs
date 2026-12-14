using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using EndlessBattle.Persistence;

namespace EndlessBattle.Core
{
    /// <summary>
    /// Controls MainMenu.unity: 3 Save Slots selection, New Game / Continue, Settings panel, and scene transition.
    /// </summary>
    public class MainMenuSceneController : MonoBehaviour
    {
        [Header("Slot Buttons & Labels")]
        [SerializeField] private Button[] slotButtons = new Button[3];
        [SerializeField] private Text[] slotLabels = new Text[3];

        [Header("Action Buttons")]
        [SerializeField] private Button continueButton;
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        [Header("Settings Panel")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Button languageToggleButton;
        [SerializeField] private Text languageLabel;
        [SerializeField] private Button closeSettingsButton;

        [Header("Scene Navigation")]
        [SerializeField] private string gameplaySceneName = "Gameplay";

        private ISaveService saveService;
        private int selectedSlot = 0;

        private void Awake()
        {
            SaveSlotSelection.ApplySettings();
            saveService = new LocalJsonSaveService();
        }

        private void Start()
        {
            BindUI();
            if (settingsPanel != null) settingsPanel.SetActive(false);
            RefreshSlots();
            SelectSlot(0);
            EndlessBattle.Visuals.ProceduralAudioService.Instance?.PlayMainMenuBgm();
        }

        private void BindUI()
        {
            for (int i = 0; i < slotButtons.Length; i++)
            {
                if (slotButtons[i] == null) continue;
                int idx = i;
                slotButtons[i].onClick.AddListener(() => SelectSlot(idx));
            }

            if (continueButton != null) continueButton.onClick.AddListener(OnClickContinue);
            if (newGameButton != null) newGameButton.onClick.AddListener(OnClickNewGame);
            if (settingsButton != null) settingsButton.onClick.AddListener(OnClickOpenSettings);
            if (closeSettingsButton != null) closeSettingsButton.onClick.AddListener(OnClickCloseSettings);
            if (quitButton != null) quitButton.onClick.AddListener(OnClickQuit);

            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.value = SaveSlotSelection.MasterVolume;
                masterVolumeSlider.onValueChanged.AddListener(val => SaveSlotSelection.MasterVolume = val);
            }

            if (languageToggleButton != null)
            {
                languageToggleButton.onClick.AddListener(OnClickToggleLanguage);
            }
            UpdateLanguageLabel();
        }

        public void RefreshSlots()
        {
            if (saveService == null) saveService = new LocalJsonSaveService();

            for (int i = 0; i < 3; i++)
            {
                if (i >= slotLabels.Length || slotLabels[i] == null) continue;

                if (saveService.HasSave(i))
                {
                    var data = saveService.Load(i);
                    if (data != null)
                    {
                        slotLabels[i].text = $"Slot {i + 1}: Lv.{data.PlayerStats.Level} | R{data.Progression.CurrentRound}-W{data.Progression.CurrentWave} | {data.PlayerStats.Gold}G";
                    }
                    else
                    {
                        slotLabels[i].text = $"Slot {i + 1}: Dữ liệu lỗi";
                    }
                }
                else
                {
                    slotLabels[i].text = $"Slot {i + 1}: Trống (Mới)";
                }
            }
        }

        public void SelectSlot(int index)
        {
            selectedSlot = Mathf.Clamp(index, 0, 2);
            SaveSlotSelection.SelectedSlotIndex = selectedSlot;

            bool hasSave = saveService != null && saveService.HasSave(selectedSlot);
            if (continueButton != null)
            {
                continueButton.interactable = hasSave;
            }
        }

        public void OnClickContinue()
        {
            SaveSlotSelection.SelectedSlotIndex = selectedSlot;
            SaveSlotSelection.IsNewGame = false;
            SceneTransitionManager.LoadScene(gameplaySceneName);
        }

        public void OnClickNewGame()
        {
            SaveSlotSelection.SelectedSlotIndex = selectedSlot;
            SaveSlotSelection.IsNewGame = true;
            SceneTransitionManager.LoadScene(gameplaySceneName);
        }

        public void OnClickOpenSettings()
        {
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        public void OnClickCloseSettings()
        {
            if (settingsPanel != null) settingsPanel.SetActive(false);
        }

        public void OnClickToggleLanguage()
        {
            SaveSlotSelection.Language = SaveSlotSelection.Language == "vi" ? "en" : "vi";
            UpdateLanguageLabel();
        }

        private void UpdateLanguageLabel()
        {
            if (languageLabel != null)
            {
                languageLabel.text = SaveSlotSelection.Language == "vi" ? "Ngôn ngữ: Tiếng Việt" : "Language: English";
            }
        }

        public void OnClickQuit()
        {
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
        }
    }
}
