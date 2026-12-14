using UnityEngine;

namespace EndlessBattle.Data.ScriptableObjects.Audio
{
    /// <summary>
    /// Live-tunable global audio mix, crossfade, ducking, and voice-limiting configuration.
    /// Loaded from Resources/GameData/Audio/AudioMixConfig.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioMixConfig", menuName = "EndlessBattle/Audio/Audio Mix Config")]
    public class AudioMixConfigSO : ScriptableObject
    {
        [Header("Base Channel Gains (Live Tuning)")]
        [Range(0f, 1f)] [SerializeField] private float masterVolume = 1f;
        [Range(0f, 1f)] [SerializeField] private float bgmBaseVolume = 0.34f;
        [Range(0f, 1f)] [SerializeField] private float ambientBaseVolume = 0.22f;
        [Range(0f, 1f)] [SerializeField] private float sfxBaseVolume = 0.80f;

        [Header("Crossfade")]
        [Range(0.05f, 5f)] [SerializeField] private float crossfadeDuration = 1.5f;

        [Header("Ducking (~-4 dB on heavy events / modals)")]
        [Range(0.1f, 1f)] [SerializeField] private float duckVolumeMultiplier = 0.62f;
        [Range(0.01f, 1f)] [SerializeField] private float duckAttackSeconds = 0.12f;
        [Range(0.05f, 2f)] [SerializeField] private float duckReleaseSeconds = 0.45f;
        [Range(0f, 2f)] [SerializeField] private float duckHoldCrit = 0.18f;
        [Range(0f, 2f)] [SerializeField] private float duckHoldBossIntro = 0.55f;
        [Range(0f, 2f)] [SerializeField] private float duckHoldLevelUp = 0.45f;
        [Range(0f, 2f)] [SerializeField] private float duckHoldVictory = 0.60f;

        [Header("SFX Voice Limiting & Variation")]
        [Range(1, 16)] [SerializeField] private int maxConcurrentSfxVoices = 4;
        [Range(0f, 0.5f)] [SerializeField] private float hitCooldown = 0.055f;
        [Range(0f, 0.5f)] [SerializeField] private float elementalCooldown = 0.080f;
        [Range(0f, 0.5f)] [SerializeField] private float uiCooldown = 0.040f;
        [Range(0f, 0.2f)] [SerializeField] private float defaultPitchJitter = 0.05f;

        public float MasterVolume => masterVolume;
        public float BgmBaseVolume => bgmBaseVolume;
        public float AmbientBaseVolume => ambientBaseVolume;
        public float SfxBaseVolume => sfxBaseVolume;
        public float CrossfadeDuration => Mathf.Max(0.05f, crossfadeDuration);
        public float DuckVolumeMultiplier => Mathf.Clamp01(duckVolumeMultiplier);
        public float DuckAttackSeconds => Mathf.Max(0.01f, duckAttackSeconds);
        public float DuckReleaseSeconds => Mathf.Max(0.05f, duckReleaseSeconds);
        public float DuckHoldCrit => Mathf.Max(0f, duckHoldCrit);
        public float DuckHoldBossIntro => Mathf.Max(0f, duckHoldBossIntro);
        public float DuckHoldLevelUp => Mathf.Max(0f, duckHoldLevelUp);
        public float DuckHoldVictory => Mathf.Max(0f, duckHoldVictory);
        public int MaxConcurrentSfxVoices => Mathf.Max(1, maxConcurrentSfxVoices);
        public float HitCooldown => Mathf.Max(0f, hitCooldown);
        public float ElementalCooldown => Mathf.Max(0f, elementalCooldown);
        public float UiCooldown => Mathf.Max(0f, uiCooldown);
        public float DefaultPitchJitter => Mathf.Clamp(defaultPitchJitter, 0f, 0.2f);
    }
}
