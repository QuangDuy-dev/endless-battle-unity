using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Impacts
{
    [CreateAssetMenu(fileName = "ShieldImpact", menuName = "EndlessBattle/Skills/Impacts/ShieldImpact")]
    public class ShieldImpactSO : ImpactActionSO
    {
        [SerializeField] private float shieldBaseAmount = 50f;
        [SerializeField] private float duration = 5.0f;
        [SerializeField] private bool applyToCaster = true;

        public float ShieldBaseAmount => shieldBaseAmount;
        public float Duration => duration;
        public bool ApplyToCaster => applyToCaster;

        public void Configure(float baseAmount, float dur, bool toCaster = true)
        {
            shieldBaseAmount = baseAmount;
            duration = dur;
            applyToCaster = toCaster;
        }

        public override void ExecuteImpact(
            CombatEntity caster,
            CombatEntity target,
            SkillDefinitionSO skill,
            int hitIndex,
            int totalHits,
            SkillExecutionReport report)
        {
            var destination = applyToCaster ? caster : target;
            if (destination != null && destination.IsAlive && destination.Health != null)
            {
                destination.Health.AddShield(shieldBaseAmount, duration);
            }
        }
    }
}
