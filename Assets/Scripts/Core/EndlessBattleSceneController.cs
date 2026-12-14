using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Inventory;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Progression;
using EndlessBattle.Data.ScriptableObjects.Visuals;
using EndlessBattle.Persistence;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Progression.Player;
using EndlessBattle.Progression.Waves;
using EndlessBattle.UI.Floating;
using EndlessBattle.UI.HUD;
using EndlessBattle.UI.Inventory;
using EndlessBattle.UI.Talents;
using EndlessBattle.UI.Windows;
using EndlessBattle.Visuals;

namespace EndlessBattle.Core
{
    public enum BattleFlowState
    {
        WaveIntroWalk,
        SubWaveEntering,
        Fighting,
        SubWaveTransitionWalk,
        WaveOutroWalk
    }

    /// <summary>
    /// Master gameplay loop controller for Portrait 9:16 Gameplay.unity.
    /// Orchestrates 6-state Sub-Wave Choreography, 12-layer Parallax Forest,
    /// WeaponCastShowcase, solid-white + VFX_HeartLost death lock, and TravelBook UI.
    /// </summary>
    public class EndlessBattleSceneController : MonoBehaviour
    {
        private class EnteringEnemyInfo
        {
            public CombatEntity Entity;
            public Vector3 TargetPos;
            public float Speed;
            public SpriteSheetAnimator Animator;
        }

        [Header("Prefabs")]
        [SerializeField] private GameObject playerPrefab;
        [SerializeField] private GameObject defaultEnemyPrefab;
        [SerializeField] private EntityHealthBarUI healthBarPrefab;

        [Header("Core Systems (Optional - Auto-resolved if null)")]
        [SerializeField] private BattleFieldManager battleField;
        [SerializeField] private PlayerProgression playerProgression;
        [SerializeField] private TalentTreeManager talentTreeManager;
        [SerializeField] private InventoryManager inventoryManager;
        [SerializeField] private WaveSpawner waveSpawner;
        [SerializeField] private RoundManager roundManager;
        [SerializeField] private GameSaveCoordinator saveCoordinator;
        [SerializeField] private VfxPoolManager vfxPoolManager;
        [SerializeField] private ParallaxForestController parallaxForest;
        [SerializeField] private WeaponCastShowcase weaponCastShowcase;

        [Header("UI References (Optional - Auto-resolved if null)")]
        [SerializeField] private BattleHUD battleHUD;
        [SerializeField] private CastProgressBar castProgressBar;
        [SerializeField] private EquipmentChainHUD equipmentChainHUD;
        [SerializeField] private TravelBookMenuUI travelBookMenuUI;
        [SerializeField] private DungeonMenuUI dungeonMenuUI;
        [SerializeField] private QueueViewerUI queueViewerUI;
        [SerializeField] private InventoryGridUI inventoryGridUI;
        [SerializeField] private TalentTreeUI talentTreeUI;
        [SerializeField] private DamageTextSpawner damageTextSpawner;
        [SerializeField] private Transform worldHealthBarContainer;

        [Header("Choreography Timing")]
        [SerializeField] private float heroWalkSpeed = 4.6f;
        [SerializeField] private float enemyBaseEntrySpeed = 5.2f;
        [SerializeField] private float subWaveWalkDuration = 2.0f;
        [SerializeField] private float deathFlashDuration = 0.65f;
        [SerializeField] private float heroReviveDelay = 1.25f;
        [SerializeField] private float enemyEntryAttackStagger = 0.30f;

        private CombatEntity heroEntity;
        private EquipmentDataSO[] loadedEquipments;
        private RewardChestSO[] loadedChests;
        private DungeonKeySO[] loadedKeys;
        private MonsterDataSO[] loadedMonsters;
        private RoundDataSO[] loadedRounds;
        private MonsterStatCurveSO loadedStatCurve;
        private readonly Dictionary<CombatEntity, EntityHealthBarUI> activeHealthBars = new Dictionary<CombatEntity, EntityHealthBarUI>();
        private readonly List<EnteringEnemyInfo> enteringEnemies = new List<EnteringEnemyInfo>();

        private BattleFlowState flowState = BattleFlowState.Fighting;
        private float queueRefreshTimer;
        private float flowTimer;
        private bool pendingRevive;
        private float reviveTimer;
        private BackgroundThemeSO appliedBackgroundTheme;

        public CombatEntity HeroEntity => heroEntity;
        public BattleFieldManager BattleField => battleField;
        public RoundManager RoundManager => roundManager;
        public InventoryManager InventoryManager => inventoryManager;
        public PlayerProgression PlayerProgression => playerProgression;
        public BattleFlowState FlowState => flowState;

        private void Awake()
        {
            SaveSlotSelection.ApplySettings();
            EnsureCoreComponents();
            LoadGameDataFromResources();
        }

        private void OnEnable()
        {
            CombatEventBus.SkillHitLanded += HandleSkillHitLanded;
        }

        private void OnDisable()
        {
            CombatEventBus.SkillHitLanded -= HandleSkillHitLanded;
        }

        private void Start()
        {
            InitializeHero();
            BindSubsystems();
            BindUI();
            StartOrLoadRun();
        }

