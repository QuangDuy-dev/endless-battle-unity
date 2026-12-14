using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Inventory;
using EndlessBattle.Progression.Player;

namespace EndlessBattle.Progression.Inventory
{
    public struct ChestOpenResult
    {
        public bool Opened;
        public int GoldAwarded;
        public int WishStarsAwarded;
        public List<InventoryItem> RolledEquipments;
        public string SummaryMessage;
    }

    public class InventoryManager : MonoBehaviour
    {
        public const int STORAGE_CAPACITY = 36;

        [SerializeField] private CombatEntity heroEntity;
        [SerializeField] private PlayerProgression progression;

        // 24 fixed storage slots
        private readonly InventoryItem[] storage = new InventoryItem[STORAGE_CAPACITY];
        private readonly List<InventoryItem> equippedItems = new List<InventoryItem>();

        public IReadOnlyList<InventoryItem> Storage => storage;
        public IReadOnlyList<InventoryItem> EquippedItems => equippedItems;

        public event Action OnInventoryChanged;
        public event Action<InventoryItem> OnItemEquipped;
        public event Action<InventoryItem> OnItemUnequipped;
        public event Action<ChestOpenResult> OnRewardChestOpened;

        private void Awake()
        {
            if (heroEntity == null) heroEntity = GetComponent<CombatEntity>();
            if (progression == null) progression = GetComponent<PlayerProgression>();
        }

        public void Bind(CombatEntity hero, PlayerProgression prog)
        {
            heroEntity = hero;
            progression = prog;
        }

        public int GetFirstEmptyStorageSlot()
        {
            for (int i = 0; i < STORAGE_CAPACITY; i++)
            {
                if (storage[i] == null) return i;
            }
            return -1;
        }

        public bool AddItem(InventoryItem item, int preferredSlot = -1)
        {
            if (item == null) return false;

            // Stack DungeonKeys automatically into existing slot with same KeyId
            if (item.Kind == InventoryItemKind.DungeonKey && item.KeyData != null && item.Quantity > 0)
            {
                int remaining = item.Quantity;
                int maxStack = item.KeyData.MaxStack;
                bool stacked = false;
                for (int i = 0; i < STORAGE_CAPACITY && remaining > 0; i++)
                {
                    var slotItem = storage[i];
                    if (slotItem != null && slotItem.Kind == InventoryItemKind.DungeonKey &&
                        slotItem.KeyData != null && slotItem.KeyData.KeyId == item.KeyData.KeyId &&
                        slotItem.Quantity < maxStack)
                    {
                        int add = Mathf.Min(remaining, maxStack - slotItem.Quantity);
                        slotItem.Quantity += add;
                        remaining -= add;
                        stacked = true;
                    }
                }

                if (remaining <= 0)
                {
                    if (stacked)
                    {
                        OnInventoryChanged?.Invoke();
                        CombatEventBus.TriggerInventoryChanged();
                    }
                    return true;
                }
                item.Quantity = remaining;
            }

            int targetSlot = preferredSlot;
            if (targetSlot < 0 || targetSlot >= STORAGE_CAPACITY || storage[targetSlot] != null)
            {
                targetSlot = GetFirstEmptyStorageSlot();
            }

            if (targetSlot < 0) return false; // Storage full

            storage[targetSlot] = item;
            OnInventoryChanged?.Invoke();
            CombatEventBus.TriggerInventoryChanged();
            return true;
        }

        public int GetKeyCount(string keyId)
        {
            if (string.IsNullOrEmpty(keyId)) return 0;
            int total = 0;
            for (int i = 0; i < STORAGE_CAPACITY; i++)
            {
                var item = storage[i];
                if (item != null && item.Kind == InventoryItemKind.DungeonKey &&
                    item.KeyData != null && item.KeyData.KeyId == keyId)
                {
                    total += Mathf.Max(0, item.Quantity);
                }
            }
            return total;
        }

        public bool ConsumeKey(string keyId, int count = 1)
        {
            if (string.IsNullOrEmpty(keyId) || count <= 0) return false;
            if (GetKeyCount(keyId) < count) return false;

            int needed = count;
            for (int i = 0; i < STORAGE_CAPACITY && needed > 0; i++)
            {
                var item = storage[i];
                if (item != null && item.Kind == InventoryItemKind.DungeonKey &&
                    item.KeyData != null && item.KeyData.KeyId == keyId)
                {
                    int take = Mathf.Min(needed, item.Quantity);
                    item.Quantity -= take;
                    needed -= take;
                    if (item.Quantity <= 0)
                    {
                        storage[i] = null;
                    }
                }
            }

            OnInventoryChanged?.Invoke();
            CombatEventBus.TriggerInventoryChanged();
            return true;
        }

