using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;

namespace EndlessBattle.Data.ScriptableObjects.Skills
{
    public abstract class ImpactActionSO : ScriptableObject
    {
        public abstract void ExecuteImpact(
            CombatEntity caster,
            CombatEntity target,
            SkillDefinitionSO skill,
            int hitIndex,
            int totalHits,
            SkillExecutionReport report);
    }
}
