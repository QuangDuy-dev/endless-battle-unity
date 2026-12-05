using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.States
{
    [CreateAssetMenu(fileName = "MeteorStormState", menuName = "EndlessBattle/States/MeteorStorm")]
    public class MeteorStormStateSO : StateEffectSO
    {
        [SerializeField] private float meteorDamage = 50f;
        [SerializeField] private ElementalType elementalType = ElementalType.Fire;

        public float MeteorDamage => meteorDamage;
        public ElementalType ElementalType => elementalType;

        public void Configure(float damage, ElementalType element)
        {
            meteorDamage = damage;
            elementalType = element;
        }

        public void TriggerMeteorImpact(CombatEntity caster, CombatEntity target)
        {
            if (caster == null || target == null || !target.IsAlive) return;

            target.Health.TakeDamage(meteorDamage, DamageType.Magic, elementalType, false);
        }
    }
}
