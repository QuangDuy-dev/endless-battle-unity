using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Visuals;

namespace EndlessBattle.UI.HUD
{
    public enum ChainSlotVisualState
    {
        Empty,
        Ready,
        Cooldown,
        Acting
    }

    public class EquipmentChainSlotUI : MonoBehaviour
    {
        [Header("Visuals")]
        [SerializeField] private Image frameImage;
        [SerializeField] private Image elementBorderImage;
        [SerializeField] private Image iconImage;
        [SerializeField] private Image cooldownDimOverlay;
        [SerializeField] private Image cooldownFillImage;
        [SerializeField] private Image actingHighlightImage;
        [SerializeField] private Image castProgressFill;
        [SerializeField] private Image connectorLineRight;

        [Header("Labels")]
        [SerializeField] private TextMeshProUGUI cooldownText;
        [SerializeField] private TextMeshProUGUI queueOrderText;

        [Header("Acting Sparkle")]
        [SerializeField] private float pulseSpeed = 8f;

        private ChainSlotVisualState currentState = ChainSlotVisualState.Empty;
        private SkillInstance boundSkill;
        private Color activeElementColor = new Color(1f, 0.82f, 0.35f, 1f);

        public void SetConnectorVisible(bool visible)
        {
            if (connectorLineRight != null)
            {
                connectorLineRight.transform.SetAsFirstSibling();
                connectorLineRight.gameObject.SetActive(visible);
            }
        }

        public void Bind(InventoryItem item, SkillInstance skill, int queuePosition)
        {
            boundSkill = skill;

            if (item == null || item.Data == null)
            {
                SetEmpty();
                return;
            }

            if (iconImage != null)
            {
                iconImage.sprite = item.Data.Icon;
                iconImage.color = Color.white;
                iconImage.gameObject.SetActive(item.Data.Icon != null);
            }

            activeElementColor = PixelFxPaletteMapper.GetElementColor(item.EffectiveElement);
            if (elementBorderImage != null)
            {
                elementBorderImage.color = activeElementColor;
            }

            if (skill == null)
            {
                SetState(ChainSlotVisualState.Ready, 0f, 0f, queuePosition);
                return;
            }

            if (skill.IsCasting)
            {
                SetState(ChainSlotVisualState.Acting, skill.CastProgress, 0f, 0);
            }
            else if (skill.IsInCooldown)
            {
                SetState(ChainSlotVisualState.Cooldown, 1f - skill.CooldownProgress, skill.CooldownTimer, -1);
            }
            else
            {
                SetState(ChainSlotVisualState.Ready, 0f, 0f, queuePosition);
            }
        }

        public void SetEmpty()
        {
            boundSkill = null;
            currentState = ChainSlotVisualState.Empty;

            if (iconImage != null) iconImage.gameObject.SetActive(false);
            if (elementBorderImage != null) elementBorderImage.color = new Color(0.3f, 0.3f, 0.35f, 0.5f);
            if (frameImage != null) frameImage.color = new Color(0.6f, 0.6f, 0.65f, 0.55f);
            if (cooldownDimOverlay != null) cooldownDimOverlay.gameObject.SetActive(false);
            if (cooldownFillImage != null) cooldownFillImage.gameObject.SetActive(false);
            if (actingHighlightImage != null) actingHighlightImage.gameObject.SetActive(false);
            if (castProgressFill != null) castProgressFill.gameObject.SetActive(false);
            if (cooldownText != null) cooldownText.text = string.Empty;
            if (queueOrderText != null) queueOrderText.text = string.Empty;
        }

        private void SetState(ChainSlotVisualState state, float progress, float remainingCd, int queuePos)
        {
            currentState = state;

            if (frameImage != null)
            {
                frameImage.color = state == ChainSlotVisualState.Cooldown
                    ? new Color(0.65f, 0.65f, 0.7f, 0.9f)
                    : Color.white;
            }

            if (iconImage != null)
            {
                iconImage.color = state == ChainSlotVisualState.Cooldown
                    ? new Color(0.78f, 0.80f, 0.86f, 0.94f)
                    : Color.white;
            }

            bool isCd = state == ChainSlotVisualState.Cooldown;
            if (cooldownDimOverlay != null)
            {
                cooldownDimOverlay.gameObject.SetActive(isCd);
                if (isCd)
                {
                    var dc = cooldownDimOverlay.color;
                    dc.a = Mathf.Min(dc.a, 0.42f);
                    cooldownDimOverlay.color = dc;
                }
            }
            if (cooldownFillImage != null)
            {
                cooldownFillImage.gameObject.SetActive(isCd);
                if (isCd) cooldownFillImage.fillAmount = Mathf.Clamp01(progress);
            }
            if (cooldownText != null)
            {
                cooldownText.text = isCd ? $"{remainingCd:F1}s" : string.Empty;
            }

            bool isActing = state == ChainSlotVisualState.Acting;
            if (actingHighlightImage != null) actingHighlightImage.gameObject.SetActive(isActing);
            if (castProgressFill != null)
            {
                castProgressFill.gameObject.SetActive(isActing);
                if (isActing) castProgressFill.fillAmount = Mathf.Clamp01(progress);
            }

            if (queueOrderText != null)
            {
                queueOrderText.text = state == ChainSlotVisualState.Ready && queuePos > 0
                    ? queuePos.ToString()
                    : string.Empty;
            }

            if (connectorLineRight != null)
            {
                connectorLineRight.color = isActing
                    ? Color.Lerp(Color.white, activeElementColor, 0.55f)
                    : Color.white;
            }
        }

        private void Update()
        {
            if (currentState == ChainSlotVisualState.Acting && actingHighlightImage != null)
            {
                float t = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) * 0.5f;
                // Keep acting highlight strictly as a subtle glowing border tint so the weapon icon stays 100% readable!
                Color c = Color.Lerp(new Color(1f, 0.85f, 0.25f, 0.9f), new Color(1f, 1f, 0.78f, 1f), t);
                actingHighlightImage.color = c;
                float scale = 1f + 0.05f * t;
                actingHighlightImage.rectTransform.localScale = new Vector3(scale, scale, 1f);
                if (boundSkill != null && castProgressFill != null)
                {
                    castProgressFill.fillAmount = Mathf.Clamp01(boundSkill.CastProgress);
                }
                if (connectorLineRight != null)
                {
                    connectorLineRight.color = Color.Lerp(new Color(1f, 0.90f, 0.65f, 1f), activeElementColor, 0.35f + 0.35f * t);
                }
            }
            else if (currentState == ChainSlotVisualState.Cooldown && boundSkill != null)
            {
                if (cooldownFillImage != null)
                {
                    cooldownFillImage.fillAmount = Mathf.Clamp01(1f - boundSkill.CooldownProgress);
                }
                if (cooldownText != null)
                {
                    cooldownText.text = boundSkill.CooldownTimer > 0f ? $"{boundSkill.CooldownTimer:F1}s" : string.Empty;
                }
            }
        }
    }
}
