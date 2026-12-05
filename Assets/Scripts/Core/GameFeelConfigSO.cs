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
    }
}
