using System;
using UnityEngine;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Combat.States;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.Monsters;

namespace EndlessBattle.Combat.Entities
{
    [RequireComponent(typeof(HealthComponent))]
    [RequireComponent(typeof(EquipmentLoadout))]
    [RequireComponent(typeof(SkillQueueController))]
    [RequireComponent(typeof(StatusEffectManager))]
    public class CombatEntity : MonoBehaviour
    {
        [Header("Identity")]
        [SerializeField] private string entityId = "hero";
        [SerializeField] private string entityName = "Hero";
        [SerializeField] private bool isPlayerSide = true;
        [SerializeField] private bool isHero = true;

        [Header("Spatial Properties")]
        [SerializeField] private SlotTier currentTier = SlotTier.Ground;
        [SerializeField] private int slotIndex = 1;
        [SerializeField] private BodySize bodySize = BodySize.Size1x1;
        [SerializeField] private ElementalType elementalType = ElementalType.None;
        private readonly System.Collections.Generic.List<int> occupiedSlotIndices = new System.Collections.Generic.List<int>(4);
        private readonly System.Collections.Generic.List<SlotTier> occupiedTiers = new System.Collections.Generic.List<SlotTier>(3);

        [Header("Stats")]
        [SerializeField] private CharacterStats baseStats = new CharacterStats();
        [SerializeField] private CharacterStats talentStats = CharacterStats.CreateZero();
        [SerializeField] private CharacterStats equipmentStats = CharacterStats.CreateZero();
        [SerializeField] private CharacterStats statusStats = CharacterStats.CreateZero();
        [SerializeField] private CharacterStats totalStats = new CharacterStats();

        public MonsterDataSO MonsterData { get; private set; }
        public int ScaledExpReward { get; private set; }
        public int ScaledGoldReward { get; private set; }
        public int BonusEnemyWeight { get; private set; }
        public int BonusEnemySlots { get; private set; }
        private int customMaxWeightOverride;

        public string EntityId => entityId;
        public string EntityName => entityName;
        public bool IsPlayerSide { get => isPlayerSide; set => isPlayerSide = value; }
        public bool IsHero { get => isHero; set => isHero = value; }
        public bool IsAlive => Health != null && Health.IsAlive;

        public SlotTier CurrentTier { get => currentTier; set => currentTier = value; }
        public int SlotIndex { get => slotIndex; set => slotIndex = value; }
        public BodySize BodySize { get => bodySize; set => bodySize = value; }
        public System.Collections.Generic.IReadOnlyList<int> OccupiedSlotIndices => occupiedSlotIndices;
        public System.Collections.Generic.IReadOnlyList<SlotTier> OccupiedTiers => occupiedTiers;
        public ElementalType ElementalType { get => elementalType; set => elementalType = value; }

        public void SetOccupiedFootprint(System.Collections.Generic.IReadOnlyList<int> slots, System.Collections.Generic.IReadOnlyList<SlotTier> tiers)
        {
            occupiedSlotIndices.Clear();
            if (slots != null)
            {
                for (int i = 0; i < slots.Count; i++) occupiedSlotIndices.Add(slots[i]);
            }

            occupiedTiers.Clear();
            if (tiers != null)
            {
                for (int i = 0; i < tiers.Count; i++)
                {
                    if (!occupiedTiers.Contains(tiers[i])) occupiedTiers.Add(tiers[i]);
                }
            }
            if (occupiedTiers.Count > 0 && !occupiedTiers.Contains(currentTier))
            {
                currentTier = occupiedTiers[0];
            }
        }

        public bool OccupiesTier(SlotTier tier)
        {
            if (currentTier == tier) return true;
            for (int i = 0; i < occupiedTiers.Count; i++)
            {
                if (occupiedTiers[i] == tier) return true;
            }
            return false;
        }

        public void SmoothGlideTo(Vector3 targetWorldPos, float duration = 0.25f)
        {
            if (!Application.isPlaying || !gameObject.activeInHierarchy || duration <= 0.01f)
            {
                transform.position = targetWorldPos;
                return;
            }
            StopCoroutine(nameof(GlideSlotRoutine));
            StartCoroutine(GlideSlotRoutine(targetWorldPos, duration));
        }

        private System.Collections.IEnumerator GlideSlotRoutine(Vector3 targetWorldPos, float duration)
        {
            Vector3 start = transform.position;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - (1f - t) * (1f - t);
                transform.position = Vector3.Lerp(start, targetWorldPos, ease);
                yield return null;
            }
            transform.position = targetWorldPos;
        }

