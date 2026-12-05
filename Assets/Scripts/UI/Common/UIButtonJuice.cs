using UnityEngine;
using UnityEngine.EventSystems;
using EndlessBattle.Visuals;

namespace EndlessBattle.UI.Common
{
    /// <summary>
    /// Tactile Hover/Press/Click scale bounce + SFX for all game UI buttons.
    /// Runs on unscaledDeltaTime so it stays responsive even when combat is paused.
    /// </summary>
    public class UIButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        [SerializeField] private float hoverScale = 1.05f;
        [SerializeField] private float pressScale = 0.94f;
        [SerializeField] private float lerpSpeed = 18f;
        [SerializeField] private bool playClickSfx = true;

        private Vector3 baseScale = Vector3.one;
        private Vector3 targetScale = Vector3.one;
        private bool hovered;
        private bool pressed;

        private void Awake()
        {
            baseScale = transform.localScale;
            targetScale = baseScale;
        }

        private void OnDisable()
        {
            hovered = false;
            pressed = false;
            transform.localScale = baseScale;
            targetScale = baseScale;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            UpdateTarget();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            pressed = false;
            UpdateTarget();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            pressed = true;
            UpdateTarget();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
            UpdateTarget();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (playClickSfx)
            {
                ProceduralAudioService.Instance.PlayClick();
            }
        }

        private void UpdateTarget()
        {
            float factor = pressed ? pressScale : (hovered ? hoverScale : 1f);
            targetScale = baseScale * factor;
        }

        private void Update()
        {
            if (Vector3.SqrMagnitude(transform.localScale - targetScale) > 0.00001f)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Mathf.Clamp01(Time.unscaledDeltaTime * lerpSpeed));
            }
        }
    }
}
