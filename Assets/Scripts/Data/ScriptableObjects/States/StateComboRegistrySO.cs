using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Data.ScriptableObjects.Skills;

namespace EndlessBattle.Data.ScriptableObjects.States
{
    [Serializable]
    public class StateComboRule
    {
        public string ComboName = "Combo";
        [Tooltip("Special state currently active on the target.")]
        public StateEffectSO ExistingState;
        [Tooltip("Incoming special state being applied to trigger the combo.")]
        public StateEffectSO TriggeringState;
        public bool ConsumeExistingState = true;
        public bool ConsumeTriggeringState = true;
        public List<ImpactActionSO> BonusImpacts = new List<ImpactActionSO>();
        public string ComboVfxKey = "";
    }

    /// <summary>
    /// Data-Driven registry of cross-debuff / special state interactions (independent from Elements!).
    /// Example: Burning + Poisoned -> Explosive Detonation; Frozen + Shatter -> True Damage burst.
    /// </summary>
    [CreateAssetMenu(fileName = "StateComboRegistry", menuName = "EndlessBattle/States/StateComboRegistry")]
    public class StateComboRegistrySO : ScriptableObject
    {
        [SerializeField] private List<StateComboRule> rules = new List<StateComboRule>();

        public IReadOnlyList<StateComboRule> Rules => rules;

        public void SetRules(List<StateComboRule> newRules)
        {
            rules = newRules ?? new List<StateComboRule>();
        }

        public bool TryResolveCombos(
            CombatEntity target,
            CombatEntity source,
            StateEffectSO incomingState,
            out bool suppressIncomingApplication)
        {
            suppressIncomingApplication = false;
            if (target == null || target.StatusEffects == null || incomingState == null || rules == null)
            {
                return false;
            }

            bool triggeredAny = false;
            var active = target.StatusEffects.ActiveStates;

            for (int r = 0; r < rules.Count; r++)
            {
                var rule = rules[r];
                if (rule == null || rule.ExistingState == null || rule.TriggeringState == null) continue;
                if (rule.TriggeringState.StateId != incomingState.StateId) continue;

                bool hasExisting = false;
                for (int a = 0; a < active.Count; a++)
                {
                    if (active[a].Effect != null && active[a].Effect.StateId == rule.ExistingState.StateId)
                    {
                        hasExisting = true;
                        break;
                    }
                }

                if (!hasExisting) continue;

                triggeredAny = true;
                if (rule.ConsumeExistingState)
                {
                    target.StatusEffects.RemoveState(rule.ExistingState.StateId);
                }
                if (rule.ConsumeTriggeringState)
                {
                    suppressIncomingApplication = true;
                }

                if (rule.BonusImpacts != null && source != null && target.IsAlive)
                {
                    var ctx = new SkillExecutionContext
                    {
                        Caster = source,
                        Target = target,
                        TriggeredStateId = incomingState.StateId
                    };
                    for (int i = 0; i < rule.BonusImpacts.Count; i++)
                    {
                        if (rule.BonusImpacts[i] != null)
                        {
                            rule.BonusImpacts[i].ExecuteImpact(ctx);
                        }
                    }
                }

                break;
            }

            return triggeredAny;
        }
    }
}
