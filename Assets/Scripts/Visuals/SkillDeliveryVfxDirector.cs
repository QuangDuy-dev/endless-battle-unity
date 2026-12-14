using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.Skills.Deliveries;
using EndlessBattle.Data.ScriptableObjects.Skills.Impacts;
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
            public ElementalType EffectiveElement;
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
                    ch.Instance = vfxPool.SpawnSkillDeliveryVfx(ch.Skill, ch.DesiredPos, ch.Tint, ch.Scale, ch.FlipX, 28, ch.EffectiveElement);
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

        private void HandleSkyStrikeSpawned(CombatEntity caster, CombatEntity target, float skyStartY, float dropDuration, SkillDefinitionSO skill, ElementalType effectiveElement)
        {
            if (target == null || vfxPool == null) return;

            ElementalType elem = effectiveElement != ElementalType.None
                ? effectiveElement
                : (skill != null ? skill.ElementalType : ElementalType.None);
            Color tint = GetSkillTint(skill, elem);
            float scale = skill != null && skill.VisualAudio != null ? skill.VisualAudio.VfxScale : 1.55f;
            Vector3 endPos = target.GetCenterPosition();
            Vector3 startPos = new Vector3(endPos.x, Mathf.Max(skyStartY, endPos.y + 5.5f), endPos.z);

            StartCoroutine(SweepVfxRoutine(skill, startPos, endPos, tint, scale, false, Mathf.Max(0.16f, dropDuration + 0.08f), elem));
        }

        private void HandleSkillCastingStarted(SkillCastContext ctx)
        {
            if (vfxPool == null) vfxPool = FindAnyObjectByType<VfxPoolManager>();
            if (vfxPool == null) return;
            if (ctx.Caster is not CombatEntity caster || ctx.Skill is not SkillDefinitionSO skill) return;

            var vab = skill.VisualAudio;
            ElementalType elem = ctx.EffectiveElement != ElementalType.None ? ctx.EffectiveElement : skill.ElementalType;
            if (vab != null && vab.CastSound != null)
            {
                ProceduralAudioService.Instance.PlayCustomClip(vab.CastSound, 0.75f);
            }
            else if (IsShieldOrAuraSkill(skill))
            {
                ProceduralAudioService.Instance.PlayShield();
            }
            else if (elem != ElementalType.None)
            {
                ProceduralAudioService.Instance.PlayElementalCast(elem);
            }

            CollectValidTargets(ctx.Targets);
            if (targetBuffer.Count == 0) return;

            Color tint = GetSkillTint(skill, elem);
            bool flipX = !caster.IsPlayerSide;

            // 1. Channeled / Tracking persistent VFX (e.g., 5s Laser that glides smoothly Ground -> High!)
            if (vab != null && vab.IsChanneledVfx)
            {
                Vector3 initialPos = ComputeChanneledAnchorPos(caster, targetBuffer, vab);
                var inst = vfxPool.SpawnSkillDeliveryVfx(skill, initialPos, tint, vab.VfxScale, flipX, 28, elem);
                activeChannels[caster] = new ActiveChannelState
                {
                    Caster = caster,
                    Skill = skill,
                    EffectiveElement = elem,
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
            bool orient = vab != null && vab.OrientAlongTrajectory;
            if (vab != null && vab.StartAnchor != VfxAnchor.DefaultByDelivery)
            {
                Vector3 startPos = ResolveAnchor(vab.StartAnchor, vab.StartOffset, caster, targetBuffer);
                VfxAnchor endAnchor = vab.EndAnchor != VfxAnchor.DefaultByDelivery ? vab.EndAnchor : VfxAnchor.TargetClusterCenter;
                Vector3 endPos = ResolveAnchor(endAnchor, vab.EndOffset, caster, targetBuffer);
                float dur = Mathf.Clamp(ctx.CastDuration * 0.50f, 0.18f, 0.45f);
                StartCoroutine(SweepVfxRoutine(skill, startPos, endPos, tint, vab.VfxScale, flipX, dur, elem, orient));
                if (vab.AdditionalHitPhases != null && vab.AdditionalHitPhases.Count > 0)
                {
                    for (int pIdx = 0; pIdx < vab.AdditionalHitPhases.Count; pIdx++)
                    {
                        var phase = vab.AdditionalHitPhases[pIdx];
                        if (phase.vfxSet == null) continue;
                        Vector3 phasePos = ResolveAnchor(phase.anchor, Vector2.zero, caster, targetBuffer);
                        float phaseScale = vab.VfxScale * (phase.scaleMultiplier > 0.05f ? phase.scaleMultiplier : 1f);
                        float phaseDelay = Mathf.Max(0.15f, ctx.CastDuration * Mathf.Clamp(phase.delayNormalized, 0.05f, 1.5f));
                        StartCoroutine(DelayedSecondaryVfxRoutine(phase.vfxSet, phasePos, tint, phaseScale, flipX, elem, phaseDelay));
                    }
                }
                return;
            }

            // 3. Polymorphic DeliveryMethodSO fallback (zero if/else type checks!)
            if (skill.DeliveryMethod != null && skill.DeliveryMethod.TryBuildCastSweep(caster, targetBuffer, skill, out DeliveryVfxSweep sweep))
            {
                StartCoroutine(SweepVfxRoutine(skill, sweep.StartPos, sweep.EndPos, tint, sweep.Scale, sweep.FlipX, sweep.Duration, elem, orient || sweep.OrientAlongTrajectory));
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

            Vector3 firstCenter = targets.Count > 0 ? targets[0].GetCenterPosition() : Vector3.zero;
            Vector3 clusterCenter = Vector3.zero;
            for (int i = 0; i < targets.Count; i++) clusterCenter += targets[i].GetCenterPosition();
            if (targets.Count > 0) clusterCenter /= targets.Count;

            Vector3 casterHead = caster != null ? caster.GetHeadPosition() : Vector3.zero;
            Vector3 casterFeet = caster != null ? caster.GetFeetPosition() : Vector3.zero;

            switch (anchor)
            {
                case VfxAnchor.CasterOverhead:
                    return casterHead + new Vector3(0f, 0.65f, 0f) + mirroredOffset;
                case VfxAnchor.CasterFeet:
                    return casterFeet + mirroredOffset;
                case VfxAnchor.CasterCenter:
                    return (caster != null ? caster.GetCenterPosition() : Vector3.zero) + mirroredOffset;
                case VfxAnchor.ScreenEdgeAtTargetY:
                    return new Vector3(fromLeft ? -3.8f : 3.8f, clusterCenter.y, 0f) + mirroredOffset;
                case VfxAnchor.OppositeScreenEdgeAtTargetY:
                    return new Vector3(fromLeft ? 3.8f : -3.8f, clusterCenter.y, 0f) + mirroredOffset;
                case VfxAnchor.ScreenTopCorner:
                    return new Vector3(fromLeft ? -3.6f : 3.6f, 6.2f, 0f) + mirroredOffset;
                case VfxAnchor.AboveTarget:
                    return new Vector3(clusterCenter.x, clusterCenter.y + 5.8f, 0f) + mirroredOffset;
                case VfxAnchor.FirstTarget:
                    return firstCenter + mirroredOffset;
                case VfxAnchor.FirstTargetFeet:
                    return (targets.Count > 0 ? targets[0].GetFeetPosition() : casterFeet) + mirroredOffset;
                default: // TargetClusterCenter
                    return clusterCenter + mirroredOffset;
            }
        }

        private IEnumerator DelayedSecondaryVfxRoutine(ElementalVfxSetSO vfxSet, Vector3 pos, Color tint, float scale, bool flipX, ElementalType elem, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            if (vfxPool != null && vfxSet != null)
            {
                var prefab = vfxSet.ResolvePrefab(elem);
                if (prefab != null)
                {
                    vfxPool.SpawnPrefabDirect(prefab, pos, tint, scale, flipX, 29, elem);
                }
            }
        }

        private IEnumerator SweepVfxRoutine(SkillDefinitionSO skill, Vector3 startPos, Vector3 endPos, Color tint, float scale, bool flipX, float duration, ElementalType effectiveElement, bool orientAlongTrajectory = false)
        {
            var inst = vfxPool.SpawnSkillDeliveryVfx(skill, startPos, tint, scale, flipX, 28, effectiveElement);
            if (inst == null) yield break;

            bool shouldAlignCenter = skill != null &&
                (skill.DeliveryMethod is InstantAuraDeliverySO ||
                 (skill.VisualAudio != null && skill.VisualAudio.StartAnchor == VfxAnchor.CasterCenter));
            if (shouldAlignCenter)
            {
                inst.AlignVisualCenterTo(startPos);
            }

            if ((endPos - startPos).sqrMagnitude < 0.0001f)
            {
                yield break;
            }

            if (orientAlongTrajectory)
            {
                Vector3 delta = endPos - startPos;
                if (delta.sqrMagnitude > 0.001f)
                {
                    float angle = flipX
                        ? Mathf.Atan2(-delta.y, Mathf.Max(0.0001f, -delta.x)) * Mathf.Rad2Deg
                        : Mathf.Atan2(delta.y, Mathf.Max(0.0001f, delta.x)) * Mathf.Rad2Deg;
                    inst.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                }
            }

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

        private static Color GetSkillTint(SkillDefinitionSO skill, ElementalType effectiveElement)
        {
            // Pre-baked ElementalVfxSetSO variants already carry exact PixelFX multi-palette colors — never double-tint!
            if (skill != null && skill.VisualAudio != null && skill.VisualAudio.DeliveryVfxSet != null)
            {
                return Color.white;
            }
            if (effectiveElement != ElementalType.None)
            {
                return PixelFxPaletteMapper.GetElementColor(effectiveElement);
            }
            if (skill == null) return Color.white;
            if (skill.VisualAudio != null && skill.VisualAudio.TintColor != Color.white)
                return skill.VisualAudio.TintColor;
            if (skill.ElementalType != ElementalType.None)
                return PixelFxPaletteMapper.GetElementColor(skill.ElementalType);
            return Color.white;
        }

        private static bool IsShieldOrAuraSkill(SkillDefinitionSO skill)
        {
            if (skill == null) return false;
            if (skill.DeliveryMethod is InstantAuraDeliverySO) return true;
            if (skill.ImpactActions != null)
            {
                for (int i = 0; i < skill.ImpactActions.Count; i++)
                {
                    if (skill.ImpactActions[i] is ShieldImpactSO) return true;
                }
            }
            return false;
        }
    }
}
