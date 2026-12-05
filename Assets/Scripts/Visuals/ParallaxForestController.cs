using System;
using UnityEngine;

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
    }

    /// <summary>
    /// 12-layer Free Pixel Art Forest parallax background controller.
    /// Scrolls leftward during SubWaveTransitionWalk (3.5s) with dual-tile seamless wrapping.
    /// </summary>
    public class ParallaxForestController : MonoBehaviour
    {
        [SerializeField] private float baseScrollSpeed = 3.2f;
        [SerializeField] private ParallaxLayerConfig[] layers;

        private bool isScrolling;
        private float scrollTimer;

        public bool IsScrolling => isScrolling;

        public void SetLayers(ParallaxLayerConfig[] layerConfigs)
        {
            layers = layerConfigs;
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
            if (!isScrolling) return;

            if (scrollTimer > 0f)
            {
                scrollTimer -= Time.deltaTime;
                if (scrollTimer <= 0f)
                {
                    isScrolling = false;
                    return;
                }
            }

            if (layers == null) return;

            float dt = Time.deltaTime;
            for (int i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];
                if (layer.TileA == null || layer.TileB == null || layer.TileWidth <= 0.01f) continue;

                float dx = baseScrollSpeed * layer.SpeedFactor * dt;
                MoveAndWrap(layer.TileA, layer.TileB, layer.TileC, dx, layer.TileWidth);
            }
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
