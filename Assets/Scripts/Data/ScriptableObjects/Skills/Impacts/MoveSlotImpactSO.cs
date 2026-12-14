using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Impacts
{
    public enum SlotMoveMode
    {
        RandomFreeSlot = 0,
        JumpToTier = 1,
        SwapWithFrontmostAlly = 2,
        SwapWithBackmostAlly = 3,
        SpecificSlotIndex = 4
    }

    /// <summary>
    /// General position-swapping / tier-shifting ImpactActionSO for Bosses, MiniBosses,
    /// Assassin units, or special relocation skills. Works symmetrically for Hero & Enemies
    /// (supports multi-slot units cleanly via BattleFieldManager).
    /// </summary>
    [CreateAssetMenu(fileName = "MoveSlotImpact", menuName = "EndlessBattle/Skills/Impacts/MoveSlotImpact")]
    public class MoveSlotImpactSO : ImpactActionSO
    {
        [SerializeField] private SlotMoveMode moveMode = SlotMoveMode.SwapWithBackmostAlly;
        [SerializeField] private bool moveCaster = true;
        [SerializeField] private bool allowSwapWithAlly = true;
        [SerializeField] private bool restrictToTier = false;
        [SerializeField] private SlotTier targetTier = SlotTier.High;
        [SerializeField] private int specificSlotIndex = 0;
        [SerializeField] private float glideDuration = 0.25f;

        public void Configure(
            SlotMoveMode mode,
            bool onCaster = true,
            bool allowSwap = true,
            bool filterTier = false,
            SlotTier tier = SlotTier.High,
            int explicitSlot = 0,
            float glideSec = 0.25f)
        {
            moveMode = mode;
            moveCaster = onCaster;
            allowSwapWithAlly = allowSwap;
            restrictToTier = filterTier;
            targetTier = tier;
            specificSlotIndex = explicitSlot;
            glideDuration = Mathf.Max(0f, glideSec);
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
            CombatEntity actor = moveCaster ? caster : target;
            if (actor == null || !actor.IsAlive || actor.BattleField == null) return;

            var field = actor.BattleField;
            if (actor.IsPlayerSide)
            {
                MovePlayerActor(actor, field);
            }
            else
            {
                MoveEnemyActor(actor, field);
            }
        }

        private void MovePlayerActor(CombatEntity actor, BattleFieldManager field)
        {
            if (moveMode == SlotMoveMode.SpecificSlotIndex)
            {
                if (specificSlotIndex >= 0 && specificSlotIndex <= 2)
                {
                    field.TryMoveOrSwapPlayerEntity(actor, (PlayerSlotType)specificSlotIndex, allowSwapWithAlly, glideDuration);
                }
                return;
            }

            if (moveMode == SlotMoveMode.SwapWithFrontmostAlly)
            {
                field.TryMoveOrSwapPlayerEntity(actor, PlayerSlotType.P_Front, allowSwapWithAlly, glideDuration);
                return;
            }

            if (moveMode == SlotMoveMode.SwapWithBackmostAlly)
            {
                field.TryMoveOrSwapPlayerEntity(actor, PlayerSlotType.P_Back, allowSwapWithAlly, glideDuration);
                return;
            }

            var free = new List<PlayerSlotType>(3);
            foreach (var kvp in field.PlayerSlots)
            {
                if (!kvp.Value.IsOccupied && kvp.Value.Occupant != actor)
                {
                    free.Add(kvp.Key);
                }
            }
            if (free.Count > 0)
            {
                field.TryMoveOrSwapPlayerEntity(actor, free[Random.Range(0, free.Count)], allowSwapWithAlly, glideDuration);
            }
        }

        private void MoveEnemyActor(CombatEntity actor, BattleFieldManager field)
        {
            Vector2Int dims = actor.MonsterData != null
                ? actor.MonsterData.GetFootprintDimensions()
                : BattleFieldManager.GetGridDimensions(actor.BodySize, Vector2Int.zero);

            switch (moveMode)
            {
                case SlotMoveMode.SpecificSlotIndex:
                    field.TryMoveOrSwapEnemyEntity(actor, specificSlotIndex, allowSwapWithAlly, glideDuration);
                    break;

                case SlotMoveMode.JumpToTier:
                case SlotMoveMode.RandomFreeSlot:
                {
                    var valid = new List<int>(10);
                    for (int i = 0; i < field.EnemySlots.Count; i++)
                    {
                        if (i == actor.SlotIndex) continue;
                        if ((moveMode == SlotMoveMode.JumpToTier || restrictToTier) && field.EnemySlots[i].Tier != targetTier) continue;
                        if (field.CanSpawnEnemy(i, dims, actor)) valid.Add(i);
                    }
                    if (valid.Count > 0)
                    {
                        field.TryMoveOrSwapEnemyEntity(actor, valid[Random.Range(0, valid.Count)], allowSwapWithAlly, glideDuration);
                    }
                    break;
                }

                case SlotMoveMode.SwapWithFrontmostAlly:
                case SlotMoveMode.SwapWithBackmostAlly:
                {
                    var allies = field.GetAllLivingEnemies();
                    if (allies.Count <= 1) return;

                    allies.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
                    CombatEntity partner = moveMode == SlotMoveMode.SwapWithFrontmostAlly
                        ? allies[0]
                        : allies[allies.Count - 1];
                    if (partner != null && partner != actor)
                    {
                        field.TryMoveOrSwapEnemyEntity(actor, partner.SlotIndex, true, glideDuration);
                    }
                    break;
                }
            }
        }
    }
}
