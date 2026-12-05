using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Visuals;

namespace EndlessBattle.Data.ScriptableObjects.Visuals
{
    public enum VfxAnchor
    {
        DefaultByDelivery,
        CasterOverhead,
        CasterFeet,
        ScreenEdgeAtTargetY,
        ScreenTopCorner,
        AboveTarget,
        FirstTarget,
        TargetClusterCenter,
        OppositeScreenEdgeAtTargetY
    }

    [CreateAssetMenu(fileName = "VisualAudioBinding", menuName = "EndlessBattle/Visuals/VisualAudioBinding")]
    public class VisualAudioBindingSO : ScriptableObject
    {
        [Header("Direct PixelFX Prefabs (Drag & Drop — Recommended)")]
        [SerializeField] private VfxPlaybackInstance deliveryVfxPrefab;
        [SerializeField] private VfxPlaybackInstance impactVfxPrefab;

        [Header("Data-Driven VFX Trajectory (0 C# Code Per Weapon)")]
        [SerializeField] private VfxAnchor startAnchor = VfxAnchor.DefaultByDelivery;
        [SerializeField] private VfxAnchor endAnchor = VfxAnchor.DefaultByDelivery;
        [SerializeField] private Vector2 startOffset = Vector2.zero;
        [SerializeField] private Vector2 endOffset = Vector2.zero;
        [SerializeField] private float vfxScale = 1.55f;
        [Tooltip("Keep 1 persistent PixelFX alive across castDuration and smoothly glide it when targets shift tiers (e.g., 5s Laser moving Ground -> High).")]
        [SerializeField] private bool isChanneledVfx = false;
        [SerializeField] private float vfxTrackingSpeed = 4.5f;

        [Header("Animation & PixelFX Fallback Keys")]
        [SerializeField] private string animationTrigger = "Attack";
        [SerializeField] private string pixelFxId = "default_slash";
        [SerializeField] private string projectileVfxId = "";
        [SerializeField] private string impactVfxId = "hit_spark";
        [SerializeField] private ElementalType element = ElementalType.None;
        [SerializeField] private Color tintColor = Color.white;
        [SerializeField] private Vector2 vfxSpawnOffset = new Vector2(0f, 0.35f);

        [Header("Weapon Cast Showcase")]
        [SerializeField] private float castShowcaseScale = 0.95f;
        [SerializeField] private float castShowcaseHoldDuration = 0.65f;

        [Header("Audio")]
        [SerializeField] private AudioClip castSound;
        [SerializeField] private AudioClip impactSound;

        [Header("Timing")]
        [SerializeField] private float hitStopDuration = 0.055f;

        public VfxPlaybackInstance DeliveryVfxPrefab => deliveryVfxPrefab;
        public VfxPlaybackInstance ImpactVfxPrefab => impactVfxPrefab;
        public VfxAnchor StartAnchor => startAnchor;
        public VfxAnchor EndAnchor => endAnchor;
        public Vector2 StartOffset => startOffset;
        public Vector2 EndOffset => endOffset;
        public float VfxScale => vfxScale > 0.05f ? vfxScale : 1.55f;
        public bool IsChanneledVfx => isChanneledVfx;
        public float VfxTrackingSpeed => Mathf.Max(0.5f, vfxTrackingSpeed);
        public string AnimationTrigger => animationTrigger;
        public string PixelFxId => pixelFxId;
        public string ProjectileVfxId => string.IsNullOrEmpty(projectileVfxId) ? pixelFxId : projectileVfxId;
        public string ImpactVfxId => string.IsNullOrEmpty(impactVfxId) ? pixelFxId : impactVfxId;
        public ElementalType Element => element;
        public Color TintColor => tintColor;
        public Vector2 VfxSpawnOffset => vfxSpawnOffset;
        public float CastShowcaseScale => castShowcaseScale;
        public float CastShowcaseHoldDuration => castShowcaseHoldDuration;
        public AudioClip CastSound => castSound;
        public AudioClip ImpactSound => impactSound;
        public float HitStopDuration => hitStopDuration;
    }
}
