using System;
using System.Collections.Generic;

namespace EndlessBattle.Core.Events
{
    public static class CombatEventBus
    {
        private static readonly Dictionary<Type, List<Delegate>> Subscribers = new Dictionary<Type, List<Delegate>>();

        // High-frequency strongly typed direct events for zero-allocation listening
        public static event Action<DamageContext> DamageDealt;
        public static event Action<SkillCastContext> SkillCastingStarted;
        public static event Action<SkillCastContext> SkillTargetsUpdated;
        public static event Action<SkillCastContext> SkillCastCompleted;
        public static event Action<SkillHitContext> SkillHitLanded;
        public static event Action<ShieldEventContext> ShieldChanged;
        public static event Action<StateEventContext> StateApplied;
        public static event Action<StateEventContext> StateExpired;
        public static event Action<WaveEventContext> WaveStarted;
        public static event Action<WaveEventContext> WaveCompleted;
        public static event Action<EntityLifecycleContext> EntitySpawned;
        public static event Action<EntityLifecycleContext> EntityDied;
        public static event Action<int> PlayerLevelUp;
        public static event Action<string, int> TalentUpgraded;
        public static event Action InventoryChanged;

        public static void Subscribe<T>(Action<T> listener)
        {
            if (listener == null) return;
            var type = typeof(T);
            if (!Subscribers.TryGetValue(type, out var list))
            {
                list = new List<Delegate>();
                Subscribers[type] = list;
            }
            if (!list.Contains(listener))
            {
                list.Add(listener);
            }
        }

        public static void Unsubscribe<T>(Action<T> listener)
        {
            if (listener == null) return;
            var type = typeof(T);
            if (Subscribers.TryGetValue(type, out var list))
            {
                list.Remove(listener);
                if (list.Count == 0)
                {
                    Subscribers.Remove(type);
                }
            }
        }

        public static void Publish<T>(T eventData)
        {
            var type = typeof(T);
            if (Subscribers.TryGetValue(type, out var list))
            {
                // Iterate over a copy to allow safe unsubscribe inside handlers
                var count = list.Count;
                for (int i = 0; i < count; i++)
                {
                    if (i < list.Count && list[i] is Action<T> action)
                    {
                        try
                        {
                            action.Invoke(eventData);
                        }
                        catch (Exception ex)
                        {
                            UnityEngine.Debug.LogException(ex);
                        }
                    }
                }
            }

            // Direct event dispatches - generic Publish only notifies type subscribers
        }

        public static void TriggerDamageDealt(DamageContext ctx)
        {
            DamageDealt?.Invoke(ctx);
            Publish(ctx);
        }

        public static void TriggerSkillCastingStarted(SkillCastContext ctx)
        {
            SkillCastingStarted?.Invoke(ctx);
            Publish(ctx);
        }

        public static void TriggerSkillTargetsUpdated(SkillCastContext ctx)
        {
            SkillTargetsUpdated?.Invoke(ctx);
        }

        public static void TriggerSkillCastCompleted(SkillCastContext ctx)
        {
            SkillCastCompleted?.Invoke(ctx);
            Publish(ctx);
        }

        public static void TriggerSkillHitLanded(SkillHitContext ctx)
        {
            SkillHitLanded?.Invoke(ctx);
            Publish(ctx);
        }

        public static void TriggerShieldChanged(ShieldEventContext ctx)
        {
            ShieldChanged?.Invoke(ctx);
            Publish(ctx);
        }

        public static void TriggerStateApplied(StateEventContext ctx)
        {
            StateApplied?.Invoke(ctx);
            Publish(ctx);
        }

        public static void TriggerStateExpired(StateEventContext ctx)
        {
            StateExpired?.Invoke(ctx);
            Publish(ctx);
        }

        public static void TriggerWaveStarted(WaveEventContext ctx)
        {
            WaveStarted?.Invoke(ctx);
            Publish(ctx);
        }

        public static void TriggerWaveCompleted(WaveEventContext ctx)
        {
            WaveCompleted?.Invoke(ctx);
            Publish(ctx);
        }

        public static void TriggerEntitySpawned(EntityLifecycleContext ctx)
        {
            EntitySpawned?.Invoke(ctx);
            Publish(ctx);
        }

        public static void TriggerEntityDied(EntityLifecycleContext ctx)
        {
            EntityDied?.Invoke(ctx);
            Publish(ctx);
        }

        public static void TriggerPlayerLevelUp(int level)
        {
            PlayerLevelUp?.Invoke(level);
        }

        public static void TriggerTalentUpgraded(string talentId, int level)
        {
            TalentUpgraded?.Invoke(talentId, level);
        }

        public static void TriggerInventoryChanged()
        {
            InventoryChanged?.Invoke();
        }

        public static void ClearAll()
        {
            Subscribers.Clear();
            DamageDealt = null;
            SkillCastingStarted = null;
            SkillCastCompleted = null;
            SkillHitLanded = null;
            ShieldChanged = null;
            StateApplied = null;
            StateExpired = null;
            WaveStarted = null;
            WaveCompleted = null;
            EntitySpawned = null;
            EntityDied = null;
            PlayerLevelUp = null;
            TalentUpgraded = null;
            InventoryChanged = null;
        }
    }
}
