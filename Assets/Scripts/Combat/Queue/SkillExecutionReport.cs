using System;
using System.Collections.Generic;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Combat.Queue
{
    [Serializable]
    public class SkillExecutionReport
    {
        public CombatEntity Caster;
        public CombatEntity PrimaryTarget;
        public ElementalType EffectiveElement;
        public IReadOnlyList<ElementalType> EffectiveElements;
        public float TotalFinalDamage;
        public float TotalShieldAbsorbed;
        public float TotalHpDamage;
        public float TotalTrueDamage;
        public int HitsLanded;
        public bool HasCriticalHit;

        public SkillExecutionReport(
            CombatEntity caster,
            CombatEntity primaryTarget = null,
            ElementalType effectiveElement = ElementalType.None,
            IReadOnlyList<ElementalType> effectiveElements = null)
        {
            Caster = caster;
            PrimaryTarget = primaryTarget;
            EffectiveElement = effectiveElement;
            EffectiveElements = effectiveElements;
            TotalFinalDamage = 0f;
            TotalShieldAbsorbed = 0f;
            TotalHpDamage = 0f;
            TotalTrueDamage = 0f;
            HitsLanded = 0;
            HasCriticalHit = false;
        }

        public void AddHit(float finalDamage, float shieldAbsorbed, float hpDamage, float trueDamage, bool isCrit)
        {
            TotalFinalDamage += finalDamage;
            TotalShieldAbsorbed += shieldAbsorbed;
            TotalHpDamage += hpDamage;
            TotalTrueDamage += trueDamage;
            HitsLanded++;
            if (isCrit) HasCriticalHit = true;
        }
    }
}
