using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Progression.Player;
using EndlessBattle.UI.Common;

namespace EndlessBattle.UI.Windows
{
    public class HeroStatsTabUI : MonoBehaviour
    {
        [Header("Left Page - Overview")]
        [SerializeField] private Image portraitImage;
        [SerializeField] private TextMeshProUGUI levelText;
        [SerializeField] private Slider expSlider;
        [SerializeField] private TextMeshProUGUI expText;
        [SerializeField] private Slider hpSlider;
        [SerializeField] private TextMeshProUGUI hpText;
        [SerializeField] private TextMeshProUGUI resourcesText;

        [Header("Right Page - Detailed Combat Stats")]
        [SerializeField] private TextMeshProUGUI combatStatsText;
        [SerializeField] private ElementBadgeStripUI resistanceBadgeStrip;

        public void Refresh(CombatEntity hero, PlayerProgression progression, InventoryManager inventory)
        {
            if (hero == null) return;

            int level = progression != null ? progression.CurrentLevel : 1;
            float curExp = progression != null ? progression.CurrentExp : 0f;
            float reqExp = PlayerProgression.ExpRequiredForLevel(level);
            bool isMaxLevel = level >= PlayerProgression.MAX_LEVEL;

            if (levelText != null)
            {
                levelText.text = $"Cấp {level} / {PlayerProgression.MAX_LEVEL}";
            }

            if (expSlider != null)
            {
                expSlider.maxValue = isMaxLevel ? 1f : Mathf.Max(1f, reqExp);
                expSlider.value = isMaxLevel ? 1f : Mathf.Clamp(curExp, 0f, reqExp);
            }

            if (expText != null)
            {
                expText.text = isMaxLevel
                    ? "EXP: TỐI ĐA"
                    : $"EXP: {curExp:F0} / {reqExp:F0}";
            }

            var stats = hero.TotalStats;
            float maxHp = stats != null ? Mathf.Max(1f, stats.MaxHP) : 1f;
            float curHp = hero.Health != null ? hero.Health.CurrentHP : maxHp;

            if (hpSlider != null)
            {
                hpSlider.maxValue = maxHp;
                hpSlider.value = Mathf.Clamp(curHp, 0f, maxHp);
            }

            if (hpText != null)
            {
                hpText.text = $"Máu: {curHp:F0} / {maxHp:F0}";
            }

            if (resourcesText != null)
            {
                int gold = progression != null ? progression.Gold : 0;
                int stars = progression != null ? progression.WishStars : 0;
                int equipped = inventory != null ? inventory.EquippedItems.Count : (hero.Loadout != null ? hero.Loadout.EquippedItems.Count : 0);
                int maxSlots = hero.Loadout != null ? hero.Loadout.MaxEquipmentSlots : (stats != null ? stats.MaxEquipmentSlots : 3);
                int curWeight = hero.Loadout != null ? hero.Loadout.CurrentWeight : 0;
                int maxWeight = stats != null ? stats.MaxWeightCapacity : 10;

                resourcesText.text =
                    $"Vàng: {gold}\n" +
                    $"Sao Ước Nguyện: {stars}\n" +
                    $"Ô Trang Bị: {equipped} / {maxSlots} (Max 24)\n" +
                    $"Tải Trọng: {curWeight} / {maxWeight} W";
            }

            if (combatStatsText != null && stats != null)
            {
                var sb = new StringBuilder(384);
                sb.AppendLine($"Công Vật Lý: {stats.PhysicalAttack:F0}");
                sb.AppendLine($"Công Phép: {stats.MagicAttack:F0}");
                sb.AppendLine($"Thủ Vật Lý: {stats.PhysicalDefense:F0}");
                sb.AppendLine($"Thủ Phép: {stats.MagicDefense:F0}");
                sb.AppendLine($"Chí Mạng: {stats.CritRate:F1}% (ST +{stats.CritDamage:F0}%)");
                sb.AppendLine($"Giảm Hồi Chiêu: {stats.GlobalCDR * 100f:F1}%");
                sb.AppendLine($"Hút Máu: {stats.Lifesteal:F1}%");
                sb.AppendLine($"Xuyên VL: {stats.PhysicalPenetrationPercent:F1}% (+{stats.PhysicalPenetrationFlat:F0})");
                sb.AppendLine($"Xuyên Phép: {stats.MagicPenetrationPercent:F1}% (+{stats.MagicPenetrationFlat:F0})");
                sb.AppendLine($"Khuếch Đại ST: +{stats.DamageAmpPercent:F1}%");
                sb.Append($"Giảm ST Nhận: -{stats.DamageReductionPercent:F1}%");
                combatStatsText.text = sb.ToString();
            }

            if (resistanceBadgeStrip != null)
            {
                var resistances = CollectEquippedDefenseElements(inventory, hero.Loadout);
                resistanceBadgeStrip.SetElements(resistances);
            }
        }

        private static List<ElementalType> CollectEquippedDefenseElements(InventoryManager inventory, EquipmentLoadout loadout)
        {
            var result = new List<ElementalType>(5);
            if (inventory != null && inventory.EquippedItems != null)
            {
                var equipped = inventory.EquippedItems;
                for (int i = 0; i < equipped.Count; i++)
                {
                    var item = equipped[i];
                    if (item == null || item.Data == null || item.Data.Category != EquipmentCategory.Defense) continue;
                    var elems = item.EffectiveElements;
                    for (int j = 0; j < elems.Count; j++)
                    {
                        if (elems[j] != ElementalType.None && !result.Contains(elems[j]))
                        {
                            result.Add(elems[j]);
                        }
                    }
                }
                return result;
            }

            if (loadout != null && loadout.EquippedItems != null)
            {
                var equipped = loadout.EquippedItems;
                for (int i = 0; i < equipped.Count; i++)
                {
                    var data = equipped[i];
                    if (data == null || data.Category != EquipmentCategory.Defense) continue;
                    var elems = data.GetBaseElements();
                    for (int j = 0; j < elems.Count; j++)
                    {
                        if (elems[j] != ElementalType.None && !result.Contains(elems[j]))
                        {
                            result.Add(elems[j]);
                        }
                    }
                }
            }
            return result;
        }
    }
}
