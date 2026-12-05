using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Monsters;

namespace EndlessBattle.Combat.Spatial
{
    public class BattleFieldManager : MonoBehaviour
    {
        // 3 Player Slots
        private readonly Dictionary<PlayerSlotType, CombatSlot> playerSlots = new Dictionary<PlayerSlotType, CombatSlot>();

        // 10 Enemy Slots: G1-G4 (0..3), H1-H4 (4..7), SH1-SH2 (8..9)
        private readonly List<CombatSlot> enemySlots = new List<CombatSlot>(10);

        // Multi-slot tracking: mapping secondary slots to primary entity
        private readonly Dictionary<int, CombatEntity> enemySlotOccupancy = new Dictionary<int, CombatEntity>();

        public IReadOnlyDictionary<PlayerSlotType, CombatSlot> PlayerSlots => playerSlots;
        public IReadOnlyList<CombatSlot> EnemySlots => enemySlots;
        public Func<MonsterDataSO, GameObject> CustomEnemyFactory { get; set; }

        private void Awake()
        {
            SetupDefaultSlots();
        }

        public void SetupDefaultSlots()
        {
            playerSlots.Clear();
            enemySlots.Clear();
            enemySlotOccupancy.Clear();

            // Player Slots (Portrait 9:16, boots & contact shadow planted directly on green grass at Y = -4.35)
            playerSlots[PlayerSlotType.P_Back] = new CombatSlot(0, SlotTier.Ground, new Vector3(-2.85f, -4.35f, 0f), PlayerSlotType.P_Back);
            playerSlots[PlayerSlotType.P_Center] = new CombatSlot(1, SlotTier.Ground, new Vector3(-2.05f, -4.35f, 0f), PlayerSlotType.P_Center);
            playerSlots[PlayerSlotType.P_Front] = new CombatSlot(2, SlotTier.Ground, new Vector3(-1.25f, -4.35f, 0f), PlayerSlotType.P_Front);

            // Enemy Ground Slots G1-G4 (indices 0..3, strictly inside 9:16 frame X <= 2.70)
            for (int i = 0; i < 4; i++)
            {
                enemySlots.Add(new CombatSlot(i, SlotTier.Ground, new Vector3(0.55f + i * 0.72f, -4.35f, 0f)));
            }

            // Enemy High Slots H1-H4 (indices 4..7, strictly inside 9:16 frame)
            for (int i = 0; i < 4; i++)
            {
                enemySlots.Add(new CombatSlot(4 + i, SlotTier.High, new Vector3(0.55f + i * 0.72f, -1.6f, 0f)));
            }

            // Enemy Super-High Slots SH1-SH2 (indices 8..9)
            for (int i = 0; i < 2; i++)
            {
                enemySlots.Add(new CombatSlot(8 + i, SlotTier.SuperHigh, new Vector3(0.95f + i * 1.15f, 0.8f, 0f)));
            }
        }

        // ==================== PLAYER SLOTS ====================

        public bool IsPlayerSlotFree(PlayerSlotType slot)
        {
            if (!playerSlots.TryGetValue(slot, out var s)) return false;
            return !s.IsOccupied;
        }

        public CombatEntity GetPlayerSlotEntity(PlayerSlotType slot)
        {
            if (playerSlots.TryGetValue(slot, out var s))
            {
                return s.Occupant != null && s.Occupant.IsAlive ? s.Occupant : null;
            }
            return null;
        }

        public void AssignPlayerEntity(PlayerSlotType slot, CombatEntity entity)
        {
            if (playerSlots.TryGetValue(slot, out var s))
            {
                if (s.Occupant != null && s.Occupant != entity && !s.Occupant.IsAlive && !s.Occupant.IsHero)
                {
                    SafeDestroy(s.Occupant.gameObject);
                }
                s.Assign(entity);
                if (entity != null)
                {
                    entity.BattleField = this;
                    entity.IsPlayerSide = true;
                }
            }
        }

        public CombatEntity GetFrontmostPlayerEntity()
        {
            // Frontline first (P_Front), then Hero (P_Center), then Support (P_Back)
            var front = GetPlayerSlotEntity(PlayerSlotType.P_Front);
            if (front != null) return front;

            var center = GetPlayerSlotEntity(PlayerSlotType.P_Center);
            if (center != null) return center;

            return GetPlayerSlotEntity(PlayerSlotType.P_Back);
        }

