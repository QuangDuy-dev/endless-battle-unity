using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Skills;

namespace EndlessBattle.Combat.Entities
{
    public struct EquippedSkillEntry
    {
        public SkillDefinitionSO Skill;
        public EquipmentDataSO SourceEquipment;
        public ElementalType EffectiveElement;
        public IReadOnlyList<ElementalType> EffectiveElements;
        public string SourceItemInstanceId;
        public Sprite SourceItemIcon;
        public int ItemLevel;
        public int ChainIndex;
    }

    public class EquipmentLoadout : MonoBehaviour
    {
        public struct EquippedItemInfo
        {
            public EquipmentDataSO Data;
            public ElementalType EffectiveElement;
            public IReadOnlyList<ElementalType> EffectiveElements;
            public string InstanceId;
            public int ItemLevel;
        }

        private struct EquippedRecord
        {
            public EquipmentDataSO Data;
            public ElementalType EffectiveElement;
            public List<ElementalType> EffectiveElements;
            public string InstanceId;
            public int ItemLevel;
        }

        [SerializeField] private int maxWeightCapacity = 10;
        [SerializeField] private int maxEquipmentSlots = CharacterStats.BaseMaxEquipmentSlots;
        private readonly List<EquipmentDataSO> equippedItems = new List<EquipmentDataSO>();
        private readonly List<EquippedRecord> equippedRecords = new List<EquippedRecord>();

        public int MaxWeightCapacity
        {
            get => maxWeightCapacity;
            set => maxWeightCapacity = Mathf.Max(1, value);
        }

        public int MaxEquipmentSlots
        {
            get => maxEquipmentSlots;
            set => maxEquipmentSlots = Mathf.Clamp(value, CharacterStats.MinMaxEquipmentSlots, CharacterStats.MaxMaxEquipmentSlots);
        }

        public int CurrentWeight
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < equippedItems.Count; i++)
                {
                    sum += equippedItems[i] != null ? equippedItems[i].Weight : 0;
                }
                return sum;
            }
        }

        public IReadOnlyList<EquipmentDataSO> EquippedItems => equippedItems;

        public event Action OnLoadoutChanged;

        public bool CanEquip(EquipmentDataSO item)
        {
            if (item == null) return false;
            if (equippedItems.Count >= MaxEquipmentSlots) return false;
            return CurrentWeight + item.Weight <= MaxWeightCapacity;
        }

        public bool Equip(EquipmentDataSO item)
        {
            return Equip(item, item != null ? item.ElementalType : ElementalType.None, null);
        }

        public bool Equip(
            EquipmentDataSO item,
            ElementalType effectiveElement,
            string instanceId,
            int itemLevel = 1,
            IReadOnlyList<ElementalType> effectiveElements = null)
        {
            if (!CanEquip(item)) return false;

            ElementalType resolvedElem = effectiveElement != ElementalType.None ? effectiveElement : item.ElementalType;
            var elemList = new List<ElementalType>(2);
            if (resolvedElem != ElementalType.None) elemList.Add(resolvedElem);
            if (effectiveElements != null)
            {
                for (int i = 0; i < effectiveElements.Count; i++)
                {
                    if (effectiveElements[i] != ElementalType.None && !elemList.Contains(effectiveElements[i]))
                    {
                        elemList.Add(effectiveElements[i]);
                    }
                }
            }
            var baseElems = item.GetBaseElements();
            for (int i = 0; i < baseElems.Count; i++)
            {
                if (baseElems[i] != ElementalType.None && !elemList.Contains(baseElems[i]) &&
                    (resolvedElem == ElementalType.None || !item.RandomizeElementOnDrop || i > 0))
                {
                    elemList.Add(baseElems[i]);
                }
            }

            equippedItems.Add(item);
            equippedRecords.Add(new EquippedRecord
            {
                Data = item,
                EffectiveElement = resolvedElem,
                EffectiveElements = elemList,
                InstanceId = instanceId,
                ItemLevel = Mathf.Max(1, itemLevel)
            });
            OnLoadoutChanged?.Invoke();
            return true;
        }

        public bool Unequip(EquipmentDataSO item)
        {
            return Unequip(item, null);
        }

        public bool Unequip(EquipmentDataSO item, string instanceId)
        {
            if (item == null) return false;
            int idx = -1;
            if (!string.IsNullOrEmpty(instanceId))
            {
                for (int i = 0; i < equippedRecords.Count; i++)
                {
                    if (equippedRecords[i].InstanceId == instanceId)
                    {
                        idx = i;
                        break;
                    }
                }
            }
            if (idx < 0)
            {
                idx = equippedItems.IndexOf(item);
            }
            if (idx < 0) return false;

            equippedItems.RemoveAt(idx);
            if (idx < equippedRecords.Count) equippedRecords.RemoveAt(idx);
            OnLoadoutChanged?.Invoke();
            return true;
        }

        public bool HasDefensiveElement(ElementalType element)
        {
            if (element == ElementalType.None) return false;
            for (int i = 0; i < equippedRecords.Count; i++)
            {
                var rec = equippedRecords[i];
                if (rec.Data != null && rec.Data.Category == EquipmentCategory.Defense)
                {
                    if (rec.EffectiveElement == element) return true;
                    if (rec.EffectiveElements != null)
                    {
                        for (int j = 0; j < rec.EffectiveElements.Count; j++)
                        {
                            if (rec.EffectiveElements[j] == element) return true;
                        }
                    }
                }
            }
            return false;
        }

        public List<EquippedItemInfo> GetEquippedItemInfos()
        {
            var infos = new List<EquippedItemInfo>(equippedRecords.Count);
            for (int i = 0; i < equippedRecords.Count; i++)
            {
                var rec = equippedRecords[i];
                infos.Add(new EquippedItemInfo
                {
                    Data = rec.Data,
                    EffectiveElement = rec.EffectiveElement,
                    EffectiveElements = rec.EffectiveElements,
                    InstanceId = rec.InstanceId,
                    ItemLevel = rec.ItemLevel
                });
            }
            return infos;
        }

        public List<SkillDefinitionSO> GetGrantedSkills()
        {
            var skills = new List<SkillDefinitionSO>();
            for (int i = 0; i < equippedItems.Count; i++)
            {
                if (equippedItems[i] != null && equippedItems[i].GrantedSkill != null)
                {
                    skills.Add(equippedItems[i].GrantedSkill);
                }
            }
            return skills;
        }

        public List<EquippedSkillEntry> GetGrantedSkillEntries()
        {
            var entries = new List<EquippedSkillEntry>(equippedRecords.Count);
            for (int i = 0; i < equippedRecords.Count; i++)
            {
                var rec = equippedRecords[i];
                if (rec.Data != null && rec.Data.GrantedSkill != null)
                {
                    entries.Add(new EquippedSkillEntry
                    {
                        Skill = rec.Data.GrantedSkill,
                        SourceEquipment = rec.Data,
                        EffectiveElement = rec.EffectiveElement,
                        EffectiveElements = rec.EffectiveElements,
                        SourceItemInstanceId = rec.InstanceId,
                        SourceItemIcon = rec.Data.Icon,
                        ItemLevel = rec.ItemLevel,
                        ChainIndex = i
                    });
                }
            }
            return entries;
        }

        public void Clear()
        {
            equippedItems.Clear();
            equippedRecords.Clear();
            OnLoadoutChanged?.Invoke();
        }
    }
}
