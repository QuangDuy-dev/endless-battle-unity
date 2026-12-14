using UnityEngine;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Visuals
{
    public static class PixelFxPaletteMapper
    {
        public static readonly Color FirePrimary = new Color(1.0f, 0.42f, 0.16f);      // Bright Ember Orange
        public static readonly Color WaterPrimary = new Color(0.22f, 0.84f, 1.0f);     // Bright Sky Cyan
        public static readonly Color EarthPrimary = new Color(0.95f, 0.64f, 0.30f);    // Bright Ochre Amber
        public static readonly Color LightningPrimary = new Color(0.88f, 0.68f, 1.0f); // High-Contrast Electric Violet
        public static readonly Color NaturePrimary = new Color(0.36f, 0.95f, 0.42f);   // Bright Emerald Green
        public static readonly Color NeutralPrimary = new Color(0.9f, 0.9f, 0.92f);
        public static readonly Color TrueDamageColor = new Color(1.0f, 0.88f, 0.2f); // Golden Yellow for True Damage

        public static Color GetElementColor(ElementalType element)
        {
            switch (element)
            {
                case ElementalType.Fire:
                    return FirePrimary;
                case ElementalType.Water:
                    return WaterPrimary;
                case ElementalType.Earth:
                    return EarthPrimary;
                case ElementalType.Lightning:
                    return LightningPrimary;
                case ElementalType.Nature:
                    return NaturePrimary;
                default:
                    return NeutralPrimary;
            }
        }

        public static string GetElementNameVi(ElementalType element)
        {
            switch (element)
            {
                case ElementalType.Fire:
                    return "Hỏa";
                case ElementalType.Water:
                    return "Thủy";
                case ElementalType.Earth:
                    return "Thổ";
                case ElementalType.Lightning:
                    return "Lôi";
                case ElementalType.Nature:
                    return "Mộc";
                default:
                    return "Vô Hệ";
            }
        }

        /// <summary>
        /// Returns a 3-stop PixelFX luminance palette ramp (Dark Edge, Primary Mid, Hot Bright Core)
        /// so any weapon VFX silhouette (Sword Slash, Sky Strike, Projectile, etc.) can be recolored
        /// cleanly into any rolled element without changing its attack shape.
        /// </summary>
        public static bool TryGetElementPalette(ElementalType element, out Color dark, out Color mid, out Color core)
        {
            switch (element)
            {
                case ElementalType.Fire:
                    dark = new Color(0.58f, 0.08f, 0.04f, 1f);
                    mid  = new Color(1.00f, 0.40f, 0.08f, 1f);
                    core = new Color(1.00f, 0.95f, 0.68f, 1f);
                    return true;
                case ElementalType.Water:
                    dark = new Color(0.05f, 0.26f, 0.62f, 1f);
                    mid  = new Color(0.16f, 0.78f, 1.00f, 1f);
                    core = new Color(0.86f, 0.99f, 1.00f, 1f);
                    return true;
                case ElementalType.Earth:
                    dark = new Color(0.36f, 0.20f, 0.08f, 1f);
                    mid  = new Color(0.92f, 0.60f, 0.22f, 1f);
                    core = new Color(1.00f, 0.92f, 0.66f, 1f);
                    return true;
                case ElementalType.Lightning:
                    dark = new Color(0.30f, 0.10f, 0.62f, 1f);
                    mid  = new Color(0.78f, 0.48f, 1.00f, 1f);
                    core = new Color(1.00f, 0.98f, 0.80f, 1f);
                    return true;
                case ElementalType.Nature:
                    dark = new Color(0.06f, 0.36f, 0.14f, 1f);
                    mid  = new Color(0.28f, 0.92f, 0.36f, 1f);
                    core = new Color(0.88f, 1.00f, 0.72f, 1f);
                    return true;
                default:
                    dark = Color.black;
                    mid  = Color.white;
                    core = Color.white;
                    return false;
            }
        }
    }
}
