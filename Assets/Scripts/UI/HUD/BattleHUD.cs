using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core;
using EndlessBattle.Core.Events;
using EndlessBattle.UI.Windows;

namespace EndlessBattle.UI.HUD
{
    public class BattleHUD : MonoBehaviour
    {
        [Header("Top Status Strip (Portrait 9:16)")]
        [SerializeField] private TextMeshProUGUI waveText;
        [SerializeField] private TextMeshProUGUI goldText;
        [SerializeField] private TextMeshProUGUI expText;
        [SerializeField] private Slider expSlider;
        [SerializeField] private Slider heroHpSlider;
        [SerializeField] private Slider heroShieldSlider;
        [SerializeField] private TextMeshProUGUI heroHpText;

        [Header("Top Equipment Chain & TravelBook")]
        [SerializeField] private EquipmentChainHUD equipmentChainHUD;
        [SerializeField] private TravelBookMenuUI travelBookMenuUI;
        [SerializeField] private CastProgressBar castProgressBar;
        [SerializeField] private QueueViewerUI queueViewer;

        [Header("Event Banner (Wave Clear / Loot / Revive)")]
        [SerializeField] private GameObject statusBannerRoot;
        [SerializeField] private TextMeshProUGUI statusBannerText;

        private CombatEntity boundHero;
        private bool hasSubWaveLabel;
        private float statusBannerTimer;
        private int lastGold;

        public CastProgressBar CastBar => castProgressBar;
        public QueueViewerUI QueueViewer => queueViewer;
        public EquipmentChainHUD ChainHUD => equipmentChainHUD;
        public TravelBookMenuUI TravelBook => travelBookMenuUI;

        private void OnEnable()
        {
            CombatEventBus.WaveStarted += OnWaveStarted;
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        }

        private void OnDisable()
        {
            CombatEventBus.WaveStarted -= OnWaveStarted;
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            UnbindHero();
            hasSubWaveLabel = false;
        }

        private void OnLanguageChanged()
        {
            UpdateGold(lastGold);
        }

        public void BindHero(CombatEntity hero)
        {
            UnbindHero();
            boundHero = hero;

            if (castProgressBar != null) castProgressBar.BindEntity(hero);

            if (boundHero != null && boundHero.Health != null)
            {
                boundHero.Health.OnHealthChanged += UpdateHeroHealth;
                boundHero.Health.OnShieldChanged += UpdateHeroShield;
                UpdateHeroHealth(boundHero.Health.CurrentHP, boundHero.Health.MaxHP);
                UpdateShieldDisplay(boundHero.Health.CurrentShield, boundHero.Health.MaxShield);
            }
        }

        private void UnbindHero()
        {
            if (boundHero != null && boundHero.Health != null)
            {
                boundHero.Health.OnHealthChanged -= UpdateHeroHealth;
                boundHero.Health.OnShieldChanged -= UpdateHeroShield;
            }
            boundHero = null;
        }

        private void UpdateHeroHealth(float current, float max)
        {
            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (heroHpSlider != null) heroHpSlider.value = ratio;
            if (heroHpText != null) heroHpText.text = $"HP: {Mathf.CeilToInt(current)}/{Mathf.CeilToInt(max)}";
        }

        private void UpdateHeroShield(float current, float max)
        {
            UpdateShieldDisplay(current, max);
        }

        private void UpdateShieldDisplay(float current, float max)
        {
            if (heroShieldSlider != null)
            {
                heroShieldSlider.gameObject.SetActive(current > 0f);
                heroShieldSlider.value = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            }
        }

        private void OnWaveStarted(WaveEventContext ctx)
        {
            if (waveText != null && !hasSubWaveLabel)
            {
                waveText.text = $"R{ctx.RoundIndex} - Wave {ctx.WaveIndex}/{ctx.TotalWaves}";
            }
        }

        public void UpdateSubWaveLabel(int roundIndex, int waveIndex, int subWaveIndex, int totalSubWaves)
        {
            hasSubWaveLabel = true;
            if (waveText != null)
            {
                waveText.text = $"R{roundIndex} W{waveIndex} ({subWaveIndex}/{Mathf.Max(1, totalSubWaves)})";
            }
        }

        public void UpdateGold(int currentGold)
        {
            lastGold = currentGold;
            if (goldText != null)
            {
                string goldLabel = LocalizationManager.Get("hud.gold", "Vàng");
                goldText.text = $"{goldLabel}: {currentGold:N0}";
            }
        }

        public void ShowStatusBanner(string message, Color color, float duration = 2.0f)
        {
            if (statusBannerRoot == null || statusBannerText == null) return;
            statusBannerText.text = message;
            statusBannerText.color = color;
            statusBannerRoot.SetActive(true);
            statusBannerTimer = Mathf.Max(0.5f, duration);
        }

        private void Update()
        {
            if (statusBannerTimer > 0f)
            {
                statusBannerTimer -= Time.unscaledDeltaTime;
                if (statusBannerTimer <= 0f && statusBannerRoot != null)
                {
                    statusBannerRoot.SetActive(false);
                }
            }
        }

        public void UpdateExp(float current, float required, int level)
        {
            if (expText != null)
            {
                expText.text = $"Lv.{level} ({Mathf.FloorToInt(current)}/{Mathf.CeilToInt(required)})";
            }
            if (expSlider != null)
            {
                expSlider.value = required > 0f ? Mathf.Clamp01(current / required) : 1f;
            }
        }
    }
}
