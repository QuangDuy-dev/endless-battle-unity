using UnityEngine;
using EndlessBattle.Data.Save;

namespace EndlessBattle.Persistence
{
    public static class SaveMigrationManager
    {
        public const int CURRENT_SCHEMA_VERSION = 1;

        public static SaveDataDTO MigrateIfNeeded(SaveDataDTO data)
        {
            if (data == null) return null;

            if (data.SchemaVersion == CURRENT_SCHEMA_VERSION)
            {
                return data;
            }

            Debug.Log($"[SaveMigrationManager] Migrating save data from version {data.SchemaVersion} to {CURRENT_SCHEMA_VERSION}");

            // Incremental migrations pattern
            if (data.SchemaVersion < 1)
            {
                data.SchemaVersion = 1;
                if (data.PlayerStats == null) data.PlayerStats = new PlayerStatsDTO();
                if (data.Progression == null) data.Progression = new ProgressionDTO();
                if (data.Inventory == null) data.Inventory = new System.Collections.Generic.List<InventoryItemDTO>();
                if (data.EquippedItems == null) data.EquippedItems = new System.Collections.Generic.List<EquippedItemDTO>();
                if (data.TalentLevels == null) data.TalentLevels = new System.Collections.Generic.List<TalentLevelDTO>();
            }

            data.SchemaVersion = CURRENT_SCHEMA_VERSION;
            return data;
        }
    }
}
