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

        public MonsterDataSO MinionData => minionData;
        public PlayerSlotType PreferredSlot => preferredSlot;

        public void Configure(MonsterDataSO data, PlayerSlotType slot)
        {
            minionData = data;
            preferredSlot = slot;
        }

        public bool CanSummon(BattleFieldManager field)
        {
            if (field == null) return false;
            return field.IsPlayerSlotFree(preferredSlot);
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
            if (!CanSummon(field))
            {
                // Slot occupied; will not summon
                return;
            }

            field.SpawnPlayerMinion(minionData, preferredSlot);
        }
    }
}
