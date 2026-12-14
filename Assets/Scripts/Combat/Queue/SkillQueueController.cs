using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.Equipment;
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
        private float initialStartDelay;
        private SkillExecutionReport currentReport;

        public QueueState State { get; private set; } = QueueState.Idle;
        public bool IsQueuePaused { get; set; } = false;
        public float CooldownMultiplier { get; set; } = 1f;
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
            RegisterSkill(skillDef, ElementalType.None, null, null);
        }

        public void RegisterSkill(
            SkillDefinitionSO skillDef,
            ElementalType effectiveElement,
            string sourceItemInstanceId,
            Sprite sourceItemIcon,
            EquipmentDataSO sourceEquipment = null,
            IReadOnlyList<ElementalType> effectiveElements = null,
            int itemLevel = 1,
            int chainIndex = -1)
        {
            if (skillDef == null) return;
            var instance = new SkillInstance(
                skillDef,
                effectiveElement,
                sourceItemInstanceId,
                sourceItemIcon,
                sourceEquipment,
                effectiveElements,
                itemLevel,
                chainIndex);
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

        public void SyncWithLoadout(List<EquippedSkillEntry> entries)
        {
            Clear();
            if (entries == null) return;

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                RegisterSkill(
                    e.Skill,
                    e.EffectiveElement,
                    e.SourceItemInstanceId,
                    e.SourceItemIcon,
                    e.SourceEquipment,
                    e.EffectiveElements,
                    e.ItemLevel,
                    e.ChainIndex);
            }
        }

        public void SetInitialStartDelay(float delaySeconds)
        {
            initialStartDelay = Mathf.Max(0f, delaySeconds);
        }

        public void AddCooldownPenaltyToAll(float extraSeconds)
        {
            if (extraSeconds <= 0f) return;
            for (int i = 0; i < cooldownList.Count; i++)
            {
                cooldownList[i].CooldownTimer += extraSeconds;
                cooldownList[i].MaxCooldown = Mathf.Max(cooldownList[i].MaxCooldown, cooldownList[i].CooldownTimer);
            }
            while (readyQueue.Count > 0)
            {
                var sk = readyQueue.Dequeue();
                sk.CooldownTimer = Mathf.Max(sk.CooldownTimer, extraSeconds);
                sk.MaxCooldown = Mathf.Max(sk.MaxCooldown, sk.CooldownTimer);
                cooldownList.Add(sk);
            }
        }

        public bool LockRandomWeapon(float durationSeconds)
        {
            if (durationSeconds <= 0f || allRegisteredSkills.Count == 0) return false;
            var candidates = new List<SkillInstance>();
            for (int i = 0; i < allRegisteredSkills.Count; i++)
            {
                var s = allRegisteredSkills[i];
                if (s != null && !s.IsLocked && s != currentCastingSkill) candidates.Add(s);
            }
            if (candidates.Count == 0) return false;
            var chosen = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            chosen.LockTimer = Mathf.Max(chosen.LockTimer, durationSeconds);
            return true;
        }

        /// <summary>
        /// Cleanly cancels an in-progress cast (e.g. when the final enemy dies mid-cast)
        /// and returns the skill to the front of readyQueue without burning its cooldown.
        /// </summary>
        public void CancelActiveCastAndReturnReady()
        {
            if (currentCastingSkill == null) return;

            var cancelled = currentCastingSkill;
            currentCastingSkill = null;
            currentReport = null;
            castElapsed = 0f;
            hitsExecuted = 0;
            nextHitTimer = 0f;
            State = QueueState.Idle;

            cancelled.Reset();

            // Re-insert at front of readyQueue so player keeps the exact next skill order
            var temp = new List<SkillInstance>(readyQueue.Count + 1) { cancelled };
            while (readyQueue.Count > 0) temp.Add(readyQueue.Dequeue());
            for (int i = 0; i < temp.Count; i++) readyQueue.Enqueue(temp[i]);

            CombatEventBus.TriggerSkillCastCompleted(new SkillCastContext
            {
                Caster = Owner,
                Skill = cancelled.Definition,
                SkillInstance = cancelled,
                EffectiveElement = cancelled.EffectiveElement,
                CastDuration = 0f,
                Targets = null
            });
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

            if (initialStartDelay > 0f)
            {
                initialStartDelay -= deltaTime;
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

            // Rotate past skills that currently have no valid targets / blocked conditions
            // so a blocked head-of-line skill (e.g., ground-only melee vs SuperHigh enemy)
            // never starves executable skills behind it in the queue.
            SkillInstance nextSkill = null;
            int count = readyQueue.Count;
            for (int i = 0; i < count; i++)
            {
                var candidate = readyQueue.Dequeue();
                if (!candidate.IsLocked && CanExecuteSkill(candidate))
                {
                    nextSkill = candidate;
                    break;
                }
                readyQueue.Enqueue(candidate);
            }

            if (nextSkill == null)
            {
                State = QueueState.WaitingForConditions;
                return;
            }

            // Ready to cast
            currentCastingSkill = nextSkill;
            currentCastingSkill.StartCast();
            castElapsed = 0f;
            hitsExecuted = 0;
            nextHitTimer = 0f;
            State = QueueState.Casting;

            currentReport = new SkillExecutionReport(
                Owner,
                null,
                currentCastingSkill.EffectiveElement,
                currentCastingSkill.EffectiveElements);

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
                SkillInstance = currentCastingSkill,
                EffectiveElement = currentCastingSkill.EffectiveElement,
                CastDuration = currentCastingSkill.Definition.CastDuration,
                Targets = targets
            });

            var startCtx = BuildExecutionContext(
                currentCastingSkill,
                currentReport.PrimaryTarget,
                0,
                currentCastingSkill.Definition != null ? currentCastingSkill.Definition.HitCount : 1,
                targets != null ? targets.Count : 0,
                currentReport);
            InvokePassivesForSkill(currentCastingSkill.SourceEquipment, PassiveTriggerType.OnCastStart, startCtx);
            InvokePassivesForSkill(currentCastingSkill.SourceEquipment, PassiveTriggerType.EveryNthCast, startCtx);
            InvokePassivesForSkill(currentCastingSkill.SourceEquipment, PassiveTriggerType.ChainSynergy, startCtx);
        }

        private bool CanExecuteSkill(SkillInstance skillInstance)
        {
            if (skillInstance == null || skillInstance.Definition == null) return false;
            var def = skillInstance.Definition;

            // Summon check: check SummonMinionImpactSO (works for BOTH Hero and Enemy/Boss!) or legacy SummonTargetSlot
            if (def.IsSummonSkill && Owner != null && Owner.BattleField != null)
            {
                bool checkedImpact = false;
                if (def.ImpactActions != null)
                {
                    for (int i = 0; i < def.ImpactActions.Count; i++)
                    {
                        if (def.ImpactActions[i] is SummonMinionImpactSO summonImpact)
                        {
                            checkedImpact = true;
                            if (!summonImpact.CanSummonForCaster(Owner, Owner.BattleField))
                            {
                                return false;
                            }
                        }
                    }
                }

                if (!checkedImpact && Owner.IsPlayerSide && !Owner.BattleField.IsPlayerSlotFree(def.SummonTargetSlot))
                {
                    return false; // Wait until slot opens
                }
            }

            // Never fire targeted offensive skills into empty air when no living valid targets exist
            if (!def.IsSummonSkill && def.TargetFilter != null && Owner != null && Owner.BattleField != null)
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
                    SkillInstance = currentCastingSkill,
                    EffectiveElement = currentCastingSkill.EffectiveElement,
                    CastDuration = Mathf.Max(0f, skillDef.CastDuration - castElapsed),
                    Targets = targets
                });

                for (int i = 0; i < targets.Count; i++)
                {
                    var t = targets[i];
                    if (t != null && t.IsAlive)
                    {
                        ApplyImpacts(currentCastingSkill, skillDef, report, t, hitIndex, totalHits, targets.Count);
                    }
                }
                return;
            }

            if (skillDef.DeliveryMethod != null && (targets.Count > 0 || skillDef.IsSummonSkill))
            {
                var skillInst = currentCastingSkill;
                if (Application.isPlaying && gameObject.activeInHierarchy)
                {
                    int targetCount = targets.Count;
                    StartCoroutine(skillDef.DeliveryMethod.DeliverRoutine(Owner, targets, skillDef, (target, hit, total) =>
                    {
                        ApplyImpacts(skillInst, skillDef, report, target, hit, total, targetCount);
                    }));
                }
                else
                {
                    int targetCount = targets.Count;
                    skillDef.DeliveryMethod.Deliver(Owner, targets, skillDef, (target, hit, total) =>
                    {
                        ApplyImpacts(skillInst, skillDef, report, target, hit, total, targetCount);
                    });
                }
            }
            else
            {
                // Direct impact execution for Summons, Self-buffs, or delivery-free skills
                if (targets.Count > 0)
                {
                    int targetCount = targets.Count;
                    for (int i = 0; i < targets.Count; i++)
                    {
                        ApplyImpacts(currentCastingSkill, skillDef, report, targets[i], hitIndex, totalHits, targetCount);
                    }
                }
                else
                {
                    ApplyImpacts(currentCastingSkill, skillDef, report, null, hitIndex, totalHits, 0);
                }
            }
        }

        private void ApplyImpacts(
            SkillInstance skillInstance,
            SkillDefinitionSO def,
            SkillExecutionReport report,
            CombatEntity target,
            int hitIndex,
            int totalHits,
            int activeTargetCount)
        {
            if (Owner == null || def == null) return;

            bool wasAliveBefore = target != null && target.IsAlive;
            var execCtx = BuildExecutionContext(skillInstance, target, hitIndex, totalHits, activeTargetCount, report);

            if (def.ImpactActions != null)
            {
                for (int i = 0; i < def.ImpactActions.Count; i++)
                {
                    if (def.ImpactActions[i] != null)
                    {
                        def.ImpactActions[i].ExecuteImpact(execCtx);
                    }
                }
            }

            EquipmentDataSO sourceEq = skillInstance != null ? skillInstance.SourceEquipment : null;
            if (target != null)
            {
                InvokePassivesForSkill(sourceEq, PassiveTriggerType.OnHit, execCtx);
                if (execCtx.HasCrit)
                {
                    InvokePassivesForSkill(sourceEq, PassiveTriggerType.OnCrit, execCtx);
                }
                if (wasAliveBefore && !target.IsAlive)
                {
                    InvokePassivesForSkill(sourceEq, PassiveTriggerType.OnKill, execCtx);
                }

                // Target defensive/equipment OnDamaged passives
                if (target.IsAlive && target.Loadout != null)
                {
                    InvokeEntityLoadoutPassives(target, PassiveTriggerType.OnDamaged, execCtx);
                }
            }
        }

        private SkillExecutionContext BuildExecutionContext(
            SkillInstance inst,
            CombatEntity target,
            int hitIndex,
            int totalHits,
            int activeTargetCount,
            SkillExecutionReport report)
        {
            return new SkillExecutionContext
            {
                Caster = Owner,
                Target = target,
                Skill = inst != null ? inst.Definition : null,
                SkillInstance = inst,
                SourceEquipment = inst != null ? inst.SourceEquipment : null,
                EffectiveElements = inst != null ? inst.EffectiveElements : null,
                PrimaryElement = inst != null ? inst.EffectiveElement : ElementalType.None,
                SourceItemLevel = inst != null ? inst.SourceItemLevel : 1,
                ChainIndex = inst != null ? inst.ChainIndex : -1,
                CastNumber = inst != null ? inst.CastCount : 1,
                HitIndex = hitIndex,
                TotalHits = totalHits,
                ActiveTargetCount = activeTargetCount,
                Report = report
            };
        }

        private static void InvokePassivesForSkill(EquipmentDataSO sourceEquipment, PassiveTriggerType trigger, SkillExecutionContext ctx)
        {
            if (sourceEquipment == null || sourceEquipment.Passives == null) return;
            for (int i = 0; i < sourceEquipment.Passives.Count; i++)
            {
                var p = sourceEquipment.Passives[i];
                if (p != null && p.Trigger == trigger && p.ShouldTrigger(ctx, sourceEquipment, ctx.SourceItemLevel, ctx.ChainIndex))
                {
                    p.ExecutePassive(ctx, sourceEquipment, ctx.SourceItemLevel, ctx.ChainIndex);
                }
            }
        }

        private static void InvokeEntityLoadoutPassives(CombatEntity entity, PassiveTriggerType trigger, SkillExecutionContext ctx)
        {
            if (entity == null || entity.Loadout == null) return;
            var infos = entity.Loadout.GetEquippedItemInfos();
            for (int i = 0; i < infos.Count; i++)
            {
                var eq = infos[i].Data;
                if (eq == null || eq.Passives == null) continue;
                for (int pIdx = 0; pIdx < eq.Passives.Count; pIdx++)
                {
                    var p = eq.Passives[pIdx];
                    if (p != null && p.Trigger == trigger && p.ShouldTrigger(ctx, eq, infos[i].ItemLevel, i))
                    {
                        p.ExecutePassive(ctx, eq, infos[i].ItemLevel, i);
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
                SkillInstance = finishedSkill,
                EffectiveElement = finishedSkill.EffectiveElement,
                CastDuration = finishedSkill.Definition.CastDuration,
                Targets = null
            });

            // Put skill on cooldown
            float cdr = Owner != null ? Owner.TotalStats.GlobalCDR : 0f;
            float baseCd = finishedSkill.Definition.CooldownDuration * Mathf.Max(0.25f, CooldownMultiplier);
            float effectiveCooldown = baseCd * Mathf.Max(0.1f, 1f - cdr);
            finishedSkill.StartCooldown(effectiveCooldown);
            cooldownList.Add(finishedSkill);

            State = QueueState.Idle;
        }
    }
}
