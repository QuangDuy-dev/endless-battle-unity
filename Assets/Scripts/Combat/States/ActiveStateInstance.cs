using System;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Data.ScriptableObjects.States;

namespace EndlessBattle.Combat.States
{
    [Serializable]
    public class ActiveStateInstance
    {
        public StateEffectSO Effect;
        public CombatEntity Source;
        public float RemainingDuration;
        public float Potency;
        public int Stacks;
        public int ChargesRemaining;

        public bool IsExpired => RemainingDuration <= 0f && (ChargesRemaining <= 0);

        public ActiveStateInstance(StateEffectSO effect, CombatEntity source, float duration, float potency, int stacks = 1)
        {
            Effect = effect;
            Source = source;
            RemainingDuration = duration;
            Potency = potency;
            Stacks = stacks;

            if (effect is TrueDamageChargeStateSO chargeState)
            {
                ChargesRemaining = chargeState.InitialCharges;
            }
            else
            {
                ChargesRemaining = 0;
            }
        }
    }
}
