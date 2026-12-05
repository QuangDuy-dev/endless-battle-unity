using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace EndlessBattle.UI.Floating
{
    public class PixelFxFloatingNumber : MonoBehaviour
    {
        [Serializable]
        public struct GlyphEntry
        {
            public char character;
            public Sprite sprite;
        }

        [Header("Glyph Rendering")]
        [SerializeField] private GlyphEntry[] glyphEntries = Array.Empty<GlyphEntry>();
        [SerializeField] private SpriteRenderer[] glyphSlots = Array.Empty<SpriteRenderer>();
        [SerializeField] private float charSpacing = 0.48f;
        [SerializeField] private int sortingOrder = 42;

        [Header("Fallback TMP (Used if glyph sprite missing)")]
        [SerializeField] private TextMeshPro fallbackTmpText;

        [Header("Crit / Spark Visual")]
        [SerializeField] private SpriteRenderer starburstRenderer;

        [Header("Bounce Physics")]
        [SerializeField] private float lifetime = 0.95f;
        [SerializeField] private float horizontalDrift = 0.45f;
        [SerializeField] private float initialUpVelocity = 3.2f;
        [SerializeField] private float gravity = 11.5f;

        private readonly Dictionary<char, Sprite> glyphMap = new Dictionary<char, Sprite>();
        private float elapsed;
        private Vector3 basePos;
        private float driftDir;
        private Color baseColor = Color.white;
        private bool isCrit;
        private bool usingGlyphs;

        private void Awake()
        {
            RebuildGlyphMap();
        }

        private void RebuildGlyphMap()
        {
            glyphMap.Clear();
            if (glyphEntries == null) return;
            for (int i = 0; i < glyphEntries.Length; i++)
            {
                if (glyphEntries[i].sprite != null)
                {
                    glyphMap[char.ToUpperInvariant(glyphEntries[i].character)] = glyphEntries[i].sprite;
                }
            }
        }

        public void Initialize(string text, Color color, Vector3 worldPos, bool crit)
        {
            if (glyphMap.Count == 0 && glyphEntries != null && glyphEntries.Length > 0)
            {
                RebuildGlyphMap();
            }

            basePos = worldPos;
            transform.position = worldPos;
            baseColor = color;
            isCrit = crit;
            elapsed = 0f;
            driftDir = UnityEngine.Random.Range(-1f, 1f) * horizontalDrift;

            if (starburstRenderer != null)
            {
                // Disable noisy giant white starburst that obscures damage numbers
                starburstRenderer.gameObject.SetActive(false);
            }

            // Use crisp outlined BoldPixels TMP so numbers NEVER garble into "C44 / R710 85+"
            HideAllGlyphSlots();
            usingGlyphs = false;
            if (fallbackTmpText != null)
            {
                fallbackTmpText.gameObject.SetActive(true);
                fallbackTmpText.text = text;
                fallbackTmpText.color = color;
                fallbackTmpText.fontSize = isCrit ? 6.4f : 5.0f;
                fallbackTmpText.sortingOrder = sortingOrder;
            }

            gameObject.SetActive(true);
        }

        private void HideAllGlyphSlots()
        {
            if (glyphSlots == null) return;
            for (int i = 0; i < glyphSlots.Length; i++)
            {
                if (glyphSlots[i] != null) glyphSlots[i].gameObject.SetActive(false);
            }
        }

        private bool TryRenderGlyphs(string text, Color color)
        {
            if (string.IsNullOrEmpty(text) || glyphSlots == null || glyphSlots.Length == 0 || glyphMap.Count == 0)
                return false;

            int activeCount = 0;
            for (int i = 0; i < text.Length && activeCount < glyphSlots.Length; i++)
            {
                char c = char.ToUpperInvariant(text[i]);
                if (c == ' ')
                {
                    activeCount++;
                    continue;
                }
                if (!glyphMap.TryGetValue(c, out var sp) || sp == null)
                {
                    return false;
                }
                var sr = glyphSlots[activeCount];
                if (sr != null)
                {
                    sr.sprite = sp;
                    sr.color = color;
                    sr.sortingOrder = sortingOrder;
                    sr.gameObject.SetActive(true);
                }
                activeCount++;
            }

            for (int i = activeCount; i < glyphSlots.Length; i++)
            {
                if (glyphSlots[i] != null) glyphSlots[i].gameObject.SetActive(false);
            }

            float totalWidth = (activeCount - 1) * charSpacing;
            float startX = -totalWidth * 0.5f;
            for (int i = 0; i < activeCount; i++)
            {
                if (glyphSlots[i] != null)
                {
                    glyphSlots[i].transform.localPosition = new Vector3(startX + i * charSpacing, 0f, 0f);
                }
            }
            return true;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = elapsed;
            float norm = Mathf.Clamp01(elapsed / lifetime);

            // Parabolic hop with single ground bounce
            float yOffset = initialUpVelocity * t - 0.5f * gravity * t * t;
            if (yOffset < 0f)
            {
                yOffset = Mathf.Abs(yOffset) * 0.42f;
            }
            float xOffset = driftDir * t;
            transform.position = basePos + new Vector3(xOffset, yOffset, 0f);

            // Punch-out squash & stretch
            float peakScale = isCrit ? 1.45f : 1.2f;
            float scale = norm < 0.12f
                ? Mathf.Lerp(0.55f, peakScale, norm / 0.12f)
                : Mathf.Lerp(peakScale, 0.95f, (norm - 0.12f) / 0.88f);
            transform.localScale = new Vector3(scale, scale, 1f);

            float alpha = norm > 0.72f ? Mathf.Clamp01(1f - (norm - 0.72f) / 0.28f) : 1f;
            Color c = baseColor;
            c.a = alpha;

            if (usingGlyphs)
            {
                for (int i = 0; i < glyphSlots.Length; i++)
                {
                    if (glyphSlots[i] != null && glyphSlots[i].gameObject.activeSelf)
                    {
                        glyphSlots[i].color = c;
                    }
                }
            }
            else if (fallbackTmpText != null)
            {
                fallbackTmpText.color = c;
            }

            if (starburstRenderer != null && isCrit)
            {
                Color sc = Color.white;
                sc.a = alpha * 0.9f;
                starburstRenderer.color = sc;
                starburstRenderer.transform.Rotate(0f, 0f, 90f * Time.deltaTime);
            }

            if (elapsed >= lifetime)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
