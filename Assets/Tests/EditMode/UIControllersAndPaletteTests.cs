using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Visuals;
using EndlessBattle.UI.Windows;

namespace EndlessBattle.Tests.EditMode
{
    public class UIControllersAndPaletteTests
    {
        [Test]
        public void PixelFxPaletteMapper_ReturnsCorrectElementColors()
        {
            var fireColor = PixelFxPaletteMapper.GetElementColor(ElementalType.Fire);
            var waterColor = PixelFxPaletteMapper.GetElementColor(ElementalType.Water);
            var lightningColor = PixelFxPaletteMapper.GetElementColor(ElementalType.Lightning);
            var earthColor = PixelFxPaletteMapper.GetElementColor(ElementalType.Earth);
            var natureColor = PixelFxPaletteMapper.GetElementColor(ElementalType.Nature);

            Assert.AreEqual(PixelFxPaletteMapper.FirePrimary, fireColor);
            Assert.AreEqual(PixelFxPaletteMapper.WaterPrimary, waterColor);
            Assert.AreEqual(PixelFxPaletteMapper.LightningPrimary, lightningColor);
            Assert.AreEqual(PixelFxPaletteMapper.EarthPrimary, earthColor);
            Assert.AreEqual(PixelFxPaletteMapper.NaturePrimary, natureColor);
        }

        [Test]
        public void DualModeWindowManager_TogglesMiniBarModeCorrectly()
        {
            var go = new GameObject("WindowManager");
            var winMgr = go.AddComponent<DualModeWindowManager>();

            bool eventFired = false;
            bool receivedMode = false;
            winMgr.OnDisplayModeChanged += (mode) =>
            {
                eventFired = true;
                receivedMode = mode;
            };

            Assert.IsFalse(winMgr.IsMiniBarMode);

            winMgr.ToggleMode();
            Assert.IsTrue(winMgr.IsMiniBarMode);
            Assert.IsTrue(eventFired);
            Assert.IsTrue(receivedMode);

            winMgr.ToggleMode();
            Assert.IsFalse(winMgr.IsMiniBarMode);
            Assert.IsFalse(receivedMode);

            Object.DestroyImmediate(go);
        }
    }
}
