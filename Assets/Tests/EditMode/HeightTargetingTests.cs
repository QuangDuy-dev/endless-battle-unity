using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class HeightTargetingTests
    {
        private GameObject attackerGO;
        private GameObject groundTargetGO;
        private GameObject superHighTargetGO;
        private CombatEntity attacker;
        private CombatEntity groundTarget;
        private CombatEntity superHighTarget;

        [SetUp]
        public void Setup()
        {
            attackerGO = new GameObject("GroundAttacker");
            attacker = attackerGO.AddComponent<CombatEntity>();
            attacker.CurrentTier = SlotTier.Ground;
            attacker.Health.Initialize(500f);

            groundTargetGO = new GameObject("GroundTarget");
            groundTarget = groundTargetGO.AddComponent<CombatEntity>();
            groundTarget.CurrentTier = SlotTier.Ground;
            groundTarget.Health.Initialize(500f);

            superHighTargetGO = new GameObject("SuperHighTarget");
            superHighTarget = superHighTargetGO.AddComponent<CombatEntity>();
            superHighTarget.CurrentTier = SlotTier.SuperHigh;
            superHighTarget.Health.Initialize(500f);
        }

        [TearDown]
        public void Teardown()
        {
            if (attackerGO != null) Object.DestroyImmediate(attackerGO);
            if (groundTargetGO != null) Object.DestroyImmediate(groundTargetGO);
            if (superHighTargetGO != null) Object.DestroyImmediate(superHighTargetGO);
        }

        [Test]
        public void GroundMelee_CannotHitSuperHighTier()
        {
            bool canHitSuperHigh = HeightDamageFilter.CanHitTarget(attacker, superHighTarget, EquipmentCategory.Melee);
            Assert.IsFalse(canHitSuperHigh, "Ground melee attacks must NOT be able to reach Super-High targets!");

            bool canHitGround = HeightDamageFilter.CanHitTarget(attacker, groundTarget, EquipmentCategory.Melee);
            Assert.IsTrue(canHitGround, "Ground melee attacks should hit ground targets.");
        }

        [Test]
        public void RangedAndSpecial_CanHitSuperHighTier()
        {
            bool rangedHit = HeightDamageFilter.CanHitTarget(attacker, superHighTarget, EquipmentCategory.Ranged);
            Assert.IsTrue(rangedHit, "Ranged attacks must be able to hit Super-High targets.");

            bool specialHit = HeightDamageFilter.CanHitTarget(attacker, superHighTarget, EquipmentCategory.Special);
            Assert.IsTrue(specialHit, "Special attacks must be able to hit Super-High targets.");
        }
    }
}
