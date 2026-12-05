using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Progression;
using EndlessBattle.Progression.Player;
using EndlessBattle.Progression.Waves;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class OverhaulMechanicsTests
    {
        private GameObject fieldGO;
        private BattleFieldManager field;
        private GameObject heroGO;
        private CombatEntity hero;
        private PlayerProgression progression;
        private TalentTreeManager talentManager;
        private GameObject roundGO;
        private WaveSpawner spawner;
        private RoundManager roundManager;

        private readonly List<Object> createdAssets = new List<Object>();

        [SetUp]
        public void Setup()
        {
            fieldGO = new GameObject("BattleField");
            field = fieldGO.AddComponent<BattleFieldManager>();
            field.SetupDefaultSlots();

            heroGO = new GameObject("Hero");
            hero = heroGO.AddComponent<CombatEntity>();
            progression = heroGO.AddComponent<PlayerProgression>();
            talentManager = heroGO.AddComponent<TalentTreeManager>();

            hero.InitializeAsHero(field);
            progression.BindHero(hero);
            talentManager.Bind(progression, hero);
            field.AssignPlayerEntity(PlayerSlotType.P_Center, hero);

            roundGO = new GameObject("RoundManager");
            spawner = roundGO.AddComponent<WaveSpawner>();
            roundManager = roundGO.AddComponent<RoundManager>();
            spawner.Bind(field);
            roundManager.Bind(field, spawner, hero, progression);
        }

        [TearDown]
        public void Teardown()
        {
            if (field != null) field.ClearAllEntities();
            if (fieldGO != null) Object.DestroyImmediate(fieldGO);
            if (heroGO != null) Object.DestroyImmediate(heroGO);
            if (roundGO != null) Object.DestroyImmediate(roundGO);

            for (int i = 0; i < createdAssets.Count; i++)
            {
                if (createdAssets[i] != null) Object.DestroyImmediate(createdAssets[i]);
            }
            createdAssets.Clear();
        }

        private EquipmentDataSO CreateDummyEquipment(string id, int weight = 1)
        {
            var eq = ScriptableObject.CreateInstance<EquipmentDataSO>();
            eq.SetRuntimeValues(id, id, EquipmentCategory.Melee, ElementalType.None, weight,
                new PrimaryStatDefinition(StatType.PhysicalAttack, 10f, 1f));
            createdAssets.Add(eq);
            return eq;
        }

        private MonsterDataSO CreateDummyMonster(string id)
        {
            var mon = ScriptableObject.CreateInstance<MonsterDataSO>();
            mon.SetRuntimeValues(id, id, 50f, 5f, 0f, 0f, 0f);
            createdAssets.Add(mon);
            return mon;
        }

        [Test]
        public void EquipmentSlotCap_StartsAt3_AndExpandsUpTo24ViaTalent()
        {
            // Give hero plenty of weight capacity so only slot count limits equipping
            hero.BaseStats.MaxWeightCapacity = 100;
            hero.RecalculateStats();

            Assert.AreEqual(3, hero.Loadout.MaxEquipmentSlots, "Hero must start with 3 equipment slots");

            var items = new List<EquipmentDataSO>();
            for (int i = 0; i < 25; i++)
            {
                items.Add(CreateDummyEquipment($"eq_slot_test_{i}", 1));
            }

            Assert.IsTrue(hero.Loadout.Equip(items[0]));
            Assert.IsTrue(hero.Loadout.Equip(items[1]));
            Assert.IsTrue(hero.Loadout.Equip(items[2]));
            Assert.IsFalse(hero.Loadout.Equip(items[3]), "4th item must be blocked at 3/3 equipment slots");

            // Default talents include talent_equip_slot (+1 slot per level, max 21 -> 3 + 21 = 24)
            talentManager.SetupDefaultTalents();
            progression.AddWishStars(25);

            for (int lvl = 0; lvl < 21; lvl++)
            {
                Assert.IsTrue(talentManager.UpgradeTalent("talent_equip_slot"), $"Failed upgrade at level {lvl}");
            }

            Assert.IsFalse(talentManager.UpgradeTalent("talent_equip_slot"), "Should not exceed maxLevel 21");
            Assert.AreEqual(24, hero.Loadout.MaxEquipmentSlots, "MaxEquipmentSlots must reach 24 at max talent level");

            for (int i = 3; i < 24; i++)
            {
                Assert.IsTrue(hero.Loadout.Equip(items[i]), $"Should be able to equip item #{i + 1} up to 24");
            }
            Assert.IsFalse(hero.Loadout.Equip(items[24]), "25th item must be blocked at 24/24 equipment slots");
        }

        [Test]
        public void BossChest_DropsWishStar_AtOnePercentRate()
        {
            Assert.AreEqual(0.01f, PlayerProgression.BOSS_CHEST_WISH_STAR_CHANCE, 0.0001f);

            int initialStars = progression.WishStars;
            progression.AddBossChest(2);
            Assert.AreEqual(2, progression.PendingBossChests);

            var hitReward = progression.OpenBossChest(0.005f);
            Assert.IsTrue(hitReward.Opened);
            Assert.AreEqual(1, hitReward.WishStarsAwarded, "Roll < 0.01f must award 1 Wishing Star");
            Assert.AreEqual(initialStars + 1, progression.WishStars);
            Assert.AreEqual(1, progression.PendingBossChests);

            var missReward = progression.OpenBossChest(0.015f);
            Assert.IsTrue(missReward.Opened);
            Assert.AreEqual(0, missReward.WishStarsAwarded, "Roll >= 0.01f must award 0 Wishing Stars");
            Assert.Greater(missReward.GoldAwarded, 0);
            Assert.AreEqual(0, progression.PendingBossChests);
        }

        [Test]
        public void BattleFieldManager_DyingSlotLock_PreventsRespawnUntilDeathCompletes()
        {
            var monster = CreateDummyMonster("mon_lock_test");
            Assert.IsTrue(field.SpawnEnemy(monster, 0, out CombatEntity enemy));
            Assert.IsNotNull(enemy);
            Assert.IsFalse(field.HasDyingEnemies());

            field.BeginEnemyDeath(enemy);
            Assert.IsTrue(field.HasDyingEnemies(), "Slot 0 must be marked dying");
            Assert.IsFalse(field.CanSpawnEnemy(0, BodySize.Size1x1), "Dying slot must remain locked against new spawns");

            field.CompleteEnemyDeath(enemy);
            Assert.IsFalse(field.HasDyingEnemies(), "Slot 0 dying lock must clear after CompleteEnemyDeath");
            Assert.IsTrue(field.CanSpawnEnemy(0, BodySize.Size1x1), "Slot 0 must be spawnable after death completes");
        }

        [Test]
        public void RoundManager_MultiSubWaveProgression_AdvancesThroughSubWavesBeforeClearingWave()
        {
            var m1 = CreateDummyMonster("mon_sub1");
            var m2 = CreateDummyMonster("mon_sub2");

            var sub1 = new SubWaveData(1, new List<MonsterSpawnEntry> { new MonsterSpawnEntry(m1, 0) }, null, 0f, 0f);
            var sub2 = new SubWaveData(2, new List<MonsterSpawnEntry> { new MonsterSpawnEntry(m2, 1) }, null, 0f, 0f);

            var wave = ScriptableObject.CreateInstance<WaveDataSO>();
            wave.SetSubWaves(1, new List<SubWaveData> { sub1, sub2 });
            createdAssets.Add(wave);

            var roundData = ScriptableObject.CreateInstance<RoundDataSO>();
            roundData.SetRuntimeValues(1, new List<WaveDataSO> { wave });
            createdAssets.Add(roundData);

            roundManager.LoadRoundData(roundData);
            roundManager.StartRound(1);

            Assert.IsTrue(roundManager.IsWaveInProgress);
            Assert.AreEqual(1, roundManager.CurrentSubWaveNumber);
            Assert.AreEqual(2, roundManager.TotalSubWaves);

            var e1 = field.GetFrontmostEnemy();
            Assert.IsNotNull(e1);
            e1.Health.TakeDamage(500f, DamageType.TrueDamage, ElementalType.None, false);
            roundManager.Tick(0.1f);

            Assert.IsTrue(roundManager.IsWaveInProgress, "Wave must remain in progress while SubWave 2 is active");
            Assert.AreEqual(2, roundManager.CurrentSubWaveNumber);

            var e2 = field.GetFrontmostEnemy();
            Assert.IsNotNull(e2, "SubWave 2 enemy must spawn");
            e2.Health.TakeDamage(500f, DamageType.TrueDamage, ElementalType.None, false);
            roundManager.Tick(0.1f);

            Assert.IsFalse(roundManager.IsWaveInProgress, "Wave must complete after final SubWave is cleared");
        }

        [Test]
        public void BattleFieldManager_ClearAllEntities_PreservesHeroAndDestroysMinionsAndEnemies()
        {
            var mon = CreateDummyMonster("mon_clear_test");
            var minion = field.SpawnPlayerMinion(mon, PlayerSlotType.P_Front);
            Assert.IsNotNull(minion);
            Assert.IsTrue(field.SpawnEnemy(mon, 0, out var enemy));
            Assert.IsNotNull(enemy);

            field.ClearAllEntities();

            Assert.IsTrue(hero != null && hero.gameObject != null, "Hero GameObject must never be destroyed by ClearAllEntities");
            Assert.AreSame(hero, field.GetPlayerSlotEntity(PlayerSlotType.P_Center), "Hero must remain assigned in P_Center");
            Assert.IsTrue(minion == null, "Non-hero player minion must be destroyed by ClearAllEntities");
            Assert.IsTrue(enemy == null, "Enemy must be destroyed by ClearAllEntities");
            Assert.AreEqual(0, field.GetAllLivingEnemies().Count);
        }

        [Test]
        public void CombatEntity_HandleDied_InvokesOnEntityDiedBeforeCombatEventBus()
        {
            var mon = CreateDummyMonster("mon_death_order");
            Assert.IsTrue(field.SpawnEnemy(mon, 0, out var enemy));

            var callOrder = new List<string>();
            enemy.OnEntityDied += _ => callOrder.Add("OnEntityDied");
            System.Action<EndlessBattle.Core.Events.EntityLifecycleContext> busHandler = ctx =>
            {
                if (ReferenceEquals(ctx.Entity, enemy))
                {
                    callOrder.Add("CombatEventBus");
                }
            };
            EndlessBattle.Core.Events.CombatEventBus.EntityDied += busHandler;

            try
            {
                enemy.Health.TakeDamage(500f, DamageType.TrueDamage, ElementalType.None, false);
            }
            finally
            {
                EndlessBattle.Core.Events.CombatEventBus.EntityDied -= busHandler;
            }

            Assert.AreEqual(2, callOrder.Count);
            Assert.AreEqual("OnEntityDied", callOrder[0]);
            Assert.AreEqual("CombatEventBus", callOrder[1]);
        }
    }
}
