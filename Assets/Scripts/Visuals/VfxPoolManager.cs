using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.Skills;

namespace EndlessBattle.Visuals
{
    [Serializable]
    public struct VfxPrefabEntry
    {
        public string Key;
        public VfxPlaybackInstance Prefab;
    }

    /// <summary>
    /// Zero-GC ObjectPool manager for elemental and combat VFX prefabs.
    /// Listens to CombatEventBus.SkillHitLanded and StateApplied to spawn pooled VFX at target positions.
    /// </summary>
    public class VfxPoolManager : MonoBehaviour
    {
        [SerializeField] private VfxPrefabEntry[] vfxPrefabs;
        [SerializeField] private int prewarmCountPerKey = 4;

        private readonly Dictionary<string, VfxPlaybackInstance> prefabLookup = new Dictionary<string, VfxPlaybackInstance>();
        private readonly Dictionary<string, Queue<VfxPlaybackInstance>> pools = new Dictionary<string, Queue<VfxPlaybackInstance>>();
        private readonly Action<string, VfxPlaybackInstance> cachedReturnAction;

        public VfxPoolManager()
        {
            cachedReturnAction = ReturnToPool;
        }

        private void Awake()
        {
            InitializePools();
        }

        private void OnEnable()
        {
            CombatEventBus.SkillHitLanded += HandleSkillHitLanded;
            CombatEventBus.StateApplied += HandleStateApplied;
        }

        private void OnDisable()
        {
            CombatEventBus.SkillHitLanded -= HandleSkillHitLanded;
            CombatEventBus.StateApplied -= HandleStateApplied;
        }

        public void InitializePools()
        {
            prefabLookup.Clear();
            pools.Clear();

            if (vfxPrefabs == null) return;

            for (int i = 0; i < vfxPrefabs.Length; i++)
            {
                var entry = vfxPrefabs[i];
                if (string.IsNullOrEmpty(entry.Key) || entry.Prefab == null) continue;

                prefabLookup[entry.Key] = entry.Prefab;
                var queue = new Queue<VfxPlaybackInstance>(prewarmCountPerKey);
                for (int j = 0; j < prewarmCountPerKey; j++)
                {
                    var inst = Instantiate(entry.Prefab, transform);
                    inst.gameObject.SetActive(false);
                    queue.Enqueue(inst);
                }
                pools[entry.Key] = queue;
            }
        }

        public void RegisterPrefab(string key, VfxPlaybackInstance prefab)
        {
            if (string.IsNullOrEmpty(key) || prefab == null) return;
            prefabLookup[key] = prefab;
            if (!pools.ContainsKey(key))
            {
                pools[key] = new Queue<VfxPlaybackInstance>();
            }
        }

        public VfxPlaybackInstance SpawnVfx(string key, Vector3 worldPos, Color tint, float scale = 1.5f, bool flipX = false, int sortingOrder = 25, ElementalType paletteElement = ElementalType.None)
        {
            if (string.IsNullOrEmpty(key) || !prefabLookup.TryGetValue(key, out var prefab))
            {
                return null;
            }

            if (!pools.TryGetValue(key, out var queue))
            {
                queue = new Queue<VfxPlaybackInstance>();
                pools[key] = queue;
            }

            VfxPlaybackInstance inst = queue.Count > 0 ? queue.Dequeue() : Instantiate(prefab, transform);
            inst.Play(worldPos, tint, scale, flipX, key, cachedReturnAction, sortingOrder, paletteElement);
            return inst;
        }

        private void ReturnToPool(string key, VfxPlaybackInstance instance)
        {
            if (instance == null || string.IsNullOrEmpty(key)) return;
            if (!pools.TryGetValue(key, out var queue))
            {
                queue = new Queue<VfxPlaybackInstance>();
                pools[key] = queue;
            }
            queue.Enqueue(instance);
        }

        public VfxPlaybackInstance SpawnSkillDeliveryVfx(SkillDefinitionSO skill, Vector3 worldPos, Color tint, float scale = 1.55f, bool flipX = false, int sortingOrder = 28, ElementalType effectiveElement = ElementalType.None)
        {
            ElementalType resolvedElem = effectiveElement != ElementalType.None
                ? effectiveElement
                : (skill != null ? skill.ElementalType : ElementalType.None);

            // 1. Priority 1: Pre-baked ElementalVfxSetSO (100% pixel-authentic PixelFX variant — untinted Color.white!)
            if (skill != null && skill.VisualAudio != null && skill.VisualAudio.DeliveryVfxSet != null)
            {
                var variantPrefab = skill.VisualAudio.DeliveryVfxSet.ResolvePrefab(resolvedElem);
                if (variantPrefab != null)
                {
                    return SpawnPrefabDirect(variantPrefab, worldPos, Color.white, scale, flipX, sortingOrder);
                }
            }

            // 2. Priority 2: Direct single DeliveryVfxPrefab (fixed-element / unique weapon)
            if (skill != null && skill.VisualAudio != null && skill.VisualAudio.DeliveryVfxPrefab != null)
            {
                return SpawnPrefabDirect(skill.VisualAudio.DeliveryVfxPrefab, worldPos, tint, scale, flipX, sortingOrder);
            }

            // 3. Fallback pool key
            return SpawnVfx(ResolveSkillVfxKey(skill, resolvedElem), worldPos, tint, scale, flipX, sortingOrder);
        }

