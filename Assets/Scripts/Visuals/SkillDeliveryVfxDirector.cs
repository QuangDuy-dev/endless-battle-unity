using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.Skills.Deliveries;
using EndlessBattle.Data.ScriptableObjects.Visuals;

namespace EndlessBattle.Visuals
{
    /// <summary>
    /// 100% Data-Driven External-Sweep & Channeled-Tracking PixelFX Director (ZERO if/else type checks!).
    /// - Resolves StartAnchor -> EndAnchor directly from VisualAudioBindingSO (auto-mirrored for Enemies),
    ///   or falls back to DeliveryMethodSO.TryBuildCastSweep(...) polymorphism.
    /// - For Channeled/Tracking skills (e.g., 5s Laser moving smoothly from Ground -> High as Ground clears),
    ///   keeps 1 persistent PixelFX alive across castDuration and smoothly glides toward updated target rows.
    /// </summary>
    public class SkillDeliveryVfxDirector : MonoBehaviour
    {
        private class ActiveChannelState
        {
            public CombatEntity Caster;
            public SkillDefinitionSO Skill;
            public VfxPlaybackInstance Instance;
            public uint PlaybackId;
            public Vector3 DesiredPos;
            public float TrackingSpeed;
            public float RemainingTime;
            public Color Tint;
            public float Scale;
            public bool FlipX;
        }

        [SerializeField] private VfxPoolManager vfxPool;

        private readonly List<CombatEntity> targetBuffer = new List<CombatEntity>(8);
        private readonly Dictionary<CombatEntity, ActiveChannelState> activeChannels = new Dictionary<CombatEntity, ActiveChannelState>();
        private readonly List<CombatEntity> expiredChannels = new List<CombatEntity>(4);

        private void Awake()
        {
            if (vfxPool == null) vfxPool = FindAnyObjectByType<VfxPoolManager>();
        }

        private void OnEnable()
        {
            CombatEventBus.SkillCastingStarted += HandleSkillCastingStarted;
            CombatEventBus.SkillTargetsUpdated += HandleSkillTargetsUpdated;
            CombatEventBus.SkillCastCompleted += HandleSkillCastCompleted;
            SkyStrikeSequentialDeliverySO.OnSkyStrikeSpawned += HandleSkyStrikeSpawned;
        }

        private void OnDisable()
        {
            CombatEventBus.SkillCastingStarted -= HandleSkillCastingStarted;
            CombatEventBus.SkillTargetsUpdated -= HandleSkillTargetsUpdated;
            CombatEventBus.SkillCastCompleted -= HandleSkillCastCompleted;
            SkyStrikeSequentialDeliverySO.OnSkyStrikeSpawned -= HandleSkyStrikeSpawned;
            activeChannels.Clear();
        }

        private void Update()
        {
            if (activeChannels.Count == 0) return;

            expiredChannels.Clear();
            float dt = Time.deltaTime;
            foreach (var kvp in activeChannels)
            {
                var ch = kvp.Value;
                ch.RemainingTime -= dt;
                if (ch.RemainingTime <= 0f || ch.Caster == null || !ch.Caster.IsAlive)
                {
                    if (ch.Instance != null && ch.Instance.IsPlaying && ch.Instance.PlaybackId == ch.PlaybackId)
                    {
                        ch.Instance.Stop();
                    }
                    expiredChannels.Add(kvp.Key);
                    continue;
                }

                // Re-spawn seamlessly if the PixelFX clip loop finished before castDuration ended
                if (ch.Instance == null || !ch.Instance.IsPlaying || ch.Instance.PlaybackId != ch.PlaybackId)
                {
                    ch.Instance = vfxPool.SpawnSkillDeliveryVfx(ch.Skill, ch.DesiredPos, ch.Tint, ch.Scale, ch.FlipX, 28);
                    ch.PlaybackId = ch.Instance != null ? ch.Instance.PlaybackId : 0;
                }

                if (ch.Instance != null)
                {
                    ch.Instance.transform.position = Vector3.MoveTowards(
                        ch.Instance.transform.position,
                        ch.DesiredPos,
                        ch.TrackingSpeed * dt);
                }
            }

            for (int i = 0; i < expiredChannels.Count; i++)
            {
                activeChannels.Remove(expiredChannels[i]);
            }
        }

