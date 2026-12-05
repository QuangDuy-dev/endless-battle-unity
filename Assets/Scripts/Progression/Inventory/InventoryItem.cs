using System;
using System.Collections.Generic;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.Save;
using EndlessBattle.Data.ScriptableObjects.Equipment;

namespace EndlessBattle.Progression.Inventory
{
    [Serializable]
    public class InventoryItem
    {
        public string InstanceId;
        public EquipmentDataSO Data;
        public int Level;
        public float PrimaryStatValue;
        public List<SubStatRoll> SubStats = new List<SubStatRoll>();

        public InventoryItem()
        {
            InstanceId = Guid.NewGuid().ToString("N");
            Level = 1;
        }

        public InventoryItem(EquipmentDataSO data, int level = 1)
        {
            InstanceId = Guid.NewGuid().ToString("N");
            Data = data;
            Level = Math.Max(1, level);
            PrimaryStatValue = data != null && data.PrimaryStat != null
                ? data.PrimaryStat.CalculateValue(Level)
                : 0f;
            SubStats = new List<SubStatRoll>();
        }

        public void RecalculateStats()
        {
            if (Data != null && Data.PrimaryStat != null)
            {
                PrimaryStatValue = Data.PrimaryStat.CalculateValue(Level);
            }
        }

        public InventoryItemDTO ToDTO()
        {
            var dto = new InventoryItemDTO
            {
                InstanceId = InstanceId,
                EquipmentId = Data != null ? Data.EquipmentId : "",
                Level = Level,
                Category = Data != null ? (int)Data.Category : 0,
                ElementalType = Data != null ? (int)Data.ElementalType : 0,
                Weight = Data != null ? Data.Weight : 1,
                PrimaryStatValue = PrimaryStatValue,
                SubStats = new List<SubStatDTO>()
            };

            for (int i = 0; i < SubStats.Count; i++)
            {
                dto.SubStats.Add(new SubStatDTO((int)SubStats[i].StatType, SubStats[i].Value));
            }

            return dto;
        }

        public static InventoryItem FromDTO(InventoryItemDTO dto, EquipmentDataSO data)
        {
            if (dto == null) return null;

            var item = new InventoryItem
            {
                InstanceId = dto.InstanceId,
                Data = data,
                Level = dto.Level,
                PrimaryStatValue = dto.PrimaryStatValue,
                SubStats = new List<SubStatRoll>()
            };

            if (dto.SubStats != null)
            {
                for (int i = 0; i < dto.SubStats.Count; i++)
                {
                    item.SubStats.Add(new SubStatRoll((StatType)dto.SubStats[i].StatType, dto.SubStats[i].Value));
                }
            }

            return item;
        }
    }
}
