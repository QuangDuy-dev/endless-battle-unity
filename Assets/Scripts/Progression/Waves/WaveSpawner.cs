using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Progression;

namespace EndlessBattle.Progression.Waves
{
    public class WaveSpawner : MonoBehaviour
    {
        [SerializeField] private BattleFieldManager battleField;

        private RoundDataSO activeRoundData;
        private int activeRoundNumber = 1;
        private WaveDataSO currentWaveData;
        private SubWaveData currentSubWaveData;
        private IReadOnlyList<EquipmentDataSO> activeEquipmentPool;
        private float reinforcementTimer;
        private bool reinforcementsSpawned;
        private bool isSpawningActive;

        // Wave/SubWave continuous trickle quota with anti-burst stagger delay
        private NormalTrickleConfig activeTrickleConfig;
        private int remainingWaveTrickleQuota;
        private int remainingSubWaveTrickleQuota;
        private readonly List<MonsterSpawnEntry> deferredEntries = new List<MonsterSpawnEntry>();
        private float trickleTimer;
        private bool trickleUsesWaveBudget;

        public bool IsSpawningComplete => reinforcementsSpawned && !HasPendingTrickleSpawns() && deferredEntries.Count == 0;
        public int RemainingTrickleSpawns => (currentSubWaveData != null && currentSubWaveData.SubWaveTrickleQuota > 0)
            ? remainingSubWaveTrickleQuota
            : (IsTrickleEnabledForSubWave() ? remainingWaveTrickleQuota : 0);

        public event Action OnWaveSpawnCompleted;
        public event Action<CombatEntity> OnMonsterSpawned;

        public void Bind(BattleFieldManager field)
        {
            battleField = field;
        }

        public void SetActiveRound(RoundDataSO roundData, int roundNumber = 1)
        {
            activeRoundData = roundData;
            activeRoundNumber = Mathf.Max(1, roundNumber);
        }

        public void SetActiveEquipmentPool(IReadOnlyList<EquipmentDataSO> pool)
        {
            activeEquipmentPool = pool;
        }

        public void StartWave(WaveDataSO waveData)
        {
            currentWaveData = waveData;
            ConfigureWaveTrickle(waveData);
            if (waveData == null) return;
            StartSubWave(waveData.GetSubWave(0));
        }

        public void ConfigureWaveTrickle(WaveDataSO waveData)
        {
            currentWaveData = waveData;
            activeTrickleConfig = waveData != null ? waveData.NormalTrickle : null;
            remainingWaveTrickleQuota = (activeTrickleConfig != null && activeTrickleConfig.Enabled)
                ? Mathf.Max(0, activeTrickleConfig.TotalNormalQuota)
                : 0;
        }

        public void StartSubWave(SubWaveData subWave)
        {
            currentSubWaveData = subWave;
            reinforcementsSpawned = false;
            isSpawningActive = true;
            deferredEntries.Clear();

            if (battleField == null)
            {
                battleField = FindAnyObjectByType<BattleFieldManager>();
            }

            if (currentSubWaveData == null || battleField == null)
            {
                reinforcementsSpawned = true;
                return;
            }

            remainingSubWaveTrickleQuota = Mathf.Max(0, currentSubWaveData.SubWaveTrickleQuota);
            trickleUsesWaveBudget = remainingSubWaveTrickleQuota == 0 && IsTrickleEnabledForSubWave();
            trickleTimer = 0f; // Spawn 1st staggered trickle monster promptly if board has room

            SpawnEntriesFiltered(currentSubWaveData.Spawns);

            reinforcementTimer = currentSubWaveData.ReinforcementDelay;
            if (currentSubWaveData.ReinforcementSpawns == null || currentSubWaveData.ReinforcementSpawns.Count == 0)
            {
                reinforcementsSpawned = true;
                if (!HasPendingTrickleSpawns())
                {
                    OnWaveSpawnCompleted?.Invoke();
                }
            }

            // If this SubWave uses trickle spawns, kick off the very first staggered spawn cleanly
            if (HasPendingTrickleSpawns())
            {
                TrySpawnOneTrickleMonster();
                trickleTimer = GetTrickleInterval();
            }
        }

