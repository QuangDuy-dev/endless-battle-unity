using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Data.ScriptableObjects.States;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Impacts
{
    /// <summary>
    /// Locks 1 random weapon/skill of the target for a configurable duration (default 10s from StatusRuleConfigSO).
    /// </summary>
    [CreateAssetMenu(fileName = "LockRandomWeaponImpact", menuName = "EndlessBattle/Skills/Impacts/LockRandomWeaponImpact")]
    public class LockRandomWeaponImpactSO : ImpactActionSO
    {
        [SerializeField] private float durationSeconds = 0f; // 0 = use StatusRuleConfigSO.DefaultWeaponLockDuration

        public float DurationSeconds => durationSeconds;

        public void Configure(float duration)
        {
            durationSeconds = Mathf.Max(0f, duration);
        }

        public override void ExecuteImpact(SkillExecutionContext context)
        {
            if (context == null) return;
            ExecuteImpact(context.Caster, context.Target, context.Skill, context.HitIndex, context.TotalHits, context.Report);
        }

        public override void ExecuteImpact(
            CombatEntity caster,
            CombatEntity target,
            SkillDefinitionSO skill,
            int hitIndex,
            int totalHits,
            SkillExecutionReport report)
        {
            if (target == null || !target.IsAlive || target.SkillQueue == null) return;
            float dur = durationSeconds > 0f ? durationSeconds : StatusRuleConfigSO.LoadOrDefault().DefaultWeaponLockDuration;
            target.SkillQueue.LockRandomWeapon(dur);
        }
    }
}
