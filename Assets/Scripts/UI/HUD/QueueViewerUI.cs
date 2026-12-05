using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Combat.Queue;

namespace EndlessBattle.UI.HUD
{
    public class QueueViewerUI : MonoBehaviour
    {
        [SerializeField] private Transform iconsContainer;
        [SerializeField] private Image skillIconPrefab;
        [SerializeField] private TextMeshProUGUI queueCountText;
        [SerializeField] private Sprite fallbackIcon;

        private readonly List<Image> spawnedIcons = new List<Image>();

        public void RefreshQueue(IEnumerable<SkillInstance> queuedSkills)
        {
            if (iconsContainer == null || skillIconPrefab == null) return;

            int index = 0;
            if (queuedSkills != null)
            {
                foreach (var skill in queuedSkills)
                {
                    Image icon;
                    if (index < spawnedIcons.Count)
                    {
                        icon = spawnedIcons[index];
                    }
                    else
                    {
                        icon = Instantiate(skillIconPrefab, iconsContainer);
                        spawnedIcons.Add(icon);
                    }

                    icon.gameObject.SetActive(true);
                    Sprite targetSprite = skill.Definition != null && skill.Definition.Icon != null
                        ? skill.Definition.Icon
                        : fallbackIcon;
                    icon.sprite = targetSprite;
                    icon.color = index == 0 ? Color.white : new Color(0.85f, 0.85f, 0.85f, 0.9f);
                    index++;
                }
            }

            for (int i = index; i < spawnedIcons.Count; i++)
            {
                spawnedIcons[i].gameObject.SetActive(false);
            }

            if (queueCountText != null)
            {
                queueCountText.text = $"Hàng đợi: {index}";
            }
        }
    }
}
