using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Deliveries
{
    [CreateAssetMenu(fileName = "ProjectileFlightDelivery", menuName = "EndlessBattle/Skills/Deliveries/ProjectileFlight")]
    public class ProjectileFlightDeliverySO : DeliveryMethodSO
    {
        [SerializeField] private float arcHeight = 0.35f;
        [SerializeField] private float minFlightDuration = 0.18f;
        [SerializeField] private float maxFlightDuration = 0.45f;
        [SerializeField] private string projectileVfxOverride = "";

        public float ArcHeight => arcHeight;
        public string ProjectileVfxOverride => projectileVfxOverride;

        public static event Action<CombatEntity, CombatEntity, SkillDefinitionSO, float, float> OnProjectileLaunched;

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
                if (!HeightDamageFilter.CanHitTarget(caster, target, EquipmentCategory.Ranged)) continue;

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

            int totalHits = skill != null ? skill.HitCount : 1;
            float hitDelay = skill != null ? skill.DelayBetweenHits : 0.08f;

            foreach (var target in targets)
            {
                if (target == null || !target.IsAlive) continue;
                if (!HeightDamageFilter.CanHitTarget(caster, target, EquipmentCategory.Ranged)) continue;

                float dist = caster != null
                    ? Vector3.Distance(caster.transform.position, target.transform.position)
                    : 4f;
                float flightDur = Mathf.Clamp(dist / Mathf.Max(1f, travelSpeed), minFlightDuration, maxFlightDuration);

                OnProjectileLaunched?.Invoke(caster, target, skill, flightDur, arcHeight);
                yield return new WaitForSeconds(flightDur);

                for (int hit = 0; hit < totalHits; hit++)
                {
                    if (target == null || !target.IsAlive) break;
                    onHitLanded.Invoke(target, hit, totalHits);
                    if (hit + 1 < totalHits && hitDelay > 0f)
                    {
                        yield return new WaitForSeconds(hitDelay);
                    }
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
            if (caster == null || targets == null || targets.Count == 0)
                return false;

            Vector3 targetCenter = Vector3.zero;
            int count = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i] != null && targets[i].IsAlive)
                {
                    targetCenter += targets[i].GetCenterPosition();
                    count++;
                }
            }
            if (count == 0) return false;
            targetCenter /= count;

            bool fromLeft = caster.IsPlayerSide;
            float castDur = skill != null ? skill.CastDuration : 0.6f;
            sweep = new DeliveryVfxSweep
            {
                StartPos = caster.GetCenterPosition() + new Vector3(fromLeft ? 0.30f : -0.30f, 0.15f, 0f),
                EndPos = targetCenter,
                Scale = 1.40f,
                Duration = Mathf.Clamp(castDur * 0.55f, minFlightDuration, maxFlightDuration),
                FlipX = !fromLeft,
                OrientAlongTrajectory = false
            };
            return true;
        }
    }
}
