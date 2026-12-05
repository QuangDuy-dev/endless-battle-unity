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

        public float DamageMultiplier => damageMultiplier;
        public DamageType DamageType => damageType;
        public ElementalType ElementalType => elementalType;

        public void Configure(float multiplier, DamageType dmgType, ElementalType elemType, bool canCrit = true)
        {
            damageMultiplier = multiplier;
            damageType = dmgType;
            elementalType = elemType;
            allowCritical = canCrit;
        }

        public override void ExecuteImpact(
            CombatEntity caster,
            CombatEntity target,
            SkillDefinitionSO skill,
            int hitIndex,
            int totalHits,
            SkillExecutionReport report)
        {
            if (caster == null || target == null || !target.IsAlive) return;

            // Height tier check: ground melee cannot strike Super-High tier
            var category = skill != null ? skill.Category : EquipmentCategory.Melee;
            if (!HeightDamageFilter.CanHitTarget(caster, target, category))
            {
                return;
            }

            var result = DamageCalculator.CalculateDamage(
                caster,
                target,
                damageMultiplier,
                damageType,
                elementalType,
                allowCritical);

            var applied = target.Health.TakeDamage(result.FinalDamage, damageType, elementalType, result.IsCrit);

            // Lifesteal calculation (heals caster based on final damage dealt)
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

            var hitCtx = new SkillHitContext
            {
                Caster = caster,
                Target = target,
                Skill = skill,
                HitIndex = hitIndex,
                TotalHits = totalHits,
                DamageResult = new DamageContext
                {
                    Attacker = caster,
                    Target = target,
                    RawDamage = result.RawDamage,
                    DamageType = damageType,
                    ElementalType = elementalType,
                    IsCrit = result.IsCrit,
                    DamageAfterDef = result.DamageAfterDef,
                    FinalDamage = applied.FinalDamage,
                    ShieldAbsorbed = applied.ShieldAbsorbed,
                    HpDamage = applied.HpDamage,
                    HitIndex = hitIndex,
                    TotalHits = totalHits
                }
            };

            CombatEventBus.TriggerSkillHitLanded(hitCtx);
        }
    }
}
