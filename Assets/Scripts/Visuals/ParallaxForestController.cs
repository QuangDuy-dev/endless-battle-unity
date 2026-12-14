using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Data.ScriptableObjects.Visuals;

namespace EndlessBattle.Visuals
{
    [Serializable]
    public struct ParallaxLayerConfig
    {
        public Transform TileA;
        public Transform TileB;
        public Transform TileC;
        public float SpeedFactor;
        public float TileWidth;
        [HideInInspector] public float AmbientDriftSpeed;
        [HideInInspector] public float SwayAmplitude;
        [HideInInspector] public float SwayFrequency;
        [HideInInspector] public float BaseYOffset;
    }

    /// <summary>
    /// Generalized N-layer dynamic data-driven parallax background controller.
    /// Supports per-layer continuous ambient drift, wind/water sway, floor fill tinting,
    /// and N-frame living props (Spin, GlideAndFlap, BobAndPulse) for any BackgroundThemeSO.
    /// </summary>
    public class ParallaxForestController : MonoBehaviour
    {
        private class ActiveLivingProp
        {
            public LivingPropConfig Config;
            public Transform Root;
            public SpriteRenderer Renderer;
            public float BaseY;
            public float BaseScale;
            public float Phase;
            public float FrameTimer;
            public int FrameIndex;
        }

        [SerializeField] private float baseScrollSpeed = 3.2f;
        [SerializeField] private ParallaxLayerConfig[] layers;

        private bool isScrolling;
        private float scrollTimer;
        private SpriteRenderer floorFillRenderer;
        private Transform livingPropsRoot;
        private Transform customBehaviorRoot;
        private readonly List<ActiveLivingProp> activeProps = new List<ActiveLivingProp>();

        public bool IsScrolling => isScrolling;

        public void SetLayers(ParallaxLayerConfig[] layerConfigs)
        {
            layers = layerConfigs;
        }

        /// <summary>
        /// Dynamically swaps parallax layers cleanly for any verified BackgroundThemeSO (e.g. pixelcore Dungeon themes).
        /// </summary>
        public void ApplyBackgroundTheme(BackgroundThemeSO theme)
        {
            if (theme == null || theme.Layers == null || theme.Layers.Count == 0) return;

            var cam = Camera.main;
            if (cam != null)
            {
                cam.backgroundColor = theme.CameraBackgroundColor;
            }

            if (Application.isPlaying)
            {
                ProceduralAudioService.Instance?.PlayThemeAudio(theme);
            }

            if (floorFillRenderer == null)
            {
                var floorGo = GameObject.Find("ForestFloorFill");
                if (floorGo != null) floorFillRenderer = floorGo.GetComponent<SpriteRenderer>();
            }
            if (floorFillRenderer != null)
            {
                floorFillRenderer.color = theme.FloorFillColor;
                // Keep floor fill strictly behind all layers in this theme (data-driven).
                floorFillRenderer.sortingOrder = theme.EffectiveFloorFillSortingOrder;
                if (floorFillRenderer.bounds.size.x < 20f)
                {
                    Vector3 fs = floorFillRenderer.transform.localScale;
                    fs.x = Mathf.Max(fs.x, 120f);
                    floorFillRenderer.transform.localScale = fs;
                }
            }

            int themeCount = theme.Layers.Count;
            EnsureLayerCapacity(themeCount, theme);
            if (layers == null || layers.Length == 0) return;

            for (int i = 0; i < layers.Length; i++)
            {
                bool active = i < themeCount && theme.Layers[i] != null && theme.Layers[i].Sprite != null;
                Transform[] tiles = { layers[i].TileA, layers[i].TileB, layers[i].TileC };
                float computedWidth = layers[i].TileWidth;
                if (active)
                {
                    var cfg = theme.Layers[i];
                    float scaleX = layers[i].TileA != null ? layers[i].TileA.localScale.x : 0.92f;
                    float spriteW = cfg.Sprite.bounds.size.x * scaleX;
                    if (spriteW > 0.1f) computedWidth = spriteW;
                }

                for (int t = 0; t < tiles.Length; t++)
                {
                    if (tiles[t] == null) continue;
                    tiles[t].gameObject.SetActive(active);
                    if (!active) continue;

                    var sr = tiles[t].GetComponent<SpriteRenderer>();
                    if (sr != null)
                    {
                        var cfg = theme.Layers[i];
                        sr.sprite = cfg.Sprite;
                        sr.sortingOrder = cfg.SortingOrder;
                        Color c = sr.color;
                        c.a = cfg.BaseAlpha;
                        sr.color = c;
                    }

                    Vector3 lp = tiles[t].localPosition;
                    lp.x = (t - 1) * computedWidth;
                    lp.y = theme.Layers[i].YOffset;
                    tiles[t].localPosition = lp;
                }

                if (active)
                {
                    var cfg = theme.Layers[i];
                    layers[i].SpeedFactor = cfg.SpeedFactor;
                    layers[i].TileWidth = computedWidth;
                    layers[i].AmbientDriftSpeed = cfg.AmbientDriftSpeed;
                    layers[i].SwayAmplitude = cfg.SwayAmplitude;
                    layers[i].SwayFrequency = cfg.SwayFrequency > 0.01f ? cfg.SwayFrequency : 1.6f;
                    layers[i].BaseYOffset = cfg.YOffset;
                }
            }

            RebuildLivingProps(theme);
            AttachCustomBehavior(theme);
        }

