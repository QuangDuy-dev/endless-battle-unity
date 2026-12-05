using System;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Events;

namespace EndlessBattle.Progression.Player
{
    public struct BossChestReward
    {
        public bool Opened;
        public int GoldAwarded;
        public int WishStarsAwarded;
    }

    public class PlayerProgression : MonoBehaviour
    {
        public const int MAX_LEVEL = 90;
        public const float BOSS_CHEST_WISH_STAR_CHANCE = 0.01f; // 1% drop chance

        [Header("Progression State")]
        [SerializeField] private int currentLevel = 1;
        [SerializeField] private float currentExp = 0f;
        [SerializeField] private int wishStars = 0;
        [SerializeField] private int gold = 0;
        [SerializeField] private int pendingBossChests = 0;

        private CombatEntity heroEntity;

        public int CurrentLevel => currentLevel;
        public float CurrentExp => currentExp;
        public int WishStars => wishStars;
        public int Gold => gold;
        public int PendingBossChests => pendingBossChests;

        public event Action<int> OnLevelUp;
        public event Action<float, float> OnExpChanged; // (current, required)
        public event Action<int> OnWishStarChanged;
        public event Action<int> OnGoldChanged;
        public event Action<int> OnBossChestCountChanged;
        public event Action<BossChestReward> OnBossChestOpened;

        public void BindHero(CombatEntity hero)
        {
            heroEntity = hero;
            ApplyStatsToHero();
        }

        public static float ExpRequiredForLevel(int level)
        {
            if (level >= MAX_LEVEL) return float.MaxValue;
            return Mathf.Round(100f * Mathf.Pow(level, 1.4f));
        }

        public void AddExp(float exp)
        {
            if (currentLevel >= MAX_LEVEL || exp <= 0f) return;

            currentExp += exp;
            float req = ExpRequiredForLevel(currentLevel);

            while (currentExp >= req && currentLevel < MAX_LEVEL)
            {
                currentExp -= req;
                currentLevel++;

                // Wish Star awarded at levels 10, 20, 30, 40, 50, 60, 70, 80, 90
                if (currentLevel % 10 == 0)
                {
                    AddWishStars(1);
                }

                ApplyStatsToHero();
                OnLevelUp?.Invoke(currentLevel);
                CombatEventBus.TriggerPlayerLevelUp(currentLevel);

                req = ExpRequiredForLevel(currentLevel);
            }

            OnExpChanged?.Invoke(currentExp, req);
        }

        public void AddWishStars(int amount)
        {
            if (amount <= 0) return;
            wishStars += amount;
            OnWishStarChanged?.Invoke(wishStars);
        }

        public bool SpendWishStars(int amount)
        {
            if (amount <= 0 || wishStars < amount) return false;
            wishStars -= amount;
            OnWishStarChanged?.Invoke(wishStars);
            return true;
        }

        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            gold += amount;
            OnGoldChanged?.Invoke(gold);
        }

        public bool SpendGold(int amount)
        {
            if (amount <= 0 || gold < amount) return false;
            gold -= amount;
            OnGoldChanged?.Invoke(gold);
            return true;
        }

        public void AddBossChest(int count = 1)
        {
            if (count <= 0) return;
            pendingBossChests += count;
            OnBossChestCountChanged?.Invoke(pendingBossChests);
        }

        public void SetBossChests(int count)
        {
            pendingBossChests = Mathf.Max(0, count);
            OnBossChestCountChanged?.Invoke(pendingBossChests);
        }

        public BossChestReward OpenBossChest(float? rollOverride = null)
        {
            var reward = new BossChestReward();
            if (pendingBossChests <= 0) return reward;

            pendingBossChests--;
            OnBossChestCountChanged?.Invoke(pendingBossChests);

            int goldReward = 150 + currentLevel * 15;
            AddGold(goldReward);

            float roll = rollOverride ?? UnityEngine.Random.value;
            int starsAwarded = roll < BOSS_CHEST_WISH_STAR_CHANCE ? 1 : 0;
            if (starsAwarded > 0)
            {
                AddWishStars(starsAwarded);
            }

            reward.Opened = true;
            reward.GoldAwarded = goldReward;
            reward.WishStarsAwarded = starsAwarded;
            OnBossChestOpened?.Invoke(reward);
            return reward;
        }

        public void SetLevelAndStats(int level, float exp, int stars, int g, int bossChests = 0)
        {
            currentLevel = Mathf.Clamp(level, 1, MAX_LEVEL);
            currentExp = exp;
            wishStars = Mathf.Max(0, stars);
            gold = Mathf.Max(0, g);
            pendingBossChests = Mathf.Max(0, bossChests);

            ApplyStatsToHero();
            OnExpChanged?.Invoke(currentExp, ExpRequiredForLevel(currentLevel));
            OnWishStarChanged?.Invoke(wishStars);
            OnGoldChanged?.Invoke(gold);
            OnBossChestCountChanged?.Invoke(pendingBossChests);
        }

        public void ApplyStatsToHero()
        {
            if (heroEntity == null) return;

            int step = currentLevel - 1;
            heroEntity.BaseStats.MaxHP = 200f + step * 35f;
            heroEntity.BaseStats.PhysicalAttack = 25f + step * 6f;
            heroEntity.BaseStats.MagicAttack = 25f + step * 6f;
            heroEntity.BaseStats.PhysicalDefense = 10f + step * 3f;
            heroEntity.BaseStats.MagicDefense = 10f + step * 3f;
            heroEntity.BaseStats.CritRate = 5f;
            heroEntity.BaseStats.CritDamage = 10f;
            heroEntity.BaseStats.GlobalCDR = 0f;
            heroEntity.BaseStats.Lifesteal = 0f;
            heroEntity.BaseStats.PhysicalPenetrationPercent = 0f;
            heroEntity.BaseStats.PhysicalPenetrationFlat = 0f;
            heroEntity.BaseStats.MagicPenetrationPercent = 0f;
            heroEntity.BaseStats.MagicPenetrationFlat = 0f;
            heroEntity.BaseStats.DamageAmpPercent = 0f;
            heroEntity.BaseStats.DamageReductionPercent = 0f;
            heroEntity.BaseStats.MaxWeightCapacity = 10;
            heroEntity.BaseStats.MaxEquipmentSlots = CharacterStats.BaseMaxEquipmentSlots;

            heroEntity.RecalculateStats();
            if (heroEntity.Health != null && !heroEntity.Health.IsAlive)
            {
                heroEntity.Health.Initialize(heroEntity.TotalStats.MaxHP);
            }
            else if (heroEntity.Health != null && heroEntity.Health.CurrentHP <= 0f)
            {
                heroEntity.Health.Initialize(heroEntity.TotalStats.MaxHP);
            }
        }
    }
}
