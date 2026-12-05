using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Deliveries
{
    [CreateAssetMenu(fileName = "RadialBlastDelivery", menuName = "EndlessBattle/Skills/Deliveries/RadialBlast")]
    public class RadialBlastDeliverySO : DeliveryMethodSO
    {
        [SerializeField] private float splashRadius = 1.9f;
        [SerializeField] private float blastDelay = 0.12f;
        [SerializeField] private bool includeAdjacentSlots = true;

        public float SplashRadius => splashRadius;
        public float BlastDelay => blastDelay;
        public bool IncludeAdjacentSlots => includeAdjacentSlots;

        public static event Action<CombatEntity, List<CombatEntity>, SkillDefinitionSO> OnRadialBlastTriggered;

        public override void Deliver(
            CombatEntity caster,
            List<CombatEntity> targets,
            SkillDefinitionSO skill,
            Action<CombatEntity, int, int> onHitLanded)
        {
            if (targets == null || targets.Count == 0 || onHitLanded == null) return;

            int totalHits = skill != null ? skill.HitCount : 1;
            var hitEntities = new HashSet<CombatEntity>();

            foreach (var primary in targets)
            {
                if (primary == null || !primary.IsAlive) continue;

                var affected = GatherBlastTargets(caster, primary);
                OnRadialBlastTriggered?.Invoke(primary, affected, skill);

                foreach (var entity in affected)
                {
                    if (entity == null || !entity.IsAlive || !hitEntities.Add(entity)) continue;
                    for (int hit = 0; hit < totalHits; hit++)
                    {
                        onHitLanded.Invoke(entity, hit, totalHits);
                    }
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

            if (blastDelay > 0f)
            {
                yield return new WaitForSeconds(blastDelay);
            }

            Deliver(caster, targets, skill, onHitLanded);
        }

        private List<CombatEntity> GatherBlastTargets(CombatEntity caster, CombatEntity primary)
        {
            var result = new List<CombatEntity> { primary };
            if (!includeAdjacentSlots || caster == null || caster.BattleField == null) return result;

            var candidates = caster.IsPlayerSide
                ? caster.BattleField.GetAllLivingEnemies()
                : caster.BattleField.GetAllLivingPlayerEntities();

            if (candidates == null) return result;

            Vector3 center = primary.transform.position;
            for (int i = 0; i < candidates.Count; i++)
            {
                var other = candidates[i];
                if (other == null || !other.IsAlive || other == primary) continue;

                if (Vector3.Distance(center, other.transform.position) <= splashRadius)
                {
                    result.Add(other);
                }
            }

            return result;
        }
    }
}
