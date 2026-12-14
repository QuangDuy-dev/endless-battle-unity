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
        [SerializeField] private EquipmentOwnerScope ownerScope = EquipmentOwnerScope.Shared;
        [SerializeField] private EquipmentCategory category = EquipmentCategory.Melee;
        [SerializeField] private ElementalType elementalType = ElementalType.None;
        [Tooltip("Optional extra elements for multi-elemental weapons or multi-resistance defensive gear.")]
        [SerializeField] private List<ElementalType> additionalElements = new List<ElementalType>();
        [Tooltip("When true, EquipmentGenerator rolls a random ElementalType when this item drops. Set false for unique/fixed-element weapons.")]
        [SerializeField] private bool randomizeElementOnDrop = true;
        [SerializeField] private int weight = 2;
        [SerializeField] private int requiredLevel = 1;

        [Header("Combat Stats, Skill & Special Passives")]
        [SerializeField] private PrimaryStatDefinition primaryStat = new PrimaryStatDefinition(StatType.PhysicalAttack, 15f, 3f);
        [SerializeField] private SkillDefinitionSO grantedSkill;
        [SerializeField] private List<WeaponPassiveSO> passives = new List<WeaponPassiveSO>();
        [SerializeField] private SubStatRollTableSO subStatRollTable;
        [Tooltip("Optional full C# type name bundled with this Equipment Pack.")]
        [SerializeField] private string customBehaviorType = "";

        public string EquipmentId => equipmentId;
        public string CustomBehaviorType => customBehaviorType;
        public string EquipmentName => equipmentName;
        public string Description => description;
        public Sprite Icon => icon;
        public EquipmentOwnerScope OwnerScope => ownerScope;
        public EquipmentCategory Category => category;
        public ElementalType ElementalType => elementalType;
        public IReadOnlyList<ElementalType> AdditionalElements => additionalElements;
        public bool RandomizeElementOnDrop => randomizeElementOnDrop;
        public int Weight => Mathf.Max(1, weight);
        public int RequiredLevel => Mathf.Max(1, requiredLevel);

        public PrimaryStatDefinition PrimaryStat => primaryStat;
        public SkillDefinitionSO GrantedSkill => grantedSkill;
        public IReadOnlyList<WeaponPassiveSO> Passives => passives;
        public SubStatRollTableSO SubStatRollTable => subStatRollTable;

        public List<ElementalType> GetBaseElements()
        {
            var result = new List<ElementalType>(2);
            if (elementalType != ElementalType.None) result.Add(elementalType);
            if (additionalElements != null)
            {
                for (int i = 0; i < additionalElements.Count; i++)
                {
                    var extra = additionalElements[i];
                    if (extra != ElementalType.None && !result.Contains(extra))
                    {
                        result.Add(extra);
                    }
                }
            }
            return result;
        }

        public void SetOwnerAndMultiElements(EquipmentOwnerScope scope, List<ElementalType> extraElements, List<WeaponPassiveSO> weaponPassives = null)
        {
            ownerScope = scope;
            additionalElements = extraElements ?? new List<ElementalType>();
            if (weaponPassives != null) passives = weaponPassives;
        }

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
