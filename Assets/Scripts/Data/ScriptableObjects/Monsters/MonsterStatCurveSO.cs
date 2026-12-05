using UnityEngine;

namespace EndlessBattle.Data.ScriptableObjects.Monsters
{
    [CreateAssetMenu(fileName = "MonsterStatCurve", menuName = "EndlessBattle/Monsters/MonsterStatCurve")]
    public class MonsterStatCurveSO : ScriptableObject
    {
        [SerializeField] private float hpGrowthPerRound = 0.25f;  // +25% per round
        [SerializeField] private float atkGrowthPerRound = 0.18f; // +18% per round
        [SerializeField] private float defGrowthPerRound = 0.12f; // +12% per round
        [SerializeField] private float waveMultiplier = 0.03f;    // +3% per wave inside a round

        public float GetHpMultiplier(int roundIndex, int waveIndex)
        {
            float roundFactor = 1f + Mathf.Max(0, roundIndex - 1) * hpGrowthPerRound;
            float waveFactor = 1f + Mathf.Max(0, waveIndex - 1) * waveMultiplier;
            return roundFactor * waveFactor;
        }

        public float GetAtkMultiplier(int roundIndex, int waveIndex)
        {
            float roundFactor = 1f + Mathf.Max(0, roundIndex - 1) * atkGrowthPerRound;
            float waveFactor = 1f + Mathf.Max(0, waveIndex - 1) * waveMultiplier;
            return roundFactor * waveFactor;
        }

        public float GetDefMultiplier(int roundIndex, int waveIndex)
        {
            float roundFactor = 1f + Mathf.Max(0, roundIndex - 1) * defGrowthPerRound;
            float waveFactor = 1f + Mathf.Max(0, waveIndex - 1) * waveMultiplier;
            return roundFactor * waveFactor;
        }
    }
}
