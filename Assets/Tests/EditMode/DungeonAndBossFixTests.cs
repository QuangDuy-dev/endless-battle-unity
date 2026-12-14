using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Progression;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.Skills.Deliveries;
using EndlessBattle.UI.Windows;
using EndlessBattle.Visuals;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class DungeonAndBossFixTests
    {
        private readonly List<Object> cleanup = new List<Object>();

        [TearDown]
        public void Teardown()
        {
            for (int i = cleanup.Count - 1; i >= 0; i--)
            {
                if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
            }
            cleanup.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            cleanup.Add(obj);
            return obj;
        }

        [Test]
        public void RoundDataSO_StoresDistinctDungeonTitle_Description_AndRecommendedLevel()
        {
            var r1 = Track(ScriptableObject.CreateInstance<RoundDataSO>());
            var r2 = Track(ScriptableObject.CreateInstance<RoundDataSO>());

            r1.ConfigureDungeonMeta("Hầm Ngục Thử Thách I", "Boss Rush cấp 30.", 30);
            r2.ConfigureDungeonMeta("Tháp Huyền Bí II", "Boss Rush cấp 60.", 60);

            Assert.AreEqual("Hầm Ngục Thử Thách I", r1.RoundDisplayName);
            Assert.AreEqual("Boss Rush cấp 30.", r1.DungeonDescription);
            Assert.AreEqual(30, r1.RecommendedHeroLevel);

            Assert.AreEqual("Tháp Huyền Bí II", r2.RoundDisplayName);
            Assert.AreEqual("Boss Rush cấp 60.", r2.DungeonDescription);
            Assert.AreEqual(60, r2.RecommendedHeroLevel);
        }

        [Test]
        public void InstantAuraDeliverySO_TryBuildCastSweep_CentersOnBodyAndScalesWithHeight()
        {
            var go = Track(new GameObject("HeroAuraTest"));
            var sr = go.AddComponent<SpriteRenderer>();
            var anchors = go.AddComponent<EntityVisualAnchors>();
            var entity = go.AddComponent<CombatEntity>();

            // Feet at y=0.0, Center at y=1.3, Head at y=2.6 (visual height = 2.6)
            anchors.SetMeasuredLocalBounds(0f, 0f, 1.3f, 2.6f);

            var delivery = Track(ScriptableObject.CreateInstance<InstantAuraDeliverySO>());
            var skill = Track(ScriptableObject.CreateInstance<SkillDefinitionSO>());
            skill.SetRuntimeValues("skill_shield", "Shield", 0.5f, 3.0f, null, delivery, null);

            bool ok = delivery.TryBuildCastSweep(entity, new List<CombatEntity> { entity }, skill, out var sweep);
            Assert.IsTrue(ok);
            Assert.AreEqual(anchors.GetCenterPosition().y, sweep.StartPos.y, 0.001f);
            Assert.AreEqual(anchors.GetCenterPosition().x, sweep.StartPos.x, 0.001f);
            Assert.AreEqual(1.65f, sweep.Scale, 0.001f);
        }

        [Test]
        public void VfxPlaybackInstance_AlignVisualCenterTo_ShiftsBottomCenterSpriteToTargetCenter()
        {
            var go = Track(new GameObject("VfxAlignTest"));
            var sr = go.AddComponent<SpriteRenderer>();
            var vfx = go.AddComponent<VfxPlaybackInstance>();

            // 64x64 @ 32 PPU -> local size (2.0, 2.0), BottomCenter pivot (0.5, 0) -> bounds.center.y = +1.0
            var tex = Track(new Texture2D(64, 64, TextureFormat.RGBA32, false));
            var spr = Track(Sprite.Create(tex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0f), 32f));
            vfx.Configure(new[] { spr }, 16f, false);

            Vector3 targetCenter = new Vector3(-1.85f, -2.45f, 0f);
            vfx.Play(targetCenter, Color.white, 2.0f, false, "test_aura", null);
            vfx.AlignVisualCenterTo(targetCenter);

            // At scale 2.0, bounds.center.y = 1.0 * 2.0 = 2.0 -> transform.position.y must shift down by 2.0
            Assert.AreEqual(-1.85f, go.transform.position.x, 0.001f);
            Assert.AreEqual(-4.45f, go.transform.position.y, 0.001f);
            Assert.AreEqual(targetCenter.y, sr.bounds.center.y, 0.001f);
        }

        [Test]
        public void DungeonMenuUI_DynamicBanners_AndTwoViewToggle_WorkForNDungeons()
        {
            var root = Track(new GameObject("DungeonMenuHost"));
            var modalRoot = new GameObject("ModalRoot");
            modalRoot.transform.SetParent(root.transform, false);

            var bannerSection = new GameObject("BannerListSection");
            bannerSection.transform.SetParent(modalRoot.transform, false);
            var content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(bannerSection.transform, false);

            var tplGo = new GameObject("BannerTemplate", typeof(RectTransform), typeof(Image), typeof(Button));
            tplGo.transform.SetParent(content.transform, false);
            var tplTxtGo = new GameObject("Label", typeof(RectTransform));
            tplTxtGo.transform.SetParent(tplGo.transform, false);
            tplTxtGo.AddComponent<TextMeshProUGUI>();
            var tplBtn = tplGo.GetComponent<Button>();

            var detailsSection = new GameObject("PopulatedDetailsSection");
            detailsSection.transform.SetParent(modalRoot.transform, false);
            var titleTxtGo = new GameObject("Title", typeof(RectTransform));
            titleTxtGo.transform.SetParent(detailsSection.transform, false);
            var titleTxt = titleTxtGo.AddComponent<TextMeshProUGUI>();
            var descTxtGo = new GameObject("Desc", typeof(RectTransform));
            descTxtGo.transform.SetParent(detailsSection.transform, false);
            var descTxt = descTxtGo.AddComponent<TextMeshProUGUI>();

            var dUi = root.AddComponent<DungeonMenuUI>();
            // Wire serialized fields via UnityEditor.SerializedObject (EditMode test)
            var so = new UnityEditor.SerializedObject(dUi);
            so.FindProperty("modalRoot").objectReferenceValue = modalRoot;
            so.FindProperty("bannerListSection").objectReferenceValue = bannerSection;
            so.FindProperty("populatedDetailsSection").objectReferenceValue = detailsSection;
            so.FindProperty("listContainer").objectReferenceValue = content.transform;
            so.FindProperty("bannerItemTemplate").objectReferenceValue = tplBtn;
            so.FindProperty("dungeonTitleText").objectReferenceValue = titleTxt;
            so.FindProperty("dungeonDescText").objectReferenceValue = descTxt;
            so.ApplyModifiedPropertiesWithoutUndo();

            var d1 = Track(ScriptableObject.CreateInstance<RoundDataSO>());
            d1.ConfigureDungeonMeta("Phụ Bản 1", "Mô tả 1", 30);
            var d2 = Track(ScriptableObject.CreateInstance<RoundDataSO>());
            d2.ConfigureDungeonMeta("Phụ Bản 2", "Mô tả 2", 60);
            var d3 = Track(ScriptableObject.CreateInstance<RoundDataSO>());
            d3.ConfigureDungeonMeta("Phụ Bản 3", "Mô tả 3", 90);

            dUi.SetDungeonRoundsForTesting(new[] { d1, d2, d3 });
            dUi.OpenModal(reloadFromResources: false);

            // View 1: 3 dynamic banners visible, details hidden
            Assert.IsTrue(dUi.IsBannerListVisible);
            Assert.IsFalse(dUi.IsDetailsVisible);
            Assert.AreEqual(3, dUi.SpawnedBanners.Count);

            // Click banner 2 -> View 2 visible with distinct title/desc
            dUi.OpenDungeonDetails(1);
            Assert.IsFalse(dUi.IsBannerListVisible);
            Assert.IsTrue(dUi.IsDetailsVisible);
            Assert.AreEqual("Phụ Bản 2", titleTxt.text);
            StringAssert.Contains("Mô tả 2", descTxt.text);

            // Back to list -> View 1 visible again
            dUi.ShowBannerListView();
            Assert.IsTrue(dUi.IsBannerListVisible);
            Assert.IsFalse(dUi.IsDetailsVisible);

            Time.timeScale = 1f;
        }
    }
}
