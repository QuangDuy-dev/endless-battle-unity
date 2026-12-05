using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Formulas;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Combat.States;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.States;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class DamageFormulaTests
    {
        private GameObject attackerGO;
        private GameObject targetGO;
        private CombatEntity attacker;
        private CombatEntity target;

        [SetUp]
        public void Setup()
        {
            attackerGO = new GameObject("Attacker");
            attacker = attackerGO.AddComponent<CombatEntity>();

            targetGO = new GameObject("Target");
            target = targetGO.AddComponent<CombatEntity>();

            // Setup predictable stats
            attacker.BaseStats.PhysicalAttack = 100f;
            attacker.BaseStats.MagicAttack = 100f;
            attacker.BaseStats.CritRate = 0f; // Disable random crit for formula verification
            attacker.BaseStats.CritDamage = 50f;
            attacker.BaseStats.PhysicalPenetrationPercent = 0f;
            attacker.BaseStats.PhysicalPenetrationFlat = 0f;
            attacker.BaseStats.DamageAmpPercent = 0f;
            attacker.RecalculateStats();

            target.BaseStats.MaxHP = 1000f;
            target.BaseStats.PhysicalDefense = 0f;
            target.BaseStats.MagicDefense = 0f;
            target.BaseStats.DamageReductionPercent = 0f;
            target.RecalculateStats();
            target.Health.Initialize(1000f);
        }

        [TearDown]
        public void Teardown()
        {
            if (attackerGO != null) Object.DestroyImmediate(attackerGO);
            if (targetGO != null) Object.DestroyImmediate(targetGO);
        }

        [Test]
        public void AsymptoticDefense_ReducesDamageCorrectly()
        {
            // Formula: Raw * (100 / (100 + Def))

            // Test 1: Def = 0 -> 100 * (100 / 100) = 100
            target.BaseStats.PhysicalDefense = 0f;
            target.RecalculateStats();
            var res0 = DamageCalculator.CalculateDamage(attacker, target, 1.0f, DamageType.Physical, ElementalType.None, false);
            Assert.AreEqual(100f, res0.FinalDamage, 0.001f);

            // Test 2: Def = 100 -> 100 * (100 / 200) = 50
            target.BaseStats.PhysicalDefense = 100f;
            target.RecalculateStats();
            var res100 = DamageCalculator.CalculateDamage(attacker, target, 1.0f, DamageType.Physical, ElementalType.None, false);
            Assert.AreEqual(50f, res100.FinalDamage, 0.001f);

            // Test 3: Raw = 200, Def = 300 -> 200 * (100 / 400) = 50
            target.BaseStats.PhysicalDefense = 300f;
            target.RecalculateStats();
            var res300 = DamageCalculator.CalculateDamage(attacker, target, 2.0f, DamageType.Physical, ElementalType.None, false);
            Assert.AreEqual(50f, res300.FinalDamage, 0.001f);
        }

        [Test]
        public void ElementalBonus_GrantsThirtyPercentUnresisted()
        {
            target.BaseStats.PhysicalDefense = 100f; // 50% mitigation
            target.ElementalType = ElementalType.None;
            target.RecalculateStats();

            // Attacker uses Fire element against neutral target -> 50 * 1.30 = 65
            var resFire = DamageCalculator.CalculateDamage(attacker, target, 1.0f, DamageType.Physical, ElementalType.Fire, false);
            Assert.AreEqual(65f, resFire.FinalDamage, 0.001f);

            // Target has Fire affinity (resists fire element) -> 50 * 1.00 = 50
            target.ElementalType = ElementalType.Fire;
            target.RecalculateStats();
            var resResisted = DamageCalculator.CalculateDamage(attacker, target, 1.0f, DamageType.Physical, ElementalType.Fire, false);
            Assert.AreEqual(50f, resResisted.FinalDamage, 0.001f);
        }

        [Test]
        public void DamageAmpAndReduction_CalculatesFinalDamageCorrectly()
        {
            target.BaseStats.PhysicalDefense = 0f;
            attacker.BaseStats.DamageAmpPercent = 20f;      // +20%
            target.BaseStats.DamageReductionPercent = 5f;    // -5%
            attacker.RecalculateStats();
            target.RecalculateStats();

            // Net modifier = 1 + (20 - 5)% = 1.15
            // Final = 100 * 1.15 = 115
            var res = DamageCalculator.CalculateDamage(attacker, target, 1.0f, DamageType.Physical, ElementalType.None, false);
            Assert.AreEqual(115f, res.FinalDamage, 0.001f);
        }

        [Test]
        public void MultiHitSettlement_AccumulatesAndTriggersTrueDamageCharge()
        {
            // Simulate 3 hits of 100 raw damage with +20% damage bonus
            attacker.BaseStats.DamageAmpPercent = 20f;
            attacker.RecalculateStats();
            target.BaseStats.PhysicalDefense = 0f;
            target.RecalculateStats();

            var report = new SkillExecutionReport(attacker, target);

            // 3 hits, each hit dealing 120 final damage
            for (int i = 0; i < 3; i++)
            {
                var calc = DamageCalculator.CalculateDamage(attacker, target, 1.0f, DamageType.Physical, ElementalType.None, false);
                var applied = target.Health.TakeDamage(calc.FinalDamage, DamageType.Physical, ElementalType.None, false);
                report.AddHit(applied.FinalDamage, applied.ShieldAbsorbed, applied.HpDamage, 0f, false);
            }

            Assert.AreEqual(360f, report.TotalFinalDamage, 0.001f);
            Assert.AreEqual(3, report.HitsLanded);

            // Add TrueDamageChargeState: 25% True Damage bonus based on report.TotalFinalDamage
            var chargeState = ScriptableObject.CreateInstance<TrueDamageChargeStateSO>();
            chargeState.Configure(5, 25f);
            attacker.StatusEffects.ApplyState(chargeState, attacker, 10f, 1f);

            float hpBeforeSettlement = target.Health.CurrentHP; // 1000 - 360 = 640
            Assert.AreEqual(640f, hpBeforeSettlement, 0.001f);

            attacker.StatusEffects.ProcessSkillSettlementStates(report);

            // True Damage bonus = 360 * 25% = 90
            float expectedHp = 640f - 90f; // 550
            Assert.AreEqual(expectedHp, target.Health.CurrentHP, 0.001f);
            Assert.AreEqual(90f, report.TotalTrueDamage, 0.001f);
        }
    }
}