        public List<CombatEntity> GetAllLivingPlayerEntities()
        {
            var list = new List<CombatEntity>();
            foreach (var kvp in playerSlots)
            {
                if (kvp.Value.IsOccupied)
                {
                    list.Add(kvp.Value.Occupant);
                }
            }
            return list;
        }

        public CombatEntity SpawnPlayerMinion(MonsterDataSO minionData, PlayerSlotType slot)
        {
            if (minionData == null || !IsPlayerSlotFree(slot)) return null;

            var go = new GameObject($"Minion_{minionData.MonsterName}");
            var entity = go.AddComponent<CombatEntity>();
            entity.InitializeAsMinion(minionData, this, slot);
            AssignPlayerEntity(slot, entity);
            return entity;
        }

        // ==================== ENEMY SLOTS & MULTI-SLOT ====================

        public bool CanSpawnEnemy(int anchorIndex, BodySize size)
        {
            var requiredSlots = GetRequiredSlotsForSize(anchorIndex, size);
            if (requiredSlots.Count == 0) return false;

            foreach (int slotIdx in requiredSlots)
            {
                if (slotIdx < 0 || slotIdx >= enemySlots.Count) return false;
                if (enemySlots[slotIdx].IsOccupied) return false;
                if (enemySlotOccupancy.TryGetValue(slotIdx, out var occupant) && occupant != null &&
                    (occupant.IsAlive || IsEntityDying(occupant)))
                {
                    return false;
                }
            }
            return true;
        }

        public List<int> GetRequiredSlotsForSize(int anchorIndex, BodySize size)
        {
            var list = new List<int>();
            if (anchorIndex < 0 || anchorIndex >= enemySlots.Count) return list;

            list.Add(anchorIndex);

            if (size == BodySize.Size1x2)
            {
                // 1x2 occupies anchor and anchor+1 if in same tier row
                int next = anchorIndex + 1;
                if (IsInSameTierRow(anchorIndex, next))
                {
                    list.Add(next);
                }
                else return new List<int>(); // Cannot span across tier row boundaries
            }
            else if (size == BodySize.Size2x2)
            {
                // 2x2 occupies (anchor, anchor+1) on Ground and (anchor+4, anchor+5) on High
                if (anchorIndex >= 0 && anchorIndex <= 2) // Ground indices 0, 1, 2
                {
                    list.Add(anchorIndex + 1);
                    list.Add(anchorIndex + 4); // High equivalent
                    list.Add(anchorIndex + 5);
                }
                else return new List<int>();
            }

            return list;
        }

        private bool IsInSameTierRow(int a, int b)
        {
            if (a >= 0 && a <= 3 && b >= 0 && b <= 3) return true; // Ground
            if (a >= 4 && a <= 7 && b >= 4 && b <= 7) return true; // High
            if (a >= 8 && a <= 9 && b >= 8 && b <= 9) return true; // SuperHigh
            return false;
        }

        public int FindFirstAvailableSlot(SlotTier preferredTier, BodySize size)
        {
            int start = 0;
            int end = 3;
            if (preferredTier == SlotTier.High) { start = 4; end = 7; }
            else if (preferredTier == SlotTier.SuperHigh) { start = 8; end = 9; }

            for (int i = start; i <= end; i++)
            {
                if (CanSpawnEnemy(i, size)) return i;
            }

            // Fallback: search all slots
            for (int i = 0; i < enemySlots.Count; i++)
            {
                if (CanSpawnEnemy(i, size)) return i;
            }

            return -1;
        }

        public bool SpawnEnemy(MonsterDataSO data, int slotIndex, out CombatEntity entity)
        {
            entity = null;
            if (data == null) return false;

            int actualSlot = slotIndex;
            if (actualSlot < 0 || !CanSpawnEnemy(actualSlot, data.BodySize))
            {
                actualSlot = FindFirstAvailableSlot(data.PreferredTier, data.BodySize);
                if (actualSlot < 0) return false;
            }

            GameObject go = CustomEnemyFactory != null ? CustomEnemyFactory.Invoke(data) : null;
            if (go == null)
            {
                go = new GameObject($"Enemy_{data.MonsterName}");
            }
            else
            {
                go.name = $"Enemy_{data.MonsterName}";
            }

            entity = go.GetComponent<CombatEntity>();
            if (entity == null)
            {
                entity = go.AddComponent<CombatEntity>();
            }
            entity.InitializeAsEnemy(data, this, actualSlot);

            var reserved = GetRequiredSlotsForSize(actualSlot, data.BodySize);
            foreach (int s in reserved)
            {
                enemySlotOccupancy[s] = entity;
            }
            enemySlots[actualSlot].Assign(entity);

            return true;
        }

