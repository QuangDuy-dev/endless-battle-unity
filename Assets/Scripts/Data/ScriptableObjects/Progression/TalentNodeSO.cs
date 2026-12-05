using UnityEngine;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.Progression
{
    [CreateAssetMenu(fileName = "NewTalentNode", menuName = "EndlessBattle/Progression/TalentNode")]
    public class TalentNodeSO : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string talentId = "talent_cdr";
        [SerializeField] private string talentName = "Swift Channelling";
        [TextArea(2, 4)]
        [SerializeField] private string description = "Reduces global cooldown of all abilities.";
        [SerializeField] private Sprite icon;

        [Header("Progression")]
        [SerializeField] private int maxLevel = 10;
        [SerializeField] private int costPerLevel = 1; // 1 Wish Star per level
        [SerializeField] private StatType statType = StatType.GlobalCDR;
        [SerializeField] private float valuePerLevel = 2.0f; // e.g. +2% CDR per level

        public string TalentId => talentId;
        public string TalentName => talentName;
        public string Description => description;
        public Sprite Icon => icon;
        public int MaxLevel => maxLevel;
        public int CostPerLevel => costPerLevel;
        public StatType StatType => statType;
        public float ValuePerLevel => valuePerLevel;

        public void Configure(string id, string name, StatType stat, float valPerLvl, int maxLvl = 10, int cost = 1)
        {
            talentId = id;
            talentName = name;
            statType = stat;
            valuePerLevel = valPerLvl;
            maxLevel = maxLvl;
            costPerLevel = cost;
        }

        public float GetTotalBonus(int level)
        {
            int lvl = Mathf.Clamp(level, 0, maxLevel);
            return lvl * valuePerLevel;
        }
    }
}
