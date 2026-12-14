using System;
using System.Collections.Generic;
using UnityEngine;

namespace EndlessBattle.Data.ScriptableObjects.Visuals
{
    [Serializable]
    public class BackgroundLayerEntry
    {
        public string LayerName = "Layer";
        public Sprite Sprite;
        public int SortingOrder = -100;
        public float SpeedFactor = 0.2f;
        public float BaseAlpha = 1f;
        public float YOffset = 0f;
        [Tooltip("Continuous horizontal drift speed (world units/sec) even when Hero is idle (e.g. clouds, fog, embers).")]
        public float AmbientDriftSpeed = 0f;
        [Tooltip("Gentle periodic sway amplitude (world units) for wind/water motion.")]
        public float SwayAmplitude = 0f;
        public float SwayFrequency = 1.6f;
    }

    public enum LivingPropMotionType
    {
        Spin = 0,         // Continuous Z-rotation (windmill sails, waterwheels, floating runes, gears)
        GlideAndFlap = 1, // Linear glide + sine bob + N-frame sprite loop (birds, butterflies, bats, fish, leaves)
        BobAndPulse = 2,  // Gentle bobbing + optional alpha/scale pulse (lanterns, crystals, torches)
        Swing = 3,        // Pendulum / hanging arc oscillation around a pivot offset (pendulums, lanterns, chains, banners)
        Flicker = 4,      // Organic multi-sine alpha + subtle scale flicker (lantern flames, candles, lava glow, crystals)
        DriftAndFade = 5  // Linear drift + wrap + smooth alpha fade cycle (steam wisps, dust motes, embers, mist)
    }

    [Serializable]
    public class LivingPropConfig
    {
        public string PropName = "Prop";
        public LivingPropMotionType MotionType = LivingPropMotionType.GlideAndFlap;
        public List<Sprite> Frames = new List<Sprite>();
        public int SortingOrder = -85;
        public Vector2 LocalPosition = Vector2.zero;
        public float Scale = 0.92f;
        public Vector2 MoveSpeed = new Vector2(0.5f, 0f);
        public float SpinSpeed = 0f;
        public float BobAmplitude = 0.12f;
        public float BobFrequency = 2.0f;
        public float FrameInterval = 0.24f;
        public float ParallaxSpeedFactor = 0.18f;
        public float WrapHalfWidth = 6.5f;
        public bool FlipXWithDirection = true;
        [Tooltip("Peak swing angle in degrees for Swing motion.")]
        public float SwingAngle = 15f;
        [Tooltip("Local pivot offset in world units for Swing motion (e.g. (0, +1.5) puts pivot at top of pendulum).")]
        public Vector2 SwingPivotOffset = Vector2.zero;
        [Tooltip("Minimum alpha (0..1) for Flicker and DriftAndFade motions.")]
        public float MinAlpha = 0.45f;
    }

    /// <summary>
    /// Reusable parallax background repository asset (authored via pixelcore or layer packs).
    /// Marked IsVerified only after passing live Play Mode QA so round-designer can safely reuse it.
    /// </summary>
    [CreateAssetMenu(fileName = "BG_Theme", menuName = "EndlessBattle/Visuals/BackgroundTheme")]
    public class BackgroundThemeSO : ScriptableObject
    {
        [Header("Identity & Reuse Status")]
        [SerializeField] private string themeId = "bg_dark_forest";
        [SerializeField] private string themeName = "Dark Mist Forest";
        [TextArea(2, 3)]
        [SerializeField] private string description = "12-layer dark pixel forest with volumetric light rays.";
        [SerializeField] private Sprite previewThumbnail;
        [SerializeField] private bool isVerified = false;
        [SerializeField] private bool isDefaultTheme = false;
        [SerializeField] private bool createdWithPixelcore = false;

