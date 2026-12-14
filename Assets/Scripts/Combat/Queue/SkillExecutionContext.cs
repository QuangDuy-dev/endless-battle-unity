using System.Collections.Generic;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Skills;

namespace EndlessBattle.Combat.Queue
{
    /// <summary>
    /// Mutable runtime context passed through SkillQueue, ImpactActionSO, ConditionalImpactSO,
    /// WeaponPassiveSO, and StateEffectSO so special weapon mechanics can read rolled elements,
    /// item upgrade level, chain slot index, cast counter, and damage telemetry without hardcoding.
    /// </summary>
    public class SkillExecutionContext
    {
        public CombatEntity Caster;
        public CombatEntity Target;
        public SkillDefinitionSO Skill;
        public SkillInstance SkillInstance;
        public EquipmentDataSO SourceEquipment;
        public IReadOnlyList<ElementalType> EffectiveElements;
        public ElementalType PrimaryElement;
        public int SourceItemLevel = 1;
        public int ChainIndex = -1;
        public int CastNumber = 1;
        public int HitIndex = 0;
        public int TotalHits = 1;
        public int ActiveTargetCount = 1;
        public bool HasCrit = false;
        public SkillExecutionReport Report;
        public DamageContext LastDamage;
        public string TriggeredStateId;

        public bool IsFinalHit => TotalHits > 0 && HitIndex >= TotalHits - 1;

        public ElementalType ResolvePrimaryElement(ElementalType fallback = ElementalType.None)
        {
            if (PrimaryElement != ElementalType.None) return PrimaryElement;
            if (EffectiveElements != null)
            {
                for (int i = 0; i < EffectiveElements.Count; i++)
                {
                    if (EffectiveElements[i] != ElementalType.None) return EffectiveElements[i];
                }
            }
            if (Report != null && Report.EffectiveElement != ElementalType.None)
            {
                return Report.EffectiveElement;
            }
            return fallback;
        }
    }
}
