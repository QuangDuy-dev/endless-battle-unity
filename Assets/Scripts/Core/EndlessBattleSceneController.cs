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
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Progression;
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
        [SerializeField] private GameObject enemyOrcPrefab;
        [SerializeField] private GameObject enemyDemonPrefab;
        [SerializeField] private GameObject bossBloodMonsterPrefab;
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
        [SerializeField] private QueueViewerUI queueViewerUI;
        [SerializeField] private InventoryGridUI inventoryGridUI;
        [SerializeField] private TalentTreeUI talentTreeUI;
        [SerializeField] private DamageTextSpawner damageTextSpawner;
        [SerializeField] private Transform worldHealthBarContainer;

        [Header("Choreography Timing")]
        [SerializeField] private float heroWalkSpeed = 4.2f;
        [SerializeField] private float enemyBaseEntrySpeed = 4.5f;
        [SerializeField] private float subWaveWalkDuration = 3.5f; // Locked: 3.5s
        [SerializeField] private float deathFlashDuration = 1.1f;
        [SerializeField] private float heroReviveDelay = 1.5f;

        private CombatEntity heroEntity;
        private EquipmentDataSO[] loadedEquipments;
        private MonsterDataSO[] loadedMonsters;
        private RoundDataSO[] loadedRounds;
        private readonly Dictionary<CombatEntity, EntityHealthBarUI> activeHealthBars = new Dictionary<CombatEntity, EntityHealthBarUI>();
        private readonly List<EnteringEnemyInfo> enteringEnemies = new List<EnteringEnemyInfo>();

        private BattleFlowState flowState = BattleFlowState.Fighting;
        private float queueRefreshTimer;
        private float flowTimer;
        private bool pendingRevive;
        private float reviveTimer;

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
            if (queueViewerUI == null) queueViewerUI = FindAnyObjectByType<QueueViewerUI>(FindObjectsInactive.Include);
            if (inventoryGridUI == null) inventoryGridUI = FindAnyObjectByType<InventoryGridUI>(FindObjectsInactive.Include);
            if (talentTreeUI == null) talentTreeUI = FindAnyObjectByType<TalentTreeUI>(FindObjectsInactive.Include);
            if (damageTextSpawner == null) damageTextSpawner = FindAnyObjectByType<DamageTextSpawner>(FindObjectsInactive.Include);

            battleField.CustomEnemyFactory = SpawnEnemyVisualPrefab;
        }

        private void LoadGameDataFromResources()
        {
            loadedEquipments = Resources.LoadAll<EquipmentDataSO>("GameData");
            loadedMonsters = Resources.LoadAll<MonsterDataSO>("GameData");
            loadedRounds = Resources.LoadAll<RoundDataSO>("GameData");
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
                roundManager.LoadRoundData(loadedRounds[0]);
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
            if (inventoryGridUI != null) inventoryGridUI.BindManager(inventoryManager, heroEntity.Loadout);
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
            if (!SaveSlotSelection.IsNewGame && saveCoordinator.SaveService.HasSave(slot))
            {
                if (saveCoordinator.LoadGame(slot))
                {
                    RestoreInventoryFromSave(slot);
                    RefreshQueueUI();
                    BeginWaveIntroWalk();
                    return;
                }
            }

            GrantStarterLoadout();
            roundManager.StartRound(1);
            BeginWaveIntroWalk();
            RefreshQueueUI();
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
                var eq = loadedEquipments[i];
                if (eq == null) continue;

                var item = EquipmentGenerator.Generate(eq, 1, 1);
                if (item == null) continue;

                if (inventoryManager.AddItem(item))
                {
                    if (equippedCount < maxSlots && equippedWeight + eq.Weight <= maxWeight)
                    {
                        if (inventoryManager.EquipItem(item.InstanceId))
                        {
                            equippedWeight += eq.Weight;
                            equippedCount++;
                        }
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

            inventoryManager.Clear();
            if (data.Inventory != null)
            {
                for (int i = 0; i < data.Inventory.Count; i++)
                {
                    var dto = data.Inventory[i];
                    if (dto != null && lookup.TryGetValue(dto.EquipmentId, out var eqData))
                    {
                        inventoryManager.AddItem(InventoryItem.FromDTO(dto, eqData));
                    }
                }
            }

            if (data.EquippedItems != null)
            {
                for (int i = 0; i < data.EquippedItems.Count; i++)
                {
                    var eqDto = data.EquippedItems[i];
                    if (eqDto != null)
                    {
                        inventoryManager.EquipItem(eqDto.InstanceId);
                    }
                }
            }
        }

        private GameObject SpawnEnemyVisualPrefab(MonsterDataSO data)
        {
            GameObject prefab = enemyOrcPrefab;
            if (data != null)
            {
                string idLower = (data.MonsterId ?? "").ToLowerInvariant();
                if (data.IsBoss || data.BodySize == BodySize.Size2x2 || idLower.Contains("blood"))
                {
                    prefab = bossBloodMonsterPrefab != null ? bossBloodMonsterPrefab : enemyDemonPrefab;
                }
                else if (data.PreferredTier == SlotTier.High || data.PreferredTier == SlotTier.SuperHigh || idLower.Contains("demon") || idLower.Contains("gargoyle"))
                {
                    prefab = enemyDemonPrefab != null ? enemyDemonPrefab : enemyOrcPrefab;
                }
            }

            GameObject go = prefab != null ? Instantiate(prefab) : new GameObject("Enemy");
            if (data != null && (data.IsBoss || data.BodySize == BodySize.Size2x2))
            {
                go.transform.localScale = Vector3.one * 1.8f;
            }
            var anim = go.GetComponent<SpriteSheetAnimator>();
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

            // Place off-screen right with staggered variance and walk/fly to assigned slot
            Vector3 targetPos = battleField.GetEnemySlotPosition(monster.SlotIndex);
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

            var anim = enemy.GetComponent<SpriteSheetAnimator>();
            if (anim != null)
            {
                anim.PlayDeathFlash(deathFlashDuration);
            }

            if (vfxPoolManager != null)
            {
                vfxPoolManager.SpawnVfx("heartlost", enemy.transform.position + Vector3.up * 0.6f, Color.white, 1.4f, false, 30);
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

            if (loadedEquipments != null && loadedEquipments.Length > 0 && inventoryManager != null)
            {
                var eq = loadedEquipments[Random.Range(0, loadedEquipments.Length)];
                int itemLvl = Mathf.Clamp(playerProgression.CurrentLevel, 1, 90);
                var drop = EquipmentGenerator.Generate(eq, itemLvl, 1);
                inventoryManager.AddItem(drop);
            }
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
                            heroEntity.Loadout.Equip(eq.Data);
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
                heroEntity.SkillQueue.SyncWithLoadout(heroEntity.Loadout.GetGrantedSkills());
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
                Sprite icon = skill.Definition.Icon;
                ElementalType elem = skill.Definition.ElementalType;
                if (inventoryManager != null)
                {
                    for (int i = 0; i < inventoryManager.EquippedItems.Count; i++)
                    {
                        var eq = inventoryManager.EquippedItems[i];
                        if (eq != null && eq.Data != null && eq.Data.GrantedSkill == skill.Definition)
                        {
                            if (eq.Data.Icon != null) icon = eq.Data.Icon;
                            if (eq.Data.ElementalType != ElementalType.None)
                            {
                                elem = eq.Data.ElementalType;
                            }
                            break;
                        }
                    }
                }

                if (icon != null)
                {
                    Color tint = elem == ElementalType.None
                        ? new Color(1f, 0.95f, 0.72f, 1f)
                        : PixelFxPaletteMapper.GetElementColor(elem);
                    float customHold = Mathf.Max(0.45f, skill.Definition.CastDuration);
                    weaponCastShowcase.Show(icon, heroEntity.transform.position, tint, customHold);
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

        public void ReturnToMainMenu()
        {
            saveCoordinator?.SaveActiveSlot();
            SceneManager.LoadScene("MainMenu");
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
            if (battleField != null && battleField.CustomEnemyFactory == SpawnEnemyVisualPrefab)
            {
                battleField.CustomEnemyFactory = null;
            }
        }
    }
}
