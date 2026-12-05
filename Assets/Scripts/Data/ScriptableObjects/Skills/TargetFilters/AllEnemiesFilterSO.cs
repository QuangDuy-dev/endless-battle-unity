using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;

namespace EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters
{
    [CreateAssetMenu(fileName = "AllEnemiesFilter", menuName = "EndlessBattle/Skills/Filters/AllEnemies")]
    public class AllEnemiesFilterSO : TargetFilterSO
    {
        public override List<CombatEntity> FilterTargets(CombatEntity caster, BattleFieldManager field)
        {
            var result = new List<CombatEntity>();
            if (field == null) return result;

            var candidates = caster != null && caster.IsPlayerSide
                ? field.GetAllLivingEnemies()
                : field.GetAllLivingPlayerEntities();

            if (candidates != null)
            {
                result.AddRange(candidates);
            }

            return result;
        }
    }
}
