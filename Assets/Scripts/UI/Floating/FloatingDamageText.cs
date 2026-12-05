using TMPro;
using UnityEngine;

namespace EndlessBattle.UI.Floating
{
    public class FloatingDamageText : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI textComponent;
        [SerializeField] private float floatSpeed = 1.5f;
        [SerializeField] private float lifetime = 0.85f;
        [SerializeField] private AnimationCurve scaleCurve = AnimationCurve.EaseInOut(0, 1.3f, 1, 0.85f);

        private float elapsed = 0f;
        private Color baseColor = Color.white;
        private Vector3 startPos;

        public void Initialize(string text, Color color, Vector3 worldPosition)
        {
            if (textComponent != null)
            {
                textComponent.text = text;
                textComponent.color = color;
            }
            baseColor = color;
            transform.position = worldPosition;
            startPos = worldPosition;
            elapsed = 0f;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / lifetime);

            transform.position = startPos + Vector3.up * (floatSpeed * elapsed);
            float scale = scaleCurve != null ? scaleCurve.Evaluate(progress) : 1f;
            transform.localScale = new Vector3(0.015f * scale, 0.015f * scale, 0.015f);

            if (textComponent != null)
            {
                Color c = baseColor;
                c.a = 1f - progress;
                textComponent.color = c;
            }

            if (elapsed >= lifetime)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
