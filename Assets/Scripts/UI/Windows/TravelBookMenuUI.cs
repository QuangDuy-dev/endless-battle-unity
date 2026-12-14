using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core;
using EndlessBattle.Persistence;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Progression.Player;
using EndlessBattle.UI.Inventory;
using EndlessBattle.UI.Talents;
using EndlessBattle.Visuals;

namespace EndlessBattle.UI.Windows
{
    public class TravelBookMenuUI : MonoBehaviour
    {
        [Header("Root & Triggers")]
        [SerializeField] private Button openMenuButton;
        [SerializeField] private Button closeMenuButton;
        [SerializeField] private GameObject bookModalRoot;
        [SerializeField] private TextMeshProUGUI bookTitleText;

        [Header("Tabs")]
        [SerializeField] private Button bagTabButton;
        [SerializeField] private Button talentTabButton;
        [SerializeField] private Button settingsTabButton;
        [SerializeField] private Button heroTabButton;
        [SerializeField] private GameObject bagTabPanel;
        [SerializeField] private GameObject talentTabPanel;
        [SerializeField] private GameObject settingsTabPanel;
        [SerializeField] private GameObject heroTabPanel;

        [Header("Hero Stats Tab")]
        [SerializeField] private HeroStatsTabUI heroStatsTabUI;

        [Header("Bag & Boss Chest")]
        [SerializeField] private InventoryGridUI inventoryGridUI;
        [SerializeField] private TextMeshProUGUI chainCapacityText;
        [SerializeField] private Button openBossChestButton;
        [SerializeField] private TextMeshProUGUI bossChestButtonText;
        [SerializeField] private TextMeshProUGUI bossChestResultText;

        [Header("Talents & Live Hero Stats")]
        [SerializeField] private TalentTreeUI talentTreeUI;
        [SerializeField] private TextMeshProUGUI heroStatsSummaryText;

        [Header("Settings & Save")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Button languageToggleButton;
        [SerializeField] private TextMeshProUGUI languageLabel;
        [SerializeField] private Button manualSaveButton;
        [SerializeField] private TextMeshProUGUI saveFeedbackText;
        [SerializeField] private Button pauseButton;
        [SerializeField] private TextMeshProUGUI pauseButtonText;
        [SerializeField] private Button mainMenuButton;

        private CombatEntity boundHero;
        private PlayerProgression boundProgression;
        private InventoryManager boundInventory;
        private TalentTreeManager boundTalents;
        private bool isPaused = false;
        private int activeTabIndex = 0;
        private CanvasGroup modalCanvasGroup;
        private Coroutine modalAnimRoutine;
        private Coroutine tabAnimRoutine;
        private Vector2[] baseTabPositions;

        public event Action OnManualSaveRequested;

        public bool IsOpen => bookModalRoot != null && bookModalRoot.activeSelf;

        private void Awake()
        {
            if (openMenuButton != null) openMenuButton.onClick.AddListener(OpenBook);
            if (closeMenuButton != null) closeMenuButton.onClick.AddListener(CloseBook);
            if (bagTabButton != null) bagTabButton.onClick.AddListener(() => SelectTab(0));
            if (talentTabButton != null) talentTabButton.onClick.AddListener(() => SelectTab(1));
            if (settingsTabButton != null) settingsTabButton.onClick.AddListener(() => SelectTab(2));
            if (heroTabButton != null) heroTabButton.onClick.AddListener(() => SelectTab(3));
            if (openBossChestButton != null) openBossChestButton.onClick.AddListener(OnClickOpenBossChest);
            if (manualSaveButton != null) manualSaveButton.onClick.AddListener(OnClickManualSave);
            if (pauseButton != null) pauseButton.onClick.AddListener(OnClickPause);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OnClickMainMenu);
            if (languageToggleButton != null) languageToggleButton.onClick.AddListener(OnClickToggleLanguage);

            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.value = SaveSlotSelection.MasterVolume;
                masterVolumeSlider.onValueChanged.AddListener(v => SaveSlotSelection.MasterVolume = v);
            }

            if (bookModalRoot != null)
            {
                modalCanvasGroup = bookModalRoot.GetComponent<CanvasGroup>();
                if (modalCanvasGroup == null) modalCanvasGroup = bookModalRoot.AddComponent<CanvasGroup>();
                bookModalRoot.SetActive(false);
            }

