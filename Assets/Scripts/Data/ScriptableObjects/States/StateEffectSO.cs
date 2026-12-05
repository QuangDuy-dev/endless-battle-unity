using UnityEngine;
using EndlessBattle.Combat.Entities;

namespace EndlessBattle.Data.ScriptableObjects.States
{
    public abstract class StateEffectSO : ScriptableObject
    {
        [SerializeField] private string stateId = "state_generic";
        [SerializeField] private string stateName = "Generic State";
        [SerializeField] private Sprite icon;
        [SerializeField] private bool isDebuff;
        [SerializeField] private int maxStacks = 1;

        public string StateId => stateId;
        public string StateName => stateName;
        public Sprite Icon => icon;
        public bool IsDebuff => isDebuff;
        public int MaxStacks => Mathf.Max(1, maxStacks);

        public virtual void OnApplied(CombatEntity target, CombatEntity source, float duration, float potency) { }
        public virtual void OnTick(CombatEntity target, float deltaTime) { }
        public virtual void OnExpired(CombatEntity target) { }
    }
}
