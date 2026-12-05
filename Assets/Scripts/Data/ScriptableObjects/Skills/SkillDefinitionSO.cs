using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Visuals;

namespace EndlessBattle.Data.ScriptableObjects.Skills
{
    [CreateAssetMenu(fileName = "NewSkill", menuName = "EndlessBattle/Skills/SkillDefinition")]
    public class SkillDefinitionSO : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string skillId = "skill_basic_attack";
        [SerializeField] private string skillName = "Basic Strike";
        [TextArea(2, 4)]
        [SerializeField] private string description = "Strikes the frontmost enemy.";
        [SerializeField] private Sprite icon;

        [Header("Timing & Weight")]
        [SerializeField] private EquipmentCategory category = EquipmentCategory.Melee;
        [SerializeField] private int weight = 1;
        [SerializeField] private float castDuration = 0.6f;     // T_cast
        [SerializeField] private float cooldownDuration = 2.0f; // T_cd
        [SerializeField] private int hitCount = 1;
        [SerializeField] private float delayBetweenHits = 0.1f;
        [Tooltip("When true, re-evaluates TargetFilterSO on every tick during castDuration (for channeled/tracking skills like a 5s Laser that moves from Ground to High when Ground clears).")]
        [SerializeField] private bool reevaluateTargetsPerTick = false;
        [Tooltip("When true, waits in queue instead of firing into empty air when TargetFilterSO returns 0 targets.")]
        [SerializeField] private bool waitIfNoValidTargets = false;

        [Header("Modular Components")]
        [SerializeField] private TargetFilterSO targetFilter;
        [SerializeField] private DeliveryMethodSO deliveryMethod;
        [SerializeField] private List<ImpactActionSO> impactActions = new List<ImpactActionSO>();
        [SerializeField] private VisualAudioBindingSO visualAudio;

        [Header("Summon Configuration")]
        [SerializeField] private bool isSummonSkill;
        [SerializeField] private PlayerSlotType summonTargetSlot = PlayerSlotType.P_Front;

        [Header("Cast Showcase")]
        [SerializeField] private float showcaseHoldDuration = 1.0f;
        [SerializeField] private float showcaseScale = 1.9f;

        public string SkillId => skillId;
        public string SkillName => skillName;
        public string Description => description;
        public Sprite Icon => icon;
        public EquipmentCategory Category => category;
        public int Weight => weight;
        public float CastDuration => castDuration;
        public float CooldownDuration => cooldownDuration;
        public int HitCount => Mathf.Max(1, hitCount);
        public float DelayBetweenHits => delayBetweenHits;
        public bool ReevaluateTargetsPerTick => reevaluateTargetsPerTick;
        public bool WaitIfNoValidTargets => waitIfNoValidTargets;

        public TargetFilterSO TargetFilter => targetFilter;
        public DeliveryMethodSO DeliveryMethod => deliveryMethod;
        public IReadOnlyList<ImpactActionSO> ImpactActions => impactActions;
        public VisualAudioBindingSO VisualAudio => visualAudio;
        public ElementalType ElementalType => visualAudio != null ? visualAudio.Element : ElementalType.None;

        public bool IsSummonSkill => isSummonSkill;
        public PlayerSlotType SummonTargetSlot => summonTargetSlot;
        public float ShowcaseHoldDuration => visualAudio != null ? visualAudio.CastShowcaseHoldDuration : showcaseHoldDuration;
        public float ShowcaseScale => visualAudio != null ? visualAudio.CastShowcaseScale : showcaseScale;

        public void SetRuntimeValues(
            string id,
            string name,
            float castDur,
            float cdDur,
            TargetFilterSO filter,
            DeliveryMethodSO delivery,
            List<ImpactActionSO> impacts,
            int hits = 1,
            bool isSummon = false,
            PlayerSlotType summonSlot = PlayerSlotType.P_Front)
        {
            skillId = id;
            skillName = name;
            castDuration = castDur;
            cooldownDuration = cdDur;
            targetFilter = filter;
            deliveryMethod = delivery;
            impactActions = impacts ?? new List<ImpactActionSO>();
            hitCount = Mathf.Max(1, hits);
            isSummonSkill = isSummon;
            summonTargetSlot = summonSlot;
        }
    }
}
