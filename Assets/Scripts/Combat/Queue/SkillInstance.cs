using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Skills;

namespace EndlessBattle.Combat.Queue
{
    [Serializable]
    public class SkillInstance
    {
        public SkillDefinitionSO Definition;
        public EquipmentDataSO SourceEquipment;
        public ElementalType EffectiveElement;
        public List<ElementalType> EffectiveElements;
        public string SourceItemInstanceId;
        public Sprite SourceItemIcon;
        public int SourceItemLevel = 1;
        public int ChainIndex = -1;
        public int CastCount = 0;
        public float CastTimer;
        public float CooldownTimer;
        public float MaxCooldown;
        public float LockTimer;

        public bool IsCasting { get; set; }
        public bool IsInCooldown => CooldownTimer > 0f;
        public bool IsLocked => LockTimer > 0f;

        public float CastProgress => Definition != null && Definition.CastDuration > 0f
            ? Mathf.Clamp01(CastTimer / Definition.CastDuration)
            : 0f;

        public float CooldownProgress => MaxCooldown > 0f
            ? Mathf.Clamp01(1f - (CooldownTimer / MaxCooldown))
            : 1f;

        public SkillInstance(
            SkillDefinitionSO def,
            ElementalType elementOverride = ElementalType.None,
            string sourceItemInstanceId = null,
            Sprite sourceItemIcon = null,
            EquipmentDataSO sourceEquipment = null,
            IReadOnlyList<ElementalType> elementsOverride = null,
            int itemLevel = 1,
            int chainIndex = -1)
        {
            Definition = def;
            SourceEquipment = sourceEquipment;
            EffectiveElement = elementOverride != ElementalType.None
                ? elementOverride
                : (def != null ? def.ElementalType : ElementalType.None);
            EffectiveElements = new List<ElementalType>(2);
            if (EffectiveElement != ElementalType.None) EffectiveElements.Add(EffectiveElement);
            if (elementsOverride != null)
            {
                for (int i = 0; i < elementsOverride.Count; i++)
                {
                    if (elementsOverride[i] != ElementalType.None && !EffectiveElements.Contains(elementsOverride[i]))
                    {
                        EffectiveElements.Add(elementsOverride[i]);
                    }
                }
            }
            SourceItemInstanceId = sourceItemInstanceId;
            SourceItemIcon = sourceItemIcon != null
                ? sourceItemIcon
                : (sourceEquipment != null && sourceEquipment.Icon != null ? sourceEquipment.Icon : (def != null ? def.Icon : null));
            SourceItemLevel = Mathf.Max(1, itemLevel);
            ChainIndex = chainIndex;
            CastCount = 0;
            CastTimer = 0f;
            CooldownTimer = 0f;
            MaxCooldown = def != null ? def.CooldownDuration : 0f;
            IsCasting = false;
        }

        public void StartCast()
        {
            CastTimer = 0f;
            CastCount++;
            IsCasting = true;
        }

        public void StartCooldown(float effectiveCooldown)
        {
            IsCasting = false;
            CastTimer = 0f;
            MaxCooldown = Mathf.Max(0.1f, effectiveCooldown);
            CooldownTimer = MaxCooldown;
        }

        public void Reset()
        {
            CastTimer = 0f;
            CooldownTimer = 0f;
            IsCasting = false;
        }
    }
}
