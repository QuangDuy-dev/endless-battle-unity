using UnityEngine;

namespace EndlessBattle.Data.ScriptableObjects.States
{
    [CreateAssetMenu(fileName = "FreezeState", menuName = "EndlessBattle/States/Freeze")]
    public class FreezeStateSO : StateEffectSO
    {
        [SerializeField] private bool haltsCooldownTimers = true;

        public bool HaltsCooldownTimers => haltsCooldownTimers;

        public void Configure(string id, string name, float duration)
        {
            // Utility for runtime creation in tests or dynamics
        }
    }
}
