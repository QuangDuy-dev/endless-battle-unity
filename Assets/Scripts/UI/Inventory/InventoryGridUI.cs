using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Progression.Player;
using EndlessBattle.UI.Common;
using EndlessBattle.Visuals;

namespace EndlessBattle.UI.Inventory
{
    public enum BagFilterTab
    {
        All = 0,
        EquipmentOnly = 1,
        ChestsAndKeys = 2
    }

    public class InventoryGridUI : MonoBehaviour
    {
        public const int MAX_LOADOUT_SLOTS = 24;

        [Header("Containers")]
        [SerializeField] private Transform storageGridRoot;
        [SerializeField] private Transform loadoutRoot;
        [SerializeField] private EquipmentSlotUI slotPrefab;

        [Header("Weight & Slot Gauge")]
        [SerializeField] private Slider weightSlider;
        [SerializeField] private TextMeshProUGUI weightText;

        [Header("Bag Filter Tabs")]
        [SerializeField] private Button filterAllButton;
        [SerializeField] private Button filterEquipButton;
        [SerializeField] private Button filterUtilityButton;

        [Header("Item Details Popup")]
        [SerializeField] private GameObject detailsPanel;
        [SerializeField] private Image itemIconImage;
        [SerializeField] private Sprite fallbackItemSprite;
        [SerializeField] private TextMeshProUGUI itemNameText;
        [SerializeField] private TextMeshProUGUI elementBadgeText;
        [SerializeField] private ElementBadgeStripUI elementBadgeStrip;
        [SerializeField] private TextMeshProUGUI weightBadgeText;
        [SerializeField] private TextMeshProUGUI statsText;
        [SerializeField] private EquipmentAttackInfoUI attackInfoUI;
        [SerializeField] private Button equipButton;
        [SerializeField] private Button unequipButton;
        [SerializeField] private Button upgradeButton;
        [SerializeField] private Button openChestButton;
        [SerializeField] private Button sellButton;

        private InventoryManager inventoryManager;
        private EquipmentLoadout heroLoadout;
        private PlayerProgression playerProgression;
        private BagFilterTab currentFilter = BagFilterTab.All;
        private string lastChestFeedback = "";
        private readonly List<EquipmentSlotUI> storageSlots = new List<EquipmentSlotUI>();
        private readonly List<EquipmentSlotUI> loadoutSlots = new List<EquipmentSlotUI>();
        private EquipmentSlotUI selectedSlot;

        private void Awake()
        {
            if (equipButton != null) equipButton.onClick.AddListener(OnClickEquip);
            if (unequipButton != null) unequipButton.onClick.AddListener(OnClickUnequip);
            if (upgradeButton != null) upgradeButton.onClick.AddListener(OnClickUpgrade);
            if (openChestButton != null) openChestButton.onClick.AddListener(OnClickOpenChest);
            if (sellButton != null) sellButton.onClick.AddListener(OnClickSell);
            if (filterAllButton != null) filterAllButton.onClick.AddListener(() => SetFilter(BagFilterTab.All));
            if (filterEquipButton != null) filterEquipButton.onClick.AddListener(() => SetFilter(BagFilterTab.EquipmentOnly));
            if (filterUtilityButton != null) filterUtilityButton.onClick.AddListener(() => SetFilter(BagFilterTab.ChestsAndKeys));
            if (detailsPanel != null && (selectedSlot == null || selectedSlot.BoundItem == null))
            {
                detailsPanel.SetActive(false);
            }
        }

        public void SetFilter(BagFilterTab filter)
        {
            currentFilter = filter;
            if (selectedSlot != null)
            {
                selectedSlot.SetSelected(false);
                selectedSlot = null;
            }
            RefreshFilterVisuals();
            RefreshUI();
        }

        private void RefreshFilterVisuals()
        {
            Color activeCol = new Color(0.95f, 0.78f, 0.30f, 1f);
            Color idleCol = new Color(0.84f, 0.74f, 0.60f, 1f);
            if (filterAllButton != null)
            {
                var img = filterAllButton.GetComponent<Image>();
                if (img != null) img.color = currentFilter == BagFilterTab.All ? activeCol : idleCol;
            }
            if (filterEquipButton != null)
            {
                var img = filterEquipButton.GetComponent<Image>();
                if (img != null) img.color = currentFilter == BagFilterTab.EquipmentOnly ? activeCol : idleCol;
            }
            if (filterUtilityButton != null)
            {
                var img = filterUtilityButton.GetComponent<Image>();
                if (img != null) img.color = currentFilter == BagFilterTab.ChestsAndKeys ? activeCol : idleCol;
            }
        }

        private void OnEnable()
        {
            if (inventoryManager != null)
            {
                RefreshUI();
            }
        }

