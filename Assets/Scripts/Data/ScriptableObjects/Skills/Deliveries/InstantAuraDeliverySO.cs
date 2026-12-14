using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Deliveries
{
    [CreateAssetMenu(fileName = "InstantAuraDelivery", menuName = "EndlessBattle/Skills/Deliveries/InstantAura")]
    public class InstantAuraDeliverySO : DeliveryMethodSO
    {
        public override void Deliver(
            CombatEntity caster,
            List<CombatEntity> targets,
            SkillDefinitionSO skill,
            Action<CombatEntity, int, int> onHitLanded)
        {
            if (targets == null || targets.Count == 0 || onHitLanded == null) return;

            int totalHits = skill != null ? skill.HitCount : 1;
            foreach (var target in targets)
            {
                if (target == null || !target.IsAlive) continue;

                for (int hit = 0; hit < totalHits; hit++)
                {
                    onHitLanded.Invoke(target, hit, totalHits);
                }
            }
        }

        public override bool TryBuildCastSweep(
            CombatEntity caster,
            IReadOnlyList<CombatEntity> targets,
            SkillDefinitionSO skill,
            out DeliveryVfxSweep sweep)
        {
            CombatEntity anchor = (targets != null && targets.Count > 0 && targets[0] != null) ? targets[0] : caster;
            if (anchor == null)
            {
                sweep = default;
                return false;
            }

            Vector3 center = anchor.GetCenterPosition();
            float scale = (skill != null && skill.VisualAudio != null && skill.VisualAudio.VfxScale > 0.05f)
                ? skill.VisualAudio.VfxScale
                : 1.65f;
            sweep = new DeliveryVfxSweep
            {
                StartPos = center,
                EndPos = center,
                Scale = scale,
                FlipX = false,
                Duration = skill != null ? Mathf.Max(0.4f, skill.CastDuration) : 0.5f,
                OrientAlongTrajectory = false
            };
            return true;
        }
    }
}
