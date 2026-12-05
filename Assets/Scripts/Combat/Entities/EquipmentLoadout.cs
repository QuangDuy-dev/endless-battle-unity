using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Skills;

namespace EndlessBattle.Combat.Entities
{
    public class EquipmentLoadout : MonoBehaviour
    {
        [SerializeField] private int maxWeightCapacity = 10;
        [SerializeField] private int maxEquipmentSlots = CharacterStats.BaseMaxEquipmentSlots;
        private readonly List<EquipmentDataSO> equippedItems = new List<EquipmentDataSO>();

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
            if (!CanEquip(item)) return false;

            equippedItems.Add(item);
            OnLoadoutChanged?.Invoke();
            return true;
        }

        public bool Unequip(EquipmentDataSO item)
        {
            if (item == null) return false;
            bool removed = equippedItems.Remove(item);
            if (removed)
            {
                OnLoadoutChanged?.Invoke();
            }
            return removed;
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

        public void Clear()
        {
            equippedItems.Clear();
            OnLoadoutChanged?.Invoke();
        }
    }
}