            CacheBaseTabPositions();
            SelectTab(0, playEffects: false);
            ApplyLocalization();
        }

        private void CacheBaseTabPositions()
        {
            var tabs = new[] { bagTabButton, talentTabButton, settingsTabButton, heroTabButton };
            baseTabPositions = new Vector2[tabs.Length];
            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] != null)
                {
                    baseTabPositions[i] = tabs[i].GetComponent<RectTransform>().anchoredPosition;
                }
            }
        }

        public void Bind(CombatEntity hero, PlayerProgression progression, InventoryManager inventory, TalentTreeManager talents)
        {
            UnbindEvents();

            boundHero = hero;
            boundProgression = progression;
            boundInventory = inventory;
            boundTalents = talents;

            if (inventoryGridUI != null && inventory != null)
            {
                inventoryGridUI.BindManager(inventory, hero != null ? hero.Loadout : null);
            }
            if (talentTreeUI != null && talents != null && progression != null)
            {
                talentTreeUI.Bind(talents, progression);
            }

            if (heroStatsTabUI != null)
            {
                heroStatsTabUI.Refresh(boundHero, boundProgression, boundInventory);
            }

            if (boundProgression != null)
            {
                boundProgression.OnBossChestCountChanged += UpdateBossChestCount;
                UpdateBossChestCount(boundProgression.PendingBossChests);
            }
            if (boundInventory != null)
            {
                boundInventory.OnInventoryChanged += RefreshSummaries;
            }
            if (boundTalents != null)
            {
                boundTalents.OnTalentLevelUp += OnTalentLevelUp;
            }

            RefreshSummaries();
        }

        public void OpenBook()
        {
            if (bookModalRoot == null) return;

            // Auto-pause combat while the TravelBook is open
            Time.timeScale = 0f;

            bookModalRoot.SetActive(true);
            RefreshSummaries();
            UpdateTabVisuals(activeTabIndex);
            ProceduralAudioService.Instance.PlayBookOpen();
            ProceduralAudioService.Instance.SetModalDuck(true);

            if (modalAnimRoutine != null) StopCoroutine(modalAnimRoutine);
            modalAnimRoutine = StartCoroutine(AnimateBookOpen(true));
        }

        public void CloseBook()
        {
            if (bookModalRoot == null || !bookModalRoot.activeSelf) return;

            ProceduralAudioService.Instance.PlayPageFlip();
            ProceduralAudioService.Instance.SetModalDuck(false);
            if (modalAnimRoutine != null) StopCoroutine(modalAnimRoutine);
            modalAnimRoutine = StartCoroutine(AnimateBookOpen(false));
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= ApplyLocalization;
            if (Application.isPlaying && ProceduralAudioService.HasInstance)
            {
                ProceduralAudioService.Instance.SetModalDuck(false);
            }
        }

        public void SelectTab(int tabIndex)
        {
            SelectTab(tabIndex, playEffects: true);
        }

        private void SelectTab(int tabIndex, bool playEffects)
        {
            activeTabIndex = Mathf.Clamp(tabIndex, 0, 3);
            if (bagTabPanel != null) bagTabPanel.SetActive(activeTabIndex == 0);
            if (talentTabPanel != null) talentTabPanel.SetActive(activeTabIndex == 1);
            if (settingsTabPanel != null) settingsTabPanel.SetActive(activeTabIndex == 2);
            if (heroTabPanel != null) heroTabPanel.SetActive(activeTabIndex == 3);

            UpdateTabVisuals(activeTabIndex);
            RefreshSummaries();

            if (playEffects && bookModalRoot != null && bookModalRoot.activeInHierarchy)
            {
                ProceduralAudioService.Instance.PlayPageFlip();
                GameObject activePanel = activeTabIndex switch
                {
                    0 => bagTabPanel,
                    1 => talentTabPanel,
                    2 => settingsTabPanel,
                    _ => heroTabPanel
                };
                if (activePanel != null)
                {
                    if (tabAnimRoutine != null) StopCoroutine(tabAnimRoutine);
                    tabAnimRoutine = StartCoroutine(AnimatePageFlip(activePanel));
                }
            }
        }

        private void UpdateTabVisuals(int selected)
        {
            if (bookTitleText != null)
            {
                bookTitleText.text = selected switch
                {
                    0 => LocalizationManager.Get("travelbook.tab_bag", "TRANG BỊ"),
                    1 => LocalizationManager.Get("travelbook.tab_talent", "THIÊN PHÚ"),
                    2 => LocalizationManager.Get("travelbook.tab_settings", "CÀI ĐẶT"),
                    _ => LocalizationManager.Get("travelbook.tab_hero", "THÔNG TIN HERO")
                };
            }

            var tabs = new[] { bagTabButton, talentTabButton, settingsTabButton, heroTabButton };
            Color activeCol = new Color(1f, 0.96f, 0.82f, 1f);
            Color inactiveCol = new Color(0.76f, 0.65f, 0.52f, 1f);

            for (int i = 0; i < tabs.Length; i++)
            {
                if (tabs[i] == null) continue;
                bool isSel = (i == selected);
                var img = tabs[i].GetComponent<Image>();
                if (img != null) img.color = isSel ? activeCol : inactiveCol;

                if (baseTabPositions != null && i < baseTabPositions.Length)
                {
                    var rt = tabs[i].GetComponent<RectTransform>();
                    rt.anchoredPosition = baseTabPositions[i] + new Vector2(0f, isSel ? 14f : 0f);
                }
            }
        }

        private IEnumerator AnimateBookOpen(bool opening)
        {
            float duration = opening ? 0.22f : 0.14f;
            float elapsed = 0f;
            Transform target = bookModalRoot.transform;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                if (opening)
                {
                    // Overshoot curve: 0.86 -> 1.03 -> 1.0
                    float s = t < 0.72f
                        ? Mathf.Lerp(0.86f, 1.03f, t / 0.72f)
                        : Mathf.Lerp(1.03f, 1.0f, (t - 0.72f) / 0.28f);
                    target.localScale = Vector3.one * s;
                    if (modalCanvasGroup != null) modalCanvasGroup.alpha = Mathf.Clamp01(t * 1.4f);
                }
                else
                {
                    target.localScale = Vector3.one * Mathf.Lerp(1.0f, 0.90f, t);
                    if (modalCanvasGroup != null) modalCanvasGroup.alpha = 1f - t;
                }
                yield return null;
            }

            target.localScale = Vector3.one;
            if (modalCanvasGroup != null) modalCanvasGroup.alpha = opening ? 1f : 0f;

            if (!opening)
            {
                bookModalRoot.SetActive(false);
                if (!isPaused) Time.timeScale = 1f;
            }
            modalAnimRoutine = null;
        }

        private static IEnumerator AnimatePageFlip(GameObject pagePanel)
        {
            float duration = 0.16f;
            float elapsed = 0f;
            var cg = pagePanel.GetComponent<CanvasGroup>();
            if (cg == null) cg = pagePanel.AddComponent<CanvasGroup>();
            Transform tr = pagePanel.transform;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float sx = Mathf.Lerp(0.92f, 1.0f, Mathf.Sin(t * Mathf.PI * 0.5f));
                tr.localScale = new Vector3(sx, 1f, 1f);
                cg.alpha = Mathf.Clamp01(0.35f + t * 0.65f);
                yield return null;
            }

            tr.localScale = Vector3.one;
            cg.alpha = 1f;
        }

        private void OnTalentLevelUp(string id, int lvl)
        {
            RefreshSummaries();
        }

        public void RefreshSummaries()
        {
            if (chainCapacityText != null && boundHero != null && boundHero.Loadout != null)
            {
                int equipped = boundInventory != null ? boundInventory.EquippedItems.Count : boundHero.Loadout.EquippedItems.Count;
                chainCapacityText.text = LocalizationManager.Format(
                    "travelbook.chain_capacity",
                    "Chuỗi Trang Bị: {0}/{1} (Max 24)",
                    equipped,
                    boundHero.Loadout.MaxEquipmentSlots);
            }

            if (heroStatsSummaryText != null && boundHero != null)
            {
                var s = boundHero.TotalStats;
                int maxSlots = boundHero.Loadout != null ? boundHero.Loadout.MaxEquipmentSlots : s.MaxEquipmentSlots;
                heroStatsSummaryText.text = LocalizationManager.Format(
                    "travelbook.stats_summary",
                    "Máu Tối Đa: {0}\nCông VL: {1} | Công Phép: {2}\nThủ VL: {3} | Thủ Phép: {4}\nChí Mạng: {5}% (STCM +{6}%)\nGiảm Hồi Chiêu: {7}% | Hút Máu: {8}%\nXuyên VL/Phép: {9}% / {10}%\nÔ Trang Bị: {11}/24 | Tải Trọng: {12}W",
                    s.MaxHP.ToString("F0"),
                    s.PhysicalAttack.ToString("F0"),
                    s.MagicAttack.ToString("F0"),
                    s.PhysicalDefense.ToString("F0"),
                    s.MagicDefense.ToString("F0"),
                    s.CritRate.ToString("F1"),
                    s.CritDamage.ToString("F0"),
                    s.GlobalCDR.ToString("F1"),
                    s.Lifesteal.ToString("F1"),
                    s.PhysicalPenetrationPercent.ToString("F1"),
                    s.MagicPenetrationPercent.ToString("F1"),
                    maxSlots,
                    s.MaxWeightCapacity);
            }

            if (heroStatsTabUI != null)
            {
                heroStatsTabUI.Refresh(boundHero, boundProgression, boundInventory);
            }

            if (boundProgression != null)
            {
                UpdateBossChestCount(boundProgression.PendingBossChests);
            }
        }

        private void UpdateBossChestCount(int count)
        {
            if (bossChestButtonText != null)
            {
                bossChestButtonText.text = LocalizationManager.Format("travelbook.open_boss_chest", "Mở Rương Boss ({0})", count);
            }
            if (openBossChestButton != null)
            {
                openBossChestButton.interactable = count > 0;
            }
        }

        private void OnClickOpenBossChest()
        {
            if (boundProgression == null || boundProgression.PendingBossChests <= 0) return;

            var reward = boundProgression.OpenBossChest();
            if (bossChestResultText != null)
            {
                bossChestResultText.text = reward.WishStarsAwarded > 0
                    ? LocalizationManager.Format("travelbook.boss_chest_reward_both", "+{0} Vàng & +{1} Sao Ước Nguyện!", reward.GoldAwarded, reward.WishStarsAwarded)
                    : LocalizationManager.Format("travelbook.boss_chest_reward_gold", "+{0} Vàng!", reward.GoldAwarded);
            }
            RefreshSummaries();
        }

        private void OnClickManualSave()
        {
            OnManualSaveRequested?.Invoke();
            if (saveFeedbackText != null)
            {
                saveFeedbackText.text = LocalizationManager.Get("settings.save_success", "Đã lưu tiến trình!");
            }
        }

        private void OnClickPause()
        {
            isPaused = !isPaused;
            Time.timeScale = isPaused ? 0f : 1f;
            if (pauseButtonText != null)
            {
                pauseButtonText.text = isPaused
                    ? LocalizationManager.Get("settings.resume", "Tiếp Tục")
                    : LocalizationManager.Get("settings.pause", "Tạm Dừng");
            }
        }

        private void OnClickToggleLanguage()
        {
            LocalizationManager.ToggleLanguage();
            ProceduralAudioService.Instance?.PlayClick();
        }

        public void ApplyLocalization()
        {
            UpdateLanguageLabel();
            UpdateTabVisuals(activeTabIndex);

            SetButtonLabel(openMenuButton, LocalizationManager.Get("travelbook.hud_button", "SỔ TAY"));
            if (openMenuButton != null && openMenuButton.transform.parent != null)
            {
                var dgBtn = openMenuButton.transform.parent.Find("DungeonMenuButton");
                if (dgBtn != null)
                {
                    SetButtonLabel(dgBtn.GetComponent<Button>(), LocalizationManager.Get("travelbook.dungeon_button", "PHỤ BẢN"));
                }
            }

            SetButtonLabel(manualSaveButton, LocalizationManager.Get("settings.save_progress", "Lưu Tiến Trình"));
            SetButtonLabel(mainMenuButton, LocalizationManager.Get("settings.back_to_menu", "Về Menu Chính"));
            if (pauseButtonText != null)
            {
                pauseButtonText.text = isPaused
                    ? LocalizationManager.Get("settings.resume", "Tiếp Tục")
                    : LocalizationManager.Get("settings.pause", "Tạm Dừng");
            }

            TuneSettingsButtonLabel(languageLabel, 30f, 20f, 32f);
            TuneSettingsButtonLabel(manualSaveButton != null ? manualSaveButton.GetComponentInChildren<TextMeshProUGUI>(true) : null, 30f, 20f, 32f);
            TuneSettingsButtonLabel(pauseButtonText, 30f, 20f, 32f);
            TuneSettingsButtonLabel(mainMenuButton != null ? mainMenuButton.GetComponentInChildren<TextMeshProUGUI>(true) : null, 30f, 20f, 32f);

            if (saveFeedbackText != null && !string.IsNullOrEmpty(saveFeedbackText.text))
            {
                saveFeedbackText.text = LocalizationManager.Get("settings.save_success", "Đã lưu tiến trình!");
            }

            if (settingsTabPanel != null)
            {
                SetChildTmpText(settingsTabPanel.transform, "SettingsLeftHeader", LocalizationManager.Get("settings.options_header", "Tùy Chọn"));
                SetChildTmpText(settingsTabPanel.transform, "SettingsRightHeader", LocalizationManager.Get("settings.audio_header", "Âm Thanh"));
                SetChildTmpText(settingsTabPanel.transform, "VolumeLabel", LocalizationManager.Get("settings.master_volume", "Âm lượng tổng:"));
            }

            if (bagTabPanel != null)
            {
                SetChildTmpText(bagTabPanel.transform, "WeaponsHeader", LocalizationManager.Get("travelbook.weapons_header", "Vũ Khí & Túi Đồ"));
                SetChildTmpText(bagTabPanel.transform, "DetailsHeader", LocalizationManager.Get("travelbook.details_header", "Chi Tiết & Rương"));
            }

            if (talentTabPanel != null)
            {
                SetChildTmpText(talentTabPanel.transform, "StatsHeader", LocalizationManager.Get("travelbook.stats_header", "CHỈ SỐ HERO"));
            }

            if (heroTabPanel != null)
            {
                SetChildTmpText(heroTabPanel.transform, "HeroOverviewHeader", LocalizationManager.Get("travelbook.hero_overview_header", "THÔNG TIN HERO"));
                SetChildTmpText(heroTabPanel.transform, "HeroCombatHeader", LocalizationManager.Get("travelbook.hero_combat_header", "CHỈ SỐ CHIẾN ĐẤU"));
                SetChildTmpText(heroTabPanel.transform, "ResistanceHeader", LocalizationManager.Get("travelbook.resistance_header", "Kháng Nguyên Tố (từ Đồ Thủ):"));
            }

            RefreshSummaries();
        }

        private void UpdateLanguageLabel()
        {
            if (languageLabel != null)
            {
                languageLabel.text = LocalizationManager.Get("lang.toggle_label", "Ngôn ngữ: Tiếng Việt");
            }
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

        private static void TuneSettingsButtonLabel(TextMeshProUGUI tmp, float preferred, float min, float max)
        {
            if (tmp == null) return;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = min;
            tmp.fontSizeMax = max;
            tmp.fontSize = preferred;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.margin = new Vector4(10f, 4f, 10f, 4f);
        }

        private void OnClickMainMenu()
        {
            Time.timeScale = 1f;
            SceneTransitionManager.LoadScene("MainMenu");
        }

        private void UnbindEvents()
        {
            if (heroStatsTabUI != null)
            {
                heroStatsTabUI.Refresh(boundHero, boundProgression, boundInventory);
            }

            if (boundProgression != null) boundProgression.OnBossChestCountChanged -= UpdateBossChestCount;
            if (boundInventory != null) boundInventory.OnInventoryChanged -= RefreshSummaries;
            if (boundTalents != null) boundTalents.OnTalentLevelUp -= OnTalentLevelUp;
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += ApplyLocalization;
            ApplyLocalization();
            EnsureInputModuleActive();
        }

        private static void EnsureInputModuleActive()
        {
            var es = EventSystem.current ?? FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
                var mod = esGo.AddComponent<InputSystemUIInputModule>();
                mod.AssignDefaultActions();
            }
            else
            {
                var mod = es.GetComponent<InputSystemUIInputModule>();
                if (mod != null)
                {
                    if (mod.actionsAsset == null) mod.AssignDefaultActions();
                    if (mod.actionsAsset != null && !mod.actionsAsset.enabled) mod.actionsAsset.Enable();
                }
            }
        }

        private void Update()
        {
            // Reliable keyboard toggle (Tab / M / Escape) alongside clicking the SỔ TAY button
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.tabKey.wasPressedThisFrame || kb.mKey.wasPressedThisFrame)
                {
                    if (IsOpen) CloseBook();
                    else OpenBook();
                }
                else if (kb.escapeKey.wasPressedThisFrame && IsOpen)
                {
                    CloseBook();
                }
            }
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }
    }
}
