using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters
{
    public enum TargetPriorityMode
    {
        FrontmostGroundOnly = 0,
        HighestThenFarthest = 1
    }

    [CreateAssetMenu(fileName = "PriorityTargetFilter", menuName = "EndlessBattle/Skills/Filters/PriorityTarget")]
    public class PriorityTargetFilterSO : TargetFilterSO
    {
        [SerializeField] private TargetPriorityMode priorityMode = TargetPriorityMode.HighestThenFarthest;

        public TargetPriorityMode PriorityMode => priorityMode;

        public void Configure(TargetPriorityMode mode)
        {
            priorityMode = mode;
        }

        public override List<CombatEntity> FilterTargets(CombatEntity caster, BattleFieldManager field)
        {
            var result = new List<CombatEntity>(1);
            if (field == null) return result;

            var candidates = caster != null && caster.IsPlayerSide
                ? field.GetAllLivingEnemies()
                : field.GetAllLivingPlayerEntities();

            if (candidates == null || candidates.Count == 0) return result;

            CombatEntity best = null;
            int bestScore = int.MinValue;

            for (int i = 0; i < candidates.Count; i++)
            {
                var entity = candidates[i];
                if (entity == null || !entity.IsAlive) continue;

                int score;
                if (priorityMode == TargetPriorityMode.FrontmostGroundOnly)
                {
                    if (!entity.OccupiesTier(SlotTier.Ground)) continue;
                    // Lower slotIndex = closer to front
                    score = -entity.SlotIndex;
                }
                else
                {
                    // HighestThenFarthest: SuperHigh (2) > High (1) > Ground (0), then highest SlotIndex (farthest)
                    int tierRank = entity.OccupiesTier(SlotTier.SuperHigh) ? 2 :
                                   entity.OccupiesTier(SlotTier.High) ? 1 : 0;
                    score = tierRank * 100 + entity.SlotIndex;
                }

                if (best == null || score > bestScore)
                {
                    best = entity;
                    bestScore = score;
                }
            }

            if (best != null) result.Add(best);
            return result;
        }
    }
}