        private void EnsureCoreComponents()
        {
            if (battleField == null) battleField = FindAnyObjectByType<BattleFieldManager>() ?? gameObject.AddComponent<BattleFieldManager>();
            if (playerProgression == null) playerProgression = FindAnyObjectByType<PlayerProgression>() ?? gameObject.AddComponent<PlayerProgression>();
            if (talentTreeManager == null) talentTreeManager = FindAnyObjectByType<TalentTreeManager>() ?? gameObject.AddComponent<TalentTreeManager>();
            if (inventoryManager == null) inventoryManager = FindAnyObjectByType<InventoryManager>() ?? gameObject.AddComponent<InventoryManager>();
            if (waveSpawner == null) waveSpawner = FindAnyObjectByType<WaveSpawner>() ?? gameObject.AddComponent<WaveSpawner>();
            if (roundManager == null) roundManager = FindAnyObjectByType<RoundManager>() ?? gameObject.AddComponent<RoundManager>();
            if (saveCoordinator == null) saveCoordinator = FindAnyObjectByType<GameSaveCoordinator>() ?? gameObject.AddComponent<GameSaveCoordinator>();
            if (vfxPoolManager == null) vfxPoolManager = FindAnyObjectByType<VfxPoolManager>();
            if (parallaxForest == null) parallaxForest = FindAnyObjectByType<ParallaxForestController>();
            if (weaponCastShowcase == null)
            {
                weaponCastShowcase = FindAnyObjectByType<WeaponCastShowcase>() ?? gameObject.AddComponent<WeaponCastShowcase>();
            }
            if (weaponCastShowcase != null && vfxPoolManager != null)
            {
                weaponCastShowcase.BindVfxPool(vfxPoolManager);
            }

            if (battleHUD == null) battleHUD = FindAnyObjectByType<BattleHUD>(FindObjectsInactive.Include);
            if (castProgressBar == null) castProgressBar = FindAnyObjectByType<CastProgressBar>(FindObjectsInactive.Include);
            if (equipmentChainHUD == null) equipmentChainHUD = FindAnyObjectByType<EquipmentChainHUD>(FindObjectsInactive.Include);
            if (travelBookMenuUI == null) travelBookMenuUI = FindAnyObjectByType<TravelBookMenuUI>(FindObjectsInactive.Include);
            if (dungeonMenuUI == null) dungeonMenuUI = FindAnyObjectByType<DungeonMenuUI>(FindObjectsInactive.Include);
            if (queueViewerUI == null) queueViewerUI = FindAnyObjectByType<QueueViewerUI>(FindObjectsInactive.Include);
            if (inventoryGridUI == null) inventoryGridUI = FindAnyObjectByType<InventoryGridUI>(FindObjectsInactive.Include);
            if (talentTreeUI == null) talentTreeUI = FindAnyObjectByType<TalentTreeUI>(FindObjectsInactive.Include);
            if (damageTextSpawner == null) damageTextSpawner = FindAnyObjectByType<DamageTextSpawner>(FindObjectsInactive.Include);

            battleField.CustomEnemyFactory = SpawnEnemyVisualPrefab;
            battleField.OnEntityDynamicallySpawned -= HandleDynamicMinionSpawned;
            battleField.OnEntityDynamicallySpawned += HandleDynamicMinionSpawned;
        }

        private void HandleDynamicMinionSpawned(CombatEntity minion)
        {
            if (minion == null) return;

            AttachHealthBar(minion);
            var showcase = minion.GetComponent<WeaponCastShowcase>() ?? minion.gameObject.AddComponent<WeaponCastShowcase>();
            Sprite fallbackWeapon = (loadedEquipments != null && loadedEquipments.Length > 0 && loadedEquipments[0] != null)
                ? loadedEquipments[0].Icon
                : null;
            showcase.BindToEntity(minion, vfxPoolManager, null, fallbackWeapon);

            if (!minion.IsPlayerSide)
            {
                minion.OnEntityDied -= HandleEnemyDiedLockSlot;
                minion.OnEntityDied += HandleEnemyDiedLockSlot;
            }

            if (minion.SkillQueue != null)
            {
                minion.SkillQueue.IsQueuePaused = flowState != BattleFlowState.Fighting;
            }
            var anim = minion.GetComponent<SpriteSheetAnimator>();
            if (anim != null) anim.RebindCombatEntity(minion);
        }

        private void LoadGameDataFromResources()
        {
            loadedEquipments = Resources.LoadAll<EquipmentDataSO>("GameData");
            loadedChests = Resources.LoadAll<RewardChestSO>("GameData");
            loadedKeys = Resources.LoadAll<DungeonKeySO>("GameData");
            loadedMonsters = Resources.LoadAll<MonsterDataSO>("GameData");
            loadedRounds = Resources.LoadAll<RoundDataSO>("GameData");
            loadedStatCurve = Resources.Load<MonsterStatCurveSO>("GameData/MonsterStatCurve");
        }

        private void InitializeHero()
        {
            var existingHeroGo = GameObject.FindWithTag("Player");
            if (existingHeroGo != null)
            {
                heroEntity = existingHeroGo.GetComponent<CombatEntity>();
            }

            if (heroEntity == null)
            {
                GameObject heroGo = playerPrefab != null
                    ? Instantiate(playerPrefab)
                    : new GameObject("Player");
                heroGo.name = "Player";
                heroGo.tag = "Player";
                heroEntity = heroGo.GetComponent<CombatEntity>() ?? heroGo.AddComponent<CombatEntity>();
            }

            heroEntity.InitializeAsHero(battleField);
            battleField.AssignPlayerEntity(PlayerSlotType.P_Center, heroEntity);

            var animator = heroEntity.GetComponent<SpriteSheetAnimator>();
            if (animator != null)
            {
                animator.SetFlipX(false);
                animator.RebindCombatEntity(heroEntity);
            }

            AttachHealthBar(heroEntity);
        }

        private void BindSubsystems()
        {
            playerProgression.BindHero(heroEntity);
            talentTreeManager.Bind(playerProgression, heroEntity);
            inventoryManager.Bind(heroEntity, playerProgression);
            waveSpawner.Bind(battleField);
            roundManager.Bind(battleField, waveSpawner, heroEntity, playerProgression);
            roundManager.AutoAdvanceWaves = true;

            if (loadedRounds != null && loadedRounds.Length > 0)
            {
                roundManager.LoadRounds(loadedRounds);
            }
            if (loadedStatCurve != null)
            {
                roundManager.SetStatCurve(loadedStatCurve);
            }

            saveCoordinator.Bind(playerProgression, inventoryManager, talentTreeManager, roundManager);
            saveCoordinator.ActiveSlotIndex = SaveSlotSelection.SelectedSlotIndex;

            waveSpawner.OnMonsterSpawned -= HandleMonsterSpawned;
            waveSpawner.OnMonsterSpawned += HandleMonsterSpawned;
            roundManager.OnWaveStarted -= HandleWaveStarted;
            roundManager.OnWaveStarted += HandleWaveStarted;
            roundManager.OnSubWaveStarted -= HandleSubWaveStarted;
            roundManager.OnSubWaveStarted += HandleSubWaveStarted;
            roundManager.OnSubWaveCleared -= HandleSubWaveCleared;
            roundManager.OnSubWaveCleared += HandleSubWaveCleared;
            roundManager.OnWaveCleared -= HandleWaveCleared;
            roundManager.OnWaveCleared += HandleWaveCleared;
            roundManager.OnRoundCleared -= HandleRoundCleared;
            roundManager.OnRoundCleared += HandleRoundCleared;
            roundManager.OnDungeonCleared -= HandleDungeonCleared;
            roundManager.OnDungeonCleared += HandleDungeonCleared;
            roundManager.OnDungeonDefeated -= HandleDungeonDefeated;
            roundManager.OnDungeonDefeated += HandleDungeonDefeated;
            roundManager.OnPlayerDefeated -= HandlePlayerDefeated;
            roundManager.OnPlayerDefeated += HandlePlayerDefeated;

            playerProgression.OnGoldChanged -= HandleGoldChanged;
            playerProgression.OnGoldChanged += HandleGoldChanged;
            playerProgression.OnExpChanged -= HandleExpChanged;
            playerProgression.OnExpChanged += HandleExpChanged;
            playerProgression.OnLevelUp -= HandleLevelUp;
            playerProgression.OnLevelUp += HandleLevelUp;

            if (heroEntity.SkillQueue != null)
            {
                heroEntity.SkillQueue.OnCastStarted -= HandleHeroCastStarted;
                heroEntity.SkillQueue.OnCastStarted += HandleHeroCastStarted;
                heroEntity.SkillQueue.OnCastCompleted -= HandleHeroCastCompleted;
                heroEntity.SkillQueue.OnCastCompleted += HandleHeroCastCompleted;
            }
            if (heroEntity.Loadout != null)
            {
                heroEntity.Loadout.OnLoadoutChanged -= RefreshQueueUI;
                heroEntity.Loadout.OnLoadoutChanged += RefreshQueueUI;
            }
        }

