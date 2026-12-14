using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.Save;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Inventory;

namespace EndlessBattle.Progression.Inventory
{
    [Serializable]
    public class InventoryItem
    {
        public string InstanceId;
        public InventoryItemKind Kind = InventoryItemKind.Equipment;
        public EquipmentDataSO Data;
        public RewardChestSO ChestData;
        public DungeonKeySO KeyData;
        public int Quantity = 1;
        public int Level;
        public ElementalType RolledElement;
        public List<ElementalType> RolledElements = new List<ElementalType>();
        public float PrimaryStatValue;
        public List<SubStatRoll> SubStats = new List<SubStatRoll>();

        public string DisplayName =>
            Kind == InventoryItemKind.RewardChest && ChestData != null ? ChestData.ChestName :
            Kind == InventoryItemKind.DungeonKey && KeyData != null ? KeyData.KeyName :
            (Data != null ? Data.EquipmentName : "Item");

        public Sprite DisplayIcon =>
            Kind == InventoryItemKind.RewardChest && ChestData != null ? ChestData.Icon :
            Kind == InventoryItemKind.DungeonKey && KeyData != null ? KeyData.Icon :
            (Data != null ? Data.Icon : null);

        public string GetAssetId()
        {
            if (Kind == InventoryItemKind.RewardChest && ChestData != null) return ChestData.ChestId;
            if (Kind == InventoryItemKind.DungeonKey && KeyData != null) return KeyData.KeyId;
            return Data != null ? Data.EquipmentId : "";
        }

        public ElementalType EffectiveElement =>
            RolledElement != ElementalType.None
                ? RolledElement
                : (RolledElements != null && RolledElements.Count > 0 && RolledElements[0] != ElementalType.None
                    ? RolledElements[0]
                    : (Data != null ? Data.ElementalType : ElementalType.None));

        public List<ElementalType> EffectiveElements
        {
            get
            {
                var list = new List<ElementalType>(2);
                if (RolledElement != ElementalType.None) list.Add(RolledElement);
                if (RolledElements != null)
                {
                    for (int i = 0; i < RolledElements.Count; i++)
                    {
                        if (RolledElements[i] != ElementalType.None && !list.Contains(RolledElements[i]))
                        {
                            list.Add(RolledElements[i]);
                        }
                    }
                }
                if (Data != null)
                {
                    var baseElems = Data.GetBaseElements();
                    for (int i = 0; i < baseElems.Count; i++)
                    {
                        if (baseElems[i] != ElementalType.None && !list.Contains(baseElems[i]) &&
                            (RolledElement == ElementalType.None || !Data.RandomizeElementOnDrop || i > 0))
                        {
                            list.Add(baseElems[i]);
                        }
                    }
                }
                return list;
            }
        }

        public InventoryItem()
        {
            InstanceId = Guid.NewGuid().ToString("N");
            Level = 1;
        }

        public InventoryItem(EquipmentDataSO data, int level = 1, ElementalType rolledElement = ElementalType.None, List<ElementalType> additionalRolled = null)
        {
            InstanceId = Guid.NewGuid().ToString("N");
            Data = data;
            Level = Math.Max(1, level);
            RolledElement = rolledElement != ElementalType.None
                ? rolledElement
                : (data != null ? data.ElementalType : ElementalType.None);
            RolledElements = new List<ElementalType>();
            if (RolledElement != ElementalType.None) RolledElements.Add(RolledElement);
            if (additionalRolled != null)
            {
                for (int i = 0; i < additionalRolled.Count; i++)
                {
                    if (additionalRolled[i] != ElementalType.None && !RolledElements.Contains(additionalRolled[i]))
                    {
                        RolledElements.Add(additionalRolled[i]);
                    }
                }
            }
            PrimaryStatValue = data != null && data.PrimaryStat != null
                ? data.PrimaryStat.CalculateValue(Level)
                : 0f;
            SubStats = new List<SubStatRoll>();
        }

        public InventoryItem(RewardChestSO chestData)
        {
            InstanceId = Guid.NewGuid().ToString("N");
            Kind = InventoryItemKind.RewardChest;
            ChestData = chestData;
            Quantity = 1;
            Level = 1;
        }

        public InventoryItem(DungeonKeySO keyData, int quantity = 1)
        {
            InstanceId = Guid.NewGuid().ToString("N");
            Kind = InventoryItemKind.DungeonKey;
            KeyData = keyData;
            Quantity = Math.Max(1, quantity);
            Level = 1;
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
            var effectiveList = EffectiveElements;
            var dto = new InventoryItemDTO
            {
                InstanceId = InstanceId,
                EquipmentId = GetAssetId(),
                Level = Level,
                Category = Data != null ? (int)Data.Category : 0,
                ElementalType = (int)EffectiveElement,
                AdditionalElementalTypes = effectiveList.Count > 1 ? new List<int>(effectiveList.Count - 1) : null,
                Weight = Data != null ? Data.Weight : 1,
                PrimaryStatValue = PrimaryStatValue,
                SubStats = new List<SubStatDTO>(),
                ItemKind = Kind != InventoryItemKind.Equipment ? (int?)Kind : null,
                ItemAssetId = Kind != InventoryItemKind.Equipment ? GetAssetId() : null,
                Quantity = Kind != InventoryItemKind.Equipment ? (int?)Quantity : null
            };

            if (dto.AdditionalElementalTypes != null)
            {
                for (int i = 1; i < effectiveList.Count; i++)
                {
                    dto.AdditionalElementalTypes.Add((int)effectiveList[i]);
                }
            }

            for (int i = 0; i < SubStats.Count; i++)
            {
                dto.SubStats.Add(new SubStatDTO((int)SubStats[i].StatType, SubStats[i].Value));
            }

            return dto;
        }

        public static InventoryItem FromDTO(
            InventoryItemDTO dto,
            EquipmentDataSO data,
            RewardChestSO chestData = null,
            DungeonKeySO keyData = null)
        {
            if (dto == null) return null;

            InventoryItemKind kind = dto.ItemKind.HasValue ? (InventoryItemKind)dto.ItemKind.Value : InventoryItemKind.Equipment;
            var item = new InventoryItem
            {
                InstanceId = dto.InstanceId,
                Kind = kind,
                Data = kind == InventoryItemKind.Equipment ? data : null,
                ChestData = kind == InventoryItemKind.RewardChest ? chestData : null,
                KeyData = kind == InventoryItemKind.DungeonKey ? keyData : null,
                Quantity = dto.Quantity.HasValue ? Mathf.Max(1, dto.Quantity.Value) : 1,
                Level = dto.Level,
                RolledElement = (ElementalType)dto.ElementalType,
                RolledElements = new List<ElementalType>(),
                PrimaryStatValue = dto.PrimaryStatValue,
                SubStats = new List<SubStatRoll>()
            };

            if (item.RolledElement != ElementalType.None)
            {
                item.RolledElements.Add(item.RolledElement);
            }
            if (dto.AdditionalElementalTypes != null)
            {
                for (int i = 0; i < dto.AdditionalElementalTypes.Count; i++)
                {
                    var extra = (ElementalType)dto.AdditionalElementalTypes[i];
                    if (extra != ElementalType.None && !item.RolledElements.Contains(extra))
                    {
                        item.RolledElements.Add(extra);
                    }
                }
            }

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
