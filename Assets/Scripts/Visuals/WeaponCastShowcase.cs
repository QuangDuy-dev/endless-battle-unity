using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Progression.Inventory;

namespace EndlessBattle.Visuals
{
    /// <summary>
    /// Unified Weapon Cast Showcase for BOTH Hero and Enemies.
    /// Displays the active weapon sprite high above the caster's head during cast anticipation
    /// with VFX_WeaponSummon, then fades upward as the skill VFX fires.
    /// </summary>
    public class WeaponCastShowcase : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer weaponRenderer;
        [SerializeField] private VfxPoolManager vfxPool;
        [Tooltip("Target display size in world units (auto-normalized regardless of sprite pixel resolution or parent scale).")]
        [SerializeField] private float targetWorldSize = 0.95f;
        [SerializeField] private float holdDuration = 0.65f;
        [SerializeField] private float fadeDuration = 0.20f;
        // Painted helmet sits ~2.5 above root; float weapon cleanly ABOVE the head at +3.35
        [SerializeField] private Vector3 localOffset = new Vector3(0f, 3.35f, 0f);

        private float normalizedBaseScale = 1f;

        private enum ShowcasePhase
        {
            Hidden,
            Holding,
            FadingUp
        }

        private ShowcasePhase phase = ShowcasePhase.Hidden;
        private float timer;
        private Vector3 startWorldPos;
        private VfxPlaybackInstance activeSummonVfx;
        private uint activeSummonVfxId;

        private CombatEntity boundEntity;
        private InventoryManager boundInventory;
        private Sprite fallbackWeaponSprite;

        private void Awake()
        {
            EnsureRenderer();
        }

        private void EnsureRenderer()
        {
            if (weaponRenderer == null)
            {
                var child = new GameObject("ShowcaseWeaponRenderer");
                child.transform.SetParent(transform, false);
                weaponRenderer = child.AddComponent<SpriteRenderer>();
                weaponRenderer.sortingOrder = 22;
            }
            weaponRenderer.enabled = false;
        }

        public void BindVfxPool(VfxPoolManager pool)
        {
            vfxPool = pool;
        }

        public void BindToEntity(CombatEntity entity, VfxPoolManager pool, InventoryManager inventory = null, Sprite fallbackSprite = null)
        {
            UnbindEntity();
            EnsureRenderer();

            boundEntity = entity;
            if (pool != null) vfxPool = pool;
            boundInventory = inventory;
            if (fallbackSprite != null) fallbackWeaponSprite = fallbackSprite;

            if (boundEntity != null && boundEntity.SkillQueue != null)
            {
                boundEntity.SkillQueue.OnCastStarted += HandleCastStarted;
                boundEntity.SkillQueue.OnCastCompleted += HandleCastCompleted;
            }
        }

        private void UnbindEntity()
        {
            if (boundEntity != null && boundEntity.SkillQueue != null)
            {
                boundEntity.SkillQueue.OnCastStarted -= HandleCastStarted;
                boundEntity.SkillQueue.OnCastCompleted -= HandleCastCompleted;
            }
            boundEntity = null;
        }

        private void OnDestroy()
        {
            UnbindEntity();
        }

        private void HandleCastStarted(SkillInstance skill)
        {
            if (boundEntity == null || !boundEntity.IsAlive || skill == null || skill.Definition == null) return;

            Sprite icon = skill.Definition.Icon;
            ElementalType elem = skill.Definition.ElementalType;

            if (boundInventory != null)
            {
                for (int i = 0; i < boundInventory.EquippedItems.Count; i++)
                {
                    var eq = boundInventory.EquippedItems[i];
                    if (eq != null && eq.Data != null && eq.Data.GrantedSkill == skill.Definition)
                    {
                        if (eq.Data.Icon != null) icon = eq.Data.Icon;
                        if (eq.Data.ElementalType != ElementalType.None) elem = eq.Data.ElementalType;
                        break;
                    }
                }
            }

            if (icon == null) icon = fallbackWeaponSprite;
            if (icon == null) return;

            Color tint = elem == ElementalType.None
                ? (boundEntity.IsPlayerSide ? new Color(1f, 0.94f, 0.68f, 1f) : new Color(1f, 0.45f, 0.35f, 1f))
                : PixelFxPaletteMapper.GetElementColor(elem);
            float customHold = Mathf.Max(0.45f, skill.Definition.CastDuration);
            Show(icon, boundEntity.transform.position, tint, customHold, !boundEntity.IsPlayerSide);
        }

