using UnityEngine;

namespace EndlessBattle.Data.ScriptableObjects.Monsters
{
    [CreateAssetMenu(fileName = "MonsterStatCurve", menuName = "EndlessBattle/Monsters/MonsterStatCurve")]
    public class MonsterStatCurveSO : ScriptableObject
    {
        [Header("Stat Scaling (1 Round ≈ 10 Hero Levels Target)")]
        [Tooltip("Compound HP multiplier per Round for Rounds 1..9 (1.65^8 ≈ 54.8x at Round 9 vs Lv90 Hero DPS).")]
        [SerializeField] private float hpCompoundPerRound = 1.65f;
        [Tooltip("Compound ATK multiplier per Round for Rounds 1..9 (1.46^8 ≈ 20.6x at Round 9).")]
        [SerializeField] private float atkCompoundPerRound = 1.46f;
        [Tooltip("Sublinear Defense multiplier scale so asymptotic 100/(100+Def) stays challenging without becoming unkillable.")]
        [SerializeField] private float defScaleFactor = 0.48f;
        [SerializeField] private float defPowerExponent = 1.15f;
        [SerializeField] private float waveMultiplier = 0.045f; // +4.5% per wave inside a round

        [Header("Endgame Escalation (Round 10+, Post Lv 90)")]
        [Tooltip("Rounds > 9 escalate exponentially to require special gear sets + Wish Star talents.")]
        [SerializeField] private int endgameStartRound = 9;
        [SerializeField] private float endgameExtraHpCompound = 1.38f;
        [SerializeField] private float endgameExtraAtkCompound = 1.28f;

        [Header("Intentional 'Kẹt Round' Economy Pacing (~65% of 10-Level EXP per single pass)")]
        [SerializeField] private float baseExpMultiplier = 1.55f;
        [SerializeField] private float expRoundExponent = 2.02f;
        [SerializeField] private float baseGoldMultiplier = 1.20f;
        [SerializeField] private float goldRoundExponent = 1.42f;
        [SerializeField] private float rewardWaveBonus = 0.05f;

        [Header("Enemy Weight & Cadence Scaling (Normal Monsters)")]
        [SerializeField] private int roundsPerBonusWeight = 2;
        [SerializeField] private int maxBonusWeight = 6;
        [SerializeField] private int roundsPerBonusSlot = 3;
        [SerializeField] private int maxBonusSlots = 3;
        [SerializeField] private float cooldownReductionPerRound = 0.03f;
        [SerializeField] private float minCooldownScale = 0.70f;

        public float GetHpMultiplier(int roundIndex, int waveIndex)
        {
            int r = Mathf.Max(1, roundIndex);
            int w = Mathf.Max(1, waveIndex);
            int baseSteps = Mathf.Min(r, endgameStartRound) - 1;
            int endgameSteps = Mathf.Max(0, r - endgameStartRound);

            float roundFactor = Mathf.Pow(Mathf.Max(1f, hpCompoundPerRound), baseSteps)
                              * Mathf.Pow(Mathf.Max(1f, hpCompoundPerRound * endgameExtraHpCompound), endgameSteps);
            float waveFactor = 1f + (w - 1) * Mathf.Max(0f, waveMultiplier);
            return roundFactor * waveFactor;
        }

        public float GetAtkMultiplier(int roundIndex, int waveIndex)
        {
            int r = Mathf.Max(1, roundIndex);
            int w = Mathf.Max(1, waveIndex);
            int baseSteps = Mathf.Min(r, endgameStartRound) - 1;
            int endgameSteps = Mathf.Max(0, r - endgameStartRound);

            float roundFactor = Mathf.Pow(Mathf.Max(1f, atkCompoundPerRound), baseSteps)
                              * Mathf.Pow(Mathf.Max(1f, atkCompoundPerRound * endgameExtraAtkCompound), endgameSteps);
            float waveFactor = 1f + (w - 1) * (Mathf.Max(0f, waveMultiplier) * 0.85f);
            return roundFactor * waveFactor;
        }

        public float GetDefMultiplier(int roundIndex, int waveIndex)
        {
            int r = Mathf.Max(1, roundIndex);
            int w = Mathf.Max(1, waveIndex);
            float roundFactor = 1f + Mathf.Max(0f, defScaleFactor) * Mathf.Pow(r - 1, Mathf.Max(0.5f, defPowerExponent));
            float waveFactor = 1f + (w - 1) * (Mathf.Max(0f, waveMultiplier) * 0.5f);
            return roundFactor * waveFactor;
        }

        public float GetExpMultiplier(int roundIndex, int waveIndex)
        {
            int r = Mathf.Max(1, roundIndex);
            int w = Mathf.Max(1, waveIndex);
            float roundFactor = Mathf.Max(0.2f, baseExpMultiplier) * Mathf.Pow(r, Mathf.Max(0f, expRoundExponent));
            float waveFactor = 1f + (w - 1) * Mathf.Max(0f, rewardWaveBonus);
            return roundFactor * waveFactor;
        }

