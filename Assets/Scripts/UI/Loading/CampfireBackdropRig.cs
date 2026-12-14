using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EndlessBattle.UI.Loading
{
    /// <summary>
    /// Real-time 60 FPS 2D Normal-Mapped Lighting rig rendered off-world to a 270x480 Point-filtered RenderTexture.
    /// Drives CampfireLit2D.shader (Global moonlight + Perlin-flickering Campfire + 4 Lissajous Firefly point lights),
    /// crisp unlit pixel flame animation, 4 glowing firefly sprites, and rising pixel embers.
    /// </summary>
    public class CampfireBackdropRig : MonoBehaviour
    {
        private const int RenderWidth = 270;
        private const int RenderHeight = 480;
        private const float BackdropPpu = 16f;
        private const float OrthoSize = 15f; // 480px / 16 PPU / 2 = 15 units
        private static readonly Vector3 StageOrigin = new Vector3(-500f, -500f, 0f);

        private static readonly int CampfirePosId = Shader.PropertyToID("_CampfirePos");
        private static readonly int FireflyPosId = Shader.PropertyToID("_FireflyPos");
        private static readonly int FireflyColorId = Shader.PropertyToID("_FireflyColor");

        private struct FireflyAgent
        {
            public Transform Root;
            public SpriteRenderer DotRenderer;
            public Vector2 CenterNorm;
            public Vector2 RadiusNorm;
            public float FreqX;
            public float FreqY;
            public float Phase;
            public float BaseIntensity;
            public float RadiusUv;
            public Color Color;
        }

        private struct EmberParticle
        {
            public Transform Transform;
            public SpriteRenderer Renderer;
            public float Age;
            public float Lifetime;
            public float RiseSpeed;
            public float SwayFreq;
            public float SwayAmp;
            public float Phase;
            public Vector2 StartOffset;
        }

        [Header("Target UI")]
        [SerializeField] private RawImage targetRawImage;
        [SerializeField] private AspectRatioFitter targetAspectFitter;

        [Header("Backdrop Visuals")]
        [SerializeField] private Sprite backdropAlbedoSprite;
        [SerializeField] private Material litSpriteMaterial;

        [Header("Campfire Placement (Normalized 0..1 from Bottom-Left)")]
        [SerializeField] private Vector2 campfireNormalizedPos = new Vector2(0.570f, 0.300f);
        [SerializeField] private float flameFps = 9f;

        private GameObject worldStageRoot;
        private Camera rigCamera;
        private RenderTexture renderTexture;
        private SpriteRenderer backdropRenderer;
        private Material runtimeLitMaterial;
        private SpriteRenderer flameRenderer;

        private Sprite[] flameFrames;
        private Sprite dotSprite;
        private readonly List<FireflyAgent> fireflies = new List<FireflyAgent>(4);
        private readonly List<EmberParticle> embers = new List<EmberParticle>(10);
        private readonly Vector4[] fireflyPosArray = new Vector4[4];
        private readonly Vector4[] fireflyColorArray = new Vector4[4];

        private float flameTimer;
        private int flameIndex;
        private float elapsedUnscaled;
        private bool isRigActive;

        public void Configure(RawImage rawImage, AspectRatioFitter fitter, Sprite albedoSprite, Material litMat)
        {
            targetRawImage = rawImage;
            targetAspectFitter = fitter;
            if (albedoSprite != null) backdropAlbedoSprite = albedoSprite;
            if (litMat != null) litSpriteMaterial = litMat;

            if (backdropRenderer != null)
            {
                if (backdropAlbedoSprite != null) backdropRenderer.sprite = backdropAlbedoSprite;
                if (litSpriteMaterial != null)
                {
                    if (runtimeLitMaterial != null) Destroy(runtimeLitMaterial);
                    runtimeLitMaterial = new Material(litSpriteMaterial);
                    backdropRenderer.sharedMaterial = runtimeLitMaterial;
                }
            }
        }

        public void SetRigActive(bool active)
        {
            if (active)
            {
                EnsureRigInitialized();
            }

            isRigActive = active;
            if (worldStageRoot != null)
            {
                worldStageRoot.SetActive(active);
            }
            if (rigCamera != null)
            {
                rigCamera.enabled = active;
            }
            if (targetRawImage != null)
            {
                targetRawImage.enabled = active;
            }
        }

        private void Update()
        {
            if (!isRigActive || worldStageRoot == null) return;

            float dt = Time.unscaledDeltaTime;
            elapsedUnscaled += dt;

            UpdateCampfireFlicker();
            UpdateFlameFrames(dt);
            UpdateFireflies();
            UpdateEmbers(dt);
        }

        private void OnDestroy()
        {
            if (runtimeLitMaterial != null)
            {
                Destroy(runtimeLitMaterial);
                runtimeLitMaterial = null;
            }

            if (renderTexture != null)
            {
                if (rigCamera != null) rigCamera.targetTexture = null;
                if (targetRawImage != null) targetRawImage.texture = null;
                renderTexture.Release();
                Destroy(renderTexture);
                renderTexture = null;
            }

            if (worldStageRoot != null)
            {
                Destroy(worldStageRoot);
                worldStageRoot = null;
            }
        }

        private void EnsureRigInitialized()
        {
            if (worldStageRoot != null) return;

            CreateRenderTexture();
            BuildWorldStage();
            BuildProceduralPixelSprites();
            BuildActors();

            if (targetRawImage != null)
            {
                targetRawImage.texture = renderTexture;
            }
            if (targetAspectFitter != null)
            {
                targetAspectFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                targetAspectFitter.aspectRatio = (float)RenderWidth / RenderHeight;
            }
        }

        private void CreateRenderTexture()
        {
            renderTexture = new RenderTexture(RenderWidth, RenderHeight, 0, RenderTextureFormat.ARGB32)
            {
                name = "CampfireBackdrop_RT",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false
            };
            renderTexture.Create();
        }

        private void BuildWorldStage()
        {
            worldStageRoot = new GameObject("CampfireBackdropWorldStage");
            worldStageRoot.transform.position = StageOrigin;
            DontDestroyOnLoad(worldStageRoot);

            var camGo = new GameObject("BackdropCamera");
            camGo.transform.SetParent(worldStageRoot.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -10f);
            rigCamera = camGo.AddComponent<Camera>();
            rigCamera.orthographic = true;
            rigCamera.orthographicSize = OrthoSize;
            rigCamera.aspect = (float)RenderWidth / RenderHeight;
            rigCamera.nearClipPlane = 0.1f;
            rigCamera.farClipPlane = 30f;
            rigCamera.clearFlags = CameraClearFlags.SolidColor;
            rigCamera.backgroundColor = new Color(0.024f, 0.039f, 0.078f, 1f);
            rigCamera.targetTexture = renderTexture;
            rigCamera.depth = -50f;

            var bgGo = new GameObject("BackdropAlbedo");
            bgGo.transform.SetParent(worldStageRoot.transform, false);
            bgGo.transform.localPosition = Vector3.zero;
            backdropRenderer = bgGo.AddComponent<SpriteRenderer>();
            backdropRenderer.sprite = backdropAlbedoSprite;

            if (litSpriteMaterial != null)
            {
                runtimeLitMaterial = new Material(litSpriteMaterial);
                backdropRenderer.sharedMaterial = runtimeLitMaterial;
            }
            backdropRenderer.sortingOrder = 0;

            // Ensure backdrop fills the 270x480 ortho view regardless of import PPU
            if (backdropAlbedoSprite != null && backdropAlbedoSprite.rect.height > 0f)
            {
                float targetWorldHeight = OrthoSize * 2f;
                float currentHeight = backdropAlbedoSprite.rect.height / backdropAlbedoSprite.pixelsPerUnit;
                float scale = targetWorldHeight / currentHeight;
                bgGo.transform.localScale = new Vector3(scale, scale, 1f);
            }
        }

        private void BuildActors()
        {
            Vector3 fireLocalPos = NormalizedToLocal(campfireNormalizedPos);

            // 1. Crisp Unlit Pixel Flame
            var flameGo = new GameObject("CampfirePixelFlame");
            flameGo.transform.SetParent(worldStageRoot.transform, false);
            flameGo.transform.localPosition = fireLocalPos + new Vector3(0f, 0.15f, 0f);
            flameRenderer = flameGo.AddComponent<SpriteRenderer>();
            flameRenderer.sprite = flameFrames[0];
            flameRenderer.sortingOrder = 5;

            // 2. 4 Real Glowing Fireflies (each w/ unlit 2x2 pixel sprite + shader Point Light)
            Vector2[] centers =
            {
                new Vector2(0.24f, 0.44f),
                new Vector2(0.76f, 0.48f),
                new Vector2(0.32f, 0.62f),
                new Vector2(0.70f, 0.36f)
            };
            Vector2[] radiiNorm =
            {
                new Vector2(0.11f, 0.04f),
                new Vector2(0.12f, 0.05f),
                new Vector2(0.09f, 0.03f),
                new Vector2(0.11f, 0.04f)
            };
            float[] freqsX = { 0.72f, 0.61f, 0.85f, 0.54f };
            float[] freqsY = { 1.15f, 0.96f, 1.32f, 0.88f };

            fireflies.Clear();
            for (int i = 0; i < 4; i++)
            {
                var ffGo = new GameObject($"Firefly_{i}");
                ffGo.transform.SetParent(worldStageRoot.transform, false);

                var dot = ffGo.AddComponent<SpriteRenderer>();
                dot.sprite = dotSprite;
                dot.color = new Color(0.88f, 1f, 0.50f, 1f);
                dot.sortingOrder = 10;

                fireflies.Add(new FireflyAgent
                {
                    Root = ffGo.transform,
                    DotRenderer = dot,
                    CenterNorm = centers[i],
                    RadiusNorm = radiiNorm[i],
                    FreqX = freqsX[i],
                    FreqY = freqsY[i],
                    Phase = i * 1.57f,
                    BaseIntensity = 2.0f,
                    RadiusUv = 0.18f,
                    Color = new Color(0.831f, 1f, 0.400f, 1f)
                });
            }

            // 3. Rising Pixel Embers
            embers.Clear();
            for (int i = 0; i < 10; i++)
            {
                var eGo = new GameObject($"Ember_{i}");
                eGo.transform.SetParent(worldStageRoot.transform, false);
                var sr = eGo.AddComponent<SpriteRenderer>();
                sr.sprite = dotSprite;
                sr.sortingOrder = 6;
                eGo.transform.localScale = new Vector3(0.55f, 0.55f, 1f);

                embers.Add(new EmberParticle
                {
                    Transform = eGo.transform,
                    Renderer = sr,
                    Age = (i / 10f) * 1.8f,
                    Lifetime = 1.4f + (i % 4) * 0.25f,
                    RiseSpeed = 1.3f + (i % 3) * 0.35f,
                    SwayFreq = 2.2f + (i % 3) * 0.6f,
                    SwayAmp = 0.22f + (i % 2) * 0.12f,
                    Phase = i * 0.9f,
                    StartOffset = new Vector2(((i % 5) - 2) * 0.18f, 0.2f)
                });
            }

            UpdateCampfireFlicker();
            UpdateFireflies();
        }

        private void UpdateCampfireFlicker()
        {
            if (runtimeLitMaterial == null) return;
            float n1 = Mathf.PerlinNoise(elapsedUnscaled * 7.5f, 0.37f);
            float n2 = Mathf.PerlinNoise(elapsedUnscaled * 14.0f, 1.91f);
            float flicker = n1 * 0.7f + n2 * 0.3f;
            float intensity = Mathf.Lerp(2.35f, 3.15f, flicker);
            float radiusUv = Mathf.Lerp(0.42f, 0.50f, flicker);

            runtimeLitMaterial.SetVector(CampfirePosId, new Vector4(
                campfireNormalizedPos.x,
                campfireNormalizedPos.y + 0.015f,
                radiusUv,
                intensity));
        }

        private void UpdateFlameFrames(float dt)
        {
            if (flameRenderer == null || flameFrames == null || flameFrames.Length == 0) return;

            float frameDuration = 1f / Mathf.Max(1f, flameFps);
            flameTimer += dt;
            while (flameTimer >= frameDuration)
            {
                flameTimer -= frameDuration;
                flameIndex = (flameIndex + 1) % flameFrames.Length;
                flameRenderer.sprite = flameFrames[flameIndex];
            }
        }

        private void UpdateFireflies()
        {
            for (int i = 0; i < fireflies.Count; i++)
            {
                var ff = fireflies[i];
                float u = ff.CenterNorm.x + Mathf.Sin(elapsedUnscaled * ff.FreqX + ff.Phase) * ff.RadiusNorm.x;
                float v = ff.CenterNorm.y + Mathf.Sin(elapsedUnscaled * ff.FreqY + ff.Phase * 1.3f) * ff.RadiusNorm.y;
                ff.Root.localPosition = NormalizedToLocal(new Vector2(u, v));

                float pulse = 0.75f + 0.25f * Mathf.Sin(elapsedUnscaled * 3.2f + ff.Phase);
                Color c = ff.DotRenderer.color;
                c.a = 0.72f + 0.28f * pulse;
                ff.DotRenderer.color = c;

                fireflyPosArray[i] = new Vector4(u, v, ff.RadiusUv, ff.BaseIntensity * pulse);
                fireflyColorArray[i] = new Vector4(ff.Color.r, ff.Color.g, ff.Color.b, 1f);
            }

            if (runtimeLitMaterial != null)
            {
                runtimeLitMaterial.SetVectorArray(FireflyPosId, fireflyPosArray);
                runtimeLitMaterial.SetVectorArray(FireflyColorId, fireflyColorArray);
            }
        }

        private void UpdateEmbers(float dt)
        {
            Vector3 fireBase = NormalizedToLocal(campfireNormalizedPos);
            for (int i = 0; i < embers.Count; i++)
            {
                var e = embers[i];
                e.Age += dt;
                if (e.Age >= e.Lifetime)
                {
                    e.Age -= e.Lifetime;
                }

                float t = Mathf.Clamp01(e.Age / e.Lifetime);
                float x = fireBase.x + e.StartOffset.x + Mathf.Sin(elapsedUnscaled * e.SwayFreq + e.Phase) * e.SwayAmp;
                float y = fireBase.y + e.StartOffset.y + e.Age * e.RiseSpeed;
                e.Transform.localPosition = new Vector3(x, y, 0f);

                Color c = Color.Lerp(new Color(1f, 0.85f, 0.30f, 1f), new Color(0.95f, 0.30f, 0.08f, 0f), t);
                e.Renderer.color = c;
                embers[i] = e;
            }
        }

        private static Vector3 NormalizedToLocal(Vector2 norm)
        {
            float halfH = OrthoSize;
            float halfW = OrthoSize * ((float)RenderWidth / RenderHeight);
            float x = Mathf.Lerp(-halfW, halfW, norm.x);
            float y = Mathf.Lerp(-halfH, halfH, norm.y);
            return new Vector3(x, y, 0f);
        }

        private void BuildProceduralPixelSprites()
        {
            var dotTex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            Color[] dotPixels = { Color.white, Color.white, Color.white, Color.white };
            dotTex.SetPixels(dotPixels);
            dotTex.Apply();
            dotSprite = Sprite.Create(dotTex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), BackdropPpu);

            const int w = 16;
            const int h = 20;
            flameFrames = new Sprite[6];
            Color cRed = new Color32(232, 66, 16, 255);
            Color cOrange = new Color32(255, 130, 32, 255);
            Color cGold = new Color32(255, 212, 74, 255);
            Color cCore = new Color32(255, 248, 214, 255);

            for (int f = 0; f < 6; f++)
            {
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                var pixels = new Color[w * h];
                float sway = Mathf.Sin(f * Mathf.PI / 3f) * 1.4f;
                float tongueH = 14f + Mathf.Cos(f * Mathf.PI / 3f) * 2.5f;

                for (int y = 0; y < h; y++)
                {
                    float ny = y / tongueH;
                    if (ny > 1f) continue;

                    float halfSpan = Mathf.Lerp(5.5f, 0.6f, Mathf.Pow(ny, 0.78f));
                    float centerX = 7.5f + sway * ny * ny;

                    for (int x = 0; x < w; x++)
                    {
                        float dx = Mathf.Abs(x - centerX);
                        if (dx > halfSpan) continue;

                        float radial = dx / Mathf.Max(0.5f, halfSpan);
                        if (ny < 0.38f && radial < 0.42f)
                        {
                            pixels[y * w + x] = cCore;
                        }
                        else if (ny < 0.62f && radial < 0.68f)
                        {
                            pixels[y * w + x] = cGold;
                        }
                        else if (ny < 0.85f && radial < 0.88f)
                        {
                            pixels[y * w + x] = cOrange;
                        }
                        else
                        {
                            pixels[y * w + x] = cRed;
                        }
                    }
                }

                tex.SetPixels(pixels);
                tex.Apply();
                flameFrames[f] = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.1f), BackdropPpu);
            }
        }
    }
}
