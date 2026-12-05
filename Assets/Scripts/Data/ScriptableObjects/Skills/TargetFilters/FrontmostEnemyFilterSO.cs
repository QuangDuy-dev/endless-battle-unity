using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;

namespace EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters
{
    [CreateAssetMenu(fileName = "FrontmostEnemyFilter", menuName = "EndlessBattle/Skills/Filters/FrontmostEnemy")]
    public class FrontmostEnemyFilterSO : TargetFilterSO
    {
        public override List<CombatEntity> FilterTargets(CombatEntity caster, BattleFieldManager field)
        {
            var result = new List<CombatEntity>();
            if (field == null) return result;

            if (caster != null && caster.IsPlayerSide)
            {
                var target = field.GetFrontmostEnemy();
                if (target != null && target.IsAlive)
                {
                    result.Add(target);
                }
            }
            else
            {
                // Enemy attacking player side: target frontmost player slot (P_Front, else P_Center, else P_Back)
                var frontPlayer = field.GetFrontmostPlayerEntity();
                if (frontPlayer != null && frontPlayer.IsAlive)
                {
                    result.Add(frontPlayer);
                }
            }

            return result;
        }
    }
}
