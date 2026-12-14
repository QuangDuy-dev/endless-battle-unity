using UnityEngine;

namespace EndlessBattle.Data.ScriptableObjects.States
{
    /// <summary>
    /// Centralized Data-Driven Status Rule Registry (zero hardcoding in combat scripts).
    /// Loaded from Resources/GameData/StatusRuleConfig (imported from core.json).
    /// </summary>
    [CreateAssetMenu(fileName = "StatusRuleConfig", menuName = "EndlessBattle/States/StatusRuleConfig")]
    public class StatusRuleConfigSO : ScriptableObject
    {
        [Header("Burn (Thiêu Đốt) — Independent Stacking")]
        [Min(1)] public int BurnHitCount = 5;
        [Min(0.1f)] public float BurnDuration = 1.0f;
        [Range(0.01f, 1f)] public float BurnDamagePercentPerHit = 0.05f;

        [Header("Poison (Trúng Độc) — Independent Stacking")]
        [Min(1)] public int PoisonHitCount = 5;
        [Min(0.1f)] public float PoisonDuration = 3.0f;
        [Range(0.01f, 1f)] public float PoisonDamagePercentPerHit = 0.10f;

        [Header("Stun (Choáng)")]
        [Min(0f)] public float StunExtraCooldownSeconds = 2.0f;

        [Header("Weapon Lock (Khóa Vũ Khí)")]
        [Min(0.5f)] public float DefaultWeaponLockDuration = 10.0f;

        private static StatusRuleConfigSO cached;
        public static StatusRuleConfigSO LoadOrDefault()
        {
            if (cached == null)
            {
                cached = Resources.Load<StatusRuleConfigSO>("GameData/StatusRuleConfig");
            }
            if (cached == null)
            {
                cached = CreateInstance<StatusRuleConfigSO>();
            }
            return cached;
        }
    }
}