        private void BindUI()
        {
            if (castProgressBar != null) castProgressBar.BindEntity(heroEntity);
            if (equipmentChainHUD != null) equipmentChainHUD.Bind(inventoryManager, heroEntity.Loadout, heroEntity.SkillQueue);
            if (travelBookMenuUI != null)
            {
                travelBookMenuUI.Bind(heroEntity, playerProgression, inventoryManager, talentTreeManager);
                travelBookMenuUI.OnManualSaveRequested -= HandleManualSaveRequested;
                travelBookMenuUI.OnManualSaveRequested += HandleManualSaveRequested;
            }
            if (dungeonMenuUI != null)
            {
                dungeonMenuUI.Bind(this, roundManager, playerProgression, inventoryManager);
            }
            if (inventoryGridUI != null) inventoryGridUI.BindManager(inventoryManager, heroEntity.Loadout, playerProgression);
            if (talentTreeUI != null) talentTreeUI.Bind(talentTreeManager, playerProgression);

            if (battleHUD != null)
            {
                battleHUD.BindHero(heroEntity);
                battleHUD.UpdateGold(playerProgression.Gold);
                battleHUD.UpdateExp(playerProgression.CurrentExp, PlayerProgression.ExpRequiredForLevel(playerProgression.CurrentLevel), playerProgression.CurrentLevel);
            }
        }

        private void HandleManualSaveRequested()
        {
            saveCoordinator?.SaveActiveSlot();
        }

        private void StartOrLoadRun()
        {
            int slot = SaveSlotSelection.SelectedSlotIndex;
            bool isDungeon = SaveSlotSelection.LaunchMode == RoundModeType.Dungeon;

            if (!SaveSlotSelection.IsNewGame && saveCoordinator.SaveService.HasSave(slot))
            {
                if (saveCoordinator.LoadGame(slot, !isDungeon))
                {
                    RestoreInventoryFromSave(slot);
                    heroEntity.RecalculateStats();
                    heroEntity.Health.Initialize(heroEntity.TotalStats.MaxHP);

                    if (isDungeon)
                    {
                        var dungeon = FindDungeonById(SaveSlotSelection.SelectedDungeonRoundId);
                        if (dungeon != null)
                        {
                            if (parallaxForest != null && dungeon.BackgroundTheme != null)
                            {
                                parallaxForest.ApplyBackgroundTheme(dungeon.BackgroundTheme);
                                appliedBackgroundTheme = dungeon.BackgroundTheme;
                            }
                            roundManager.StartDungeon(dungeon, SaveSlotSelection.SelectedDungeonDifficulty);
                            RefreshQueueUI();
                            BeginWaveIntroWalk();
                            return;
                        }
                    }

                    ApplyMainRoundTheme();
                    RefreshQueueUI();
                    BeginWaveIntroWalk();
                    return;
                }
            }

            GrantStarterLoadout();
            SaveSlotSelection.IsNewGame = false;
            if (isDungeon)
            {
                var dungeon = FindDungeonById(SaveSlotSelection.SelectedDungeonRoundId);
                if (dungeon != null)
                {
                    if (parallaxForest != null && dungeon.BackgroundTheme != null)
                    {
                        parallaxForest.ApplyBackgroundTheme(dungeon.BackgroundTheme);
                    }
                    roundManager.StartDungeon(dungeon, SaveSlotSelection.SelectedDungeonDifficulty);
                    saveCoordinator?.SaveActiveSlot();
                    BeginWaveIntroWalk();
                    RefreshQueueUI();
                    return;
                }
            }

            ApplyMainRoundTheme();
            roundManager.StartRound(1);
            saveCoordinator?.SaveActiveSlot();
            BeginWaveIntroWalk();
            RefreshQueueUI();
        }

        private RoundDataSO FindDungeonById(string dungeonId)
        {
            if (loadedRounds == null) return null;
            RoundDataSO firstDungeon = null;
            for (int i = 0; i < loadedRounds.Length; i++)
            {
                var r = loadedRounds[i];
                if (r == null || r.RoundMode != RoundModeType.Dungeon) continue;
                if (firstDungeon == null) firstDungeon = r;
                if (!string.IsNullOrEmpty(dungeonId) && r.RoundId == dungeonId) return r;
            }
            return firstDungeon;
        }

        private BackgroundThemeSO ResolveMainRoundTheme()
        {
            BackgroundThemeSO targetTheme = roundManager != null && roundManager.CurrentRoundData != null
                ? roundManager.CurrentRoundData.BackgroundTheme
                : null;

            if (targetTheme == null && loadedRounds != null)
            {
                int targetRound = roundManager != null ? roundManager.CurrentRound : 1;
                RoundDataSO bestFallback = null;
                for (int i = 0; i < loadedRounds.Length; i++)
                {
                    var r = loadedRounds[i];
                    if (r == null || r.RoundMode != RoundModeType.MainEndless || r.BackgroundTheme == null) continue;
                    if (r.RoundIndex == targetRound)
                    {
                        bestFallback = r;
                        break;
                    }
                    if (r.RoundIndex < targetRound && (bestFallback == null || r.RoundIndex > bestFallback.RoundIndex))
                    {
                        bestFallback = r;
                    }
                    else if (bestFallback == null)
                    {
                        bestFallback = r;
                    }
                }
                if (bestFallback != null) targetTheme = bestFallback.BackgroundTheme;
            }
            return targetTheme;
        }

        private void ApplyMainRoundTheme()
        {
            if (parallaxForest == null) return;
            BackgroundThemeSO targetTheme = ResolveMainRoundTheme();
            if (targetTheme != null && targetTheme != appliedBackgroundTheme)
            {
                parallaxForest.ApplyBackgroundTheme(targetTheme);
                appliedBackgroundTheme = targetTheme;
            }
        }

