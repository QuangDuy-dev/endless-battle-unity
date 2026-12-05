using UnityEngine;
using EndlessBattle.Combat.Entities;

namespace EndlessBattle.Data.ScriptableObjects.States
{
    [CreateAssetMenu(fileName = "ShieldState", menuName = "EndlessBattle/States/Shield")]
    public class ShieldStateSO : StateEffectSO
    {
        public override void OnApplied(CombatEntity target, CombatEntity source, float duration, float potency)
        {
            if (target != null && target.Health != null)
            {
                target.Health.AddShield(potency, duration);
            }
        }
    }
}
