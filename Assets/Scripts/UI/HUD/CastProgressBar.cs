using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Visuals;

namespace EndlessBattle.UI.HUD
{
    public class CastProgressBar : MonoBehaviour
    {
        [SerializeField] private Slider progressSlider;
        [SerializeField] private Image fillImage;
        [SerializeField] private TextMeshProUGUI skillNameText;
        [SerializeField] private TextMeshProUGUI castTimeText;
        [SerializeField] private Image skillIcon;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private bool hideWhenIdle = true;

        private CombatEntity trackedEntity;
        private float currentCastDuration = 0f;
        private float currentCastElapsed = 0f;
        private bool isCasting = false;

        public void BindEntity(CombatEntity entity)
        {
            trackedEntity = entity;
        }

        private void OnEnable()
        {
            CombatEventBus.SkillCastingStarted += OnSkillCastingStarted;
            if (!isCasting)
            {
                ResetIdleState();
            }
        }

        private void OnDisable()
        {
            CombatEventBus.SkillCastingStarted -= OnSkillCastingStarted;
        }

        private void OnSkillCastingStarted(SkillCastContext context)
        {
            if (trackedEntity != null && !ReferenceEquals(context.Caster, trackedEntity)) return;

            currentCastDuration = context.CastDuration;
            currentCastElapsed = 0f;
            isCasting = currentCastDuration > 0f;

            var skillSO = context.Skill as SkillDefinitionSO;

            if (skillNameText != null)
            {
                skillNameText.text = skillSO != null ? skillSO.SkillName : "Đang thi triển...";
            }

            if (skillIcon != null && skillSO != null)
            {
                skillIcon.sprite = skillSO.Icon;
                skillIcon.gameObject.SetActive(skillIcon.sprite != null);
            }

            if (fillImage != null && skillSO != null)
            {
                fillImage.color = PixelFxPaletteMapper.GetElementColor(skillSO.ElementalType);
            }

            SetVisible(isCasting || !hideWhenIdle);
            UpdateProgress(0f);
        }

        private void Update()
        {
            if (!isCasting) return;

            currentCastElapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(currentCastElapsed / currentCastDuration);
            UpdateProgress(progress);

            if (currentCastElapsed >= currentCastDuration)
            {
                isCasting = false;
                ResetIdleState();
            }
        }

        private void UpdateProgress(float value)
        {
            if (progressSlider != null)
            {
                progressSlider.value = value;
            }
            if (castTimeText != null && isCasting)
            {
                castTimeText.text = $"{currentCastElapsed:F1}s / {currentCastDuration:F1}s";
            }
        }

        private void ResetIdleState()
        {
            if (progressSlider != null) progressSlider.value = 0f;
            if (skillNameText != null) skillNameText.text = "Chờ kỹ năng...";
            if (castTimeText != null) castTimeText.text = "0.0s";
            SetVisible(!hideWhenIdle);
        }

        private void SetVisible(bool visible)
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = visible ? 1f : 0f;
                canvasGroup.interactable = visible;
                canvasGroup.blocksRaycasts = visible;
            }
            else if (hideWhenIdle)
            {
                gameObject.SetActive(visible);
            }
        }
    }
}
