using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Formulas;
using EndlessBattle.Combat.Queue;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Progression;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.Skills.Deliveries;
using EndlessBattle.Data.ScriptableObjects.Skills.Impacts;
using EndlessBattle.Data.ScriptableObjects.States;
using EndlessBattle.Progression.Waves;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class SharedPoolAndSpecialWeaponTests
    {
        private readonly List<Object> createdObjects = new List<Object>();

        [TearDown]
        public void Teardown()
        {
            for (int i = createdObjects.Count - 1; i >= 0; i--)
            {
                if (createdObjects[i] != null) Object.DestroyImmediate(createdObjects[i]);
            }
            createdObjects.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            createdObjects.Add(obj);
            return obj;
        }

        private CombatEntity CreateEntity(string name, bool isHero = false)
        {
            var go = Track(new GameObject(name));
            var entity = go.AddComponent<CombatEntity>();
            entity.IsHero = isHero;
            entity.IsPlayerSide = isHero;
            entity.BaseStats.MaxHP = 1000f;
            entity.BaseStats.PhysicalAttack = 100f;
            entity.BaseStats.MagicAttack = 100f;
            entity.BaseStats.PhysicalDefense = 0f;
            entity.BaseStats.MagicDefense = 0f;
            entity.BaseStats.CritRate = 0f;
            entity.RecalculateStats();
            entity.Health.Initialize(1000f);
            return entity;
        }

        [Test]
        public void MultiElement_AttackAndDefense_InheritSymmetricallyOnHeroAndEnemy()
        {
            var attacker = CreateEntity("Hero", true);
            var defender = CreateEntity("Enemy", false);

            var armor = Track(ScriptableObject.CreateInstance<EquipmentDataSO>());
            armor.SetRuntimeValues("eq_multi_armor", "Dual Ward", EquipmentCategory.Defense, ElementalType.Fire, 2, new PrimaryStatDefinition(StatType.PhysicalDefense, 0f, 0f));
            armor.SetOwnerAndMultiElements(EquipmentOwnerScope.Shared, new List<ElementalType> { ElementalType.Water });
            defender.Loadout.Equip(armor, ElementalType.Fire, "id1", 1, new[] { ElementalType.Fire, ElementalType.Water });

            Assert.IsTrue(defender.ResistsElement(ElementalType.Fire));
            Assert.IsTrue(defender.ResistsElement(ElementalType.Water));
            Assert.IsFalse(defender.ResistsElement(ElementalType.Lightning));

            // Dual Fire+Lightning vs Fire+Water armor -> Lightning is unresisted -> +30% bonus!
            var dualHit = DamageCalculator.CalculateDamage(attacker, defender, 1.0f, DamageType.Physical, new[] { ElementalType.Fire, ElementalType.Lightning }, false);
            Assert.AreEqual(130f, dualHit.FinalDamage, 0.01f);

            // Pure Fire vs Fire+Water armor -> fully resisted -> 0% bonus!
            var fireOnlyHit = DamageCalculator.CalculateDamage(attacker, defender, 1.0f, DamageType.Physical, new[] { ElementalType.Fire }, false);
            Assert.AreEqual(100f, fireOnlyHit.FinalDamage, 0.01f);
        }

        [Test]
        public void EnemyLoadoutDrafter_NormalFlyingMonster_FiltersMeleeAndHeroOnly_AndFillsMaxWeight()
        {
            var sword = Track(ScriptableObject.CreateInstance<EquipmentDataSO>());
            sword.SetRuntimeValues("eq_sword", "Shared Sword", EquipmentCategory.Melee, ElementalType.None, 1, new PrimaryStatDefinition());

            var heroExclusiveBow = Track(ScriptableObject.CreateInstance<EquipmentDataSO>());
            heroExclusiveBow.SetRuntimeValues("eq_hero_bow", "Hero Bow", EquipmentCategory.Ranged, ElementalType.None, 1, new PrimaryStatDefinition());
            heroExclusiveBow.SetOwnerAndMultiElements(EquipmentOwnerScope.HeroOnly, null);

            var orb = Track(ScriptableObject.CreateInstance<EquipmentDataSO>());
            orb.SetRuntimeValues("eq_orb", "Shared Orb", EquipmentCategory.Ranged, ElementalType.Fire, 2, new PrimaryStatDefinition());

            var pool = new List<EquipmentDataSO> { sword, heroExclusiveBow, orb };

            var normalFlyer = Track(ScriptableObject.CreateInstance<MonsterDataSO>());
            normalFlyer.SetRuntimeValues("mon_imp", "Demon Imp", 100f, 10f, 10f, 5f, 5f, ElementalType.Fire, BodySize.Size1x1, SlotTier.High, false);
            normalFlyer.ConfigureSharedPoolSettings(MonsterRole.Normal, 4, 3, 1.5f);

            var drafted = EnemyLoadoutDrafter.DraftLoadout(
                normalFlyer,
                pool,
                SlotTier.High,
                () => ElementalType.Nature,
                count => 0);

            Assert.AreEqual(2, drafted.Count, "4W capacity with 2W Ranged Orb should draft 2 duplicates = 4W.");
            Assert.AreEqual(orb, drafted[0].Data);
            Assert.AreEqual(ElementalType.Nature, drafted[0].EffectiveElement);
            Assert.AreEqual(orb, drafted[1].Data);

            // Boss / MiniBoss / Summon ignore Shared Pool completely
            var boss = Track(ScriptableObject.CreateInstance<MonsterDataSO>());
            boss.SetRuntimeValues("mon_boss", "Boss", 500f, 20f, 20f, 10f, 10f, ElementalType.Fire, BodySize.Size2x2, SlotTier.Ground, true);
            Assert.AreEqual(0, EnemyLoadoutDrafter.DraftLoadout(boss, pool, SlotTier.Ground).Count);
        }

        [Test]
        public void SpecialWeaponFourPillars_Conditional_Passive_Context_And_StateCombo_AllFire()
        {
            var caster = CreateEntity("Hero", true);
            var target = CreateEntity("Target", false);

            var burn = Track(ScriptableObject.CreateInstance<DotStateSO>());
            burn.Configure(10f, 1f, DamageType.Magic, ElementalType.Fire);
            var poison = Track(ScriptableObject.CreateInstance<DotStateSO>());
            poison.Configure(10f, 1f, DamageType.Magic, ElementalType.Nature);

            var soBurn = new UnityEditor.SerializedObject(burn);
            soBurn.FindProperty("stateId").stringValue = "burn_test";
            soBurn.ApplyModifiedPropertiesWithoutUndo();

            var soPoison = new UnityEditor.SerializedObject(poison);
            soPoison.FindProperty("stateId").stringValue = "poison_test";
            soPoison.ApplyModifiedPropertiesWithoutUndo();

            var comboTrueDmg = Track(ScriptableObject.CreateInstance<DamageImpactSO>());
            comboTrueDmg.Configure(0.5f, DamageType.TrueDamage, ElementalType.None, false); // +50 True Damage

            var comboRegistry = Track(ScriptableObject.CreateInstance<StateComboRegistrySO>());
            comboRegistry.SetRules(new List<StateComboRule>
            {
                new StateComboRule
                {
                    ComboName = "Toxic Ignition",
                    ExistingState = burn,
                    TriggeringState = poison,
                    ConsumeExistingState = true,
                    ConsumeTriggeringState = true,
                    BonusImpacts = new List<ImpactActionSO> { comboTrueDmg }
                }
            });
            target.StatusEffects.ComboRegistry = comboRegistry;

            // 1. Apply burn, then apply poison -> triggers StateComboRegistry detonation (+50 True Damage)
            target.StatusEffects.ApplyState(burn, caster, 5f, 10f);
            float hpBeforeCombo = target.Health.CurrentHP;
            target.StatusEffects.ApplyState(poison, caster, 5f, 10f);
            Assert.AreEqual(hpBeforeCombo - 50f, target.Health.CurrentHP, 0.01f, "StateComboRegistry must trigger bonus impact independently from Elements.");

            // 2. ConditionalImpactSO (IsFinalHit) + ChainSynergy WeaponPassiveSO
            var bonusHit = Track(ScriptableObject.CreateInstance<DamageImpactSO>());
            bonusHit.Configure(0.25f, DamageType.TrueDamage, ElementalType.None, false); // +25 True Damage

            var conditional = Track(ScriptableObject.CreateInstance<ConditionalImpactSO>());
            conditional.Configure(SkillConditionType.IsFinalHit, new List<ImpactActionSO> { bonusHit });

            var chainPassive = Track(ScriptableObject.CreateInstance<ExecuteImpactsPassiveSO>());
            chainPassive.Configure(
                "p_chain",
                "Fire Resonance",
                "Deals +25 True Damage on cast start if adjacent weapon shares element.",
                PassiveTriggerType.ChainSynergy,
                new List<ImpactActionSO> { bonusHit },
                100f,
                1,
                false,
                true);

            var skill = Track(ScriptableObject.CreateInstance<SkillDefinitionSO>());
            skill.SetRuntimeValues("sk_cond", "Cond Strike", 0.5f, 2f, null, null, new List<ImpactActionSO> { conditional }, 2);

            var eq1 = Track(ScriptableObject.CreateInstance<EquipmentDataSO>());
            eq1.SetRuntimeValues("eq_1", "Fire Blade 1", EquipmentCategory.Melee, ElementalType.Fire, 1, new PrimaryStatDefinition(), skill);
            eq1.SetOwnerAndMultiElements(EquipmentOwnerScope.Shared, null, new List<WeaponPassiveSO> { chainPassive });

            var eq2 = Track(ScriptableObject.CreateInstance<EquipmentDataSO>());
            eq2.SetRuntimeValues("eq_2", "Fire Blade 2", EquipmentCategory.Melee, ElementalType.Fire, 1, new PrimaryStatDefinition(), skill);

            caster.Loadout.Equip(eq1, ElementalType.Fire, "i1", 1);
            caster.Loadout.Equip(eq2, ElementalType.Fire, "i2", 1);

            var ctx = new SkillExecutionContext
            {
                Caster = caster,
                Target = target,
                Skill = skill,
                SourceEquipment = eq1,
                EffectiveElements = new[] { ElementalType.Fire },
                PrimaryElement = ElementalType.Fire,
                ChainIndex = 0,
                HitIndex = 1,
                TotalHits = 2
            };

            float hpBeforeSpecial = target.Health.CurrentHP;
            Assert.IsTrue(chainPassive.ShouldTrigger(ctx, eq1, 1, 0), "ChainSynergy must match adjacent Fire weapon in slot 1.");
            chainPassive.ExecutePassive(ctx, eq1, 1, 0);
            conditional.ExecuteImpact(ctx);
            Assert.AreEqual(hpBeforeSpecial - 50f, target.Health.CurrentHP, 0.01f, "ChainSynergy (+25) + Conditional IsFinalHit (+25) must deal +50 True Damage.");
        }

        [Test]
        public void ProjectileFlightDelivery_AimsAtExactTargetCenter_WithoutOvershoot()
        {
            var caster = CreateEntity("FlyingDemon", false);
            caster.transform.position = new Vector3(2f, 1.5f, 0f);
            var target = CreateEntity("Hero", true);
            target.transform.position = new Vector3(-2f, -3.55f, 0f);

            var delivery = Track(ScriptableObject.CreateInstance<ProjectileFlightDeliverySO>());
            bool ok = delivery.TryBuildCastSweep(caster, new List<CombatEntity> { target }, null, out var sweep);

            Assert.IsTrue(ok);
            Assert.AreEqual(target.GetCenterPosition().x, sweep.EndPos.x, 0.001f);
            Assert.AreEqual(target.GetCenterPosition().y, sweep.EndPos.y, 0.001f);
        }
    }
}
