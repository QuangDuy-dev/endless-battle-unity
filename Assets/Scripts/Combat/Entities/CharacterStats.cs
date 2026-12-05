using System;
using UnityEngine;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Combat.Entities
{
    [Serializable]
    public class CharacterStats
    {
        public const int BaseMaxEquipmentSlots = 3;
        public const int MinMaxEquipmentSlots = 3;
        public const int MaxMaxEquipmentSlots = 24;

        public float MaxHP = 200f;
        public float PhysicalAttack = 25f;
        public float MagicAttack = 25f;
        public float PhysicalDefense = 10f;
        public float MagicDefense = 10f;

        [Range(0f, 100f)] public float CritRate = 5f;        // 5% - 25%
        [Range(0f, 300f)] public float CritDamage = 10f;     // 10% - 50%

        [Range(0f, 0.75f)] public float GlobalCDR = 0f;      // 0.0 - 0.75 (max 75% CDR)
        [Range(0f, 100f)] public float Lifesteal = 0f;       // % damage returned as HP

        public float PhysicalPenetrationPercent = 0f;
        public float PhysicalPenetrationFlat = 0f;
        public float MagicPenetrationPercent = 0f;
        public float MagicPenetrationFlat = 0f;

        public float DamageAmpPercent = 0f;                  // +% all damage dealt
        public float DamageReductionPercent = 0f;            // -% all damage taken

        public int MaxWeightCapacity = 10;
        public int MaxEquipmentSlots = BaseMaxEquipmentSlots;

        public CharacterStats Clone()
        {
            return (CharacterStats)MemberwiseClone();
        }

        public void ResetToZero()
        {
            MaxHP = 0f;
            PhysicalAttack = 0f;
            MagicAttack = 0f;
            PhysicalDefense = 0f;
            MagicDefense = 0f;
            CritRate = 0f;
            CritDamage = 0f;
            GlobalCDR = 0f;
            Lifesteal = 0f;
            PhysicalPenetrationPercent = 0f;
            PhysicalPenetrationFlat = 0f;
            MagicPenetrationPercent = 0f;
            MagicPenetrationFlat = 0f;
            DamageAmpPercent = 0f;
            DamageReductionPercent = 0f;
            MaxWeightCapacity = 0;
            MaxEquipmentSlots = 0;
        }

        public static CharacterStats CreateZero()
        {
            var stats = new CharacterStats();
            stats.ResetToZero();
            return stats;
        }

        public void CopyFrom(CharacterStats source)
        {
            if (source == null) return;
            MaxHP = source.MaxHP;
            PhysicalAttack = source.PhysicalAttack;
            MagicAttack = source.MagicAttack;
            PhysicalDefense = source.PhysicalDefense;
            MagicDefense = source.MagicDefense;
            CritRate = source.CritRate;
            CritDamage = source.CritDamage;
            GlobalCDR = source.GlobalCDR;
            Lifesteal = source.Lifesteal;
            PhysicalPenetrationPercent = source.PhysicalPenetrationPercent;
            PhysicalPenetrationFlat = source.PhysicalPenetrationFlat;
            MagicPenetrationPercent = source.MagicPenetrationPercent;
            MagicPenetrationFlat = source.MagicPenetrationFlat;
            DamageAmpPercent = source.DamageAmpPercent;
            DamageReductionPercent = source.DamageReductionPercent;
            MaxWeightCapacity = source.MaxWeightCapacity;
            MaxEquipmentSlots = source.MaxEquipmentSlots;
        }

        public void Add(CharacterStats other)
        {
            if (other == null) return;
            MaxHP += other.MaxHP;
            PhysicalAttack += other.PhysicalAttack;
            MagicAttack += other.MagicAttack;
            PhysicalDefense += other.PhysicalDefense;
            MagicDefense += other.MagicDefense;
            CritRate += other.CritRate;
            CritDamage += other.CritDamage;
            GlobalCDR += other.GlobalCDR;
            Lifesteal += other.Lifesteal;
            PhysicalPenetrationPercent += other.PhysicalPenetrationPercent;
            PhysicalPenetrationFlat += other.PhysicalPenetrationFlat;
            MagicPenetrationPercent += other.MagicPenetrationPercent;
            MagicPenetrationFlat += other.MagicPenetrationFlat;
            DamageAmpPercent += other.DamageAmpPercent;
            DamageReductionPercent += other.DamageReductionPercent;
            MaxWeightCapacity += other.MaxWeightCapacity;
            MaxEquipmentSlots += other.MaxEquipmentSlots;
        }

        public void AddStat(StatType type, float value)
        {
            switch (type)
            {
                case StatType.MaxHP: MaxHP += value; break;
                case StatType.PhysicalAttack: PhysicalAttack += value; break;
                case StatType.MagicAttack: MagicAttack += value; break;
                case StatType.PhysicalDefense: PhysicalDefense += value; break;
                case StatType.MagicDefense: MagicDefense += value; break;
                case StatType.CritRate: CritRate += value; break;
                case StatType.CritDamage: CritDamage += value; break;
                case StatType.GlobalCDR: GlobalCDR += value / 100f; break; // if passed as percent
                case StatType.Lifesteal: Lifesteal += value; break;
                case StatType.PhysicalPenetration: PhysicalPenetrationPercent += value; break;
                case StatType.MagicPenetration: MagicPenetrationPercent += value; break;
                case StatType.DamageAmpPercent: DamageAmpPercent += value; break;
                case StatType.DamageReductionPercent: DamageReductionPercent += value; break;
                case StatType.MaxWeightCapacity: MaxWeightCapacity += Mathf.RoundToInt(value); break;
                case StatType.MaxEquipmentSlots: MaxEquipmentSlots += Mathf.RoundToInt(value); break;
            }
        }
    }
}
