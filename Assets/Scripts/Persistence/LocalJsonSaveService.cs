using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using UnityEngine;
using EndlessBattle.Data.Save;

namespace EndlessBattle.Persistence
{
    public class LocalJsonSaveService : ISaveService
    {
        private readonly string baseDirectory;
        private readonly bool useWebGlPrefs;

        public event Action<int, string> OnSaveRecoveredFromBackup;

        public LocalJsonSaveService(string customDirectory = null)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            useWebGlPrefs = string.IsNullOrEmpty(customDirectory);
#else
            useWebGlPrefs = false;
#endif
            if (useWebGlPrefs)
            {
                baseDirectory = "WebGL_PlayerPrefs";
                return;
            }

            if (string.IsNullOrEmpty(customDirectory))
            {
                baseDirectory = Application.persistentDataPath;
            }
            else
            {
                baseDirectory = customDirectory;
            }

            if (!Directory.Exists(baseDirectory))
            {
                Directory.CreateDirectory(baseDirectory);
            }
        }

        private static string GetWebGlPrefKey(int slotIndex) => $"EndlessBattle_SaveSlot_{slotIndex}";

        public string GetSaveFilePath(int slotIndex)
        {
            return Path.Combine(baseDirectory, $"save_slot_{slotIndex}.json");
        }

        private string GetTempFilePath(int slotIndex)
        {
            return Path.Combine(baseDirectory, $"save_slot_{slotIndex}.tmp");
        }

        private string GetBackupFilePath(int slotIndex)
        {
            return Path.Combine(baseDirectory, $"save_slot_{slotIndex}.bak");
        }

        public bool HasSave(int slotIndex)
        {
            if (useWebGlPrefs)
            {
                return PlayerPrefs.HasKey(GetWebGlPrefKey(slotIndex));
            }
            return File.Exists(GetSaveFilePath(slotIndex)) || File.Exists(GetBackupFilePath(slotIndex));
        }

        public bool DeleteSave(int slotIndex)
        {
            if (useWebGlPrefs)
            {
                string key = GetWebGlPrefKey(slotIndex);
                if (!PlayerPrefs.HasKey(key)) return false;
                PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                return true;
            }

            bool deleted = false;
            string mainPath = GetSaveFilePath(slotIndex);
            string tmpPath = GetTempFilePath(slotIndex);
            string bakPath = GetBackupFilePath(slotIndex);

            if (File.Exists(mainPath)) { File.Delete(mainPath); deleted = true; }
            if (File.Exists(tmpPath)) { File.Delete(tmpPath); }
            if (File.Exists(bakPath)) { File.Delete(bakPath); deleted = true; }

            return deleted;
        }

        public bool Save(int slotIndex, SaveDataDTO data)
        {
            if (data == null) return false;

            try
            {
                data.SlotIndex = slotIndex;
                data.Timestamp = DateTime.UtcNow.ToString("o");
                data.SchemaVersion = SaveMigrationManager.CURRENT_SCHEMA_VERSION;

                // Compute checksum on data before serializing final container using Newtonsoft.Json
                data.Checksum = "";
                string prelimJson = JsonConvert.SerializeObject(data, Formatting.None);
                data.Checksum = ComputeSha256(prelimJson);

                string finalJson = JsonConvert.SerializeObject(data, Formatting.Indented);

                if (useWebGlPrefs)
                {
                    PlayerPrefs.SetString(GetWebGlPrefKey(slotIndex), finalJson);
                    PlayerPrefs.Save();
                    return true;
                }

                string mainPath = GetSaveFilePath(slotIndex);
                string tmpPath = GetTempFilePath(slotIndex);
                string bakPath = GetBackupFilePath(slotIndex);

                // 1. Write to .tmp file
                File.WriteAllText(tmpPath, finalJson, Encoding.UTF8);

                // 2. Backup existing main file if present
                if (File.Exists(mainPath))
                {
                    File.Copy(mainPath, bakPath, true);
                }

                // 3. Atomically overwrite main file with temp file
                if (File.Exists(mainPath))
                {
                    File.Delete(mainPath);
                }
                File.Move(tmpPath, mainPath);

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LocalJsonSaveService] Failed saving slot {slotIndex}: {ex.Message}");
                return false;
            }
        }

        public SaveDataDTO Load(int slotIndex)
        {
            if (useWebGlPrefs)
            {
                string key = GetWebGlPrefKey(slotIndex);
                if (!PlayerPrefs.HasKey(key)) return null;
                try
                {
                    string json = PlayerPrefs.GetString(key, string.Empty);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        var data = JsonConvert.DeserializeObject<SaveDataDTO>(json);
                        if (data != null && IsSaveValid(data, json))
                        {
                            return SaveMigrationManager.MigrateIfNeeded(data);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[LocalJsonSaveService] Error reading WebGL save slot {slotIndex}: {ex.Message}");
                }
                return null;
            }

            string mainPath = GetSaveFilePath(slotIndex);
            string bakPath = GetBackupFilePath(slotIndex);

            // Attempt primary load from main file
            if (File.Exists(mainPath))
            {
                try
                {
                    string json = File.ReadAllText(mainPath, Encoding.UTF8);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        var data = JsonConvert.DeserializeObject<SaveDataDTO>(json);
                        if (data != null && IsSaveValid(data, json))
                        {
                            return SaveMigrationManager.MigrateIfNeeded(data);
                        }
                    }
                    Debug.LogWarning($"[LocalJsonSaveService] Save file corrupted or invalid at {mainPath}");
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[LocalJsonSaveService] Error reading main save file: {ex.Message}");
                }
            }

            // Fallback: Attempt recovery from .bak file
            if (File.Exists(bakPath))
            {
                try
                {
                    string bakJson = File.ReadAllText(bakPath, Encoding.UTF8);
                    if (!string.IsNullOrWhiteSpace(bakJson))
                    {
                        var bakData = JsonConvert.DeserializeObject<SaveDataDTO>(bakJson);
                        if (bakData != null && IsSaveValid(bakData, bakJson))
                        {
                            Debug.LogWarning($"[LocalJsonSaveService] Successfully recovered save slot {slotIndex} from backup file.");
                            // Restore main file from backup
                            File.Copy(bakPath, mainPath, true);
                            OnSaveRecoveredFromBackup?.Invoke(slotIndex, bakPath);
                            return SaveMigrationManager.MigrateIfNeeded(bakData);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[LocalJsonSaveService] Backup recovery failed for slot {slotIndex}: {ex.Message}");
                }
            }

            return null;
        }

        private bool IsSaveValid(SaveDataDTO data, string rawJson)
        {
            if (data == null) return false;
            if (data.PlayerStats == null || data.Progression == null) return false;

            // Checksum validation
            if (!string.IsNullOrEmpty(data.Checksum))
            {
                string storedChecksum = data.Checksum;
                data.Checksum = "";
                string verifyJson = JsonConvert.SerializeObject(data, Formatting.None);
                string computed = ComputeSha256(verifyJson);
                data.Checksum = storedChecksum;

                if (!string.Equals(storedChecksum, computed, StringComparison.OrdinalIgnoreCase))
                {
                    Debug.LogWarning("[LocalJsonSaveService] Checksum mismatch in save data!");
                    return false;
                }
            }

            return true;
        }

        private static string ComputeSha256(string input)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input ?? ""));
                var sb = new StringBuilder();
                for (int i = 0; i < bytes.Length; i++)
                {
                    sb.Append(bytes[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }
    }
}