        private void HandleSkyStrikeSpawned(CombatEntity target, float skyStartY, float dropDuration, SkillDefinitionSO skill)
        {
            if (target == null || vfxPool == null) return;

            Color tint = GetSkillTint(skill);
            float scale = skill != null && skill.VisualAudio != null ? skill.VisualAudio.VfxScale : 1.55f;
            Vector3 endPos = target.transform.position + Vector3.up * 1.85f;
            Vector3 startPos = new Vector3(endPos.x, Mathf.Max(skyStartY, endPos.y + 5.5f), endPos.z);

            StartCoroutine(SweepVfxRoutine(skill, startPos, endPos, tint, scale, false, Mathf.Max(0.16f, dropDuration + 0.08f)));
        }

        private void HandleSkillCastingStarted(SkillCastContext ctx)
        {
            if (vfxPool == null) vfxPool = FindAnyObjectByType<VfxPoolManager>();
            if (vfxPool == null) return;
            if (ctx.Caster is not CombatEntity caster || ctx.Skill is not SkillDefinitionSO skill) return;

            var vab = skill.VisualAudio;
            if (vab != null && vab.CastSound != null)
            {
                ProceduralAudioService.Instance.PlayCustomClip(vab.CastSound, 0.75f);
            }

            CollectValidTargets(ctx.Targets);
            if (targetBuffer.Count == 0) return;

            Color tint = GetSkillTint(skill);
            bool flipX = !caster.IsPlayerSide;

            // 1. Channeled / Tracking persistent VFX (e.g., 5s Laser that glides smoothly Ground -> High!)
            if (vab != null && vab.IsChanneledVfx)
            {
                Vector3 initialPos = ComputeChanneledAnchorPos(caster, targetBuffer, vab);
                var inst = vfxPool.SpawnSkillDeliveryVfx(skill, initialPos, tint, vab.VfxScale, flipX, 28);
                activeChannels[caster] = new ActiveChannelState
                {
                    Caster = caster,
                    Skill = skill,
                    Instance = inst,
                    PlaybackId = inst != null ? inst.PlaybackId : 0,
                    DesiredPos = initialPos,
                    TrackingSpeed = vab.VfxTrackingSpeed,
                    RemainingTime = Mathf.Max(0.2f, ctx.CastDuration),
                    Tint = tint,
                    Scale = vab.VfxScale,
                    FlipX = flipX
                };
                return;
            }

            // 2. Data-Driven Anchor Trajectory on VisualAudioBindingSO (0 C# code per new weapon!)
            if (vab != null && vab.StartAnchor != VfxAnchor.DefaultByDelivery)
            {
                Vector3 startPos = ResolveAnchor(vab.StartAnchor, vab.StartOffset, caster, targetBuffer);
                VfxAnchor endAnchor = vab.EndAnchor != VfxAnchor.DefaultByDelivery ? vab.EndAnchor : VfxAnchor.TargetClusterCenter;
                Vector3 endPos = ResolveAnchor(endAnchor, vab.EndOffset, caster, targetBuffer);
                float dur = Mathf.Clamp(ctx.CastDuration * 0.50f, 0.18f, 0.45f);
                StartCoroutine(SweepVfxRoutine(skill, startPos, endPos, tint, vab.VfxScale, flipX, dur));
                return;
            }

            // 3. Polymorphic DeliveryMethodSO fallback (zero if/else type checks!)
            if (skill.DeliveryMethod != null && skill.DeliveryMethod.TryBuildCastSweep(caster, targetBuffer, skill, out DeliveryVfxSweep sweep))
            {
                StartCoroutine(SweepVfxRoutine(skill, sweep.StartPos, sweep.EndPos, tint, sweep.Scale, sweep.FlipX, sweep.Duration));
            }
        }

        private void HandleSkillTargetsUpdated(SkillCastContext ctx)
        {
            if (ctx.Caster is not CombatEntity caster || !activeChannels.TryGetValue(caster, out var ch)) return;
            CollectValidTargets(ctx.Targets);
            if (targetBuffer.Count == 0) return;

            ch.DesiredPos = ComputeChanneledAnchorPos(caster, targetBuffer, ch.Skill != null ? ch.Skill.VisualAudio : null);
        }

