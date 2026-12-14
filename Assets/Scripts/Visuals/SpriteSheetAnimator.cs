using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Core;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Skills.Impacts;
using EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters;

namespace EndlessBattle.Visuals
{
    public enum CharacterAnimState
    {
        Idle,
        Walk,
        Attack,
        AttackDefense,
        Hurt,
        Death
    }

    /// <summary>
    /// Character sprite-sheet animation controller supporting Idle, Walk, Attack, AttackDefense,
    /// Hurt, and Death clips with procedural breathing/flying motion (damped during Attack/AttackDefense/Death)
    /// and Zero-GC MaterialPropertyBlock solid-white hurt/death flash.
    /// </summary>
    public class SpriteSheetAnimator : MonoBehaviour
    {
        private static readonly int WhiteFlashPropId = Shader.PropertyToID("_WhiteFlashAmount");

        [Header("Renderer & Orientation")]
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private bool flipX = false;

        [Header("Animation Clips")]
        [SerializeField] private Sprite[] idleFrames;
        [SerializeField] private Sprite[] walkFrames;
        [SerializeField] private Sprite[] attackFrames;
        [SerializeField] private Sprite[] attackDefenseFrames;
        [SerializeField] private Sprite[] hurtFrames;
        [SerializeField] private Sprite[] deathFrames;

        [Header("Procedural Motion & Playback")]
        [SerializeField] private GameFeelConfigSO feelConfig;
        [SerializeField] private float bobFrequency = 10f;
        [SerializeField] private float bobAmplitude = 0.04f;
        [SerializeField] private float flyFrequency = 3.2f;
        [SerializeField] private float flyAmplitude = 0.14f;
        [SerializeField] private float idleFps = 7f;
        [SerializeField] private float walkFps = 10f;
        [SerializeField] private float attackFps = 14f;
        [SerializeField] private float hurtFps = 12f;
        [SerializeField] private float deathFps = 10f;

        private CombatEntity boundEntity;
        private MaterialPropertyBlock propBlock;
        private CharacterAnimState currentState = CharacterAnimState.Idle;
        private bool isMoving;
        private bool isFlying;
        private bool isDead;
        private float motionTimer;
        private float animTimer;
        private int frameIndex;
        private float activeAttackFpsOverride = -1f;
        private float flashTimer;
        private float flashDuration;
        private float hurtFlashTimer;
        private float lastWhiteFlash = -1f;
        private float lastKnownHealth = -1f;
        private float hitStopTimer;
        private float knockbackTimer;
        private float knockbackDuration;
        private float knockbackOffsetX;
        private float squashTimer;
        private Vector3 lastAppliedPosOffset;
        private Vector3 lastAppliedScaleMult = Vector3.one;
        private float lastAppliedRotZ;
        private float phaseOffset;

        public CharacterAnimState CurrentState => currentState;
        public SpriteRenderer TargetRenderer => targetRenderer;
        public bool IsMoving => isMoving;

        private float HurtFlashDuration => feelConfig != null ? feelConfig.HurtFlashDuration : 0.08f;
        private float HurtFlashIntensity => feelConfig != null ? feelConfig.HurtFlashIntensity : 0.75f;
        private float AttackFpsMin => feelConfig != null ? feelConfig.AttackFpsMin : 8f;
        private float AttackFpsMax => feelConfig != null ? feelConfig.AttackFpsMax : 16f;
        private float AttackBreathDamp => feelConfig != null ? feelConfig.AttackBreathDamp : 0.15f;
        private float DeathFlashDuration => feelConfig != null ? feelConfig.DeathFlashDuration : 1.1f;

        private void Awake()
        {
            if (targetRenderer == null)
            {
                targetRenderer = GetComponent<SpriteRenderer>();
                if (targetRenderer == null) targetRenderer = GetComponentInChildren<SpriteRenderer>();
            }
            if (targetRenderer != null)
            {
                targetRenderer.flipX = flipX;
            }

            propBlock = new MaterialPropertyBlock();
            phaseOffset = Random.Range(0f, Mathf.PI * 2f);
            boundEntity = GetComponent<CombatEntity>();
            BindCombatEvents();
            SetWhiteFlash(0f);
            ApplyStaticIdleSprite();
        }

        private void OnDisable()
        {
            hurtFlashTimer = 0f;
            if (!isDead)
            {
                SetWhiteFlash(0f);
            }
        }

