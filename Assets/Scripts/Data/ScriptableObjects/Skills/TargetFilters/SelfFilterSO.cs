using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;

namespace EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters
{
    [CreateAssetMenu(fileName = "SelfFilter", menuName = "EndlessBattle/Skills/Filters/Self")]
    public class SelfFilterSO : TargetFilterSO
    {
        public override List<CombatEntity> FilterTargets(CombatEntity caster, BattleFieldManager field)
        {
            var result = new List<CombatEntity>();
            if (caster != null && caster.IsAlive)
            {
                result.Add(caster);
            }
            return result;
        }
    }
}
