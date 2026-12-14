using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Deliveries
{
    [CreateAssetMenu(fileName = "SkyStrikeSequentialDelivery", menuName = "EndlessBattle/Skills/Deliveries/SkyStrikeSequential")]
    public class SkyStrikeSequentialDeliverySO : DeliveryMethodSO
    {
        [SerializeField] private float skyStartY = 6.5f;
        [SerializeField] private float staggerInterval = 0.18f;
        [SerializeField] private float dropDuration = 0.14f;

        public float SkyStartY => skyStartY;
        public float StaggerInterval => staggerInterval;
        public float DropDuration => dropDuration;

        public static event Action<CombatEntity, CombatEntity, float, float, SkillDefinitionSO, ElementalType> OnSkyStrikeSpawned;

        public override void Deliver(
            CombatEntity caster,
            List<CombatEntity> targets,
            SkillDefinitionSO skill,
            Action<CombatEntity, int, int> onHitLanded)
        {
            if (targets == null || targets.Count == 0 || onHitLanded == null) return;

            ElementalType elem = ResolveEffectiveElement(caster, skill);
            int totalHits = skill != null ? skill.HitCount : 1;
            foreach (var target in targets)
            {
                if (target == null || !target.IsAlive) continue;
                OnSkyStrikeSpawned?.Invoke(caster, target, skyStartY, dropDuration, skill, elem);
                for (int hit = 0; hit < totalHits; hit++)
                {
                    onHitLanded.Invoke(target, hit, totalHits);
                }
            }
        }

        public override IEnumerator DeliverRoutine(
            CombatEntity caster,
            List<CombatEntity> targets,
            SkillDefinitionSO skill,
            Action<CombatEntity, int, int> onHitLanded)
        {
            if (targets == null || targets.Count == 0 || onHitLanded == null) yield break;

            ElementalType elem = ResolveEffectiveElement(caster, skill);
            int totalHits = skill != null ? skill.HitCount : 1;
            for (int i = 0; i < targets.Count; i++)
            {
                var target = targets[i];
                if (target == null || !target.IsAlive) continue;

                OnSkyStrikeSpawned?.Invoke(caster, target, skyStartY, dropDuration, skill, elem);
                if (dropDuration > 0f)
                {
                    yield return new WaitForSeconds(dropDuration);
                }

                for (int hit = 0; hit < totalHits; hit++)
                {
                    if (target == null || !target.IsAlive) break;
                    onHitLanded.Invoke(target, hit, totalHits);
                }

                if (i + 1 < targets.Count && staggerInterval > 0f)
                {
                    yield return new WaitForSeconds(staggerInterval);
                }
            }
        }

        private static ElementalType ResolveEffectiveElement(CombatEntity caster, SkillDefinitionSO skill)
        {
            if (caster != null && caster.SkillQueue != null && caster.SkillQueue.CurrentCastingSkill != null &&
                caster.SkillQueue.CurrentCastingSkill.EffectiveElement != ElementalType.None)
            {
                return caster.SkillQueue.CurrentCastingSkill.EffectiveElement;
            }
            return skill != null ? skill.ElementalType : ElementalType.None;
        }
        public override bool TryBuildCastSweep(
            CombatEntity caster,
            IReadOnlyList<CombatEntity> targets,
            SkillDefinitionSO skill,
            out DeliveryVfxSweep sweep)
        {
            // SkyStrikeSequential emits per-target sky drops sequentially via OnSkyStrikeSpawned
            sweep = default;
            return false;
        }
    }
}
