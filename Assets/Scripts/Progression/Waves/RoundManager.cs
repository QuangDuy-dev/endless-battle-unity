using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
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
        [SerializeField] private MonsterStatCurveSO monsterStatCurve;

        private readonly List<RoundDataSO> allRounds = new List<RoundDataSO>();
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
        public int TotalWavesInActiveMode => IsDungeonMode && ActiveDungeonData != null && ActiveDungeonData.Waves != null && ActiveDungeonData.Waves.Count > 0
            ? ActiveDungeonData.Waves.Count
            : (currentRoundData != null && currentRoundData.Waves != null && currentRoundData.Waves.Count > 0
                ? currentRoundData.Waves.Count
                : WAVES_PER_ROUND);
        public int CheckpointRound => checkpointRound;
        public int HighestMainRoundReached { get; set; } = 1;
        public bool IsDungeonMode { get; private set; }
        public RoundDataSO ActiveDungeonData { get; private set; }
        public DungeonDifficultyTier ActiveDungeonDifficulty { get; private set; }
        public int EffectiveScaleRound => IsDungeonMode && ActiveDungeonData != null
            ? Mathf.Max(1, Mathf.CeilToInt(ActiveDungeonData.DungeonBaseLevel / 10f))
            : currentRound;
        public bool IsWaveInProgress => isWaveInProgress;
        public bool IsSubWaveTransitioning => isSubWaveTransitioning;
        public bool AutoAdvanceWaves { get => autoAdvanceWaves; set => autoAdvanceWaves = value; }
        public float BossWishStarDropChance { get => bossWishStarDropChance; set => bossWishStarDropChance = value; }

        public event Action<int, int> OnWaveStarted;      // (round, wave)
        public event Action<int, int, int> OnSubWaveStarted; // (round, wave, subWaveNumber)
        public event Action<int, int, int> OnSubWaveCleared; // (round, wave, subWaveNumber)
        public event Action<int, int> OnWaveCleared;      // (round, wave)
        public event Action<int> OnRoundCleared;          // (round)
        public event Action<RoundDataSO, DungeonDifficultyTier> OnDungeonCleared;
        public event Action<RoundDataSO, DungeonDifficultyTier> OnDungeonDefeated;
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
                // Process scaled enemy rewards (using MonsterStatCurveSO!)
                if (enemy.MonsterData != null && progression != null)
                {
                    int expGain = enemy.ScaledExpReward > 0 ? enemy.ScaledExpReward : enemy.MonsterData.ExpReward;
                    int goldGain = enemy.ScaledGoldReward > 0 ? enemy.ScaledGoldReward : enemy.MonsterData.GoldReward;
                    progression.AddExp(expGain);
                    progression.AddGold(goldGain);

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

        public RoundDataSO CurrentRoundData => currentRoundData;
        public WaveDataSO ActiveWaveData => activeWaveData;

        public System.Collections.Generic.IReadOnlyList<EndlessBattle.Data.ScriptableObjects.Equipment.EquipmentDataSO> ActiveEquipmentPool =>
            currentRoundData != null
                ? currentRoundData.GetEffectiveEquipmentPool(activeWaveData)
                : (activeWaveData != null ? activeWaveData.EquipmentPool : null);

        public void SetStatCurve(MonsterStatCurveSO curve)
        {
            monsterStatCurve = curve;
        }

        public void LoadRounds(IReadOnlyList<RoundDataSO> rounds)
        {
            allRounds.Clear();
            if (rounds != null)
            {
                for (int i = 0; i < rounds.Count; i++)
                {
                    if (rounds[i] != null && rounds[i].RoundMode == RoundModeType.MainEndless)
                    {
                        allRounds.Add(rounds[i]);
                    }
                }
                allRounds.Sort((a, b) => a.RoundIndex.CompareTo(b.RoundIndex));
            }
            if (allRounds.Count > 0)
            {
                currentRoundData = allRounds[0];
            }
        }

        public void LoadRoundData(RoundDataSO data)
        {
            if (data != null && data.RoundMode == RoundModeType.Dungeon) return;
            currentRoundData = data;
            if (data != null && !allRounds.Contains(data))
            {
                allRounds.Add(data);
                allRounds.Sort((a, b) => a.RoundIndex.CompareTo(b.RoundIndex));
            }
        }

        private RoundDataSO ResolveRoundData(int roundNumber)
        {
            if (IsDungeonMode && ActiveDungeonData != null) return ActiveDungeonData;
            if (allRounds.Count > 0)
            {
                for (int i = 0; i < allRounds.Count; i++)
                {
                    if (allRounds[i].RoundIndex == roundNumber) return allRounds[i];
                }
                // Round 16+: reuse the last configured Round (Round_15), only scaling monster levels via MonsterStatCurveSO
                return allRounds[allRounds.Count - 1];
            }
            return currentRoundData;
        }

        public void StartRound(int roundNumber = 1)
        {
            IsDungeonMode = false;
            ActiveDungeonData = null;
            StartRoundAtWave(roundNumber, 1);
        }

        public void StartRoundAtWave(int roundNumber, int waveNumber)
        {
            IsDungeonMode = false;
            ActiveDungeonData = null;
            currentRound = Mathf.Max(1, roundNumber);
            currentWave = Mathf.Clamp(waveNumber, 1, WAVES_PER_ROUND);
            checkpointRound = currentRound;
            HighestMainRoundReached = Mathf.Max(HighestMainRoundReached, currentRound);

            StartCurrentWave();
        }

        public void StartDungeon(RoundDataSO dungeonData, DungeonDifficultyTier difficulty)
        {
            if (dungeonData == null) return;
            IsDungeonMode = true;
            ActiveDungeonData = dungeonData;
            ActiveDungeonDifficulty = difficulty;
            currentRoundData = dungeonData;
            currentWave = 1;
            StartCurrentWave();
        }

        public void StartCurrentWave()
        {
            isWaveInProgress = true;
            isSubWaveTransitioning = false;
            currentSubWaveIndex = 0;
            currentRoundData = ResolveRoundData(currentRound);
            int maxWaves = TotalWavesInActiveMode;
            if (currentWave > maxWaves) currentWave = 1;
            if (monsterStatCurve == null)
            {
                monsterStatCurve = Resources.Load<MonsterStatCurveSO>("GameData/MonsterStatCurve");
            }
            activeWaveData = GetWaveData(currentWave);
            if (battleField != null)
            {
                if (IsDungeonMode && ActiveDungeonData != null)
                {
                    battleField.SetDifficultyContext(
                        EffectiveScaleRound,
                        currentWave,
                        monsterStatCurve,
                        ActiveDungeonData.CustomHpMultiplier,
                        ActiveDungeonData.CustomAtkMultiplier,
                        ActiveDungeonData.CustomDefMultiplier,
                        ActiveDungeonData.CustomExpMultiplier,
                        ActiveDungeonData.CustomGoldMultiplier);
                }
                else
                {
                    battleField.SetDifficultyContext(currentRound, currentWave, monsterStatCurve);
                }
            }
            if (waveSpawner != null)
            {
                waveSpawner.SetActiveRound(currentRoundData, currentRound);
                waveSpawner.ConfigureWaveTrickle(activeWaveData);
            }

            StartCurrentSubWave();

            OnWaveStarted?.Invoke(IsDungeonMode ? EffectiveScaleRound : currentRound, currentWave);
            CombatEventBus.TriggerWaveStarted(new WaveEventContext
            {
                RoundIndex = currentRound,
                WaveIndex = currentWave,
                TotalWaves = TotalWavesInActiveMode,
                EnemiesRemaining = battleField != null ? battleField.GetAllLivingEnemies().Count : 0
            });
        }

        private void StartCurrentSubWave()
        {
            if (activeWaveData == null) activeWaveData = GetWaveData(currentWave);
            var subWave = activeWaveData.GetSubWave(currentSubWaveIndex);
            if (waveSpawner != null)
            {
                waveSpawner.SetActiveRound(currentRoundData, currentRound);
                waveSpawner.SetActiveEquipmentPool(ActiveEquipmentPool);
                waveSpawner.StartSubWave(subWave);
            }
            OnSubWaveStarted?.Invoke(currentRound, currentWave, CurrentSubWaveNumber);
        }

        private WaveDataSO GetWaveData(int waveIndex)
        {
            var rData = ResolveRoundData(currentRound);
            if (rData != null && rData.Waves != null && waveIndex - 1 >= 0 && waveIndex - 1 < rData.Waves.Count)
            {
                return rData.Waves[waveIndex - 1];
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

            if (IsDungeonMode)
            {
                int totalWaves = TotalWavesInActiveMode;
                if (currentWave >= totalWaves)
                {
                    OnDungeonCleared?.Invoke(ActiveDungeonData, ActiveDungeonDifficulty);
                    return;
                }

                currentWave++;
                if (autoAdvanceWaves)
                {
                    waveAdvanceTimer = waveClearDelay;
                }
                return;
            }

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
                HighestMainRoundReached = Mathf.Max(HighestMainRoundReached, currentRound);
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

            if (battleField != null)
            {
                battleField.ClearAllEntities();
            }

            if (IsDungeonMode)
            {
                OnDungeonDefeated?.Invoke(ActiveDungeonData, ActiveDungeonDifficulty);
                return;
            }

            OnPlayerDefeated?.Invoke();

            // Revert to Checkpoint: Wave 1 of current checkpoint round
            currentRound = checkpointRound;
            currentWave = 1;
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
