using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Progression;
using EndlessBattle.Progression.Player;

namespace EndlessBattle.Progression.Waves
{
    public class RoundManager : MonoBehaviour
    {
        public const int WAVES_PER_ROUND = 10;

        [Header("State")]
        [SerializeField] private int currentRound = 1;
        [SerializeField] private int currentWave = 1;
        [SerializeField] private int checkpointRound = 1;

        [Header("Components")]
        [SerializeField] private BattleFieldManager battleField;
        [SerializeField] private WaveSpawner waveSpawner;
        [SerializeField] private CombatEntity hero;
        [SerializeField] private PlayerProgression progression;

        [Header("Configuration")]
        [SerializeField] private bool autoAdvanceWaves = false;
        [SerializeField] private float waveClearDelay = 2.0f;
        [SerializeField] private float bossWishStarDropChance = 0.01f; // Locked: 1%

        private RoundDataSO currentRoundData;
        private WaveDataSO activeWaveData;
        private int currentSubWaveIndex;
        private bool isWaveInProgress;
        private bool isSubWaveTransitioning;
        private float waveAdvanceTimer = 0f;
        private float subWaveTransitionTimer = 0f;

        public int CurrentRound => currentRound;
        public int CurrentWave => currentWave;
        public int CurrentSubWaveNumber => currentSubWaveIndex + 1;
        public int TotalSubWaves => activeWaveData != null ? Mathf.Max(1, activeWaveData.SubWaveCount) : 1;
        public int CheckpointRound => checkpointRound;
        public bool IsWaveInProgress => isWaveInProgress;
        public bool IsSubWaveTransitioning => isSubWaveTransitioning;
        public bool AutoAdvanceWaves { get => autoAdvanceWaves; set => autoAdvanceWaves = value; }
        public float BossWishStarDropChance { get => bossWishStarDropChance; set => bossWishStarDropChance = value; }

        public event Action<int, int> OnWaveStarted;      // (round, wave)
        public event Action<int, int, int> OnSubWaveStarted; // (round, wave, subWaveNumber)
        public event Action<int, int, int> OnSubWaveCleared; // (round, wave, subWaveNumber)
        public event Action<int, int> OnWaveCleared;      // (round, wave)
        public event Action<int> OnRoundCleared;          // (round)
        public event Action OnPlayerDefeated;

        private void Awake()
        {
            if (battleField == null) battleField = FindAnyObjectByType<BattleFieldManager>();
            if (waveSpawner == null) waveSpawner = GetComponent<WaveSpawner>();
            if (progression == null) progression = FindAnyObjectByType<PlayerProgression>();
        }

        private void OnEnable()
        {
            CombatEventBus.EntityDied -= HandleEntityDied;
            CombatEventBus.EntityDied += HandleEntityDied;
        }

        private void OnDisable()
        {
            CombatEventBus.EntityDied -= HandleEntityDied;
        }

        public void Bind(BattleFieldManager field, WaveSpawner spawner, CombatEntity playerHero, PlayerProgression playerProg = null)
        {
            battleField = field;
            waveSpawner = spawner;
            hero = playerHero;
            if (playerProg != null) progression = playerProg;

            CombatEventBus.EntityDied -= HandleEntityDied;
            CombatEventBus.EntityDied += HandleEntityDied;

            if (hero != null)
            {
                hero.OnEntityDied -= HandleHeroDied;
                hero.OnEntityDied += HandleHeroDied;
            }
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float deltaTime)
        {
            if (isSubWaveTransitioning)
            {
                subWaveTransitionTimer -= deltaTime;
                if (subWaveTransitionTimer <= 0f)
                {
                    isSubWaveTransitioning = false;
                    StartCurrentSubWave();
                }
                return;
            }

            if (isWaveInProgress)
            {
                CheckWaveStatus();
            }
            else if (autoAdvanceWaves && waveAdvanceTimer > 0f)
            {
                waveAdvanceTimer -= deltaTime;
                if (waveAdvanceTimer <= 0f)
                {
                    StartCurrentWave();
                }
            }
        }

        private void HandleEntityDied(EntityLifecycleContext ctx)
        {
            if (!ctx.IsPlayerSide && ctx.Entity is CombatEntity enemy)
            {
                // Process enemy rewards
                if (enemy.MonsterData != null && progression != null)
                {
                    progression.AddExp(enemy.MonsterData.ExpReward);
                    progression.AddGold(enemy.MonsterData.GoldReward);

                    if (enemy.MonsterData.IsBoss)
                    {
                        progression.AddBossChest(1);
                        if (UnityEngine.Random.value <= bossWishStarDropChance)
                        {
                            progression.AddWishStars(1);
                        }
                    }
                }

                CheckWaveStatus();
            }
        }

        public void LoadRoundData(RoundDataSO data)
        {
            currentRoundData = data;
        }

        public void StartRound(int roundNumber = 1)
        {
            currentRound = Mathf.Max(1, roundNumber);
            currentWave = 1;
            checkpointRound = currentRound;

            StartCurrentWave();
        }

