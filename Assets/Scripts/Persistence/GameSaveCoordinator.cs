using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.Save;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Progression.Player;
using EndlessBattle.Progression.Waves;

namespace EndlessBattle.Persistence
{
    public class GameSaveCoordinator : MonoBehaviour
    {
        [Header("Slot Configuration")]
        [Range(0, 2)]
        [SerializeField] private int activeSlotIndex = 0;
        [SerializeField] private bool autoSaveOnWaveClear = true;

        [Header("System References")]
        [SerializeField] private PlayerProgression progression;
        [SerializeField] private InventoryManager inventory;
        [SerializeField] private TalentTreeManager talents;
        [SerializeField] private RoundManager rounds;

        private ISaveService saveService;

        public int ActiveSlotIndex { get => activeSlotIndex; set => activeSlotIndex = Mathf.Clamp(value, 0, 2); }
        public bool AutoSaveOnWaveClear { get => autoSaveOnWaveClear; set => autoSaveOnWaveClear = value; }
        public ISaveService SaveService => saveService ?? (saveService = new LocalJsonSaveService());

        public event Action<int> OnGameSaved;
        public event Action<int> OnGameLoaded;

        private void Awake()
        {
            if (saveService == null) saveService = new LocalJsonSaveService();
            if (progression == null) progression = FindAnyObjectByType<PlayerProgression>();
            if (inventory == null) inventory = FindAnyObjectByType<InventoryManager>();
            if (talents == null) talents = FindAnyObjectByType<TalentTreeManager>();
            if (rounds == null) rounds = FindAnyObjectByType<RoundManager>();
        }

        private void OnEnable()
        {
            CombatEventBus.WaveCompleted -= HandleWaveCompleted;
            CombatEventBus.WaveCompleted += HandleWaveCompleted;
        }

        private void OnDisable()
        {
            CombatEventBus.WaveCompleted -= HandleWaveCompleted;
        }

        public void Bind(
            PlayerProgression prog,
            InventoryManager inv,
            TalentTreeManager tal,
            RoundManager rnd,
            ISaveService customSaveService = null)
        {
            progression = prog;
            inventory = inv;
            talents = tal;
            rounds = rnd;
            if (customSaveService != null) saveService = customSaveService;

            CombatEventBus.WaveCompleted -= HandleWaveCompleted;
            CombatEventBus.WaveCompleted += HandleWaveCompleted;
        }

        public bool SaveActiveSlot()
        {
            return SaveGame(activeSlotIndex);
        }

        public bool LoadActiveSlot()
        {
            return LoadGame(activeSlotIndex);
        }

        public bool SaveGame(int slotIndex)
        {
            var data = new SaveDataDTO();
            data.SlotIndex = Mathf.Clamp(slotIndex, 0, 2);

            // 1. Progression / Player Stats
            if (progression != null)
            {
                data.PlayerStats.Level = progression.CurrentLevel;
                data.PlayerStats.CurrentExp = progression.CurrentExp;
                data.PlayerStats.WishStars = progression.WishStars;
                data.PlayerStats.Gold = progression.Gold;
                data.PlayerStats.PendingBossChests = progression.PendingBossChests;
            }

            // 2. Inventory & Equipment
            if (inventory != null)
            {
                data.Inventory = new List<InventoryItemDTO>();
                for (int i = 0; i < inventory.Storage.Count; i++)
                {
                    if (inventory.Storage[i] != null)
                    {
                        data.Inventory.Add(inventory.Storage[i].ToDTO());
                    }
                }

                data.EquippedItems = new List<EquippedItemDTO>();
                for (int i = 0; i < inventory.EquippedItems.Count; i++)
                {
                    if (inventory.EquippedItems[i] != null)
                    {
                        data.EquippedItems.Add(new EquippedItemDTO
                        {
                            InstanceId = inventory.EquippedItems[i].InstanceId,
                            SlotIndex = i
                        });
                    }
                }
            }

            // 3. Rounds & Waves
            if (rounds != null)
            {
                data.Progression.CurrentRound = rounds.CurrentRound;
                data.Progression.CurrentWave = rounds.CurrentWave;
                data.Progression.HighestRoundReached = Mathf.Max(data.Progression.HighestRoundReached, rounds.CurrentRound);
                data.Progression.HighestWaveReached = Mathf.Max(data.Progression.HighestWaveReached, rounds.CurrentWave);
            }

            // 4. Talents
            if (talents != null)
            {
                data.TalentLevels = talents.ExportDTO();
            }

            bool success = SaveService.Save(data.SlotIndex, data);
            if (success)
            {
                OnGameSaved?.Invoke(data.SlotIndex);
            }
            return success;
        }

        public bool LoadGame(int slotIndex)
        {
            int slot = Mathf.Clamp(slotIndex, 0, 2);
            var data = SaveService.Load(slot);
            if (data == null) return false;

            // 1. Restore Player Progression
            if (progression != null && data.PlayerStats != null)
            {
                progression.SetLevelAndStats(
                    data.PlayerStats.Level,
                    data.PlayerStats.CurrentExp,
                    data.PlayerStats.WishStars,
                    data.PlayerStats.Gold,
                    data.PlayerStats.PendingBossChests);
            }

            // 2. Restore Talents
            if (talents != null && data.TalentLevels != null)
            {
                talents.ImportDTO(data.TalentLevels);
            }

            // 3. Restore Rounds
            if (rounds != null && data.Progression != null)
            {
                rounds.StartRound(data.Progression.CurrentRound);
            }

            OnGameLoaded?.Invoke(slot);
            return true;
        }

        private void HandleWaveCompleted(WaveEventContext ctx)
        {
            if (autoSaveOnWaveClear)
            {
                SaveActiveSlot();
            }
        }
    }
}