        public bool OpenRewardChestItem(string instanceId, int dropItemLevel, out ChestOpenResult result)
        {
            result = new ChestOpenResult { RolledEquipments = new List<InventoryItem>() };
            var chestItem = FindItem(instanceId);
            if (chestItem == null || chestItem.Kind != InventoryItemKind.RewardChest || chestItem.ChestData == null)
            {
                result.SummaryMessage = "Không tìm thấy Rương hợp lệ.";
                return false;
            }

            var chest = chestItem.ChestData;
            int gold = UnityEngine.Random.Range(chest.MinGold, chest.MaxGold + 1);
            int stars = (chest.WishStarChance > 0f && UnityEngine.Random.value <= chest.WishStarChance) ? 1 : 0;

            if (progression != null)
            {
                if (gold > 0) progression.AddGold(gold);
                if (stars > 0) progression.AddWishStars(stars);
            }

            RemoveItem(instanceId);

            int rolls = chest.EquipmentRollCount;
            int lvl = Mathf.Clamp(dropItemLevel, 1, 90);
            for (int i = 0; i < rolls; i++)
            {
                var entry = chest.RollEntry();
                if (entry != null && entry.Equipment != null)
                {
                    var rolled = EquipmentGenerator.Generate(entry.Equipment, lvl, 1, entry.ForcedElement);
                    if (rolled != null)
                    {
                        AddItem(rolled);
                        result.RolledEquipments.Add(rolled);
                    }
                }
            }

            result.Opened = true;
            result.GoldAwarded = gold;
            result.WishStarsAwarded = stars;
            result.SummaryMessage = result.RolledEquipments.Count > 0
                ? $"Mở {chest.ChestName}: +{gold} Vàng" + (stars > 0 ? $", +{stars} Sao" : "") + $", nhận {result.RolledEquipments[0].DisplayName}!"
                : $"Mở {chest.ChestName}: +{gold} Vàng" + (stars > 0 ? $", +{stars} Sao!" : "!");

            OnRewardChestOpened?.Invoke(result);
            OnInventoryChanged?.Invoke();
            CombatEventBus.TriggerInventoryChanged();
            return true;
        }

        public bool RemoveItem(string instanceId)
        {
            for (int i = 0; i < STORAGE_CAPACITY; i++)
            {
                if (storage[i] != null && storage[i].InstanceId == instanceId)
                {
                    storage[i] = null;
                    OnInventoryChanged?.Invoke();
                    CombatEventBus.TriggerInventoryChanged();
                    return true;
                }
            }
            return false;
        }

        public InventoryItem FindItem(string instanceId)
        {
            for (int i = 0; i < STORAGE_CAPACITY; i++)
            {
                if (storage[i] != null && storage[i].InstanceId == instanceId)
                {
                    return storage[i];
                }
            }
            for (int i = 0; i < equippedItems.Count; i++)
            {
                if (equippedItems[i] != null && equippedItems[i].InstanceId == instanceId)
                {
                    return equippedItems[i];
                }
            }
            return null;
        }

        public bool EquipItem(string instanceId)
        {
            if (heroEntity == null || heroEntity.Loadout == null) return false;

            int storageIndex = -1;
            InventoryItem itemToEquip = null;
            for (int i = 0; i < STORAGE_CAPACITY; i++)
            {
                if (storage[i] != null && storage[i].InstanceId == instanceId)
                {
                    storageIndex = i;
                    itemToEquip = storage[i];
                    break;
                }
            }

            if (itemToEquip == null || itemToEquip.Kind != InventoryItemKind.Equipment || itemToEquip.Data == null) return false;

            // Check weight limit
            if (!heroEntity.Loadout.CanEquip(itemToEquip.Data))
            {
                return false;
            }

            // Remove from storage and add to equipped
            storage[storageIndex] = null;
            equippedItems.Add(itemToEquip);
            heroEntity.Loadout.Equip(
                itemToEquip.Data,
                itemToEquip.EffectiveElement,
                itemToEquip.InstanceId,
                itemToEquip.Level,
                itemToEquip.EffectiveElements);

            // Apply equipment stats to hero
            ApplyAllEquipmentStatsToHero();

            OnItemEquipped?.Invoke(itemToEquip);
            OnInventoryChanged?.Invoke();
            CombatEventBus.TriggerInventoryChanged();
            return true;
        }

