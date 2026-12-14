using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.States;

namespace EndlessBattle.Combat.States
{
    public class StatusEffectManager : MonoBehaviour
    {
        [SerializeField] private StateComboRegistrySO comboRegistry;
        public StateComboRegistrySO ComboRegistry { get => comboRegistry; set => comboRegistry = value; }
        private readonly List<ActiveStateInstance> activeStates = new List<ActiveStateInstance>();
        private readonly List<IndependentDoTInstance> activeIndependentDots = new List<IndependentDoTInstance>();
        private CombatEntity owner;

        [Serializable]
        public class IndependentDoTInstance
        {
            public string DotType;
            public CombatEntity Source;
            public int RemainingHits;
            public float TickInterval;
            public float TickTimer;
            public float DamagePerHit;
        }

        public IReadOnlyList<IndependentDoTInstance> ActiveIndependentDots => activeIndependentDots;
        public CombatEntity Owner
        {
            get
            {
                if (owner == null) owner = GetComponent<CombatEntity>();
                return owner;
            }
            set => owner = value;
        }

        public IReadOnlyList<ActiveStateInstance> ActiveStates => activeStates;

        public bool IsStunned { get; private set; }
        public bool IsFrozen { get; private set; }

        public event Action<ActiveStateInstance> StateApplied;
        public event Action<ActiveStateInstance> StateExpired;

        private void Awake()
        {
            if (owner == null) owner = GetComponent<CombatEntity>();
        }

        public void ApplyState(StateEffectSO effect, CombatEntity source, float duration, float potency)
        {
            if (effect == null || (Owner != null && !Owner.IsAlive)) return;

            var existing = activeStates.Find(s => s.Effect != null && s.Effect.StateId == effect.StateId);
            if (existing != null)
            {
                // Refresh duration and stack if allowed
                existing.RemainingDuration = Mathf.Max(existing.RemainingDuration, duration);
                if (existing.Stacks < effect.MaxStacks)
                {
                    existing.Stacks++;
                }
                if (effect is TrueDamageChargeStateSO charge)
                {
                    existing.ChargesRemaining = charge.InitialCharges;
                }
            }
            else
            {
                var instance = new ActiveStateInstance(effect, source, duration, potency);
                activeStates.Add(instance);
                effect.OnApplied(Owner, source, duration, potency);
                StateApplied?.Invoke(instance);

                CombatEventBus.TriggerStateApplied(new StateEventContext
                {
                    Target = Owner != null ? Owner.gameObject : gameObject,
                    Source = source != null ? source.gameObject : null,
                    StateId = effect.StateId,
                    Duration = duration,
                    Stacks = 1
                });
            }

            RecalculateFlags();

            if (effect is StunStateSO && Owner != null && Owner.SkillQueue != null)
            {
                float extraCd = StatusRuleConfigSO.LoadOrDefault().StunExtraCooldownSeconds;
                if (extraCd > 0f) Owner.SkillQueue.AddCooldownPenaltyToAll(extraCd);
            }
        }

        public void ApplyIndependentDoT(string dotType, CombatEntity source, float triggeringHitDamage, int overrideHits = 0, float overrideDuration = 0f, float overridePercentPerHit = 0f)
        {
            if (Owner == null || !Owner.IsAlive) return;
            var cfg = StatusRuleConfigSO.LoadOrDefault();
            bool isPoison = string.Equals(dotType, "Poison", StringComparison.OrdinalIgnoreCase);
            int hits = overrideHits > 0 ? overrideHits : (isPoison ? cfg.PoisonHitCount : cfg.BurnHitCount);
            float dur = overrideDuration > 0f ? overrideDuration : (isPoison ? cfg.PoisonDuration : cfg.BurnDuration);
            float pct = overridePercentPerHit > 0f ? overridePercentPerHit : (isPoison ? cfg.PoisonDamagePercentPerHit : cfg.BurnDamagePercentPerHit);
            float dmgPerHit = Mathf.Max(1f, triggeringHitDamage * pct);
            float interval = Mathf.Max(0.05f, dur / Mathf.Max(1, hits));
            activeIndependentDots.Add(new IndependentDoTInstance
            {
                DotType = isPoison ? "Poison" : "Burn",
                Source = source,
                RemainingHits = hits,
                TickInterval = interval,
                TickTimer = interval,
                DamagePerHit = dmgPerHit
            });
        }