        public void Tick(float deltaTime)
        {
            if (!isSpawningActive || currentSubWaveData == null) return;

            if (!reinforcementsSpawned)
            {
                reinforcementTimer -= deltaTime;
                if (reinforcementTimer <= 0f)
                {
                    reinforcementsSpawned = true;
                    SpawnEntriesFiltered(currentSubWaveData.ReinforcementSpawns);
                    if (!HasPendingTrickleSpawns() && deferredEntries.Count == 0)
                    {
                        OnWaveSpawnCompleted?.Invoke();
                    }
                }
            }

            if (deferredEntries.Count > 0)
            {
                TryFlushDeferredEntries();
                if (reinforcementsSpawned && !HasPendingTrickleSpawns() && deferredEntries.Count == 0)
                {
                    OnWaveSpawnCompleted?.Invoke();
                }
            }

            if (HasPendingTrickleSpawns())
            {
                trickleTimer -= deltaTime;
                if (trickleTimer <= 0f)
                {
                    TrySpawnOneTrickleMonster();
                    trickleTimer = GetTrickleInterval();
                    if (reinforcementsSpawned && !HasPendingTrickleSpawns() && deferredEntries.Count == 0)
                    {
                        OnWaveSpawnCompleted?.Invoke();
                    }
                }
            }
        }

        private void SpawnEntriesFiltered(IReadOnlyList<MonsterSpawnEntry> entries)
        {
            if (entries == null || battleField == null) return;

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || entry.Monster == null) continue;
                int lvl = activeRoundData != null ? activeRoundData.ResolveMonsterLevel(currentWaveData, entry, activeRoundNumber) : 0;
                int weightOvr = activeRoundData != null ? activeRoundData.NormalMonsterMaxWeightOverride : 0;
                if (!CanCoexistOnBoard(entry.Monster) || !battleField.SpawnEnemy(entry.Monster, entry.SlotIndex, out var entity, lvl, weightOvr))
                {
                    if (!deferredEntries.Contains(entry))
                    {
                        deferredEntries.Add(entry);
                    }
                    continue;
                }

