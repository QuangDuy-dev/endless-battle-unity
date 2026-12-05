using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Formulas;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class TrueDamageShieldBypassTests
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
            attacker.BaseStats.PhysicalAttack = 100f;
            attacker.BaseStats.CritRate = 0f;
            attacker.RecalculateStats();

            targetGO = new GameObject("Target");
            target = targetGO.AddComponent<CombatEntity>();
            target.BaseStats.MaxHP = 500f;
            target.BaseStats.PhysicalDefense = 100f; // High armor
            target.RecalculateStats();

            target.Health.Initialize(500f, 0f);
            target.Health.AddShield(300f, 10f); // 300 shield
        }

        [TearDown]
        public void Teardown()
        {
            if (attackerGO != null) Object.DestroyImmediate(attackerGO);
            if (targetGO != null) Object.DestroyImmediate(targetGO);
        }

        [Test]
        public void TrueDamage_BypassesShieldAndStrikesHpDirectly()
        {
            Assert.AreEqual(500f, target.Health.CurrentHP);
            Assert.AreEqual(300f, target.Health.CurrentShield);

            // Deal 100 True Damage
            var applied = target.Health.TakeDamage(100f, DamageType.TrueDamage, ElementalType.None, false);

            Assert.AreEqual(0f, applied.ShieldAbsorbed, "True Damage must not be absorbed by shield!");
            Assert.AreEqual(100f, applied.HpDamage, "True Damage must strike HP directly!");

            // Shield remains untouched at 300
            Assert.AreEqual(300f, target.Health.CurrentShield, "Target shield must remain completely untouched!");
            // HP drops from 500 to 400
            Assert.AreEqual(400f, target.Health.CurrentHP, "Target HP must be directly reduced by True Damage!");
        }

        [Test]
        public void NormalDamage_DamagesShieldFirst()
        {
            Assert.AreEqual(500f, target.Health.CurrentHP);
            Assert.AreEqual(300f, target.Health.CurrentShield);

            // Deal 100 Physical Damage
            var applied = target.Health.TakeDamage(100f, DamageType.Physical, ElementalType.None, false);

            Assert.AreEqual(100f, applied.ShieldAbsorbed, "Normal damage must be absorbed by shield first!");
            Assert.AreEqual(0f, applied.HpDamage, "HP should not take damage while shield holds!");

            // Shield drops from 300 to 200
            Assert.AreEqual(200f, target.Health.CurrentShield);
            // HP remains at 500
            Assert.AreEqual(500f, target.Health.CurrentHP);
        }

        [Test]
        public void TrueDamage_IgnoresDefenseAndModifiers()
        {
            target.BaseStats.PhysicalDefense = 300f; // Heavy armor
            target.BaseStats.DamageReductionPercent = 50f; // 50% damage reduction
            attacker.BaseStats.DamageAmpPercent = 50f; // Amp
            target.RecalculateStats();
            attacker.RecalculateStats();

            var calc = DamageCalculator.CalculateDamage(attacker, target, 1.0f, DamageType.TrueDamage, ElementalType.None, false);

            // True Damage raw = 100, Def mitigation = 0, Amp/Reduction ignored -> Final = 100
            Assert.AreEqual(100f, calc.RawDamage);
            Assert.AreEqual(100f, calc.DamageAfterDef);
            Assert.AreEqual(100f, calc.FinalDamage);
        }
    }
}
