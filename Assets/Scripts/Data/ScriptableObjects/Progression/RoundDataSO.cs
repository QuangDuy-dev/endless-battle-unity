using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Inventory;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Visuals;

namespace EndlessBattle.Data.ScriptableObjects.Progression
{
    [Serializable]
    public class DungeonEntryCondition
    {
        [Min(1)] public int MinHeroLevel = 1;
        [Min(0)] public int RequiredClearedMainRound = 0;
        public DungeonKeySO RequiredKey;
        [Min(0)] public int RequiredKeyCount = 1;
        public bool ConsumeKeyOnEntry = true;
    }

    [CreateAssetMenu(fileName = "NewRound", menuName = "EndlessBattle/Progression/RoundData")]
    public class RoundDataSO : ScriptableObject
    {
        [Header("Mode & Identity")]
        [SerializeField] private RoundModeType roundMode = RoundModeType.MainEndless;
        [SerializeField] private string roundId = "round_01";
        [SerializeField] private string roundDisplayName = "Khu Rừng Bóng Tối";
        [TextArea(2, 3)]
        [SerializeField] private string description = "";
        [TextArea(2, 3)]
        [SerializeField] private string dungeonDescription = "";
        [SerializeField] [Min(1)] private int recommendedHeroLevel = 1;
        [SerializeField] private int roundIndex = 1;

        [Header("Environment & Waves")]
        [SerializeField] private BackgroundThemeSO backgroundTheme;
        [SerializeField] private List<WaveDataSO> waves = new List<WaveDataSO>();
        [SerializeField] private MonsterDataSO bossData;
        [Tooltip("Optional Dungeon Key dropped into Player Bag when clearing this Main Round's Boss.")]
        [SerializeField] private DungeonKeySO bossDropKey;
        [SerializeField] private List<EquipmentDataSO> equipmentPool = new List<EquipmentDataSO>();

        [Header("Dungeon & Lego Balance Overrides")]
        [Tooltip("Base Monster Level used for all waves in Dungeon mode unless overridden by Wave or SpawnEntry.")]
        [SerializeField] [Min(1)] private int dungeonBaseLevel = 30;
        [Tooltip("Optional override (>0) for Normal monsters' MaxWeightCapacity in this Round (0 = use each MonsterDataSO's default).")]
        [SerializeField] [Min(0)] private int normalMonsterMaxWeightOverride = 0;
        [SerializeField] private DungeonEntryCondition entryCondition = new DungeonEntryCondition();
        [SerializeField] private RewardChestSO completionChest;
        [SerializeField] [Min(1)] private int completionChestCount = 1;
        [SerializeField] [Min(0)] private int completionBonusGold = 250;
        [SerializeField] [Min(1)] private int fixedItemDropLevel = 0; // 0 = match difficulty Lv30/60/90/120
        [SerializeField] private float customHpMultiplier = 1.0f;
        [SerializeField] private float customAtkMultiplier = 1.0f;
        [SerializeField] private float customDefMultiplier = 1.0f;
        [SerializeField] private float customExpMultiplier = 1.0f;
        [SerializeField] private float customGoldMultiplier = 1.0f;

        public RoundModeType RoundMode => roundMode;
        public string RoundId => string.IsNullOrEmpty(roundId) ? name : roundId;
        public string RoundDisplayName => string.IsNullOrEmpty(roundDisplayName) ? $"Vòng {roundIndex}" : roundDisplayName;
        public string Description => description;
        public string DungeonDescription => !string.IsNullOrEmpty(dungeonDescription) ? dungeonDescription : description;
        public int RecommendedHeroLevel => Mathf.Max(1, recommendedHeroLevel);
        public int RoundIndex => roundIndex;
        public BackgroundThemeSO BackgroundTheme => backgroundTheme;
        public IReadOnlyList<WaveDataSO> Waves => waves;
        public MonsterDataSO BossData => bossData;
        public DungeonKeySO BossDropKey => bossDropKey;
        public IReadOnlyList<EquipmentDataSO> EquipmentPool => equipmentPool;

        public int DungeonBaseLevel => Mathf.Max(1, dungeonBaseLevel);
        public int NormalMonsterMaxWeightOverride => Mathf.Max(0, normalMonsterMaxWeightOverride);
        public DungeonEntryCondition EntryCondition => entryCondition;
        public RewardChestSO CompletionChest => completionChest;
        public int CompletionChestCount => Mathf.Max(1, completionChestCount);
        public int CompletionBonusGold => Mathf.Max(0, completionBonusGold);
        public int FixedItemDropLevel => Mathf.Max(0, fixedItemDropLevel);
        public float CustomHpMultiplier => Mathf.Max(0.1f, customHpMultiplier);
        public float CustomAtkMultiplier => Mathf.Max(0.1f, customAtkMultiplier);
        public float CustomDefMultiplier => Mathf.Max(0.1f, customDefMultiplier);
        public float CustomExpMultiplier => Mathf.Max(0.1f, customExpMultiplier);
        public float CustomGoldMultiplier => Mathf.Max(0.1f, customGoldMultiplier);

