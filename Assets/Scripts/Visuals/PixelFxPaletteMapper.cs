using UnityEngine;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Visuals
{
    public static class PixelFxPaletteMapper
    {
        public static readonly Color FirePrimary = new Color(1.0f, 0.27f, 0.0f); // #FF4500
        public static readonly Color WaterPrimary = new Color(0.0f, 0.75f, 1.0f); // #00BFFF
        public static readonly Color EarthPrimary = new Color(0.82f, 0.41f, 0.12f); // #D2691E
        public static readonly Color LightningPrimary = new Color(0.65f, 0.25f, 1.0f); // #A640FF
        public static readonly Color NaturePrimary = new Color(0.2f, 0.82f, 0.2f); // #33D133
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
    }
}
