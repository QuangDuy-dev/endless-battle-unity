using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Progression.Inventory;

namespace EndlessBattle.UI.HUD
{
    public class EquipmentChainHUD : MonoBehaviour
    {
        public const int MAX_SLOTS = 24;
        public const int SLOTS_PER_ROW = 6;

        [SerializeField] private Transform slotsContainer;
        [SerializeField] private EquipmentChainSlotUI slotPrefab;

        private readonly List<EquipmentChainSlotUI> spawnedSlots = new List<EquipmentChainSlotUI>();
        private readonly Dictionary<SkillInstance, int> queuePosByInstance = new Dictionary<SkillInstance, int>();
        private readonly HashSet<SkillInstance> usedInstances = new HashSet<SkillInstance>();

        private InventoryManager boundInventory;
        private EquipmentLoadout boundLoadout;
        private SkillQueueController boundQueue;

        public void Bind(InventoryManager inventory, EquipmentLoadout loadout, SkillQueueController queue)
        {
            if (boundInventory != null) boundInventory.OnInventoryChanged -= Refresh;
            if (boundLoadout != null) boundLoadout.OnLoadoutChanged -= Refresh;

            boundInventory = inventory;
            boundLoadout = loadout;
            boundQueue = queue;

            if (boundInventory != null) boundInventory.OnInventoryChanged += Refresh;
            if (boundLoadout != null) boundLoadout.OnLoadoutChanged += Refresh;

            EnsureSlotsPool();
            Refresh();
        }

        private void EnsureSlotsPool()
        {
            if (slotsContainer == null || slotPrefab == null || spawnedSlots.Count > 0) return;

            for (int i = 0; i < MAX_SLOTS; i++)
            {
                var slot = Instantiate(slotPrefab, slotsContainer);
                slot.name = $"ChainSlot_{i:00}";
                slot.gameObject.SetActive(false);
                spawnedSlots.Add(slot);
            }
        }

        public void Refresh()
        {
            EnsureSlotsPool();
            if (spawnedSlots.Count == 0) return;

            int unlockedCount = boundLoadout != null ? Mathf.Clamp(boundLoadout.MaxEquipmentSlots, 3, MAX_SLOTS) : 3;
            BuildQueuePositions();
            usedInstances.Clear();

            var equipped = boundInventory != null ? boundInventory.EquippedItems : null;
            var allRegistered = boundQueue != null ? boundQueue.AllRegisteredSkills : null;

            for (int i = 0; i < spawnedSlots.Count; i++)
            {
                var slot = spawnedSlots[i];
                bool isUnlocked = i < unlockedCount;
                slot.gameObject.SetActive(isUnlocked);
                if (!isUnlocked) continue;

                InventoryItem item = equipped != null && i < equipped.Count ? equipped[i] : null;
                SkillInstance skillInst = null;
                int queuePos = -1;

                if (item != null && item.Data != null && item.Data.GrantedSkill != null && allRegistered != null)
                {
                    // Match each equipped slot 1-to-1 with its own distinct SkillInstance (supports duplicate weapons!)
                    for (int k = 0; k < allRegistered.Count; k++)
                    {
                        var candidate = allRegistered[k];
                        if (candidate != null && candidate.Definition == item.Data.GrantedSkill && !usedInstances.Contains(candidate))
                        {
                            skillInst = candidate;
                            usedInstances.Add(candidate);
                            break;
                        }
                    }

                    if (skillInst != null)
                    {
                        queuePosByInstance.TryGetValue(skillInst, out queuePos);
                    }
                }

                slot.Bind(item, skillInst, queuePos);

                bool hasNextInSameRow = (i + 1 < unlockedCount) && ((i + 1) % SLOTS_PER_ROW != 0);
                slot.SetConnectorVisible(hasNextInSameRow);
            }
        }

        private void BuildQueuePositions()
        {
            queuePosByInstance.Clear();
            if (boundQueue == null) return;

            int pos = 1;
            foreach (var s in boundQueue.ReadyQueue)
            {
                if (s != null)
                {
                    queuePosByInstance[s] = pos;
                }
                pos++;
            }
        }

        private void OnDestroy()
        {
            if (boundInventory != null) boundInventory.OnInventoryChanged -= Refresh;
            if (boundLoadout != null) boundLoadout.OnLoadoutChanged -= Refresh;
        }
    }
}
