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
        [SerializeField] private bool isBoss = false;

        [Header("Spatial Properties")]
        [SerializeField] private BodySize bodySize = BodySize.Size1x1;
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

        public string MonsterId => monsterId;
        public string MonsterName => monsterName;
        public Sprite Sprite => sprite;
        public bool IsBoss => isBoss;

        public BodySize BodySize => bodySize;
        public SlotTier PreferredTier => preferredTier;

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
