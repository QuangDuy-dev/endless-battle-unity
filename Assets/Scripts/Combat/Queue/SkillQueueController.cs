using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.Skills.Impacts;

namespace EndlessBattle.Combat.Queue
{
    public enum QueueState
    {
        Idle,
        Casting,
        WaitingForConditions
    }

    public class SkillQueueController : MonoBehaviour
    {
        private readonly Queue<SkillInstance> readyQueue = new Queue<SkillInstance>();
        private readonly List<SkillInstance> cooldownList = new List<SkillInstance>();
        private readonly List<SkillInstance> allRegisteredSkills = new List<SkillInstance>();

        private CombatEntity owner;
        public CombatEntity Owner
        {
            get
            {
                if (owner == null) owner = GetComponent<CombatEntity>();
                return owner;
            }
            set => owner = value;
        }

        private SkillInstance currentCastingSkill;
        private float castElapsed;
        private int hitsExecuted;
        private float nextHitTimer;
        private SkillExecutionReport currentReport;

        public QueueState State { get; private set; } = QueueState.Idle;
        public bool IsQueuePaused { get; set; } = false;
        public SkillInstance CurrentCastingSkill => currentCastingSkill;
        public IReadOnlyCollection<SkillInstance> ReadyQueue => readyQueue;
        public IReadOnlyList<SkillInstance> CooldownList => cooldownList;
        public IReadOnlyList<SkillInstance> AllRegisteredSkills => allRegisteredSkills;

        public event Action<SkillInstance> OnCastStarted;
        public event Action<SkillInstance, SkillExecutionReport> OnCastCompleted;

        private void Awake()
        {
            if (owner == null) owner = GetComponent<CombatEntity>();
        }

        public void RegisterSkill(SkillDefinitionSO skillDef)
        {
            if (skillDef == null) return;
            var instance = new SkillInstance(skillDef);
            allRegisteredSkills.Add(instance);
            readyQueue.Enqueue(instance);
        }

        public void SyncWithLoadout(List<SkillDefinitionSO> newSkills)
        {
            Clear();
            if (newSkills == null) return;

            for (int i = 0; i < newSkills.Count; i++)
            {
                RegisterSkill(newSkills[i]);
            }
        }

        public void Clear()
        {
            readyQueue.Clear();
            cooldownList.Clear();
            allRegisteredSkills.Clear();
            currentCastingSkill = null;
            currentReport = null;
            State = QueueState.Idle;
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float deltaTime)
        {
            if (Owner != null && !Owner.IsAlive) return;

            // 1. Process Cooldowns (if not frozen)
            bool isFrozen = Owner != null && Owner.StatusEffects != null && Owner.StatusEffects.IsFrozen;
            if (!isFrozen)
            {
                for (int i = cooldownList.Count - 1; i >= 0; i--)
                {
                    var cdSkill = cooldownList[i];
                    cdSkill.CooldownTimer -= deltaTime;
                    if (cdSkill.CooldownTimer <= 0f)
                    {
                        cdSkill.Reset();
                        cooldownList.RemoveAt(i);
                        readyQueue.Enqueue(cdSkill);
                    }
                }
            }

            // 2. Process Queue Execution
            bool isStunned = Owner != null && Owner.StatusEffects != null && Owner.StatusEffects.IsStunned;
            if (isStunned || isFrozen || IsQueuePaused)
            {
                return;
            }

            if (State == QueueState.Idle || State == QueueState.WaitingForConditions)
            {
                TryStartNextSkill();
            }
            else if (State == QueueState.Casting)
            {
                UpdateCasting(deltaTime);
            }
        }

        private void TryStartNextSkill()
        {
            if (readyQueue.Count == 0)
            {
                State = QueueState.Idle;
                return;
            }

            var nextSkill = readyQueue.Peek();
            if (!CanExecuteSkill(nextSkill))
            {
                // Skill condition not met (e.g. minion slot occupied); waits in queue without consuming cast!
                State = QueueState.WaitingForConditions;
                return;
            }

            // Ready to cast
            readyQueue.Dequeue();
            currentCastingSkill = nextSkill;
            currentCastingSkill.StartCast();
            castElapsed = 0f;
            hitsExecuted = 0;
            nextHitTimer = 0f;
            State = QueueState.Casting;

            currentReport = new SkillExecutionReport(Owner);

            var targets = FilterTargets(currentCastingSkill.Definition);
            if (targets.Count > 0)
            {
                currentReport.PrimaryTarget = targets[0];
            }

            OnCastStarted?.Invoke(currentCastingSkill);
            CombatEventBus.TriggerSkillCastingStarted(new SkillCastContext
            {
                Caster = Owner,
                Skill = currentCastingSkill.Definition,
                CastDuration = currentCastingSkill.Definition.CastDuration,
                Targets = targets
            });
        }

        private bool CanExecuteSkill(SkillInstance skillInstance)
        {
            if (skillInstance == null || skillInstance.Definition == null) return false;
            var def = skillInstance.Definition;

            // Summon check: if skill is a minion summon, check if target slot is free
            if (def.IsSummonSkill && Owner != null && Owner.BattleField != null)
            {
                if (!Owner.BattleField.IsPlayerSlotFree(def.SummonTargetSlot))
                {
                    return false; // Wait until slot opens
                }
            }

            // Wait-in-queue check: if weapon requires valid targets (e.g. Ground-only melee when only flying remain), wait cleanly
            if (def.WaitIfNoValidTargets && !def.IsSummonSkill && def.TargetFilter != null && Owner != null && Owner.BattleField != null)
            {
                var targets = FilterTargets(def);
                if (targets == null || targets.Count == 0)
                {
                    return false;
                }
            }

            return true;
        }

