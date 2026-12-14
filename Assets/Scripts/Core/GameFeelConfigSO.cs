using UnityEngine;

namespace EndlessBattle.Core
{
    [CreateAssetMenu(fileName = "GameFeelConfig", menuName = "EndlessBattle/Game Feel Config")]
    public class GameFeelConfigSO : ScriptableObject
    {
        [Header("Proportional Combat Feedback (Live Tuning)")]
        [Range(0.02f, 0.14f)] public float hitStopNormalSec = 0.055f;
        [Range(0.04f, 0.18f)] public float hitStopHeavySec = 0.095f;
        [Range(0.05f, 0.60f)] public float cameraTraumaNormal = 0.22f;
        [Range(0.20f, 1.00f)] public float cameraTraumaHeavy = 0.55f;
        [Range(0.05f, 0.60f)] public float maxShakeOffset = 0.28f;
        [Range(0.05f, 0.50f)] public float knockbackDistance = 0.24f;

        [Header("UI Motion Timing (Unscaled)")]
        [Range(0.10f, 0.40f)] public float uiModalOpenSec = 0.22f;
        [Range(0.08f, 0.30f)] public float uiPageFlipSec = 0.18f;

        [Header("Audio Mix")]
        [Range(0f, 1f)] public float sfxVolume = 0.78f;
        [Range(0f, 0.5f)] public float bgmVolume = 0.22f;

        [Header("Character Animation & Flash")]
        [Range(0.02f, 0.25f)] public float hurtFlashDuration = 0.08f;
        [Range(0.10f, 1.00f)] public float hurtFlashIntensity = 0.75f;
        [Range(4f, 16f)] public float attackFpsMin = 8f;
        [Range(8f, 24f)] public float attackFpsMax = 16f;
        [Range(0f, 1f)] public float attackBreathDamp = 0.15f;
        [Range(0.20f, 2.50f)] public float deathFlashDuration = 1.1f;

        public float HurtFlashDuration => hurtFlashDuration;
        public float HurtFlashIntensity => hurtFlashIntensity;
        public float AttackFpsMin => attackFpsMin;
        public float AttackFpsMax => Mathf.Max(attackFpsMin, attackFpsMax);
        public float AttackBreathDamp => attackBreathDamp;
        public float DeathFlashDuration => deathFlashDuration;
    }
}
