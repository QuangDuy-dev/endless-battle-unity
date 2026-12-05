using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Progression.Player;

namespace EndlessBattle.Progression.Inventory
{
    public class InventoryManager : MonoBehaviour
    {
        public const int STORAGE_CAPACITY = 24;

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

            if (itemToEquip == null || itemToEquip.Data == null) return false;

            // Check weight limit
            if (!heroEntity.Loadout.CanEquip(itemToEquip.Data))
            {
                return false;
            }

            // Remove from storage and add to equipped
            storage[storageIndex] = null;
            equippedItems.Add(itemToEquip);
            heroEntity.Loadout.Equip(itemToEquip.Data);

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

            heroEntity.Loadout.Unequip(item.Data);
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
            if (item == null || item.Data == null) return false;

            goldGained = item.Level * 10 * item.Data.Weight;
            if (equippedItems.Contains(item))
            {
                heroEntity?.Loadout?.Unequip(item.Data);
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
            if (item == null || item.Level >= 90) return false;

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
