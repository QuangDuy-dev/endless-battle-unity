using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Combat.Spatial
{
    public static class HeightDamageFilter
    {
        public static bool CanHitTarget(CombatEntity attacker, CombatEntity target, EquipmentCategory category)
        {
            if (attacker == null || target == null || !target.IsAlive) return false;

            // Ground-level melee attacks cannot reach Super-High tier targets
            if (category == EquipmentCategory.Melee && attacker.CurrentTier == SlotTier.Ground)
            {
                if (target.CurrentTier == SlotTier.SuperHigh)
                {
                    return false;
                }
            }

            // High and Super-High can be hit by Ranged, Special, Overhead deliveries
            return true;
        }

        public static bool CanHitTier(SlotTier attackerTier, SlotTier targetTier, EquipmentCategory category)
        {
            if (category == EquipmentCategory.Melee && attackerTier == SlotTier.Ground)
            {
                if (targetTier == SlotTier.SuperHigh)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
