using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.Visuals
{
    [Serializable]
    public struct ElementVisualEntry
    {
        public ElementalType element;
        public string displayName;
        public Sprite icon;
        public Color tintColor;
    }

    [CreateAssetMenu(fileName = "ElementVisualRegistry", menuName = "EndlessBattle/Visuals/ElementVisualRegistry")]
    public class ElementVisualRegistrySO : ScriptableObject
    {
        [SerializeField] private List<ElementVisualEntry> entries = new List<ElementVisualEntry>();
        [SerializeField] private string neutralDisplayName = "Vô Hệ";
        [SerializeField] private Color neutralTintColor = new Color(0.75f, 0.72f, 0.66f, 1f);

        private Dictionary<ElementalType, ElementVisualEntry> lookup;

        private void EnsureLookup()
        {
            if (lookup != null && lookup.Count == entries.Count) return;
            lookup = new Dictionary<ElementalType, ElementVisualEntry>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                lookup[entries[i].element] = entries[i];
            }
        }

        private void OnValidate()
        {
            lookup = null;
        }

        public bool TryGetEntry(ElementalType element, out ElementVisualEntry entry)
        {
            EnsureLookup();
            return lookup.TryGetValue(element, out entry);
        }

        public Sprite GetIcon(ElementalType element)
        {
            return TryGetEntry(element, out var entry) ? entry.icon : null;
        }

        public string GetDisplayName(ElementalType element)
        {
            if (element == ElementalType.None) return neutralDisplayName;
            return TryGetEntry(element, out var entry) && !string.IsNullOrEmpty(entry.displayName)
                ? entry.displayName
                : element.ToString();
        }

        public Color GetTintColor(ElementalType element)
        {
            if (element == ElementalType.None) return neutralTintColor;
            return TryGetEntry(element, out var entry) ? entry.tintColor : neutralTintColor;
        }

        public void SetEntries(List<ElementVisualEntry> newEntries)
        {
            entries = newEntries ?? new List<ElementVisualEntry>();
            lookup = null;
        }
    }
}
