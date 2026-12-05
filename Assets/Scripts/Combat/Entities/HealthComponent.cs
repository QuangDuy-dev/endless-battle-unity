using System;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;

namespace EndlessBattle.Combat.Entities
{
    public struct AppliedDamageResult
    {
        public float FinalDamage;
        public float ShieldAbsorbed;
        public float HpDamage;
        public bool KilledTarget;
    }

    public class HealthComponent : MonoBehaviour
    {
        [SerializeField] private float maxHP = 200f;
        [SerializeField] private float currentHP = 200f;
        [SerializeField] private float maxShield = 0f;
        [SerializeField] private float currentShield = 0f;

        private float shieldDurationTimer = 0f;

        public float MaxHP => maxHP;
        public float CurrentHP => currentHP;
        public float MaxShield => maxShield;
        public float CurrentShield => currentShield;
        public bool IsAlive => currentHP > 0f;

        public event Action<float, float> OnHealthChanged; // (current, max)
        public event Action<float, float> OnShieldChanged; // (current, max)
        public event Action<HealthComponent> OnDied;

        public void Initialize(float hp, float shield = 0f)
        {
            maxHP = Mathf.Max(1f, hp);
            currentHP = maxHP;
            maxShield = Mathf.Max(0f, shield);
            currentShield = maxShield;
            shieldDurationTimer = 0f;

            OnHealthChanged?.Invoke(currentHP, maxHP);
            OnShieldChanged?.Invoke(currentShield, maxShield);
        }

        private void Update()
        {
            if (currentShield > 0f && shieldDurationTimer > 0f)
            {
                shieldDurationTimer -= Time.deltaTime;
                if (shieldDurationTimer <= 0f)
                {
                    currentShield = 0f;
                    OnShieldChanged?.Invoke(0f, maxShield);
                    CombatEventBus.TriggerShieldChanged(new ShieldEventContext
                    {
                        Target = gameObject,
                        CurrentShield = 0f,
                        MaxShield = maxShield,
                        Delta = -maxShield
                    });
                }
            }
        }

        public AppliedDamageResult TakeDamage(float damage, DamageType type, ElementalType element, bool isCrit)
        {
            var res = new AppliedDamageResult
            {
                FinalDamage = Mathf.Max(0f, damage),
                ShieldAbsorbed = 0f,
                HpDamage = 0f,
                KilledTarget = false
            };

            if (!IsAlive || res.FinalDamage <= 0f)
            {
                return res;
            }

            if (type == DamageType.TrueDamage)
            {
                // True Damage: Bypasses shield entirely, strikes HP directly
                res.ShieldAbsorbed = 0f;
                res.HpDamage = res.FinalDamage;
                currentHP = Mathf.Max(0f, currentHP - res.HpDamage);
            }
            else
            {
                // Physical or Magic damage: absorbed by shield first
                if (currentShield > 0f)
                {
                    float absorbed = Mathf.Min(currentShield, res.FinalDamage);
                    currentShield -= absorbed;
                    res.ShieldAbsorbed = absorbed;
                    res.HpDamage = res.FinalDamage - absorbed;

                    OnShieldChanged?.Invoke(currentShield, maxShield);
                    CombatEventBus.TriggerShieldChanged(new ShieldEventContext
                    {
                        Target = gameObject,
                        CurrentShield = currentShield,
                        MaxShield = maxShield,
                        Delta = -absorbed
                    });
                }
                else
                {
                    res.HpDamage = res.FinalDamage;
                }

                if (res.HpDamage > 0f)
                {
                    currentHP = Mathf.Max(0f, currentHP - res.HpDamage);
                }
            }

            OnHealthChanged?.Invoke(currentHP, maxHP);

            if (currentHP <= 0f)
            {
                res.KilledTarget = true;
                OnDied?.Invoke(this);
            }

            return res;
        }

        public void AddShield(float amount, float duration)
        {
            if (amount <= 0f || !IsAlive) return;

            currentShield += amount;
            maxShield = Mathf.Max(maxShield, currentShield);
            shieldDurationTimer = Mathf.Max(shieldDurationTimer, duration);

            OnShieldChanged?.Invoke(currentShield, maxShield);
            CombatEventBus.TriggerShieldChanged(new ShieldEventContext
            {
                Target = gameObject,
                CurrentShield = currentShield,
                MaxShield = maxShield,
                Delta = amount
            });
        }

        public void Heal(float amount)
        {
            if (amount <= 0f || !IsAlive) return;

            currentHP = Mathf.Min(maxHP, currentHP + amount);
            OnHealthChanged?.Invoke(currentHP, maxHP);
        }
    }
}