        public void BindManager(InventoryManager manager, EquipmentLoadout loadout = null, PlayerProgression prog = null)
        {
            if (inventoryManager != null)
            {
                inventoryManager.OnInventoryChanged -= RefreshUI;
            }
            if (heroLoadout != null)
            {
                heroLoadout.OnLoadoutChanged -= RefreshUI;
            }

            inventoryManager = manager;
            heroLoadout = loadout != null ? loadout : manager != null ? manager.GetComponent<EquipmentLoadout>() : null;
            playerProgression = prog != null ? prog : FindAnyObjectByType<PlayerProgression>();

            if (inventoryManager != null)
            {
                inventoryManager.OnInventoryChanged += RefreshUI;
                if (heroLoadout != null) heroLoadout.OnLoadoutChanged += RefreshUI;
                InitializeSlots();
                RefreshFilterVisuals();
                RefreshUI();
            }
        }

        private void InitializeSlots()
        {
            if (slotPrefab == null) return;

            if (storageGridRoot != null && storageSlots.Count == 0)
            {
                for (int i = 0; i < InventoryManager.STORAGE_CAPACITY; i++)
                {
                    var slot = Instantiate(slotPrefab, storageGridRoot);
                    slot.name = $"StorageSlot_{i:00}";
                    slot.OnSlotClicked += OnSlotSelected;
                    storageSlots.Add(slot);
                }
            }

            if (loadoutRoot != null && loadoutSlots.Count == 0)
            {
                for (int i = 0; i < MAX_LOADOUT_SLOTS; i++)
                {
                    var slot = Instantiate(slotPrefab, loadoutRoot);
                    slot.name = $"LoadoutSlot_{i:00}";
                    slot.OnSlotClicked += OnSlotSelected;
                    loadoutSlots.Add(slot);
                }
            }
        }

        public void RefreshUI()
        {
            if (inventoryManager == null) return;

            var visibleItems = new List<InventoryItem>(InventoryManager.STORAGE_CAPACITY);
            for (int i = 0; i < inventoryManager.Storage.Count; i++)
            {
                var st = inventoryManager.Storage[i];
                if (currentFilter == BagFilterTab.All)
                {
                    visibleItems.Add(st);
                }
                else if (st != null)
                {
                    bool isUtil = st.Kind == InventoryItemKind.RewardChest || st.Kind == InventoryItemKind.DungeonKey;
                    if ((currentFilter == BagFilterTab.EquipmentOnly && !isUtil) ||
                        (currentFilter == BagFilterTab.ChestsAndKeys && isUtil))
                    {
                        visibleItems.Add(st);
                    }
                }
            }

            for (int i = 0; i < storageSlots.Count; i++)
            {
                var item = i < visibleItems.Count ? visibleItems[i] : null;
                storageSlots[i].Bind(item);
            }

            int unlockedSlots = heroLoadout != null ? Mathf.Clamp(heroLoadout.MaxEquipmentSlots, 3, MAX_LOADOUT_SLOTS) : 3;
            for (int i = 0; i < loadoutSlots.Count; i++)
            {
                bool active = i < unlockedSlots;
                loadoutSlots[i].gameObject.SetActive(active);
                if (active)
                {
                    var item = i < inventoryManager.EquippedItems.Count ? inventoryManager.EquippedItems[i] : null;
                    loadoutSlots[i].Bind(item);
                }
            }

            int currentWeight = 0;
            for (int i = 0; i < inventoryManager.EquippedItems.Count; i++)
            {
                if (inventoryManager.EquippedItems[i]?.Data != null)
                {
                    currentWeight += inventoryManager.EquippedItems[i].Data.Weight;
                }
            }

            int maxWeight = heroLoadout != null ? heroLoadout.MaxWeightCapacity : 10;
            if (weightSlider != null)
            {
                weightSlider.value = maxWeight > 0 ? Mathf.Clamp01((float)currentWeight / maxWeight) : 0f;
            }
            if (weightText != null)
            {
                weightText.text = $"Tải Trọng: {currentWeight}/{maxWeight} W | Ô: {inventoryManager.EquippedItems.Count}/{unlockedSlots}";
            }

            if (selectedSlot == null || selectedSlot.BoundItem == null)
            {
                AutoSelectFirstOccupiedSlot();
            }

            if (selectedSlot != null)
            {
                RefreshDetailsPanel(selectedSlot.BoundItem);
            }
            else if (detailsPanel != null)
            {
                detailsPanel.SetActive(false);
            }
        }