        private void EnsureLayerCapacity(int requiredCount, BackgroundThemeSO theme)
        {
            int existingCount = layers != null ? layers.Length : 0;
            if (existingCount >= requiredCount) return;

            float defaultScale = 0.92f;
            if (existingCount > 0 && layers[0].TileA != null && layers[0].TileA.localScale.x > 0.01f)
            {
                defaultScale = layers[0].TileA.localScale.x;
            }

            var expanded = new ParallaxLayerConfig[requiredCount];
            if (layers != null && existingCount > 0)
            {
                Array.Copy(layers, expanded, existingCount);
            }

            for (int i = existingCount; i < requiredCount; i++)
            {
                var cfg = (theme != null && theme.Layers != null && i < theme.Layers.Count) ? theme.Layers[i] : null;
                string layerName = cfg != null && !string.IsNullOrEmpty(cfg.LayerName) ? cfg.LayerName : $"RuntimeLayer_{i:00}";
                var layerParent = new GameObject($"Layer_{i:00}_{layerName}");
                layerParent.transform.SetParent(transform, false);

                var tileA = CreateRuntimeTile("TileA", layerParent.transform, defaultScale);
                var tileB = CreateRuntimeTile("TileB", layerParent.transform, defaultScale);
                var tileC = CreateRuntimeTile("TileC", layerParent.transform, defaultScale);

                expanded[i] = new ParallaxLayerConfig
                {
                    TileA = tileA,
                    TileB = tileB,
                    TileC = tileC,
                    SpeedFactor = cfg != null ? cfg.SpeedFactor : 0.5f,
                    TileWidth = 0f
                };
            }

            layers = expanded;
        }

        private static Transform CreateRuntimeTile(string name, Transform parent, float scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<SpriteRenderer>();
            return go.transform;
        }

        private void AttachCustomBehavior(BackgroundThemeSO theme)
        {
            if (customBehaviorRoot != null)
            {
                Destroy(customBehaviorRoot.gameObject);
                customBehaviorRoot = null;
            }
            if (theme == null || string.IsNullOrEmpty(theme.CustomBehaviorType)) return;

            Type behaviorType = Type.GetType(theme.CustomBehaviorType);
            if (behaviorType == null)
            {
                var assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    behaviorType = assemblies[i].GetType(theme.CustomBehaviorType);
                    if (behaviorType != null) break;
                }
            }
            if (behaviorType != null && typeof(MonoBehaviour).IsAssignableFrom(behaviorType))
            {
                var go = new GameObject($"CustomBehavior_{behaviorType.Name}");
                go.transform.SetParent(transform, false);
                customBehaviorRoot = go.transform;
                go.AddComponent(behaviorType);
            }
        }