        public CharacterStats BaseStats => baseStats;
        public CharacterStats TalentStats => talentStats;
        public int MonsterLevel { get; private set; } = 1;
        public CharacterStats EquipmentStats => equipmentStats;
        public CharacterStats StatusStats => statusStats;
        public CharacterStats TotalStats => totalStats;

        private HealthComponent health;
        private EquipmentLoadout loadout;
        private SkillQueueController skillQueue;
        private StatusEffectManager statusEffects;
        private EntityVisualAnchors visualAnchors;

        public HealthComponent Health { get { if (health == null) EnsureComponents(); return health; } }
        public EquipmentLoadout Loadout { get { if (loadout == null) EnsureComponents(); return loadout; } }
        public SkillQueueController SkillQueue { get { if (skillQueue == null) EnsureComponents(); return skillQueue; } }
        public StatusEffectManager StatusEffects { get { if (statusEffects == null) EnsureComponents(); return statusEffects; } }
        public EntityVisualAnchors VisualAnchors { get { if (visualAnchors == null) visualAnchors = GetComponent<EntityVisualAnchors>(); return visualAnchors; } }
        public BattleFieldManager BattleField { get; set; }

        public Vector3 GetFeetPosition() => VisualAnchors != null ? VisualAnchors.GetFeetPosition() : transform.position;
        public Vector3 GetCenterPosition() => VisualAnchors != null ? VisualAnchors.GetCenterPosition() : transform.position + Vector3.up * 0.75f;
        public Vector3 GetHeadPosition() => VisualAnchors != null ? VisualAnchors.GetHeadPosition() : transform.position + Vector3.up * 1.5f;
        public float GetVisualHeight() => VisualAnchors != null ? VisualAnchors.GetVisualHeight() : 1.5f;

        public event Action OnStatsChanged;
        public event Action<CombatEntity> OnEntityDied;

        private void Awake()
        {
            EnsureComponents();
        }

        public void EnsureComponents()
        {
            if (health == null) health = GetComponent<HealthComponent>();
            if (health == null) health = gameObject.AddComponent<HealthComponent>();

            if (loadout == null) loadout = GetComponent<EquipmentLoadout>();
            if (loadout == null) loadout = gameObject.AddComponent<EquipmentLoadout>();

            if (skillQueue == null) skillQueue = GetComponent<SkillQueueController>();
            if (skillQueue == null) skillQueue = gameObject.AddComponent<SkillQueueController>();

            if (statusEffects == null) statusEffects = GetComponent<StatusEffectManager>();
            if (statusEffects == null) statusEffects = gameObject.AddComponent<StatusEffectManager>();

            health.OnDied -= HandleDied;
            health.OnDied += HandleDied;
            loadout.OnLoadoutChanged -= HandleLoadoutChanged;
            loadout.OnLoadoutChanged += HandleLoadoutChanged;
        }

        public void InitializeAsHero(BattleFieldManager field)
        {
            EnsureComponents();
            entityId = "player_hero";
            entityName = "Hero";
            isPlayerSide = true;
            isHero = true;
            currentTier = SlotTier.Ground;
            slotIndex = 1; // P_Center
            bodySize = BodySize.Size1x1;
            elementalType = ElementalType.None;
            BattleField = field;

            RecalculateStats();
            Health.Initialize(totalStats.MaxHP);

            CombatEventBus.TriggerEntitySpawned(new EntityLifecycleContext
            {
                Entity = this,
                IsPlayerSide = true,
                SlotIndex = slotIndex
            });
        }

        public void InitializeAsMinion(MonsterDataSO minionData, BattleFieldManager field, PlayerSlotType slot)
        {
            EnsureComponents();
            MonsterData = minionData;
            entityId = minionData.MonsterId;
            entityName = minionData.MonsterName;
            isPlayerSide = true;
            isHero = false;
            currentTier = SlotTier.Ground;
            slotIndex = (int)slot;
            bodySize = BodySize.Size1x1;
            elementalType = minionData.ElementalType;
            BattleField = field;

            baseStats.MaxHP = minionData.BaseHP;
            baseStats.PhysicalAttack = minionData.BasePAtk;
            baseStats.MagicAttack = minionData.BaseMAtk;
            baseStats.PhysicalDefense = minionData.BasePDef;
            baseStats.MagicDefense = minionData.BaseMDef;

            RecalculateStats();
            Health.Initialize(totalStats.MaxHP);

            // Populate skills
            SkillQueue.Clear();
            for (int i = 0; i < minionData.Skills.Count; i++)
            {
                SkillQueue.RegisterSkill(minionData.Skills[i]);
            }

            CombatEventBus.TriggerEntitySpawned(new EntityLifecycleContext
            {
                Entity = this,
                IsPlayerSide = true,
                SlotIndex = slotIndex
            });
        }