        private void GrantStarterLoadout()
        {
            if (loadedEquipments == null || loadedEquipments.Length == 0) return;

            int equippedWeight = 0;
            int maxWeight = heroEntity.TotalStats.MaxWeightCapacity;
            int maxSlots = heroEntity.TotalStats.MaxEquipmentSlots;
            int equippedCount = 0;

            for (int i = 0; i < loadedEquipments.Length; i++)
            {
                if (equippedCount >= maxSlots) break;

                var eq = loadedEquipments[i];
                if (eq == null || eq.OwnerScope == EquipmentOwnerScope.EnemyOnly) continue;
                if (equippedWeight + eq.Weight > maxWeight) continue;

                var item = EquipmentGenerator.Generate(eq, 1, 1);
                if (item == null) continue;

                if (inventoryManager.AddItem(item))
                {
                    if (inventoryManager.EquipItem(item.InstanceId))
                    {
                        equippedWeight += eq.Weight;
                        equippedCount++;
                    }
                }
            }
        }

        private void RestoreInventoryFromSave(int slot)
        {
            var data = saveCoordinator.SaveService.Load(slot);
            if (data == null || loadedEquipments == null) return;

            if (data.PlayerStats != null)
            {
                playerProgression.SetBossChests(data.PlayerStats.PendingBossChests);
            }

            var lookup = new Dictionary<string, EquipmentDataSO>();
            for (int i = 0; i < loadedEquipments.Length; i++)
            {
                if (loadedEquipments[i] != null)
                {
                    lookup[loadedEquipments[i].EquipmentId] = loadedEquipments[i];
                }
            }

            var chestLookup = new Dictionary<string, RewardChestSO>();
            if (loadedChests != null)
            {
                for (int i = 0; i < loadedChests.Length; i++)
                {
                    if (loadedChests[i] != null) chestLookup[loadedChests[i].ChestId] = loadedChests[i];
                }
            }

            var keyLookup = new Dictionary<string, DungeonKeySO>();
            if (loadedKeys != null)
            {
                for (int i = 0; i < loadedKeys.Length; i++)
                {
                    if (loadedKeys[i] != null) keyLookup[loadedKeys[i].KeyId] = loadedKeys[i];
                }
            }

            var equippedIds = new HashSet<string>();
            if (data.EquippedItems != null)
            {
                for (int i = 0; i < data.EquippedItems.Count; i++)
                {
                    if (data.EquippedItems[i] != null && !string.IsNullOrEmpty(data.EquippedItems[i].InstanceId))
                    {
                        equippedIds.Add(data.EquippedItems[i].InstanceId);
                    }
                }
            }

            inventoryManager.Clear();
            var pendingEquip = new List<InventoryItem>();
            if (data.Inventory != null)
            {
                for (int i = 0; i < data.Inventory.Count; i++)
                {
                    var dto = data.Inventory[i];
                    if (dto == null) continue;

                    InventoryItemKind kind = dto.ItemKind.HasValue ? (InventoryItemKind)dto.ItemKind.Value : InventoryItemKind.Equipment;
                    string assetId = !string.IsNullOrEmpty(dto.ItemAssetId) ? dto.ItemAssetId : dto.EquipmentId;

                    if (kind == InventoryItemKind.RewardChest)
                    {
                        if (!string.IsNullOrEmpty(assetId) && chestLookup.TryGetValue(assetId, out var chestData))
                        {
                            inventoryManager.AddItem(InventoryItem.FromDTO(dto, null, chestData, null));
                        }
                        continue;
                    }

                    if (kind == InventoryItemKind.DungeonKey)
                    {
                        if (!string.IsNullOrEmpty(assetId) && keyLookup.TryGetValue(assetId, out var keyData))
                        {
                            inventoryManager.AddItem(InventoryItem.FromDTO(dto, null, null, keyData));
                        }
                        continue;
                    }

                    if (!string.IsNullOrEmpty(dto.EquipmentId) && lookup.TryGetValue(dto.EquipmentId, out var eqData))
                    {
                        var restored = InventoryItem.FromDTO(dto, eqData);
                        if (equippedIds.Contains(restored.InstanceId))
                        {
                            pendingEquip.Add(restored);
                        }
                        else
                        {
                            inventoryManager.AddItem(restored);
                        }
                    }
                }
            }

            for (int i = 0; i < pendingEquip.Count; i++)
            {
                if (inventoryManager.AddItem(pendingEquip[i]))
                {
                    inventoryManager.EquipItem(pendingEquip[i].InstanceId);
                }
            }

            // Safety fallback for legacy saves that predated equipped-item DTO persistence
            if (inventoryManager.EquippedItems.Count == 0)
            {
                for (int i = 0; i < inventoryManager.Storage.Count; i++)
                {
                    var st = inventoryManager.Storage[i];
                    if (st != null && inventoryManager.EquipItem(st.InstanceId))
                    {
                        if (inventoryManager.EquippedItems.Count >= heroEntity.TotalStats.MaxEquipmentSlots) break;
                    }
                }
                if (inventoryManager.EquippedItems.Count == 0)
                {
                    GrantStarterLoadout();
                }
            }
        }

        private GameObject SpawnEnemyVisualPrefab(MonsterDataSO data)
        {
            // 100% Data-Driven: MonsterDataSO owns its own VisualPrefab & VisualScaleMultiplier.
            GameObject prefab = data != null && data.VisualPrefab != null ? data.VisualPrefab : defaultEnemyPrefab;

            GameObject go = prefab != null ? Instantiate(prefab) : new GameObject("Enemy");
            if (data != null && Mathf.Abs(data.VisualScaleMultiplier - 1f) > 0.01f)
            {
                go.transform.localScale *= data.VisualScaleMultiplier;
            }
            var anim = go.GetComponent<SpriteSheetAnimator>();
            if (anim == null) anim = go.AddComponent<SpriteSheetAnimator>();
            if (data != null && data.VisualPrefab == null && data.Sprite != null)
            {
                var sr = go.GetComponent<SpriteRenderer>();
                if (sr == null) sr = go.GetComponentInChildren<SpriteRenderer>();
                if (sr == null) sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = data.Sprite;
                var single = new[] { data.Sprite };
                anim.SetClips(single, single, single, single, single);
            }
            if (anim != null)
            {
                anim.SetFlipX(true);
                anim.SetFlying(data != null && (data.PreferredTier == SlotTier.High || data.PreferredTier == SlotTier.SuperHigh));
            }
            return go;
        }