        private void RebuildLivingProps(BackgroundThemeSO theme)
        {
            if (livingPropsRoot != null)
            {
                Destroy(livingPropsRoot.gameObject);
                livingPropsRoot = null;
            }
            activeProps.Clear();

            if (theme == null || theme.LivingProps == null || theme.LivingProps.Count == 0) return;

            var rootGo = new GameObject("LivingPropsRoot");
            rootGo.transform.SetParent(transform, false);
            livingPropsRoot = rootGo.transform;

            for (int i = 0; i < theme.LivingProps.Count; i++)
            {
                var prop = theme.LivingProps[i];
                if (prop == null || prop.Frames == null || prop.Frames.Count == 0 || prop.Frames[0] == null) continue;

                float scale = prop.Scale > 0.01f ? prop.Scale : 0.92f;
                var go = new GameObject($"LivingProp_{i}_{prop.PropName}");
                go.transform.SetParent(livingPropsRoot, false);
                go.transform.localPosition = new Vector3(prop.LocalPosition.x, prop.LocalPosition.y, 0f);
                go.transform.localScale = Vector3.one * scale;

                var srGo = prop.MotionType == LivingPropMotionType.Swing && prop.SwingPivotOffset.sqrMagnitude > 0.0001f
                    ? new GameObject("Visual")
                    : go;
                if (srGo != go)
                {
                    srGo.transform.SetParent(go.transform, false);
                    srGo.transform.localPosition = new Vector3(-prop.SwingPivotOffset.x, -prop.SwingPivotOffset.y, 0f);
                    go.transform.localPosition += new Vector3(prop.SwingPivotOffset.x * scale, prop.SwingPivotOffset.y * scale, 0f);
                }

                var sr = srGo.AddComponent<SpriteRenderer>();
                sr.sprite = prop.Frames[0];
                sr.sortingOrder = prop.SortingOrder;
                if (prop.FlipXWithDirection && prop.MoveSpeed.x < -0.001f)
                {
                    sr.flipX = true;
                }

                activeProps.Add(new ActiveLivingProp
                {
                    Config = prop,
                    Root = go.transform,
                    Renderer = sr,
                    BaseY = prop.LocalPosition.y,
                    BaseScale = scale,
                    Phase = i * 1.37f,
                    FrameTimer = 0f,
                    FrameIndex = 0
                });
            }
        }

        public void SetScrolling(bool scrolling)
        {
            isScrolling = scrolling;
            if (!scrolling) scrollTimer = 0f;
        }

        public void ScrollForDuration(float duration = 3.5f)
        {
            scrollTimer = Mathf.Max(0.1f, duration);
            isScrolling = true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool scrollingNow = isScrolling;

            if (isScrolling && scrollTimer > 0f)
            {
                scrollTimer -= dt;
                if (scrollTimer <= 0f)
                {
                    isScrolling = false;
                }
            }

            if (layers != null)
            {
                float timeNow = Time.time;
                for (int i = 0; i < layers.Length; i++)
                {
                    var layer = layers[i];
                    if (layer.TileA == null || layer.TileB == null || layer.TileWidth <= 0.01f) continue;

                    float dx = layer.AmbientDriftSpeed * dt;
                    if (scrollingNow) dx += baseScrollSpeed * layer.SpeedFactor * dt;

                    if (Mathf.Abs(dx) > 0.00001f)
                    {
                        MoveAndWrap(layer.TileA, layer.TileB, layer.TileC, dx, layer.TileWidth);
                    }

                    if (layer.SwayAmplitude > 0.0001f)
                    {
                        float swayY = Mathf.Sin(timeNow * layer.SwayFrequency + i * 0.9f) * layer.SwayAmplitude;
                        SetLayerY(layer.TileA, layer.TileB, layer.TileC, layer.BaseYOffset + swayY);
                    }
                }
            }

            UpdateLivingProps(dt, scrollingNow);
        }

