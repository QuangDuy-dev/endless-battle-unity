using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;

namespace EndlessBattle.Data.ScriptableObjects.Skills
{
    /// <summary>
    /// Polymorphic VFX sweep descriptor returned by each DeliveryMethodSO subclass.
    /// Eliminates all if/else type-checking in SkillDeliveryVfxDirector.
    /// </summary>
    public struct DeliveryVfxSweep
    {
        public Vector3 StartPos;
        public Vector3 EndPos;
        public float Scale;
        public float Duration;
        public bool FlipX;
        public bool OrientAlongTrajectory;
    }

    public abstract class DeliveryMethodSO : ScriptableObject
    {
        [SerializeField] protected float travelSpeed = 15f;
        [SerializeField] protected float impactDelay = 0.1f;

        public float TravelSpeed => travelSpeed;
        public float ImpactDelay => impactDelay;

        /// <summary>
        /// Executes delivery directly (instant or logic-level).
        /// </summary>
        public abstract void Deliver(
            CombatEntity caster,
            List<CombatEntity> targets,
            SkillDefinitionSO skill,
            Action<CombatEntity, int, int> onHitLanded);

        /// <summary>
        /// Optional coroutine execution for smooth animated runs in PlayMode / runtime.
        /// </summary>
        public virtual IEnumerator DeliverRoutine(
            CombatEntity caster,
            List<CombatEntity> targets,
            SkillDefinitionSO skill,
            Action<CombatEntity, int, int> onHitLanded)
        {
            Deliver(caster, targets, skill, onHitLanded);
            yield break;
        }

        /// <summary>
        /// Polymorphic external-sweep VFX trajectory for this delivery archetype.
        /// Override in subclasses (e.g., Projectile, OverheadDrop, SkyStrike) without modifying VFX directors.
        /// </summary>
        public virtual bool TryBuildCastSweep(
            CombatEntity caster,
            IReadOnlyList<CombatEntity> targets,
            SkillDefinitionSO skill,
            out DeliveryVfxSweep sweep)
        {
            sweep = default;
            if (!TryComputeTargetBounds(targets, out float minX, out float maxX, out float avgY))
                return false;

            bool fromLeft = caster == null || caster.IsPlayerSide;
            float leadX = fromLeft ? minX - 0.85f : maxX + 0.85f;
            float exitX = fromLeft ? maxX + 0.55f : minX - 0.55f;
            float castDur = skill != null ? skill.CastDuration : 0.55f;

            sweep = new DeliveryVfxSweep
            {
                StartPos = new Vector3(leadX, avgY, 0f),
                EndPos = new Vector3(exitX, avgY, 0f),
                Scale = 1.55f,
                Duration = Mathf.Clamp(castDur * 0.45f, 0.18f, 0.34f),
                FlipX = !fromLeft
            };
            return true;
        }

        protected static bool TryComputeTargetBounds(IReadOnlyList<CombatEntity> targets, out float minX, out float maxX, out float avgY)
        {
            minX = float.MaxValue;
            maxX = float.MinValue;
            avgY = 0f;
            int count = 0;

            if (targets != null)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    var t = targets[i];
                    if (t != null && t.IsAlive)
                    {
                        Vector3 p = t.GetCenterPosition();
                        if (p.x < minX) minX = p.x;
                        if (p.x > maxX) maxX = p.x;
                        avgY += p.y;
                        count++;
                    }
                }
            }

            if (count == 0) return false;
            avgY /= count;
            return true;
        }
    }
}
