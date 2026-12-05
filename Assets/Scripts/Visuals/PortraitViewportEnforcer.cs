using UnityEngine;

namespace EndlessBattle.Visuals
{
    /// <summary>
    /// Enforces a crisp 9:16 Portrait camera viewport on any screen/Editor aspect ratio
    /// so the game never stretches horizontally or shows unintended side margins.
    /// Matches UI CanvasScaler (1080x1920, matchWidthOrHeight = 1) pixel-for-pixel.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public class PortraitViewportEnforcer : MonoBehaviour
    {
        [SerializeField] private float targetAspect = 9f / 16f;

        private Camera cam;
        private int lastWidth;
        private int lastHeight;

        private void OnEnable()
        {
            cam = GetComponent<Camera>();
            ApplyViewport();
        }

        private void LateUpdate()
        {
            if (Screen.width != lastWidth || Screen.height != lastHeight)
            {
                ApplyViewport();
            }
        }

        public void ApplyViewport()
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (cam == null || Screen.height <= 0) return;

            lastWidth = Screen.width;
            lastHeight = Screen.height;

            float windowAspect = (float)Screen.width / Screen.height;
            float scaleHeight = windowAspect / targetAspect;

            if (scaleHeight < 1.0f)
            {
                // Taller than 9:16 -> letterbox top/bottom
                cam.rect = new Rect(0f, (1.0f - scaleHeight) * 0.5f, 1.0f, scaleHeight);
            }
            else
            {
                // Wider than 9:16 (e.g. 16:9 PC/Editor) -> pillarbox left/right to crisp 9:16 frame
                float scaleWidth = 1.0f / scaleHeight;
                cam.rect = new Rect((1.0f - scaleWidth) * 0.5f, 0f, scaleWidth, 1.0f);
            }
        }
    }
}
