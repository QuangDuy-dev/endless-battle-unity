using UnityEngine;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Core.Enums;

namespace EndlessBattle.Data.ScriptableObjects.Equipment
{
    /// <summary>
    /// Base hook for modular data-driven passive effects attached to EquipmentDataSO.
    /// Executes for both Hero and Enemies via EquipmentLoadout + SkillQueueController.
    /// </summary>
    public abstract class WeaponPassiveSO : ScriptableObject
    {
        [SerializeField] private string passiveId = "passive_generic";
        [SerializeField] private string passiveName = "Weapon Passive";
        [TextArea(2, 3)]
        [SerializeField] private string description = "";
        [SerializeField] private PassiveTriggerType trigger = PassiveTriggerType.OnHit;
        [SerializeField] [Min(1)] private int everyNCasts = 3;

        public string PassiveId => passiveId;
        public string PassiveName => passiveName;
        public string Description => description;
        public PassiveTriggerType Trigger => trigger;
        public int EveryNCasts => Mathf.Max(1, everyNCasts);

        protected void ConfigureBase(string id, string displayName, string desc, PassiveTriggerType trig, int nCasts = 3)
        {
            passiveId = id;
            passiveName = displayName;
            description = desc;
            trigger = trig;
            everyNCasts = Mathf.Max(1, nCasts);
        }

        public virtual bool ShouldTrigger(SkillExecutionContext ctx, EquipmentDataSO sourceItem, int itemLevel, int chainIndex)
        {
            if (ctx == null) return false;
            if (trigger == PassiveTriggerType.EveryNthCast)
            {
                return ctx.CastNumber > 0 && (ctx.CastNumber % EveryNCasts) == 0;
            }
            if (trigger == PassiveTriggerType.OnCrit)
            {
                return ctx.HasCrit;
            }
            return true;
        }

        public abstract void ExecutePassive(SkillExecutionContext ctx, EquipmentDataSO sourceItem, int itemLevel, int chainIndex);
    }
}
