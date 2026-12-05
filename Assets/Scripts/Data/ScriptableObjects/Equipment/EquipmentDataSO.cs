using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Skills;

namespace EndlessBattle.Data.ScriptableObjects.Equipment
{
    [CreateAssetMenu(fileName = "NewEquipment", menuName = "EndlessBattle/Equipment/EquipmentData")]
    public class EquipmentDataSO : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string equipmentId = "eq_iron_sword";
        [SerializeField] private string equipmentName = "Iron Sword";
        [TextArea(2, 4)]
        [SerializeField] private string description = "A reliable iron blade.";
        [SerializeField] private Sprite icon;

        [Header("Classification")]
        [SerializeField] private EquipmentCategory category = EquipmentCategory.Melee;
        [SerializeField] private ElementalType elementalType = ElementalType.None;
        [SerializeField] private int weight = 2;
        [SerializeField] private int requiredLevel = 1;

        [Header("Combat Stats & Skill")]
        [SerializeField] private PrimaryStatDefinition primaryStat = new PrimaryStatDefinition(StatType.PhysicalAttack, 15f, 3f);
        [SerializeField] private SkillDefinitionSO grantedSkill;
        [SerializeField] private SubStatRollTableSO subStatRollTable;

        public string EquipmentId => equipmentId;
        public string EquipmentName => equipmentName;
        public string Description => description;
        public Sprite Icon => icon;
        public EquipmentCategory Category => category;
        public ElementalType ElementalType => elementalType;
        public int Weight => Mathf.Max(1, weight);
        public int RequiredLevel => Mathf.Max(1, requiredLevel);

        public PrimaryStatDefinition PrimaryStat => primaryStat;
        public SkillDefinitionSO GrantedSkill => grantedSkill;
        public SubStatRollTableSO SubStatRollTable => subStatRollTable;

        public void SetRuntimeValues(
            string id,
            string name,
            EquipmentCategory cat,
            ElementalType elem,
            int wt,
            PrimaryStatDefinition primStat,
            SkillDefinitionSO skill = null,
            SubStatRollTableSO rollTable = null)
        {
            equipmentId = id;
            equipmentName = name;
            category = cat;
            elementalType = elem;
            weight = wt;
            primaryStat = primStat;
            grantedSkill = skill;
            subStatRollTable = rollTable;
        }
    }
}
