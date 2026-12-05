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

        [Header("Stats")]
        [SerializeField] private CharacterStats baseStats = new CharacterStats();
        [SerializeField] private CharacterStats talentStats = CharacterStats.CreateZero();
        [SerializeField] private CharacterStats equipmentStats = CharacterStats.CreateZero();
        [SerializeField] private CharacterStats statusStats = CharacterStats.CreateZero();
        [SerializeField] private CharacterStats totalStats = new CharacterStats();

        public MonsterDataSO MonsterData { get; private set; }

        public string EntityId => entityId;
        public string EntityName => entityName;
        public bool IsPlayerSide { get => isPlayerSide; set => isPlayerSide = value; }
        public bool IsHero { get => isHero; set => isHero = value; }
        public bool IsAlive => Health != null && Health.IsAlive;

        public SlotTier CurrentTier { get => currentTier; set => currentTier = value; }
        public int SlotIndex { get => slotIndex; set => slotIndex = value; }
        public BodySize BodySize { get => bodySize; set => bodySize = value; }
        public ElementalType ElementalType { get => elementalType; set => elementalType = value; }

        public CharacterStats BaseStats => baseStats;
        public CharacterStats TalentStats => talentStats;
        public CharacterStats EquipmentStats => equipmentStats;
        public CharacterStats StatusStats => statusStats;
        public CharacterStats TotalStats => totalStats;

        private HealthComponent health;
        private EquipmentLoadout loadout;
        private SkillQueueController skillQueue;
        private StatusEffectManager statusEffects;

        public HealthComponent Health { get { if (health == null) EnsureComponents(); return health; } }
        public EquipmentLoadout Loadout { get { if (loadout == null) EnsureComponents(); return loadout; } }
        public SkillQueueController SkillQueue { get { if (skillQueue == null) EnsureComponents(); return skillQueue; } }
        public StatusEffectManager StatusEffects { get { if (statusEffects == null) EnsureComponents(); return statusEffects; } }
        public BattleFieldManager BattleField { get; set; }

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

        public void InitializeAsEnemy(MonsterDataSO monsterData, BattleFieldManager field, int slotIdx)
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

            baseStats.MaxHP = monsterData.BaseHP;
            baseStats.PhysicalAttack = monsterData.BasePAtk;
            baseStats.MagicAttack = monsterData.BaseMAtk;
            baseStats.PhysicalDefense = monsterData.BasePDef;
            baseStats.MagicDefense = monsterData.BaseMDef;

            RecalculateStats();
            Health.Initialize(totalStats.MaxHP);

            // Populate skills
            SkillQueue.Clear();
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

        public void RecalculateStats()
        {
            totalStats.CopyFrom(baseStats);
            totalStats.Add(talentStats);
            totalStats.Add(equipmentStats);
            totalStats.Add(statusStats);

            // Sync weight & equipment slot capacity from stats
            if (Loadout != null)
            {
                Loadout.MaxWeightCapacity = totalStats.MaxWeightCapacity;
                Loadout.MaxEquipmentSlots = Mathf.Clamp(totalStats.MaxEquipmentSlots, CharacterStats.MinMaxEquipmentSlots, CharacterStats.MaxMaxEquipmentSlots);
            }

            OnStatsChanged?.Invoke();
        }

        public bool ResistsElement(ElementalType element)
        {
            if (element == ElementalType.None) return false;
            if (elementalType == element) return true;

            // Defensive equipment with matching element grants resistance
            if (Loadout != null)
            {
                var equipped = Loadout.EquippedItems;
                for (int i = 0; i < equipped.Count; i++)
                {
                    if (equipped[i] != null && equipped[i].Category == EquipmentCategory.Defense && equipped[i].ElementalType == element)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void HandleLoadoutChanged()
        {
            if (SkillQueue != null && Loadout != null)
            {
                SkillQueue.SyncWithLoadout(Loadout.GetGrantedSkills());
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