        private void OnDestroy()
        {
            UnbindCombatEvents();
        }

        private void BindCombatEvents()
        {
            if (boundEntity == null) return;

            if (boundEntity.Health != null)
            {
                lastKnownHealth = boundEntity.Health.CurrentHP;
                boundEntity.Health.OnHealthChanged -= HandleHealthChanged;
                boundEntity.Health.OnHealthChanged += HandleHealthChanged;
                boundEntity.Health.OnDied -= HandleDied;
                boundEntity.Health.OnDied += HandleDied;
            }

            if (boundEntity.SkillQueue != null)
            {
                boundEntity.SkillQueue.OnCastStarted -= HandleCastStarted;
                boundEntity.SkillQueue.OnCastStarted += HandleCastStarted;
            }
        }

        private void UnbindCombatEvents()
        {
            if (boundEntity == null) return;

            if (boundEntity.Health != null)
            {
                boundEntity.Health.OnHealthChanged -= HandleHealthChanged;
                boundEntity.Health.OnDied -= HandleDied;
            }

            if (boundEntity.SkillQueue != null)
            {
                boundEntity.SkillQueue.OnCastStarted -= HandleCastStarted;
            }
        }

        public void SetClips(Sprite[] idle, Sprite[] walk, Sprite[] attack, Sprite[] hurt, Sprite[] death)
        {
            idleFrames = idle;
            walkFrames = walk;
            attackFrames = attack;
            hurtFrames = hurt;
            deathFrames = death;
            ApplyStaticIdleSprite();
        }

        public void SetAttackDefenseClip(Sprite[] frames)
        {
            attackDefenseFrames = frames;
        }

        public void RebindCombatEntity(CombatEntity entity)
        {
            if (boundEntity == entity)
            {
                BindCombatEvents();
                return;
            }
            UnbindCombatEvents();
            boundEntity = entity;
            BindCombatEvents();
        }

        public void SetFlipX(bool flip)
        {
            flipX = flip;
            if (EnsureTargetRenderer() != null)
            {
                targetRenderer.flipX = flip;
            }
        }

        public void SetMoving(bool moving)
        {
            isMoving = moving;
            if (!moving && !isFlying && targetRenderer != null)
            {
                ResetRendererOffset();
            }
        }

        public void SetFlying(bool flying)
        {
            isFlying = flying;
            if (!flying && !isMoving && targetRenderer != null)
            {
                ResetRendererOffset();
            }
        }

        public void Play(CharacterAnimState state, bool restart = false)
        {
            if (isDead && state != CharacterAnimState.Death) return;
            if (state == CharacterAnimState.AttackDefense && (attackDefenseFrames == null || attackDefenseFrames.Length == 0))
            {
                state = CharacterAnimState.Attack;
            }
            if (restart || currentState != state)
            {
                currentState = state;
                animTimer = 0f;
                frameIndex = 0;
                if (state != CharacterAnimState.Attack && state != CharacterAnimState.AttackDefense)
                {
                    activeAttackFpsOverride = -1f;
                }
            }
            if (state == CharacterAnimState.Death)
            {
                PlayDeathFlash(DeathFlashDuration);
            }
            ApplyCurrentFrame();
        }

        public void PlayAttack(bool useDefenseClip = false, float desiredDuration = -1f)
        {
            if (isDead) return;
            bool canUseDefense = useDefenseClip && attackDefenseFrames != null && attackDefenseFrames.Length > 0;
            CharacterAnimState targetState = canUseDefense ? CharacterAnimState.AttackDefense : CharacterAnimState.Attack;
            Sprite[] frames = canUseDefense ? attackDefenseFrames : attackFrames;

            if (desiredDuration > 0f && frames != null && frames.Length > 0)
            {
                activeAttackFpsOverride = Mathf.Clamp(frames.Length / desiredDuration, AttackFpsMin, AttackFpsMax);
            }
            else
            {
                activeAttackFpsOverride = -1f;
            }

            currentState = targetState;
            animTimer = 0f;
            frameIndex = 0;
            ApplyCurrentFrame();
        }

        public void StepAnimation(float dt)
        {
            AdvanceSpriteAnimation(dt);
        }

        public void TriggerHitStop(float seconds)
        {
            hitStopTimer = Mathf.Max(hitStopTimer, Mathf.Clamp(seconds, 0.02f, 0.18f));
        }

