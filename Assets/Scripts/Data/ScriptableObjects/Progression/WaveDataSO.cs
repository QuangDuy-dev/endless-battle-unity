using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Monsters;

namespace EndlessBattle.Data.ScriptableObjects.Progression
{
    [Serializable]
    public class NormalTrickleConfig
    {
        public bool Enabled = false;
        [Min(0)] public int TotalNormalQuota = 0;
        [Range(1, 10)] public int MaxSimultaneousOnBoard = 10;
        [Tooltip("Anti-burst delay in seconds between individual staggered normal enemy spawns.")]
        [Min(0.35f)] public float SpawnIntervalSec = 1.25f;
        public List<MonsterDataSO> NormalCandidates = new List<MonsterDataSO>();
    }

    [Serializable]
    public class MonsterSpawnEntry
    {
        public MonsterDataSO Monster;
        public int SlotIndex = -1; // -1 for auto
        public float Delay = 0f;
        [Tooltip("Optional Monster Level override (>0) for this specific spawn entry.")]
        [Min(0)] public int LevelOverride = 0;

        public MonsterSpawnEntry() { }

        public MonsterSpawnEntry(MonsterDataSO monster, int slot = -1, float delay = 0f)
        {
            Monster = monster;
            SlotIndex = slot;
            Delay = delay;
        }
    }

    [Serializable]
    public class SubWaveData
    {
        public int SubWaveIndex = 1;
        public SubWaveSpawnMode SpawnMode = SubWaveSpawnMode.FixedGroup;
        [Tooltip("Optional per-subwave continuous normal quota (>0 spawns staggered trickles inside this subwave regardless of wave budget).")]
        [Min(0)] public int SubWaveTrickleQuota = 0;
        public List<MonsterSpawnEntry> Spawns = new List<MonsterSpawnEntry>();
        public List<MonsterSpawnEntry> ReinforcementSpawns = new List<MonsterSpawnEntry>();
        public float ReinforcementDelay = 4.0f;
        public float TransitionWalkDuration = 3.5f;

        public SubWaveData() { }

        public SubWaveData(
            int index,
            List<MonsterSpawnEntry> spawns,
            List<MonsterSpawnEntry> reinforcements = null,
            float reinforceDelay = 4.0f,
            float walkDuration = 3.5f)
        {
            SubWaveIndex = index;
            Spawns = spawns ?? new List<MonsterSpawnEntry>();
            ReinforcementSpawns = reinforcements ?? new List<MonsterSpawnEntry>();
            ReinforcementDelay = reinforceDelay;
            TransitionWalkDuration = walkDuration;
        }
    }

    [CreateAssetMenu(fileName = "NewWave", menuName = "EndlessBattle/Progression/WaveData")]
    public class WaveDataSO : ScriptableObject
    {
        [SerializeField] private int waveIndex = 1;
        [Tooltip("Optional Monster Level override (>0) for all enemies in this Wave.")]
        [SerializeField] [Min(0)] private int levelOverride = 0;
        [SerializeField] private List<SubWaveData> subWaves = new List<SubWaveData>();
        [SerializeField] private NormalTrickleConfig normalTrickle = new NormalTrickleConfig();
        [Tooltip("Optional per-wave weapon/gear pool override. Leave empty to inherit RoundDataSO.EquipmentPool.")]
        [SerializeField] private List<EquipmentDataSO> equipmentPool = new List<EquipmentDataSO>();

        // Legacy fields preserved for EditMode test compatibility
        [SerializeField] private List<MonsterSpawnEntry> initialSpawns = new List<MonsterSpawnEntry>();
        [SerializeField] private List<MonsterSpawnEntry> reinforcementSpawns = new List<MonsterSpawnEntry>();
        [SerializeField] private float reinforcementDelay = 5.0f;

        public int WaveIndex => waveIndex;
        public int LevelOverride => Mathf.Max(0, levelOverride);
        public IReadOnlyList<SubWaveData> SubWaves => subWaves;
        public NormalTrickleConfig NormalTrickle => normalTrickle;
        public IReadOnlyList<EquipmentDataSO> EquipmentPool => equipmentPool;
        public int SubWaveCount => subWaves != null && subWaves.Count > 0
            ? subWaves.Count
            : (initialSpawns != null && initialSpawns.Count > 0 ? 1 : 0);

        public IReadOnlyList<MonsterSpawnEntry> InitialSpawns =>
            subWaves != null && subWaves.Count > 0 ? subWaves[0].Spawns : initialSpawns;

        public IReadOnlyList<MonsterSpawnEntry> ReinforcementSpawns =>
            subWaves != null && subWaves.Count > 0 ? subWaves[0].ReinforcementSpawns : reinforcementSpawns;

        public float ReinforcementDelay =>
            subWaves != null && subWaves.Count > 0 ? subWaves[0].ReinforcementDelay : reinforcementDelay;

        public SubWaveData GetSubWave(int index)
        {
            if (subWaves != null && index >= 0 && index < subWaves.Count)
            {
                return subWaves[index];
            }

            if (index == 0 && initialSpawns != null && initialSpawns.Count > 0)
            {
                return new SubWaveData(1, initialSpawns, reinforcementSpawns, reinforcementDelay);
            }

            return null;
        }

        public void SetSubWaves(int index, List<SubWaveData> subWaveList)
        {
            waveIndex = index;
            subWaves = subWaveList ?? new List<SubWaveData>();
            if (subWaves.Count > 0)
            {
                initialSpawns = new List<MonsterSpawnEntry>(subWaves[0].Spawns);
                reinforcementSpawns = new List<MonsterSpawnEntry>(subWaves[0].ReinforcementSpawns);
                reinforcementDelay = subWaves[0].ReinforcementDelay;
            }
            else
            {
                initialSpawns = new List<MonsterSpawnEntry>();
                reinforcementSpawns = new List<MonsterSpawnEntry>();
            }
        }

        public void SetEquipmentPool(List<EquipmentDataSO> pool)
        {
            equipmentPool = pool ?? new List<EquipmentDataSO>();
        }

        public void SetNormalTrickle(NormalTrickleConfig config)
        {
            normalTrickle = config ?? new NormalTrickleConfig();
        }

        public void SetRuntimeValues(int index, List<MonsterSpawnEntry> initials, List<MonsterSpawnEntry> reinforces = null, float delay = 5f)
        {
            waveIndex = index;
            initialSpawns = initials ?? new List<MonsterSpawnEntry>();
            reinforcementSpawns = reinforces ?? new List<MonsterSpawnEntry>();
            reinforcementDelay = delay;
            subWaves = new List<SubWaveData>
            {
                new SubWaveData(1, initialSpawns, reinforcementSpawns, delay)
            };
        }
    }
}
