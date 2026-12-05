using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Deliveries
{
    [CreateAssetMenu(fileName = "OverheadDropDelivery", menuName = "EndlessBattle/Skills/Deliveries/OverheadDrop")]
    public class OverheadDropDeliverySO : DeliveryMethodSO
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

                // Overhead drops bypass ground-melee height constraints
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
            sweep = default;
            if (!TryComputeTargetBounds(targets, out float minX, out float maxX, out float avgY))
                return false;

            float midX = (minX + maxX) * 0.5f;
            Vector3 endPos = new Vector3(midX, avgY + 1.80f, 0f);
            sweep = new DeliveryVfxSweep
            {
                StartPos = new Vector3(midX, endPos.y + 5.5f, 0f),
                EndPos = endPos,
                Scale = 1.65f,
                Duration = 0.24f,
                FlipX = false
            };
            return true;
        }
    }
}
