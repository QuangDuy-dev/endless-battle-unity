using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Impacts
{
    /// <summary>
    /// Composite ImpactActionSO that evaluates a data-driven condition (final hit, target state,
    /// HP threshold, critical hit, cast count) and runs TrueImpacts or FalseImpacts.
    /// Enables multi-phase & conditional special weapon effects with zero custom C#.
    /// </summary>
    [CreateAssetMenu(fileName = "ConditionalImpact", menuName = "EndlessBattle/Skills/Impacts/ConditionalImpact")]
    public class ConditionalImpactSO : ImpactActionSO
    {
        [Header("Condition")]
        [SerializeField] private SkillConditionType condition = SkillConditionType.IsFinalHit;
        [SerializeField] private string requiredStateId = "";
        [SerializeField] [Range(0f, 1f)] private float hpThresholdPercent = 0.5f;
        [SerializeField] [Min(1)] private int castMultiple = 3;
        [SerializeField] [Min(1)] private int minTargetCount = 2;
        [SerializeField] private bool negateCondition = false;

        [Header("Branches")]
        [SerializeField] private List<ImpactActionSO> trueImpacts = new List<ImpactActionSO>();
        [SerializeField] private List<ImpactActionSO> falseImpacts = new List<ImpactActionSO>();

        public void Configure(
            SkillConditionType cond,
            List<ImpactActionSO> onTrue,
            List<ImpactActionSO> onFalse = null,
            string stateId = "",
            float hpPercent = 0.5f,
            int castMult = 3,
            bool negate = false)
        {
            condition = cond;
            trueImpacts = onTrue ?? new List<ImpactActionSO>();
            falseImpacts = onFalse ?? new List<ImpactActionSO>();
            requiredStateId = stateId ?? "";
            hpThresholdPercent = Mathf.Clamp01(hpPercent);
            castMultiple = Mathf.Max(1, castMult);
            negateCondition = negate;
        }

        public override void ExecuteImpact(SkillExecutionContext context)
        {
            if (context == null) return;

            bool met = EvaluateCondition(context);
            if (negateCondition) met = !met;

            var list = met ? trueImpacts : falseImpacts;
            if (list == null) return;

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null)
                {
                    list[i].ExecuteImpact(context);
                }
            }
        }

        public override void ExecuteImpact(
            EndlessBattle.Combat.Entities.CombatEntity caster,
            EndlessBattle.Combat.Entities.CombatEntity target,
            SkillDefinitionSO skill,
            int hitIndex,
            int totalHits,
            SkillExecutionReport report)
        {
            var fallback = new SkillExecutionContext
            {
                Caster = caster,
                Target = target,
                Skill = skill,
                HitIndex = hitIndex,
                TotalHits = totalHits,
                Report = report,
                PrimaryElement = report != null ? report.EffectiveElement : ElementalType.None
            };
            ExecuteImpact(fallback);
        }

        private bool EvaluateCondition(SkillExecutionContext ctx)
        {
            switch (condition)
            {
                case SkillConditionType.Always:
                    return true;
                case SkillConditionType.IsFinalHit:
                    return ctx.IsFinalHit;
                case SkillConditionType.IsCriticalHit:
                    return ctx.HasCrit || ctx.LastDamage.IsCrit || (ctx.Report != null && ctx.Report.HasCriticalHit);
                case SkillConditionType.TargetHasState:
                    return ctx.Target != null && ctx.Target.StatusEffects != null && HasState(ctx.Target, requiredStateId);
                case SkillConditionType.CasterHasState:
                    return ctx.Caster != null && ctx.Caster.StatusEffects != null && HasState(ctx.Caster, requiredStateId);
                case SkillConditionType.TargetHpBelowPercent:
                    return ctx.Target != null && ctx.Target.Health != null &&
                           (ctx.Target.Health.CurrentHP / Mathf.Max(1f, ctx.Target.Health.MaxHP)) <= hpThresholdPercent;
                case SkillConditionType.CasterHpBelowPercent:
                    return ctx.Caster != null && ctx.Caster.Health != null &&
                           (ctx.Caster.Health.CurrentHP / Mathf.Max(1f, ctx.Caster.Health.MaxHP)) <= hpThresholdPercent;
                case SkillConditionType.CastCountMultipleOf:
                    return ctx.CastNumber > 0 && (ctx.CastNumber % Mathf.Max(1, castMultiple)) == 0;
                case SkillConditionType.TargetCountAtLeast:
                    return ctx.ActiveTargetCount >= minTargetCount;
                case SkillConditionType.TargetIsHighOrSuperHigh:
                    return ctx.Target != null && (ctx.Target.CurrentTier == SlotTier.High || ctx.Target.CurrentTier == SlotTier.SuperHigh);
                default:
                    return false;
            }
        }

        private static bool HasState(EndlessBattle.Combat.Entities.CombatEntity entity, string stateId)
        {
            if (string.IsNullOrEmpty(stateId) || entity.StatusEffects == null) return false;
            var active = entity.StatusEffects.ActiveStates;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i].Effect != null && active[i].Effect.StateId == stateId)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
