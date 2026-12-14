using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;

namespace EndlessBattle.Progression.Inventory
{
    public static class EquipmentGenerator
    {
        private static readonly ElementalType[] RollableElements =
        {
            ElementalType.Fire,
            ElementalType.Water,
            ElementalType.Earth,
            ElementalType.Lightning,
            ElementalType.Nature
        };

        public static ElementalType RollRandomElement()
        {
            return RollableElements[Random.Range(0, RollableElements.Length)];
        }

        public static InventoryItem Generate(EquipmentDataSO data, int level = 1, int subStatCount = 1, ElementalType forcedElement = ElementalType.None)
        {
            if (data == null) return null;

            int clampedLevel = Mathf.Clamp(level, 1, 90);
            ElementalType element = forcedElement != ElementalType.None
                ? forcedElement
                : (data.RandomizeElementOnDrop ? RollRandomElement() : data.ElementalType);

            var extraElems = data.AdditionalElements != null
                ? new System.Collections.Generic.List<ElementalType>(data.AdditionalElements)
                : null;
            var item = new InventoryItem(data, clampedLevel, element, extraElems);

            var rollTable = data.SubStatRollTable;
            if (rollTable == null)
            {
                rollTable = ScriptableObject.CreateInstance<SubStatRollTableSO>();
            }

            for (int i = 0; i < subStatCount; i++)
            {
                var roll = rollTable.RollRandomSubStat(clampedLevel);
                item.SubStats.Add(roll);
            }

            return item;
        }
    }
}