        public void StartCurrentWave()
        {
            isWaveInProgress = true;
            isSubWaveTransitioning = false;
            currentSubWaveIndex = 0;
            activeWaveData = GetWaveData(currentWave);

            StartCurrentSubWave();

            OnWaveStarted?.Invoke(currentRound, currentWave);
            CombatEventBus.TriggerWaveStarted(new WaveEventContext
            {
                RoundIndex = currentRound,
                WaveIndex = currentWave,
                TotalWaves = WAVES_PER_ROUND,
                EnemiesRemaining = battleField != null ? battleField.GetAllLivingEnemies().Count : 0
            });
        }

        private void StartCurrentSubWave()
        {
            if (activeWaveData == null) activeWaveData = GetWaveData(currentWave);
            var subWave = activeWaveData.GetSubWave(currentSubWaveIndex);
            if (waveSpawner != null)
            {
                waveSpawner.StartSubWave(subWave);
            }
            OnSubWaveStarted?.Invoke(currentRound, currentWave, CurrentSubWaveNumber);
        }

        private WaveDataSO GetWaveData(int waveIndex)
        {
            if (currentRoundData != null && currentRoundData.Waves != null && waveIndex - 1 < currentRoundData.Waves.Count)
            {
                return currentRoundData.Waves[waveIndex - 1];
            }

            // Fallback generated wave data for dynamic or procedural rounds
            var fallbackWave = ScriptableObject.CreateInstance<WaveDataSO>();
            var spawns = new List<MonsterSpawnEntry>();

            int monsterCount = Mathf.Min(4, 1 + waveIndex / 2);
            for (int i = 0; i < monsterCount; i++)
            {
                var mon = ScriptableObject.CreateInstance<MonsterDataSO>();
                mon.SetRuntimeValues($"mon_r{currentRound}_w{waveIndex}_{i}", $"Raider {i + 1}", 100f * currentRound, 15f * currentRound, 5f, 5f * currentRound, 5f * currentRound);
                spawns.Add(new MonsterSpawnEntry(mon, i));
            }

            fallbackWave.SetRuntimeValues(waveIndex, spawns);
            return fallbackWave;
        }

        public void CheckWaveStatus()
        {
            if (!isWaveInProgress || isSubWaveTransitioning || battleField == null) return;

            // Ensure wave spawner finished delivering all reinforcement batches
            if (waveSpawner != null && !waveSpawner.IsSpawningComplete) return;

            // Wait for dying slot reservation locks (VFX_HeartLost) to finish
            if (battleField.HasDyingEnemies()) return;

            // Check if all enemies in battlefield are dead
            var livingEnemies = battleField.GetAllLivingEnemies();
            if (livingEnemies.Count == 0)
            {
                if (currentSubWaveIndex + 1 < TotalSubWaves)
                {
                    int clearedSub = CurrentSubWaveNumber;
                    var sub = activeWaveData != null ? activeWaveData.GetSubWave(currentSubWaveIndex) : null;
                    float walkDur = sub != null ? sub.TransitionWalkDuration : 3.5f;
                    currentSubWaveIndex++;
                    OnSubWaveCleared?.Invoke(currentRound, currentWave, clearedSub);

                    if (autoAdvanceWaves && walkDur > 0f && Application.isPlaying)
                    {
                        isSubWaveTransitioning = true;
                        subWaveTransitionTimer = walkDur;
                    }
                    else
                    {
                        StartCurrentSubWave();
                    }
                }
                else
                {
                    CompleteCurrentWave();
                }
            }
        }

        private void CompleteCurrentWave()
        {
            isWaveInProgress = false;
            OnWaveCleared?.Invoke(currentRound, currentWave);
            CombatEventBus.TriggerWaveCompleted(new WaveEventContext
            {
                RoundIndex = currentRound,
                WaveIndex = currentWave,
                TotalWaves = WAVES_PER_ROUND,
                EnemiesRemaining = 0
            });

            if (currentWave >= WAVES_PER_ROUND)
            {
                // Round Cleared!
                OnRoundCleared?.Invoke(currentRound);
                currentRound++;
                currentWave = 1;
                checkpointRound = currentRound; // Update checkpoint to new round Wave 1
            }
            else
            {
                currentWave++;
            }

            if (autoAdvanceWaves)
            {
                waveAdvanceTimer = waveClearDelay;
            }
        }

        private void HandleHeroDied(CombatEntity deadHero)
        {
            isWaveInProgress = false;
            waveSpawner?.StopSpawning();
            OnPlayerDefeated?.Invoke();

            // Revert to Checkpoint: Wave 1 of current checkpoint round
            currentRound = checkpointRound;
            currentWave = 1;

            if (battleField != null)
            {
                battleField.ClearAllEntities();
            }
        }

        private void OnDestroy()
        {
            CombatEventBus.EntityDied -= HandleEntityDied;
            if (hero != null)
            {
                hero.OnEntityDied -= HandleHeroDied;
            }
        }
    }
}
