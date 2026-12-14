using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Monsters;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Impacts
{
    [CreateAssetMenu(fileName = "SummonMinionImpact", menuName = "EndlessBattle/Skills/Impacts/SummonMinionImpact")]
    public class SummonMinionImpactSO : ImpactActionSO
    {
        [SerializeField] private MonsterDataSO minionData;
        [SerializeField] private PlayerSlotType preferredSlot = PlayerSlotType.P_Front;
        [SerializeField] private int preferredEnemySlotIndex = -1;
        [SerializeField] [Min(1)] private int summonCount = 1;
        [SerializeField] private bool allowFallbackSlot = false;

        public MonsterDataSO MinionData => minionData;
        public PlayerSlotType PreferredSlot => preferredSlot;
        public int PreferredEnemySlotIndex => preferredEnemySlotIndex;
        public int SummonCount => Mathf.Max(1, summonCount);

        public void Configure(MonsterDataSO data, PlayerSlotType slot, int enemySlot = -1, int count = 1, bool fallbackSlot = false)
        {
            minionData = data;
            preferredSlot = slot;
            preferredEnemySlotIndex = enemySlot;
            summonCount = Mathf.Max(1, count);
            allowFallbackSlot = fallbackSlot;
        }

        public bool CanSummon(BattleFieldManager field)
        {
            if (field == null) return false;
            return field.IsPlayerSlotFree(preferredSlot);
        }

        public bool CanSummonForCaster(CombatEntity caster, BattleFieldManager field)
        {
            if (field == null || minionData == null) return false;
            if (caster == null || caster.IsPlayerSide)
            {
                if (field.IsPlayerSlotFree(preferredSlot)) return true;
                if (!allowFallbackSlot) return false;
                foreach (var kvp in field.PlayerSlots)
                {
                    if (!kvp.Value.IsOccupied) return true;
                }
                return false;
            }

            if (preferredEnemySlotIndex >= 0 && field.CanSpawnEnemy(preferredEnemySlotIndex, minionData.GetFootprintDimensions()))
            {
                return true;
            }
            return field.FindFirstAvailableSlot(minionData.PreferredTier, minionData.BodySize, minionData.GetFootprintDimensions()) >= 0;
        }

        public override void ExecuteImpact(SkillExecutionContext context)
        {
            if (context == null) return;
            ExecuteImpact(context.Caster, context.Target, context.Skill, context.HitIndex, context.TotalHits, context.Report);
        }

        public override void ExecuteImpact(
            CombatEntity caster,
            CombatEntity target,
            SkillDefinitionSO skill,
            int hitIndex,
            int totalHits,
            SkillExecutionReport report)
        {
            if (minionData == null || caster == null || caster.BattleField == null) return;

            var field = caster.BattleField;
            int count = SummonCount;

            for (int i = 0; i < count; i++)
            {
                if (caster.IsPlayerSide)
                {
                    PlayerSlotType? slotToUse = field.IsPlayerSlotFree(preferredSlot) ? preferredSlot : (PlayerSlotType?)null;
                    if (!slotToUse.HasValue && allowFallbackSlot)
                    {
                        foreach (var kvp in field.PlayerSlots)
                        {
                            if (!kvp.Value.IsOccupied)
                            {
                                slotToUse = kvp.Key;
                                break;
                            }
                        }
                    }

                    if (!slotToUse.HasValue) break;
                    field.SpawnPlayerMinion(minionData, slotToUse.Value);
                }
                else
                {
                    int enemySlot = preferredEnemySlotIndex >= 0 &&
                                    field.CanSpawnEnemy(preferredEnemySlotIndex, minionData.GetFootprintDimensions())
                        ? preferredEnemySlotIndex
                        : -1;
                    if (enemySlot < 0 && !allowFallbackSlot && preferredEnemySlotIndex >= 0) break;

                    var spawned = field.SpawnEnemyMinion(minionData, enemySlot, caster.MonsterLevel);
                    if (spawned == null) break;

                    // If summoned minion is a Normal monster, equip it from the active Round pool (or fallback Shared pool)
                    if (minionData.EffectiveRole == MonsterRole.Normal)
                    {
                        var sharedPool = Resources.LoadAll<EndlessBattle.Data.ScriptableObjects.Equipment.EquipmentDataSO>("GameData/Equipment");
                        if (sharedPool != null && sharedPool.Length > 0)
                        {
                            spawned.ApplySharedEquipmentPool(sharedPool);
                        }
                    }
                }
            }
        }
    }
}