        private void HandleMonsterSpawned(CombatEntity monster)
        {
            if (monster == null) return;

            AttachHealthBar(monster);
            monster.OnEntityDied -= HandleEnemyDiedLockSlot;
            monster.OnEntityDied += HandleEnemyDiedLockSlot;

            // Place off-screen right with staggered variance and walk/fly to centered footprint slot
            Vector3 targetPos = battleField.GetEnemySpawnWorldPosition(monster.MonsterData, monster.SlotIndex);
            float staggerOffset = Random.Range(0.3f, 1.4f);
            monster.transform.position = new Vector3(6.2f + staggerOffset, targetPos.y, targetPos.z);

            var anim = monster.GetComponent<SpriteSheetAnimator>();
            if (anim != null) anim.SetMoving(true);

            // Unified weapon showcase above Enemy head (same system as Hero!)
            var enemyShowcase = monster.GetComponent<WeaponCastShowcase>();
            if (enemyShowcase == null) enemyShowcase = monster.gameObject.AddComponent<WeaponCastShowcase>();
            Sprite fallbackWeapon = (loadedEquipments != null && loadedEquipments.Length > 0 && loadedEquipments[0] != null)
                ? loadedEquipments[0].Icon
                : null;
            enemyShowcase.BindToEntity(monster, vfxPoolManager, null, fallbackWeapon);

            if (monster.SkillQueue != null)
            {
                monster.SkillQueue.IsQueuePaused = true;
            }

            enteringEnemies.Add(new EnteringEnemyInfo
            {
                Entity = monster,
                TargetPos = targetPos,
                Speed = enemyBaseEntrySpeed + Random.Range(-0.6f, 0.9f),
                Animator = anim
            });

            if (flowState == BattleFlowState.Fighting || flowState == BattleFlowState.WaveIntroWalk || flowState == BattleFlowState.SubWaveTransitionWalk)
            {
                flowState = BattleFlowState.SubWaveEntering;
                SetAllQueuesPaused(true);
            }
        }

        private void HandleEnemyDiedLockSlot(CombatEntity enemy)
        {
            if (enemy == null) return;
            battleField.BeginEnemyDeath(enemy);
            TryGrantEnemyEquipmentDrop(enemy);

            // Pause hero queue & cancel any mid-air cast immediately when the last living enemy dies
            // so CastProgressBar and ActingHighlight never freeze mid-cast during wave transitions!
            if (battleField.GetAllLivingEnemies().Count == 0 && heroEntity != null && heroEntity.SkillQueue != null)
            {
                heroEntity.SkillQueue.IsQueuePaused = true;
                heroEntity.SkillQueue.CancelActiveCastAndReturnReady();
                weaponCastShowcase?.Hide();
                RefreshQueueUI();
            }

            var anim = enemy.GetComponent<SpriteSheetAnimator>();
            if (anim != null)
            {
                anim.PlayDeathFlash(deathFlashDuration);
            }

            if (vfxPoolManager != null)
            {
                vfxPoolManager.SpawnVfx("heartlost", enemy.GetCenterPosition(), Color.white, 1.35f, false, 30);
            }

            StartCoroutine(CompleteEnemyDeathAfterDelay(enemy, deathFlashDuration));
        }

        private IEnumerator CompleteEnemyDeathAfterDelay(CombatEntity enemy, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (enemy != null && battleField != null)
            {
                battleField.CompleteEnemyDeath(enemy);
                roundManager?.CheckWaveStatus();
            }
        }

        private void BeginWaveIntroWalk()
        {
            if (heroEntity == null) return;
            flowState = BattleFlowState.WaveIntroWalk;
            SetAllQueuesPaused(true);

            Vector3 slotPos = battleField.GetPlayerSlotPosition(PlayerSlotType.P_Center);
            heroEntity.transform.position = new Vector3(-6.0f, slotPos.y, slotPos.z);

            var anim = heroEntity.GetComponent<SpriteSheetAnimator>();
            if (anim != null) anim.SetMoving(true);
        }

        private void HandleWaveStarted(int round, int wave)
        {
            if (roundManager != null && !roundManager.IsDungeonMode)
            {
                ApplyMainRoundTheme();
            }
            BeginWaveIntroWalk();
        }

        private void HandleSubWaveStarted(int round, int wave, int subWave)
        {
            if (parallaxForest != null) parallaxForest.SetScrolling(false);
            var anim = heroEntity != null ? heroEntity.GetComponent<SpriteSheetAnimator>() : null;
            if (anim != null) anim.SetMoving(false);
            if (battleHUD != null && roundManager != null)
            {
                battleHUD.UpdateSubWaveLabel(round, wave, subWave, roundManager.TotalSubWaves);
            }
        }

        private void HandleSubWaveCleared(int round, int wave, int clearedSubWave)
        {
            flowState = BattleFlowState.SubWaveTransitionWalk;
            flowTimer = subWaveWalkDuration;
            SetAllQueuesPaused(true);

            var anim = heroEntity != null ? heroEntity.GetComponent<SpriteSheetAnimator>() : null;
            if (anim != null) anim.SetMoving(true);

            if (parallaxForest != null)
            {
                parallaxForest.ScrollForDuration(subWaveWalkDuration);
            }
        }

        private void AttachHealthBar(CombatEntity entity)
        {
            if (entity == null || healthBarPrefab == null) return;
            if (activeHealthBars.TryGetValue(entity, out var existing) && existing != null)
            {
                existing.Bind(entity, entity.EntityName, entity.IsPlayerSide);
                existing.gameObject.SetActive(true);
                return;
            }

            Transform parent = worldHealthBarContainer != null ? worldHealthBarContainer : transform;
            var bar = Instantiate(healthBarPrefab, parent);
            bar.Bind(entity, entity.EntityName, entity.IsPlayerSide);
            activeHealthBars[entity] = bar;
            entity.OnEntityDied -= HandleEntityDiedCleanupHealthBar;
            entity.OnEntityDied += HandleEntityDiedCleanupHealthBar;
        }

        private void HandleEntityDiedCleanupHealthBar(CombatEntity entity)
        {
            if (entity != null && activeHealthBars.TryGetValue(entity, out var bar) && bar != null)
            {
                if (!entity.IsHero)
                {
                    bar.gameObject.SetActive(false);
                }
            }
        }

        private void HandleSkillHitLanded(SkillHitContext ctx)
        {
            CombatEventBus.TriggerDamageDealt(ctx.DamageResult);
        }

        private void HandleWaveCleared(int round, int wave)
        {
            flowState = BattleFlowState.WaveOutroWalk;
            SetAllQueuesPaused(true);
            ClearPlayerSummons();

            var anim = heroEntity != null ? heroEntity.GetComponent<SpriteSheetAnimator>() : null;
            if (anim != null) anim.SetMoving(true);

            // Don't overwrite Dungeon Clear reward banner when clearing the final wave of a Dungeon!
            if (roundManager != null && roundManager.IsDungeonMode && wave >= roundManager.TotalWavesInActiveMode)
            {
                return;
            }

            saveCoordinator?.SaveActiveSlot();
            if (battleHUD != null)
            {
                battleHUD.ShowStatusBanner($"Hoàn thành Wave {wave}!", new Color(1f, 0.88f, 0.35f, 1f), 1.6f);
            }
        }