        public void RemoveState(string stateId)
        {
            for (int i = activeStates.Count - 1; i >= 0; i--)
            {
                if (activeStates[i].Effect != null && activeStates[i].Effect.StateId == stateId)
                {
                    var exp = activeStates[i];
                    exp.Effect.OnExpired(Owner);
                    activeStates.RemoveAt(i);
                    StateExpired?.Invoke(exp);

                    CombatEventBus.TriggerStateExpired(new StateEventContext
                    {
                        Target = Owner != null ? Owner.gameObject : gameObject,
                        StateId = stateId
                    });
                }
            }
            RecalculateFlags();
        }

        public void Tick(float deltaTime)
        {
            for (int i = activeStates.Count - 1; i >= 0; i--)
            {
                if (i >= activeStates.Count) continue;
                var state = activeStates[i];
                if (state.RemainingDuration > 0f)
                {
                    state.RemainingDuration -= deltaTime;
                    state.Effect?.OnTick(Owner, deltaTime);
                }

                if (i >= activeStates.Count) continue;
                if (state.RemainingDuration <= 0f && state.ChargesRemaining <= 0)
                {
                    state.Effect?.OnExpired(Owner);
                    activeStates.RemoveAt(i);
                    StateExpired?.Invoke(state);

                    CombatEventBus.TriggerStateExpired(new StateEventContext
                    {
                        Target = Owner != null ? Owner.gameObject : gameObject,
                        StateId = state.Effect != null ? state.Effect.StateId : ""
                    });
                }
            }
            // Tick independent-stacking Burn & Poison DoT instances
            for (int i = activeIndependentDots.Count - 1; i >= 0; i--)
            {
                if (i >= activeIndependentDots.Count || Owner == null || !Owner.IsAlive) break;
                var dot = activeIndependentDots[i];
                dot.TickTimer -= deltaTime;
                while (dot.TickTimer <= 0f && dot.RemainingHits > 0 && Owner != null && Owner.IsAlive)
                {
                    dot.TickTimer += dot.TickInterval;
                    dot.RemainingHits--;
                    ElementalType elem = dot.DotType == "Poison" ? ElementalType.Nature : ElementalType.Fire;
                    Owner.Health?.TakeDamage(dot.DamagePerHit, DamageType.TrueDamage, elem, false);
                }
                if (i < activeIndependentDots.Count && activeIndependentDots[i] == dot && dot.RemainingHits <= 0)
                {
                    activeIndependentDots.RemoveAt(i);
                }
            }

            RecalculateFlags();
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        private void RecalculateFlags()
        {
            IsStunned = false;
            IsFrozen = false;

            for (int i = 0; i < activeStates.Count; i++)
            {
                var eff = activeStates[i].Effect;
                if (eff is StunStateSO) IsStunned = true;
                if (eff is FreezeStateSO) IsFrozen = true;
            }
        }

        /// <summary>
        /// Triggered after a skill completes all hits to check for reactive states (e.g. TrueDamageCharge, MeteorStorm).
        /// </summary>
        public void ProcessSkillSettlementStates(SkillExecutionReport report)
        {
            if (report == null || report.PrimaryTarget == null || !report.PrimaryTarget.IsAlive) return;

            for (int i = activeStates.Count - 1; i >= 0; i--)
            {
                var state = activeStates[i];
                if (state.Effect is TrueDamageChargeStateSO chargeState && state.ChargesRemaining > 0)
                {
                    state.ChargesRemaining--;

                    // 25% True Damage bonus based on report.TotalFinalDamage
                    float trueDmgBonus = report.TotalFinalDamage * (chargeState.TrueDamagePercent / 100f);
                    if (trueDmgBonus > 0f)
                    {
                        var applied = report.PrimaryTarget.Health.TakeDamage(
                            trueDmgBonus,
                            DamageType.TrueDamage,
                            ElementalType.None,
                            false);

                        report.AddHit(applied.FinalDamage, 0f, applied.HpDamage, applied.FinalDamage, false);
                    }

                    if (state.ChargesRemaining <= 0)
                    {
                        state.RemainingDuration = 0f; // expire immediately
                    }
                }
                else if (state.Effect is MeteorStormStateSO meteorState)
                {
                    meteorState.TriggerMeteorImpact(Owner, report.PrimaryTarget);
                }
            }

            RecalculateFlags();
        }

        public void Clear()
        {
            activeStates.Clear();
            activeIndependentDots.Clear();
            IsStunned = false;
            IsFrozen = false;
        }
    }
}
