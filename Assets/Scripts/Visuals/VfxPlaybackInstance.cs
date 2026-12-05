using System;
using UnityEngine;

namespace EndlessBattle.Visuals
{
    /// <summary>
    /// Pooled one-shot (or looping) sprite-sheet VFX playback component.
    /// Zero-GC in Update; returns itself via callback when playback finishes.
    /// </summary>
    public class VfxPlaybackInstance : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite[] frames;
        [SerializeField] private float frameRate = 16f;
        [SerializeField] private bool loop = false;

        private int frameIndex;
        private float timer;
        private string poolKey;
        private Action<string, VfxPlaybackInstance> returnCallback;
        private bool isPlaying;
        private uint playbackId;

        public string PoolKey => poolKey;
        public bool IsPlaying => isPlaying && gameObject.activeSelf;
        public uint PlaybackId => playbackId;

        private void Awake()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }
        }

        public void Configure(Sprite[] sprites, float fps = 16f, bool shouldLoop = false)
        {
            frames = sprites;
            frameRate = Mathf.Max(1f, fps);
            loop = shouldLoop;
        }

        public void Play(Vector3 worldPos, Color tint, float scale, bool flipX, string key, Action<string, VfxPlaybackInstance> onReturnToPool, int sortingOrder = 25)
        {
            poolKey = key;
            returnCallback = onReturnToPool;
            transform.position = worldPos;
            transform.localScale = Vector3.one * Mathf.Max(0.1f, scale);

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }
            if (spriteRenderer != null)
            {
                spriteRenderer.color = tint;
                spriteRenderer.flipX = flipX;
                spriteRenderer.sortingOrder = sortingOrder;
                if (frames != null && frames.Length > 0)
                {
                    spriteRenderer.sprite = frames[0];
                }
            }

            frameIndex = 0;
            timer = 0f;
            isPlaying = true;
            unchecked { playbackId++; }
            gameObject.SetActive(true);
        }

        private void Update()
        {
            if (frames == null || frames.Length == 0)
            {
                Finish();
                return;
            }

            float step = 1f / Mathf.Max(1f, frameRate);
            timer += Time.deltaTime;
            if (timer < step) return;

            timer -= step;
            frameIndex++;

            if (frameIndex >= frames.Length)
            {
                if (loop)
                {
                    frameIndex = 0;
                }
                else
                {
                    Finish();
                    return;
                }
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.sprite = frames[frameIndex];
            }
        }

        public void Stop()
        {
            Finish();
        }

        private void Finish()
        {
            if (!isPlaying) return;
            isPlaying = false;
            var callback = returnCallback;
            returnCallback = null;
            gameObject.SetActive(false);
            callback?.Invoke(poolKey, this);
        }
    }
}