        public float GetGoldMultiplier(int roundIndex, int waveIndex)
        {
            int r = Mathf.Max(1, roundIndex);
            int w = Mathf.Max(1, waveIndex);
            float roundFactor = Mathf.Max(0.2f, baseGoldMultiplier) * Mathf.Pow(r, Mathf.Max(0f, goldRoundExponent));
            float waveFactor = 1f + (w - 1) * Mathf.Max(0f, rewardWaveBonus);
            return roundFactor * waveFactor;
        }

        public int GetBonusEnemyWeight(int roundIndex)
        {
            if (roundsPerBonusWeight <= 0) return 0;
            int bonus = Mathf.Max(0, roundIndex - 1) / roundsPerBonusWeight;
            return Mathf.Clamp(bonus, 0, Mathf.Max(0, maxBonusWeight));
        }

        public int GetBonusEnemySlots(int roundIndex)
        {
            if (roundsPerBonusSlot <= 0) return 0;
            int bonus = Mathf.Max(0, roundIndex - 1) / roundsPerBonusSlot;
            return Mathf.Clamp(bonus, 0, Mathf.Max(0, maxBonusSlots));
        }

        public float GetEnemyCooldownScale(int roundIndex)
        {
            int r = Mathf.Max(1, roundIndex);
            float raw = 1f - (r - 1) * Mathf.Max(0f, cooldownReductionPerRound);
            return Mathf.Clamp(raw, Mathf.Clamp(minCooldownScale, 0.35f, 1f), 1f);
        }

        public static float LevelToEquivalentRound(int monsterLevel)
        {
            return 1f + (Mathf.Max(1, monsterLevel) - 1) / 10f;
        }

        public float GetHpMultiplierForLevel(int monsterLevel)
        {
            float r = LevelToEquivalentRound(monsterLevel);
            float baseSteps = Mathf.Min(r, endgameStartRound) - 1f;
            float endgameSteps = Mathf.Max(0f, r - endgameStartRound);
            return Mathf.Pow(Mathf.Max(1f, hpCompoundPerRound), baseSteps)
                 * Mathf.Pow(Mathf.Max(1f, hpCompoundPerRound * endgameExtraHpCompound), endgameSteps);
        }

        public float GetAtkMultiplierForLevel(int monsterLevel)
        {
            float r = LevelToEquivalentRound(monsterLevel);
            float baseSteps = Mathf.Min(r, endgameStartRound) - 1f;
            float endgameSteps = Mathf.Max(0f, r - endgameStartRound);
            return Mathf.Pow(Mathf.Max(1f, atkCompoundPerRound), baseSteps)
                 * Mathf.Pow(Mathf.Max(1f, atkCompoundPerRound * endgameExtraAtkCompound), endgameSteps);
        }

        public float GetDefMultiplierForLevel(int monsterLevel)
        {
            float r = LevelToEquivalentRound(monsterLevel);
            return 1f + Mathf.Max(0f, defScaleFactor) * Mathf.Pow(Mathf.Max(0f, r - 1f), Mathf.Max(0.5f, defPowerExponent));
        }

        public float GetExpMultiplierForLevel(int monsterLevel)
        {
            float r = LevelToEquivalentRound(monsterLevel);
            return Mathf.Max(0.2f, baseExpMultiplier) * Mathf.Pow(r, Mathf.Max(0f, expRoundExponent));
        }

        public float GetGoldMultiplierForLevel(int monsterLevel)
        {
            float r = LevelToEquivalentRound(monsterLevel);
            return Mathf.Max(0.2f, baseGoldMultiplier) * Mathf.Pow(r, Mathf.Max(0f, goldRoundExponent));
        }

        public int GetBonusEnemyWeightForLevel(int monsterLevel)
        {
            if (roundsPerBonusWeight <= 0) return 0;
            int eqRound = Mathf.FloorToInt(LevelToEquivalentRound(monsterLevel));
            return Mathf.Clamp(Mathf.Max(0, eqRound - 1) / roundsPerBonusWeight, 0, Mathf.Max(0, maxBonusWeight));
        }

        public int GetBonusEnemySlotsForLevel(int monsterLevel)
        {
            if (roundsPerBonusSlot <= 0) return 0;
            int eqRound = Mathf.FloorToInt(LevelToEquivalentRound(monsterLevel));
            return Mathf.Clamp(Mathf.Max(0, eqRound - 1) / roundsPerBonusSlot, 0, Mathf.Max(0, maxBonusSlots));
        }

        public float GetEnemyCooldownScaleForLevel(int monsterLevel)
        {
            float r = LevelToEquivalentRound(monsterLevel);
            float raw = 1f - (r - 1f) * Mathf.Max(0f, cooldownReductionPerRound);
            return Mathf.Clamp(raw, Mathf.Clamp(minCooldownScale, 0.35f, 1f), 1f);
        }

        public static int GetRoundLevelCap(int roundIndex)
        {
            return Mathf.Clamp(Mathf.Max(1, roundIndex) * 10, 10, 90);
        }

        public static int CalculateDropItemLevel(int heroLevel, int roundIndex)
        {
            int cap = GetRoundLevelCap(roundIndex);
            return Mathf.Clamp(Mathf.Min(Mathf.Max(1, heroLevel), cap), 1, 90);
        }
    }
}
