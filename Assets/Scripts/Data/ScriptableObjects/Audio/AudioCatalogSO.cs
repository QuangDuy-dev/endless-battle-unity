using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.Audio
{
    [Serializable]
    public class SfxEntry
    {
        public string id;
        public AudioClip clip;
        public float volumeScale = 1f;
        public float cooldownOverride = -1f;
        public float pitchJitterOverride = -1f;
    }

    [Serializable]
    public class ElementalSfxEntry
    {
        public ElementalType element;
        public AudioClip clip;
        public float volumeScale = 1f;
    }

    /// <summary>
    /// Data-driven audio catalog mapping SFX IDs and ElementalTypes to imported AudioClips.
    /// Zero hardcoded switch statements on weapon or monster names.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioCatalog", menuName = "EndlessBattle/Audio/Audio Catalog")]
    public class AudioCatalogSO : ScriptableObject
    {
        [Header("Shared BGM Tracks")]
        [SerializeField] private AudioClip mainMenuBgm;
        [SerializeField] private AudioClip bossBgm;

        [Header("SFX Entries (Data-Driven ID Lookup)")]
        [SerializeField] private List<SfxEntry> sfxEntries = new List<SfxEntry>();

        [Header("Elemental Cast SFX")]
        [SerializeField] private List<ElementalSfxEntry> elementalSfxEntries = new List<ElementalSfxEntry>();

        private Dictionary<string, SfxEntry> sfxCache;
        private Dictionary<ElementalType, ElementalSfxEntry> elementalCache;

        public AudioClip MainMenuBgm => mainMenuBgm;
        public AudioClip BossBgm => bossBgm;
        public IReadOnlyList<SfxEntry> SfxEntries => sfxEntries;
        public IReadOnlyList<ElementalSfxEntry> ElementalSfxEntries => elementalSfxEntries;

        private void OnEnable()
        {
            InvalidateCaches();
        }

        public void InvalidateCaches()
        {
            sfxCache = null;
            elementalCache = null;
        }

        public void Configure(
            AudioClip menuBgm,
            AudioClip battleBossBgm,
            List<SfxEntry> sfx,
            List<ElementalSfxEntry> elementalSfx)
        {
            mainMenuBgm = menuBgm;
            bossBgm = battleBossBgm;
            sfxEntries = sfx ?? new List<SfxEntry>();
            elementalSfxEntries = elementalSfx ?? new List<ElementalSfxEntry>();
            InvalidateCaches();
        }

        public bool TryGetSfx(string id, out SfxEntry entry)
        {
            entry = null;
            if (string.IsNullOrEmpty(id)) return false;

            if (sfxCache == null)
            {
                sfxCache = new Dictionary<string, SfxEntry>(StringComparer.OrdinalIgnoreCase);
                if (sfxEntries != null)
                {
                    for (int i = 0; i < sfxEntries.Count; i++)
                    {
                        var e = sfxEntries[i];
                        if (e != null && !string.IsNullOrEmpty(e.id))
                        {
                            sfxCache[e.id] = e;
                        }
                    }
                }
            }

            return sfxCache.TryGetValue(id, out entry) && entry != null;
        }

        public bool TryGetElementalSfx(ElementalType element, out ElementalSfxEntry entry)
        {
            entry = null;
            if (element == ElementalType.None) return false;

            if (elementalCache == null)
            {
                elementalCache = new Dictionary<ElementalType, ElementalSfxEntry>();
                if (elementalSfxEntries != null)
                {
                    for (int i = 0; i < elementalSfxEntries.Count; i++)
                    {
                        var e = elementalSfxEntries[i];
                        if (e != null && e.element != ElementalType.None)
                        {
                            elementalCache[e.element] = e;
                        }
                    }
                }
            }

            return elementalCache.TryGetValue(element, out entry) && entry != null;
        }
    }
}
