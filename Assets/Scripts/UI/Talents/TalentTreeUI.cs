using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Progression.Player;

namespace EndlessBattle.UI.Talents
{
    public class TalentTreeUI : MonoBehaviour
    {
        [Header("Header Info")]
        [SerializeField] private TextMeshProUGUI wishStarsText;
        [SerializeField] private TextMeshProUGUI playerLevelText;

        [Header("Branch Nodes (8 TalentTreeManager Nodes)")]
        [SerializeField] private Button upgradeCdrButton;
        [SerializeField] private TextMeshProUGUI cdrLevelText;

        [SerializeField] private Button upgradeLifestealButton;
        [SerializeField] private TextMeshProUGUI lifestealLevelText;

        [SerializeField] private Button upgradePhysicalPenButton;
        [SerializeField] private TextMeshProUGUI physicalPenLevelText;

        [SerializeField] private Button upgradeMagicPenButton;
        [SerializeField] private TextMeshProUGUI magicPenLevelText;

        [SerializeField] private Button upgradeDamageAmpButton;
        [SerializeField] private TextMeshProUGUI damageAmpLevelText;

        [SerializeField] private Button upgradeDamageReductionButton;
        [SerializeField] private TextMeshProUGUI damageReductionLevelText;

        [SerializeField] private Button upgradeWeightCapacityButton;
        [SerializeField] private TextMeshProUGUI weightCapacityLevelText;

        [SerializeField] private Button upgradeEquipSlotButton;
        [SerializeField] private TextMeshProUGUI equipSlotLevelText;

        private TalentTreeManager talentManager;
        private PlayerProgression playerProgression;
        private bool buttonsInitialized = false;

        public void Bind(TalentTreeManager manager, PlayerProgression prog)
        {
            if (talentManager != null)
            {
                talentManager.OnTalentLevelUp -= OnTalentChanged;
            }
            if (playerProgression != null)
            {
                playerProgression.OnWishStarChanged -= UpdateWishStars;
                playerProgression.OnLevelUp -= UpdateLevel;
            }

            talentManager = manager;
            playerProgression = prog;

            if (talentManager != null)
            {
                talentManager.OnTalentLevelUp += OnTalentChanged;
            }
            if (playerProgression != null)
            {
                playerProgression.OnWishStarChanged += UpdateWishStars;
                playerProgression.OnLevelUp += UpdateLevel;
                UpdateWishStars(playerProgression.WishStars);
                UpdateLevel(playerProgression.CurrentLevel);
            }

            SetupButtons();
            RefreshAllNodes();
        }

        private void SetupButtons()
        {
            if (buttonsInitialized) return;
            buttonsInitialized = true;

            if (upgradeCdrButton != null) upgradeCdrButton.onClick.AddListener(() => Upgrade("talent_cdr"));
            if (upgradeLifestealButton != null) upgradeLifestealButton.onClick.AddListener(() => Upgrade("talent_lifesteal"));
            if (upgradePhysicalPenButton != null) upgradePhysicalPenButton.onClick.AddListener(() => Upgrade("talent_p_pen"));
            if (upgradeMagicPenButton != null) upgradeMagicPenButton.onClick.AddListener(() => Upgrade("talent_m_pen"));
            if (upgradeDamageAmpButton != null) upgradeDamageAmpButton.onClick.AddListener(() => Upgrade("talent_dmg_amp"));
            if (upgradeDamageReductionButton != null) upgradeDamageReductionButton.onClick.AddListener(() => Upgrade("talent_dmg_red"));
            if (upgradeWeightCapacityButton != null) upgradeWeightCapacityButton.onClick.AddListener(() => Upgrade("talent_weight"));
            if (upgradeEquipSlotButton != null) upgradeEquipSlotButton.onClick.AddListener(() => Upgrade("talent_equip_slot"));
        }

        private void Upgrade(string talentId)
        {
            if (talentManager != null)
            {
                talentManager.UpgradeTalent(talentId);
                RefreshAllNodes();
            }
        }

        private void OnTalentChanged(string id, int level)
        {
            RefreshAllNodes();
        }

        private void UpdateWishStars(int stars)
        {
            if (wishStarsText != null)
            {
                wishStarsText.text = $"Sao Ước Nguyện: {stars}";
            }
            RefreshAllNodes();
        }

        private void UpdateLevel(int level)
        {
            if (playerLevelText != null)
            {
                playerLevelText.text = $"Cấp độ: {level}/90";
            }
        }

        public void RefreshAllNodes()
        {
            if (talentManager == null) return;

            UpdateNodeDisplay("talent_cdr", "Giảm Hồi Chiêu", "%", cdrLevelText, upgradeCdrButton);
            UpdateNodeDisplay("talent_lifesteal", "Hút Máu", "%", lifestealLevelText, upgradeLifestealButton);
            UpdateNodeDisplay("talent_p_pen", "Xuyên Giáp VL", "%", physicalPenLevelText, upgradePhysicalPenButton);
            UpdateNodeDisplay("talent_m_pen", "Xuyên Kháng Phép", "%", magicPenLevelText, upgradeMagicPenButton);
            UpdateNodeDisplay("talent_dmg_amp", "Tăng Sát Thương", "%", damageAmpLevelText, upgradeDamageAmpButton);
            UpdateNodeDisplay("talent_dmg_red", "Giảm Sát Thương", "%", damageReductionLevelText, upgradeDamageReductionButton);
            UpdateNodeDisplay("talent_weight", "Sức Chứa", "W", weightCapacityLevelText, upgradeWeightCapacityButton);
            UpdateNodeDisplay("talent_equip_slot", "Mở Ô Trang Bị", " Ô", equipSlotLevelText, upgradeEquipSlotButton, baseOffset: 3);
        }

        private void UpdateNodeDisplay(string talentId, string label, string unit, TextMeshProUGUI text, Button btn, int baseOffset = 0)
        {
            int lvl = talentManager.GetTalentLevel(talentId);
            int maxLvl = 10;
            float bonus = 0f;
            for (int i = 0; i < talentManager.TalentNodes.Count; i++)
            {
                var node = talentManager.TalentNodes[i];
                if (node != null && node.TalentId == talentId)
                {
                    maxLvl = node.MaxLevel;
                    bonus = node.GetTotalBonus(lvl);
                    break;
                }
            }

            if (text != null)
            {
                text.text = baseOffset > 0
                    ? $"{label}\n{baseOffset + lvl}/{baseOffset + maxLvl} (+{bonus:0.#}{unit})"
                    : $"{label}\nCấp {lvl}/{maxLvl} (+{bonus:0.#}{unit})";
            }
            if (btn != null)
            {
                btn.interactable = talentManager.CanUpgradeTalent(talentId);
            }
        }

        private void OnDestroy()
        {
            if (talentManager != null)
            {
                talentManager.OnTalentLevelUp -= OnTalentChanged;
            }
            if (playerProgression != null)
            {
                playerProgression.OnWishStarChanged -= UpdateWishStars;
                playerProgression.OnLevelUp -= UpdateLevel;
            }
        }
    }
}