        public void TriggerKnockback(float dirX, float distance = 0.22f, float duration = 0.14f)
        {
            knockbackOffsetX = Mathf.Sign(dirX == 0f ? 1f : dirX) * distance;
            knockbackDuration = Mathf.Max(0.05f, duration);
            knockbackTimer = knockbackDuration;
            squashTimer = 0.12f;
            if (!isDead)
            {
                hurtFlashTimer = HurtFlashDuration;
                Play(CharacterAnimState.Hurt, true);
            }
        }

        public void PlayDeathFlash(float duration = -1f)
        {
            isDead = true;
            isMoving = false;
            currentState = CharacterAnimState.Death;
            animTimer = 0f;
            frameIndex = 0;
            float resolvedDuration = duration > 0f ? duration : DeathFlashDuration;
            flashDuration = Mathf.Max(0.1f, resolvedDuration);
            flashTimer = flashDuration;
            SetWhiteFlash(1f);
            ApplyCurrentFrame();
        }

        public void Revive()
        {
            isDead = false;
            flashTimer = 0f;
            hurtFlashTimer = 0f;
            hitStopTimer = 0f;
            knockbackTimer = 0f;
            squashTimer = 0f;
            animTimer = 0f;
            frameIndex = 0;
            currentState = CharacterAnimState.Idle;
            lastKnownHealth = (boundEntity != null && boundEntity.Health != null) ? boundEntity.Health.CurrentHP : -1f;
            SetWhiteFlash(0f);
            ApplyCurrentFrame();
            ResetRendererOffset();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            // 0. Per-actor Hit-Stop freeze (keeps flash & recoil alive without advancing clip)
            if (hitStopTimer > 0f)
            {
                hitStopTimer -= Time.unscaledDeltaTime;
                if (targetRenderer != null && targetRenderer.transform != transform)
                {
                    float jitter = Mathf.Sin(Time.unscaledTime * 90f) * 0.03f;
                    var lp = targetRenderer.transform.localPosition;
                    lp.x = knockbackOffsetX * 0.45f + jitter;
                    targetRenderer.transform.localPosition = lp;
                }
                return;
            }

            // 1. Solid-white death / hurt flash (tick hurt flash on unscaledDeltaTime so pauses/hit-stop never stick white)
            if (isDead && flashTimer > 0f)
            {
                flashTimer -= dt;
                SetWhiteFlash(Mathf.Clamp01(flashTimer / Mathf.Max(0.05f, flashDuration)));
            }
            else if (!isDead && hurtFlashTimer > 0f)
            {
                hurtFlashTimer -= Time.unscaledDeltaTime;
                SetWhiteFlash(hurtFlashTimer > 0f ? HurtFlashIntensity : 0f);
            }
            else if (!isDead && lastWhiteFlash > 0f)
            {
                SetWhiteFlash(0f);
            }

            // 2. Advance real sprite-sheet animation clip
            AdvanceSpriteAnimation(dt);

            // 3. Recoil knockback + squash/stretch + gentle bobbing/flying
            if (boundEntity != null && !isFlying)
            {
                if (boundEntity.CurrentTier == SlotTier.High || boundEntity.CurrentTier == SlotTier.SuperHigh)
                {
                    isFlying = true;
                }
            }

            float xOffset = 0f;
            if (knockbackTimer > 0f)
            {
                knockbackTimer -= dt;
                float k = Mathf.Clamp01(knockbackTimer / Mathf.Max(0.01f, knockbackDuration));
                xOffset = knockbackOffsetX * (k * k);
            }

            float yOffset = 0f;
            float breathScaleX = 1f;
            float breathScaleY = 1f;
            float swayRotZ = 0f;
            if (!isDead)
            {
                motionTimer += dt;
                float t = motionTimer + phaseOffset;
                bool isAttacking = currentState == CharacterAnimState.Attack || currentState == CharacterAnimState.AttackDefense;
                float motionDamp = isAttacking ? AttackBreathDamp : 1f;
                // Procedural breathing squash & stretch + subtle sway (damped during Attack/AttackDefense so clips read cleanly)
                float breath = Mathf.Sin(t * 3.4f) * motionDamp;
                breathScaleX = 1f + 0.055f * breath;
                breathScaleY = 1f - 0.065f * breath;
                swayRotZ = Mathf.Sin(t * 2.2f) * (isFlying ? 3.2f : 2.0f) * motionDamp;
                if (isFlying)
                {
                    yOffset += Mathf.Sin(t * Mathf.Max(2.8f, flyFrequency)) * Mathf.Max(0.22f, flyAmplitude) * (isAttacking ? 0.35f : 1f);
                }
                else
                {
                    yOffset += Mathf.Abs(Mathf.Sin(t * 3.4f)) * 0.04f * motionDamp;
                }
            }

            if (targetRenderer == null)
            {
                targetRenderer = GetComponent<SpriteRenderer>();
                if (targetRenderer == null) targetRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (targetRenderer != null)
            {
                Transform visualTf = targetRenderer.transform;
                // Remove previous frame's procedural offset so external movement (walk-in, slot snap) is never fought
                Vector3 basePos = visualTf.localPosition - lastAppliedPosOffset;
                Vector3 newOffset = new Vector3(xOffset, yOffset, 0f);
                visualTf.localPosition = basePos + newOffset;
                lastAppliedPosOffset = newOffset;

                Vector3 baseScale = new Vector3(
                    lastAppliedScaleMult.x != 0f ? visualTf.localScale.x / lastAppliedScaleMult.x : visualTf.localScale.x,
                    lastAppliedScaleMult.y != 0f ? visualTf.localScale.y / lastAppliedScaleMult.y : visualTf.localScale.y,
                    visualTf.localScale.z);

                Vector3 newScaleMult = new Vector3(breathScaleX, breathScaleY, 1f);
                if (squashTimer > 0f)
                {
                    squashTimer -= dt;
                    float s = Mathf.Clamp01(squashTimer / 0.12f);
                    newScaleMult = new Vector3(1f + 0.14f * s, 1f - 0.12f * s, 1f);
                }
                visualTf.localScale = new Vector3(baseScale.x * newScaleMult.x, baseScale.y * newScaleMult.y, baseScale.z);
                lastAppliedScaleMult = newScaleMult;

                Vector3 eul = visualTf.localEulerAngles;
                eul.z = (eul.z - lastAppliedRotZ) + swayRotZ;
                visualTf.localEulerAngles = eul;
                lastAppliedRotZ = swayRotZ;
            }
        }

        private SpriteRenderer EnsureTargetRenderer()
        {
            if (targetRenderer == null)
            {
                targetRenderer = GetComponent<SpriteRenderer>();
                if (targetRenderer == null) targetRenderer = GetComponentInChildren<SpriteRenderer>();
            }
            return targetRenderer;
        }

        private void AdvanceSpriteAnimation(float dt)
        {
            if (EnsureTargetRenderer() == null) return;

            CharacterAnimState activeState = currentState;
            if (!isDead && currentState == CharacterAnimState.Idle && isMoving)
            {
                activeState = CharacterAnimState.Walk;
            }

            Sprite[] frames = GetFramesForState(activeState, out float fps, out bool loop);
            if (frames == null || frames.Length == 0)
            {
                ApplyStaticIdleSprite();
                return;
            }

            animTimer += dt;
            float frameDur = 1f / Mathf.Max(1f, fps);
            if (animTimer >= frameDur)
            {
                animTimer -= frameDur;
                frameIndex++;
                if (frameIndex >= frames.Length)
                {
                    if (loop)
                    {
                        frameIndex = 0;
                    }
                    else if (activeState == CharacterAnimState.Death)
                    {
                        frameIndex = frames.Length - 1;
                    }
                    else
                    {
                        currentState = isMoving ? CharacterAnimState.Walk : CharacterAnimState.Idle;
                        activeAttackFpsOverride = -1f;
                        frameIndex = 0;
                    }
                }
            }

            ApplyCurrentFrame();
        }

        private Sprite[] GetFramesForState(CharacterAnimState state, out float fps, out bool loop)
        {
            switch (state)
            {
                case CharacterAnimState.Walk:
                    fps = walkFps; loop = true;
                    return (walkFrames != null && walkFrames.Length > 0) ? walkFrames : idleFrames;
                case CharacterAnimState.Attack:
                    fps = activeAttackFpsOverride > 0f ? activeAttackFpsOverride : attackFps; loop = false;
                    return (attackFrames != null && attackFrames.Length > 0) ? attackFrames : idleFrames;
                case CharacterAnimState.AttackDefense:
                    fps = activeAttackFpsOverride > 0f ? activeAttackFpsOverride : attackFps; loop = false;
                    return (attackDefenseFrames != null && attackDefenseFrames.Length > 0)
                        ? attackDefenseFrames
                        : ((attackFrames != null && attackFrames.Length > 0) ? attackFrames : idleFrames);
                case CharacterAnimState.Hurt:
                    fps = hurtFps; loop = false;
                    return (hurtFrames != null && hurtFrames.Length > 0) ? hurtFrames : idleFrames;
                case CharacterAnimState.Death:
                    fps = deathFps; loop = false;
                    return (deathFrames != null && deathFrames.Length > 0) ? deathFrames : idleFrames;
                default:
                    fps = idleFps; loop = true;
                    return idleFrames;
            }
        }

        private void ApplyCurrentFrame()
        {
            if (EnsureTargetRenderer() == null) return;
            CharacterAnimState activeState = (!isDead && currentState == CharacterAnimState.Idle && isMoving)
                ? CharacterAnimState.Walk
                : currentState;
            Sprite[] frames = GetFramesForState(activeState, out _, out _);
            if (frames != null && frames.Length > 0)
            {
                int idx = Mathf.Clamp(frameIndex, 0, frames.Length - 1);
                if (frames[idx] != null) targetRenderer.sprite = frames[idx];
            }
        }

        private void ResetRendererOffset()
        {
            if (targetRenderer != null && targetRenderer.transform != transform)
            {
                Vector3 lp = targetRenderer.transform.localPosition;
                lp.y = 0f;
                targetRenderer.transform.localPosition = lp;
            }
        }

        private void SetWhiteFlash(float amount)
        {
            if (EnsureTargetRenderer() == null) return;
            float clamped = Mathf.Clamp01(amount);
            if (Mathf.Abs(clamped - lastWhiteFlash) <= 0.0001f) return;
            if (propBlock == null) propBlock = new MaterialPropertyBlock();
            targetRenderer.GetPropertyBlock(propBlock);
            propBlock.SetFloat(WhiteFlashPropId, clamped);
            targetRenderer.SetPropertyBlock(propBlock);
            lastWhiteFlash = clamped;
        }

        private void ApplyStaticIdleSprite()
        {
            if (EnsureTargetRenderer() == null) return;
            if (idleFrames != null && idleFrames.Length > 0 && idleFrames[0] != null)
            {
                targetRenderer.sprite = idleFrames[0];
            }
        }

        private void HandleHealthChanged(float current, float max)
        {
            bool tookDamage = lastKnownHealth >= 0f && current < lastKnownHealth - 0.01f;
            lastKnownHealth = current;
            if (!isDead && current > 0f && tookDamage)
            {
                hurtFlashTimer = HurtFlashDuration;
            }
        }

        private void HandleDied(HealthComponent hp)
        {
            PlayDeathFlash(DeathFlashDuration);
        }

        private void HandleCastStarted(SkillInstance skill)
        {
            if (isDead || skill == null || skill.Definition == null) return;
            bool isDefense = IsDefenseSkill(skill);
            bool hasDefenseClip = attackDefenseFrames != null && attackDefenseFrames.Length > 0;
            PlayAttack(isDefense && hasDefenseClip, skill.Definition.CastDuration);
        }

        private static bool IsDefenseSkill(SkillInstance skill)
        {
            var def = skill != null ? skill.Definition : null;
            if (def == null) return false;

            if (def.TargetFilter is SelfFilterSO) return true;

            if (def.ImpactActions != null)
            {
                for (int i = 0; i < def.ImpactActions.Count; i++)
                {
                    var impact = def.ImpactActions[i];
                    if (impact is ShieldImpactSO) return true;
                    if (impact is ApplyStateImpactSO stateImpact &&
                        stateImpact.StateEffect != null &&
                        !stateImpact.StateEffect.IsDebuff)
                    {
                        return true;
                    }
                }
            }

            if (def.VisualAudio != null && !string.IsNullOrEmpty(def.VisualAudio.AnimationTrigger))
            {
                string trigger = def.VisualAudio.AnimationTrigger;
                if (trigger.IndexOf("Defense", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    trigger.IndexOf("Shield", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    trigger.IndexOf("Buff", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
