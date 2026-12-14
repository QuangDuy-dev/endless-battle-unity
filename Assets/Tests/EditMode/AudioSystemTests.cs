using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Audio;
using EndlessBattle.Visuals;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class AudioSystemTests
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

        private AudioClip CreateDummyClip(string name)
        {
            var clip = Track(AudioClip.Create(name, 256, 1, 22050, false));
            return clip;
        }

        private ProceduralAudioService CreateService(out AudioMixConfigSO mix, out AudioCatalogSO catalog)
        {
            var go = Track(new GameObject("TestAudioService"));
            var svc = go.AddComponent<ProceduralAudioService>();
            mix = Track(ScriptableObject.CreateInstance<AudioMixConfigSO>());
            catalog = Track(ScriptableObject.CreateInstance<AudioCatalogSO>());
            svc.SetConfigAndCatalog(mix, catalog);
            return svc;
        }

        [Test]
        public void AudioCatalog_TryGetSfx_And_TryGetElementalSfx_ResolveByData()
        {
            var catalog = Track(ScriptableObject.CreateInstance<AudioCatalogSO>());
            var hitClip = CreateDummyClip("HitClip");
            var fireClip = CreateDummyClip("FireClip");
            var menuBgm = CreateDummyClip("MenuBgm");
            var bossBgm = CreateDummyClip("BossBgm");

            catalog.Configure(
                menuBgm,
                bossBgm,
                new List<SfxEntry>
                {
                    new SfxEntry { id = "hit", clip = hitClip, volumeScale = 0.9f }
                },
                new List<ElementalSfxEntry>
                {
                    new ElementalSfxEntry { element = ElementalType.Fire, clip = fireClip, volumeScale = 1.0f }
                });

            Assert.AreEqual(menuBgm, catalog.MainMenuBgm);
            Assert.AreEqual(bossBgm, catalog.BossBgm);

            Assert.IsTrue(catalog.TryGetSfx("hit", out var sfxEntry));
            Assert.AreEqual(hitClip, sfxEntry.clip);
            Assert.AreEqual(0.9f, sfxEntry.volumeScale, 0.001f);

            // Case-insensitive ID lookup
            Assert.IsTrue(catalog.TryGetSfx("HIT", out _));
            Assert.IsFalse(catalog.TryGetSfx("missing_id", out _));

            Assert.IsTrue(catalog.TryGetElementalSfx(ElementalType.Fire, out var elemEntry));
            Assert.AreEqual(fireClip, elemEntry.clip);
            Assert.IsFalse(catalog.TryGetElementalSfx(ElementalType.None, out _));
            Assert.IsFalse(catalog.TryGetElementalSfx(ElementalType.Water, out _));
        }

        [Test]
        public void ProceduralAudioService_DualDeckCrossfade_SwitchesClipSmoothly()
        {
            var svc = CreateService(out var mix, out _);
            var bgmA = CreateDummyClip("BGM_A");
            var bgmB = CreateDummyClip("BGM_B");

            svc.CrossfadeBgm(bgmA, 1f, immediate: true);
            Assert.AreEqual(bgmA, svc.ActiveBgmClip);
            Assert.AreEqual(1f, svc.CrossfadeProgress, 0.001f);

            // Start non-immediate crossfade to bgmB
            svc.CrossfadeBgm(bgmB, 1f, immediate: false);
            Assert.AreEqual(bgmB, svc.ActiveBgmClip);
            Assert.AreEqual(0f, svc.CrossfadeProgress, 0.001f);

            // Advance half crossfade duration
            svc.StepAudio(mix.CrossfadeDuration * 0.5f);
            Assert.Greater(svc.CrossfadeProgress, 0.45f);
            Assert.Less(svc.CrossfadeProgress, 0.55f);

            // Finish crossfade
            svc.StepAudio(mix.CrossfadeDuration);
            Assert.AreEqual(1f, svc.CrossfadeProgress, 0.001f);
        }

        [Test]
        public void ProceduralAudioService_CooldownRateLimiting_BlocksRapidSpam()
        {
            var svc = CreateService(out var mix, out var catalog);
            var hitClip = CreateDummyClip("Hit");
            catalog.Configure(
                null,
                null,
                new List<SfxEntry> { new SfxEntry { id = "hit", clip = hitClip, volumeScale = 1f } },
                null);

            Assert.IsTrue(svc.TryPlaySfx("hit", nowTime: 10.0f));
            // Immediate spam inside hitCooldown must be blocked
            Assert.IsFalse(svc.TryPlaySfx("hit", nowTime: 10.0f + mix.HitCooldown * 0.5f));
            // After cooldown elapses it plays again
            Assert.IsTrue(svc.TryPlaySfx("hit", nowTime: 10.0f + mix.HitCooldown + 0.01f));

            // Elemental cast uses independent elementalCooldown
            Assert.IsTrue(svc.PlayElementalCast(ElementalType.Fire, nowTime: 10.0f));
            Assert.IsFalse(svc.PlayElementalCast(ElementalType.Water, nowTime: 10.0f + mix.ElementalCooldown * 0.5f));
            Assert.IsTrue(svc.PlayElementalCast(ElementalType.Water, nowTime: 10.0f + mix.ElementalCooldown + 0.01f));
        }

        [Test]
        public void ProceduralAudioService_Ducking_LowersAndRecoversSmoothly()
        {
            var svc = CreateService(out var mix, out _);
            Assert.AreEqual(1f, svc.CurrentDuckMultiplier, 0.001f);

            // Modal duck lowers gain smoothly
            svc.SetModalDuck(true);
            svc.StepAudio(mix.DuckAttackSeconds * 2f);
            Assert.AreEqual(mix.DuckVolumeMultiplier, svc.CurrentDuckMultiplier, 0.01f);

            // Release modal duck recovers back to 1.0
            svc.SetModalDuck(false);
            svc.StepAudio(mix.DuckReleaseSeconds * 2f);
            Assert.AreEqual(1f, svc.CurrentDuckMultiplier, 0.01f);

            // Timed event duck lowers during hold and recovers after hold expires
            svc.TriggerDuck(0.25f);
            svc.StepAudio(0.15f);
            Assert.Less(svc.CurrentDuckMultiplier, 0.99f);

            svc.StepAudio(0.25f + mix.DuckReleaseSeconds * 2f);
            Assert.AreEqual(1f, svc.CurrentDuckMultiplier, 0.01f);
        }
    }
}
