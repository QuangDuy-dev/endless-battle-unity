namespace EndlessBattle.Core.Enums
{
    public enum RoundModeType
    {
        MainEndless = 0,
        Dungeon = 1
    }

    public enum DungeonDifficultyTier
    {
        Easy_Lv30 = 0,
        Normal_Lv60 = 1,
        Hard_Lv90 = 2,
        Nightmare_Lv120 = 3
    }

    public enum BossCoexistPolicy
    {
        AllowAny = 0,
        NoOtherBosses = 1,
        SoloOnly = 2
    }

    public enum SubWaveSpawnMode
    {
        FixedGroup = 0,
        ContinuousNormalOnly = 1,
        BossWithContinuousNormal = 2,
        SoloBossAndSummons = 3,
        BossRush = 4
    }

    public enum InventoryItemKind
    {
        Equipment = 0,
        RewardChest = 1,
        DungeonKey = 2
    }
}
