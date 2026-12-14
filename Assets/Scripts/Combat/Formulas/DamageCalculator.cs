using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Combat.Formulas
{
    public struct CalculatedDamageResult
    {
        public float RawDamage;
        public float EffectiveDef;
        public float DamageAfterDef;
        public float DamageAfterElem;
        public float FinalDamage;
        public bool IsCrit;
    }

    public static class DamageCalculator
    {
        public static CalculatedDamageResult CalculateDamage(
            CombatEntity attacker,
            CombatEntity target,
            float skillMultiplier,
            DamageType damageType,
            ElementalType elementalType,
            bool allowCrit = true)
        {
            IReadOnlyList<ElementalType> list = elementalType != ElementalType.None
                ? new[] { elementalType }
                : null;
            return CalculateDamage(attacker, target, skillMultiplier, damageType, list, allowCrit);
        }

        public static CalculatedDamageResult CalculateDamage(
            CombatEntity attacker,
            CombatEntity target,
            float skillMultiplier,
            DamageType damageType,
            IReadOnlyList<ElementalType> elementalTypes,
            bool allowCrit = true)
        {
            var res = new CalculatedDamageResult();
            if (attacker == null || target == null) return res;

            var aStats = attacker.TotalStats;
            var tStats = target.TotalStats;

            // 1. Raw Base Attack
            float baseAtk = damageType == DamageType.Magic ? aStats.MagicAttack : aStats.PhysicalAttack;
            res.RawDamage = skillMultiplier * baseAtk;

            // 2. Critical Roll
            res.IsCrit = false;
            if (allowCrit && damageType != DamageType.TrueDamage && aStats.CritRate > 0f)
            {
                float roll = Random.Range(0f, 100f);
                if (roll <= aStats.CritRate)
                {
                    res.IsCrit = true;
                    res.RawDamage *= (1f + aStats.CritDamage / 100f);
                }
            }

            // 3. Defense Mitigation (Asymptotic Formula)
            if (damageType == DamageType.TrueDamage)
            {
                res.EffectiveDef = 0f;
                res.DamageAfterDef = res.RawDamage;
            }
            else
            {
                float baseDef = damageType == DamageType.Magic ? tStats.MagicDefense : tStats.PhysicalDefense;
                float penPercent = damageType == DamageType.Magic ? aStats.MagicPenetrationPercent : aStats.PhysicalPenetrationPercent;
                float penFlat = damageType == DamageType.Magic ? aStats.MagicPenetrationFlat : aStats.PhysicalPenetrationFlat;

                res.EffectiveDef = Mathf.Max(0f, baseDef * (1f - penPercent / 100f) - penFlat);
                res.DamageAfterDef = res.RawDamage * (100f / (100f + res.EffectiveDef));
            }

            // 4. Elemental Affinity (+30% Bonus if any weapon element is unresisted by target; True Damage is never altered)
            bool hasUnresistedElement = false;
            if (damageType != DamageType.TrueDamage && elementalTypes != null)
            {
                for (int i = 0; i < elementalTypes.Count; i++)
                {
                    var elem = elementalTypes[i];
                    if (elem == ElementalType.None) continue;
                    if (!target.ResistsElement(elem))
                    {
                        hasUnresistedElement = true;
                        break;
                    }
                }
            }

            res.DamageAfterElem = hasUnresistedElement ? res.DamageAfterDef * 1.30f : res.DamageAfterDef;

            // 5. Final Damage Amp / Reduction
            if (damageType == DamageType.TrueDamage)
            {
                res.FinalDamage = res.DamageAfterElem;
            }
            else
            {
                float netModifier = 1f + (aStats.DamageAmpPercent - tStats.DamageReductionPercent) / 100f;
                res.FinalDamage = res.DamageAfterElem * Mathf.Max(0.05f, netModifier);
            }

            return res;
        }
    }
}
