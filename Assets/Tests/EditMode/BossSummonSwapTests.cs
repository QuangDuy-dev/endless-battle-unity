using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.Skills.Impacts;
using EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class BossSummonSwapTests
    {
        private readonly List<Object> cleanup = new List<Object>();

        [TearDown]
        public void Teardown()
        {
            for (int i = cleanup.Count - 1; i >= 0; i--)
            {
                if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
            }
            cleanup.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            cleanup.Add(obj);
            return obj;
        }

        private BattleFieldManager CreateField()
        {
            var go = Track(new GameObject("Field"));
            var field = go.AddComponent<BattleFieldManager>();
            field.SetupDefaultSlots();
            return field;
        }

        private CombatEntity CreateHero(BattleFieldManager field)
        {
            var go = Track(new GameObject("Hero"));
            var hero = go.AddComponent<CombatEntity>();
            hero.InitializeAsHero(field);
            field.AssignPlayerEntity(PlayerSlotType.P_Center, hero);
            return hero;
        }

        [Test]
        public void MultiSlotBoss_CentersFootprint_SupportsCustomWxH_AndMatchesHighTierFilter()
        {
            var field = CreateField();
            var hero = CreateHero(field);

            // 2x2 Boss anchored at G1 (slot 0) occupies G1, G2, H1, H2
            var boss2x2 = Track(ScriptableObject.CreateInstance<MonsterDataSO>());
            boss2x2.SetRuntimeValues("boss_2x2", "Titan Boss", 500f, 30f, 20f, 10f, 10f, ElementalType.Fire, BodySize.Size2x2, SlotTier.Ground, true);

            Assert.IsTrue(field.SpawnEnemy(boss2x2, 0, out var spawnedBoss));
            Track(spawnedBoss.gameObject);

            // Exact horizontal center between G1 and G2, bottom Y at Ground
            float expectedCenterX = (field.GetEnemySlotPosition(0).x + field.GetEnemySlotPosition(1).x) * 0.5f;
            Assert.AreEqual(expectedCenterX, spawnedBoss.transform.position.x, 0.001f);
            Assert.AreEqual(field.GetEnemySlotPosition(0).y, spawnedBoss.transform.position.y, 0.001f);

            // Occupies both Ground and High tiers simultaneously
            Assert.IsTrue(spawnedBoss.OccupiesTier(SlotTier.Ground));
            Assert.IsTrue(spawnedBoss.OccupiesTier(SlotTier.High));
            Assert.IsFalse(spawnedBoss.OccupiesTier(SlotTier.SuperHigh));

            var highOnlyFilter = Track(ScriptableObject.CreateInstance<TierRestrictedFilterSO>());
            highOnlyFilter.Configure(false, true, false);
            var highTargets = highOnlyFilter.FilterTargets(hero, field);
            Assert.AreEqual(1, highTargets.Count);
            Assert.AreEqual(spawnedBoss, highTargets[0]);

            // General 3x2 custom footprint at anchor G1 checks 6 slots cleanly
            var colossus3x2 = Track(ScriptableObject.CreateInstance<MonsterDataSO>());
            colossus3x2.SetRuntimeValues("boss_3x2", "Colossus", 800f, 30f, 20f, 10f, 10f, ElementalType.Earth, BodySize.Size1x1, SlotTier.Ground, true);
            colossus3x2.SetCustomFootprint(3, 2);
            var req3x2 = field.GetRequiredSlotsForFootprint(1, colossus3x2.GetFootprintDimensions());
            Assert.AreEqual(6, req3x2.Count);
        }

        [Test]
        public void SummonMinionImpact_WorksSymmetricallyForEnemyBoss_AndRespectsSlotLimit()
        {
            var field = CreateField();

            var bossData = Track(ScriptableObject.CreateInstance<MonsterDataSO>());
            bossData.SetRuntimeValues("mon_summoner", "Summoner Boss", 400f, 20f, 20f, 10f, 10f, ElementalType.Fire, BodySize.Size1x1, SlotTier.Ground, true);
            Assert.IsTrue(field.SpawnEnemy(bossData, 3, out var boss));
            Track(boss.gameObject);

            var minionData = Track(ScriptableObject.CreateInstance<MonsterDataSO>());
            minionData.SetRuntimeValues("mon_imp_summon", "Summoned Imp", 80f, 10f, 10f, 5f, 5f, ElementalType.Fire, BodySize.Size1x1, SlotTier.High, false);
            minionData.ConfigureSharedPoolSettings(MonsterRole.Summon, 1, 1);

            int dynamicSpawnCount = 0;
            field.OnEntityDynamicallySpawned += e =>
            {
                dynamicSpawnCount++;
                Track(e.gameObject);
            };

            var summonImpact = Track(ScriptableObject.CreateInstance<SummonMinionImpactSO>());
            summonImpact.Configure(minionData, PlayerSlotType.P_Front, 4, 2, true);

            var summonSkill = Track(ScriptableObject.CreateInstance<SkillDefinitionSO>());
            summonSkill.SetRuntimeValues("sk_boss_summon", "Call Imps", 0.5f, 3.0f, null, null, new List<ImpactActionSO> { summonImpact }, 1, true);

            Assert.IsTrue(summonImpact.CanSummonForCaster(boss, field));
            summonImpact.ExecuteImpact(boss, boss, summonSkill, 0, 1, null);

            // Hero slots must remain untouched; Enemy spawned 2 Summons!
            Assert.IsTrue(field.IsPlayerSlotFree(PlayerSlotType.P_Front));
            Assert.AreEqual(2, dynamicSpawnCount);
            Assert.AreEqual(3, field.GetAllLivingEnemies().Count, "Boss + 2 summoned imps must live on enemy board.");
        }

        [Test]
        public void MoveSlotImpact_SwapsPlayerOrEnemySlots_AndUpdatesOccupancyCleanly()
        {
            var field = CreateField();
            var hero = CreateHero(field);

            var playerAllyData = Track(ScriptableObject.CreateInstance<MonsterDataSO>());
            playerAllyData.SetRuntimeValues("minion_golem", "Stone Golem", 100f, 10f, 5f, 10f, 10f);
            var golem = field.SpawnPlayerMinion(playerAllyData, PlayerSlotType.P_Front);
            Track(golem.gameObject);

            // Swap Hero (P_Center=1) with Golem (P_Front=2)
            var swapPlayerFront = Track(ScriptableObject.CreateInstance<MoveSlotImpactSO>());
            swapPlayerFront.Configure(SlotMoveMode.SwapWithFrontmostAlly, true, true, false, SlotTier.Ground, 0, 0f);
            swapPlayerFront.ExecuteImpact(hero, hero, null, 0, 1, null);

            Assert.AreEqual((int)PlayerSlotType.P_Front, hero.SlotIndex);
            Assert.AreEqual((int)PlayerSlotType.P_Center, golem.SlotIndex);
            Assert.AreEqual(hero, field.GetPlayerSlotEntity(PlayerSlotType.P_Front));
            Assert.AreEqual(golem, field.GetPlayerSlotEntity(PlayerSlotType.P_Center));

            // Enemy Boss jumps from Ground slot 0 to empty High slot 5
            var miniBossData = Track(ScriptableObject.CreateInstance<MonsterDataSO>());
            miniBossData.SetRuntimeValues("mon_miniboss", "Winged MiniBoss", 300f, 20f, 20f, 10f, 10f, ElementalType.Lightning, BodySize.Size1x1, SlotTier.Ground, false);
            miniBossData.ConfigureSharedPoolSettings(MonsterRole.MiniBoss, 2, 2);
            Assert.IsTrue(field.SpawnEnemy(miniBossData, 0, out var miniBoss));
            Track(miniBoss.gameObject);

            Assert.IsTrue(field.TryMoveOrSwapEnemyEntity(miniBoss, 5, true, 0f));
            Assert.AreEqual(5, miniBoss.SlotIndex);
            Assert.AreEqual(SlotTier.High, miniBoss.CurrentTier);
            Assert.IsTrue(field.CanSpawnEnemy(0, BodySize.Size1x1), "Vacated Ground slot 0 must be completely free after move.");
            Assert.IsFalse(field.CanSpawnEnemy(5, BodySize.Size1x1), "Destination High slot 5 must now be occupied.");
        }
    }
}
