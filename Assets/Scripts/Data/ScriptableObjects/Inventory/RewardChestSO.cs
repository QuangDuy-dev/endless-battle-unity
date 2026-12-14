using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;

namespace EndlessBattle.Data.ScriptableObjects.Inventory
{
    [Serializable]
    public class ChestLootEntry
    {
        public EquipmentDataSO Equipment;
        [Min(1f)] public float Weight = 10f;
        public ElementalType ForcedElement = ElementalType.None;
    }

    /// <summary>
    /// Inspectable Gacha Reward Chest stored as an individual item inside the Player's Bag.
    /// Players can inspect drop pool & rates directly in TravelBook and click Open.
    /// </summary>
    [CreateAssetMenu(fileName = "Chest_DungeonReward", menuName = "EndlessBattle/Items/RewardChest")]
    public class RewardChestSO : ScriptableObject
    {
        [SerializeField] private string chestId = "chest_dungeon_default";
        [SerializeField] private string chestName = "Rương Phụ Bản";
        [TextArea(2, 3)]
        [SerializeField] private string description = "Mở để nhận trang bị đặc biệt, vàng và cơ hội nhận Ngôi Sao Hi Vọng.";
        [SerializeField] private Sprite icon;

        [Header("Gacha Rewards")]
        [SerializeField] [Min(1)] private int equipmentRollCount = 1;
        [SerializeField] private int minGold = 120;
        [SerializeField] private int maxGold = 260;
        [SerializeField] [Range(0f, 1f)] private float wishStarChance = 0.05f;
        [SerializeField] private List<ChestLootEntry> lootTable = new List<ChestLootEntry>();

        public string ChestId => chestId;
        public string ChestName => chestName;
        public string Description => description;
        public Sprite Icon => icon;
        public int EquipmentRollCount => Mathf.Max(1, equipmentRollCount);
        public int MinGold => Mathf.Max(0, minGold);
        public int MaxGold => Mathf.Max(MinGold, maxGold);
        public float WishStarChance => Mathf.Clamp01(wishStarChance);
        public IReadOnlyList<ChestLootEntry> LootTable => lootTable;

        public void Configure(
            string id,
            string displayName,
            string desc,
            Sprite chestIcon,
            int equipRolls,
            int goldMin,
            int goldMax,
            float starChance,
            List<ChestLootEntry> entries)
        {
            chestId = id;
            chestName = displayName;
            description = desc;
            icon = chestIcon;
            equipmentRollCount = Mathf.Max(1, equipRolls);
            minGold = Mathf.Max(0, goldMin);
            maxGold = Mathf.Max(minGold, goldMax);
            wishStarChance = Mathf.Clamp01(starChance);
            lootTable = entries ?? new List<ChestLootEntry>();
        }

        public float TotalWeight
        {
            get
            {
                float sum = 0f;
                if (lootTable != null)
                {
                    for (int i = 0; i < lootTable.Count; i++)
                    {
                        if (lootTable[i] != null && lootTable[i].Equipment != null)
                        {
                            sum += Mathf.Max(0.01f, lootTable[i].Weight);
                        }
                    }
                }
                return sum;
            }
        }

        public ChestLootEntry RollEntry()
        {
            float total = TotalWeight;
            if (total <= 0f || lootTable == null || lootTable.Count == 0) return null;

            float roll = UnityEngine.Random.Range(0f, total);
            float acc = 0f;
            ChestLootEntry lastValid = null;
            for (int i = 0; i < lootTable.Count; i++)
            {
                var e = lootTable[i];
                if (e == null || e.Equipment == null) continue;
                lastValid = e;
                acc += Mathf.Max(0.01f, e.Weight);
                if (roll <= acc) return e;
            }
            return lastValid;
        }
    }
}
