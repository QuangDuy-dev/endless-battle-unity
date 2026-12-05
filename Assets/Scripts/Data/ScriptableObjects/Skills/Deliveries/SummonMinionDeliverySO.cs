using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Deliveries
{
    [CreateAssetMenu(fileName = "SummonMinionDelivery", menuName = "EndlessBattle/Skills/Deliveries/SummonMinion")]
    public class SummonMinionDeliverySO : DeliveryMethodSO
    {
        [SerializeField] private float summonDelay = 0.2f;

        public float SummonDelay => summonDelay;

        public static event Action<CombatEntity, SkillDefinitionSO> OnSummonTriggered;

        public override void Deliver(
            CombatEntity caster,
            List<CombatEntity> targets,
            SkillDefinitionSO skill,
            Action<CombatEntity, int, int> onHitLanded)
        {
            if (caster == null || onHitLanded == null) return;
            OnSummonTriggered?.Invoke(caster, skill);
            onHitLanded.Invoke(caster, 0, 1);
        }

        public override IEnumerator DeliverRoutine(
            CombatEntity caster,
            List<CombatEntity> targets,
            SkillDefinitionSO skill,
            Action<CombatEntity, int, int> onHitLanded)
        {
            if (caster == null || onHitLanded == null) yield break;
            OnSummonTriggered?.Invoke(caster, skill);
            if (summonDelay > 0f)
            {
                yield return new WaitForSeconds(summonDelay);
            }
            onHitLanded.Invoke(caster, 0, 1);
        }
    }
}