        public bool HasDyingEnemies()
        {
            for (int i = 0; i < enemySlots.Count; i++)
            {
                if (enemySlots[i].IsDying) return true;
            }
            return false;
        }

        public bool IsEntityDying(CombatEntity entity)
        {
            if (entity == null) return false;
            for (int i = 0; i < enemySlots.Count; i++)
            {
                if (enemySlots[i].IsDying && enemySlots[i].Occupant == entity)
                {
                    return true;
                }
            }
            return false;
        }

        public void BeginEnemyDeath(CombatEntity entity)
        {
            if (entity == null) return;
            for (int i = 0; i < enemySlots.Count; i++)
            {
                if (enemySlots[i].Occupant == entity)
                {
                    enemySlots[i].BeginDying();
                }
            }
        }

        public void CompleteEnemyDeath(CombatEntity entity)
        {
            if (entity == null) return;
            for (int i = 0; i < enemySlots.Count; i++)
            {
                if (enemySlots[i].Occupant == entity)
                {
                    enemySlots[i].CompleteDeath();
                }
            }

            var keysToRemove = new List<int>();
            foreach (var kvp in enemySlotOccupancy)
            {
                if (kvp.Value == entity) keysToRemove.Add(kvp.Key);
            }
            for (int i = 0; i < keysToRemove.Count; i++)
            {
                enemySlotOccupancy.Remove(keysToRemove[i]);
            }

            SafeDestroy(entity.gameObject);
        }

        public Vector3 GetEnemySlotPosition(int slotIndex)
        {
            if (slotIndex >= 0 && slotIndex < enemySlots.Count)
            {
                return enemySlots[slotIndex].Position;
            }
            return new Vector3(1.8f, -1.2f, 0f);
        }

        public Vector3 GetPlayerSlotPosition(PlayerSlotType slot)
        {
            return playerSlots.TryGetValue(slot, out var s) ? s.Position : new Vector3(-2.6f, -1.2f, 0f);
        }

        public CombatEntity GetFrontmostEnemy()
        {
            // Ground G1..G4 (0..3) first, then High H1..H4 (4..7), then SuperHigh SH1..SH2 (8..9)
            for (int i = 0; i < enemySlots.Count; i++)
            {
                var occupant = enemySlots[i].Occupant;
                if (occupant != null && occupant.IsAlive)
                {
                    return occupant;
                }
            }
            return null;
        }

        public List<CombatEntity> GetAllLivingEnemies()
        {
            var list = new List<CombatEntity>();
            var set = new HashSet<CombatEntity>();

            for (int i = 0; i < enemySlots.Count; i++)
            {
                var occupant = enemySlots[i].Occupant;
                if (occupant != null && occupant.IsAlive && !set.Contains(occupant))
                {
                    set.Add(occupant);
                    list.Add(occupant);
                }
            }
            return list;
        }

        public List<CombatEntity> GetEnemiesInTier(SlotTier tier)
        {
            var list = new List<CombatEntity>();
            var set = new HashSet<CombatEntity>();

            for (int i = 0; i < enemySlots.Count; i++)
            {
                if (enemySlots[i].Tier == tier)
                {
                    var occupant = enemySlots[i].Occupant;
                    if (occupant != null && occupant.IsAlive && !set.Contains(occupant))
                    {
                        set.Add(occupant);
                        list.Add(occupant);
                    }
                }
            }
            return list;
        }

        public void ClearAllEntities()
        {
            foreach (var s in playerSlots.Values)
            {
                if (s.Occupant != null)
                {
                    if (s.Occupant.IsHero)
                    {
                        s.Assign(s.Occupant, false);
                        continue;
                    }

                    SafeDestroy(s.Occupant.gameObject);
                }
                s.Clear();
            }

            for (int i = 0; i < enemySlots.Count; i++)
            {
                if (enemySlots[i].Occupant != null)
                {
                    SafeDestroy(enemySlots[i].Occupant.gameObject);
                }
                enemySlots[i].Clear();
            }
            enemySlotOccupancy.Clear();
        }

        private static void SafeDestroy(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying)
                Destroy(go);
            else
                DestroyImmediate(go);
        }
    }
}
