using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Skills;

namespace EndlessBattle.Data.ScriptableObjects.Equipment
{
    /// <summary>
    /// Reusable WeaponPassiveSO that fires any ImpactActionSO list on the configured trigger
    /// (OnHit, OnCrit, OnKill, EveryNthCast, OnCastStart, OnDamaged, ChainSynergy).
    /// Zero per-weapon C# classes required!
    /// </summary>
    [CreateAssetMenu(fileName = "ExecuteImpactsPassive", menuName = "EndlessBattle/Equipment/Passives/ExecuteImpacts")]
    public class ExecuteImpactsPassiveSO : WeaponPassiveSO
    {
        [Header("Synergy Filters (Optional for ChainSynergy)")]
        [SerializeField] private bool requireAdjacentElementMatch = false;
        [SerializeField] private EquipmentCategory requiredAdjacentCategory = EquipmentCategory.Melee;
        [SerializeField] private bool filterAdjacentCategory = false;

        [Header("Execution")]
        [SerializeField] [Range(0f, 100f)] private float triggerChancePercent = 100f;
        [SerializeField] private bool targetCasterInstead = false;
        [SerializeField] private List<ImpactActionSO> impacts = new List<ImpactActionSO>();

        public void Configure(
            string id,
            string displayName,
            string desc,
            PassiveTriggerType triggerType,
            List<ImpactActionSO> impactList,
            float chancePercent = 100f,
            int everyNCasts = 3,
            bool toCaster = false,
            bool matchAdjacentElem = false)
        {
            ConfigureBase(id, displayName, desc, triggerType, everyNCasts);
            impacts = impactList ?? new List<ImpactActionSO>();
            triggerChancePercent = Mathf.Clamp(chancePercent, 0f, 100f);
            targetCasterInstead = toCaster;
            requireAdjacentElementMatch = matchAdjacentElem;
        }

        public override bool ShouldTrigger(SkillExecutionContext ctx, EquipmentDataSO sourceItem, int itemLevel, int chainIndex)
        {
            if (!base.ShouldTrigger(ctx, sourceItem, itemLevel, chainIndex)) return false;

            if (Trigger == PassiveTriggerType.ChainSynergy && ctx.Caster != null && ctx.Caster.Loadout != null)
            {
                if (!HasMatchingAdjacentSlot(ctx.Caster.Loadout, chainIndex, ctx.EffectiveElements))
                {
                    return false;
                }
            }

            if (triggerChancePercent < 100f && Random.Range(0f, 100f) > triggerChancePercent)
            {
                return false;
            }

            return true;
        }

        public override void ExecutePassive(SkillExecutionContext ctx, EquipmentDataSO sourceItem, int itemLevel, int chainIndex)
        {
            if (ctx == null || impacts == null || impacts.Count == 0) return;

            CombatEntity target = targetCasterInstead ? ctx.Caster : ctx.Target;
            if (target == null) return;

            var passiveCtx = new SkillExecutionContext
            {
                Caster = ctx.Caster,
                Target = target,
                Skill = ctx.Skill,
                SkillInstance = ctx.SkillInstance,
                SourceEquipment = sourceItem,
                EffectiveElements = ctx.EffectiveElements,
                PrimaryElement = ctx.PrimaryElement,
                SourceItemLevel = itemLevel,
                ChainIndex = chainIndex,
                CastNumber = ctx.CastNumber,
                HitIndex = ctx.HitIndex,
                TotalHits = ctx.TotalHits,
                ActiveTargetCount = ctx.ActiveTargetCount,
                HasCrit = ctx.HasCrit,
                Report = ctx.Report,
                LastDamage = ctx.LastDamage
            };

            for (int i = 0; i < impacts.Count; i++)
            {
                if (impacts[i] != null)
                {
                    impacts[i].ExecuteImpact(passiveCtx);
                }
            }
        }

        private bool HasMatchingAdjacentSlot(EquipmentLoadout loadout, int chainIndex, System.Collections.Generic.IReadOnlyList<ElementalType> myElements)
        {
            if (loadout == null || chainIndex < 0) return false;
            var entries = loadout.GetGrantedSkillEntries();
            int[] neighbors = { chainIndex - 1, chainIndex + 1 };

            for (int n = 0; n < neighbors.Length; n++)
            {
                int idx = neighbors[n];
                if (idx < 0 || idx >= entries.Count) continue;

                var neighbor = entries[idx];
                if (filterAdjacentCategory && neighbor.Skill != null && neighbor.Skill.Category != requiredAdjacentCategory)
                {
                    continue;
                }

                if (!requireAdjacentElementMatch) return true;

                if (SharesElement(myElements, neighbor.EffectiveElements, neighbor.EffectiveElement))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool SharesElement(
            IReadOnlyList<ElementalType> aList,
            IReadOnlyList<ElementalType> bList,
            ElementalType bPrimary)
        {
            if (aList == null) return false;
            for (int i = 0; i < aList.Count; i++)
            {
                var a = aList[i];
                if (a == ElementalType.None) continue;
                if (a == bPrimary) return true;
                if (bList != null)
                {
                    for (int j = 0; j < bList.Count; j++)
                    {
                        if (bList[j] == a) return true;
                    }
                }
            }
            return false;
        }
    }
}
