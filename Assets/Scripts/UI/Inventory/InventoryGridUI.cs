using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Visuals;

namespace EndlessBattle.UI.Inventory
{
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

        [Header("Item Details Popup")]
        [SerializeField] private GameObject detailsPanel;
        [SerializeField] private Image itemIconImage;
        [SerializeField] private Sprite fallbackItemSprite;
        [SerializeField] private TextMeshProUGUI itemNameText;
        [SerializeField] private TextMeshProUGUI elementBadgeText;
        [SerializeField] private TextMeshProUGUI statsText;
        [SerializeField] private Button equipButton;
        [SerializeField] private Button unequipButton;
        [SerializeField] private Button upgradeButton;
        [SerializeField] private Button sellButton;

        private InventoryManager inventoryManager;
        private EquipmentLoadout heroLoadout;
        private readonly List<EquipmentSlotUI> storageSlots = new List<EquipmentSlotUI>();
        private readonly List<EquipmentSlotUI> loadoutSlots = new List<EquipmentSlotUI>();
        private EquipmentSlotUI selectedSlot;

        private void Awake()
        {
            if (equipButton != null) equipButton.onClick.AddListener(OnClickEquip);
            if (unequipButton != null) unequipButton.onClick.AddListener(OnClickUnequip);
            if (upgradeButton != null) upgradeButton.onClick.AddListener(OnClickUpgrade);
            if (sellButton != null) sellButton.onClick.AddListener(OnClickSell);
            if (detailsPanel != null) detailsPanel.SetActive(false);
        }

        public void BindManager(InventoryManager manager, EquipmentLoadout loadout = null)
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

            if (inventoryManager != null)
            {
                inventoryManager.OnInventoryChanged += RefreshUI;
                if (heroLoadout != null) heroLoadout.OnLoadoutChanged += RefreshUI;
                InitializeSlots();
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

            for (int i = 0; i < storageSlots.Count; i++)
            {
                var item = i < inventoryManager.Storage.Count ? inventoryManager.Storage[i] : null;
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

            if (selectedSlot != null)
            {
                RefreshDetailsPanel(selectedSlot.BoundItem);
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
            if (item == null || item.Data == null)
            {
                if (detailsPanel != null) detailsPanel.SetActive(false);
                return;
            }

            if (detailsPanel != null) detailsPanel.SetActive(true);

            if (itemIconImage != null)
            {
                Sprite icon = item.Data.Icon != null ? item.Data.Icon : fallbackItemSprite;
                itemIconImage.sprite = icon;
                itemIconImage.color = Color.white;
                itemIconImage.preserveAspect = true;
                itemIconImage.gameObject.SetActive(icon != null);
            }

            if (itemNameText != null)
            {
                itemNameText.text = $"{item.Data.EquipmentName} (+{item.Level})";
            }

            if (elementBadgeText != null)
            {
                elementBadgeText.text = $"Hệ: {PixelFxPaletteMapper.GetElementNameVi(item.Data.ElementalType)} | {item.Data.Weight}W";
                elementBadgeText.color = PixelFxPaletteMapper.GetElementColor(item.Data.ElementalType);
            }

            if (statsText != null)
            {
                string primLabel = item.Data.PrimaryStat != null ? item.Data.PrimaryStat.StatType.ToString() : "Stat";
                string info = $"Chính ({primLabel}): +{item.PrimaryStatValue:F1}\n";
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