        [Header("Visuals & Parallax Layers (Back -> Front)")]
        [SerializeField] private Color cameraBackgroundColor = new Color(0.05f, 0.06f, 0.11f, 1f);
        [SerializeField] private Color floorFillColor = new Color(0.051f, 0.067f, 0.071f, 1f);
        [Tooltip("Sorting order for ForestFloorFill. Leave 0 to auto-compute min(layer.SortingOrder) - 5.")]
        [SerializeField] private int floorFillSortingOrder = 0;
        [SerializeField] private List<BackgroundLayerEntry> layers = new List<BackgroundLayerEntry>();
        [SerializeField] private List<LivingPropConfig> livingProps = new List<LivingPropConfig>();
        [Tooltip("Optional assembly-qualified or full C# MonoBehaviour type name bundled in this Background Pack.")]
        [SerializeField] private string customBehaviorType = "";

        [Header("Audio (Data-Driven)")]
        [SerializeField] private AudioClip bgmClip;
        [Range(0f, 1.5f)]
        [SerializeField] private float bgmVolume = 1f;
        [SerializeField] private AudioClip ambientClip;
        [Range(0f, 1.5f)]
        [SerializeField] private float ambientVolume = 1f;

        public string ThemeId => themeId;
        public string ThemeName => themeName;
        public string Description => description;
        public Sprite PreviewThumbnail => previewThumbnail;
        public bool IsVerified => isVerified;
        public bool IsDefaultTheme => isDefaultTheme;
        public bool CreatedWithPixelcore => createdWithPixelcore;
        public Color CameraBackgroundColor => cameraBackgroundColor;
        public Color FloorFillColor => floorFillColor;
        public int FloorFillSortingOrder => floorFillSortingOrder;
        public int EffectiveFloorFillSortingOrder
        {
            get
            {
                if (floorFillSortingOrder != 0) return floorFillSortingOrder;
                if (layers == null || layers.Count == 0) return -125;
                int minOrder = int.MaxValue;
                for (int i = 0; i < layers.Count; i++)
                {
                    if (layers[i] != null && layers[i].SortingOrder < minOrder)
                        minOrder = layers[i].SortingOrder;
                }
                return minOrder == int.MaxValue ? -125 : minOrder - 5;
            }
        }
        public IReadOnlyList<BackgroundLayerEntry> Layers => layers;
        public IReadOnlyList<LivingPropConfig> LivingProps => livingProps;
        public string CustomBehaviorType => customBehaviorType;
        public AudioClip BgmClip => bgmClip;
        public float BgmVolume => bgmVolume;
        public AudioClip AmbientClip => ambientClip;
        public float AmbientVolume => ambientVolume;

        public void ConfigureAudio(AudioClip bgm, float bgmVol, AudioClip amb, float ambVol)
        {
            bgmClip = bgm;
            bgmVolume = Mathf.Clamp(bgmVol, 0f, 1.5f);
            ambientClip = amb;
            ambientVolume = Mathf.Clamp(ambVol, 0f, 1.5f);
        }

        public void Configure(
            string id,
            string displayName,
            string desc,
            List<BackgroundLayerEntry> layerEntries,
            Color camColor,
            bool verified = true,
            bool fromPixelcore = false,
            Sprite thumbnail = null,
            Color? floorColor = null,
            List<LivingPropConfig> props = null,
            string behaviorType = "",
            bool isDefault = false,
            int floorSortingOrder = 0)
        {
            themeId = id;
            themeName = displayName;
            description = desc;
            layers = layerEntries ?? new List<BackgroundLayerEntry>();
            cameraBackgroundColor = camColor;
            if (floorColor.HasValue) floorFillColor = floorColor.Value;
            floorFillSortingOrder = floorSortingOrder;
            livingProps = props ?? new List<LivingPropConfig>();
            customBehaviorType = behaviorType ?? "";
            isVerified = verified;
            isDefaultTheme = isDefault;
            createdWithPixelcore = fromPixelcore;
            previewThumbnail = thumbnail;
        }
    }
}
