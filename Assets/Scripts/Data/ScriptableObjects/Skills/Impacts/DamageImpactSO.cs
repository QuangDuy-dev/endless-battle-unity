using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Formulas;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Impacts
{
    [CreateAssetMenu(fileName = "DamageImpact", menuName = "EndlessBattle/Skills/Impacts/DamageImpact")]
    public class DamageImpactSO : ImpactActionSO
    {
        [SerializeField] private float damageMultiplier = 1.0f;
        [SerializeField] private DamageType damageType = DamageType.Physical;
        [SerializeField] private ElementalType elementalType = ElementalType.None;
        [SerializeField] private bool allowCritical = true;
        [SerializeField] private int onlyOnHitIndex = -1;
        [SerializeField] private bool primaryTargetOnly = false;

        public float DamageMultiplier => damageMultiplier;
        public DamageType DamageType => damageType;
        public ElementalType ElementalType => elementalType;

        public void Configure(float multiplier, DamageType dmgType, ElementalType elemType, bool canCrit = true, int hitIndexFilter = -1, bool primaryOnly = false)
        {
            damageMultiplier = multiplier;
            damageType = dmgType;
            elementalType = elemType;
            allowCritical = canCrit;
            onlyOnHitIndex = hitIndexFilter;
            primaryTargetOnly = primaryOnly;
        }

        public override void ExecuteImpact(SkillExecutionContext context)
        {
            if (context == null) return;
            ExecuteInternal(
                context.Caster,
                context.Target,
                context.Skill,
                context.HitIndex,
                context.TotalHits,
                context.Report,
                context.EffectiveElements,
                context);
        }

        public override void ExecuteImpact(
            CombatEntity caster,
            CombatEntity target,
            SkillDefinitionSO skill,
            int hitIndex,
            int totalHits,
            SkillExecutionReport report)
        {
            ExecuteInternal(caster, target, skill, hitIndex, totalHits, report, null, null);
        }

        private void ExecuteInternal(
            CombatEntity caster,
            CombatEntity target,
            SkillDefinitionSO skill,
            int hitIndex,
            int totalHits,
            SkillExecutionReport report,
            IReadOnlyList<ElementalType> contextElements,
            SkillExecutionContext context)
        {
            if (caster == null || target == null || !target.IsAlive) return;
            if (onlyOnHitIndex >= 0 && hitIndex != onlyOnHitIndex) return;
            if (primaryTargetOnly && report != null && report.PrimaryTarget != null && target != report.PrimaryTarget) return;

            var category = skill != null ? skill.Category : EquipmentCategory.Melee;
            if (!HeightDamageFilter.CanHitTarget(caster, target, category))
            {
                return;
            }

            IReadOnlyList<ElementalType> effectiveElements = null;
            ElementalType primaryElement = elementalType;
            if (damageType != DamageType.TrueDamage)
            {
                if (contextElements != null && contextElements.Count > 0)
                {
                    effectiveElements = contextElements;
                }
                else if (report != null && report.EffectiveElements != null && report.EffectiveElements.Count > 0)
                {
                    effectiveElements = report.EffectiveElements;
                }

                if (report != null && report.EffectiveElement != ElementalType.None)
                {
                    primaryElement = report.EffectiveElement;
                }
                else if (effectiveElements != null && effectiveElements.Count > 0)
                {
                    primaryElement = effectiveElements[0];
                }

                if (effectiveElements == null && primaryElement != ElementalType.None)
                {
                    effectiveElements = new[] { primaryElement };
                }
            }

            var result = DamageCalculator.CalculateDamage(
                caster,
                target,
                damageMultiplier,
                damageType,
                effectiveElements,
                allowCritical);

            var applied = target.Health.TakeDamage(result.FinalDamage, damageType, primaryElement, result.IsCrit);

            if (caster.TotalStats.Lifesteal > 0f && applied.FinalDamage > 0f && caster.Health != null && caster.IsAlive)
            {
                float healAmount = applied.FinalDamage * (caster.TotalStats.Lifesteal / 100f);
                if (healAmount > 0f)
                {
                    caster.Health.Heal(healAmount);
                }
            }

            if (report != null)
            {
                report.AddHit(
                    applied.FinalDamage,
                    applied.ShieldAbsorbed,
                    applied.HpDamage,
                    damageType == DamageType.TrueDamage ? applied.FinalDamage : 0f,
                    result.IsCrit);
            }

            var dmgCtx = new DamageContext
            {
                Attacker = caster,
                Target = target,
                RawDamage = result.RawDamage,
                DamageType = damageType,
                ElementalType = primaryElement,
                IsCrit = result.IsCrit,
                DamageAfterDef = result.DamageAfterDef,
                FinalDamage = applied.FinalDamage,
                ShieldAbsorbed = applied.ShieldAbsorbed,
                HpDamage = applied.HpDamage,
                HitIndex = hitIndex,
                TotalHits = totalHits
            };

            if (context != null)
            {
                context.LastDamage = dmgCtx;
                if (result.IsCrit) context.HasCrit = true;
            }

            var hitCtx = new SkillHitContext
            {
                Caster = caster,
                Target = target,
                Skill = skill,
                HitIndex = hitIndex,
                TotalHits = totalHits,
                DamageResult = dmgCtx
            };

            CombatEventBus.TriggerSkillHitLanded(hitCtx);
        }
    }
}