        private void AutoSelectFirstOccupiedSlot()
        {
            EquipmentSlotUI firstOccupied = null;
            for (int i = 0; i < loadoutSlots.Count; i++)
            {
                if (loadoutSlots[i].gameObject.activeSelf && loadoutSlots[i].BoundItem != null)
                {
                    firstOccupied = loadoutSlots[i];
                    break;
                }
            }

            if (firstOccupied == null)
            {
                for (int i = 0; i < storageSlots.Count; i++)
                {
                    if (storageSlots[i].BoundItem != null)
                    {
                        firstOccupied = storageSlots[i];
                        break;
                    }
                }
            }

            if (selectedSlot != null)
            {
                selectedSlot.SetSelected(false);
            }
            selectedSlot = firstOccupied;
            if (selectedSlot != null)
            {
                selectedSlot.SetSelected(true);
            }
        }

        private void OnSlotSelected(EquipmentSlotUI slot)
        {
            if (selectedSlot != null) selectedSlot.SetSelected(false);
            selectedSlot = slot;
            if (selectedSlot != null) selectedSlot.SetSelected(true);

            RefreshDetailsPanel(selectedSlot != null ? selectedSlot.BoundItem : null);
        }

        private void RefreshDetailsPanel(InventoryItem item)
        {
            if (item == null)
            {
                if (detailsPanel != null) detailsPanel.SetActive(false);
                return;
            }

            if (detailsPanel != null) detailsPanel.SetActive(true);

            if (itemIconImage != null)
            {
                Sprite icon = item.DisplayIcon != null ? item.DisplayIcon : fallbackItemSprite;
                itemIconImage.sprite = icon;
                itemIconImage.color = Color.white;
                itemIconImage.preserveAspect = true;
                itemIconImage.gameObject.SetActive(icon != null);
            }

            if (item.Kind == InventoryItemKind.RewardChest && item.ChestData != null)
            {
                var chest = item.ChestData;
                if (itemNameText != null) itemNameText.text = chest.ChestName;
                if (elementBadgeStrip != null)
                {
                    elementBadgeStrip.SetCustomLabel("Rương Gacha", new Color(1f, 0.85f, 0.35f, 1f));
                }
                else if (elementBadgeText != null)
                {
                    elementBadgeText.text = "Loại: Rương Gacha";
                    elementBadgeText.color = new Color(1f, 0.85f, 0.35f, 1f);
                }
                if (attackInfoUI != null) attackInfoUI.Clear();
                if (weightBadgeText != null) weightBadgeText.text = $"{chest.EquipmentRollCount} Món";

                if (statsText != null)
                {
                    string info = $"{chest.Description}\nVàng: {chest.MinGold}–{chest.MaxGold} | Sao: {(chest.WishStarChance * 100f):F0}%\n<b>Tỉ lệ trang bị:</b>\n";
                    float total = chest.TotalWeight;
                    if (total > 0f && chest.LootTable != null)
                    {
                        for (int i = 0; i < chest.LootTable.Count; i++)
                        {
                            var entry = chest.LootTable[i];
                            if (entry == null || entry.Equipment == null) continue;
                            float pct = (entry.Weight / total) * 100f;
                            info += $"- {entry.Equipment.EquipmentName}: {pct:F0}%\n";
                        }
                    }
                    if (!string.IsNullOrEmpty(lastChestFeedback)) info += $"\n<color=#1D6B2A>{lastChestFeedback}</color>";
                    statsText.text = info;
                }

                if (equipButton != null) equipButton.gameObject.SetActive(false);
                if (unequipButton != null) unequipButton.gameObject.SetActive(false);
                if (upgradeButton != null) upgradeButton.gameObject.SetActive(false);
                if (openChestButton != null) openChestButton.gameObject.SetActive(true);
                if (sellButton != null) sellButton.gameObject.SetActive(true);
                return;
            }

            if (item.Kind == InventoryItemKind.DungeonKey && item.KeyData != null)
            {
                var key = item.KeyData;
                if (itemNameText != null) itemNameText.text = $"{key.KeyName} (x{item.Quantity})";
                if (elementBadgeStrip != null)
                {
                    elementBadgeStrip.SetCustomLabel("Chìa Khóa", new Color(0.45f, 0.90f, 1f, 1f));
                }
                else if (elementBadgeText != null)
                {
                    elementBadgeText.text = "Loại: Chìa Khóa";
                    elementBadgeText.color = new Color(0.45f, 0.90f, 1f, 1f);
                }
                if (attackInfoUI != null) attackInfoUI.Clear();
                if (weightBadgeText != null) weightBadgeText.text = $"x{item.Quantity}";
                if (statsText != null)
                {
                    statsText.text = $"<b>Vật phẩm vào Phụ Bản</b>\n{key.Description}\nSố lượng hiện có: {item.Quantity}/{key.MaxStack}\nBán: {key.SellGoldValue} Vàng/cái";
                }

                if (equipButton != null) equipButton.gameObject.SetActive(false);
                if (unequipButton != null) unequipButton.gameObject.SetActive(false);
                if (upgradeButton != null) upgradeButton.gameObject.SetActive(false);
                if (openChestButton != null) openChestButton.gameObject.SetActive(false);
                if (sellButton != null) sellButton.gameObject.SetActive(true);
                return;
            }

            if (item.Data == null)
            {
                if (detailsPanel != null) detailsPanel.SetActive(false);
                return;
            }

            if (openChestButton != null) openChestButton.gameObject.SetActive(false);
            if (upgradeButton != null) upgradeButton.gameObject.SetActive(true);
            if (sellButton != null) sellButton.gameObject.SetActive(true);

            if (itemNameText != null)
            {
                itemNameText.text = $"{item.Data.EquipmentName} (+{item.Level})";
            }

            if (elementBadgeStrip != null)
            {
                elementBadgeStrip.SetElements(item.EffectiveElements);
            }
            else if (elementBadgeText != null)
            {
                var elems = item.EffectiveElements;
                string elemText;
                if (elems != null && elems.Count > 1)
                {
                    var parts = new string[elems.Count];
                    for (int i = 0; i < elems.Count; i++) parts[i] = PixelFxPaletteMapper.GetElementNameVi(elems[i]);
                    elemText = string.Join("+", parts);
                }
                else
                {
                    elemText = PixelFxPaletteMapper.GetElementNameVi(item.EffectiveElement);
                }

                elementBadgeText.text = weightBadgeText != null
                    ? $"Hệ: {elemText}"
                    : $"Hệ: {elemText} | {item.Data.Weight}W";
                elementBadgeText.color = PixelFxPaletteMapper.GetElementColor(item.EffectiveElement);
            }

            if (attackInfoUI != null)
            {
                attackInfoUI.Bind(item);
            }

            if (weightBadgeText != null)
            {
                weightBadgeText.text = $"Nặng: {item.Data.Weight}W";
            }

            if (statsText != null)
            {
                string primLabel = item.Data.PrimaryStat != null ? item.Data.PrimaryStat.StatType.ToString() : "Stat";
                string info = $"<b>Trọng số: {item.Data.Weight} W</b>\n";
                info += $"Chính ({primLabel}): +{item.PrimaryStatValue:F1}\n";
                for (int i = 0; i < item.SubStats.Count; i++)
                {
                    info += $"- {item.SubStats[i].StatType}: +{item.SubStats[i].Value:F1}\n";
                }
                info += $"Phí nâng cấp: {item.Level * 25} Vàng";
                statsText.text = info;
            }

            bool isEquipped = false;
            if (inventoryManager != null)
            {
                for (int i = 0; i < inventoryManager.EquippedItems.Count; i++)
                {
                    if (inventoryManager.EquippedItems[i]?.InstanceId == item.InstanceId)
                    {
                        isEquipped = true;
                        break;
                    }
                }
            }

            if (equipButton != null) equipButton.gameObject.SetActive(!isEquipped);
            if (unequipButton != null) unequipButton.gameObject.SetActive(isEquipped);
        }