        public bool UnequipItem(string instanceId)
        {
            if (heroEntity == null || heroEntity.Loadout == null) return false;

            int emptySlot = GetFirstEmptyStorageSlot();
            if (emptySlot < 0) return false; // Storage full

            InventoryItem item = null;
            for (int i = 0; i < equippedItems.Count; i++)
            {
                if (equippedItems[i] != null && equippedItems[i].InstanceId == instanceId)
                {
                    item = equippedItems[i];
                    equippedItems.RemoveAt(i);
                    break;
                }
            }

            if (item == null) return false;

            heroEntity.Loadout.Unequip(item.Data, item.InstanceId);
            storage[emptySlot] = item;

            ApplyAllEquipmentStatsToHero();

            OnItemUnequipped?.Invoke(item);
            OnInventoryChanged?.Invoke();
            CombatEventBus.TriggerInventoryChanged();
            return true;
        }

        public bool SellItem(string instanceId, out int goldGained)
        {
            goldGained = 0;
            var item = FindItem(instanceId);
            if (item == null) return false;

            if (item.Kind == InventoryItemKind.Equipment)
            {
                if (item.Data == null) return false;
                goldGained = item.Level * 10 * item.Data.Weight;
            }
            else if (item.Kind == InventoryItemKind.RewardChest)
            {
                goldGained = 50;
            }
            else if (item.Kind == InventoryItemKind.DungeonKey)
            {
                goldGained = item.KeyData != null ? item.KeyData.SellGoldValue * item.Quantity : 25;
            }

            if (equippedItems.Contains(item))
            {
                heroEntity?.Loadout?.Unequip(item.Data, item.InstanceId);
                equippedItems.Remove(item);
                ApplyAllEquipmentStatsToHero();
            }
            else
            {
                RemoveItem(instanceId);
            }

            if (progression != null)
            {
                progression.AddGold(goldGained);
            }

            OnInventoryChanged?.Invoke();
            CombatEventBus.TriggerInventoryChanged();
            return true;
        }

        public bool UpgradeItem(string instanceId)
        {
            var item = FindItem(instanceId);
            if (item == null || item.Kind != InventoryItemKind.Equipment || item.Level >= 90) return false;

            int cost = item.Level * 25;
            if (progression != null && !progression.SpendGold(cost))
            {
                return false;
            }

            item.Level++;
            item.RecalculateStats();

            // Re-scale sub-stats for the new level
            for (int i = 0; i < item.SubStats.Count; i++)
            {
                float newVal = SubStatRollTableSO.CalculateSubStatValue(item.SubStats[i].StatType, item.Level);
                item.SubStats[i] = new SubStatRoll(item.SubStats[i].StatType, newVal);
            }

            ApplyAllEquipmentStatsToHero();
            if (heroEntity != null && heroEntity.Loadout != null && equippedItems.Contains(item))
            {
                heroEntity.Loadout.Unequip(item.Data, item.InstanceId);
                heroEntity.Loadout.Equip(item.Data, item.EffectiveElement, item.InstanceId, item.Level, item.EffectiveElements);
            }
            OnInventoryChanged?.Invoke();
            CombatEventBus.TriggerInventoryChanged();
            return true;
        }

        public void ApplyAllEquipmentStatsToHero()
        {
            if (heroEntity == null) return;

            // Reset equipment modifier container
            heroEntity.EquipmentStats.ResetToZero();

            // Aggregate all equipped equipment stats
            for (int i = 0; i < equippedItems.Count; i++)
            {
                var eq = equippedItems[i];
                if (eq == null || eq.Data == null) continue;

                // Primary Stat
                if (eq.Data.PrimaryStat != null)
                {
                    heroEntity.EquipmentStats.AddStat(eq.Data.PrimaryStat.StatType, eq.PrimaryStatValue);
                }

                // Sub Stats
                for (int s = 0; s < eq.SubStats.Count; s++)
                {
                    heroEntity.EquipmentStats.AddStat(eq.SubStats[s].StatType, eq.SubStats[s].Value);
                }
            }

            heroEntity.RecalculateStats();
        }

        public void Clear()
        {
            for (int i = 0; i < STORAGE_CAPACITY; i++) storage[i] = null;
            equippedItems.Clear();
            OnInventoryChanged?.Invoke();
        }
    }
}