        private void HandleSkillCastCompleted(SkillCastContext ctx)
        {
            if (ctx.Caster is CombatEntity caster && activeChannels.TryGetValue(caster, out var ch))
            {
                if (ch.Instance != null && ch.Instance.IsPlaying && ch.Instance.PlaybackId == ch.PlaybackId)
                {
                    ch.Instance.Stop();
                }
                activeChannels.Remove(caster);
            }
        }

        private void CollectValidTargets(IReadOnlyList<object> rawTargets)
        {
            targetBuffer.Clear();
            if (rawTargets == null) return;
            for (int i = 0; i < rawTargets.Count; i++)
            {
                if (rawTargets[i] is CombatEntity ce && ce != null && ce.IsAlive)
                {
                    targetBuffer.Add(ce);
                }
            }
        }

        private static Vector3 ComputeChanneledAnchorPos(CombatEntity caster, List<CombatEntity> targets, VisualAudioBindingSO vab)
        {
            if (vab != null && vab.EndAnchor != VfxAnchor.DefaultByDelivery)
            {
                return ResolveAnchor(vab.EndAnchor, vab.EndOffset, caster, targets);
            }
            return ResolveAnchor(VfxAnchor.TargetClusterCenter, Vector2.zero, caster, targets);
        }

        private static Vector3 ResolveAnchor(VfxAnchor anchor, Vector2 offset, CombatEntity caster, List<CombatEntity> targets)
        {
            bool fromLeft = caster == null || caster.IsPlayerSide;
            float dirSign = fromLeft ? 1f : -1f;
            Vector3 mirroredOffset = new Vector3(offset.x * dirSign, offset.y, 0f);

            Vector3 firstPos = targets.Count > 0 ? targets[0].transform.position : Vector3.zero;
            Vector3 clusterCenter = Vector3.zero;
            for (int i = 0; i < targets.Count; i++) clusterCenter += targets[i].transform.position;
            if (targets.Count > 0) clusterCenter /= targets.Count;

            Vector3 casterPos = caster != null ? caster.transform.position : Vector3.zero;

            switch (anchor)
            {
                case VfxAnchor.CasterOverhead:
                    return casterPos + new Vector3(0f, 3.25f, 0f) + mirroredOffset;
                case VfxAnchor.CasterFeet:
                    return casterPos + new Vector3(0f, 1.35f, 0f) + mirroredOffset;
                case VfxAnchor.ScreenEdgeAtTargetY:
                    return new Vector3(fromLeft ? -3.8f : 3.8f, clusterCenter.y + 1.85f, 0f) + mirroredOffset;
                case VfxAnchor.OppositeScreenEdgeAtTargetY:
                    return new Vector3(fromLeft ? 3.8f : -3.8f, clusterCenter.y + 1.85f, 0f) + mirroredOffset;
                case VfxAnchor.ScreenTopCorner:
                    return new Vector3(fromLeft ? -3.6f : 3.6f, 6.2f, 0f) + mirroredOffset;
                case VfxAnchor.AboveTarget:
                    return new Vector3(clusterCenter.x, clusterCenter.y + 7.2f, 0f) + mirroredOffset;
                case VfxAnchor.FirstTarget:
                    return firstPos + new Vector3(0f, 1.85f, 0f) + mirroredOffset;
                default: // TargetClusterCenter
                    return clusterCenter + new Vector3(0f, 1.85f, 0f) + mirroredOffset;
            }
        }

        private IEnumerator SweepVfxRoutine(SkillDefinitionSO skill, Vector3 startPos, Vector3 endPos, Color tint, float scale, bool flipX, float duration)
        {
            var inst = vfxPool.SpawnSkillDeliveryVfx(skill, startPos, tint, scale, flipX, 28);
            if (inst == null) yield break;

            uint id = inst.PlaybackId;
            float elapsed = 0f;
            while (elapsed < duration && inst != null && inst.IsPlaying && inst.PlaybackId == id)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
                float ease = 1f - (1f - t) * (1f - t);
                inst.transform.position = Vector3.Lerp(startPos, endPos, ease);
                yield return null;
            }
        }

        private static Color GetSkillTint(SkillDefinitionSO skill)
        {
            if (skill == null) return Color.white;
            if (skill.VisualAudio != null && skill.VisualAudio.TintColor != Color.white)
                return skill.VisualAudio.TintColor;
            if (skill.ElementalType != ElementalType.None)
                return PixelFxPaletteMapper.GetElementColor(skill.ElementalType);
            return Color.white;
        }
    }
}