        private List<CombatEntity> FilterTargets(SkillDefinitionSO def)
        {
            if (def == null || def.TargetFilter == null || Owner == null || Owner.BattleField == null)
            {
                return new List<CombatEntity>();
            }
            return def.TargetFilter.FilterTargets(Owner, Owner.BattleField);
        }

        private void UpdateCasting(float deltaTime)
        {
            if (currentCastingSkill == null || currentCastingSkill.Definition == null)
            {
                State = QueueState.Idle;
                return;
            }

            castElapsed += deltaTime;
            currentCastingSkill.CastTimer = castElapsed;

            var def = currentCastingSkill.Definition;
            int totalHits = def.HitCount;

            // Execute hits during casting
            nextHitTimer -= deltaTime;
            if (hitsExecuted < totalHits && nextHitTimer <= 0f)
            {
                ExecuteHitLanded(hitsExecuted, totalHits);
                if (def.DeliveryMethod != null && !def.ReevaluateTargetsPerTick)
                {
                    // Non-channeled DeliveryMethodSO handles all HitCount hits in one routine.
                    hitsExecuted = totalHits;
                }
                else
                {
                    hitsExecuted++;
                    nextHitTimer = Mathf.Max(0.02f, def.DelayBetweenHits);
                }
            }

            // Cast complete
            if (castElapsed >= def.CastDuration)
            {
                // Ensure remaining hits landed (skip forced burst for channeled skills whose duration ended naturally)
                if (!def.ReevaluateTargetsPerTick)
                {
                    while (hitsExecuted < totalHits)
                    {
                        ExecuteHitLanded(hitsExecuted, totalHits);
                        if (def.DeliveryMethod != null)
                        {
                            hitsExecuted = totalHits;
                        }
                        else
                        {
                            hitsExecuted++;
                        }
                    }
                }

                FinishCast();
            }
        }

        private void ExecuteHitLanded(int hitIndex, int totalHits)
        {
            if (currentCastingSkill == null || currentCastingSkill.Definition == null) return;
            var skillDef = currentCastingSkill.Definition;
            var report = currentReport;
            var targets = FilterTargets(skillDef);

            // Channeled / tracking skills: re-evaluate targets on each tick and notify VFX directors to glide smoothly!
            if (skillDef.ReevaluateTargetsPerTick)
            {
                CombatEventBus.TriggerSkillTargetsUpdated(new SkillCastContext
                {
                    Caster = Owner,
                    Skill = skillDef,
                    CastDuration = Mathf.Max(0f, skillDef.CastDuration - castElapsed),
                    Targets = targets
                });

                for (int i = 0; i < targets.Count; i++)
                {
                    var t = targets[i];
                    if (t != null && t.IsAlive)
                    {
                        ApplyImpacts(skillDef, report, t, hitIndex, totalHits);
                    }
                }
                return;
            }

            if (skillDef.DeliveryMethod != null && (targets.Count > 0 || skillDef.IsSummonSkill))
            {
                if (Application.isPlaying && gameObject.activeInHierarchy)
                {
                    StartCoroutine(skillDef.DeliveryMethod.DeliverRoutine(Owner, targets, skillDef, (target, hit, total) =>
                    {
                        ApplyImpacts(skillDef, report, target, hit, total);
                    }));
                }
                else
                {
                    skillDef.DeliveryMethod.Deliver(Owner, targets, skillDef, (target, hit, total) =>
                    {
                        ApplyImpacts(skillDef, report, target, hit, total);
                    });
                }
            }
            else
            {
                // Direct impact execution for Summons, Self-buffs, or delivery-free skills
                if (targets.Count > 0)
                {
                    for (int i = 0; i < targets.Count; i++)
                    {
                        ApplyImpacts(skillDef, report, targets[i], hitIndex, totalHits);
                    }
                }
                else
                {
                    ApplyImpacts(skillDef, report, null, hitIndex, totalHits);
                }
            }
        }

        private void ApplyImpacts(SkillDefinitionSO def, SkillExecutionReport report, CombatEntity target, int hitIndex, int totalHits)
        {
            if (Owner == null || def == null) return;
            if (def.ImpactActions != null)
            {
                for (int i = 0; i < def.ImpactActions.Count; i++)
                {
                    if (def.ImpactActions[i] != null)
                    {
                        def.ImpactActions[i].ExecuteImpact(Owner, target, def, hitIndex, totalHits, report);
                    }
                }
            }
        }

        private void FinishCast()
        {
            var finishedSkill = currentCastingSkill;
            var report = currentReport;

            currentCastingSkill = null;
            currentReport = null;

            // Secondary state effects (e.g. True Damage charge bonus)
            if (Owner != null && Owner.StatusEffects != null && report != null)
            {
                Owner.StatusEffects.ProcessSkillSettlementStates(report);
            }

            OnCastCompleted?.Invoke(finishedSkill, report);
            CombatEventBus.TriggerSkillCastCompleted(new SkillCastContext
            {
                Caster = Owner,
                Skill = finishedSkill.Definition,
                CastDuration = finishedSkill.Definition.CastDuration,
                Targets = null
            });

            // Put skill on cooldown
            float cdr = Owner != null ? Owner.TotalStats.GlobalCDR : 0f;
            float effectiveCooldown = finishedSkill.Definition.CooldownDuration * Mathf.Max(0.1f, 1f - cdr);
            finishedSkill.StartCooldown(effectiveCooldown);
            cooldownList.Add(finishedSkill);

            State = QueueState.Idle;
        }
    }
}
