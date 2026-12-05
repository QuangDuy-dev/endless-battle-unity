using System;
using UnityEngine;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.Equipment
{
    [Serializable]
    public class PrimaryStatDefinition
    {
        [SerializeField] private StatType statType = StatType.PhysicalAttack;
        [SerializeField] private float baseValue = 15f;
        [SerializeField] private float growthPerLevel = 3f;

        public StatType StatType => statType;
        public float BaseValue => baseValue;
        public float GrowthPerLevel => growthPerLevel;

        public PrimaryStatDefinition() { }

        public PrimaryStatDefinition(StatType type, float baseVal, float growth)
        {
            statType = type;
            baseValue = baseVal;
            growthPerLevel = growth;
        }

        public float CalculateValue(int level)
        {
            int lvl = Mathf.Clamp(level, 1, 90);
            return baseValue + growthPerLevel * (lvl - 1);
        }
    }
}
