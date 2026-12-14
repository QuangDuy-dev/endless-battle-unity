using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core;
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
        private string lastRawSkillName;

        public void BindEntity(CombatEntity entity)
        {
            trackedEntity = entity;
        }

        private void OnEnable()
        {
            CombatEventBus.SkillCastingStarted += OnSkillCastingStarted;
            LocalizationManager.OnLanguageChanged += RefreshLocalizedSkillLabel;
            if (!isCasting)
            {
                ResetIdleState();
            }
            else
            {
                RefreshLocalizedSkillLabel();
            }
        }

        private void OnDisable()
        {
            CombatEventBus.SkillCastingStarted -= OnSkillCastingStarted;
            LocalizationManager.OnLanguageChanged -= RefreshLocalizedSkillLabel;
        }

        private void RefreshLocalizedSkillLabel()
        {
            if (skillNameText == null) return;
            if (isCasting)
            {
                skillNameText.text = !string.IsNullOrEmpty(lastRawSkillName)
                    ? LocalizationManager.TranslateDynamic(lastRawSkillName)
                    : LocalizationManager.Get("hud.casting", "Đang thi triển...");
            }
            else
            {
                skillNameText.text = LocalizationManager.Get("hud.waiting_skill", "Chờ kỹ năng...");
            }
        }

        private void OnSkillCastingStarted(SkillCastContext context)
        {
            if (trackedEntity != null && !ReferenceEquals(context.Caster, trackedEntity)) return;

            currentCastDuration = context.CastDuration;
            currentCastElapsed = 0f;
            isCasting = currentCastDuration > 0f;

            var skillSO = context.Skill as SkillDefinitionSO;
            lastRawSkillName = skillSO != null ? skillSO.SkillName : null;

            if (skillNameText != null)
            {
                skillNameText.text = !string.IsNullOrEmpty(lastRawSkillName)
                    ? LocalizationManager.TranslateDynamic(lastRawSkillName)
                    : LocalizationManager.Get("hud.casting", "Đang thi triển...");
            }

            if (skillIcon != null && skillSO != null)
            {
                skillIcon.sprite = skillSO.Icon;
                skillIcon.gameObject.SetActive(skillIcon.sprite != null);
            }

            if (fillImage != null && skillSO != null)
            {
                var elem = context.EffectiveElement != EndlessBattle.Core.Enums.ElementalType.None
                    ? context.EffectiveElement
                    : skillSO.ElementalType;
                fillImage.color = PixelFxPaletteMapper.GetElementColor(elem);
            }

            SetVisible(isCasting || !hideWhenIdle);
            UpdateProgress(0f);
        }

        private void Update()
        {
            if (trackedEntity != null && trackedEntity.SkillQueue != null)
            {
                var active = trackedEntity.SkillQueue.CurrentCastingSkill;
                if (active == null || !active.IsCasting)
                {
                    if (isCasting)
                    {
                        isCasting = false;
                        ResetIdleState();
                    }
                    return;
                }

                isCasting = true;
                currentCastDuration = active.Definition != null ? active.Definition.CastDuration : currentCastDuration;
                currentCastElapsed = active.CastTimer;
                SetVisible(true);
                UpdateProgress(active.CastProgress);
                return;
            }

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
            lastRawSkillName = null;
            if (progressSlider != null) progressSlider.value = 0f;
            if (skillNameText != null) skillNameText.text = LocalizationManager.Get("hud.waiting_skill", "Chờ kỹ năng...");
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
