using System;
using EndlessBattle.Combat.Entities;

namespace EndlessBattle.Combat.Queue
{
    [Serializable]
    public class SkillExecutionReport
    {
        public CombatEntity Caster;
        public CombatEntity PrimaryTarget;
        public float TotalFinalDamage;
        public float TotalShieldAbsorbed;
        public float TotalHpDamage;
        public float TotalTrueDamage;
        public int HitsLanded;
        public bool HasCriticalHit;

        public SkillExecutionReport(CombatEntity caster, CombatEntity primaryTarget = null)
        {
            Caster = caster;
            PrimaryTarget = primaryTarget;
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
