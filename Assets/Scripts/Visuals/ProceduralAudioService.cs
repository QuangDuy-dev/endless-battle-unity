using UnityEngine;

namespace EndlessBattle.Visuals
{
    /// <summary>
    /// Synthesizes clean, warm SFX and ambient BGM AudioClips at runtime so the game is never silent,
    /// with rate-limiting and master volume respect. Replaceable with imported AudioClips anytime.
    /// </summary>
    public class ProceduralAudioService : MonoBehaviour
    {
        private const int SampleRate = 22050;

        private static ProceduralAudioService instance;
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
                        DontDestroyOnLoad(go);
                    }
                }
                return instance;
            }
        }

        private AudioSource sfxSource;
        private AudioSource bgmSource;

        private AudioClip clipHit;
        private AudioClip clipCrit;
        private AudioClip clipSwing;
        private AudioClip clipDeath;
        private AudioClip clipClick;
        private AudioClip clipBookOpen;
        private AudioClip clipPageFlip;
        private AudioClip clipLevelUp;
        private AudioClip clipBgm;

        private float lastHitTime;
        private float sfxGain = 0.78f;
        private float bgmGain = 0.22f;

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;

            bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.playOnAwake = false;
            bgmSource.loop = true;
            bgmSource.spatialBlend = 0f;

            GenerateAllClips();
            StartBgm();
        }

        public void ApplyMix(float sfx, float bgm)
        {
            sfxGain = Mathf.Clamp01(sfx);
            bgmGain = Mathf.Clamp(bgm, 0f, 0.5f);
            if (bgmSource != null) bgmSource.volume = bgmGain;
        }

        private void StartBgm()
        {
            if (bgmSource != null && clipBgm != null && !bgmSource.isPlaying)
            {
                bgmSource.clip = clipBgm;
                bgmSource.volume = bgmGain;
                bgmSource.Play();
            }
        }

        public void PlayHit(bool isCrit)
        {
            if (Time.unscaledTime - lastHitTime < 0.045f) return;
            lastHitTime = Time.unscaledTime;
            PlayOneShot(isCrit ? clipCrit : clipHit, isCrit ? 0.95f : 0.65f, Random.Range(0.92f, 1.08f));
        }

        public void PlaySwing() => PlayOneShot(clipSwing, 0.45f, Random.Range(0.94f, 1.08f));
        public void PlayDeath() => PlayOneShot(clipDeath, 0.75f, Random.Range(0.92f, 1.05f));
        public void PlayClick() => PlayOneShot(clipClick, 0.55f, Random.Range(0.97f, 1.04f));
        public void PlayBookOpen() => PlayOneShot(clipBookOpen, 0.72f, 1.0f);
        public void PlayPageFlip() => PlayOneShot(clipPageFlip, 0.65f, Random.Range(0.95f, 1.06f));
        public void PlayLevelUp() => PlayOneShot(clipLevelUp, 0.85f, 1.0f);

        public void PlayCustomClip(AudioClip clip, float volume = 0.8f)
        {
            if (clip != null) PlayOneShot(clip, volume, Random.Range(0.95f, 1.05f));
        }

        private void PlayOneShot(AudioClip clip, float volume, float pitch)
        {
            if (sfxSource == null || clip == null) return;
            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume * sfxGain));
        }

        private void GenerateAllClips()
        {
            clipHit = MakeImpactClip("SFX_Hit", 0.11f, 180f, 55f, 0.45f);
            clipCrit = MakeImpactClip("SFX_Crit", 0.18f, 340f, 65f, 0.65f);
            clipSwing = MakeNoiseSweepClip("SFX_Swing", 0.12f, 0.25f, true);
            clipDeath = MakeImpactClip("SFX_Death", 0.26f, 140f, 38f, 0.55f);
            clipClick = MakeToneClip("SFX_Click", 0.055f, 760f, 520f, 0.42f);
            clipBookOpen = MakeNoiseSweepClip("SFX_BookOpen", 0.20f, 0.35f, false);
            clipPageFlip = MakeNoiseSweepClip("SFX_PageFlip", 0.14f, 0.32f, true);
            clipLevelUp = MakeArpeggioClip("SFX_LevelUp");
            clipBgm = MakeForestPadClip("BGM_ForestAmbient");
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
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.50f }; // C5-E5-G5-C6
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
            float duration = 8.0f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[count];
            // Soft A-minor pentatonic warm drone pad (A2, E3, A3, C4)
            float[] freqs = { 110.0f, 164.81f, 220.0f, 261.63f };
            for (int i = 0; i < count; i++)
            {
                float sec = (float)i / SampleRate;
                float lfo = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * sec / duration);
                float sum = 0f;
                for (int f = 0; f < freqs.Length; f++)
                {
                    sum += Mathf.Sin(2f * Mathf.PI * freqs[f] * sec) * (0.28f / (f + 1));
                }
                data[i] = Mathf.Clamp(sum * lfo * 0.45f, -1f, 1f);
            }
            return BuildClip(name, data);
        }

        private static AudioClip BuildClip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