        private void HandleDungeonCleared(RoundDataSO dungeon, DungeonDifficultyTier difficulty)
        {
            SetAllQueuesPaused(true);
            string rewardMsg = "";
            if (dungeon != null)
            {
                if (dungeon.CompletionBonusGold > 0 && playerProgression != null)
                {
                    playerProgression.AddGold(dungeon.CompletionBonusGold);
                    rewardMsg += $"+{dungeon.CompletionBonusGold} Vàng";
                }
                if (dungeon.CompletionChest != null && inventoryManager != null)
                {
                    for (int i = 0; i < dungeon.CompletionChestCount; i++)
                    {
                        inventoryManager.AddItem(new InventoryItem(dungeon.CompletionChest));
                    }
                    rewardMsg += (rewardMsg.Length > 0 ? " & " : "") + $"{dungeon.CompletionChestCount}x {dungeon.CompletionChest.ChestName}";
                }
            }

            saveCoordinator?.SaveActiveSlot();
            SaveSlotSelection.ResetToMainEndless();

            if (battleHUD != null)
            {
                battleHUD.ShowStatusBanner(
                    $"CHIẾN THẮNG PHỤ BẢN!\nNhận: {rewardMsg}\n(Mở rương tại Sổ Tay)",
                    new Color(1f, 0.90f, 0.32f, 1f),
                    2.6f);
            }
            StartCoroutine(ReturnToMainWaveAfterDelay(2.7f));
        }

        private void HandleDungeonDefeated(RoundDataSO dungeon, DungeonDifficultyTier difficulty)
        {
            SetAllQueuesPaused(true);
            bool lostKey = SaveSlotSelection.DungeonKeyConsumedOnEntry;
            saveCoordinator?.SaveActiveSlot();
            SaveSlotSelection.ResetToMainEndless();

            if (battleHUD != null)
            {
                string msg = lostKey
                    ? "Thất bại Phụ Bản! Mất chìa khóa — Quay về Vòng chính..."
                    : "Thất bại Phụ Bản! Quay về Vòng chính...";
                battleHUD.ShowStatusBanner(msg, new Color(1f, 0.38f, 0.35f, 1f), 2.5f);
            }
            StartCoroutine(ReturnToMainWaveAfterDelay(2.6f));
        }

        private IEnumerator ReturnToMainWaveAfterDelay(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            ExitDungeonToMainWave();
        }

        private void ResetBattlefieldForModeTransition(BackgroundThemeSO targetTheme)
        {
            StopAllCoroutines();
            Time.timeScale = 1f;
            SetAllQueuesPaused(true);

            enteringEnemies.Clear();
            flowState = BattleFlowState.WaveIntroWalk;
            flowTimer = 0f;
            pendingRevive = false;
            reviveTimer = 0f;
            queueRefreshTimer = 0f;
            weaponCastShowcase?.Hide();

            waveSpawner?.StopSpawning();
            ClearPlayerSummons();
            battleField?.ClearAllEntities();

            heroEntity.RecalculateStats();
            heroEntity.Health.Initialize(heroEntity.TotalStats.MaxHP);
            battleField?.AssignPlayerEntity(PlayerSlotType.P_Center, heroEntity);
            var heroAnim = heroEntity.GetComponent<SpriteSheetAnimator>();
            if (heroAnim != null) heroAnim.Revive();
            if (heroEntity.SkillQueue != null && heroEntity.Loadout != null)
            {
                heroEntity.SkillQueue.SyncWithLoadout(heroEntity.Loadout.GetGrantedSkillEntries());
            }

            if (parallaxForest != null && targetTheme != null)
            {
                parallaxForest.ApplyBackgroundTheme(targetTheme);
                appliedBackgroundTheme = targetTheme;
            }
        }

        public void EnterDungeonFromGameplay(RoundDataSO dungeon, DungeonDifficultyTier difficulty, bool keyConsumed)
        {
            if (dungeon == null || roundManager == null || heroEntity == null) return;

            saveCoordinator?.SaveActiveSlot();
            ResetBattlefieldForModeTransition(dungeon.BackgroundTheme);

            SaveSlotSelection.LaunchMode = RoundModeType.Dungeon;
            SaveSlotSelection.SelectedDungeonRoundId = dungeon.RoundId;
            SaveSlotSelection.SelectedDungeonDifficulty = difficulty;
            SaveSlotSelection.DungeonKeyConsumedOnEntry = keyConsumed;

            roundManager.StartDungeon(dungeon, difficulty);
            RefreshQueueUI();
            BeginWaveIntroWalk();

            if (battleHUD != null)
            {
                int eqLv = RoundDataSO.GetTargetHeroLevelForDifficulty(difficulty);
                battleHUD.ShowStatusBanner(
                    $"PHỤ BẢN: {dungeon.RoundDisplayName} (Lv.{eqLv})",
                    new Color(0.85f, 0.60f, 1f, 1f),
                    2.2f);
            }
        }

        public void ExitDungeonToMainWave()
        {
            if (roundManager == null || heroEntity == null) return;

            SaveSlotSelection.ResetToMainEndless();
            int r = Mathf.Max(1, roundManager.CurrentRound);
            int w = Mathf.Clamp(roundManager.CurrentWave, 1, RoundManager.WAVES_PER_ROUND);
            ResetBattlefieldForModeTransition(ResolveMainRoundTheme());

            roundManager.StartRoundAtWave(r, w);
            // Re-apply in case CurrentRoundData updated to a round with a different theme
            if (parallaxForest != null)
            {
                BackgroundThemeSO activeMainTheme = ResolveMainRoundTheme();
                if (activeMainTheme != null && activeMainTheme != appliedBackgroundTheme)
                {
                    parallaxForest.ApplyBackgroundTheme(activeMainTheme);
                    appliedBackgroundTheme = activeMainTheme;
                }
            }
            saveCoordinator?.SaveActiveSlot();

            RefreshQueueUI();
            BeginWaveIntroWalk();
        }

        private void TryGrantEnemyEquipmentDrop(CombatEntity enemy)
        {
            if (enemy == null || enemy.MonsterData == null || enemy.Loadout == null || inventoryManager == null) return;
            if (enemy.MonsterData.EffectiveRole != MonsterRole.Normal) return;
            if (Random.value > enemy.MonsterData.EquipmentDropChance) return;

            var infos = enemy.Loadout.GetEquippedItemInfos();
            var sharedCandidates = new List<EquipmentLoadout.EquippedItemInfo>();
            for (int i = 0; i < infos.Count; i++)
            {
                if (infos[i].Data != null && infos[i].Data.OwnerScope == EquipmentOwnerScope.Shared)
                {
                    sharedCandidates.Add(infos[i]);
                }
            }
            if (sharedCandidates.Count == 0) return;

            var chosen = sharedCandidates[Random.Range(0, sharedCandidates.Count)];
            int heroLvl = playerProgression != null ? playerProgression.CurrentLevel : 1;
            int curRound = roundManager != null ? roundManager.CurrentRound : 1;
            int itemLvl = MonsterStatCurveSO.CalculateDropItemLevel(heroLvl, curRound);
            var drop = EquipmentGenerator.Generate(chosen.Data, itemLvl, 1, chosen.EffectiveElement);
            if (drop != null && inventoryManager.AddItem(drop))
            {
                saveCoordinator?.SaveActiveSlot();
            }
        }

