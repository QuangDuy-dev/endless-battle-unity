using UnityEngine;

namespace EndlessBattle.Combat.Entities
{
    /// <summary>
    /// Resolution- and scale-independent visual anchor resolver for any CombatEntity (Hero, 1x1 Enemy, 2x2 Boss).
    /// Priority:
    /// 1) Designer-placed Transform sockets (feetSocket / centerSocket / headSocket)
    /// 2) Serialized local visual metrics (auto-computed from painted pixel bounds by PrefabBuilders)
    /// 3) Dynamic SpriteRenderer.bounds fallback at runtime (works for any arbitrary sprite/scale).
    /// </summary>
    public class EntityVisualAnchors : MonoBehaviour
    {
        [Header("Optional Explicit Sockets (Override Auto-Bounds)")]
        [SerializeField] private Transform feetSocket;
        [SerializeField] private Transform centerSocket;
        [SerializeField] private Transform headSocket;

        [Header("Optional Auto-Measured Local Bounds (in Local Space before Root Scale)")]
        [SerializeField] private float localCenterX = 0f;
        [SerializeField] private float localFeetY = 0f;
        [SerializeField] private float localCenterY = 0f;
        [SerializeField] private float localHeadY = 0f;

        private SpriteRenderer cachedRenderer;

        public float LocalCenterX => localCenterX;
        public float LocalFeetY => localFeetY;
        public float LocalCenterY => localCenterY;
        public float LocalHeadY => localHeadY;

        private void Awake()
        {
            if (localHeadY - localFeetY <= 0.001f)
            {
                AutoFitFromSpriteRenderer(null, GetComponent<BoxCollider2D>());
            }
        }

        public void SetMeasuredLocalHeights(float feetY, float centerY, float headY)
        {
            localFeetY = feetY;
            localCenterY = centerY;
            localHeadY = headY;
        }

        public void SetMeasuredLocalBounds(float centerX, float feetY, float centerY, float headY)
        {
            localCenterX = centerX;
            localFeetY = feetY;
            localCenterY = centerY;
            localHeadY = headY;
        }

        /// <summary>
        /// Derives local visual anchor coordinates (including asymmetric horizontal body center)
        /// and optional BoxCollider2D bounds from actual opaque pixels inside SpriteRenderer.sprite.textureRect
        /// when the texture is readable, falling back cleanly to SpriteRenderer.sprite.bounds otherwise.
        /// Works for any cell resolution, PPU, pivot, and flipX orientation.
        /// </summary>
        public void AutoFitFromSpriteRenderer(SpriteRenderer sr = null, BoxCollider2D boxCollider = null)
        {
            if (sr == null) sr = ResolveRenderer();
            if (sr == null || sr.sprite == null) return;

            Sprite sprite = sr.sprite;
            float ppu = Mathf.Max(1f, sprite.pixelsPerUnit);
            Vector2 colSize;

            if (TryMeasureOpaqueBoundsInSprite(sprite, out int minX, out int maxX, out int minY, out int maxY))
            {
                // textureRect can be tightly trimmed inside sprite.rect (SpriteMeshType.Tight).
                // Use the exact integer textureRect origin used when scanning pixels so offsets stay pixel-exact.
                Rect texRect = sprite.textureRect;
                Rect spriteRect = sprite.rect;
                float rectOffsetX = Mathf.RoundToInt(texRect.x) - spriteRect.x;
                float rectOffsetY = Mathf.RoundToInt(texRect.y) - spriteRect.y;

                Vector2 pivot = sprite.pivot;
                localCenterX = (rectOffsetX + (minX + maxX + 1f) * 0.5f - pivot.x) / ppu;
                localFeetY = (rectOffsetY + minY - pivot.y) / ppu;
                localCenterY = (rectOffsetY + (minY + maxY + 1f) * 0.5f - pivot.y) / ppu;
                localHeadY = (rectOffsetY + maxY + 1f - pivot.y) / ppu;
                colSize = new Vector2(
                    Mathf.Max(0.25f, (maxX - minX + 1f) / ppu),
                    Mathf.Max(0.25f, (maxY - minY + 1f) / ppu));
            }
            else
            {
                Bounds bounds = sprite.bounds;
                localCenterX = bounds.center.x;
                localFeetY = bounds.min.y;
                localCenterY = bounds.center.y;
                localHeadY = bounds.max.y;
                colSize = new Vector2(bounds.size.x, bounds.size.y);
            }

            if (boxCollider != null)
            {
                float effectiveX = sr.flipX ? -localCenterX : localCenterX;
                boxCollider.offset = new Vector2(effectiveX, localCenterY);
                boxCollider.size = colSize;
            }
        }

