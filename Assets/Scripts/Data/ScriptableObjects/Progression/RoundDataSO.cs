using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Data.ScriptableObjects.Monsters;

namespace EndlessBattle.Data.ScriptableObjects.Progression
{
    [CreateAssetMenu(fileName = "NewRound", menuName = "EndlessBattle/Progression/RoundData")]
    public class RoundDataSO : ScriptableObject
    {
        [SerializeField] private int roundIndex = 1;
        [SerializeField] private List<WaveDataSO> waves = new List<WaveDataSO>();
        [SerializeField] private MonsterDataSO bossData;

        public int RoundIndex => roundIndex;
        public IReadOnlyList<WaveDataSO> Waves => waves;
        public MonsterDataSO BossData => bossData;

        public void SetRuntimeValues(int index, List<WaveDataSO> waveList, MonsterDataSO boss = null)
        {
            roundIndex = index;
            waves = waveList ?? new List<WaveDataSO>();
            bossData = boss;
        }
    }
}
