namespace EndlessBattle.Core.Enums
{
    public enum EquipmentOwnerScope
    {
        Shared = 0,
        HeroOnly = 1,
        EnemyOnly = 2
    }

    public enum MonsterRole
    {
        Normal = 0,
        MiniBoss = 1,
        Boss = 2,
        Summon = 3
    }

    public enum PassiveTriggerType
    {
        OnEquip = 0,
        OnCastStart = 1,
        OnHit = 2,
        OnCrit = 3,
        OnKill = 4,
        EveryNthCast = 5,
        OnDamaged = 6,
        ChainSynergy = 7,
        OnStateApplied = 8
    }

    public enum SkillConditionType
    {
        Always = 0,
        IsFinalHit = 1,
        IsCriticalHit = 2,
        TargetHasState = 3,
        CasterHasState = 4,
        TargetHpBelowPercent = 5,
        CasterHpBelowPercent = 6,
        CastCountMultipleOf = 7,
        TargetCountAtLeast = 8,
        TargetIsHighOrSuperHigh = 9
    }
}
