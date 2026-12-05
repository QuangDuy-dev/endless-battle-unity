using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;

namespace EndlessBattle.Data.ScriptableObjects.Skills
{
    public abstract class TargetFilterSO : ScriptableObject
    {
        public abstract List<CombatEntity> FilterTargets(CombatEntity caster, BattleFieldManager field);
    }
}