        private EquipmentDataSO PickWaveRewardEquipment()
        {
            var candidates = new List<EquipmentDataSO>();
            var activePool = roundManager != null ? roundManager.ActiveEquipmentPool : null;
            if (activePool != null)
            {
                for (int i = 0; i < activePool.Count; i++)
                {
                    if (activePool[i] != null && activePool[i].OwnerScope != EquipmentOwnerScope.EnemyOnly)
                    {
                        candidates.Add(activePool[i]);
                    }
                }
            }

            if (candidates.Count == 0 && loadedEquipments != null)
            {
                for (int i = 0; i < loadedEquipments.Length; i++)
                {
                    if (loadedEquipments[i] != null && loadedEquipments[i].OwnerScope != EquipmentOwnerScope.EnemyOnly)
                    {
                        candidates.Add(loadedEquipments[i]);
                    }
                }
            }

            return candidates.Count > 0 ? candidates[Random.Range(0, candidates.Count)] : null;
        }

        private void ClearPlayerSummons()
        {
            if (battleField == null) return;
            var front = battleField.GetPlayerSlotEntity(PlayerSlotType.P_Front);
            if (front != null && !front.IsHero) Destroy(front.gameObject);
            var back = battleField.GetPlayerSlotEntity(PlayerSlotType.P_Back);
            if (back != null && !back.IsHero) Destroy(back.gameObject);
        }

        private void HandleRoundCleared(int clearedRound)
        {
            if (roundManager != null && roundManager.CurrentRoundData != null && roundManager.CurrentRoundData.BossDropKey != null && inventoryManager != null)
            {
                inventoryManager.AddItem(new InventoryItem(roundManager.CurrentRoundData.BossDropKey, 1));
            }
            saveCoordinator.SaveActiveSlot();
        }

        private void HandlePlayerDefeated()
        {
            pendingRevive = true;
            reviveTimer = heroReviveDelay;
            enteringEnemies.Clear();

            if (parallaxForest != null)
            {
                parallaxForest.SetScrolling(false);
            }

            foreach (var kvp in activeHealthBars)
            {
                if (kvp.Value != null && (kvp.Key == null || kvp.Key != heroEntity))
                {
                    kvp.Value.gameObject.SetActive(false);
                }
            }

            weaponCastShowcase?.Hide();
            if (battleHUD != null && roundManager != null)
            {
                battleHUD.ShowStatusBanner(
                    $"Thất bại! Hồi sinh tại Vòng {roundManager.CheckpointRound}...",
                    new Color(1f, 0.42f, 0.38f, 1f),
                    heroReviveDelay + 0.4f);
            }
        }

        private void Update()
        {
            if (pendingRevive)
            {
                reviveTimer -= Time.deltaTime;
                if (reviveTimer <= 0f)
                {
                    pendingRevive = false;
                    ReviveHeroAndRestartCheckpoint();
                }
            }

            UpdateFlowChoreography();

            queueRefreshTimer += Time.deltaTime;
            if (queueRefreshTimer >= 0.15f)
            {
                queueRefreshTimer = 0f;
                RefreshQueueUI();
            }
        }

        private void UpdateFlowChoreography()
        {
            switch (flowState)
            {
                case BattleFlowState.WaveIntroWalk:
                    if (heroEntity != null)
                    {
                        Vector3 target = battleField.GetPlayerSlotPosition(PlayerSlotType.P_Center);
                        heroEntity.transform.position = Vector3.MoveTowards(heroEntity.transform.position, target, heroWalkSpeed * Time.deltaTime);
                        if (Vector3.Distance(heroEntity.transform.position, target) <= 0.02f)
                        {
                            heroEntity.transform.position = target;
                            var anim = heroEntity.GetComponent<SpriteSheetAnimator>();
                            if (anim != null) anim.SetMoving(false);

                            if (enteringEnemies.Count > 0)
                            {
                                flowState = BattleFlowState.SubWaveEntering;
                            }
                            else
                            {
                                flowState = BattleFlowState.Fighting;
                                SetAllQueuesPaused(false);
                            }
                        }
                    }
                    break;

                case BattleFlowState.SubWaveEntering:
                    for (int i = enteringEnemies.Count - 1; i >= 0; i--)
                    {
                        var info = enteringEnemies[i];
                        if (info.Entity == null || !info.Entity.IsAlive)
                        {
                            enteringEnemies.RemoveAt(i);
                            continue;
                        }

                        info.Entity.transform.position = Vector3.MoveTowards(info.Entity.transform.position, info.TargetPos, info.Speed * Time.deltaTime);
                        if (Vector3.Distance(info.Entity.transform.position, info.TargetPos) <= 0.02f)
                        {
                            info.Entity.transform.position = info.TargetPos;
                            if (info.Animator != null) info.Animator.SetMoving(false);
                            enteringEnemies.RemoveAt(i);
                        }
                    }

                    if (enteringEnemies.Count == 0 && (heroEntity == null || Vector3.Distance(heroEntity.transform.position, battleField.GetPlayerSlotPosition(PlayerSlotType.P_Center)) <= 0.05f))
                    {
                        flowState = BattleFlowState.Fighting;
                        StaggerEnemyInitialAttacks();
                        SetAllQueuesPaused(false);
                    }
                    break;

                case BattleFlowState.SubWaveTransitionWalk:
                    flowTimer -= Time.deltaTime;
                    if (flowTimer <= 0f)
                    {
                        if (parallaxForest != null) parallaxForest.SetScrolling(false);
                        var anim = heroEntity != null ? heroEntity.GetComponent<SpriteSheetAnimator>() : null;
                        if (anim != null) anim.SetMoving(false);
                    }
                    break;

                case BattleFlowState.WaveOutroWalk:
                    if (heroEntity != null)
                    {
                        Vector3 exitTarget = new Vector3(6.0f, heroEntity.transform.position.y, heroEntity.transform.position.z);
                        heroEntity.transform.position = Vector3.MoveTowards(heroEntity.transform.position, exitTarget, heroWalkSpeed * Time.deltaTime);
                    }
                    break;
            }
        }