                entity.ApplySharedEquipmentPool(activeEquipmentPool);
                OnMonsterSpawned?.Invoke(entity);
            }
        }

        private void TryFlushDeferredEntries()
        {
            if (battleField == null || deferredEntries.Count == 0) return;

            for (int i = 0; i < deferredEntries.Count; i++)
            {
                var entry = deferredEntries[i];
                if (entry == null || entry.Monster == null)
                {
                    deferredEntries.RemoveAt(i);
                    i--;
                    continue;
                }

                if (!CanCoexistOnBoard(entry.Monster)) continue;

                CombatEntity entity = null;
                int lvl = activeRoundData != null ? activeRoundData.ResolveMonsterLevel(currentWaveData, entry, activeRoundNumber) : 0;
                int weightOvr = activeRoundData != null ? activeRoundData.NormalMonsterMaxWeightOverride : 0;
                bool spawned = battleField.SpawnEnemy(entry.Monster, entry.SlotIndex, out entity, lvl, weightOvr);
                if (!spawned && battleField.GetAllLivingEnemies().Count == 0 && entry.SlotIndex >= 0)
                {
                    // Empty board safeguard: fall back to any valid footprint slot so wave cannot softlock
                    spawned = battleField.SpawnEnemy(entry.Monster, -1, out entity, lvl, weightOvr);
                }

                if (spawned && entity != null)
                {
                    entity.ApplySharedEquipmentPool(activeEquipmentPool);
                    OnMonsterSpawned?.Invoke(entity);
                    deferredEntries.RemoveAt(i);
                    i--;
                }
                else if (battleField.GetAllLivingEnemies().Count == 0)
                {
                    // Impossible monster config on an empty board: drop to prevent permanent softlock
                    deferredEntries.RemoveAt(i);
                    i--;
                }
            }
        }

        /// <summary>
        /// Enforces each Boss/MiniBoss's personal BossCoexistPolicy (AllowAny / NoOtherBosses / SoloOnly)
        /// so Boss Rush waves cleanly pack compatible Bosses without violating individual Boss rules.
        /// </summary>
        public bool CanCoexistOnBoard(MonsterDataSO candidate)
        {
            if (candidate == null || battleField == null) return false;

            var living = battleField.GetAllLivingEnemies();
            if (living.Count == 0) return true;

            bool candidateIsBossOrMini = candidate.EffectiveRole == MonsterRole.Boss || candidate.EffectiveRole == MonsterRole.MiniBoss;
            if (candidateIsBossOrMini && candidate.CoexistPolicy == BossCoexistPolicy.SoloOnly)
            {
                return false;
            }

            for (int i = 0; i < living.Count; i++)
            {
                var existing = living[i];
                if (existing == null || existing.MonsterData == null) continue;
                var exData = existing.MonsterData;
                bool exIsBossOrMini = exData.EffectiveRole == MonsterRole.Boss || exData.EffectiveRole == MonsterRole.MiniBoss;

                if (exIsBossOrMini && exData.CoexistPolicy == BossCoexistPolicy.SoloOnly)
                {
                    return false;
                }
                if (candidateIsBossOrMini && exData.IsBoss && candidate.CoexistPolicy == BossCoexistPolicy.NoOtherBosses)
                {
                    return false;
                }
                if (candidate.IsBoss && exIsBossOrMini && exData.CoexistPolicy == BossCoexistPolicy.NoOtherBosses)
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsTrickleEnabledForSubWave()
        {
            if (currentSubWaveData == null) return false;
            if (currentSubWaveData.SubWaveTrickleQuota > 0) return true;
            if (activeTrickleConfig == null || !activeTrickleConfig.Enabled) return false;
            return currentSubWaveData.SpawnMode == SubWaveSpawnMode.ContinuousNormalOnly ||
                   currentSubWaveData.SpawnMode == SubWaveSpawnMode.BossWithContinuousNormal;
        }

        private bool HasPendingTrickleSpawns()
        {
            if (currentSubWaveData == null) return false;
            if (currentSubWaveData.SubWaveTrickleQuota > 0) return remainingSubWaveTrickleQuota > 0;
            if (!trickleUsesWaveBudget) return false;
            return remainingWaveTrickleQuota > 0;
        }

        private float GetTrickleInterval()
        {
            return activeTrickleConfig != null ? Mathf.Max(0.35f, activeTrickleConfig.SpawnIntervalSec) : 1.0f;
        }

        private void TrySpawnOneTrickleMonster()
        {
            if (battleField == null || activeTrickleConfig == null || activeTrickleConfig.NormalCandidates == null) return;
            var candidates = activeTrickleConfig.NormalCandidates;
            if (candidates.Count == 0) return;

            int cap = Mathf.Clamp(activeTrickleConfig.MaxSimultaneousOnBoard, 1, 10);
            if (battleField.GetAllLivingEnemies().Count >= cap) return;

            var chosen = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            if (chosen == null || !CanCoexistOnBoard(chosen)) return;

            int lvl = activeRoundData != null ? activeRoundData.ResolveMonsterLevel(currentWaveData, null, activeRoundNumber) : 0;
            int weightOvr = activeRoundData != null ? activeRoundData.NormalMonsterMaxWeightOverride : 0;
            if (battleField.SpawnEnemy(chosen, -1, out var entity, lvl, weightOvr))
            {
                entity.ApplySharedEquipmentPool(activeEquipmentPool);
                OnMonsterSpawned?.Invoke(entity);

                if (currentSubWaveData != null && currentSubWaveData.SubWaveTrickleQuota > 0)
                {
                    remainingSubWaveTrickleQuota = Mathf.Max(0, remainingSubWaveTrickleQuota - 1);
                }
                else
                {
                    remainingWaveTrickleQuota = Mathf.Max(0, remainingWaveTrickleQuota - 1);
                }
            }
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void StopSpawning()
        {
            isSpawningActive = false;
            deferredEntries.Clear();
        }
    }
}
