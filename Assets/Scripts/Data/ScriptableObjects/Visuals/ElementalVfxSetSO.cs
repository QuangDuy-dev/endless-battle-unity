using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Visuals;

namespace EndlessBattle.Data.ScriptableObjects.Visuals
{
    [Serializable]
    public struct ElementalVfxVariant
    {
        public ElementalType Element;
        public VfxPlaybackInstance Prefab;
    }

    /// <summary>
    /// Reusable Data-Driven container mapping each ElementalType to its pre-baked,
    /// multi-palette PixelFX prefab (exported by `pixelfx-skill-forge`).
    /// Multiple weapons sharing the same attack silhouette can reuse one ElementalVfxSetSO
    /// with zero C# code changes and zero runtime recolor shader distortion.
    /// </summary>
    [CreateAssetMenu(fileName = "VfxSet_New", menuName = "EndlessBattle/Visuals/ElementalVfxSet")]
    public class ElementalVfxSetSO : ScriptableObject
    {
        [SerializeField] private string setId = "SwordSlash";
        [SerializeField] private VfxPlaybackInstance defaultPrefab;
        [SerializeField] private List<ElementalVfxVariant> variants = new List<ElementalVfxVariant>();

        public string SetId => setId;
        public VfxPlaybackInstance DefaultPrefab => defaultPrefab;
        public IReadOnlyList<ElementalVfxVariant> Variants => variants;

        public VfxPlaybackInstance ResolvePrefab(ElementalType element)
        {
            if (variants != null)
            {
                for (int i = 0; i < variants.Count; i++)
                {
                    if (variants[i].Element == element && variants[i].Prefab != null)
                    {
                        return variants[i].Prefab;
                    }
                }
            }
            return defaultPrefab;
        }
    }
}
