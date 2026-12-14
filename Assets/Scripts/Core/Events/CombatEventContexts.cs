using System.Collections.Generic;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Core.Events
{
    public struct DamageContext
    {
        public object Attacker;
        public object Target;
        public float RawDamage;
        public DamageType DamageType;
        public ElementalType ElementalType;
        public bool IsCrit;
        public float DamageAfterDef;
        public float FinalDamage;
        public float ShieldAbsorbed;
        public float HpDamage;
        public float TrueDamageBonus;
        public int HitIndex;
        public int TotalHits;
    }

    public struct SkillCastContext
    {
        public object Caster;
        public object Skill;
        public object SkillInstance;
        public ElementalType EffectiveElement;
        public float CastDuration;
        public IReadOnlyList<object> Targets;
    }

    public struct SkillHitContext
    {
        public object Caster;
        public object Target;
        public object Skill;
        public int HitIndex;
        public int TotalHits;
        public DamageContext DamageResult;
    }

    public struct StateEventContext
    {
        public object Target;
        public object Source;
        public string StateId;
        public float Duration;
        public int Stacks;
    }

    public struct ShieldEventContext
    {
        public object Target;
        public float CurrentShield;
        public float MaxShield;
        public float Delta;
    }

    public struct WaveEventContext
    {
        public int RoundIndex;
        public int WaveIndex;
        public int TotalWaves;
        public int EnemiesRemaining;
    }

    public struct EntityLifecycleContext
    {
        public object Entity;
        public bool IsPlayerSide;
        public int SlotIndex;
    }
}
