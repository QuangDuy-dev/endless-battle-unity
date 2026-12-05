using UnityEngine;

namespace EndlessBattle.Data.ScriptableObjects.States
{
    [CreateAssetMenu(fileName = "TrueDamageChargeState", menuName = "EndlessBattle/States/TrueDamageCharge")]
    public class TrueDamageChargeStateSO : StateEffectSO
    {
        [SerializeField] private int initialCharges = 5;
        [SerializeField] private float trueDamagePercent = 25f; // 25% of final damage

        public int InitialCharges => initialCharges;
        public float TrueDamagePercent => trueDamagePercent;

        public void Configure(int charges, float percent)
        {
            initialCharges = charges;
            trueDamagePercent = percent;
        }
    }
}
