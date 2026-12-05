using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Data.ScriptableObjects.Progression;

namespace EndlessBattle.Progression.Waves
{
    public class WaveSpawner : MonoBehaviour
    {
        [SerializeField] private BattleFieldManager battleField;

        private WaveDataSO currentWaveData;
        private SubWaveData currentSubWaveData;
        private float reinforcementTimer;
        private bool reinforcementsSpawned;
        private bool isSpawningActive;

        public bool IsSpawningComplete => reinforcementsSpawned;

        public event Action OnWaveSpawnCompleted;
        public event Action<CombatEntity> OnMonsterSpawned;

        public void Bind(BattleFieldManager field)
        {
            battleField = field;
        }

        public void StartWave(WaveDataSO waveData)
        {
            currentWaveData = waveData;
            if (waveData == null) return;
            StartSubWave(waveData.GetSubWave(0));
        }

        public void StartSubWave(SubWaveData subWave)
        {
            currentSubWaveData = subWave;
            reinforcementsSpawned = false;
            isSpawningActive = true;

            if (battleField == null)
            {
                battleField = FindAnyObjectByType<BattleFieldManager>();
            }

            if (currentSubWaveData == null || battleField == null)
            {
                reinforcementsSpawned = true;
                return;
            }

            for (int i = 0; i < currentSubWaveData.Spawns.Count; i++)
            {
                var entry = currentSubWaveData.Spawns[i];
                if (entry != null && entry.Monster != null)
                {
                    if (battleField.SpawnEnemy(entry.Monster, entry.SlotIndex, out var entity))
                    {
                        OnMonsterSpawned?.Invoke(entity);
                    }
                }
            }

            reinforcementTimer = currentSubWaveData.ReinforcementDelay;
            if (currentSubWaveData.ReinforcementSpawns == null || currentSubWaveData.ReinforcementSpawns.Count == 0)
            {
                reinforcementsSpawned = true;
                OnWaveSpawnCompleted?.Invoke();
            }
        }

        public void Tick(float deltaTime)
        {
            if (!isSpawningActive || reinforcementsSpawned || currentSubWaveData == null) return;

            reinforcementTimer -= deltaTime;
            if (reinforcementTimer <= 0f)
            {
                reinforcementsSpawned = true;
                if (currentSubWaveData.ReinforcementSpawns != null)
                {
                    for (int i = 0; i < currentSubWaveData.ReinforcementSpawns.Count; i++)
                    {
                        var entry = currentSubWaveData.ReinforcementSpawns[i];
                        if (entry != null && entry.Monster != null)
                        {
                            if (battleField.SpawnEnemy(entry.Monster, entry.SlotIndex, out var entity))
                            {
                                OnMonsterSpawned?.Invoke(entity);
                            }
                        }
                    }
                }

                OnWaveSpawnCompleted?.Invoke();
            }
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void StopSpawning()
        {
            isSpawningActive = false;
        }
    }
}
