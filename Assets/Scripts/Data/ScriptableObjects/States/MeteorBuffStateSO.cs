using UnityEngine;

namespace EndlessBattle.Data.ScriptableObjects.States
{
    [CreateAssetMenu(fileName = "MeteorBuffState", menuName = "EndlessBattle/States/MeteorBuff")]
    public class MeteorBuffStateSO : StateEffectSO
    {
        [SerializeField] private float meteorDamageMultiplier = 1.2f;
        public float MeteorDamageMultiplier => meteorDamageMultiplier;
    }
}
