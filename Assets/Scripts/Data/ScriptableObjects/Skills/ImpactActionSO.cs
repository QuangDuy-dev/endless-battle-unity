using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;

namespace EndlessBattle.Data.ScriptableObjects.Skills
{
    public abstract class ImpactActionSO : ScriptableObject
    {
        public virtual void ExecuteImpact(SkillExecutionContext context)
        {
            if (context == null) return;
            ExecuteImpact(
                context.Caster,
                context.Target,
                context.Skill,
                context.HitIndex,
                context.TotalHits,
                context.Report);
        }

        public abstract void ExecuteImpact(
            CombatEntity caster,
            CombatEntity target,
            SkillDefinitionSO skill,
            int hitIndex,
            int totalHits,
            SkillExecutionReport report);
    }
}
