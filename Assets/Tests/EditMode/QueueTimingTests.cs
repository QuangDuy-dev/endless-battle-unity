using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.Skills.Deliveries;
using EndlessBattle.Data.ScriptableObjects.Skills.Impacts;
using EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class QueueTimingTests
    {
        private GameObject heroGO;
        private CombatEntity hero;
        private SkillQueueController queueController;
        private SkillDefinitionSO testSkill;

        [SetUp]
        public void Setup()
        {
            heroGO = new GameObject("Hero");
            hero = heroGO.AddComponent<CombatEntity>();
            hero.BaseStats.MaxHP = 500f;
            hero.RecalculateStats();
            hero.Health.Initialize(500f);

            queueController = hero.SkillQueue;

            testSkill = ScriptableObject.CreateInstance<SkillDefinitionSO>();
            testSkill.SetRuntimeValues("skill_test", "Test Strike", 0.5f, 2.0f, null, null, null, 1);
        }

        [TearDown]
        public void Teardown()
        {
            if (heroGO != null) Object.DestroyImmediate(heroGO);
            if (testSkill != null) Object.DestroyImmediate(testSkill);
        }

        [Test]
        public void QueueTiming_TCastChannelsBeforeTCdCountsDown()
        {
            // Initial state: Queue is empty, Controller is Idle
            Assert.AreEqual(QueueState.Idle, queueController.State);
            Assert.AreEqual(0, queueController.ReadyQueue.Count);

            // Register skill
            queueController.RegisterSkill(testSkill);
            Assert.AreEqual(1, queueController.ReadyQueue.Count);

            // Tick 0 -> Dequeues and begins casting
            queueController.Tick(0.01f);
            Assert.AreEqual(QueueState.Casting, queueController.State);
            Assert.IsNotNull(queueController.CurrentCastingSkill);
            Assert.AreEqual(0, queueController.CooldownList.Count, "Cooldown list must be empty while casting!");

            // Advance by 0.3s -> T_cast is 0.5s, so still casting
            queueController.Tick(0.3f);
            Assert.AreEqual(QueueState.Casting, queueController.State);
            Assert.AreEqual(0, queueController.CooldownList.Count, "Cooldown countdown must not start yet!");

            // Advance by remaining 0.2s (total >= 0.5s) -> Cast completes!
            queueController.Tick(0.2f);

            // State returns to Idle (no more skills in queue)
            Assert.AreEqual(QueueState.Idle, queueController.State);
            Assert.IsNull(queueController.CurrentCastingSkill);

            // Skill has now moved to Cooldown list!
            Assert.AreEqual(1, queueController.CooldownList.Count, "Skill must enter cooldown after T_cast completes!");
            Assert.AreEqual(2.0f, queueController.CooldownList[0].MaxCooldown, 0.01f);
            Assert.AreEqual(2.0f, queueController.CooldownList[0].CooldownTimer, 0.05f);

            // Advance 1.0s in cooldown -> still in cooldown
            queueController.Tick(1.0f);
            Assert.AreEqual(1, queueController.CooldownList.Count);
            Assert.AreEqual(0, queueController.ReadyQueue.Count);

            // Advance another 1.1s (total 2.1s >= 2.0s) -> Cooldown finishes, skill re-enters queue and auto-battler immediately begins next cast!
            queueController.Tick(1.1f);
            Assert.AreEqual(0, queueController.CooldownList.Count, "Cooldown list must be empty after cooldown completes!");
            Assert.AreEqual(QueueState.Casting, queueController.State, "Skill must begin casting again once cooldown completes!");
            Assert.IsNotNull(queueController.CurrentCastingSkill);
        }

        [Test]
        public void GlobalCDR_ReducesCooldownDuration()
        {
            // Hero has 25% CDR
            hero.BaseStats.GlobalCDR = 0.25f;
            hero.RecalculateStats();

            queueController.RegisterSkill(testSkill);

            // Complete T_cast (0.5s)
            queueController.Tick(0.01f);
            queueController.Tick(0.5f);

            // Effective cooldown should be 2.0s * (1 - 0.25) = 1.5s
            Assert.AreEqual(1, queueController.CooldownList.Count);
            Assert.AreEqual(1.5f, queueController.CooldownList[0].MaxCooldown, 0.01f);
        }

        [Test]
        public void SkillQueue_MultiHitWithDeliveryMethod_ExecutesExactHitCount()
        {
            var fieldGO = new GameObject("BattleField");
            var field = fieldGO.AddComponent<BattleFieldManager>();
            field.SetupDefaultSlots();

            var filter = ScriptableObject.CreateInstance<FrontmostEnemyFilterSO>();
            var delivery = ScriptableObject.CreateInstance<RadialBlastDeliverySO>();
            var impact = ScriptableObject.CreateInstance<DamageImpactSO>();
            impact.Configure(1.0f, DamageType.Physical, ElementalType.None, false);

            var multiSkill = ScriptableObject.CreateInstance<SkillDefinitionSO>();
            multiSkill.SetRuntimeValues("skill_multi", "Multi Blast", 0.5f, 2.0f, filter, delivery, new List<ImpactActionSO> { impact }, 2);

            var monster = ScriptableObject.CreateInstance<MonsterDataSO>();
            monster.SetRuntimeValues("mon_dummy", "Dummy", 1000f, 10f, 0f, 0f, 0f);

            try
            {
                hero.BaseStats.PhysicalAttack = 100f;
                hero.BaseStats.CritRate = 0f;
                hero.RecalculateStats();
                hero.IsPlayerSide = true;
                hero.CurrentTier = SlotTier.Ground;
                field.AssignPlayerEntity(PlayerSlotType.P_Center, hero);

                Assert.IsTrue(field.SpawnEnemy(monster, 0, out var enemy));

                queueController.RegisterSkill(multiSkill);
                queueController.Tick(0.01f);
                queueController.Tick(0.5f);

                Assert.AreEqual(800f, enemy.Health.CurrentHP, 0.001f, "2-hit skill with DeliveryMethodSO must execute exactly 2 hits (200 damage), not 2x2=4 hits!");
            }
            finally
            {
                field.ClearAllEntities();
                Object.DestroyImmediate(fieldGO);
                Object.DestroyImmediate(filter);
                Object.DestroyImmediate(delivery);
                Object.DestroyImmediate(impact);
                Object.DestroyImmediate(multiSkill);
                Object.DestroyImmediate(monster);
            }
        }
    }
}