        public int ResolveMonsterLevel(WaveDataSO wave, MonsterSpawnEntry entry = null, int activeRoundNumber = 0)
        {
            if (entry != null && entry.LevelOverride > 0) return entry.LevelOverride;
            if (wave != null && wave.LevelOverride > 0) return wave.LevelOverride;
            if (roundMode == RoundModeType.Dungeon) return DungeonBaseLevel;
            int r = activeRoundNumber > 0 ? activeRoundNumber : Mathf.Max(1, roundIndex);
            int w = wave != null ? Mathf.Max(1, wave.WaveIndex) : 1;
            return (r - 1) * 10 + w;
        }

        public IReadOnlyList<EquipmentDataSO> GetEffectiveEquipmentPool(WaveDataSO wave)
        {
            if (wave != null && wave.EquipmentPool != null && wave.EquipmentPool.Count > 0)
            {
                return wave.EquipmentPool;
            }
            return equipmentPool;
        }

        public static int GetEquivalentRoundForDifficulty(DungeonDifficultyTier tier)
        {
            switch (tier)
            {
                case DungeonDifficultyTier.Easy_Lv30: return 3;
                case DungeonDifficultyTier.Normal_Lv60: return 6;
                case DungeonDifficultyTier.Hard_Lv90: return 9;
                case DungeonDifficultyTier.Nightmare_Lv120: return 12;
                default: return 3;
            }
        }

        public static int GetTargetHeroLevelForDifficulty(DungeonDifficultyTier tier)
        {
            switch (tier)
            {
                case DungeonDifficultyTier.Easy_Lv30: return 30;
                case DungeonDifficultyTier.Normal_Lv60: return 60;
                case DungeonDifficultyTier.Hard_Lv90: return 90;
                case DungeonDifficultyTier.Nightmare_Lv120: return 120;
                default: return 30;
            }
        }

        public void SetRuntimeValues(
            int index,
            List<WaveDataSO> waveList,
            MonsterDataSO boss = null,
            List<EquipmentDataSO> pool = null,
            BackgroundThemeSO bgTheme = null,
            DungeonKeySO dropKey = null)
        {
            roundMode = RoundModeType.MainEndless;
            roundIndex = index;
            if (string.IsNullOrEmpty(roundId)) roundId = $"round_{index:00}";
            waves = waveList ?? new List<WaveDataSO>();
            bossData = boss;
            if (pool != null) equipmentPool = pool;
            if (bgTheme != null) backgroundTheme = bgTheme;
            if (dropKey != null) bossDropKey = dropKey;
        }

        public void ConfigureDungeonMeta(string title, string desc, int recLevel)
        {
            if (!string.IsNullOrEmpty(title)) roundDisplayName = title;
            if (!string.IsNullOrEmpty(desc))
            {
                dungeonDescription = desc;
                if (string.IsNullOrEmpty(description)) description = desc;
            }
            if (recLevel > 0) recommendedHeroLevel = recLevel;
        }

        public void ConfigureAsDungeon(
            string id,
            string displayName,
            string desc,
            List<WaveDataSO> waveList,
            List<EquipmentDataSO> sharedPool,
            BackgroundThemeSO bgTheme,
            DungeonEntryCondition condition,
            RewardChestSO rewardChest,
            int chestCount = 1,
            int bonusGold = 250,
            float hpMult = 1f,
            float atkMult = 1f,
            float defMult = 1f,
            int baseMonsterLevel = 30,
            int maxWeightOverride = 0)
        {
            roundMode = RoundModeType.Dungeon;
            roundId = id;
            roundDisplayName = displayName;
            dungeonBaseLevel = Mathf.Max(1, baseMonsterLevel);
            normalMonsterMaxWeightOverride = Mathf.Max(0, maxWeightOverride);
            description = desc;
            roundIndex = 1;
            waves = waveList ?? new List<WaveDataSO>();
            equipmentPool = sharedPool ?? new List<EquipmentDataSO>();
            backgroundTheme = bgTheme;
            entryCondition = condition ?? new DungeonEntryCondition();
            completionChest = rewardChest;
            completionChestCount = Mathf.Max(1, chestCount);
            completionBonusGold = Mathf.Max(0, bonusGold);
            customHpMultiplier = Mathf.Max(0.1f, hpMult);
            customAtkMultiplier = Mathf.Max(0.1f, atkMult);
            customDefMultiplier = Mathf.Max(0.1f, defMult);
        }
    }
}