        public void OnClickOpenChest()
        {
            if (selectedSlot != null && selectedSlot.BoundItem != null && inventoryManager != null)
            {
                int lvl = playerProgression != null ? Mathf.Clamp(playerProgression.CurrentLevel, 1, 90) : 1;
                if (inventoryManager.OpenRewardChestItem(selectedSlot.BoundItem.InstanceId, lvl, out var res))
                {
                    lastChestFeedback = res.SummaryMessage;
                    selectedSlot = null;
                    AutoSelectFirstOccupiedSlot();
                    RefreshUI();
                }
            }
        }

        public void OnClickEquip()
        {
            if (selectedSlot != null && selectedSlot.BoundItem != null && inventoryManager != null)
            {
                inventoryManager.EquipItem(selectedSlot.BoundItem.InstanceId);
            }
        }

        public void OnClickUnequip()
        {
            if (selectedSlot != null && selectedSlot.BoundItem != null && inventoryManager != null)
            {
                inventoryManager.UnequipItem(selectedSlot.BoundItem.InstanceId);
            }
        }

        public void OnClickUpgrade()
        {
            if (selectedSlot != null && selectedSlot.BoundItem != null && inventoryManager != null)
            {
                inventoryManager.UpgradeItem(selectedSlot.BoundItem.InstanceId);
            }
        }

        public void OnClickSell()
        {
            if (selectedSlot != null && selectedSlot.BoundItem != null && inventoryManager != null)
            {
                inventoryManager.SellItem(selectedSlot.BoundItem.InstanceId, out _);
                if (detailsPanel != null) detailsPanel.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (inventoryManager != null)
            {
                inventoryManager.OnInventoryChanged -= RefreshUI;
            }
            if (heroLoadout != null)
            {
                heroLoadout.OnLoadoutChanged -= RefreshUI;
            }
        }
    }
}
