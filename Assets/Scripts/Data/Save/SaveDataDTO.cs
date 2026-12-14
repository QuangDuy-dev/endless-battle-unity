using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace EndlessBattle.Data.Save
{
    [Serializable]
    public class SubStatDTO
    {
        public int StatType;
        public float Value;

        public SubStatDTO() { }

        public SubStatDTO(int statType, float value)
        {
            StatType = statType;
            Value = value;
        }
    }

    [Serializable]
    public class InventoryItemDTO
    {
        public string InstanceId;
        public string EquipmentId;
        public int Level;
        public int Category;
        public int ElementalType;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public List<int> AdditionalElementalTypes;
        public int Weight;
        public float PrimaryStatValue;
        public List<SubStatDTO> SubStats = new List<SubStatDTO>();
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public int? ItemKind { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public string ItemAssetId;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public int? Quantity { get; set; }
    }

    [Serializable]
    public class EquippedItemDTO
    {
        public string InstanceId;
        public int SlotIndex;
    }

    [Serializable]
    public class PlayerStatsDTO
    {
        public int Level = 1;
        public float CurrentExp = 0f;
        public int WishStars = 0;
        public int Gold = 0;
        public int PendingBossChests = 0;
    }

    [Serializable]
    public class ProgressionDTO
    {
        public int CurrentRound = 1;
        public int CurrentWave = 1;
        public int HighestRoundReached = 1;
        public int HighestWaveReached = 1;
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public List<string> ClearedDungeonIds;
    }

    [Serializable]
    public class TalentLevelDTO
    {
        public string TalentId;
        public int CurrentLevel;

        public TalentLevelDTO() { }

        public TalentLevelDTO(string id, int level)
        {
            TalentId = id;
            CurrentLevel = level;
        }
    }

    [Serializable]
    public class SaveDataDTO
    {
        public int SchemaVersion = 1;
        public int SlotIndex = 0;
        public string Timestamp = "";
        public PlayerStatsDTO PlayerStats = new PlayerStatsDTO();
        public List<InventoryItemDTO> Inventory = new List<InventoryItemDTO>();
        public List<EquippedItemDTO> EquippedItems = new List<EquippedItemDTO>();
        public ProgressionDTO Progression = new ProgressionDTO();
        public List<TalentLevelDTO> TalentLevels = new List<TalentLevelDTO>();
        public string Checksum = "";
    }
}
