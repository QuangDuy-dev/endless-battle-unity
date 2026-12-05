using System;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Combat.Spatial
{
    [Serializable]
    public class CombatSlot
    {
        public int SlotIndex;
        public SlotTier Tier;
        [NonSerialized]
        public PlayerSlotType? PlayerSlotType;
        public Vector3 Position;
        public CombatEntity Occupant;
        public bool IsDying { get; private set; }

        public bool IsOccupied => IsDying || (Occupant != null && Occupant.IsAlive);
        public bool IsTargetable => Occupant != null && Occupant.IsAlive && !IsDying;

        public CombatSlot(int index, SlotTier tier, Vector3 pos, PlayerSlotType? playerSlot = null)
        {
            SlotIndex = index;
            Tier = tier;
            Position = pos;
            PlayerSlotType = playerSlot;
            Occupant = null;
            IsDying = false;
        }

        public void Assign(CombatEntity entity, bool snapPosition = true)
        {
            Occupant = entity;
            IsDying = false;
            if (entity != null)
            {
                entity.CurrentTier = Tier;
                entity.SlotIndex = SlotIndex;
                if (snapPosition)
                {
                    entity.transform.position = Position;
                }
            }
        }

        public void BeginDying()
        {
            if (Occupant != null)
            {
                IsDying = true;
            }
        }

        public void CompleteDeath()
        {
            IsDying = false;
            Occupant = null;
        }

        public void Clear()
        {
            IsDying = false;
            Occupant = null;
        }
    }
}
