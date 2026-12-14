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
        private int activeRoundIndex = 1;
        private int activeWaveIndex = 1;
        private MonsterStatCurveSO activeStatCurve;
        private float customHpMult = 1f;
        private float customAtkMult = 1f;
        private float customDefMult = 1f;
        private float customExpMult = 1f;
        private float customGoldMult = 1f;

        public IReadOnlyDictionary<PlayerSlotType, CombatSlot> PlayerSlots => playerSlots;
        public IReadOnlyList<CombatSlot> EnemySlots => enemySlots;
        public Func<MonsterDataSO, GameObject> CustomEnemyFactory { get; set; }
        public Func<MonsterDataSO, GameObject> CustomPlayerMinionFactory { get; set; }

        public void SetDifficultyContext(
            int roundIndex,
            int waveIndex,
            MonsterStatCurveSO statCurve,
            float hpMult = 1f,
            float atkMult = 1f,
            float defMult = 1f,
            float expMult = 1f,
            float goldMult = 1f)
        {
            activeRoundIndex = Mathf.Max(1, roundIndex);
            activeWaveIndex = Mathf.Max(1, waveIndex);
            activeStatCurve = statCurve;
            customHpMult = Mathf.Max(0.1f, hpMult);
            customAtkMult = Mathf.Max(0.1f, atkMult);
            customDefMult = Mathf.Max(0.1f, defMult);
            customExpMult = Mathf.Max(0.1f, expMult);
            customGoldMult = Mathf.Max(0.1f, goldMult);
        }

        public event Action<CombatEntity> OnEntityDynamicallySpawned;

        private void Awake()
        {
            SetupDefaultSlots();
        }

        public void SetupDefaultSlots()
        {
            playerSlots.Clear();
            enemySlots.Clear();
            enemySlotOccupancy.Clear();

            // Player Slots (Portrait 9:16, true-feet pivot planted directly on green grass)
            playerSlots[PlayerSlotType.P_Back] = new CombatSlot(0, SlotTier.Ground, new Vector3(-2.85f, -3.55f, 0f), PlayerSlotType.P_Back);
            playerSlots[PlayerSlotType.P_Center] = new CombatSlot(1, SlotTier.Ground, new Vector3(-2.05f, -3.55f, 0f), PlayerSlotType.P_Center);
            playerSlots[PlayerSlotType.P_Front] = new CombatSlot(2, SlotTier.Ground, new Vector3(-1.25f, -3.55f, 0f), PlayerSlotType.P_Front);

            // Enemy Ground Slots G1-G4 (indices 0..3, strictly inside 9:16 frame X <= 2.70)
            for (int i = 0; i < 4; i++)
            {
                enemySlots.Add(new CombatSlot(i, SlotTier.Ground, new Vector3(0.55f + i * 0.72f, -3.55f, 0f)));
            }

            // Enemy High Slots H1-H4 (indices 4..7, strictly inside 9:16 frame)
            for (int i = 0; i < 4; i++)
            {
                enemySlots.Add(new CombatSlot(4 + i, SlotTier.High, new Vector3(0.55f + i * 0.72f, -0.85f, 0f)));
            }

            // Enemy Super-High Slots SH1-SH2 (indices 8..9)
            for (int i = 0; i < 2; i++)
            {
                enemySlots.Add(new CombatSlot(8 + i, SlotTier.SuperHigh, new Vector3(0.95f + i * 1.15f, 1.45f, 0f)));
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

            GameObject go = null;
            if (CustomPlayerMinionFactory != null)
            {
                go = CustomPlayerMinionFactory.Invoke(minionData);
            }
            else if (CustomEnemyFactory != null && (minionData.VisualPrefab != null || minionData.Sprite != null))
            {
                go = CustomEnemyFactory.Invoke(minionData);
            }

            if (go == null)
            {
                go = new GameObject($"Minion_{minionData.MonsterName}");
            }
            else
            {
                go.name = $"Minion_{minionData.MonsterName}";
            }

            var entity = go.GetComponent<CombatEntity>();
            if (entity == null)
            {
                entity = go.AddComponent<CombatEntity>();
            }
            entity.InitializeAsMinion(minionData, this, slot);
            AssignPlayerEntity(slot, entity);
            entity.SetOccupiedFootprint(new[] { (int)slot }, new[] { SlotTier.Ground });

            var anim = go.GetComponent<EndlessBattle.Visuals.SpriteSheetAnimator>();
            if (anim != null) anim.SetFlipX(false);

            OnEntityDynamicallySpawned?.Invoke(entity);
            return entity;
        }

        public bool CanSpawnEnemy(int anchorIndex, BodySize size)
        {
            return CanSpawnEnemy(anchorIndex, GetGridDimensions(size, Vector2Int.zero));
        }

        public bool CanSpawnEnemy(int anchorIndex, Vector2Int footprint, CombatEntity ignoreEntity = null)
        {
            var requiredSlots = GetRequiredSlotsForFootprint(anchorIndex, footprint);
            if (requiredSlots.Count == 0) return false;

            foreach (int slotIdx in requiredSlots)
            {
                if (slotIdx < 0 || slotIdx >= enemySlots.Count) return false;
                var slotOccupant = enemySlots[slotIdx].Occupant;
                if (enemySlots[slotIdx].IsOccupied && slotOccupant != ignoreEntity) return false;
                if (enemySlotOccupancy.TryGetValue(slotIdx, out var occupant) && occupant != null && occupant != ignoreEntity &&
                    (occupant.IsAlive || IsEntityDying(occupant)))
                {
                    return false;
                }
            }
            return true;
        }

        public List<int> GetRequiredSlotsForSize(int anchorIndex, BodySize size)
        {
            return GetRequiredSlotsForFootprint(anchorIndex, GetGridDimensions(size, Vector2Int.zero));
        }

        public static Vector2Int GetGridDimensions(BodySize size, Vector2Int customFootprint)
        {
            if (customFootprint.x >= 1 && customFootprint.y >= 1)
            {
                return customFootprint;
            }
            switch (size)
            {
                case BodySize.Size1x2: return new Vector2Int(2, 1);
                case BodySize.Size2x2: return new Vector2Int(2, 2);
                default: return new Vector2Int(1, 1);
            }
        }

        public List<int> GetRequiredSlotsForFootprint(int anchorIndex, Vector2Int footprint)
        {
            var list = new List<int>();
            int cols = Mathf.Max(1, footprint.x);
            int tiers = Mathf.Max(1, footprint.y);

            if (!TryGetSlotCoord(anchorIndex, out int baseRow, out int baseCol)) return list;

            for (int r = 0; r < tiers; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    if (!TryGetSlotIndex(baseRow + r, baseCol + c, out int idx))
                    {
                        return new List<int>();
                    }
                    list.Add(idx);
                }
            }

            return list;
        }

        private static bool TryGetSlotCoord(int slotIndex, out int tierRow, out int col)
        {
            if (slotIndex >= 0 && slotIndex <= 3) { tierRow = 0; col = slotIndex; return true; }
            if (slotIndex >= 4 && slotIndex <= 7) { tierRow = 1; col = slotIndex - 4; return true; }
            if (slotIndex >= 8 && slotIndex <= 9) { tierRow = 2; col = slotIndex - 8; return true; }
            tierRow = -1;
            col = -1;
            return false;
        }

        private static bool TryGetSlotIndex(int tierRow, int col, out int slotIndex)
        {
            if (col < 0) { slotIndex = -1; return false; }
            if (tierRow == 0 && col < 4) { slotIndex = col; return true; }
            if (tierRow == 1 && col < 4) { slotIndex = 4 + col; return true; }
            if (tierRow == 2 && col < 2) { slotIndex = 8 + col; return true; }
            slotIndex = -1;
            return false;
        }

        public int FindFirstAvailableSlot(SlotTier preferredTier, BodySize size, Vector2Int customFootprint = default)
        {
            Vector2Int dims = GetGridDimensions(size, customFootprint);
            int start = 0;
            int end = 3;
            if (preferredTier == SlotTier.High) { start = 4; end = 7; }
            else if (preferredTier == SlotTier.SuperHigh) { start = 8; end = 9; }

            for (int i = start; i <= end; i++)
            {
                if (CanSpawnEnemy(i, dims)) return i;
            }

            for (int i = 0; i < enemySlots.Count; i++)
            {
                if (CanSpawnEnemy(i, dims)) return i;
            }

            return -1;
        }

        public bool SpawnEnemy(MonsterDataSO data, int slotIndex, out CombatEntity entity, int monsterLevel = 0, int maxWeightOverride = 0)
        {
            return SpawnEnemyInternal(data, slotIndex, false, out entity, monsterLevel, maxWeightOverride);
        }

        public CombatEntity SpawnEnemyMinion(MonsterDataSO minionData, int preferredSlotIndex = -1, int monsterLevel = 0)
        {
            if (SpawnEnemyInternal(minionData, preferredSlotIndex, true, out var entity, monsterLevel, 0))
            {
                return entity;
            }
            return null;
        }

        private bool SpawnEnemyInternal(MonsterDataSO data, int slotIndex, bool notifyDynamicSpawn, out CombatEntity entity, int monsterLevel = 0, int maxWeightOverride = 0)
        {
            entity = null;
            if (data == null) return false;

            Vector2Int dims = data.GetFootprintDimensions();
            int actualSlot = slotIndex;
            if (actualSlot < 0 || !CanSpawnEnemy(actualSlot, dims))
            {
                actualSlot = FindFirstAvailableSlot(data.PreferredTier, data.BodySize, dims);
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
            entity.InitializeAsEnemy(
                data,
                this,
                actualSlot,
                activeRoundIndex,
                activeWaveIndex,
                activeStatCurve,
                customHpMult,
                customAtkMult,
                customDefMult,
                customExpMult,
                customGoldMult,
                monsterLevel,
                maxWeightOverride);

            AssignEnemyFootprint(entity, actualSlot, dims, true);

            if (notifyDynamicSpawn)
            {
                OnEntityDynamicallySpawned?.Invoke(entity);
            }

            return true;
        }

        private void AssignEnemyFootprint(CombatEntity entity, int anchorSlot, Vector2Int dims, bool snapPosition)
        {
            var reserved = GetRequiredSlotsForFootprint(anchorSlot, dims);
            var tiers = new List<SlotTier>(reserved.Count);
            foreach (int s in reserved)
            {
                enemySlotOccupancy[s] = entity;
                if (s >= 0 && s < enemySlots.Count && !tiers.Contains(enemySlots[s].Tier))
                {
                    tiers.Add(enemySlots[s].Tier);
                }
            }
            enemySlots[anchorSlot].Assign(entity, false);
            entity.SetOccupiedFootprint(reserved, tiers);

            Vector3 centeredPos = GetFootprintCenterPosition(reserved);
            if (snapPosition)
            {
                entity.transform.position = centeredPos;
            }
        }

        public Vector3 GetFootprintCenterPosition(IReadOnlyList<int> slots)
        {
            if (slots == null || slots.Count == 0) return new Vector3(1.8f, -1.2f, 0f);
            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float lowestY = float.MaxValue;
            for (int i = 0; i < slots.Count; i++)
            {
                int idx = slots[i];
                if (idx < 0 || idx >= enemySlots.Count) continue;
                Vector3 p = enemySlots[idx].Position;
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.y < lowestY) lowestY = p.y;
            }
            if (minX == float.MaxValue) return new Vector3(1.8f, -1.2f, 0f);
            return new Vector3((minX + maxX) * 0.5f, lowestY, 0f);
        }

        public Vector3 GetEnemySpawnWorldPosition(MonsterDataSO data, int anchorSlotIndex)
        {
            if (data == null) return GetEnemySlotPosition(anchorSlotIndex);
            var reserved = GetRequiredSlotsForFootprint(anchorSlotIndex, data.GetFootprintDimensions());
            return reserved.Count > 0 ? GetFootprintCenterPosition(reserved) : GetEnemySlotPosition(anchorSlotIndex);
        }

        public bool TryMoveOrSwapPlayerEntity(CombatEntity entity, PlayerSlotType targetSlot, bool allowSwap = true, float glideDuration = 0.25f)
        {
            if (entity == null || !entity.IsAlive || !entity.IsPlayerSide) return false;
            if (!playerSlots.TryGetValue(targetSlot, out var destSlot)) return false;
            if ((PlayerSlotType)entity.SlotIndex == targetSlot && destSlot.Occupant == entity) return false;

            PlayerSlotType? originType = null;
            CombatSlot originSlot = null;
            foreach (var kvp in playerSlots)
            {
                if (kvp.Value.Occupant == entity)
                {
                    originType = kvp.Key;
                    originSlot = kvp.Value;
                    break;
                }
            }
            if (originSlot == null) return false;

            var other = destSlot.Occupant;
            if (other != null && other.IsAlive)
            {
                if (!allowSwap) return false;
                originSlot.Assign(other, false);
                other.SetOccupiedFootprint(new[] { (int)originType.Value }, new[] { SlotTier.Ground });
                other.SmoothGlideTo(originSlot.Position, glideDuration);
            }
            else
            {
                originSlot.Clear();
            }

            destSlot.Assign(entity, false);
            entity.SetOccupiedFootprint(new[] { (int)targetSlot }, new[] { SlotTier.Ground });
            entity.SmoothGlideTo(destSlot.Position, glideDuration);
            return true;
        }

        public bool TryMoveOrSwapEnemyEntity(CombatEntity entity, int targetAnchorSlot, bool allowSwap = true, float glideDuration = 0.25f)
        {
            if (entity == null || !entity.IsAlive || entity.IsPlayerSide) return false;
            Vector2Int dims = entity.MonsterData != null
                ? entity.MonsterData.GetFootprintDimensions()
                : GetGridDimensions(entity.BodySize, Vector2Int.zero);

            var targetSlots = GetRequiredSlotsForFootprint(targetAnchorSlot, dims);
            if (targetSlots.Count == 0) return false;

            // Collect distinct living/dying blockers inside target footprint (excluding self)
            var blockers = new List<CombatEntity>(2);
            for (int i = 0; i < targetSlots.Count; i++)
            {
                int idx = targetSlots[i];
                if (idx < 0 || idx >= enemySlots.Count) return false;
                if (enemySlots[idx].IsDying) return false;

                CombatEntity occ = enemySlots[idx].Occupant;
                if (occ == null && enemySlotOccupancy.TryGetValue(idx, out var secOcc)) occ = secOcc;
                if (occ != null && occ != entity)
                {
                    if (!occ.IsAlive || IsEntityDying(occ)) return false;
                    if (!blockers.Contains(occ)) blockers.Add(occ);
                }
            }

            int oldAnchor = entity.SlotIndex;
            if (blockers.Count > 1) return false;

            CombatEntity swapTarget = blockers.Count == 1 ? blockers[0] : null;
            if (swapTarget != null)
            {
                if (!allowSwap) return false;
                Vector2Int swapDims = swapTarget.MonsterData != null
                    ? swapTarget.MonsterData.GetFootprintDimensions()
                    : GetGridDimensions(swapTarget.BodySize, Vector2Int.zero);
                var swapDestSlots = GetRequiredSlotsForFootprint(oldAnchor, swapDims);
                if (swapDestSlots.Count == 0) return false;

                // Ensure swapTarget fits inside entity's vacated slots without colliding with anything else
                for (int i = 0; i < swapDestSlots.Count; i++)
                {
                    int s = swapDestSlots[i];
                    if (s < 0 || s >= enemySlots.Count || enemySlots[s].IsDying) return false;
                    CombatEntity occ = enemySlots[s].Occupant;
                    if (occ == null && enemySlotOccupancy.TryGetValue(s, out var sec)) occ = sec;
                    if (occ != null && occ != entity && occ != swapTarget) return false;
                }

                ClearEnemySlotReferences(entity);
                ClearEnemySlotReferences(swapTarget);

                AssignEnemyFootprint(entity, targetAnchorSlot, dims, false);
                entity.SmoothGlideTo(GetFootprintCenterPosition(targetSlots), glideDuration);

                AssignEnemyFootprint(swapTarget, oldAnchor, swapDims, false);
                swapTarget.SmoothGlideTo(GetFootprintCenterPosition(swapDestSlots), glideDuration);
                return true;
            }

            ClearEnemySlotReferences(entity);
            AssignEnemyFootprint(entity, targetAnchorSlot, dims, false);
            entity.SmoothGlideTo(GetFootprintCenterPosition(targetSlots), glideDuration);
            return true;
        }

        private void ClearEnemySlotReferences(CombatEntity entity)
        {
            if (entity == null) return;
            for (int i = 0; i < enemySlots.Count; i++)
            {
                if (enemySlots[i].Occupant == entity)
                {
                    enemySlots[i].Clear();
                }
            }

            var toRemove = new List<int>();
            foreach (var kvp in enemySlotOccupancy)
            {
                if (kvp.Value == entity) toRemove.Add(kvp.Key);
            }
            for (int i = 0; i < toRemove.Count; i++)
            {
                enemySlotOccupancy.Remove(toRemove[i]);
            }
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
