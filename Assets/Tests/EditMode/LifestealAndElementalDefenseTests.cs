using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Formulas;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.Skills.Impacts;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class LifestealAndElementalDefenseTests
    {
        private GameObject attackerGO;
        private GameObject targetGO;
        private CombatEntity attacker;
        private CombatEntity target;
        private DamageImpactSO damageImpact;
        private SkillDefinitionSO meleeSkill;

        [SetUp]
        public void Setup()
        {
            attackerGO = new GameObject("Attacker");
            attacker = attackerGO.AddComponent<CombatEntity>();
            attacker.BaseStats.MaxHP = 500f;
            attacker.BaseStats.PhysicalAttack = 100f;
            attacker.BaseStats.CritRate = 0f;
            attacker.BaseStats.Lifesteal = 20f; // 20% Lifesteal
            attacker.RecalculateStats();
            attacker.Health.Initialize(500f);
            attacker.Health.TakeDamage(200f, DamageType.TrueDamage, ElementalType.None, false); // HP = 300 / 500

            targetGO = new GameObject("Target");
            target = targetGO.AddComponent<CombatEntity>();
            target.BaseStats.MaxHP = 1000f;
            target.BaseStats.PhysicalDefense = 0f;
            target.RecalculateStats();
            target.Health.Initialize(1000f);

            damageImpact = ScriptableObject.CreateInstance<DamageImpactSO>();
            damageImpact.Configure(1.0f, DamageType.Physical, ElementalType.None, false);

            meleeSkill = ScriptableObject.CreateInstance<SkillDefinitionSO>();
            meleeSkill.SetRuntimeValues("skill_melee", "Melee Strike", 0.5f, 2.0f, null, null, null);
        }

        [TearDown]
        public void Teardown()
        {
            if (attackerGO != null) Object.DestroyImmediate(attackerGO);
            if (targetGO != null) Object.DestroyImmediate(targetGO);
            if (damageImpact != null) Object.DestroyImmediate(damageImpact);
            if (meleeSkill != null) Object.DestroyImmediate(meleeSkill);
        }

        [Test]
        public void Lifesteal_HealsCaster_ProportionateToFinalDamageDealt()
        {
            float hpBefore = attacker.Health.CurrentHP; // 300
            Assert.AreEqual(300f, hpBefore);

            // Execute impact: 100 raw damage * 1.0 = 100 final damage
            damageImpact.ExecuteImpact(attacker, target, meleeSkill, 0, 1, null);

            // Target takes 100 damage -> HP drops to 900
            Assert.AreEqual(900f, target.Health.CurrentHP);

            // Attacker heals 20% of 100 = +20 HP -> HP becomes 320
            Assert.AreEqual(320f, attacker.Health.CurrentHP, 0.001f, "Attacker must heal 20 HP from 20% Lifesteal!");
        }

        [Test]
        public void DefensiveEquipment_GrantsElementalResistance()
        {
            // Attacker uses Fire element
            // Target is neutral intrinsically
            target.ElementalType = ElementalType.None;

            // Case 1: Without defensive fire armor -> +30% unresisted bonus applies
            var resUnresisted = DamageCalculator.CalculateDamage(attacker, target, 1.0f, DamageType.Physical, ElementalType.Fire, false);
            Assert.AreEqual(130f, resUnresisted.FinalDamage, 0.001f);

            // Case 2: Target equips Defense equipment with Fire element
            var fireShield = ScriptableObject.CreateInstance<EquipmentDataSO>();
            fireShield.SetRuntimeValues("eq_fire_shield", "Flame Ward", EquipmentCategory.Defense, ElementalType.Fire, 2, new PrimaryStatDefinition(StatType.PhysicalDefense, 0f, 0f));
            target.Loadout.Equip(fireShield);

            Assert.IsTrue(target.ResistsElement(ElementalType.Fire), "Target must resist Fire element due to equipped defensive shield!");

            var resResisted = DamageCalculator.CalculateDamage(attacker, target, 1.0f, DamageType.Physical, ElementalType.Fire, false);
            Assert.AreEqual(100f, resResisted.FinalDamage, 0.001f, "With fire defense armor, bonus is mitigated back to base 100!");

            Object.DestroyImmediate(fireShield);
        }

        [Test]
        public void DirectImpact_HonorsHeightConstraint_AgainstSuperHighTier()
        {
            attacker.CurrentTier = SlotTier.Ground;
            target.CurrentTier = SlotTier.SuperHigh;

            float targetHpBefore = target.Health.CurrentHP; // 1000

            // Direct impact with melee skill against Super-High target must be blocked
            damageImpact.ExecuteImpact(attacker, target, meleeSkill, 0, 1, null);

            Assert.AreEqual(targetHpBefore, target.Health.CurrentHP, "Ground melee attack must not damage Super-High target!");
        }
    }
}