        public void InitializeAsEnemy(
            MonsterDataSO monsterData,
            BattleFieldManager field,
            int slotIdx,
            int roundIndex = 1,
            int waveIndex = 1,
            MonsterStatCurveSO statCurve = null,
            float customHpMult = 1f,
            float customAtkMult = 1f,
            float customDefMult = 1f,
            float customExpMult = 1f,
            float customGoldMult = 1f,
            int monsterLevel = 0,
            int maxWeightOverride = 0)
        {
            EnsureComponents();
            MonsterData = monsterData;
            entityId = monsterData.MonsterId;
            entityName = monsterData.MonsterName;
            isPlayerSide = false;
            isHero = false;
            currentTier = monsterData.PreferredTier;
            slotIndex = slotIdx;
            bodySize = monsterData.BodySize;
            elementalType = monsterData.ElementalType;
            BattleField = field;
            customMaxWeightOverride = Mathf.Max(0, maxWeightOverride);

            MonsterLevel = Mathf.Max(1, monsterLevel);
            bool useLevelCurve = statCurve != null && monsterLevel > 0;
            float hpMult = (useLevelCurve ? statCurve.GetHpMultiplierForLevel(monsterLevel) : (statCurve != null ? statCurve.GetHpMultiplier(roundIndex, waveIndex) : 1f)) * Mathf.Max(0.1f, customHpMult);
            float atkMult = (useLevelCurve ? statCurve.GetAtkMultiplierForLevel(monsterLevel) : (statCurve != null ? statCurve.GetAtkMultiplier(roundIndex, waveIndex) : 1f)) * Mathf.Max(0.1f, customAtkMult);
            float defMult = (useLevelCurve ? statCurve.GetDefMultiplierForLevel(monsterLevel) : (statCurve != null ? statCurve.GetDefMultiplier(roundIndex, waveIndex) : 1f)) * Mathf.Max(0.1f, customDefMult);
            float expMult = (useLevelCurve ? statCurve.GetExpMultiplierForLevel(monsterLevel) : (statCurve != null ? statCurve.GetExpMultiplier(roundIndex, waveIndex) : 1f)) * Mathf.Max(0.1f, customExpMult);
            float goldMult = (useLevelCurve ? statCurve.GetGoldMultiplierForLevel(monsterLevel) : (statCurve != null ? statCurve.GetGoldMultiplier(roundIndex, waveIndex) : 1f)) * Mathf.Max(0.1f, customGoldMult);
            float cdScale = useLevelCurve ? statCurve.GetEnemyCooldownScaleForLevel(monsterLevel) : (statCurve != null ? statCurve.GetEnemyCooldownScale(roundIndex) : 1f);

            BonusEnemyWeight = useLevelCurve ? statCurve.GetBonusEnemyWeightForLevel(monsterLevel) : (statCurve != null ? statCurve.GetBonusEnemyWeight(roundIndex) : 0);
            BonusEnemySlots = useLevelCurve ? statCurve.GetBonusEnemySlotsForLevel(monsterLevel) : (statCurve != null ? statCurve.GetBonusEnemySlots(roundIndex) : 0);
            ScaledExpReward = Mathf.Max(1, Mathf.RoundToInt(monsterData.ExpReward * expMult));
            ScaledGoldReward = Mathf.Max(1, Mathf.RoundToInt(monsterData.GoldReward * goldMult));

            baseStats.MaxHP = Mathf.Round(monsterData.BaseHP * hpMult);
            baseStats.PhysicalAttack = monsterData.BasePAtk * atkMult;
            baseStats.MagicAttack = monsterData.BaseMAtk * atkMult;
            baseStats.PhysicalDefense = monsterData.BasePDef * defMult;
            baseStats.MagicDefense = monsterData.BaseMDef * defMult;

            RecalculateStats();
            Health.Initialize(totalStats.MaxHP);

            // Populate default skills (overridden if Normal enemy drafts from Shared Equipment Pool)
            SkillQueue.Clear();
            SkillQueue.CooldownMultiplier = monsterData.EnemyCooldownMultiplier * cdScale;
            for (int i = 0; i < monsterData.Skills.Count; i++)
            {
                SkillQueue.RegisterSkill(monsterData.Skills[i]);
            }

            CombatEventBus.TriggerEntitySpawned(new EntityLifecycleContext
            {
                Entity = this,
                IsPlayerSide = false,
                SlotIndex = slotIndex
            });
        }

