using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Core.Enums;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.UI.Common;

namespace EndlessBattle.UI.Inventory
{
    public class EquipmentSlotUI : MonoBehaviour
    {
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image iconImage;
        [SerializeField] private Image elementBorderImage;
        [SerializeField] private Image selectedHighlight;
        [SerializeField] private Sprite fallbackItemSprite;
        [SerializeField] private TextMeshProUGUI levelText;
        [SerializeField] private GameObject weightBadgeRoot;
        [SerializeField] private TextMeshProUGUI weightText;
        [SerializeField] private ElementBadgeStripUI elementBadgeStrip;
        [SerializeField] private Button actionButton;

        public InventoryItem BoundItem { get; private set; }
        public event Action<EquipmentSlotUI> OnSlotClicked;

        private void Awake()
        {
            if (actionButton == null)
            {
                actionButton = GetComponent<Button>();
            }
            if (actionButton != null)
            {
                actionButton.onClick.AddListener(() => OnSlotClicked?.Invoke(this));
            }
            SetSelected(false);
        }

        public void Bind(InventoryItem item)
        {
            BoundItem = item;
            if (item == null)
            {
                Clear();
                return;
            }

            Sprite icon = item.DisplayIcon != null ? item.DisplayIcon : fallbackItemSprite;
            if (iconImage != null)
            {
                iconImage.sprite = icon;
                iconImage.color = Color.white;
                iconImage.preserveAspect = true;
                iconImage.gameObject.SetActive(icon != null);
            }

            if (item.Kind == InventoryItemKind.Equipment && item.Data != null)
            {
                if (elementBorderImage != null)
                {
                    elementBorderImage.color = new Color(0.44f, 0.36f, 0.28f, 0.85f);
                }
                if (elementBadgeStrip != null)
                {
                    elementBadgeStrip.SetElements(item.EffectiveElements);
                }
                if (levelText != null)
                {
                    levelText.text = $"+{item.Level}";
                }
                if (weightBadgeRoot != null)
                {
                    weightBadgeRoot.SetActive(true);
                }
                if (weightText != null)
                {
                    weightText.text = $"{item.Data.Weight}W";
                }
            }
            else if (item.Kind == InventoryItemKind.RewardChest && item.ChestData != null)
            {
                if (elementBorderImage != null)
                {
                    elementBorderImage.color = new Color(0.95f, 0.72f, 0.20f, 0.95f);
                }
                if (elementBadgeStrip != null) elementBadgeStrip.Clear();
                if (levelText != null) levelText.text = string.Empty;
                if (weightBadgeRoot != null) weightBadgeRoot.SetActive(true);
                if (weightText != null) weightText.text = "Rương";
            }
            else if (item.Kind == InventoryItemKind.DungeonKey && item.KeyData != null)
            {
                if (elementBorderImage != null)
                {
                    elementBorderImage.color = new Color(0.35f, 0.85f, 0.95f, 0.95f);
                }
                if (elementBadgeStrip != null) elementBadgeStrip.Clear();
                if (levelText != null) levelText.text = string.Empty;
                if (weightBadgeRoot != null) weightBadgeRoot.SetActive(true);
                if (weightText != null) weightText.text = $"x{item.Quantity}";
            }
            else
            {
                Clear();
            }
        }

        public void SetSelected(bool selected)
        {
            if (selectedHighlight != null)
            {
                selectedHighlight.gameObject.SetActive(selected);
            }
        }

        public void Clear()
        {
            BoundItem = null;
            if (iconImage != null)
            {
                iconImage.sprite = null;
                iconImage.gameObject.SetActive(false);
            }
            if (elementBorderImage != null) elementBorderImage.color = new Color(0.35f, 0.35f, 0.4f, 0.7f);
            if (levelText != null) levelText.text = string.Empty;
            if (weightBadgeRoot != null) weightBadgeRoot.SetActive(false);
            if (weightText != null) weightText.text = string.Empty;
            if (elementBadgeStrip != null) elementBadgeStrip.Clear();
            SetSelected(false);
        }
    }
}
