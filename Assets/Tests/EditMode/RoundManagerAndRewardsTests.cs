using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Progression;
using EndlessBattle.Progression.Player;
using EndlessBattle.Progression.Waves;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class RoundManagerAndRewardsTests
    {
        private GameObject fieldGO;
        private BattleFieldManager field;
        private GameObject heroGO;
        private CombatEntity hero;
        private PlayerProgression progression;
        private GameObject roundManagerGO;
        private RoundManager roundManager;
        private WaveSpawner waveSpawner;
        private MonsterDataSO normalMonster;
        private MonsterDataSO bossMonster;

        [SetUp]
        public void Setup()
        {
            fieldGO = new GameObject("BattleField");
            field = fieldGO.AddComponent<BattleFieldManager>();
            field.SetupDefaultSlots();

            heroGO = new GameObject("Hero");
            hero = heroGO.AddComponent<CombatEntity>();
            progression = heroGO.AddComponent<PlayerProgression>();
            hero.InitializeAsHero(field);
            progression.BindHero(hero);
            field.AssignPlayerEntity(PlayerSlotType.P_Center, hero);

            roundManagerGO = new GameObject("RoundManager");
            waveSpawner = roundManagerGO.AddComponent<WaveSpawner>();
            roundManager = roundManagerGO.AddComponent<RoundManager>();
            waveSpawner.Bind(field);
            roundManager.Bind(field, waveSpawner, hero, progression);

            normalMonster = ScriptableObject.CreateInstance<MonsterDataSO>();
            normalMonster.SetRuntimeValues("mon_goblin", "Goblin", 100f, 10f, 0f, 5f, 5f);
            // expReward = 25, goldReward = 10 by default

            bossMonster = ScriptableObject.CreateInstance<MonsterDataSO>();
            bossMonster.SetRuntimeValues("mon_boss", "Demon Lord", 1000f, 50f, 50f, 20f, 20f, ElementalType.Fire, BodySize.Size2x2, SlotTier.Ground, true);
        }

        [TearDown]
        public void Teardown()
        {
            if (field != null) field.ClearAllEntities();
            if (fieldGO != null) Object.DestroyImmediate(fieldGO);
            if (heroGO != null) Object.DestroyImmediate(heroGO);
            if (roundManagerGO != null) Object.DestroyImmediate(roundManagerGO);
            if (normalMonster != null) Object.DestroyImmediate(normalMonster);
            if (bossMonster != null) Object.DestroyImmediate(bossMonster);
        }

        [Test]
        public void EnemyDefeat_AwardsExpAndGold_AndAdvancesWave()
        {
            // Create wave data with 1 monster
            var wave = ScriptableObject.CreateInstance<WaveDataSO>();
            wave.SetRuntimeValues(1, new List<MonsterSpawnEntry> { new MonsterSpawnEntry(normalMonster, 0) });

            var roundData = ScriptableObject.CreateInstance<RoundDataSO>();
            roundData.SetRuntimeValues(1, new List<WaveDataSO> { wave });
            roundManager.LoadRoundData(roundData);

            int initialGold = progression.Gold;
            float initialExp = progression.CurrentExp;

            roundManager.StartRound(1);
            Assert.IsTrue(roundManager.IsWaveInProgress);
            Assert.AreEqual(1, roundManager.CurrentWave);

            var enemy = field.GetFrontmostEnemy();
            Assert.IsNotNull(enemy);

            // Kill enemy
            enemy.Health.TakeDamage(500f, DamageType.TrueDamage, ElementalType.None, false);
            Assert.IsFalse(enemy.IsAlive);

            // Tick round manager to process wave status
            roundManager.Tick(0.1f);

            // 1. Rewards awarded
            Assert.IsTrue(progression.Gold > initialGold, "Gold must increase upon monster defeat!");
            Assert.IsTrue(progression.CurrentExp > initialExp, "Exp must increase upon monster defeat!");

            // 2. Wave completed and advanced to wave 2
            Assert.IsFalse(roundManager.IsWaveInProgress);
            Assert.AreEqual(2, roundManager.CurrentWave);

            Object.DestroyImmediate(wave);
            Object.DestroyImmediate(roundData);
        }

        [Test]
        public void Lv90BossDefeat_AwardsWishStar()
        {
            // Set player to Level 90
            progression.SetLevelAndStats(90, 0f, 0, 0);
            Assert.AreEqual(90, progression.CurrentLevel);
            Assert.AreEqual(0, progression.WishStars);

            // Set drop chance to 100% for deterministic testing
            roundManager.BossWishStarDropChance = 1.0f;

            field.SpawnEnemy(bossMonster, 0, out var bossEntity);
            Assert.IsNotNull(bossEntity);
            Assert.IsTrue(bossEntity.MonsterData.IsBoss);

            // Defeat boss and verify Wish Star award
            bossEntity.Health.TakeDamage(5000f, DamageType.TrueDamage, ElementalType.None, false);
            Assert.AreEqual(1, progression.WishStars, "Defeating Lv 90 boss must award 1 Wish Star!");
        }

        [Test]
        public void WaveDoesNotComplete_WhileReinforcementsArePending()
        {
            // Initial wave has 1 monster, but reinforcements has 1 monster scheduled after 5s
            var wave = ScriptableObject.CreateInstance<WaveDataSO>();
            var initialList = new List<MonsterSpawnEntry> { new MonsterSpawnEntry(normalMonster, 0) };
            var reinforcementList = new List<MonsterSpawnEntry> { new MonsterSpawnEntry(normalMonster, 1) };
            wave.SetRuntimeValues(1, initialList, reinforcementList, 5.0f);

            var roundData = ScriptableObject.CreateInstance<RoundDataSO>();
            roundData.SetRuntimeValues(1, new List<WaveDataSO> { wave });
            roundManager.LoadRoundData(roundData);

            roundManager.StartRound(1);
            Assert.IsFalse(waveSpawner.IsSpawningComplete, "Reinforcements must be pending!");

            // Kill initial monster immediately
            var initialEnemy = field.GetFrontmostEnemy();
            initialEnemy.Health.TakeDamage(500f, DamageType.TrueDamage, ElementalType.None, false);
            Assert.IsFalse(initialEnemy.IsAlive);

            // Tick 0.1s -> All currently living enemies are dead, but reinforcements are NOT done
            roundManager.Tick(0.1f);

            // Wave MUST STILL BE IN PROGRESS!
            Assert.IsTrue(roundManager.IsWaveInProgress, "Wave must NOT complete while reinforcements are pending!");
            Assert.AreEqual(1, roundManager.CurrentWave);

            // Advance time to trigger reinforcement spawn (5.0s)
            waveSpawner.Tick(5.1f);
            Assert.IsTrue(waveSpawner.IsSpawningComplete, "Spawning must now be complete!");

            // A living enemy is now on the field from reinforcements
            var reinforcedEnemy = field.GetFrontmostEnemy();
            Assert.IsNotNull(reinforcedEnemy);
            Assert.IsTrue(reinforcedEnemy.IsAlive);

            // Kill reinforcement
            reinforcedEnemy.Health.TakeDamage(500f, DamageType.TrueDamage, ElementalType.None, false);

            // Now tick round manager -> Wave completes!
            roundManager.Tick(0.1f);
            Assert.IsFalse(roundManager.IsWaveInProgress);
            Assert.AreEqual(2, roundManager.CurrentWave);

            Object.DestroyImmediate(wave);
            Object.DestroyImmediate(roundData);
        }
    }
}
