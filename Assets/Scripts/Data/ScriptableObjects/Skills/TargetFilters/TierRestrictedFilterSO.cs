using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters
{
    [CreateAssetMenu(fileName = "TierRestrictedFilter", menuName = "EndlessBattle/Skills/Filters/TierRestricted")]
    public class TierRestrictedFilterSO : TargetFilterSO
    {
        [SerializeField] private bool allowGround = true;
        [SerializeField] private bool allowHigh = false;
        [SerializeField] private bool allowSuperHigh = false;

        public void Configure(bool ground, bool high, bool superHigh)
        {
            allowGround = ground;
            allowHigh = high;
            allowSuperHigh = superHigh;
        }

        public override List<CombatEntity> FilterTargets(CombatEntity caster, BattleFieldManager field)
        {
            var result = new List<CombatEntity>();
            if (field == null) return result;

            var candidates = caster != null && caster.IsPlayerSide
                ? field.GetAllLivingEnemies()
                : field.GetAllLivingPlayerEntities();

            if (candidates == null) return result;

            foreach (var entity in candidates)
            {
                if (entity == null || !entity.IsAlive) continue;
                bool match = (entity.CurrentTier == SlotTier.Ground && allowGround) ||
                             (entity.CurrentTier == SlotTier.High && allowHigh) ||
                             (entity.CurrentTier == SlotTier.SuperHigh && allowSuperHigh);
                if (match)
                {
                    result.Add(entity);
                }
            }

            return result;
        }
    }
}
