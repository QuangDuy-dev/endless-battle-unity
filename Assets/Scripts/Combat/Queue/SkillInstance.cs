using System;
using UnityEngine;
using EndlessBattle.Data.ScriptableObjects.Skills;

namespace EndlessBattle.Combat.Queue
{
    [Serializable]
    public class SkillInstance
    {
        public SkillDefinitionSO Definition;
        public float CastTimer;
        public float CooldownTimer;
        public float MaxCooldown;

        public bool IsCasting { get; set; }
        public bool IsInCooldown => CooldownTimer > 0f;

        public float CastProgress => Definition != null && Definition.CastDuration > 0f
            ? Mathf.Clamp01(CastTimer / Definition.CastDuration)
            : 0f;

        public float CooldownProgress => MaxCooldown > 0f
            ? Mathf.Clamp01(1f - (CooldownTimer / MaxCooldown))
            : 1f;

        public SkillInstance(SkillDefinitionSO def)
        {
            Definition = def;
            CastTimer = 0f;
            CooldownTimer = 0f;
            MaxCooldown = def != null ? def.CooldownDuration : 0f;
            IsCasting = false;
        }

        public void StartCast()
        {
            CastTimer = 0f;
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
