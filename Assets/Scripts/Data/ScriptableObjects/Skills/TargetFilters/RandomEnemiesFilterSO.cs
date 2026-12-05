using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;

namespace EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters
{
    [CreateAssetMenu(fileName = "RandomEnemiesFilter", menuName = "EndlessBattle/Skills/Filters/RandomEnemies")]
    public class RandomEnemiesFilterSO : TargetFilterSO
    {
        [SerializeField] private int targetCount = 1;

        public int TargetCount => Mathf.Max(1, targetCount);

        public void SetTargetCount(int count)
        {
            targetCount = count;
        }

        public override List<CombatEntity> FilterTargets(CombatEntity caster, BattleFieldManager field)
        {
            var result = new List<CombatEntity>();
            if (field == null) return result;

            var candidates = caster != null && caster.IsPlayerSide
                ? field.GetAllLivingEnemies()
                : field.GetAllLivingPlayerEntities();

            if (candidates == null || candidates.Count == 0) return result;

            var pool = new List<CombatEntity>(candidates);
            int needed = Mathf.Min(TargetCount, pool.Count);
            for (int i = 0; i < needed; i++)
            {
                int idx = UnityEngine.Random.Range(0, pool.Count);
                result.Add(pool[idx]);
                pool.RemoveAt(idx);
            }

            return result;
        }
    }
}