        private void HandleCastCompleted(SkillInstance _, SkillExecutionReport __)
        {
            ReleaseAndFadeUp();
        }

        public void Show(Sprite weaponSprite, Vector3 casterWorldPos, Color tint, float customHold = -1f, bool flipX = false)
        {
            EnsureRenderer();
            if (weaponRenderer == null || weaponSprite == null)
            {
                Hide();
                return;
            }

            StopActiveSummonVfx();

            startWorldPos = casterWorldPos + localOffset;
            weaponRenderer.transform.position = startWorldPos;
            weaponRenderer.sprite = weaponSprite;

            // Auto-normalize scale by sprite bounds AND parent lossyScale so ANY resolution icon (16px..512px)
            // on ANY scaled entity (Hero, Orc, Boss) always renders at exact targetWorldSize!
            float maxDim = Mathf.Max(weaponSprite.bounds.size.x, weaponSprite.bounds.size.y);
            float parentScale = Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.x));
            normalizedBaseScale = (targetWorldSize / Mathf.Max(0.01f, maxDim)) / parentScale;

            weaponRenderer.transform.localScale = Vector3.one * normalizedBaseScale;
            weaponRenderer.flipX = flipX;
            weaponRenderer.color = Color.white;
            weaponRenderer.sortingOrder = 22;
            weaponRenderer.enabled = true;

            if (vfxPool != null)
            {
                activeSummonVfx = vfxPool.SpawnVfx("weaponsummon", startWorldPos, tint, 0.58f, flipX, 21);
                activeSummonVfxId = activeSummonVfx != null ? activeSummonVfx.PlaybackId : 0;
            }

            holdDuration = customHold > 0f ? customHold : 0.70f;
            timer = 0f;
            phase = ShowcasePhase.Holding;
        }

        public void ReleaseAndFadeUp()
        {
            if (phase == ShowcasePhase.Hidden) return;
            phase = ShowcasePhase.FadingUp;
            timer = 0f;
        }

        public void Hide()
        {
            phase = ShowcasePhase.Hidden;
            if (weaponRenderer != null)
            {
                weaponRenderer.enabled = false;
            }
            StopActiveSummonVfx();
        }

        private void StopActiveSummonVfx()
        {
            if (activeSummonVfx != null && activeSummonVfx.IsPlaying && activeSummonVfx.PlaybackId == activeSummonVfxId)
            {
                activeSummonVfx.Stop();
            }
            activeSummonVfx = null;
            activeSummonVfxId = 0;
        }

        private void Update()
        {
            if (phase == ShowcasePhase.Hidden || weaponRenderer == null) return;

            timer += Time.deltaTime;
            if (phase == ShowcasePhase.Holding)
            {
                float pulse = 1f + Mathf.Sin(timer * 6f) * 0.04f;
                weaponRenderer.transform.localScale = Vector3.one * (normalizedBaseScale * pulse);
                if (timer >= holdDuration)
                {
                    ReleaseAndFadeUp();
                }
            }
            else if (phase == ShowcasePhase.FadingUp)
            {
                float t = fadeDuration > 0f ? Mathf.Clamp01(timer / fadeDuration) : 1f;
                weaponRenderer.transform.position = startWorldPos + Vector3.up * (0.65f * t);
                Color c = Color.white;
                c.a = 1f - t;
                weaponRenderer.color = c;

                if (t >= 1f)
                {
                    Hide();
                }
            }
        }
    }
}
