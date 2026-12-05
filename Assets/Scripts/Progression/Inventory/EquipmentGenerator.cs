using UnityEngine;
using EndlessBattle.Data.ScriptableObjects.Equipment;

namespace EndlessBattle.Progression.Inventory
{
    public static class EquipmentGenerator
    {
        public static InventoryItem Generate(EquipmentDataSO data, int level = 1, int subStatCount = 1)
        {
            if (data == null) return null;

            int clampedLevel = Mathf.Clamp(level, 1, 90);
            var item = new InventoryItem(data, clampedLevel);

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