        private static bool TryMeasureOpaqueBoundsInSprite(
            Sprite sprite,
            out int minX,
            out int maxX,
            out int minY,
            out int maxY)
        {
            minX = 0;
            maxX = 0;
            minY = 0;
            maxY = 0;
            if (sprite == null || sprite.texture == null || !sprite.texture.isReadable)
            {
                return false;
            }

            Texture2D tex = sprite.texture;
            Rect rect = sprite.textureRect;
            int rx = Mathf.Clamp(Mathf.RoundToInt(rect.x), 0, tex.width);
            int ry = Mathf.Clamp(Mathf.RoundToInt(rect.y), 0, tex.height);
            int rw = Mathf.Clamp(Mathf.RoundToInt(rect.width), 0, tex.width - rx);
            int rh = Mathf.Clamp(Mathf.RoundToInt(rect.height), 0, tex.height - ry);
            if (rw <= 0 || rh <= 0) return false;

            Color32[] pixels = tex.GetPixels32();
            int texW = tex.width;

            int foundMinX = rw;
            int foundMaxX = -1;
            int foundMinY = rh;
            int foundMaxY = -1;

            for (int y = 0; y < rh; y++)
            {
                int rowOffset = (ry + y) * texW + rx;
                for (int x = 0; x < rw; x++)
                {
                    if (pixels[rowOffset + x].a > 12)
                    {
                        if (x < foundMinX) foundMinX = x;
                        if (x > foundMaxX) foundMaxX = x;
                        if (y < foundMinY) foundMinY = y;
                        if (y > foundMaxY) foundMaxY = y;
                    }
                }
            }

            if (foundMaxX < foundMinX || foundMaxY < foundMinY) return false;

            minX = foundMinX;
            maxX = foundMaxX;
            minY = foundMinY;
            maxY = foundMaxY;
            return true;
        }

        private float GetEffectiveLocalCenterX()
        {
            var sr = ResolveRenderer();
            return (sr != null && sr.flipX) ? -localCenterX : localCenterX;
        }

        private SpriteRenderer ResolveRenderer()
        {
            if (cachedRenderer != null) return cachedRenderer;

            var visual = transform.Find("Visual");
            if (visual != null)
            {
                cachedRenderer = visual.GetComponent<SpriteRenderer>();
            }
            if (cachedRenderer == null)
            {
                cachedRenderer = GetComponentInChildren<SpriteRenderer>();
            }
            return cachedRenderer;
        }

        public Vector3 GetFeetPosition()
        {
            if (feetSocket != null) return feetSocket.position;
            if (localHeadY - localFeetY > 0.001f)
            {
                return transform.TransformPoint(new Vector3(GetEffectiveLocalCenterX(), localFeetY, 0f));
            }

            var sr = ResolveRenderer();
            if (sr != null && sr.sprite != null)
            {
                var b = sr.bounds;
                return new Vector3(b.center.x, b.min.y, transform.position.z);
            }
            return transform.position;
        }

        public Vector3 GetCenterPosition()
        {
            if (centerSocket != null) return centerSocket.position;
            if (localHeadY - localFeetY > 0.001f)
            {
                return transform.TransformPoint(new Vector3(GetEffectiveLocalCenterX(), localCenterY, 0f));
            }

            var sr = ResolveRenderer();
            if (sr != null && sr.sprite != null)
            {
                var b = sr.bounds;
                return new Vector3(b.center.x, b.center.y, transform.position.z);
            }
            return transform.position + Vector3.up * 0.75f;
        }

        public Vector3 GetHeadPosition()
        {
            if (headSocket != null) return headSocket.position;
            if (localHeadY - localFeetY > 0.001f)
            {
                return transform.TransformPoint(new Vector3(GetEffectiveLocalCenterX(), localHeadY, 0f));
            }

            var sr = ResolveRenderer();
            if (sr != null && sr.sprite != null)
            {
                var b = sr.bounds;
                return new Vector3(b.center.x, b.max.y, transform.position.z);
            }
            return transform.position + Vector3.up * 1.5f;
        }

        public float GetVisualHeight()
        {
            return Mathf.Max(0.4f, GetHeadPosition().y - GetFeetPosition().y);
        }
    }
}
