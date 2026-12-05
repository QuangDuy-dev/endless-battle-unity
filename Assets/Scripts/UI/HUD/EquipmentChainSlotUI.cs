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

        public void SetConnectorVisible(bool visible)
        {
            if (connectorLineRight != null)
            {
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

            if (elementBorderImage != null)
            {
                elementBorderImage.color = PixelFxPaletteMapper.GetElementColor(item.Data.ElementalType);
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
                    ? new Color(0.55f, 0.55f, 0.6f, 0.85f)
                    : Color.white;
            }

            bool isCd = state == ChainSlotVisualState.Cooldown;
            if (cooldownDimOverlay != null) cooldownDimOverlay.gameObject.SetActive(isCd);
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
        }

        private void Update()
        {
            if (currentState == ChainSlotVisualState.Acting && actingHighlightImage != null)
            {
                float t = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) * 0.5f;
                Color c = Color.Lerp(new Color(1f, 0.85f, 0.25f, 0.75f), new Color(1f, 1f, 0.85f, 1f), t);
                actingHighlightImage.color = c;
                float scale = 1f + 0.06f * t;
                actingHighlightImage.rectTransform.localScale = new Vector3(scale, scale, 1f);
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
            else if (currentState == ChainSlotVisualState.Acting && boundSkill != null && castProgressFill != null)
            {
                castProgressFill.fillAmount = Mathf.Clamp01(boundSkill.CastProgress);
            }
        }
    }
}
