using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Visuals
{
    public enum CharacterAnimState
    {
        Idle,
        Walk,
        Attack,
        Hurt,
        Death
    }

    /// <summary>
    /// Static Idle character visual controller with procedural sine bobbing,
    /// flying undulation for High/SuperHigh units, and Zero-GC MaterialPropertyBlock
    /// solid-white death flash. Never plays walk/attack swing clips.
    /// </summary>
    public class SpriteSheetAnimator : MonoBehaviour
    {
        private static readonly int WhiteFlashPropId = Shader.PropertyToID("_WhiteFlashAmount");

        [Header("Renderer & Orientation")]
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private bool flipX = false;

        [Header("Static Idle Sprite")]
        [SerializeField] private Sprite[] idleFrames;
        [SerializeField] private Sprite[] walkFrames;
        [SerializeField] private Sprite[] attackFrames;
        [SerializeField] private Sprite[] hurtFrames;
        [SerializeField] private Sprite[] deathFrames;

        [Header("Procedural Motion & Playback")]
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
        private float flashTimer;
        private float flashDuration;
        private float hurtFlashTimer;
        private float hitStopTimer;
        private float knockbackTimer;
        private float knockbackDuration;
        private float knockbackOffsetX;
        private float squashTimer;

        public CharacterAnimState CurrentState => currentState;
        public SpriteRenderer TargetRenderer => targetRenderer;
        public bool IsMoving => isMoving;

        private void Awake()
        {
            if (targetRenderer == null)
            {
                targetRenderer = GetComponent<SpriteRenderer>();
            }
            if (targetRenderer != null)
            {
                targetRenderer.flipX = flipX;
            }

            propBlock = new MaterialPropertyBlock();
            boundEntity = GetComponent<CombatEntity>();
            BindCombatEvents();
            ApplyStaticIdleSprite();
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
                boundEntity.Health.OnHealthChanged -= HandleHealthChanged;
                boundEntity.Health.OnHealthChanged += HandleHealthChanged;
                boundEntity.Health.OnDied -= HandleDied;
                boundEntity.Health.OnDied += HandleDied;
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

        public void SetFlipX(bool flip)
        {
            flipX = flip;
            if (targetRenderer != null)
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
            // Core game design: characters ONLY animate Idle, Walk, and Death (never body Attack swing clips;
            // attacks are expressed via floating WeaponCastShowcase above the head + skill VFX).
            if (state == CharacterAnimState.Attack) return;
            if (restart || currentState != state)
            {
                currentState = state;
                animTimer = 0f;
                frameIndex = 0;
            }
            if (state == CharacterAnimState.Death)
            {
                PlayDeathFlash(1.1f);
            }
            ApplyCurrentFrame();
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
                hurtFlashTimer = 0.11f;
                Play(CharacterAnimState.Hurt, true);
            }
        }

        public void PlayDeathFlash(float duration = 1.1f)
        {
            isDead = true;
            isMoving = false;
            currentState = CharacterAnimState.Death;
            animTimer = 0f;
            frameIndex = 0;
            flashDuration = Mathf.Max(0.1f, duration);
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

            // 1. Solid-white death / hurt flash
            if (isDead && flashTimer > 0f)
            {
                flashTimer -= dt;
                SetWhiteFlash(Mathf.Clamp01(flashTimer / Mathf.Max(0.05f, flashDuration)));
            }
            else if (!isDead && hurtFlashTimer > 0f)
            {
                hurtFlashTimer -= dt;
                SetWhiteFlash(hurtFlashTimer > 0f ? 0.75f : 0f);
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
            if (!isDead && (isMoving || isFlying))
            {
                motionTimer += dt;
                if (isMoving) yOffset += Mathf.Abs(Mathf.Sin(motionTimer * bobFrequency)) * bobAmplitude;
                if (isFlying) yOffset += Mathf.Sin(motionTimer * flyFrequency) * flyAmplitude;
            }

            if (targetRenderer != null && targetRenderer.transform != transform)
            {
                Vector3 lp = targetRenderer.transform.localPosition;
                lp.x = xOffset;
                lp.y = yOffset;
                targetRenderer.transform.localPosition = lp;

                if (squashTimer > 0f)
                {
                    squashTimer -= dt;
                    float s = Mathf.Clamp01(squashTimer / 0.12f);
                    targetRenderer.transform.localScale = new Vector3(1f + 0.14f * s, 1f - 0.12f * s, 1f);
                }
                else if (targetRenderer.transform.localScale != Vector3.one)
                {
                    targetRenderer.transform.localScale = Vector3.one;
                }
            }
        }

        private void AdvanceSpriteAnimation(float dt)
        {
            if (targetRenderer == null) return;

            CharacterAnimState activeState = currentState;
            if (!isDead && activeState == CharacterAnimState.Idle && isMoving)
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
                    fps = attackFps; loop = false;
                    return (attackFrames != null && attackFrames.Length > 0) ? attackFrames : idleFrames;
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
            if (targetRenderer == null) return;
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
            if (targetRenderer == null) return;
            if (propBlock == null) propBlock = new MaterialPropertyBlock();
            targetRenderer.GetPropertyBlock(propBlock);
            propBlock.SetFloat(WhiteFlashPropId, Mathf.Clamp01(amount));
            targetRenderer.SetPropertyBlock(propBlock);
        }

        private void ApplyStaticIdleSprite()
        {
            if (targetRenderer == null) return;
            if (idleFrames != null && idleFrames.Length > 0 && idleFrames[0] != null)
            {
                targetRenderer.sprite = idleFrames[0];
            }
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (!isDead && current > 0f && current < max)
            {
                hurtFlashTimer = 0.08f;
            }
        }

        private void HandleDied(HealthComponent hp)
        {
            PlayDeathFlash(1.1f);
        }
    }
}
