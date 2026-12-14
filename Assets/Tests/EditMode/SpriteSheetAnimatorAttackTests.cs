using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.Skills.Impacts;
using EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters;
using EndlessBattle.Visuals;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class SpriteSheetAnimatorAttackTests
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

        private Sprite[] CreateDummyFrames(string prefix, int count)
        {
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                var tex = Track(new Texture2D(4, 4, TextureFormat.RGBA32, false));
                var spr = Track(Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0f), 32f));
                spr.name = $"{prefix}_{i}";
                frames[i] = spr;
            }
            return frames;
        }

        private SpriteSheetAnimator CreateAnimator(
            out SpriteRenderer sr,
            out Sprite[] idle,
            out Sprite[] walk,
            out Sprite[] attack,
            out Sprite[] attackDefense,
            out Sprite[] death,
            bool withCombatEntity,
            out CombatEntity entity)
        {
            var go = Track(new GameObject("TestUnit"));
            entity = withCombatEntity ? go.AddComponent<CombatEntity>() : null;
            var visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(go.transform, false);
            sr = visualGo.AddComponent<SpriteRenderer>();

            var anim = go.AddComponent<SpriteSheetAnimator>();
            idle = CreateDummyFrames("Idle", 2);
            walk = CreateDummyFrames("Walk", 2);
            attack = CreateDummyFrames("Attack", 4);
            attackDefense = CreateDummyFrames("AttackDef", 3);
            death = CreateDummyFrames("Death", 2);

            anim.SetClips(idle, walk, attack, null, death);
            anim.SetAttackDefenseClip(attackDefense);
            if (entity != null)
            {
                anim.RebindCombatEntity(entity);
            }
            return anim;
        }

        [Test]
        public void Play_Attack_EntersAttack_AdvancesFrames_AndReturnsToIdleWhenFinished()
        {
            var anim = CreateAnimator(out var sr, out var idle, out _, out var attack, out _, out _, false, out _);

            anim.Play(CharacterAnimState.Attack, restart: true);
            Assert.AreEqual(CharacterAnimState.Attack, anim.CurrentState);
            Assert.AreEqual(attack[0], sr.sprite);

            // Default attackFps is 14f -> frameDur ~= 0.0714s
            anim.StepAnimation(0.08f);
            Assert.AreEqual(CharacterAnimState.Attack, anim.CurrentState);
            Assert.AreEqual(attack[1], sr.sprite);

            anim.StepAnimation(0.08f);
            Assert.AreEqual(attack[2], sr.sprite);

            anim.StepAnimation(0.08f);
            Assert.AreEqual(attack[3], sr.sprite);

            // Final frame completion returns to Idle
            anim.StepAnimation(0.08f);
            Assert.AreEqual(CharacterAnimState.Idle, anim.CurrentState);
            Assert.AreEqual(idle[0], sr.sprite);
        }

        [Test]
        public void PlayAttack_WhileMoving_DoesNotGetOverriddenByWalk_AndReturnsToWalkWhenFinished()
        {
            var anim = CreateAnimator(out var sr, out _, out var walk, out var attack, out _, out _, false, out _);
            anim.SetMoving(true);

            anim.PlayAttack(useDefenseClip: false, desiredDuration: 0.5f);
            // 4 frames / 0.5s = 8 fps -> clamped [8, 16] = 8 fps -> 0.125s/frame
            Assert.AreEqual(CharacterAnimState.Attack, anim.CurrentState);
            Assert.AreEqual(attack[0], sr.sprite);

            anim.StepAnimation(0.13f);
            Assert.AreEqual(CharacterAnimState.Attack, anim.CurrentState);
            Assert.AreEqual(attack[1], sr.sprite);

            anim.StepAnimation(0.13f);
            Assert.AreEqual(CharacterAnimState.Attack, anim.CurrentState);
            Assert.AreEqual(attack[2], sr.sprite);

            anim.StepAnimation(0.13f);
            Assert.AreEqual(CharacterAnimState.Attack, anim.CurrentState);
            Assert.AreEqual(attack[3], sr.sprite);

            anim.StepAnimation(0.13f);
            Assert.AreEqual(CharacterAnimState.Walk, anim.CurrentState);
            Assert.AreEqual(walk[0], sr.sprite);
        }

        [Test]
        public void PlayAttack_DefenseClip_SelectsAttackDefenseWhenPresent_AndFallsBackToAttackWhenEmpty()
        {
            var anim = CreateAnimator(out var sr, out _, out _, out var attack, out var attackDefense, out _, false, out _);

            anim.PlayAttack(useDefenseClip: true);
            Assert.AreEqual(CharacterAnimState.AttackDefense, anim.CurrentState);
            Assert.AreEqual(attackDefense[0], sr.sprite);

            // Clear defense clip -> must fall back to Attack
            anim.SetAttackDefenseClip(null);
            anim.PlayAttack(useDefenseClip: true);
            Assert.AreEqual(CharacterAnimState.Attack, anim.CurrentState);
            Assert.AreEqual(attack[0], sr.sprite);
        }

        [Test]
        public void SkillQueue_OnCastStarted_TriggersAttack_AndAttackDefenseForSelfOrShieldSkill()
        {
            var fieldGo = Track(new GameObject("Field"));
            var field = fieldGo.AddComponent<BattleFieldManager>();
            field.SetupDefaultSlots();

            var anim = CreateAnimator(out var sr, out _, out _, out var attack, out var attackDefense, out _, true, out var hero);
            hero.InitializeAsHero(field);
            field.AssignPlayerEntity(PlayerSlotType.P_Center, hero);
            anim.RebindCombatEntity(hero);

            // 1. Self/Shield skill triggers AttackDefense
            var selfFilter = Track(ScriptableObject.CreateInstance<SelfFilterSO>());
            var shieldImpact = Track(ScriptableObject.CreateInstance<ShieldImpactSO>());
            var defSkill = Track(ScriptableObject.CreateInstance<SkillDefinitionSO>());
            defSkill.SetRuntimeValues(
                "skill_guard",
                "Guard Stance",
                0.4f,
                2.0f,
                selfFilter,
                null,
                new List<ImpactActionSO> { shieldImpact });

            hero.SkillQueue.Clear();
            hero.SkillQueue.RegisterSkill(defSkill);
            hero.SkillQueue.Tick(0.01f);

            Assert.AreEqual(CharacterAnimState.AttackDefense, anim.CurrentState);
            Assert.AreEqual(attackDefense[0], sr.sprite);

            // 2. Offensive skill triggers Attack
            var offSkill = Track(ScriptableObject.CreateInstance<SkillDefinitionSO>());
            var enemyFilter = Track(ScriptableObject.CreateInstance<TierRestrictedFilterSO>());
            enemyFilter.Configure(true, true, true);
            offSkill.SetRuntimeValues(
                "skill_slash",
                "Slash",
                0.4f,
                2.0f,
                enemyFilter,
                null,
                new List<ImpactActionSO>());

            var monData = Track(ScriptableObject.CreateInstance<EndlessBattle.Data.ScriptableObjects.Monsters.MonsterDataSO>());
            monData.SetRuntimeValues("mon_dummy", "Dummy", 100f, 10f, 10f, 5f, 5f, ElementalType.None, BodySize.Size1x1, SlotTier.Ground, false);
            field.SpawnEnemy(monData, 0, out var spawnedEnemy);
            Track(spawnedEnemy.gameObject);

            hero.SkillQueue.Clear();
            hero.SkillQueue.RegisterSkill(offSkill);
            hero.SkillQueue.Tick(0.01f);

            Assert.AreEqual(CharacterAnimState.Attack, anim.CurrentState);
            Assert.AreEqual(attack[0], sr.sprite);
        }

        [Test]
        public void DeathState_CannotBeOverriddenByAttack()
        {
            var anim = CreateAnimator(out var sr, out _, out _, out _, out _, out var death, false, out _);

            anim.Play(CharacterAnimState.Death, restart: true);
            Assert.AreEqual(CharacterAnimState.Death, anim.CurrentState);
            Assert.AreEqual(death[0], sr.sprite);

            anim.Play(CharacterAnimState.Attack, restart: true);
            Assert.AreEqual(CharacterAnimState.Death, anim.CurrentState);

            anim.PlayAttack(useDefenseClip: true, desiredDuration: 0.3f);
            Assert.AreEqual(CharacterAnimState.Death, anim.CurrentState);
        }

        [Test]
        public void EntityVisualAnchors_AutoFitFromSpriteRenderer_BottomCenterPivot()
        {
            var go = Track(new GameObject("BottomPivotUnit"));
            var sr = go.AddComponent<SpriteRenderer>();
            var col = go.AddComponent<BoxCollider2D>();
            var anchors = go.AddComponent<EntityVisualAnchors>();

            // 32x64 @ 32 PPU -> local size (1.0, 2.0), BottomCenter pivot (0.5, 0) -> y in [0.0, 2.0]
            var tex = Track(new Texture2D(32, 64, TextureFormat.RGBA32, false));
            var spr = Track(Sprite.Create(tex, new Rect(0, 0, 32, 64), new Vector2(0.5f, 0f), 32f));
            sr.sprite = spr;

            anchors.AutoFitFromSpriteRenderer(sr, col);

            Assert.AreEqual(0f, anchors.LocalFeetY, 0.001f);
            Assert.AreEqual(1.0f, anchors.LocalCenterY, 0.001f);
            Assert.AreEqual(2.0f, anchors.LocalHeadY, 0.001f);
            Assert.AreEqual(0f, col.offset.x, 0.001f);
            Assert.AreEqual(1.0f, col.offset.y, 0.001f);
            Assert.AreEqual(1.0f, col.size.x, 0.001f);
            Assert.AreEqual(2.0f, col.size.y, 0.001f);
        }

        [Test]
        public void EntityVisualAnchors_AutoFitFromSpriteRenderer_CenterPivot()
        {
            var go = Track(new GameObject("CenterPivotUnit"));
            var sr = go.AddComponent<SpriteRenderer>();
            var col = go.AddComponent<BoxCollider2D>();
            var anchors = go.AddComponent<EntityVisualAnchors>();

            // 64x64 @ 32 PPU -> local size (2.0, 2.0), Center pivot (0.5, 0.5) -> y in [-1.0, 1.0]
            var tex = Track(new Texture2D(64, 64, TextureFormat.RGBA32, false));
            var spr = Track(Sprite.Create(tex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 32f));
            sr.sprite = spr;

            anchors.AutoFitFromSpriteRenderer(sr, col);

            Assert.AreEqual(-1.0f, anchors.LocalFeetY, 0.001f);
            Assert.AreEqual(0f, anchors.LocalCenterY, 0.001f);
            Assert.AreEqual(1.0f, anchors.LocalHeadY, 0.001f);
            Assert.AreEqual(0f, col.offset.x, 0.001f);
            Assert.AreEqual(0f, col.offset.y, 0.001f);
            Assert.AreEqual(2.0f, col.size.x, 0.001f);
            Assert.AreEqual(2.0f, col.size.y, 0.001f);
            Assert.AreEqual(0f, anchors.GetCenterPosition().y, 0.001f);
        }

        [Test]
        public void EntityVisualAnchors_AutoFitFromSpriteRenderer_AsymmetricOffCenterAndFlipX()
        {
            var go = Track(new GameObject("AsymmetricUnit"));
            var sr = go.AddComponent<SpriteRenderer>();
            var col = go.AddComponent<BoxCollider2D>();
            var anchors = go.AddComponent<EntityVisualAnchors>();

            // 32x32 @ 32 PPU, BottomCenter pivot (16, 0). Paint opaque body shifted LEFT: x in [4..15], y in [2..21].
            var tex = Track(new Texture2D(32, 32, TextureFormat.RGBA32, false));
            var pixels = new Color32[32 * 32];
            for (int y = 2; y <= 21; y++)
            {
                for (int x = 4; x <= 15; x++)
                {
                    pixels[y * 32 + x] = new Color32(255, 255, 255, 255);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();

            var spr = Track(Sprite.Create(tex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0f), 32f));
            sr.sprite = spr;

            anchors.AutoFitFromSpriteRenderer(sr, col);

            // Painted center X = ((4 + 15 + 1) * 0.5 - 16) / 32 = (10 - 16) / 32 = -0.1875
            const float expectedCenterX = -0.1875f;
            const float expectedFeetY = 2f / 32f;
            const float expectedCenterY = (2f + 22f) * 0.5f / 32f;
            const float expectedHeadY = 22f / 32f;

            Assert.AreEqual(expectedCenterX, anchors.LocalCenterX, 0.001f);
            Assert.AreEqual(expectedFeetY, anchors.LocalFeetY, 0.001f);
            Assert.AreEqual(expectedCenterY, anchors.LocalCenterY, 0.001f);
            Assert.AreEqual(expectedHeadY, anchors.LocalHeadY, 0.001f);

            Assert.AreEqual(expectedCenterX, anchors.GetFeetPosition().x, 0.001f);
            Assert.AreEqual(expectedCenterX, anchors.GetCenterPosition().x, 0.001f);
            Assert.AreEqual(expectedCenterX, anchors.GetHeadPosition().x, 0.001f);
            Assert.AreEqual(expectedCenterX, col.offset.x, 0.001f);
            Assert.AreEqual(12f / 32f, col.size.x, 0.001f);
            Assert.AreEqual(20f / 32f, col.size.y, 0.001f);

            // Mirror when flipX is enabled
            sr.flipX = true;
            Assert.AreEqual(-expectedCenterX, anchors.GetFeetPosition().x, 0.001f);
            Assert.AreEqual(-expectedCenterX, anchors.GetCenterPosition().x, 0.001f);
            Assert.AreEqual(-expectedCenterX, anchors.GetHeadPosition().x, 0.001f);
        }

        [Test]
        public void EntityVisualAnchors_SetMeasuredLocalBounds_OverridesSpriteBoundsFallback()
        {
            var go = Track(new GameObject("OverrideAnchorUnit"));
            var sr = go.AddComponent<SpriteRenderer>();
            var anchors = go.AddComponent<EntityVisualAnchors>();

            // Dummy 32x32 @ 32 PPU BottomCenter sprite -> sprite.bounds is x:[-0.5,0.5], y:[0,1]
            var tex = Track(new Texture2D(32, 32, TextureFormat.RGBA32, false));
            sr.sprite = Track(Sprite.Create(tex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0f), 32f));

            // Tier-1 explicit override (e.g. from data.json visualProfile.anchorOverride)
            anchors.SetMeasuredLocalBounds(0.25f, 0.10f, 0.60f, 1.40f);

            Assert.AreEqual(0.25f, anchors.GetFeetPosition().x, 0.001f);
            Assert.AreEqual(0.10f, anchors.GetFeetPosition().y, 0.001f);
            Assert.AreEqual(0.25f, anchors.GetCenterPosition().x, 0.001f);
            Assert.AreEqual(0.60f, anchors.GetCenterPosition().y, 0.001f);
            Assert.AreEqual(0.25f, anchors.GetHeadPosition().x, 0.001f);
            Assert.AreEqual(1.40f, anchors.GetHeadPosition().y, 0.001f);
        }
    }
}
