using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Data.ScriptableObjects.States;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Impacts
{
    /// <summary>
    /// Applies an independent-stacking Burn or Poison DoT scaling off the triggering hit's damage,
    /// reading default hit count, duration, and % damage per hit from StatusRuleConfigSO.
    /// </summary>
    [CreateAssetMenu(fileName = "ApplyIndependentDotImpact", menuName = "EndlessBattle/Skills/Impacts/ApplyIndependentDotImpact")]
    public class ApplyIndependentDotImpactSO : ImpactActionSO
    {
        [SerializeField] private string dotType = "Burn"; // "Burn" or "Poison"
        [SerializeField] private int overrideHitCount = 0;
        [SerializeField] private float overrideDuration = 0f;
        [SerializeField] private float overrideDamagePercentPerHit = 0f;

        public string DotType => dotType;

        public void Configure(string type, int hits = 0, float duration = 0f, float dmgPercentPerHit = 0f)
        {
            dotType = string.IsNullOrEmpty(type) ? "Burn" : type;
            overrideHitCount = hits;
            overrideDuration = duration;
            overrideDamagePercentPerHit = dmgPercentPerHit;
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
            if (target == null || !target.IsAlive || target.StatusEffects == null) return;
            float baseHitDmg = report != null && report.TotalFinalDamage > 0f
                ? report.TotalFinalDamage / Mathf.Max(1, hitIndex + 1)
                : (caster != null ? Mathf.Max(caster.TotalStats.PhysicalAttack, caster.TotalStats.MagicAttack) : 10f);

            target.StatusEffects.ApplyIndependentDoT(
                dotType,
                caster,
                baseHitDmg,
                overrideHitCount,
                overrideDuration,
                overrideDamagePercentPerHit);
        }
    }
}
