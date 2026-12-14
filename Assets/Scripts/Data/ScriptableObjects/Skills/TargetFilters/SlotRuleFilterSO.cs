using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters
{
    public enum SlotSelectionMode
    {
        AllInTier,
        Frontmost,
        FrontmostWithSplash,
        Random,
        FrontmostAndBehind,
        FrontmostAndDirectlyAbove
    }

    public enum EmptyTierBehavior
    {
        WaitInQueue,
        FallbackNextTier
    }

    /// <summary>
    /// General Data-Driven Target Rule Filter (0 C# code per new weapon!).
    /// Supports ordered tier priorities (e.g. Ground -> High -> SuperHigh),
    /// Wait-for-condition vs Fallback-to-next-tier, and First-Hit + Splash Radius.
    /// Automatically deduplicates multi-slot bosses.
    /// </summary>
    [CreateAssetMenu(fileName = "SlotRuleFilter", menuName = "EndlessBattle/Skills/Filters/SlotRuleFilter")]
    public class SlotRuleFilterSO : TargetFilterSO
    {
        [Header("Tier Priority & Fallback")]
        [SerializeField] private List<SlotTier> tierPriorityOrder = new List<SlotTier> { SlotTier.Ground, SlotTier.High, SlotTier.SuperHigh };
        [SerializeField] private EmptyTierBehavior whenPrimaryTierEmpty = EmptyTierBehavior.FallbackNextTier;
        [SerializeField] private bool combineAllListedTiers = false;

        [Header("Selection Inside Active Tier")]
        [SerializeField] private SlotSelectionMode selectionMode = SlotSelectionMode.AllInTier;
        [SerializeField] private int randomCount = 1;
        [SerializeField] private int splashSlotRadius = 1;
        [SerializeField] private bool splashHitsAdjacentTiers = false;

        public EmptyTierBehavior WhenPrimaryTierEmpty => whenPrimaryTierEmpty;

        public void Configure(
            List<SlotTier> priority,
            EmptyTierBehavior emptyBehavior,
            SlotSelectionMode mode,
            bool combineTiers = false,
            int splashRadius = 1,
            bool splashAdjacentTiers = false)
        {
            tierPriorityOrder = priority != null && priority.Count > 0 ? priority : new List<SlotTier> { SlotTier.Ground };
            whenPrimaryTierEmpty = emptyBehavior;
            selectionMode = mode;
            combineAllListedTiers = combineTiers;
            splashSlotRadius = Mathf.Max(0, splashRadius);
            splashHitsAdjacentTiers = splashAdjacentTiers;
        }

        public override List<CombatEntity> FilterTargets(CombatEntity caster, BattleFieldManager field)
        {
            var result = new List<CombatEntity>();
            if (field == null || tierPriorityOrder == null || tierPriorityOrder.Count == 0) return result;

            var allCandidates = caster != null && caster.IsPlayerSide
                ? field.GetAllLivingEnemies()
                : field.GetAllLivingPlayerEntities();

            if (allCandidates == null || allCandidates.Count == 0) return result;

            // 1. Collect candidates according to tier priority / combine / wait-vs-fallback
            var tierPool = new List<CombatEntity>();
            if (combineAllListedTiers)
            {
                for (int i = 0; i < allCandidates.Count; i++)
                {
                    var e = allCandidates[i];
                    if (e != null && e.IsAlive)
                    {
                        for (int tIdx = 0; tIdx < tierPriorityOrder.Count; tIdx++)
                        {
                            if (e.OccupiesTier(tierPriorityOrder[tIdx]))
                            {
                                tierPool.Add(e);
                                break;
                            }
                        }
                    }
                }
            }
            else
            {
                int maxTiersToCheck = whenPrimaryTierEmpty == EmptyTierBehavior.WaitInQueue ? 1 : tierPriorityOrder.Count;
                for (int t = 0; t < maxTiersToCheck; t++)
                {
                    SlotTier targetTier = tierPriorityOrder[t];
                    for (int i = 0; i < allCandidates.Count; i++)
                    {
                        var e = allCandidates[i];
                        if (e != null && e.IsAlive && e.OccupiesTier(targetTier))
                        {
                            tierPool.Add(e);
                        }
                    }
                    if (tierPool.Count > 0) break; // Found valid targets in highest-priority available tier
                }
            }

            if (tierPool.Count == 0) return result;

            // Sort front-to-back relative to caster (smallest X for Hero, largest X for Enemy)
            bool fromLeft = caster == null || caster.IsPlayerSide;
            tierPool.Sort((a, b) => fromLeft
                ? a.transform.position.x.CompareTo(b.transform.position.x)
                : b.transform.position.x.CompareTo(a.transform.position.x));

            // 2. Apply selection mode
            switch (selectionMode)
            {
                case SlotSelectionMode.AllInTier:
                    result.AddRange(tierPool);
                    break;

                case SlotSelectionMode.Frontmost:
                    result.Add(tierPool[0]);
                    break;

                case SlotSelectionMode.FrontmostWithSplash:
                {
                    var primary = tierPool[0];
                    result.Add(primary);
                    if (splashSlotRadius > 0)
                    {
                        float maxDist = splashSlotRadius * 1.15f;
                        var splashPool = splashHitsAdjacentTiers ? allCandidates : tierPool;
                        for (int i = 0; i < splashPool.Count; i++)
                        {
                            var other = splashPool[i];
                            if (other == null || !other.IsAlive || other == primary || result.Contains(other)) continue;
                            float dx = Mathf.Abs(other.transform.position.x - primary.transform.position.x);
                            float dy = Mathf.Abs(other.transform.position.y - primary.transform.position.y);
                            if (dx <= maxDist && (splashHitsAdjacentTiers ? dy <= 3.0f : dy <= 0.6f))
                            {
                                result.Add(other);
                            }
                        }
                    }
                    break;
                }

                case SlotSelectionMode.FrontmostAndBehind:
                {
                    var primary = tierPool[0];
                    result.Add(primary);
                    int behindSlot = primary.SlotIndex + 1;
                    for (int i = 1; i < tierPool.Count; i++)
                    {
                        var other = tierPool[i];
                        if (other != null && other.IsAlive && other.SlotIndex == behindSlot && !result.Contains(other))
                        {
                            result.Add(other);
                            break;
                        }
                    }
                    break;
                }

                case SlotSelectionMode.FrontmostAndDirectlyAbove:
                {
                    var primary = tierPool[0];
                    result.Add(primary);
                    int aboveSlot = primary.SlotIndex + 4;
                    for (int i = 0; i < allCandidates.Count; i++)
                    {
                        var other = allCandidates[i];
                        if (other != null && other.IsAlive && other != primary && other.OccupiesTier(SlotTier.High) && other.SlotIndex == aboveSlot && !result.Contains(other))
                        {
                            result.Add(other);
                            break;
                        }
                    }
                    break;
                }

                case SlotSelectionMode.Random:
                {
                    int take = Mathf.Clamp(randomCount, 1, tierPool.Count);
                    var copy = new List<CombatEntity>(tierPool);
                    for (int i = 0; i < take; i++)
                    {
                        int idx = Random.Range(0, copy.Count);
                        result.Add(copy[idx]);
                        copy.RemoveAt(idx);
                    }
                    break;
                }
            }

            return result;
        }
    }
}
