using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.Skills.Impacts;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class SummonQueueWaitTests
    {
        private GameObject fieldGO;
        private BattleFieldManager field;
        private GameObject heroGO;
        private CombatEntity hero;
        private MonsterDataSO minionData;
        private SkillDefinitionSO summonSkill;

        [SetUp]
        public void Setup()
        {
            fieldGO = new GameObject("BattleField");
            field = fieldGO.AddComponent<BattleFieldManager>();
            field.SetupDefaultSlots();

            heroGO = new GameObject("Hero");
            hero = heroGO.AddComponent<CombatEntity>();
            hero.InitializeAsHero(field);
            field.AssignPlayerEntity(PlayerSlotType.P_Center, hero);

            minionData = ScriptableObject.CreateInstance<MonsterDataSO>();
            minionData.SetRuntimeValues("minion_tank", "Shield Defender", 300f, 15f, 0f, 10f, 10f);

            var summonImpact = ScriptableObject.CreateInstance<SummonMinionImpactSO>();
            summonImpact.Configure(minionData, PlayerSlotType.P_Front);

            summonSkill = ScriptableObject.CreateInstance<SkillDefinitionSO>();
            summonSkill.SetRuntimeValues(
                "skill_summon",
                "Summon Minion",
                0.2f,
                3.0f,
                null,
                null,
                new System.Collections.Generic.List<ImpactActionSO> { summonImpact },
                1,
                true,
                PlayerSlotType.P_Front);
        }

        [TearDown]
        public void Teardown()
        {
            if (field != null) field.ClearAllEntities();
            if (fieldGO != null) Object.DestroyImmediate(fieldGO);
            if (heroGO != null) Object.DestroyImmediate(heroGO);
            if (minionData != null) Object.DestroyImmediate(minionData);
            if (summonSkill != null) Object.DestroyImmediate(summonSkill);
        }

        [Test]
        public void SummonSkill_WaitsInQueueWhenSlotOccupied_AndExecutesWhenSlotOpens()
        {
            // 1. Initially P_Front is free
            Assert.IsTrue(field.IsPlayerSlotFree(PlayerSlotType.P_Front));

            // 2. Spawn a minion in P_Front manually
            var activeMinion = field.SpawnPlayerMinion(minionData, PlayerSlotType.P_Front);
            Assert.IsNotNull(activeMinion);
            Assert.IsFalse(field.IsPlayerSlotFree(PlayerSlotType.P_Front), "P_Front must now be occupied!");

            // 3. Hero registers summon skill for P_Front
            hero.SkillQueue.RegisterSkill(summonSkill);
            Assert.AreEqual(1, hero.SkillQueue.ReadyQueue.Count);

            // 4. Tick controller -> Slot occupied! Must transition to WaitingForConditions
            hero.SkillQueue.Tick(0.05f);

            Assert.AreEqual(QueueState.WaitingForConditions, hero.SkillQueue.State, "Skill must wait in queue!");
            Assert.IsNull(hero.SkillQueue.CurrentCastingSkill, "Must not begin casting while slot is blocked!");
            Assert.AreEqual(1, hero.SkillQueue.ReadyQueue.Count, "Skill must remain at the head of ReadyQueue!");

            // Additional ticks while occupied -> Still waiting
            hero.SkillQueue.Tick(0.5f);
            Assert.AreEqual(QueueState.WaitingForConditions, hero.SkillQueue.State);

            // 5. Active minion in P_Front dies!
            activeMinion.Health.TakeDamage(1000f, DamageType.TrueDamage, ElementalType.None, false);
            Assert.IsFalse(activeMinion.IsAlive);
            Assert.IsTrue(field.IsPlayerSlotFree(PlayerSlotType.P_Front), "P_Front must now be free!");

            // 6. Next tick: Condition is now met! Starts casting
            hero.SkillQueue.Tick(0.05f);
            Assert.AreEqual(QueueState.Casting, hero.SkillQueue.State, "Skill must now begin casting!");
            Assert.IsNotNull(hero.SkillQueue.CurrentCastingSkill);

            // 7. Complete cast (0.2s duration)
            hero.SkillQueue.Tick(0.2f);

            // 8. New minion successfully summoned!
            var newMinion = field.GetPlayerSlotEntity(PlayerSlotType.P_Front);
            Assert.IsNotNull(newMinion, "New minion must be successfully summoned into P_Front!");
            Assert.IsTrue(newMinion.IsAlive);
            Assert.AreNotSame(activeMinion, newMinion, "Must be a newly spawned minion entity!");
        }
    }
}
