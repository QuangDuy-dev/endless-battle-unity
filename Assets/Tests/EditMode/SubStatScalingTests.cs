using NUnit.Framework;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class SubStatScalingTests
    {
        [Test]
        public void SubStats_BasicStatsAtLevel1_EqualOneQuarterOfCharacterBase()
        {
            // Level 1 Hero base: HP 200, PAtk 25, MAtk 25, PDef 10, MDef 10
            float hpSubStat = SubStatRollTableSO.CalculateSubStatValue(StatType.MaxHP, 1);
            Assert.AreEqual(50.0f, hpSubStat, 0.001f, "MaxHP sub-stat must equal 25% of base (200 / 4 = 50)");

            float pAtkSubStat = SubStatRollTableSO.CalculateSubStatValue(StatType.PhysicalAttack, 1);
            Assert.AreEqual(6.25f, pAtkSubStat, 0.001f, "P.Atk sub-stat must equal 25% of base (25 / 4 = 6.25)");

            float mAtkSubStat = SubStatRollTableSO.CalculateSubStatValue(StatType.MagicAttack, 1);
            Assert.AreEqual(6.25f, mAtkSubStat, 0.001f, "M.Atk sub-stat must equal 25% of base (25 / 4 = 6.25)");

            float pDefSubStat = SubStatRollTableSO.CalculateSubStatValue(StatType.PhysicalDefense, 1);
            Assert.AreEqual(2.5f, pDefSubStat, 0.001f, "P.Def sub-stat must equal 25% of base (10 / 4 = 2.5)");

            float mDefSubStat = SubStatRollTableSO.CalculateSubStatValue(StatType.MagicDefense, 1);
            Assert.AreEqual(2.5f, mDefSubStat, 0.001f, "M.Def sub-stat must equal 25% of base (10 / 4 = 2.5)");
        }

        [Test]
        public void SubStats_CritRateAndCritDmg_ScaleSmoothlyToLevel90()
        {
            // Level 1: 5% Crit Rate, 10% Crit Damage
            float critRateLv1 = SubStatRollTableSO.CalculateSubStatValue(StatType.CritRate, 1);
            Assert.AreEqual(5.0f, critRateLv1, 0.001f);

            float critDmgLv1 = SubStatRollTableSO.CalculateSubStatValue(StatType.CritDamage, 1);
            Assert.AreEqual(10.0f, critDmgLv1, 0.001f);

            // Level 90: 25% Crit Rate, 50% Crit Damage
            float critRateLv90 = SubStatRollTableSO.CalculateSubStatValue(StatType.CritRate, 90);
            Assert.AreEqual(25.0f, critRateLv90, 0.001f);

            float critDmgLv90 = SubStatRollTableSO.CalculateSubStatValue(StatType.CritDamage, 90);
            Assert.AreEqual(50.0f, critDmgLv90, 0.001f);

            // Midpoint: Level 46 should be near 15% Crit Rate and 30% Crit Damage
            float critRateMid = SubStatRollTableSO.CalculateSubStatValue(StatType.CritRate, 46);
            Assert.IsTrue(critRateMid > 5f && critRateMid < 25f);
        }
    }
}
