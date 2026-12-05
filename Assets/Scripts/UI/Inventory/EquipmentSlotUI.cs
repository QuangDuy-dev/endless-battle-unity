using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Visuals;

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
        [SerializeField] private TextMeshProUGUI weightText;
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
            if (item != null && item.Data != null)
            {
                if (iconImage != null)
                {
                    Sprite icon = item.Data.Icon != null ? item.Data.Icon : fallbackItemSprite;
                    iconImage.sprite = icon;
                    iconImage.color = Color.white;
                    iconImage.preserveAspect = true;
                    iconImage.gameObject.SetActive(icon != null);
                }

                if (elementBorderImage != null)
                {
                    elementBorderImage.color = PixelFxPaletteMapper.GetElementColor(item.Data.ElementalType);
                }

                if (levelText != null)
                {
                    levelText.text = $"+{item.Level}";
                }

                if (weightText != null)
                {
                    weightText.text = $"{item.Data.Weight}W";
                }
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
            if (weightText != null) weightText.text = string.Empty;
            SetSelected(false);
        }
    }
}