        private void StaggerEnemyInitialAttacks()
        {
            if (battleField == null) return;
            var enemies = battleField.GetAllLivingEnemies();
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] != null && enemies[i].SkillQueue != null)
                {
                    enemies[i].SkillQueue.SetInitialStartDelay(0.18f + i * enemyEntryAttackStagger);
                }
            }
        }

        private void SetAllQueuesPaused(bool paused)
        {
            if (heroEntity != null && heroEntity.SkillQueue != null)
            {
                heroEntity.SkillQueue.IsQueuePaused = paused;
            }
            if (battleField != null)
            {
                var enemies = battleField.GetAllLivingEnemies();
                for (int i = 0; i < enemies.Count; i++)
                {
                    if (enemies[i] != null && enemies[i].SkillQueue != null)
                    {
                        enemies[i].SkillQueue.IsQueuePaused = paused;
                    }
                }
            }
        }

        private void ReviveHeroAndRestartCheckpoint()
        {
            bool reinitialized = heroEntity == null;
            if (reinitialized)
            {
                InitializeHero();
                BindSubsystems();
                if (inventoryManager != null && heroEntity != null && heroEntity.Loadout != null)
                {
                    for (int i = 0; i < inventoryManager.EquippedItems.Count; i++)
                    {
                        var eq = inventoryManager.EquippedItems[i];
                        if (eq != null && eq.Data != null)
                        {
                            heroEntity.Loadout.Equip(eq.Data, eq.EffectiveElement, eq.InstanceId);
                        }
                    }
                    inventoryManager.ApplyAllEquipmentStatsToHero();
                }
                BindUI();
            }

            if (heroEntity == null) return;

            heroEntity.Health.Initialize(heroEntity.TotalStats.MaxHP);
            battleField.AssignPlayerEntity(PlayerSlotType.P_Center, heroEntity);
            var anim = heroEntity.GetComponent<SpriteSheetAnimator>();
            if (anim != null) anim.Revive();

            if (heroEntity.SkillQueue != null && heroEntity.Loadout != null)
            {
                heroEntity.SkillQueue.SyncWithLoadout(heroEntity.Loadout.GetGrantedSkillEntries());
            }

            if (activeHealthBars.TryGetValue(heroEntity, out var bar) && bar != null)
            {
                bar.Bind(heroEntity, heroEntity.EntityName, heroEntity.IsPlayerSide);
                bar.gameObject.SetActive(true);
            }

            roundManager.StartRound(roundManager.CheckpointRound);
            BeginWaveIntroWalk();
            RefreshQueueUI();
        }

        private void HandleHeroCastStarted(SkillInstance skill)
        {
            RefreshQueueUI();
            ProceduralAudioService.Instance.PlaySwing();
            if (weaponCastShowcase != null && skill != null && skill.Definition != null && heroEntity != null)
            {
                Sprite icon = skill.SourceItemIcon != null ? skill.SourceItemIcon : skill.Definition.Icon;
                ElementalType elem = skill.EffectiveElement != ElementalType.None
                    ? skill.EffectiveElement
                    : skill.Definition.ElementalType;

                if (icon != null)
                {
                    Color tint = elem == ElementalType.None
                        ? new Color(1f, 0.95f, 0.72f, 1f)
                        : PixelFxPaletteMapper.GetElementColor(elem);
                    float customHold = Mathf.Max(0.45f, skill.Definition.CastDuration);
                    weaponCastShowcase.Show(icon, heroEntity.GetHeadPosition(), tint, customHold);
                }
            }
        }

        private void HandleHeroCastCompleted(SkillInstance _, SkillExecutionReport __)
        {
            weaponCastShowcase?.ReleaseAndFadeUp();
            RefreshQueueUI();
        }

        private void RefreshQueueUI()
        {
            if (equipmentChainHUD != null)
            {
                equipmentChainHUD.Refresh();
            }
            if (queueViewerUI != null && heroEntity != null && heroEntity.SkillQueue != null)
            {
                queueViewerUI.RefreshQueue(heroEntity.SkillQueue.ReadyQueue);
            }
        }

        private void HandleGoldChanged(int gold)
        {
            if (battleHUD != null) battleHUD.UpdateGold(gold);
        }

        private void HandleExpChanged(float current, float required)
        {
            if (battleHUD != null && playerProgression != null)
            {
                battleHUD.UpdateExp(current, required, playerProgression.CurrentLevel);
            }
        }

        private void HandleLevelUp(int newLevel)
        {
            ProceduralAudioService.Instance.PlayLevelUp();
            if (battleHUD != null && playerProgression != null)
            {
                battleHUD.UpdateExp(playerProgression.CurrentExp, PlayerProgression.ExpRequiredForLevel(newLevel), newLevel);
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && heroEntity != null)
            {
                saveCoordinator?.SaveActiveSlot();
            }
        }

        private void OnApplicationQuit()
        {
            if (heroEntity != null)
            {
                saveCoordinator?.SaveActiveSlot();
            }
        }

        public void ReturnToMainMenu()
        {
            saveCoordinator?.SaveActiveSlot();
            SaveSlotSelection.ResetToMainEndless();
            SceneTransitionManager.LoadScene("MainMenu");
        }

        private void OnDestroy()
        {
            if (waveSpawner != null) waveSpawner.OnMonsterSpawned -= HandleMonsterSpawned;
            if (roundManager != null)
            {
                roundManager.OnWaveStarted -= HandleWaveStarted;
                roundManager.OnSubWaveStarted -= HandleSubWaveStarted;
                roundManager.OnSubWaveCleared -= HandleSubWaveCleared;
                roundManager.OnWaveCleared -= HandleWaveCleared;
                roundManager.OnRoundCleared -= HandleRoundCleared;
                roundManager.OnDungeonCleared -= HandleDungeonCleared;
                roundManager.OnDungeonDefeated -= HandleDungeonDefeated;
                roundManager.OnPlayerDefeated -= HandlePlayerDefeated;
            }
            if (playerProgression != null)
            {
                playerProgression.OnGoldChanged -= HandleGoldChanged;
                playerProgression.OnExpChanged -= HandleExpChanged;
                playerProgression.OnLevelUp -= HandleLevelUp;
            }
            if (heroEntity != null)
            {
                if (heroEntity.SkillQueue != null)
                {
                    heroEntity.SkillQueue.OnCastStarted -= HandleHeroCastStarted;
                    heroEntity.SkillQueue.OnCastCompleted -= HandleHeroCastCompleted;
                }
                if (heroEntity.Loadout != null)
                {
                    heroEntity.Loadout.OnLoadoutChanged -= RefreshQueueUI;
                }
            }
            if (battleField != null)
            {
                if (battleField.CustomEnemyFactory == SpawnEnemyVisualPrefab)
                {
                    battleField.CustomEnemyFactory = null;
                }
                battleField.OnEntityDynamicallySpawned -= HandleDynamicMinionSpawned;
            }
        }
    }
}
