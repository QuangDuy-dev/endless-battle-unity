using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;

namespace EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters
{
    [CreateAssetMenu(fileName = "LowestHpAllyFilter", menuName = "EndlessBattle/Skills/Filters/LowestHpAlly")]
    public class LowestHpAllyFilterSO : TargetFilterSO
    {
        public override List<CombatEntity> FilterTargets(CombatEntity caster, BattleFieldManager field)
        {
            var result = new List<CombatEntity>();
            if (field == null || caster == null) return result;

            var allies = caster.IsPlayerSide
                ? field.GetAllLivingPlayerEntities()
                : field.GetAllLivingEnemies();

            if (allies == null || allies.Count == 0) return result;

            CombatEntity lowest = null;
            float lowestRatio = float.MaxValue;
            foreach (var ally in allies)
            {
                if (ally == null || !ally.IsAlive) continue;
                float ratio = ally.Health.CurrentHP / Mathf.Max(1f, ally.Health.MaxHP);
                if (ratio < lowestRatio)
                {
                    lowestRatio = ratio;
                    lowest = ally;
                }
            }

            if (lowest != null)
            {
                result.Add(lowest);
            }

            return result;
        }
    }
}
