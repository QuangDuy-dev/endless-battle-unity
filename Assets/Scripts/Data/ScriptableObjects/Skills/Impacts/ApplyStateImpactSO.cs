using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Data.ScriptableObjects.States;

namespace EndlessBattle.Data.ScriptableObjects.Skills.Impacts
{
    [CreateAssetMenu(fileName = "ApplyStateImpact", menuName = "EndlessBattle/Skills/Impacts/ApplyStateImpact")]
    public class ApplyStateImpactSO : ImpactActionSO
    {
        [SerializeField] private StateEffectSO stateEffect;
        [SerializeField] private float duration = 3.0f;
        [SerializeField] private float potency = 1.0f;
        [SerializeField] private float potencyPerItemLevel = 0f;
        [SerializeField] [Range(0f, 100f)] private float chancePercent = 100f;
        [SerializeField] private bool applyToCaster = false;

        public StateEffectSO StateEffect => stateEffect;
        public float Duration => duration;
        public float Potency => potency;
        public float ChancePercent => chancePercent;
        public bool ApplyToCaster => applyToCaster;

        public void Configure(StateEffectSO state, float dur, float pot, float chance = 100f, bool toCaster = false)
        {
            stateEffect = state;
            duration = dur;
            potency = pot;
            chancePercent = chance;
            applyToCaster = toCaster;
        }

        public override void ExecuteImpact(SkillExecutionContext context)
        {
            if (context == null || stateEffect == null) return;
            if (Random.Range(0f, 100f) > chancePercent) return;

            var destination = applyToCaster ? context.Caster : context.Target;
            if (destination != null && destination.IsAlive && destination.StatusEffects != null)
            {
                float scaledPotency = potency + potencyPerItemLevel * Mathf.Max(0, context.SourceItemLevel - 1);
                destination.StatusEffects.ApplyState(stateEffect, context.Caster, duration, scaledPotency);
                context.TriggeredStateId = stateEffect.StateId;
            }
        }

        public override void ExecuteImpact(
            CombatEntity caster,
            CombatEntity target,
            SkillDefinitionSO skill,
            int hitIndex,
            int totalHits,
            SkillExecutionReport report)
        {
            if (stateEffect == null) return;
            if (Random.Range(0f, 100f) > chancePercent) return;

            var destination = applyToCaster ? caster : target;
            if (destination != null && destination.IsAlive && destination.StatusEffects != null)
            {
                destination.StatusEffects.ApplyState(stateEffect, caster, duration, potency);
            }
        }
    }
}
