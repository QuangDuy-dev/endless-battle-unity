using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Visuals;

namespace EndlessBattle.UI.Common
{
    public class ElementBadgeStripUI : MonoBehaviour
    {
        [SerializeField] private ElementVisualRegistrySO registry;
        [SerializeField] private Transform badgeContainer;
        [SerializeField] private int maxVisibleBadges = 3;
        [SerializeField] private bool showLabels = false;
        [SerializeField] private float iconSize = 18f;
        [SerializeField] private float labelFontSize = 15f;
        [SerializeField] private TMP_FontAsset badgeFont;

        private readonly List<GameObject> pooledBadges = new List<GameObject>();
        private TextMeshProUGUI overflowOrCustomText;

        public void SetRegistry(ElementVisualRegistrySO visualRegistry)
        {
            registry = visualRegistry;
        }

        public void SetElements(IReadOnlyList<ElementalType> elements)
        {
            HideAll();
            Transform root = badgeContainer != null ? badgeContainer : transform;

            if (elements == null || elements.Count == 0)
            {
                if (showLabels)
                {
                    string neutralName = registry != null ? registry.GetDisplayName(ElementalType.None) : "Vô Hệ";
                    Color neutralColor = registry != null ? registry.GetTintColor(ElementalType.None) : new Color(0.8f, 0.76f, 0.70f, 1f);
                    ShowCustomText(root, neutralName, neutralColor);
                }
                return;
            }

            int visibleCount = Mathf.Min(elements.Count, Mathf.Max(1, maxVisibleBadges));
            for (int i = 0; i < visibleCount; i++)
            {
                var elem = elements[i];
                var badge = GetOrCreateBadge(root, i);
                badge.SetActive(true);
                ConfigureBadge(badge, elem);
            }

            if (elements.Count > visibleCount)
            {
                int extra = elements.Count - visibleCount;
                ShowCustomText(root, $"+{extra}", Color.white);
            }
        }

        public void SetCustomLabel(string text, Color color)
        {
            HideAll();
            Transform root = badgeContainer != null ? badgeContainer : transform;
            ShowCustomText(root, text, color);
        }

        public void Clear()
        {
            HideAll();
        }

        private void HideAll()
        {
            for (int i = 0; i < pooledBadges.Count; i++)
            {
                if (pooledBadges[i] != null) pooledBadges[i].SetActive(false);
            }
            if (overflowOrCustomText != null)
            {
                overflowOrCustomText.gameObject.SetActive(false);
            }
        }

        private GameObject GetOrCreateBadge(Transform root, int index)
        {
            while (pooledBadges.Count <= index)
            {
                var go = new GameObject($"ElemBadge_{pooledBadges.Count}", typeof(RectTransform));
                go.transform.SetParent(root, false);

                var hlg = go.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 3f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = false;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                var csf = go.AddComponent<ContentSizeFitter>();
                csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                var bg = go.AddComponent<Image>();
                bg.color = showLabels ? new Color(0.14f, 0.10f, 0.08f, 0.90f) : new Color(0.10f, 0.08f, 0.07f, 0.82f);
                bg.raycastTarget = false;

                hlg.padding = showLabels ? new RectOffset(5, 6, 2, 2) : new RectOffset(2, 2, 2, 2);

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(go.transform, false);
                var iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.sizeDelta = new Vector2(iconSize, iconSize);
                var iconImg = iconGo.GetComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                if (showLabels)
                {
                    var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                    lblGo.transform.SetParent(go.transform, false);
                    var lbl = lblGo.GetComponent<TextMeshProUGUI>();
                    if (badgeFont != null) lbl.font = badgeFont;
                    lbl.fontSize = labelFontSize;
                    lbl.fontStyle = FontStyles.Bold;
                    lbl.alignment = TextAlignmentOptions.MidlineLeft;
                    lbl.textWrappingMode = TextWrappingModes.NoWrap;
                    lbl.raycastTarget = false;
                    var lblCsf = lblGo.AddComponent<ContentSizeFitter>();
                    lblCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                    lblCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                }

                pooledBadges.Add(go);
            }
            return pooledBadges[index];
        }

        private void ConfigureBadge(GameObject badge, ElementalType element)
        {
            Sprite icon = registry != null ? registry.GetIcon(element) : null;
            Color tint = registry != null ? registry.GetTintColor(element) : Color.white;
            string displayName = registry != null ? registry.GetDisplayName(element) : element.ToString();

            var iconTransform = badge.transform.Find("Icon");
            if (iconTransform != null)
            {
                var img = iconTransform.GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = icon;
                    img.color = icon != null ? Color.white : tint;
                }
            }

            if (showLabels)
            {
                var lblTransform = badge.transform.Find("Label");
                if (lblTransform != null)
                {
                    var lbl = lblTransform.GetComponent<TextMeshProUGUI>();
                    if (lbl != null)
                    {
                        lbl.text = displayName;
                        lbl.color = tint;
                    }
                }
            }
        }

        private void ShowCustomText(Transform root, string text, Color color)
        {
            if (overflowOrCustomText == null)
            {
                var go = new GameObject("OverflowOrCustomText", typeof(RectTransform), typeof(TextMeshProUGUI));
                go.transform.SetParent(root, false);
                overflowOrCustomText = go.GetComponent<TextMeshProUGUI>();
                if (badgeFont != null) overflowOrCustomText.font = badgeFont;
                overflowOrCustomText.fontSize = showLabels ? labelFontSize : Mathf.Max(11f, iconSize * 0.72f);
                overflowOrCustomText.fontStyle = FontStyles.Bold;
                overflowOrCustomText.alignment = TextAlignmentOptions.Center;
                overflowOrCustomText.textWrappingMode = TextWrappingModes.NoWrap;
                overflowOrCustomText.raycastTarget = false;
                var csf = go.AddComponent<ContentSizeFitter>();
                csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            overflowOrCustomText.text = text;
            overflowOrCustomText.color = color;
            overflowOrCustomText.gameObject.SetActive(true);
            overflowOrCustomText.transform.SetAsLastSibling();
        }
    }
}
