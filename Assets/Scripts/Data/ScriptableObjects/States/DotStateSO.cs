using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.States
{
    [CreateAssetMenu(fileName = "DotState", menuName = "EndlessBattle/States/DoT")]
    public class DotStateSO : StateEffectSO
    {
        [SerializeField] private float damagePerTick = 15f;
        [SerializeField] private float tickInterval = 1.0f;
        [SerializeField] private DamageType damageType = DamageType.Magic;
        [SerializeField] private ElementalType elementalType = ElementalType.Fire;

        private float intervalTimer = 0f;

        public float DamagePerTick => damagePerTick;
        public float TickInterval => tickInterval;
        public DamageType DamageType => damageType;
        public ElementalType ElementalType => elementalType;

        public void Configure(float dmgPerTick, float interval, DamageType dmgType, ElementalType elemType)
        {
            damagePerTick = dmgPerTick;
            tickInterval = Mathf.Max(0.1f, interval);
            damageType = dmgType;
            elementalType = elemType;
            intervalTimer = 0f;
        }

        public override void OnApplied(CombatEntity target, CombatEntity source, float duration, float potency)
        {
            intervalTimer = 0f;
            if (potency > 0f)
            {
                damagePerTick = potency;
            }
        }

        public override void OnTick(CombatEntity target, float deltaTime)
        {
            if (target == null || !target.IsAlive) return;

            intervalTimer += deltaTime;
            if (intervalTimer >= tickInterval)
            {
                intervalTimer -= tickInterval;
                target.Health.TakeDamage(damagePerTick, damageType, elementalType, false);
            }
        }
    }
}
