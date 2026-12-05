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
    }
}
