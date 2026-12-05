using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.States;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class StatusEffectFreezeDotAndMeteorTests
    {
        private GameObject heroGO;
        private GameObject targetGO;
        private CombatEntity hero;
        private CombatEntity target;
        private FreezeStateSO freezeState;
        private DotStateSO dotState;
        private MeteorStormStateSO meteorStormState;

        [SetUp]
        public void Setup()
        {
            heroGO = new GameObject("Hero");
            hero = heroGO.AddComponent<CombatEntity>();
            hero.BaseStats.MaxHP = 500f;
            hero.RecalculateStats();
            hero.Health.Initialize(500f);

            targetGO = new GameObject("Target");
            target = targetGO.AddComponent<CombatEntity>();
            target.BaseStats.MaxHP = 500f;
            target.RecalculateStats();
            target.Health.Initialize(500f);

            freezeState = ScriptableObject.CreateInstance<FreezeStateSO>();
            dotState = ScriptableObject.CreateInstance<DotStateSO>();
            dotState.Configure(20f, 0.5f, DamageType.Magic, ElementalType.Fire); // 20 damage every 0.5s

            meteorStormState = ScriptableObject.CreateInstance<MeteorStormStateSO>();
            meteorStormState.Configure(75f, ElementalType.Fire);
        }

        [TearDown]
        public void Teardown()
        {
            if (heroGO != null) Object.DestroyImmediate(heroGO);
            if (targetGO != null) Object.DestroyImmediate(targetGO);
            if (freezeState != null) Object.DestroyImmediate(freezeState);
            if (dotState != null) Object.DestroyImmediate(dotState);
            if (meteorStormState != null) Object.DestroyImmediate(meteorStormState);
        }

        [Test]
        public void FreezeState_HaltsCooldownTimersInQueue()
        {
            var skill = ScriptableObject.CreateInstance<SkillDefinitionSO>();
            skill.SetRuntimeValues("skill_cd", "CD Test", 0.1f, 3.0f, null, null, null);

            hero.SkillQueue.RegisterSkill(skill);

            // Complete cast so skill enters cooldown list
            hero.SkillQueue.Tick(0.01f); // begins casting
            hero.SkillQueue.Tick(0.15f); // finishes cast (duration = 0.1s)
            Assert.AreEqual(1, hero.SkillQueue.CooldownList.Count);
            float initialCd = hero.SkillQueue.CooldownList[0].CooldownTimer;

            // Apply Freeze to hero
            hero.StatusEffects.ApplyState(freezeState, target, 5.0f, 1.0f);
            Assert.IsTrue(hero.StatusEffects.IsFrozen, "Hero status effects must report IsFrozen = true!");

            // Tick queue while frozen
            hero.SkillQueue.Tick(1.0f);

            // Cooldown must not have progressed!
            Assert.AreEqual(initialCd, hero.SkillQueue.CooldownList[0].CooldownTimer, 0.001f, "Cooldown timer must be completely halted while frozen!");

            // Remove Freeze
            hero.StatusEffects.RemoveState(freezeState.StateId);
            Assert.IsFalse(hero.StatusEffects.IsFrozen);

            // Tick queue when unfrozen -> Cooldown progresses!
            hero.SkillQueue.Tick(1.0f);
            Assert.IsTrue(hero.SkillQueue.CooldownList[0].CooldownTimer < initialCd, "Cooldown timer must progress normally once unfrozen.");

            Object.DestroyImmediate(skill);
        }

        [Test]
        public void DotState_TicksDamageOverTime()
        {
            float hpBefore = target.Health.CurrentHP; // 500

            target.StatusEffects.ApplyState(dotState, hero, 2.0f, 20f);

            // Advance by 0.25s (less than interval 0.5s) -> no damage yet
            target.StatusEffects.Tick(0.25f);
            Assert.AreEqual(hpBefore, target.Health.CurrentHP);

            // Advance another 0.3s (total 0.55s >= 0.5s) -> 1 tick landed!
            target.StatusEffects.Tick(0.3f);
            Assert.AreEqual(hpBefore - 20f, target.Health.CurrentHP, "DoT must deal 20 damage after interval!");

            // Advance another 0.5s -> 2nd tick landed!
            target.StatusEffects.Tick(0.5f);
            Assert.AreEqual(hpBefore - 40f, target.Health.CurrentHP, "DoT must deal 2nd tick of 20 damage!");
        }

        [Test]
        public void MeteorStormState_TriggersMeteorDamageOnSettlement()
        {
            hero.StatusEffects.ApplyState(meteorStormState, hero, 10.0f, 1.0f);

            var report = new SkillExecutionReport(hero, target);
            report.AddHit(100f, 0f, 100f, 0f, false);

            float hpBefore = target.Health.CurrentHP; // 500

            hero.StatusEffects.ProcessSkillSettlementStates(report);

            // Target takes 75 fire damage from meteor impact!
            Assert.AreEqual(hpBefore - 75f, target.Health.CurrentHP, 0.001f, "Meteor storm must strike target on skill settlement!");
        }
    }
}
