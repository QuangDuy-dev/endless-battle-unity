using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Data.ScriptableObjects.Monsters;

namespace EndlessBattle.Data.ScriptableObjects.Progression
{
    [Serializable]
    public class MonsterSpawnEntry
    {
        public MonsterDataSO Monster;
        public int SlotIndex = -1; // -1 for auto
        public float Delay = 0f;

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
        [SerializeField] private List<SubWaveData> subWaves = new List<SubWaveData>();

        // Legacy fields preserved for EditMode test compatibility
        [SerializeField] private List<MonsterSpawnEntry> initialSpawns = new List<MonsterSpawnEntry>();
        [SerializeField] private List<MonsterSpawnEntry> reinforcementSpawns = new List<MonsterSpawnEntry>();
        [SerializeField] private float reinforcementDelay = 5.0f;

        public int WaveIndex => waveIndex;
        public IReadOnlyList<SubWaveData> SubWaves => subWaves;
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
