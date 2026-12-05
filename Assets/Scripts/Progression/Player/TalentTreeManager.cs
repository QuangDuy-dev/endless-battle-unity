using System;
using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.Save;
using EndlessBattle.Data.ScriptableObjects.Progression;

namespace EndlessBattle.Progression.Player
{
    public class TalentTreeManager : MonoBehaviour
    {
        [SerializeField] private PlayerProgression progression;
        [SerializeField] private CombatEntity heroEntity;
        [SerializeField] private List<TalentNodeSO> talentNodes = new List<TalentNodeSO>();

        private readonly Dictionary<string, int> talentLevels = new Dictionary<string, int>();

        public IReadOnlyDictionary<string, int> TalentLevels => talentLevels;
        public IReadOnlyList<TalentNodeSO> TalentNodes => talentNodes;

        public event Action<string, int> OnTalentLevelUp;

        private void Awake()
        {
            if (progression == null) progression = GetComponent<PlayerProgression>();
            if (heroEntity == null) heroEntity = GetComponent<CombatEntity>();
            SetupDefaultTalents();
        }

        public void Bind(PlayerProgression prog, CombatEntity hero)
        {
            progression = prog;
            heroEntity = hero;
            SetupDefaultTalents();
            ApplyTalentsToHero();
        }

        public void SetupDefaultTalents()
        {
            if (talentNodes.Count == 0)
            {
                // Create default 7 special talent nodes
                talentNodes.Add(CreateNode("talent_cdr", "Swift Channelling", StatType.GlobalCDR, 2.0f, 15)); // 2% * 15 = 30% CDR
                talentNodes.Add(CreateNode("talent_lifesteal", "Vampiric Touch", StatType.Lifesteal, 1.5f, 10)); // 1.5% * 10 = 15%
                talentNodes.Add(CreateNode("talent_p_pen", "Sundering Strike", StatType.PhysicalPenetration, 3.0f, 10)); // 3% * 10 = 30%
                talentNodes.Add(CreateNode("talent_m_pen", "Arcane Pierce", StatType.MagicPenetration, 3.0f, 10)); // 3% * 10 = 30%
                talentNodes.Add(CreateNode("talent_dmg_amp", "Battle Mastery", StatType.DamageAmpPercent, 2.5f, 10)); // 2.5% * 10 = 25%
                talentNodes.Add(CreateNode("talent_dmg_red", "Iron Resolve", StatType.DamageReductionPercent, 2.0f, 10)); // 2% * 10 = 20%
                talentNodes.Add(CreateNode("talent_weight", "Titan's Belt", StatType.MaxWeightCapacity, 2.0f, 10)); // +2 * 10 = +20 capacity
                talentNodes.Add(CreateNode("talent_equip_slot", "Chain Expansion", StatType.MaxEquipmentSlots, 1.0f, 21)); // +1 slot * 21 = 3 -> 24 slots
            }

            foreach (var node in talentNodes)
            {
                if (!talentLevels.ContainsKey(node.TalentId))
                {
                    talentLevels[node.TalentId] = 0;
                }
            }
        }

        private TalentNodeSO CreateNode(string id, string name, StatType stat, float val, int maxLvl)
        {
            var node = ScriptableObject.CreateInstance<TalentNodeSO>();
            node.Configure(id, name, stat, val, maxLvl, 1);
            return node;
        }

        public int GetTalentLevel(string talentId)
        {
            if (talentNodes.Count == 0) SetupDefaultTalents();
            talentLevels.TryGetValue(talentId, out int lvl);
            return lvl;
        }

        public bool CanUpgradeTalent(string talentId)
        {
            if (talentNodes.Count == 0) SetupDefaultTalents();
            var node = talentNodes.Find(n => n.TalentId == talentId);
            if (node == null) return false;

            int currentLvl = GetTalentLevel(talentId);
            if (currentLvl >= node.MaxLevel) return false;

            if (progression != null && progression.WishStars < node.CostPerLevel) return false;

            return true;
        }

        public bool UpgradeTalent(string talentId)
        {
            if (!CanUpgradeTalent(talentId)) return false;

            var node = talentNodes.Find(n => n.TalentId == talentId);
            if (progression != null)
            {
                if (!progression.SpendWishStars(node.CostPerLevel)) return false;
            }

            talentLevels[talentId] = GetTalentLevel(talentId) + 1;
            ApplyTalentsToHero();

            OnTalentLevelUp?.Invoke(talentId, talentLevels[talentId]);
            CombatEventBus.TriggerTalentUpgraded(talentId, talentLevels[talentId]);

            return true;
        }

        public void ApplyTalentsToHero()
        {
            if (heroEntity == null) return;

            // Reset talent modifiers
            heroEntity.TalentStats.ResetToZero();

            foreach (var node in talentNodes)
            {
                int lvl = GetTalentLevel(node.TalentId);
                if (lvl <= 0) continue;

                float bonus = node.GetTotalBonus(lvl);
                heroEntity.TalentStats.AddStat(node.StatType, bonus);
            }

            heroEntity.RecalculateStats();
        }

        public List<TalentLevelDTO> ExportDTO()
        {
            var list = new List<TalentLevelDTO>();
            foreach (var kvp in talentLevels)
            {
                list.Add(new TalentLevelDTO(kvp.Key, kvp.Value));
            }
            return list;
        }

        public void ImportDTO(List<TalentLevelDTO> dtos)
        {
            SetupDefaultTalents();
            if (dtos == null) return;

            foreach (var dto in dtos)
            {
                if (dto != null && !string.IsNullOrEmpty(dto.TalentId))
                {
                    talentLevels[dto.TalentId] = dto.CurrentLevel;
                }
            }

            ApplyTalentsToHero();
        }
    }
}
