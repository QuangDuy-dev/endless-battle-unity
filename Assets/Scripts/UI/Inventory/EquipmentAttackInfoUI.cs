using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.Skills.Deliveries;
using EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters;
using EndlessBattle.Progression.Inventory;

namespace EndlessBattle.UI.Inventory
{
    public class EquipmentAttackInfoUI : MonoBehaviour
    {
        [SerializeField] private GameObject rootContainer;
        [SerializeField] private TextMeshProUGUI attackInfoText;
        [SerializeField] private ScrollRect scrollRect;

        public void Bind(InventoryItem item)
        {
            if (item == null || item.Kind != InventoryItemKind.Equipment || item.Data == null)
            {
                Clear();
                return;
            }

            if (rootContainer != null) rootContainer.SetActive(true);

            if (attackInfoText != null)
            {
                var data = item.Data;
                var sb = new StringBuilder(384);

                sb.Append("<b>Loại:</b> ");
                sb.Append(FormatCategory(data.Category));

                if (data.GrantedSkill != null)
                {
                    var sk = data.GrantedSkill;
                    sb.Append($"  |  <b>Số đòn (Tick):</b> {sk.HitCount}");
                    sb.Append($"\n<b>Thi triển:</b> {sk.CastDuration:F1}s  |  <b>Hồi chiêu:</b> {sk.CooldownDuration:F1}s");
                    if (!string.IsNullOrEmpty(sk.SkillName))
                    {
                        sb.Append($"\n<b>Kỹ năng:</b> {sk.SkillName}");
                    }
                    sb.Append($"\n<b>Mục tiêu:</b> {FormatTargetFilter(sk.TargetFilter, data.Category)}");
                    if (sk.DeliveryMethod != null)
                    {
                        sb.Append($"\n<b>Cách đánh:</b> {FormatDelivery(sk.DeliveryMethod)}");
                    }
                }
                else
                {
                    sb.Append("  |  <i>Thụ động (Không tốn lượt đánh)</i>");
                }

                if (!string.IsNullOrWhiteSpace(data.Description))
                {
                    sb.Append("\n<b>Mô tả:</b> ");
                    sb.Append(data.Description.Trim());
                }

                if (data.Passives != null && data.Passives.Count > 0)
                {
                    sb.Append("\n<b>Nội tại:</b>");
                    for (int i = 0; i < data.Passives.Count; i++)
                    {
                        var p = data.Passives[i];
                        if (p == null) continue;
                        sb.Append($"\n• {p.name}");
                    }
                }

                attackInfoText.text = sb.ToString();
            }

            if (scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRect.verticalNormalizedPosition = 1f;
            }
        }

        public void Clear()
        {
            if (attackInfoText != null) attackInfoText.text = string.Empty;
            if (rootContainer != null) rootContainer.SetActive(false);
        }

        private static string FormatCategory(EquipmentCategory category)
        {
            return category switch
            {
                EquipmentCategory.Melee => "Cận Chiến",
                EquipmentCategory.Ranged => "Tầm Xa",
                EquipmentCategory.Special => "Đặc Biệt",
                EquipmentCategory.Defense => "Phòng Thủ",
                EquipmentCategory.Accessory => "Phụ Kiện / Bùa",
                _ => category.ToString()
            };
        }

        private static string FormatTargetFilter(TargetFilterSO filter, EquipmentCategory category)
        {
            if (filter == null) return "Chưa cấu hình";
            string heightNote = category == EquipmentCategory.Melee ? " (không đánh tầng Siêu Cao)" : " (gồm cả tầng Cao/Siêu Cao)";
            return filter switch
            {
                AllEnemiesFilterSO => $"Tất cả kẻ địch{heightNote}",
                FrontmostEnemyFilterSO => $"Kẻ địch gần nhất{heightNote}",
                RandomEnemiesFilterSO => $"Kẻ địch ngẫu nhiên{heightNote}",
                LowestHpAllyFilterSO => "Đồng minh thấp máu nhất",
                SelfFilterSO => "Bản thân",
                PriorityTargetFilterSO p => p.PriorityMode == TargetPriorityMode.FrontmostGroundOnly
                    ? "1 kẻ địch gần nhất ở tầng Mặt Đất"
                    : "Ưu tiên 1 kẻ địch ở tầng Cao nhất & Xa nhất",
                TierRestrictedFilterSO => "Lọc theo tầng độ cao (giới hạn tầng)",
                SlotRuleFilterSO => "Theo quy tắc ô vị trí",
                _ => filter.name
            };
        }

        private static string FormatDelivery(DeliveryMethodSO delivery)
        {
            return delivery switch
            {
                SkyStrikeSequentialDeliverySO => "Giáng từ trên trời xuống từng mục tiêu",
                OverheadDropDeliverySO => "Thả đòn từ trên cao xuống mục tiêu",
                ProjectileFlightDeliverySO => "Bắn đạn bay theo quỹ đạo",
                ProjectileDeliverySO => "Bắn đạn tầm xa",
                MeleeDashDeliverySO => "Lao tới tấn công cận chiến",
                RadialBlastDeliverySO => "Nổ lan diện rộng",
                InstantAuraDeliverySO => "Kích hoạt tức thì / Hào quang",
                SummonMinionDeliverySO => "Triệu hồi đơn vị chiến đấu",
                _ => delivery.name
            };
        }
    }
}
