using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Progression.Player;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class StatAggregationAndNoLeakTests
    {
        private GameObject heroGO;
        private CombatEntity hero;
        private PlayerProgression progression;
        private TalentTreeManager talents;
        private InventoryManager inventory;
        private EquipmentDataSO testSword;

        [SetUp]
        public void Setup()
        {
            heroGO = new GameObject("Hero");
            hero = heroGO.AddComponent<CombatEntity>();
            progression = heroGO.AddComponent<PlayerProgression>();
            talents = heroGO.AddComponent<TalentTreeManager>();
            inventory = heroGO.AddComponent<InventoryManager>();

            progression.BindHero(hero);
            talents.Bind(progression, hero);
            inventory.Bind(hero, progression);

            // Create test sword with Primary Stat +20 PhysicalAttack
            testSword = ScriptableObject.CreateInstance<EquipmentDataSO>();
            testSword.SetRuntimeValues(
                "eq_test_sword",
                "Test Sword",
                EquipmentCategory.Melee,
                ElementalType.None,
                2,
                new PrimaryStatDefinition(StatType.PhysicalAttack, 20f, 2f));
        }

        [TearDown]
        public void Teardown()
        {
            if (heroGO != null) Object.DestroyImmediate(heroGO);
            if (testSword != null) Object.DestroyImmediate(testSword);
        }

        [Test]
        public void RepeatedEquipUnequip_DoesNotLeakStats()
        {
            // Initial base state
            float initialAtk = hero.TotalStats.PhysicalAttack;
            float initialCrit = hero.TotalStats.CritRate;

            var item = new InventoryItem(testSword, 1);
            item.SubStats.Add(new SubStatRoll(StatType.CritRate, 5f)); // +5% Crit Rate sub-stat

            inventory.AddItem(item, 0);

            // Cycle 1: Equip then unequip
            inventory.EquipItem(item.InstanceId);
            Assert.AreEqual(initialAtk + 20f, hero.TotalStats.PhysicalAttack);
            Assert.AreEqual(initialCrit + 5f, hero.TotalStats.CritRate);

            inventory.UnequipItem(item.InstanceId);
            Assert.AreEqual(initialAtk, hero.TotalStats.PhysicalAttack, 0.001f, "Atk must return to initial baseline");
            Assert.AreEqual(initialCrit, hero.TotalStats.CritRate, 0.001f, "CritRate must NOT leak after unequip!");

            // Cycle 2: Equip then unequip again
            inventory.EquipItem(item.InstanceId);
            Assert.AreEqual(initialAtk + 20f, hero.TotalStats.PhysicalAttack);
            Assert.AreEqual(initialCrit + 5f, hero.TotalStats.CritRate);

            inventory.UnequipItem(item.InstanceId);
            Assert.AreEqual(initialAtk, hero.TotalStats.PhysicalAttack, 0.001f);
            Assert.AreEqual(initialCrit, hero.TotalStats.CritRate, 0.001f, "CritRate must remain at baseline on multiple cycles!");
        }

        [Test]
        public void LevelUp_PreservesEquippedStatsAndTalents()
        {
            // 1. Upgrade talent (e.g. Swift Channelling CDR)
            progression.AddWishStars(5);
            talents.UpgradeTalent("talent_cdr"); // +2% CDR
            float talentCdr = hero.TotalStats.GlobalCDR;
            Assert.IsTrue(talentCdr > 0f);

            // 2. Equip sword (+20 Atk)
            var item = new InventoryItem(testSword, 1);
            inventory.AddItem(item, 0);
            inventory.EquipItem(item.InstanceId);

            float atkBeforeLevelUp = hero.TotalStats.PhysicalAttack;

            // 3. Level up hero
            progression.AddExp(PlayerProgression.ExpRequiredForLevel(1) + 10f);
            Assert.AreEqual(2, progression.CurrentLevel);

            // Total attack should include new base (25 + 6 = 31) PLUS sword (+20) = 51!
            Assert.AreEqual(51f, hero.TotalStats.PhysicalAttack, 0.001f, "Equipment attack must be preserved across level up!");
            Assert.AreEqual(talentCdr, hero.TotalStats.GlobalCDR, 0.001f, "Talent CDR must be preserved across level up!");
        }
    }
}
