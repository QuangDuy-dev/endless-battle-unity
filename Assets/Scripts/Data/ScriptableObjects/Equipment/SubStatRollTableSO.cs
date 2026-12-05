using System;
using UnityEngine;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.Equipment
{
    [Serializable]
    public struct SubStatRoll
    {
        public StatType StatType;
        public float Value;

        public SubStatRoll(StatType type, float value)
        {
            StatType = type;
            Value = value;
        }
    }

    [CreateAssetMenu(fileName = "SubStatRollTable", menuName = "EndlessBattle/Equipment/SubStatRollTable")]
    public class SubStatRollTableSO : ScriptableObject
    {
        public static float CalculateBaseHeroStat(StatType statType, int level)
        {
            int lvl = Mathf.Clamp(level, 1, 90);
            int step = lvl - 1;
            switch (statType)
            {
                case StatType.MaxHP:
                    return 200f + step * 35f;
                case StatType.PhysicalAttack:
                    return 25f + step * 6f;
                case StatType.MagicAttack:
                    return 25f + step * 6f;
                case StatType.PhysicalDefense:
                    return 10f + step * 3f;
                case StatType.MagicDefense:
                    return 10f + step * 3f;
                default:
                    return 0f;
            }
        }

        public static float CalculateSubStatValue(StatType statType, int level)
        {
            int lvl = Mathf.Clamp(level, 1, 90);
            float progress = (lvl - 1) / 89f; // 0.0 at Lv 1, 1.0 at Lv 90

            switch (statType)
            {
                case StatType.MaxHP:
                case StatType.PhysicalAttack:
                case StatType.MagicAttack:
                case StatType.PhysicalDefense:
                case StatType.MagicDefense:
                    // Exactly 25% (1/4) of hero base stats at same level
                    return CalculateBaseHeroStat(statType, lvl) * 0.25f;

                case StatType.CritRate:
                    // 5% at Lv 1 -> 25% at Lv 90
                    return 5.0f + 20.0f * progress;

                case StatType.CritDamage:
                    // 10% at Lv 1 -> 50% at Lv 90
                    return 10.0f + 40.0f * progress;

                default:
                    return 0f;
            }
        }

        public SubStatRoll RollRandomSubStat(int level)
        {
            // Allowed substats on equipment: 5 basic stats + Crit Rate + Crit Dmg
            StatType[] pool = new[]
            {
                StatType.MaxHP,
                StatType.PhysicalAttack,
                StatType.MagicAttack,
                StatType.PhysicalDefense,
                StatType.MagicDefense,
                StatType.CritRate,
                StatType.CritDamage
            };

            int index = UnityEngine.Random.Range(0, pool.Length);
            StatType chosenType = pool[index];
            float val = CalculateSubStatValue(chosenType, level);

            return new SubStatRoll(chosenType, val);
        }
    }
}