        private void UpdateLivingProps(float dt, bool scrollingNow)
        {
            if (activeProps.Count == 0) return;

            float timeNow = Time.time;
            for (int i = 0; i < activeProps.Count; i++)
            {
                var p = activeProps[i];
                if (p.Root == null || p.Config == null) continue;

                var cfg = p.Config;
                float wrapHalf = cfg.WrapHalfWidth > 0.1f ? cfg.WrapHalfWidth : 6.5f;
                Vector3 lp = p.Root.localPosition;

                if (Mathf.Abs(cfg.SpinSpeed) > 0.001f)
                {
                    p.Root.Rotate(0f, 0f, -cfg.SpinSpeed * dt);
                }

                if (cfg.MotionType == LivingPropMotionType.Spin)
                {
                    if (scrollingNow && Mathf.Abs(cfg.ParallaxSpeedFactor) > 0.0001f)
                    {
                        lp.x -= baseScrollSpeed * cfg.ParallaxSpeedFactor * dt;
                        if (lp.x < -wrapHalf) lp.x += wrapHalf * 2f;
                    }
                }
                else if (cfg.MotionType == LivingPropMotionType.GlideAndFlap)
                {
                    lp.x += cfg.MoveSpeed.x * dt;
                    lp.y += cfg.MoveSpeed.y * dt;
                    if (scrollingNow) lp.x -= baseScrollSpeed * cfg.ParallaxSpeedFactor * dt;

                    if (lp.x > wrapHalf) lp.x -= wrapHalf * 2f;
                    else if (lp.x < -wrapHalf) lp.x += wrapHalf * 2f;

                    if (cfg.BobAmplitude > 0.0001f)
                    {
                        lp.y = p.BaseY + Mathf.Sin(timeNow * cfg.BobFrequency + p.Phase) * cfg.BobAmplitude;
                    }
                }
                else if (cfg.MotionType == LivingPropMotionType.BobAndPulse)
                {
                    if (scrollingNow && Mathf.Abs(cfg.ParallaxSpeedFactor) > 0.0001f)
                    {
                        lp.x -= baseScrollSpeed * cfg.ParallaxSpeedFactor * dt;
                        if (lp.x < -wrapHalf) lp.x += wrapHalf * 2f;
                    }
                    float wave = Mathf.Sin(timeNow * cfg.BobFrequency + p.Phase);
                    lp.y = p.BaseY + wave * cfg.BobAmplitude;
                    float pulse = 1f + wave * 0.04f;
                    p.Root.localScale = Vector3.one * (p.BaseScale * pulse);
                }
                else if (cfg.MotionType == LivingPropMotionType.Swing)
                {
                    if (scrollingNow && Mathf.Abs(cfg.ParallaxSpeedFactor) > 0.0001f)
                    {
                        lp.x -= baseScrollSpeed * cfg.ParallaxSpeedFactor * dt;
                        if (lp.x < -wrapHalf) lp.x += wrapHalf * 2f;
                    }
                    float angle = Mathf.Sin(timeNow * cfg.BobFrequency + p.Phase) * cfg.SwingAngle;
                    p.Root.localRotation = Quaternion.Euler(0f, 0f, angle);
                }
                else if (cfg.MotionType == LivingPropMotionType.Flicker)
                {
                    if (scrollingNow && Mathf.Abs(cfg.ParallaxSpeedFactor) > 0.0001f)
                    {
                        lp.x -= baseScrollSpeed * cfg.ParallaxSpeedFactor * dt;
                        if (lp.x < -wrapHalf) lp.x += wrapHalf * 2f;
                    }
                    float f1 = Mathf.Sin(timeNow * cfg.BobFrequency + p.Phase);
                    float f2 = Mathf.Sin(timeNow * (cfg.BobFrequency * 2.37f) + p.Phase * 1.7f);
                    float t01 = Mathf.Clamp01(0.5f + 0.35f * f1 + 0.15f * f2);
                    if (p.Renderer != null)
                    {
                        Color c = p.Renderer.color;
                        c.a = Mathf.Lerp(cfg.MinAlpha, 1f, t01);
                        p.Renderer.color = c;
                    }
                    float pulse = 1f + (t01 - 0.5f) * 0.06f;
                    p.Root.localScale = Vector3.one * (p.BaseScale * pulse);
                }
                else if (cfg.MotionType == LivingPropMotionType.DriftAndFade)
                {
                    lp.x += cfg.MoveSpeed.x * dt;
                    lp.y += cfg.MoveSpeed.y * dt;
                    if (scrollingNow) lp.x -= baseScrollSpeed * cfg.ParallaxSpeedFactor * dt;
                    if (lp.x > wrapHalf) lp.x -= wrapHalf * 2f;
                    else if (lp.x < -wrapHalf) lp.x += wrapHalf * 2f;
                    if (lp.y > p.BaseY + cfg.BobAmplitude * 2f) lp.y = p.BaseY - cfg.BobAmplitude;
                    if (p.Renderer != null)
                    {
                        float t01 = 0.5f + 0.5f * Mathf.Sin(timeNow * cfg.BobFrequency + p.Phase);
                        Color c = p.Renderer.color;
                        c.a = Mathf.Lerp(cfg.MinAlpha, 1f, t01);
                        p.Renderer.color = c;
                    }
                }

                p.Root.localPosition = lp;

                if (cfg.Frames != null && cfg.Frames.Count > 1 && cfg.FrameInterval > 0.02f)
                {
                    p.FrameTimer += dt;
                    if (p.FrameTimer >= cfg.FrameInterval)
                    {
                        p.FrameTimer -= cfg.FrameInterval;
                        p.FrameIndex = (p.FrameIndex + 1) % cfg.Frames.Count;
                        if (cfg.Frames[p.FrameIndex] != null)
                        {
                            p.Renderer.sprite = cfg.Frames[p.FrameIndex];
                        }
                    }
                }
            }
        }

