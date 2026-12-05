using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Deliveries
{
    [CreateAssetMenu(fileName = "ProjectileDelivery", menuName = "EndlessBattle/Skills/Deliveries/Projectile")]
    public class ProjectileDeliverySO : DeliveryMethodSO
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

                // Projectiles can hit Ground, High, and SuperHigh
                if (!HeightDamageFilter.CanHitTarget(caster, target, Core.Enums.EquipmentCategory.Ranged))
                {
                    continue;
                }

                for (int hit = 0; hit < totalHits; hit++)
                {
                    onHitLanded.Invoke(target, hit, totalHits);
                }
            }
        }
    }
}
