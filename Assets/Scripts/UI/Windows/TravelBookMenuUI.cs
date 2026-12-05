using System;
using System.Collections;
using TMPro;
using UnityEngine;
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
        [SerializeField] private GameObject bagTabPanel;
        [SerializeField] private GameObject talentTabPanel;
        [SerializeField] private GameObject settingsTabPanel;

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
            UpdateLanguageLabel();
        }

        private void CacheBaseTabPositions()
        {
            var tabs = new[] { bagTabButton, talentTabButton, settingsTabButton };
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

            if (modalAnimRoutine != null) StopCoroutine(modalAnimRoutine);
            modalAnimRoutine = StartCoroutine(AnimateBookOpen(true));
        }

        public void CloseBook()
        {
            if (bookModalRoot == null || !bookModalRoot.activeSelf) return;

            ProceduralAudioService.Instance.PlayPageFlip();
            if (modalAnimRoutine != null) StopCoroutine(modalAnimRoutine);
            modalAnimRoutine = StartCoroutine(AnimateBookOpen(false));
        }

        public void SelectTab(int tabIndex)
        {
            SelectTab(tabIndex, playEffects: true);
        }

        private void SelectTab(int tabIndex, bool playEffects)
        {
            activeTabIndex = Mathf.Clamp(tabIndex, 0, 2);
            if (bagTabPanel != null) bagTabPanel.SetActive(activeTabIndex == 0);
            if (talentTabPanel != null) talentTabPanel.SetActive(activeTabIndex == 1);
            if (settingsTabPanel != null) settingsTabPanel.SetActive(activeTabIndex == 2);

            UpdateTabVisuals(activeTabIndex);
            RefreshSummaries();

            if (playEffects && bookModalRoot != null && bookModalRoot.activeInHierarchy)
            {
                ProceduralAudioService.Instance.PlayPageFlip();
                GameObject activePanel = activeTabIndex == 0 ? bagTabPanel : (activeTabIndex == 1 ? talentTabPanel : settingsTabPanel);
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
                bookTitleText.text = selected == 0 ? "TRANG BỊ" : (selected == 1 ? "THIÊN PHÚ" : "CÀI ĐẶT");
            }

            var tabs = new[] { bagTabButton, talentTabButton, settingsTabButton };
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
                chainCapacityText.text = $"Chuỗi Trang Bị: {equipped}/{boundHero.Loadout.MaxEquipmentSlots} (Max 24)";
            }

            if (heroStatsSummaryText != null && boundHero != null)
            {
                var s = boundHero.TotalStats;
                int maxSlots = boundHero.Loadout != null ? boundHero.Loadout.MaxEquipmentSlots : s.MaxEquipmentSlots;
                heroStatsSummaryText.text =
                    $"Máu Tối Đa: {s.MaxHP:F0}\n" +
                    $"Công VL: {s.PhysicalAttack:F0} | Công Phép: {s.MagicAttack:F0}\n" +
                    $"Thủ VL: {s.PhysicalDefense:F0} | Thủ Phép: {s.MagicDefense:F0}\n" +
                    $"Chí Mạng: {s.CritRate:F1}% (STCM +{s.CritDamage:F0}%)\n" +
                    $"Giảm Hồi Chiêu: {s.GlobalCDR:F1}% | Hút Máu: {s.Lifesteal:F1}%\n" +
                    $"Xuyên VL/Phép: {s.PhysicalPenetrationPercent:F1}% / {s.MagicPenetrationPercent:F1}%\n" +
                    $"Ô Trang Bị: {maxSlots}/24 | Tải Trọng: {s.MaxWeightCapacity}W";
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
                bossChestButtonText.text = $"Mở Rương Boss ({count})";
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
                    ? $"+{reward.GoldAwarded} Vàng & +{reward.WishStarsAwarded} Sao Ước Nguyện!"
                    : $"+{reward.GoldAwarded} Vàng!";
            }
            RefreshSummaries();
        }

        private void OnClickManualSave()
        {
            OnManualSaveRequested?.Invoke();
            if (saveFeedbackText != null)
            {
                saveFeedbackText.text = "Đã lưu tiến trình!";
            }
        }

        private void OnClickPause()
        {
            isPaused = !isPaused;
            Time.timeScale = isPaused ? 0f : 1f;
            if (pauseButtonText != null)
            {
                pauseButtonText.text = isPaused ? "Tiếp Tục" : "Tạm Dừng";
            }
        }

        private void OnClickToggleLanguage()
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

        private void OnClickMainMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("MainMenu");
        }

        private void UnbindEvents()
        {
            if (boundProgression != null) boundProgression.OnBossChestCountChanged -= UpdateBossChestCount;
            if (boundInventory != null) boundInventory.OnInventoryChanged -= RefreshSummaries;
            if (boundTalents != null) boundTalents.OnTalentLevelUp -= OnTalentLevelUp;
        }

        private void OnDestroy()
        {
            UnbindEvents();
        }
    }
}
