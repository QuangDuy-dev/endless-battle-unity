using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Skills;

namespace EndlessBattle.Data.ScriptableObjects.Monsters
{
    [CreateAssetMenu(fileName = "NewMonster", menuName = "EndlessBattle/Monsters/MonsterData")]
    public class MonsterDataSO : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string monsterId = "mon_goblin";
        [SerializeField] private string monsterName = "Goblin Raider";
        [SerializeField] private Sprite sprite;
        [SerializeField] private GameObject visualPrefab;
        [SerializeField] private float visualScaleMultiplier = 1f;
        [SerializeField] private MonsterRole role = MonsterRole.Normal;
        [SerializeField] private BossCoexistPolicy coexistPolicy = BossCoexistPolicy.AllowAny;
        [SerializeField] private bool isBoss = false;

        [Header("Shared Pool Loadout (Normal Monsters Only)")]
        [SerializeField] [Min(1)] private int maxWeightCapacity = 2;
        [SerializeField] [Min(1)] private int maxEquipmentSlots = 3;
        [SerializeField] [Range(0.25f, 4.0f)] private float enemyCooldownMultiplier = 1.45f;
        [SerializeField] [Range(0f, 1f)] private float equipmentDropChance = 0.25f;

        [Header("Spatial Properties")]
        [SerializeField] private BodySize bodySize = BodySize.Size1x1;
        [Tooltip("Optional custom footprint (Columns x Tiers). Leave (0,0) to use BodySize preset (1x1, 1x2, 2x2). Supports any WxH Boss/MiniBoss size!")]
        [SerializeField] private Vector2Int customFootprint = Vector2Int.zero;
        [SerializeField] private SlotTier preferredTier = SlotTier.Ground;

        [Header("Base Combat Stats")]
        [SerializeField] private float baseHP = 150f;
        [SerializeField] private float basePAtk = 20f;
        [SerializeField] private float baseMAtk = 5f;
        [SerializeField] private float basePDef = 10f;
        [SerializeField] private float baseMDef = 10f;

        [Header("Affinity")]
        [SerializeField] private ElementalType elementalType = ElementalType.None;
        [SerializeField] private ElementalType weaknessElementalType = ElementalType.None;

        [Header("Combat Skills")]
        [SerializeField] private List<SkillDefinitionSO> skills = new List<SkillDefinitionSO>();

        [Header("Rewards")]
        [SerializeField] private int expReward = 25;
        [SerializeField] private int goldReward = 10;

        [Header("Pack Behavior")]
        [Tooltip("Optional full C# MonoBehaviour type name bundled with this Monster Pack.")]
        [SerializeField] private string customBehaviorType = "";

        public string MonsterId => monsterId;
        public string CustomBehaviorType => customBehaviorType;
        public string MonsterName => monsterName;
        public Sprite Sprite => sprite;
        public GameObject VisualPrefab => visualPrefab;
        public float VisualScaleMultiplier => visualScaleMultiplier > 0.01f ? visualScaleMultiplier : 1f;
        public MonsterRole Role => EffectiveRole;
        public MonsterRole EffectiveRole => isBoss && role == MonsterRole.Normal ? MonsterRole.Boss : role;
        public BossCoexistPolicy CoexistPolicy => coexistPolicy;
        public bool IsBoss => EffectiveRole == MonsterRole.Boss;
        public int MaxWeightCapacity => Mathf.Max(1, maxWeightCapacity);
        public int MaxEquipmentSlots => Mathf.Max(1, maxEquipmentSlots);
        public float EnemyCooldownMultiplier => Mathf.Max(0.25f, enemyCooldownMultiplier);
        public float EquipmentDropChance => Mathf.Clamp01(equipmentDropChance);

        public BodySize BodySize => bodySize;
        public Vector2Int CustomFootprint => customFootprint;
        public SlotTier PreferredTier => preferredTier;

        public Vector2Int GetFootprintDimensions()
        {
            if (customFootprint.x >= 1 && customFootprint.y >= 1)
            {
                return customFootprint;
            }
            switch (bodySize)
            {
                case BodySize.Size1x2: return new Vector2Int(2, 1);
                case BodySize.Size2x2: return new Vector2Int(2, 2);
                default: return new Vector2Int(1, 1);
            }
        }

        public void SetCustomFootprint(int widthColumns, int heightTiers)
        {
            customFootprint = new Vector2Int(Mathf.Max(1, widthColumns), Mathf.Max(1, heightTiers));
        }

        public float BaseHP => baseHP;
        public float BasePAtk => basePAtk;
        public float BaseMAtk => baseMAtk;
        public float BasePDef => basePDef;
        public float BaseMDef => baseMDef;

        public ElementalType ElementalType => elementalType;
        public ElementalType WeaknessElementalType => weaknessElementalType;
        public IReadOnlyList<SkillDefinitionSO> Skills => skills;

        public int ExpReward => expReward;
        public int GoldReward => goldReward;

        public void SetRuntimeValues(
            string id,
            string name,
            float hp,
            float pAtk,
            float mAtk,
            float pDef,
            float mDef,
            ElementalType elem = ElementalType.None,
            BodySize size = BodySize.Size1x1,
            SlotTier tier = SlotTier.Ground,
            bool boss = false)
        {
            monsterId = id;
            monsterName = name;
            baseHP = hp;
            basePAtk = pAtk;
            baseMAtk = mAtk;
            basePDef = pDef;
            baseMDef = mDef;
            elementalType = elem;
            bodySize = size;
            preferredTier = tier;
            isBoss = boss;
            if (boss) role = MonsterRole.Boss;
        }

        public void SetCoexistPolicy(BossCoexistPolicy policy)
        {
            coexistPolicy = policy;
        }

        public void ConfigureSharedPoolSettings(MonsterRole monsterRole, int weightCapacity, int slotCapacity, float cdMult = 1.45f, float dropChance = 0.25f)
        {
            role = monsterRole;
            isBoss = monsterRole == MonsterRole.Boss;
            maxWeightCapacity = Mathf.Max(1, weightCapacity);
            maxEquipmentSlots = Mathf.Max(1, slotCapacity);
            enemyCooldownMultiplier = Mathf.Max(0.25f, cdMult);
            equipmentDropChance = Mathf.Clamp01(dropChance);
        }

        public void AddSkill(SkillDefinitionSO skill)
        {
            if (skill != null && !skills.Contains(skill))
            {
                skills.Add(skill);
            }
        }
    }
}
