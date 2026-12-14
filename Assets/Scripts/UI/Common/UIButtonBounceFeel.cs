using UnityEngine;
using UnityEngine.EventSystems;

namespace EndlessBattle.UI.Common
{
    /// <summary>
    /// Decoupled Game-Feel micro-interaction for UI buttons (hover/press scale bounce using unscaledDeltaTime).
    /// Attach to any Button without modifying main UI controller scripts.
    /// </summary>
    public class UIButtonBounceFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private float hoverScale = 1.05f;
        [SerializeField] private float pressedScale = 0.93f;
        [SerializeField] private float lerpSpeed = 18f;

        private Vector3 baseScale = Vector3.one;
        private float targetScaleMul = 1f;
        private bool isHovered;

        private void Awake()
        {
            baseScale = transform.localScale;
        }

        private void OnEnable()
        {
            targetScaleMul = 1f;
            isHovered = false;
            transform.localScale = baseScale;
        }

        private void Update()
        {
            Vector3 desired = baseScale * targetScaleMul;
            if ((transform.localScale - desired).sqrMagnitude > 0.00001f)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, desired, Mathf.Clamp01(Time.unscaledDeltaTime * lerpSpeed));
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            isHovered = true;
            targetScaleMul = hoverScale;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
            targetScaleMul = 1f;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            targetScaleMul = pressedScale;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            targetScaleMul = isHovered ? hoverScale : 1f;
        }
    }
}
