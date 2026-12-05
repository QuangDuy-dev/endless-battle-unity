using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core;
using EndlessBattle.Core.Events;

namespace EndlessBattle.Visuals
{
    /// <summary>
    /// Proportional Game Feel orchestrator: Per-actor Hit-Stop, Camera Trauma/Shake,
    /// reciprocal Knockback recoil, Attack animation triggers, and Procedural SFX.
    /// </summary>
    public class GameFeelDirector : MonoBehaviour
    {
        [SerializeField] private GameFeelConfigSO config;
        [SerializeField] private Camera targetCamera;

        private Vector3 baseCameraPos;
        private bool hasBaseCameraPos;
        private float trauma;

        private float HitStopNormal => config != null ? config.hitStopNormalSec : 0.055f;
        private float HitStopHeavy => config != null ? config.hitStopHeavySec : 0.095f;
        private float TraumaNormal => config != null ? config.cameraTraumaNormal : 0.22f;
        private float TraumaHeavy => config != null ? config.cameraTraumaHeavy : 0.55f;
        private float MaxShake => config != null ? config.maxShakeOffset : 0.28f;
        private float KnockbackDist => config != null ? config.knockbackDistance : 0.24f;

        private void Awake()
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera != null)
            {
                baseCameraPos = targetCamera.transform.position;
                hasBaseCameraPos = true;
            }

            var audio = ProceduralAudioService.Instance;
            if (config != null)
            {
                audio.ApplyMix(config.sfxVolume, config.bgmVolume);
            }
        }

        private void OnEnable()
        {
            CombatEventBus.SkillHitLanded += HandleSkillHitLanded;
            CombatEventBus.EntityDied += HandleEntityDied;
        }

        private void OnDisable()
        {
            CombatEventBus.SkillHitLanded -= HandleSkillHitLanded;
            CombatEventBus.EntityDied -= HandleEntityDied;
            ResetCamera();
        }

        public void AddTrauma(float amount)
        {
            trauma = Mathf.Clamp01(trauma + amount);
        }

        private void HandleSkillHitLanded(SkillHitContext ctx)
        {
            bool isHeavy = ctx.DamageResult.IsCrit || ctx.DamageResult.FinalDamage >= 45f;
            var skillDef = ctx.Skill as EndlessBattle.Data.ScriptableObjects.Skills.SkillDefinitionSO;
            var vab = skillDef != null ? skillDef.VisualAudio : null;

            float hitStopSec = (vab != null && vab.HitStopDuration > 0.005f)
                ? vab.HitStopDuration * (isHeavy ? 1.4f : 1f)
                : (isHeavy ? HitStopHeavy : HitStopNormal);

            // 1. Per-actor hit-stop on attacker (no body attack swing clip!)
            if (ctx.Caster is CombatEntity attacker && attacker != null)
            {
                var atkAnim = attacker.GetComponent<SpriteSheetAnimator>();
                if (atkAnim != null)
                {
                    atkAnim.TriggerHitStop(hitStopSec * 0.7f);
                }
            }

            // 2. Reciprocal reaction on victim (hit-stop + knockback away from attacker + hurt flash)
            if (ctx.Target is CombatEntity victim && victim != null)
            {
                var tgtAnim = victim.GetComponent<SpriteSheetAnimator>();
                if (tgtAnim != null)
                {
                    float dirX = victim.IsPlayerSide ? -1f : 1f;
                    tgtAnim.TriggerKnockback(dirX, isHeavy ? KnockbackDist * 1.35f : KnockbackDist, isHeavy ? 0.18f : 0.12f);
                    tgtAnim.TriggerHitStop(hitStopSec);
                }
            }

            // 3. Camera trauma + per-weapon ImpactSound (or procedural fallback)
            AddTrauma(isHeavy ? TraumaHeavy : TraumaNormal);
            if (vab != null && vab.ImpactSound != null)
            {
                ProceduralAudioService.Instance.PlayCustomClip(vab.ImpactSound, isHeavy ? 0.95f : 0.7f);
            }
            else
            {
                ProceduralAudioService.Instance.PlayHit(isHeavy);
            }
        }

        private void HandleEntityDied(EntityLifecycleContext ctx)
        {
            AddTrauma(TraumaHeavy * 0.75f);
            ProceduralAudioService.Instance.PlayDeath();
        }

        private void LateUpdate()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera != null)
                {
                    baseCameraPos = targetCamera.transform.position;
                    hasBaseCameraPos = true;
                }
                return;
            }

            if (!hasBaseCameraPos)
            {
                baseCameraPos = targetCamera.transform.position;
                hasBaseCameraPos = true;
            }

            if (trauma > 0.001f)
            {
                float shake = trauma * trauma;
                float t = Time.unscaledTime * 38f;
                float ox = (Mathf.PerlinNoise(t, 1.3f) * 2f - 1f) * MaxShake * shake;
                float oy = (Mathf.PerlinNoise(4.7f, t) * 2f - 1f) * MaxShake * shake;
                targetCamera.transform.position = baseCameraPos + new Vector3(ox, oy, 0f);
                trauma = Mathf.Max(0f, trauma - Time.unscaledDeltaTime * 2.8f);
            }
            else if (targetCamera.transform.position != baseCameraPos)
            {
                targetCamera.transform.position = baseCameraPos;
            }
        }

        private void ResetCamera()
        {
            if (targetCamera != null && hasBaseCameraPos)
            {
                targetCamera.transform.position = baseCameraPos;
            }
            trauma = 0f;
        }
    }
}