        public bool ApplySharedEquipmentPool(System.Collections.Generic.IReadOnlyList<EndlessBattle.Data.ScriptableObjects.Equipment.EquipmentDataSO> pool)
        {
            if (isPlayerSide || MonsterData == null || MonsterData.EffectiveRole != MonsterRole.Normal)
            {
                return false;
            }
            if (pool == null || pool.Count == 0 || Loadout == null)
            {
                return false;
            }

            int totalWeightCap = customMaxWeightOverride > 0
                ? customMaxWeightOverride
                : MonsterData.MaxWeightCapacity + BonusEnemyWeight;
            int effectiveWeightBonus = totalWeightCap - MonsterData.MaxWeightCapacity;
            var drafted = EndlessBattle.Progression.Waves.EnemyLoadoutDrafter.DraftLoadout(
                MonsterData,
                pool,
                currentTier,
                null,
                null,
                effectiveWeightBonus,
                BonusEnemySlots);
            if (drafted.Count == 0)
            {
                return false;
            }

            int totalSlotCap = MonsterData.MaxEquipmentSlots + BonusEnemySlots;
            Loadout.MaxWeightCapacity = totalWeightCap;
            Loadout.MaxEquipmentSlots = Mathf.Max(totalSlotCap, drafted.Count);
            Loadout.Clear();

            for (int i = 0; i < drafted.Count; i++)
            {
                var d = drafted[i];
                Loadout.Equip(
                    d.Data,
                    d.EffectiveElement,
                    System.Guid.NewGuid().ToString("N"),
                    1,
                    d.EffectiveElements);
            }

            if (SkillQueue != null)
            {
                if (SkillQueue.AllRegisteredSkills.Count == 0)
                {
                    for (int i = 0; i < MonsterData.Skills.Count; i++)
                    {
                        SkillQueue.RegisterSkill(MonsterData.Skills[i]);
                    }
                }
            }

            return true;
        }

        public void RecalculateStats()
        {
            totalStats.CopyFrom(baseStats);
            totalStats.Add(talentStats);
            totalStats.Add(equipmentStats);
            totalStats.Add(statusStats);

            // Sync weight & equipment slot capacity from stats (preserve monster caps + round bonus for drafted enemies)
            if (Loadout != null)
            {
                if (!isPlayerSide && MonsterData != null && MonsterData.EffectiveRole == MonsterRole.Normal)
                {
                    Loadout.MaxWeightCapacity = MonsterData.MaxWeightCapacity + BonusEnemyWeight;
                    Loadout.MaxEquipmentSlots = MonsterData.MaxEquipmentSlots + BonusEnemySlots;
                }
                else
                {
                    Loadout.MaxWeightCapacity = totalStats.MaxWeightCapacity;
                    Loadout.MaxEquipmentSlots = Mathf.Clamp(totalStats.MaxEquipmentSlots, CharacterStats.MinMaxEquipmentSlots, CharacterStats.MaxMaxEquipmentSlots);
                }
            }

            OnStatsChanged?.Invoke();
        }

        public bool ResistsElement(ElementalType element)
        {
            if (element == ElementalType.None) return false;
            if (elementalType == element) return true;

            // Defensive equipment with matching rolled/effective element grants resistance
            if (Loadout != null && Loadout.HasDefensiveElement(element))
            {
                return true;
            }

            return false;
        }

        private void HandleLoadoutChanged()
        {
            if (SkillQueue != null && Loadout != null)
            {
                SkillQueue.SyncWithLoadout(Loadout.GetGrantedSkillEntries());
            }
        }

        private void HandleDied(HealthComponent hp)
        {
            SkillQueue.Clear();
            StatusEffects.Clear();

            OnEntityDied?.Invoke(this);

            CombatEventBus.TriggerEntityDied(new EntityLifecycleContext
            {
                Entity = this,
                IsPlayerSide = isPlayerSide,
                SlotIndex = slotIndex
            });
        }

        private void OnDestroy()
        {
            if (Health != null)
            {
                Health.OnDied -= HandleDied;
            }
            if (Loadout != null)
            {
                Loadout.OnLoadoutChanged -= HandleLoadoutChanged;
            }
        }
    }
}
