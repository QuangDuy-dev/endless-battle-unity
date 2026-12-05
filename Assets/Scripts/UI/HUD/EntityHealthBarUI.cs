using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Combat.Entities;

namespace EndlessBattle.UI.HUD
{
    public class EntityHealthBarUI : MonoBehaviour
    {
        [SerializeField] private Slider healthSlider;
        [SerializeField] private Slider shieldSlider;
        [SerializeField] private Image healthFillImage;
        [SerializeField] private TextMeshProUGUI hpText;
        [SerializeField] private TextMeshProUGUI nameText;
        // Painted feet/contact shadow sit at +1.1 above root; place slim bar right underneath at +0.72
        [SerializeField] private Vector3 worldOffset = new Vector3(0, 0.72f, 0);

        private CombatEntity boundEntity;

        public void Bind(CombatEntity entity, string displayName = null, bool isPlayerSide = true)
        {
            Unbind();

            boundEntity = entity;
            if (nameText != null)
            {
                // Keep slim health bar clean under contact shadow (hide cluttered unit name)
                nameText.gameObject.SetActive(false);
            }
            if (healthFillImage != null)
            {
                healthFillImage.color = isPlayerSide
                    ? new Color(0.2f, 0.85f, 0.35f, 1f)
                    : new Color(0.9f, 0.22f, 0.22f, 1f);
            }

            if (boundEntity != null && boundEntity.Health != null)
            {
                boundEntity.Health.OnHealthChanged += UpdateHealth;
                boundEntity.Health.OnShieldChanged += UpdateShield;
                UpdateHealth(boundEntity.Health.CurrentHP, boundEntity.Health.MaxHP);
                UpdateShield(boundEntity.Health.CurrentShield, boundEntity.Health.MaxShield);
            }
        }

        private void LateUpdate()
        {
            if (boundEntity == null)
            {
                gameObject.SetActive(false);
                return;
            }
            transform.position = boundEntity.transform.position + worldOffset;
        }

        private void UpdateHealth(float current, float max)
        {
            if (healthSlider != null && max > 0f)
            {
                healthSlider.value = Mathf.Clamp01(current / max);
            }
            if (hpText != null)
            {
                hpText.text = $"{Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
            }
        }

        private void UpdateShield(float current, float max)
        {
            if (shieldSlider != null)
            {
                shieldSlider.gameObject.SetActive(current > 0f);
                shieldSlider.value = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            }
        }

        private void Unbind()
        {
            if (boundEntity != null && boundEntity.Health != null)
            {
                boundEntity.Health.OnHealthChanged -= UpdateHealth;
                boundEntity.Health.OnShieldChanged -= UpdateShield;
            }
            boundEntity = null;
        }

        private void OnDestroy()
        {
            Unbind();
        }
    }
}