        private static void SetLayerY(Transform a, Transform b, Transform c, float y)
        {
            if (a != null) { var p = a.localPosition; p.y = y; a.localPosition = p; }
            if (b != null) { var p = b.localPosition; p.y = y; b.localPosition = p; }
            if (c != null) { var p = c.localPosition; p.y = y; c.localPosition = p; }
        }

        private static void MoveAndWrap(Transform a, Transform b, Transform c, float dx, float width)
        {
            if (c != null)
            {
                Vector3 pa = a.localPosition;
                Vector3 pb = b.localPosition;
                Vector3 pc = c.localPosition;
                pa.x -= dx;
                pb.x -= dx;
                pc.x -= dx;

                float maxX = Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x));
                if (pa.x <= -width * 1.5f) { pa.x = maxX + width; maxX = pa.x; }
                if (pb.x <= -width * 1.5f) { pb.x = maxX + width; maxX = pb.x; }
                if (pc.x <= -width * 1.5f) { pc.x = maxX + width; }

                a.localPosition = pa;
                b.localPosition = pb;
                c.localPosition = pc;
                return;
            }

            Vector3 p1 = a.localPosition;
            Vector3 p2 = b.localPosition;
            p1.x -= dx;
            p2.x -= dx;

            if (p1.x <= -width) p1.x = p2.x + width;
            if (p2.x <= -width) p2.x = p1.x + width;

            a.localPosition = p1;
            b.localPosition = p2;
        }
    }
}
