using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Progression.Inventory;

namespace EndlessBattle.Progression.Waves
{
    public struct DraftedEquipmentEntry
    {
        public EquipmentDataSO Data;
        public ElementalType EffectiveElement;
        public IReadOnlyList<ElementalType> EffectiveElements;
    }

    /// <summary>
    /// Auto-drafts randomized weapons/armor + random elements from the active Round/Wave pool
    /// for Normal monsters up to their MaxWeightCapacity & MaxEquipmentSlots.
    /// Boss, MiniBoss, and Summon enemies bypass this rule completely.
    /// </summary>
    public static class EnemyLoadoutDrafter
    {
        public static List<DraftedEquipmentEntry> DraftLoadout(
            MonsterDataSO monsterData,
            IReadOnlyList<EquipmentDataSO> pool,
            SlotTier monsterTier,
            Func<ElementalType> elementRoller = null,
            Func<int, int> rangeRoller = null,
            int bonusWeight = 0,
            int bonusSlots = 0)
        {
            var drafted = new List<DraftedEquipmentEntry>();
            if (monsterData == null || monsterData.EffectiveRole != MonsterRole.Normal)
            {
                return drafted;
            }
            if (pool == null || pool.Count == 0)
            {
                return drafted;
            }

            int maxWeight = Mathf.Max(1, monsterData.MaxWeightCapacity + Mathf.Max(0, bonusWeight));
            int maxSlots = Mathf.Max(1, monsterData.MaxEquipmentSlots + Mathf.Max(0, bonusSlots));

            var eligible = new List<EquipmentDataSO>(pool.Count);
            for (int i = 0; i < pool.Count; i++)
            {
                var eq = pool[i];
                if (IsEligibleForMonster(eq, monsterTier, maxWeight))
                {
                    eligible.Add(eq);
                }
            }

            if (eligible.Count == 0)
            {
                return drafted;
            }

            Func<ElementalType> rollElem = elementRoller ?? EquipmentGenerator.RollRandomElement;
            Func<int, int> rollIndex = rangeRoller ?? (count => UnityEngine.Random.Range(0, count));

            int currentWeight = 0;
            var fitting = new List<EquipmentDataSO>(eligible.Count);

            // Safety cap at maxSlots so even weight=0 edge cases never spin
            for (int slot = 0; slot < maxSlots && currentWeight < maxWeight; slot++)
            {
                int remaining = maxWeight - currentWeight;
                fitting.Clear();
                for (int i = 0; i < eligible.Count; i++)
                {
                    if (eligible[i].Weight <= remaining)
                    {
                        fitting.Add(eligible[i]);
                    }
                }

                if (fitting.Count == 0) break;

                int chosenIdx = Mathf.Clamp(rollIndex(fitting.Count), 0, fitting.Count - 1);
                var chosen = fitting[chosenIdx];

                ElementalType primaryElem = chosen.RandomizeElementOnDrop
                    ? rollElem()
                    : chosen.ElementalType;

                var elemList = new List<ElementalType>(2);
                if (primaryElem != ElementalType.None) elemList.Add(primaryElem);
                var baseElems = chosen.GetBaseElements();
                for (int i = 0; i < baseElems.Count; i++)
                {
                    if (baseElems[i] != ElementalType.None && !elemList.Contains(baseElems[i]) &&
                        (primaryElem == ElementalType.None || !chosen.RandomizeElementOnDrop || i > 0))
                    {
                        elemList.Add(baseElems[i]);
                    }
                }

                drafted.Add(new DraftedEquipmentEntry
                {
                    Data = chosen,
                    EffectiveElement = primaryElem,
                    EffectiveElements = elemList
                });

                currentWeight += chosen.Weight;
            }

            return drafted;
        }

        public static bool IsEligibleForMonster(EquipmentDataSO eq, SlotTier monsterTier, int maxWeightBudget)
        {
            if (eq == null) return false;
            if (eq.OwnerScope != EquipmentOwnerScope.Shared) return false;
            if (eq.Weight > maxWeightBudget) return false;

            // High / SuperHigh monsters should only draft Ranged / Special / Defense / Accessory (not Ground-bound Melee)
            if (eq.Category == EquipmentCategory.Melee && monsterTier != SlotTier.Ground)
            {
                return false;
            }

            return true;
        }
    }
}
