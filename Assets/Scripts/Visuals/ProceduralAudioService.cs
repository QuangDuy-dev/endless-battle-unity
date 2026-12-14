using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Audio;
using EndlessBattle.Data.ScriptableObjects.Visuals;

namespace EndlessBattle.Visuals
{
    /// <summary>
    /// Data-driven Audio &amp; SFX Service with dual-deck BGM/Ambient crossfading, pooled SFX voice limiting,
    /// per-category cooldowns, pitch jitter, smooth event/modal ducking, and runtime procedural fallbacks
    /// so the game is never silent even if an AudioClip asset is missing.
    /// </summary>
    public class ProceduralAudioService : MonoBehaviour
    {
        private const int SampleRate = 22050;
        private const string MixConfigResourcePath = "GameData/Audio/AudioMixConfig";
        private const string AudioCatalogResourcePath = "GameData/Audio/AudioCatalog";

        private static ProceduralAudioService instance;
        public static bool HasInstance => instance != null;
        public static ProceduralAudioService Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindAnyObjectByType<ProceduralAudioService>();
                    if (instance == null)
                    {
                        var go = new GameObject("ProceduralAudioService");
                        instance = go.AddComponent<ProceduralAudioService>();
                        if (Application.isPlaying) DontDestroyOnLoad(go);
                    }
                }
                return instance;
            }
        }

        [Header("Optional Explicit Overrides (Auto-Loaded from Resources/GameData/Audio/)")]
        [SerializeField] private AudioMixConfigSO mixConfig;
        [SerializeField] private AudioCatalogSO catalog;

        private AudioSource bgmDeckA;
        private AudioSource bgmDeckB;
        private bool bgmActiveIsA = true;
        private float bgmCrossfadeProgress = 1f;
        private float bgmThemeVolScale = 1f;

        private AudioSource ambDeckA;
        private AudioSource ambDeckB;
        private bool ambActiveIsA = true;
        private float ambCrossfadeProgress = 1f;
        private float ambThemeVolScale = 1f;

        private readonly List<AudioSource> sfxVoices = new List<AudioSource>();
        private int nextVoiceIndex;
        private readonly Dictionary<string, float> lastCategoryPlayTime = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

        private float duckHoldTimer;
        private bool modalDuckActive;
        private float currentDuckMultiplier = 1f;

        private float sfxGainOverride = -1f;
        private float bgmGainOverride = -1f;

        // Procedural fallback clips (used only when AudioCatalog lacks a clip)
        private AudioClip fbHit;
        private AudioClip fbCrit;
        private AudioClip fbSwing;
        private AudioClip fbShield;
        private AudioClip fbDeath;
        private AudioClip fbBossIntro;
        private AudioClip fbClick;
        private AudioClip fbHover;
        private AudioClip fbBookOpen;
        private AudioClip fbPageFlip;
        private AudioClip fbEquip;
        private AudioClip fbLevelUp;
        private AudioClip fbWaveClear;
        private AudioClip fbVictory;
        private AudioClip fbBgm;

        private bool initialized;

        public AudioClip ActiveBgmClip => GetActiveBgmDeck()?.clip;
        public AudioClip ActiveAmbientClip => GetActiveAmbDeck()?.clip;
        public float CurrentDuckMultiplier => currentDuckMultiplier;
        public float CrossfadeProgress => bgmCrossfadeProgress;
        public AudioMixConfigSO MixConfig => mixConfig;
        public AudioCatalogSO Catalog => catalog;

        private float MasterVol => mixConfig != null ? mixConfig.MasterVolume : 1f;
        private float BgmBaseVol => bgmGainOverride >= 0f ? bgmGainOverride : (mixConfig != null ? mixConfig.BgmBaseVolume : 0.34f);
        private float AmbBaseVol => mixConfig != null ? mixConfig.AmbientBaseVolume : 0.22f;
        private float SfxBaseVol => sfxGainOverride >= 0f ? sfxGainOverride : (mixConfig != null ? mixConfig.SfxBaseVolume : 0.80f);
        private float CrossfadeDur => mixConfig != null ? mixConfig.CrossfadeDuration : 1.5f;
        private float DuckTargetMult => mixConfig != null ? mixConfig.DuckVolumeMultiplier : 0.62f;
        private float DuckAttackSec => mixConfig != null ? mixConfig.DuckAttackSeconds : 0.12f;
        private float DuckReleaseSec => mixConfig != null ? mixConfig.DuckReleaseSeconds : 0.45f;
        private float DuckHoldCrit => mixConfig != null ? mixConfig.DuckHoldCrit : 0.18f;
        private float DuckHoldBossIntro => mixConfig != null ? mixConfig.DuckHoldBossIntro : 0.55f;
        private float DuckHoldLevelUp => mixConfig != null ? mixConfig.DuckHoldLevelUp : 0.45f;
        private float DuckHoldVictory => mixConfig != null ? mixConfig.DuckHoldVictory : 0.60f;
        private int MaxVoices => mixConfig != null ? mixConfig.MaxConcurrentSfxVoices : 4;
        private float HitCooldown => mixConfig != null ? mixConfig.HitCooldown : 0.055f;
        private float ElementalCooldown => mixConfig != null ? mixConfig.ElementalCooldown : 0.080f;
        private float UiCooldown => mixConfig != null ? mixConfig.UiCooldown : 0.040f;
        private float DefaultPitchJitter => mixConfig != null ? mixConfig.DefaultPitchJitter : 0.05f;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);

            EnsureInitialized();
            if (catalog != null && catalog.MainMenuBgm != null)
            {
                CrossfadeBgm(catalog.MainMenuBgm, 1f, immediate: true);
            }
            else if (fbBgm != null)
            {
                CrossfadeBgm(fbBgm, 1f, immediate: true);
            }
        }

        private void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            if (mixConfig == null) mixConfig = Resources.Load<AudioMixConfigSO>(MixConfigResourcePath);
            if (catalog == null) catalog = Resources.Load<AudioCatalogSO>(AudioCatalogResourcePath);

            bgmDeckA = CreateLoopDeck();
            bgmDeckB = CreateLoopDeck();
            ambDeckA = CreateLoopDeck();
            ambDeckB = CreateLoopDeck();

            EnsureVoicePool();
            GenerateFallbackClips();
        }

        private AudioSource CreateLoopDeck()
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }

        private void EnsureVoicePool()
        {
            int target = MaxVoices;
            while (sfxVoices.Count < target)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                sfxVoices.Add(src);
            }
        }

        public void SetConfigAndCatalog(AudioMixConfigSO mix, AudioCatalogSO audioCatalog)
        {
            EnsureInitialized();
            mixConfig = mix;
            catalog = audioCatalog;
            EnsureVoicePool();
        }

        private void Update()
        {
            StepAudio(Time.unscaledDeltaTime);
        }

        public void StepAudio(float unscaledDt)
        {
            if (!initialized || unscaledDt < 0f) return;

            // 1. Duck envelope
            if (duckHoldTimer > 0f)
            {
                duckHoldTimer = Mathf.Max(0f, duckHoldTimer - unscaledDt);
            }
            bool shouldDuck = modalDuckActive || duckHoldTimer > 0f;
            float targetDuck = shouldDuck ? DuckTargetMult : 1f;
            float smoothSec = shouldDuck ? DuckAttackSec : DuckReleaseSec;
            float rate = smoothSec > 0.001f ? unscaledDt / smoothSec : 1f;
            currentDuckMultiplier = Mathf.MoveTowards(currentDuckMultiplier, targetDuck, rate * (1f - DuckTargetMult + 0.001f));

            // 2. Dual-deck BGM crossfade
            if (bgmCrossfadeProgress < 1f)
            {
                bgmCrossfadeProgress = Mathf.Min(1f, bgmCrossfadeProgress + unscaledDt / CrossfadeDur);
            }
            ApplyDualDeckVolumes(bgmDeckA, bgmDeckB, bgmActiveIsA, bgmCrossfadeProgress, BgmBaseVol * bgmThemeVolScale * MasterVol * currentDuckMultiplier);

            // 3. Dual-deck Ambient crossfade
            if (ambCrossfadeProgress < 1f)
            {
                ambCrossfadeProgress = Mathf.Min(1f, ambCrossfadeProgress + unscaledDt / CrossfadeDur);
            }
            ApplyDualDeckVolumes(ambDeckA, ambDeckB, ambActiveIsA, ambCrossfadeProgress, AmbBaseVol * ambThemeVolScale * MasterVol * currentDuckMultiplier);
        }

        private static void ApplyDualDeckVolumes(AudioSource deckA, AudioSource deckB, bool activeIsA, float progress, float targetGain)
        {
            var active = activeIsA ? deckA : deckB;
            var outgoing = activeIsA ? deckB : deckA;
            if (active != null)
            {
                active.volume = Mathf.Clamp01(targetGain * progress);
            }
            if (outgoing != null)
            {
                outgoing.volume = Mathf.Clamp01(targetGain * (1f - progress));
                if (progress >= 1f && outgoing.isPlaying)
                {
                    outgoing.Stop();
                }
            }
        }

        public void ApplyMix(float sfx, float bgm)
        {
            EnsureInitialized();
            sfxGainOverride = Mathf.Clamp01(sfx);
            bgmGainOverride = Mathf.Clamp01(bgm);
            StepAudio(0f);
        }

        public void TriggerDuck(float holdSeconds)
        {
            EnsureInitialized();
            duckHoldTimer = Mathf.Max(duckHoldTimer, Mathf.Max(0f, holdSeconds));
        }

        public void SetModalDuck(bool active)
        {
            EnsureInitialized();
            modalDuckActive = active;
        }

        public void PlayThemeAudio(BackgroundThemeSO theme)
        {
            EnsureInitialized();
            if (theme == null) return;
            if (theme.BgmClip != null) CrossfadeBgm(theme.BgmClip, theme.BgmVolume);
            if (theme.AmbientClip != null) CrossfadeAmbient(theme.AmbientClip, theme.AmbientVolume);
        }

        public void PlayMainMenuBgm()
        {
            EnsureInitialized();
            AudioClip clip = (catalog != null && catalog.MainMenuBgm != null) ? catalog.MainMenuBgm : fbBgm;
            if (clip != null) CrossfadeBgm(clip, 1f);
        }

        public void PlayBossBgm()
        {
            EnsureInitialized();
            AudioClip clip = (catalog != null && catalog.BossBgm != null) ? catalog.BossBgm : fbBgm;
            if (clip != null) CrossfadeBgm(clip, 1f);
        }

        public void CrossfadeBgm(AudioClip nextClip, float themeVolume = 1f, bool immediate = false)
        {
            EnsureInitialized();
            if (nextClip == null) return;
            bgmThemeVolScale = Mathf.Clamp(themeVolume, 0f, 2f);

            var currentActive = GetActiveBgmDeck();
            if (currentActive != null && currentActive.clip == nextClip && currentActive.isPlaying)
            {
                return;
            }

            bgmActiveIsA = !bgmActiveIsA;
            var newActive = GetActiveBgmDeck();
            if (newActive != null)
            {
                newActive.clip = nextClip;
                newActive.loop = true;
                newActive.Play();
            }

            bgmCrossfadeProgress = immediate ? 1f : 0f;
            StepAudio(0f);
        }

        public void CrossfadeAmbient(AudioClip nextClip, float themeVolume = 1f, bool immediate = false)
        {
            EnsureInitialized();
            if (nextClip == null) return;
            ambThemeVolScale = Mathf.Clamp(themeVolume, 0f, 2f);

            var currentActive = GetActiveAmbDeck();
            if (currentActive != null && currentActive.clip == nextClip && currentActive.isPlaying)
            {
                return;
            }

            ambActiveIsA = !ambActiveIsA;
            var newActive = GetActiveAmbDeck();
            if (newActive != null)
            {
                newActive.clip = nextClip;
                newActive.loop = true;
                newActive.Play();
            }

            ambCrossfadeProgress = immediate ? 1f : 0f;
            StepAudio(0f);
        }

        private AudioSource GetActiveBgmDeck() => bgmActiveIsA ? bgmDeckA : bgmDeckB;
        private AudioSource GetActiveAmbDeck() => ambActiveIsA ? ambDeckA : ambDeckB;

        // --- Public SFX APIs (100% backward compatible) ---

        public void PlayHit(bool isCrit)
        {
            if (isCrit)
            {
                if (TryPlaySfx("crit")) TriggerDuck(DuckHoldCrit);
            }
            else
            {
                TryPlaySfx("hit");
            }
        }

        public void PlaySwing() => TryPlaySfx("swing");
        public void PlayShield() => TryPlaySfx("shield");
        public void PlayDeath() => TryPlaySfx("death");
        public void PlayBossIntro()
        {
            if (TryPlaySfx("boss_intro")) TriggerDuck(DuckHoldBossIntro);
        }
        public void PlayClick() => TryPlaySfx("ui_click");
        public void PlayHover() => TryPlaySfx("ui_hover");
        public void PlayBookOpen() => TryPlaySfx("book_open");
        public void PlayPageFlip() => TryPlaySfx("page_flip");
        public void PlayEquip() => TryPlaySfx("equip");
        public void PlayLevelUp()
        {
            if (TryPlaySfx("level_up")) TriggerDuck(DuckHoldLevelUp);
        }
        public void PlayWaveClear() => TryPlaySfx("wave_clear");
        public void PlayVictory()
        {
            if (TryPlaySfx("victory")) TriggerDuck(DuckHoldVictory);
        }

        public void PlaySfx(string id) => TryPlaySfx(id);

        public bool TryPlaySfx(string id, float nowTime = -1f)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(id)) return false;

            float t = nowTime >= 0f ? nowTime : Time.unscaledTime;
            AudioClip clip = null;
            float volScale = 1f;
            float cooldown = GetDefaultCooldown(id);
            float jitter = DefaultPitchJitter;

            if (catalog != null && catalog.TryGetSfx(id, out var entry))
            {
                clip = entry.clip;
                volScale = Mathf.Max(0f, entry.volumeScale);
                if (entry.cooldownOverride >= 0f) cooldown = entry.cooldownOverride;
                if (entry.pitchJitterOverride >= 0f) jitter = entry.pitchJitterOverride;
            }
            if (clip == null) clip = GetFallbackClip(id);
            if (clip == null) return false;

            string key = GetCooldownCategory(id);
            if (cooldown > 0f && lastCategoryPlayTime.TryGetValue(key, out float lastT) && (t - lastT) < cooldown)
            {
                return false;
            }
            lastCategoryPlayTime[key] = t;

            float pitch = 1f + UnityEngine.Random.Range(-jitter, jitter);
            PlayOneShotPooled(clip, volScale, pitch);
            return true;
        }

        public bool PlayElementalCast(ElementalType element, float nowTime = -1f)
        {
            EnsureInitialized();
            if (element == ElementalType.None) return false;

            float t = nowTime >= 0f ? nowTime : Time.unscaledTime;
            if (ElementalCooldown > 0f && lastCategoryPlayTime.TryGetValue("elemental", out float lastT) && (t - lastT) < ElementalCooldown)
            {
                return false;
            }

            AudioClip clip = null;
            float volScale = 1f;
            if (catalog != null && catalog.TryGetElementalSfx(element, out var entry))
            {
                clip = entry.clip;
                volScale = Mathf.Max(0f, entry.volumeScale);
            }
            if (clip == null) clip = fbSwing;
            if (clip == null) return false;

            lastCategoryPlayTime["elemental"] = t;
            float pitch = 1f + UnityEngine.Random.Range(-DefaultPitchJitter, DefaultPitchJitter);
            PlayOneShotPooled(clip, volScale, pitch);
            return true;
        }

        public void PlayCustomClip(AudioClip clip, float volume = 0.8f)
        {
            EnsureInitialized();
            if (clip == null) return;
            float pitch = 1f + UnityEngine.Random.Range(-DefaultPitchJitter, DefaultPitchJitter);
            PlayOneShotPooled(clip, volume, pitch);
        }

        private void PlayOneShotPooled(AudioClip clip, float volume, float pitch)
        {
            EnsureVoicePool();
            if (sfxVoices.Count == 0 || clip == null) return;

            var voice = sfxVoices[nextVoiceIndex % sfxVoices.Count];
            nextVoiceIndex = (nextVoiceIndex + 1) % sfxVoices.Count;
            voice.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
            voice.PlayOneShot(clip, Mathf.Clamp01(volume * SfxBaseVol * MasterVol));
        }

        private float GetDefaultCooldown(string id)
        {
            if (string.Equals(id, "hit", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(id, "crit", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(id, "swing", StringComparison.OrdinalIgnoreCase))
            {
                return HitCooldown;
            }
            if (string.Equals(id, "ui_click", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(id, "ui_hover", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(id, "page_flip", StringComparison.OrdinalIgnoreCase))
            {
                return UiCooldown;
            }
            return 0f;
        }

        private static string GetCooldownCategory(string id)
        {
            if (string.Equals(id, "hit", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(id, "crit", StringComparison.OrdinalIgnoreCase))
            {
                return "hit";
            }
            return id.ToLowerInvariant();
        }

        private AudioClip GetFallbackClip(string id)
        {
            switch (id.ToLowerInvariant())
            {
                case "hit": return fbHit;
                case "crit": return fbCrit;
                case "swing": return fbSwing;
                case "shield": return fbShield;
                case "death": return fbDeath;
                case "boss_intro": return fbBossIntro;
                case "ui_click": return fbClick;
                case "ui_hover": return fbHover;
                case "book_open": return fbBookOpen;
                case "page_flip": return fbPageFlip;
                case "equip": return fbEquip;
                case "level_up": return fbLevelUp;
                case "wave_clear": return fbWaveClear;
                case "victory": return fbVictory;
                default: return null;
            }
        }

        private void GenerateFallbackClips()
        {
            fbHit = MakeImpactClip("SFX_Hit", 0.11f, 180f, 55f, 0.45f);
            fbCrit = MakeImpactClip("SFX_Crit", 0.18f, 340f, 65f, 0.65f);
            fbSwing = MakeNoiseSweepClip("SFX_Swing", 0.12f, 0.25f, true);
            fbShield = MakeToneClip("SFX_Shield", 0.18f, 420f, 640f, 0.35f);
            fbDeath = MakeImpactClip("SFX_Death", 0.26f, 140f, 38f, 0.55f);
            fbBossIntro = MakeImpactClip("SFX_BossIntro", 0.45f, 110f, 40f, 0.45f);
            fbClick = MakeToneClip("SFX_Click", 0.055f, 760f, 520f, 0.42f);
            fbHover = MakeToneClip("SFX_Hover", 0.035f, 880f, 760f, 0.22f);
            fbBookOpen = MakeNoiseSweepClip("SFX_BookOpen", 0.20f, 0.35f, false);
            fbPageFlip = MakeNoiseSweepClip("SFX_PageFlip", 0.14f, 0.32f, true);
            fbEquip = MakeToneClip("SFX_Equip", 0.09f, 520f, 820f, 0.36f);
            fbLevelUp = MakeArpeggioClip("SFX_LevelUp");
            fbWaveClear = MakeArpeggioClip("SFX_WaveClear");
            fbVictory = MakeArpeggioClip("SFX_Victory");
            fbBgm = MakeForestPadClip("BGM_ForestAmbient");
        }

        private static AudioClip MakeImpactClip(string name, float duration, float startFreq, float endFreq, float noiseMix)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            uint seed = (uint)name.GetHashCode() + 1337u;
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float env = Mathf.Pow(1f - t, 2.2f);
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float tone = Mathf.Sin(phase);
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed & 0xFFFF) / 32768f) - 1f;
                data[i] = Mathf.Clamp((tone * (1f - noiseMix) + noise * noiseMix) * env * 0.85f, -1f, 1f);
            }
            return BuildClip(name, data);
        }

        private static AudioClip MakeToneClip(string name, float duration, float startFreq, float endFreq, float amp)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float env = Mathf.Sin(Mathf.Min(1f, t * 8f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - t, 2.4f);
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                data[i] = Mathf.Sin(phase) * env * amp;
            }
            return BuildClip(name, data);
        }

        private static AudioClip MakeNoiseSweepClip(string name, float duration, float amp, bool bright)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            uint seed = (uint)name.GetHashCode() + 991u;
            float lp = 0f;
            float alpha = bright ? 0.35f : 0.14f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float env = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.4f);
                seed = seed * 1664525u + 1013904223u;
                float raw = ((seed & 0xFFFF) / 32768f) - 1f;
                lp += alpha * (raw - lp);
                float sample = bright ? (raw - lp * 0.6f) : lp;
                data[i] = Mathf.Clamp(sample * env * amp, -1f, 1f);
            }
            return BuildClip(name, data);
        }

        private static AudioClip MakeArpeggioClip(string name)
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f };
            float noteDur = 0.085f;
            int total = Mathf.CeilToInt(SampleRate * (notes.Length * noteDur + 0.15f));
            float[] data = new float[total];
            for (int n = 0; n < notes.Length; n++)
            {
                int start = Mathf.FloorToInt(n * noteDur * SampleRate);
                int len = Mathf.FloorToInt(0.20f * SampleRate);
                float phase = 0f;
                for (int i = 0; i < len && start + i < total; i++)
                {
                    float t = (float)i / len;
                    float env = Mathf.Sin(Mathf.Min(1f, t * 10f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - t, 1.8f);
                    phase += (2f * Mathf.PI * notes[n]) / SampleRate;
                    data[start + i] = Mathf.Clamp(data[start + i] + Mathf.Sin(phase) * env * 0.32f, -1f, 1f);
                }
            }
            return BuildClip(name, data);
        }

        private static AudioClip MakeForestPadClip(string name)
        {
            float duration = 4f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            float[] chord = { 220f, 261.63f, 329.63f, 392.00f };
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float swell = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * t / duration);
                float s = 0f;
                for (int c = 0; c < chord.Length; c++)
                {
                    s += Mathf.Sin(2f * Mathf.PI * chord[c] * t) * 0.18f;
                }
                data[i] = Mathf.Clamp(s * swell * 0.45f, -1f, 1f);
            }
            return BuildClip(name, data);
        }

        private static AudioClip BuildClip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