        public VfxPlaybackInstance SpawnPrefabDirect(VfxPlaybackInstance prefab, Vector3 worldPos, Color tint, float scale = 1.5f, bool flipX = false, int sortingOrder = 26, ElementalType paletteElement = ElementalType.None)
        {
            if (prefab == null) return null;
            string key = $"prefab_{prefab.name}";
            if (!prefabLookup.ContainsKey(key))
            {
                RegisterPrefab(key, prefab);
            }
            return SpawnVfx(key, worldPos, tint, scale, flipX, sortingOrder, paletteElement);
        }

        private void HandleSkillHitLanded(SkillHitContext ctx)
        {
            if (ctx.Target is not Component targetComp) return;

            // Main weapon/skill sweep VFX is owned by SkillDeliveryVfxDirector.
            // Here we spawn either the weapon's direct ImpactVfxPrefab (if bound) or a compact crisp hitspark.
            Vector3 pos = targetComp is CombatEntity targetEntity
                ? targetEntity.GetCenterPosition()
                : targetComp.transform.position + Vector3.up * 0.75f;
            ElementalType elem = ctx.DamageResult.ElementalType;
            Color tint = elem != ElementalType.None ? PixelFxPaletteMapper.GetElementColor(elem) : Color.white;
            bool flip = ctx.Caster is CombatEntity casterEntity && !casterEntity.IsPlayerSide;

            if (ctx.Skill is SkillDefinitionSO skillDef && skillDef.VisualAudio != null)
            {
                if (skillDef.VisualAudio.ImpactVfxSet != null)
                {
                    var impactVariant = skillDef.VisualAudio.ImpactVfxSet.ResolvePrefab(elem);
                    if (impactVariant != null)
                    {
                        SpawnPrefabDirect(impactVariant, pos, Color.white, ctx.DamageResult.IsCrit ? 0.75f : 0.52f, flip, 26);
                        return;
                    }
                }
                if (skillDef.VisualAudio.ImpactVfxPrefab != null)
                {
                    SpawnPrefabDirect(skillDef.VisualAudio.ImpactVfxPrefab, pos, tint, ctx.DamageResult.IsCrit ? 0.75f : 0.52f, flip, 26);
                    return;
                }
            }

            string key = prefabLookup.ContainsKey("hitspark") ? "hitspark" : "damagespark";
            SpawnVfx(key, pos, tint, ctx.DamageResult.IsCrit ? 0.65f : 0.45f, flip, 26);
        }

        private void HandleStateApplied(StateEventContext ctx)
        {
            if (ctx.Target is not Component targetComp) return;

            string key = "hitspark";
            if (!string.IsNullOrEmpty(ctx.StateId))
            {
                string lower = ctx.StateId.ToLowerInvariant();
                if (lower.Contains("shield")) key = "shieldaura";
                else if (lower.Contains("meteor")) key = "meteorimpact";
                else if (lower.Contains("burn") || lower.Contains("fire")) key = "fire";
                else if (lower.Contains("freeze") || lower.Contains("water")) key = "water";
            }

            if (prefabLookup.ContainsKey(key))
            {
                SpawnVfx(key, targetComp.transform.position, Color.white, 1.4f, false, 25);
            }
        }

        public static string ResolveSkillVfxKey(SkillDefinitionSO skill, ElementalType elementOverride = ElementalType.None)
        {
            if (skill == null) return "swordslash";
            ElementalType elem = elementOverride != ElementalType.None ? elementOverride : skill.ElementalType;
            return ResolveVfxKey(skill, elem, DamageType.Physical);
        }

        public static string ResolveElementKey(ElementalType elem)
        {
            switch (elem)
            {
                case ElementalType.Fire: return "fire";
                case ElementalType.Water: return "water";
                case ElementalType.Earth: return "earth";
                case ElementalType.Lightning: return "electric";
                case ElementalType.Nature: return "leaf";
                default: return string.Empty;
            }
        }

        private static string ResolveVfxKey(SkillDefinitionSO skill, ElementalType elem, DamageType dmgType)
        {
            if (dmgType == DamageType.TrueDamage) return "meteorimpact";

            // Data-driven enum mapping takes priority so rolled weapon elements always switch VFX cleanly.
            string elemKey = ResolveElementKey(elem);
            if (!string.IsNullOrEmpty(elemKey))
            {
                return elemKey;
            }

            return dmgType == DamageType.Physical ? "swordslash" : "hitspark";
        }
    }
}
