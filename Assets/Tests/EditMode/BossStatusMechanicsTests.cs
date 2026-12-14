using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Combat.States;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.States;

namespace EndlessBattle.Tests.EditMode
{
    public class BossStatusMechanicsTests
    {
        private GameObject go;
        private CombatEntity entity;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("TestEntity");
            entity = go.AddComponent<CombatEntity>();
            entity.BaseStats.MaxHP = 1000f;
            entity.RecalculateStats();
            entity.Health.Initialize(1000f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(go);
        }

        [Test]
        public void StatusRuleConfig_HasExactUserDefaults()
        {
            var cfg = StatusRuleConfigSO.LoadOrDefault();
            Assert.AreEqual(5, cfg.BurnHitCount);
            Assert.AreEqual(1.0f, cfg.BurnDuration, 0.001f);
            Assert.AreEqual(0.05f, cfg.BurnDamagePercentPerHit, 0.0001f);
            Assert.AreEqual(5, cfg.PoisonHitCount);
            Assert.AreEqual(3.0f, cfg.PoisonDuration, 0.001f);
            Assert.AreEqual(0.10f, cfg.PoisonDamagePercentPerHit, 0.0001f);
            Assert.AreEqual(2.0f, cfg.StunExtraCooldownSeconds, 0.001f);
            Assert.AreEqual(10.0f, cfg.DefaultWeaponLockDuration, 0.001f);
        }

        [Test]
        public void Burn_Deals5HitsIn1Sec_At5PercentTriggerDamage_AndStacksIndependently()
        {
            // Trigger 2 independent Burns: 200 dmg (5*10=50) + 100 dmg (5*5=25) = 75 total
            entity.StatusEffects.ApplyIndependentDoT("Burn", null, 200f);
            entity.StatusEffects.ApplyIndependentDoT("Burn", null, 100f);
            Assert.AreEqual(2, entity.StatusEffects.ActiveIndependentDots.Count);

            for (int i = 0; i < 12; i++) entity.StatusEffects.Tick(0.1f); // 1.2s total

            Assert.AreEqual(0, entity.StatusEffects.ActiveIndependentDots.Count);
            Assert.AreEqual(925f, entity.Health.CurrentHP, 0.01f);
        }

        [Test]
        public void Poison_Deals5HitsIn3Sec_At10PercentTriggerDamage_IndependentOfBurn()
        {
            // Burn from 200 dmg (50 total in 1s) + Poison from 200 dmg (100 total in 3s) = 150 total
            entity.StatusEffects.ApplyIndependentDoT("Burn", null, 200f);
            entity.StatusEffects.ApplyIndependentDoT("Poison", null, 200f);
            Assert.AreEqual(2, entity.StatusEffects.ActiveIndependentDots.Count);

            // After 1.1s: Burn finished (50 dmg), Poison ticked 1 hit at 0.6s (20 dmg) -> 930 HP
            for (int i = 0; i < 11; i++) entity.StatusEffects.Tick(0.1f);
            Assert.AreEqual(930f, entity.Health.CurrentHP, 0.01f);

            // After another 2.1s (3.2s total): Poison finished all 5 hits (100 dmg) -> 850 HP
            for (int i = 0; i < 21; i++) entity.StatusEffects.Tick(0.1f);
            Assert.AreEqual(0, entity.StatusEffects.ActiveIndependentDots.Count);
            Assert.AreEqual(850f, entity.Health.CurrentHP, 0.01f);
        }

        [Test]
        public void Stun_Adds2SecondsCooldownPenalty_ToTargetWeapons()
        {
            var sk = ScriptableObject.CreateInstance<SkillDefinitionSO>();
            entity.SkillQueue.RegisterSkill(sk);

            var stun = ScriptableObject.CreateInstance<StunStateSO>();
            entity.StatusEffects.ApplyState(stun, null, 1.5f, 1f);

            Assert.IsTrue(entity.StatusEffects.IsStunned);
            Assert.AreEqual(1, entity.SkillQueue.CooldownList.Count);
            Assert.GreaterOrEqual(entity.SkillQueue.CooldownList[0].CooldownTimer, 2.0f - 0.01f);

            Object.DestroyImmediate(sk);
            Object.DestroyImmediate(stun);
        }

        [Test]
        public void WeaponLock_LocksOneRandomWeaponFor10Seconds()
        {
            var sk1 = ScriptableObject.CreateInstance<SkillDefinitionSO>();
            var sk2 = ScriptableObject.CreateInstance<SkillDefinitionSO>();
            entity.SkillQueue.RegisterSkill(sk1);
            entity.SkillQueue.RegisterSkill(sk2);

            bool locked = entity.SkillQueue.LockRandomWeapon(10f);
            Assert.IsTrue(locked);

            int lockedCount = 0;
            foreach (var s in entity.SkillQueue.AllRegisteredSkills)
            {
                if (s.IsLocked && Mathf.Approximately(s.LockTimer, 10f)) lockedCount++;
            }
            Assert.AreEqual(1, lockedCount);

            Object.DestroyImmediate(sk1);
            Object.DestroyImmediate(sk2);
        }
    }
}
