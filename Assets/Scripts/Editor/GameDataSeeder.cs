#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Progression;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.Skills.Deliveries;
using EndlessBattle.Data.ScriptableObjects.Skills.Impacts;
using EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters;
using EndlessBattle.Data.ScriptableObjects.States;
using EndlessBattle.Data.ScriptableObjects.Visuals;

public static class GameDataSeeder
{
    private const string DataRoot = "Assets/Resources/GameData";
    private const string ItemIconsRoot = "Assets/Sprites/UI/Items";
    private const string SkillTreeIconsRoot = "Assets/Sprites/UI/SkillTree";

    private const string TestDummyEqPath = DataRoot + "/Equipment/Eq_TestDummyStick.asset";
    private const string TestDummySkillPath = DataRoot + "/Skills/Skill_TestDummy.asset";

    [MenuItem("EndlessBattle/Seed All Game Data")]
    public static void SeedAllData()
    {
        EnsureDir(DataRoot);
        CleanLegacyWeaponAssets();

        // 1. Roll Table & Monster Curve
        var rollTable = CreateOrUpdateAsset<SubStatRollTableSO>($"{DataRoot}/SubStatRollTable.asset", null);
        CreateOrUpdateAsset<MonsterStatCurveSO>($"{DataRoot}/MonsterStatCurve.asset", null);

        // 2. States
        var stunState = SeedState<StunStateSO>("State_Stun", "state_stun", "Stunned", true, 1);
        var freezeState = SeedState<FreezeStateSO>("State_Freeze", "state_freeze", "Frozen", true, 1);
        var burnState = SeedState<DotStateSO>("State_BurnDoT", "state_burn", "Burning", true, 3, so =>
        {
            so.Configure(18f, 1.0f, DamageType.Magic, ElementalType.Fire);
        });
        var poisonState = SeedState<DotStateSO>("State_PoisonDoT", "state_poison", "Poisoned", true, 3, so =>
        {
            so.Configure(15f, 1.0f, DamageType.Magic, ElementalType.Nature);
        });
        SeedState<ShieldStateSO>("State_Shield", "state_shield", "Shielded", false, 1);
        SeedState<TrueDamageChargeStateSO>("State_MeteorTrueDamageCharge", "state_meteor_true_dmg", "Meteor True Damage", false, 1, so =>
        {
            so.Configure(5, 25f);
        });

        // 3. Target Filters
        var fFrontmost = CreateOrUpdateAsset<FrontmostEnemyFilterSO>($"{DataRoot}/Skills/Filters/Filter_FrontmostEnemy.asset", null);
        var fAllEnemies = CreateOrUpdateAsset<AllEnemiesFilterSO>($"{DataRoot}/Skills/Filters/Filter_AllEnemies.asset", null);
        var fRandom1 = CreateOrUpdateAsset<RandomEnemiesFilterSO>($"{DataRoot}/Skills/Filters/Filter_Random1Enemy.asset", f => f.SetTargetCount(1));
        CreateOrUpdateAsset<RandomEnemiesFilterSO>($"{DataRoot}/Skills/Filters/Filter_Random2Enemies.asset", f => f.SetTargetCount(2));
        CreateOrUpdateAsset<RandomEnemiesFilterSO>($"{DataRoot}/Skills/Filters/Filter_Random3Enemies.asset", f => f.SetTargetCount(3));
        CreateOrUpdateAsset<SelfFilterSO>($"{DataRoot}/Skills/Filters/Filter_Self.asset", null);
        CreateOrUpdateAsset<LowestHpAllyFilterSO>($"{DataRoot}/Skills/Filters/Filter_LowestHpAlly.asset", null);
        CreateOrUpdateAsset<TierRestrictedFilterSO>($"{DataRoot}/Skills/Filters/Filter_GroundOnly.asset", f => f.Configure(true, false, false));
        var fGroundAndHigh = CreateOrUpdateAsset<TierRestrictedFilterSO>($"{DataRoot}/Skills/Filters/Filter_GroundAndHigh.asset", f => f.Configure(true, true, false));

        // 4. MOBA Polymorphic Delivery Archetypes (+ legacy deliveries for tests)
        var dProjectileFlight = CreateOrUpdateAsset<ProjectileFlightDeliverySO>($"{DataRoot}/Skills/Deliveries/Delivery_ProjectileFlight.asset", null);
        var dRadialBlast = CreateOrUpdateAsset<RadialBlastDeliverySO>($"{DataRoot}/Skills/Deliveries/Delivery_RadialBlast.asset", null);
        var dSkyStrike = CreateOrUpdateAsset<SkyStrikeSequentialDeliverySO>($"{DataRoot}/Skills/Deliveries/Delivery_SkyStrikeSequential.asset", null);
        CreateOrUpdateAsset<SummonMinionDeliverySO>($"{DataRoot}/Skills/Deliveries/Delivery_SummonMinion.asset", null);
        CreateOrUpdateAsset<InstantAuraDeliverySO>($"{DataRoot}/Skills/Deliveries/Delivery_InstantAura.asset", null);
        var dMelee = CreateOrUpdateAsset<MeleeDashDeliverySO>($"{DataRoot}/Skills/Deliveries/Delivery_MeleeDash.asset", null);
        CreateOrUpdateAsset<ProjectileDeliverySO>($"{DataRoot}/Skills/Deliveries/Delivery_Projectile.asset", null);
        CreateOrUpdateAsset<OverheadDropDeliverySO>($"{DataRoot}/Skills/Deliveries/Delivery_OverheadDrop.asset", null);

        // 5. Impacts
        var impSlash = CreateDamageImpact("Impact_Slash", 1.15f, DamageType.Physical, ElementalType.None);
        var impOrcAxe = CreateDamageImpact("Impact_OrcAxe", 1.0f, DamageType.Physical, ElementalType.None);
        var impOrcRage = CreateDamageImpact("Impact_OrcRage", 1.25f, DamageType.Physical, ElementalType.Fire);
        var impDemonFire = CreateDamageImpact("Impact_DemonFire", 1.15f, DamageType.Magic, ElementalType.Fire);
        var impDemonBolt = CreateDamageImpact("Impact_DemonBolt", 1.10f, DamageType.Magic, ElementalType.Lightning);
        var impGargoyleDive = CreateDamageImpact("Impact_GargoyleDive", 1.20f, DamageType.Physical, ElementalType.Earth);
        var impBossNova = CreateDamageImpact("Impact_BossNova", 1.40f, DamageType.Magic, ElementalType.Fire);

        var impApplyBurn = CreateApplyStateImpact("Impact_ApplyBurn", burnState, 4.0f, 18f, 80f, false);
        var impApplyStun = CreateApplyStateImpact("Impact_ApplyStun", stunState, 1.5f, 1f, 50f, false);

        // 6. VisualAudioBindings
        var vabPhys = CreateVAB("VAB_PhysicalSlash", "Attack01", "slash_physical", "", "hit_spark", ElementalType.None, Color.white, 0.04f);
        var vabFire = CreateVAB("VAB_Fire", "Attack02", "fire_burst", "fire_burst", "fire_burst", ElementalType.Fire, new Color(1f, 0.38f, 0.15f), 0.06f);
        var vabEarth = CreateVAB("VAB_Earth", "Attack02", "earth_slam", "", "earth_slam", ElementalType.Earth, new Color(0.85f, 0.58f, 0.22f), 0.06f);
        var vabElectric = CreateVAB("VAB_Electric", "Attack01", "electric_chain", "electric_chain", "electric_chain", ElementalType.Lightning, new Color(1f, 0.92f, 0.25f), 0.05f);
        var vabBoss = CreateVAB("VAB_BossBlood", "Attack02", "blood_nova", "", "fire_burst", ElementalType.Fire, new Color(0.85f, 0.1f, 0.2f), 0.08f);

        // 7. Single Toggleable Sandbox Weapon ([Sandbox] Test Dummy Stick)
        var skTestDummy = CreateSkill(
            "Skill_TestDummy",
            "sk_test_dummy",
            "[Sandbox] Dummy Radial Swing",
            "Toggleable sandbox weapon skill using MOBA RadialBlastDeliverySO.",
            EquipmentCategory.Melee,
            1,
            0.55f,
            1.6f,
            1,
            fGroundAndHigh,
            dRadialBlast,
            new List<ImpactActionSO> { impSlash },
            vabPhys,
            $"{ItemIconsRoot}/sword1.png");

        CreateEquipment(
            "Eq_TestDummyStick",
            "eq_test_dummy_stick",
            "[Sandbox] Test Dummy Stick",
            "Starter sandbox weapon. Remove anytime via EndlessBattle > Remove Test Dummy Weapon.",
            EquipmentCategory.Melee,
            ElementalType.None,
            1,
            1,
            new PrimaryStatDefinition(StatType.PhysicalAttack, 22f, 4f),
            skTestDummy,
            rollTable,
            $"{ItemIconsRoot}/sword1.png");

        // 7b. Thunder Staff (SkyStrikeSequentialDeliverySO -> VFX_Electric crashing from sky onto all valid targets!)
        var impThunder = CreateDamageImpact("Impact_ThunderStrike", 1.25f, DamageType.Magic, ElementalType.Lightning);
        var skThunderStrike = CreateSkill(
            "Skill_ThunderSkyStrike",
            "sk_thunder_skystrike",
            "Thiên Lôi Giáng Thế",
            "Gọi tia sét từ trên trời đánh tuần tự xuống tất cả mục tiêu hợp lệ.",
            EquipmentCategory.Ranged,
            2,
            0.70f,
            2.4f,
            1,
            fAllEnemies,
            dSkyStrike,
            new List<ImpactActionSO> { impThunder },
            vabElectric,
            $"{ItemIconsRoot}/staff1.png");

        CreateEquipment(
            "Eq_ThunderStaff",
            "eq_thunder_staff",
            "Trượng Thiên Lôi",
            "Triệu hồi tia sét giáng từ trên trời xuống từng mục tiêu hợp lệ.",
            EquipmentCategory.Ranged,
            ElementalType.Lightning,
            2,
            1,
            new PrimaryStatDefinition(StatType.MagicAttack, 28f, 5f),
            skThunderStrike,
            rollTable,
            $"{ItemIconsRoot}/staff1.png");

        // 8. Monster Skills (using MOBA polymorphic deliveries + real weapon icons above Enemy heads!)
        var skOrcCleaver = CreateSkill("Skill_OrcCleaver", "skill_orc_cleaver", "Orc Cleaver", "Heavy ground axe swing.",
            EquipmentCategory.Melee, 1, 0.70f, 2.2f, 1, fFrontmost, dMelee, new List<ImpactActionSO> { impOrcAxe }, vabPhys, $"{ItemIconsRoot}/axe.png");
        var skOrcBerserk = CreateSkill("Skill_OrcBerserk", "skill_orc_berserk", "Berserk Smash", "Fiery enraged axe strike.",
            EquipmentCategory.Melee, 1, 0.65f, 2.0f, 2, fFrontmost, dRadialBlast, new List<ImpactActionSO> { impOrcRage, impApplyBurn }, vabFire, $"{ItemIconsRoot}/axe.png");
        var skDemonFirebolt = CreateSkill("Skill_DemonFirebolt", "skill_demon_firebolt", "Imp Firebolt", "High-tier demon hurls fire.",
            EquipmentCategory.Ranged, 1, 0.60f, 2.4f, 1, fFrontmost, dProjectileFlight, new List<ImpactActionSO> { impDemonFire }, vabFire, $"{ItemIconsRoot}/orb2.png");
        var skDemonCurse = CreateSkill("Skill_DemonCurse", "skill_demon_curse", "Warlock Bolt", "Lightning curse from high altitude.",
            EquipmentCategory.Ranged, 1, 0.75f, 2.8f, 1, fRandom1, dProjectileFlight, new List<ImpactActionSO> { impDemonBolt, impApplyStun }, vabElectric, $"{ItemIconsRoot}/staff10.png");
        var skGargoyleDive = CreateSkill("Skill_GargoyleDive", "skill_gargoyle_dive", "Sky Dive", "Super-high swoop attack.",
            EquipmentCategory.Ranged, 1, 0.65f, 2.5f, 1, fFrontmost, dRadialBlast, new List<ImpactActionSO> { impGargoyleDive }, vabEarth, $"{ItemIconsRoot}/spear.png");
        var skBossNova = CreateSkill("Skill_BossBloodNova", "skill_boss_blood_nova", "Blood Nova", "Devastating sky-strike Boss explosion.",
            EquipmentCategory.Special, 1, 1.00f, 3.6f, 2, fAllEnemies, dSkyStrike, new List<ImpactActionSO> { impBossNova, impApplyBurn }, vabBoss, null);

        // 9. Monsters (6 across Ground, High, SuperHigh, and 2x2 Boss)
        var mOrcWarrior = CreateMonster("Monster_OrcWarrior", "mon_orc_warrior", "Orc Warrior", 140f, 18f, 4f, 10f, 6f,
            ElementalType.Earth, ElementalType.Fire, BodySize.Size1x1, SlotTier.Ground, false, 30, 12,
            new[] { skOrcCleaver }, "Assets/Sprites/Characters/Orc/Orc_Idle.png");

        var mOrcBerserker = CreateMonster("Monster_OrcBerserker", "mon_orc_berserker", "Orc Berserker", 190f, 24f, 8f, 12f, 8f,
            ElementalType.Fire, ElementalType.Water, BodySize.Size1x1, SlotTier.Ground, false, 45, 18,
            new[] { skOrcBerserk }, "Assets/Sprites/Characters/Orc/Orc_Idle.png");

        var mDemonImp = CreateMonster("Monster_DemonImp", "mon_demon_imp", "Demon Imp", 120f, 10f, 22f, 6f, 10f,
            ElementalType.Fire, ElementalType.Water, BodySize.Size1x1, SlotTier.High, false, 40, 16,
            new[] { skDemonFirebolt }, "Assets/Sprites/Characters/Demon/Demon_A_Idle.png");

        var mDemonWarlock = CreateMonster("Monster_DemonWarlock", "mon_demon_warlock", "Demon Warlock", 175f, 12f, 28f, 8f, 14f,
            ElementalType.Lightning, ElementalType.Earth, BodySize.Size1x1, SlotTier.High, false, 55, 22,
            new[] { skDemonCurse, skDemonFirebolt }, "Assets/Sprites/Characters/Demon/Demon_A_Idle.png");

        var mSkyGargoyle = CreateMonster("Monster_SkyGargoyle", "mon_sky_gargoyle", "Sky Gargoyle", 160f, 22f, 14f, 14f, 12f,
            ElementalType.Earth, ElementalType.Lightning, BodySize.Size1x1, SlotTier.SuperHigh, false, 65, 26,
            new[] { skGargoyleDive }, "Assets/Sprites/Characters/Demon/Demon_A_Idle.png");

        var mBloodBoss = CreateMonster("Monster_BloodMonsterBoss", "mon_blood_boss", "Blood Lord Azazel", 850f, 36f, 34f, 20f, 18f,
            ElementalType.Fire, ElementalType.Water, BodySize.Size2x2, SlotTier.Ground, true, 300, 150,
            new[] { skOrcBerserk, skBossNova }, "Assets/Sprites/Characters/BloodMonster/Blood Monster_A_Idle.png");

        // 10. Dynamic N-SubWave Waves 1-10 & Round 1
        var waves = new List<WaveDataSO>
        {
            CreateWave(1, new List<SubWaveData>
            {
                Sub(1, Entry(mOrcWarrior, 0), Entry(mOrcWarrior, 1)),
                Sub(2, Entry(mOrcWarrior, 0), Entry(mOrcBerserker, 1))
            }),
            CreateWave(2, new List<SubWaveData>
            {
                Sub(1, Entry(mOrcWarrior, 0), Entry(mOrcWarrior, 1)),
                Sub(2, Entry(mOrcWarrior, 0), Entry(mOrcBerserker, 2), Entry(mDemonImp, 4))
            }),
            CreateWave(3, new List<SubWaveData>
            {
                Sub(1, Entry(mOrcWarrior, 0), Entry(mDemonImp, 4)),
                Sub(2, Entry(mOrcBerserker, 0), Entry(mDemonImp, 4), Entry(mDemonImp, 5)),
                Sub(3, Entry(mOrcBerserker, 1), Entry(mDemonWarlock, 4))
            }),
            CreateWave(4, new List<SubWaveData>
            {
                Sub(1, Entry(mOrcWarrior, 0), Entry(mOrcWarrior, 1)),
                Sub(2, Entry(mOrcBerserker, 0), Entry(mDemonImp, 4), Entry(mDemonImp, 5)),
                Sub(3, Entry(mOrcBerserker, 0), Entry(mDemonWarlock, 4))
            }),
            CreateWave(5, new List<SubWaveData>
            {
                Sub(1, Entry(mOrcBerserker, 0), Entry(mDemonImp, 4)),
                Sub(2, Entry(mOrcWarrior, 0), Entry(mSkyGargoyle, 8)),
                Sub(3, Entry(mOrcBerserker, 0), Entry(mDemonImp, 4), Entry(mSkyGargoyle, 8))
            }),
            CreateWave(6, new List<SubWaveData>
            {
                Sub(1, Entry(mOrcWarrior, 0), Entry(mOrcBerserker, 1)),
                Sub(2, Entry(mDemonWarlock, 4), Entry(mSkyGargoyle, 8)),
                Sub(3, Entry(mOrcBerserker, 0), Entry(mDemonWarlock, 4), Entry(mSkyGargoyle, 8))
            }),
            CreateWave(7, new List<SubWaveData>
            {
                Sub(1, Entry(mOrcBerserker, 0), Entry(mOrcBerserker, 1)),
                Sub(2, Entry(mDemonImp, 4), Entry(mDemonWarlock, 5)),
                Sub(3, Entry(mOrcBerserker, 0), Entry(mDemonWarlock, 4), Entry(mSkyGargoyle, 8)),
                Sub(4, Entry(mOrcBerserker, 1), Entry(mSkyGargoyle, 8), Entry(mSkyGargoyle, 9))
            }),
            CreateWave(8, new List<SubWaveData>
            {
                Sub(1, Entry(mOrcBerserker, 0), Entry(mDemonWarlock, 4)),
                Sub(2, Entry(mDemonWarlock, 4), Entry(mDemonWarlock, 5)),
                Sub(3, Entry(mOrcBerserker, 0), Entry(mSkyGargoyle, 8), Entry(mSkyGargoyle, 9))
            }),
            CreateWave(9, new List<SubWaveData>
            {
                Sub(1, Entry(mOrcBerserker, 0), Entry(mOrcBerserker, 1), Entry(mDemonImp, 4)),
                Sub(2, Entry(mDemonWarlock, 4), Entry(mDemonWarlock, 5)),
                Sub(3, Entry(mOrcBerserker, 0), Entry(mSkyGargoyle, 8), Entry(mSkyGargoyle, 9)),
                Sub(4, Entry(mOrcBerserker, 0), Entry(mDemonWarlock, 4), Entry(mSkyGargoyle, 8))
            }),
            CreateWave(10, new List<SubWaveData>
            {
                Sub(1, Entry(mOrcBerserker, 0), Entry(mDemonWarlock, 4)),
                Sub(2, Entry(mBloodBoss, 0), Entry(mDemonImp, 4), Entry(mDemonImp, 5))
            })
        };

        CreateOrUpdateAsset<RoundDataSO>($"{DataRoot}/Progression/Round_01.asset", r =>
        {
            r.SetRuntimeValues(1, waves, mBloodBoss);
        });

        // 11. 8 Talent Nodes (including Talent_EquipSlot 3 -> 24)
        CreateTalent("Talent_GlobalCDR", "talent_cdr", "Swift Channelling", "Reduces global cooldown of all skills by 2% per level.",
            StatType.GlobalCDR, 2.0f, 15, 1, $"{SkillTreeIconsRoot}/feather.png");
        CreateTalent("Talent_Lifesteal", "talent_lifesteal", "Vampiric Touch", "Restores HP equal to 1.5% of Final Damage dealt per level.",
            StatType.Lifesteal, 1.5f, 10, 1, $"{SkillTreeIconsRoot}/ruby.png");
        CreateTalent("Talent_PhysicalPen", "talent_p_pen", "Sundering Strike", "Ignores 3% of enemy Physical Defense per level.",
            StatType.PhysicalPenetration, 3.0f, 10, 1, $"{SkillTreeIconsRoot}/sword.png");
        CreateTalent("Talent_MagicPen", "talent_m_pen", "Arcane Pierce", "Ignores 3% of enemy Magic Defense per level.",
            StatType.MagicPenetration, 3.0f, 10, 1, $"{SkillTreeIconsRoot}/crystal.png");
        CreateTalent("Talent_DamageAmp", "talent_dmg_amp", "Battle Mastery", "Increases all Final Damage dealt by 2.5% per level.",
            StatType.DamageAmpPercent, 2.5f, 10, 1, $"{SkillTreeIconsRoot}/diamond.png");
        CreateTalent("Talent_DamageRed", "talent_dmg_red", "Iron Resolve", "Reduces all incoming damage by 2% per level.",
            StatType.DamageReductionPercent, 2.0f, 10, 1, $"{SkillTreeIconsRoot}/shield.png");
        CreateTalent("Talent_MaxWeight", "talent_weight", "Titan's Belt", "Expands Equipment Weight Capacity by +2W per level.",
            StatType.MaxWeightCapacity, 2.0f, 10, 1, $"{SkillTreeIconsRoot}/gold_chest.png");
        CreateTalent("Talent_EquipSlot", "talent_equip_slot", "Chain Expansion", "Unlocks +1 Equipment Chain Slot (3 up to 24 max).",
            StatType.MaxEquipmentSlots, 1.0f, 21, 1, $"{SkillTreeIconsRoot}/scroll.png");

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[GameDataSeeder] Seeded Portrait 9:16 Endless Battle ScriptableObjects (Sandbox Test Dummy Stick + N-SubWaves + 8 Talents).");
    }

    [MenuItem("EndlessBattle/Remove Test Dummy Weapon")]
    public static void RemoveTestDummyWeapon()
    {
        bool changed = false;
        if (AssetDatabase.LoadAssetAtPath<Object>(TestDummyEqPath) != null)
        {
            AssetDatabase.DeleteAsset(TestDummyEqPath);
            changed = true;
        }
        if (AssetDatabase.LoadAssetAtPath<Object>(TestDummySkillPath) != null)
        {
            AssetDatabase.DeleteAsset(TestDummySkillPath);
            changed = true;
        }
        if (changed)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GameDataSeeder] Removed [Sandbox] Test Dummy Stick and Skill_TestDummy.");
        }
    }

    private static void CleanLegacyWeaponAssets()
    {
        string eqDir = $"{DataRoot}/Equipment";
        if (Directory.Exists(eqDir))
        {
            foreach (var file in Directory.GetFiles(eqDir, "*.asset"))
            {
                string norm = file.Replace('\\', '/');
                if (!norm.EndsWith("Eq_TestDummyStick.asset"))
                {
                    AssetDatabase.DeleteAsset(norm);
                }
            }
        }

        string[] legacyHeroSkills =
        {
            "Skill_IronSlash", "Skill_FlameCleave", "Skill_FrostEdge", "Skill_ThunderSpear",
            "Skill_HunterVolley", "Skill_AquaBolt", "Skill_VineLash", "Skill_StormChain",
            "Skill_MeteorTome", "Skill_BastionGuard", "Skill_DragonRoar", "Skill_SteelBulwark",
            "Skill_RubyPulse", "Skill_NatureBloom"
        };
        foreach (var s in legacyHeroSkills)
        {
            string path = $"{DataRoot}/Skills/{s}.asset";
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null)
            {
                AssetDatabase.DeleteAsset(path);
            }
        }
    }

    private static T SeedState<T>(string fileName, string id, string displayName, bool isDebuff, int maxStacks, System.Action<T> extra = null)
        where T : StateEffectSO
    {
        return CreateOrUpdateAsset<T>($"{DataRoot}/States/{fileName}.asset", so =>
        {
            extra?.Invoke(so);
            var serialized = new SerializedObject(so);
            SetString(serialized, "stateId", id);
            SetString(serialized, "stateName", displayName);
            SetBool(serialized, "isDebuff", isDebuff);
            SetInt(serialized, "maxStacks", maxStacks);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    private static DamageImpactSO CreateDamageImpact(string fileName, float mult, DamageType dmgType, ElementalType elem, bool canCrit = true)
    {
        return CreateOrUpdateAsset<DamageImpactSO>($"{DataRoot}/Skills/Impacts/{fileName}.asset", i =>
        {
            i.Configure(mult, dmgType, elem, canCrit);
        });
    }

    private static ApplyStateImpactSO CreateApplyStateImpact(string fileName, StateEffectSO state, float dur, float pot, float chance, bool toCaster)
    {
        return CreateOrUpdateAsset<ApplyStateImpactSO>($"{DataRoot}/Skills/Impacts/{fileName}.asset", i =>
        {
            i.Configure(state, dur, pot, chance, toCaster);
        });
    }

    private static VisualAudioBindingSO CreateVAB(
        string fileName,
        string animTrigger,
        string pixelFxId,
        string projectileVfxId,
        string impactVfxId,
        ElementalType elem,
        Color tint,
        float hitStop)
    {
        return CreateOrUpdateAsset<VisualAudioBindingSO>($"{DataRoot}/Visuals/{fileName}.asset", v =>
        {
            var so = new SerializedObject(v);
            SetString(so, "animationTrigger", animTrigger);
            SetString(so, "pixelFxId", pixelFxId);
            SetString(so, "projectileVfxId", projectileVfxId);
            SetString(so, "impactVfxId", impactVfxId);
            SetEnum(so, "element", (int)elem);
            SetColor(so, "tintColor", tint);
            SetFloat(so, "hitStopDuration", hitStop);
            SetFloat(so, "castShowcaseScale", 0.95f);
            SetFloat(so, "castShowcaseHoldDuration", 0.65f);

            // Bind direct drag-and-drop PixelFX prefabs so zero string lookup mistakes can happen!
            string deliveryPrefabName = "VFX_SwordSlash";
            string lowerFx = (pixelFxId ?? "").ToLowerInvariant();
            if (lowerFx.Contains("electric") || elem == ElementalType.Lightning) deliveryPrefabName = "VFX_Electric";
            else if (lowerFx.Contains("fire") || lowerFx.Contains("blood") || elem == ElementalType.Fire) deliveryPrefabName = "VFX_Fire";
            else if (lowerFx.Contains("earth") || elem == ElementalType.Earth) deliveryPrefabName = "VFX_Earth";
            else if (lowerFx.Contains("water") || elem == ElementalType.Water) deliveryPrefabName = "VFX_Water";
            else if (lowerFx.Contains("leaf") || elem == ElementalType.Nature) deliveryPrefabName = "VFX_Leaf";

            var deliveryPrefab = AssetDatabase.LoadAssetAtPath<EndlessBattle.Visuals.VfxPlaybackInstance>($"Assets/Prefabs/VFX/{deliveryPrefabName}.prefab");
            var impactPrefab = AssetDatabase.LoadAssetAtPath<EndlessBattle.Visuals.VfxPlaybackInstance>("Assets/Prefabs/VFX/VFX_HitSpark.prefab");
            var dp = so.FindProperty("deliveryVfxPrefab");
            if (dp != null) dp.objectReferenceValue = deliveryPrefab;
            var ip = so.FindProperty("impactVfxPrefab");
            if (ip != null) ip.objectReferenceValue = impactPrefab;

            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    private static SkillDefinitionSO CreateSkill(
        string fileName,
        string skillId,
        string skillName,
        string description,
        EquipmentCategory category,
        int weight,
        float castDur,
        float cdDur,
        int hitCount,
        TargetFilterSO filter,
        DeliveryMethodSO delivery,
        List<ImpactActionSO> impacts,
        VisualAudioBindingSO vab,
        string iconPath)
    {
        return CreateOrUpdateAsset<SkillDefinitionSO>($"{DataRoot}/Skills/{fileName}.asset", sk =>
        {
            sk.SetRuntimeValues(skillId, skillName, castDur, cdDur, filter, delivery, impacts, hitCount);
            var so = new SerializedObject(sk);
            SetString(so, "description", description);
            SetEnum(so, "category", (int)category);
            SetInt(so, "weight", weight);
            SetObject(so, "visualAudio", vab);
            if (!string.IsNullOrEmpty(iconPath))
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
                if (sprite != null) SetObject(so, "icon", sprite);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    private static EquipmentDataSO CreateEquipment(
        string fileName,
        string id,
        string eqName,
        string description,
        EquipmentCategory cat,
        ElementalType elem,
        int weight,
        int reqLevel,
        PrimaryStatDefinition primStat,
        SkillDefinitionSO skill,
        SubStatRollTableSO rollTable,
        string iconPath)
    {
        return CreateOrUpdateAsset<EquipmentDataSO>($"{DataRoot}/Equipment/{fileName}.asset", eq =>
        {
            eq.SetRuntimeValues(id, eqName, cat, elem, weight, primStat, skill, rollTable);
            var so = new SerializedObject(eq);
            SetString(so, "description", description);
            SetInt(so, "requiredLevel", reqLevel);
            if (!string.IsNullOrEmpty(iconPath))
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
                if (sprite != null) SetObject(so, "icon", sprite);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    private static MonsterDataSO CreateMonster(
        string fileName,
        string id,
        string monsterName,
        float hp,
        float pAtk,
        float mAtk,
        float pDef,
        float mDef,
        ElementalType elem,
        ElementalType weakness,
        BodySize size,
        SlotTier tier,
        bool isBoss,
        int expReward,
        int goldReward,
        SkillDefinitionSO[] monsterSkills,
        string spritePath)
    {
        return CreateOrUpdateAsset<MonsterDataSO>($"{DataRoot}/Monsters/{fileName}.asset", m =>
        {
            m.SetRuntimeValues(id, monsterName, hp, pAtk, mAtk, pDef, mDef, elem, size, tier, isBoss);
            if (monsterSkills != null)
            {
                foreach (var sk in monsterSkills)
                {
                    m.AddSkill(sk);
                }
            }
            var so = new SerializedObject(m);
            SetEnum(so, "weaknessElementalType", (int)weakness);
            SetInt(so, "expReward", expReward);
            SetInt(so, "goldReward", goldReward);
            if (!string.IsNullOrEmpty(spritePath))
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                if (sprite != null) SetObject(so, "sprite", sprite);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    private static MonsterSpawnEntry Entry(MonsterDataSO monster, int slotIndex, float delay = 0f)
    {
        return new MonsterSpawnEntry(monster, slotIndex, delay);
    }

    private static SubWaveData Sub(int index, params MonsterSpawnEntry[] entries)
    {
        return new SubWaveData(index, new List<MonsterSpawnEntry>(entries), null, 4.0f, 3.5f);
    }

    private static WaveDataSO CreateWave(int waveIndex, List<SubWaveData> subWaves)
    {
        string name = waveIndex == 10 ? "Wave_10_Boss" : $"Wave_{waveIndex:00}";
        return CreateOrUpdateAsset<WaveDataSO>($"{DataRoot}/Progression/{name}.asset", w =>
        {
            w.SetSubWaves(waveIndex, subWaves);
        });
    }

    private static TalentNodeSO CreateTalent(string fileName, string id, string talentName, string description, StatType stat, float valPerLvl, int maxLvl, int cost, string iconPath)
    {
        return CreateOrUpdateAsset<TalentNodeSO>($"{DataRoot}/Talents/{fileName}.asset", t =>
        {
            t.Configure(id, talentName, stat, valPerLvl, maxLvl, cost);
            var so = new SerializedObject(t);
            SetString(so, "description", description);
            if (!string.IsNullOrEmpty(iconPath))
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
                if (sprite != null) SetObject(so, "icon", sprite);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    public static T CreateOrUpdateAsset<T>(string assetPath, System.Action<T> configure) where T : ScriptableObject
    {
        EnsureDir(Path.GetDirectoryName(assetPath));
        var asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, assetPath);
        }
        configure?.Invoke(asset);
        EditorUtility.SetDirty(asset);
        return asset;
    }

    private static void EnsureDir(string dir)
    {
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    private static void SetString(SerializedObject so, string prop, string val)
    {
        var p = so.FindProperty(prop);
        if (p != null) p.stringValue = val;
    }

    private static void SetInt(SerializedObject so, string prop, int val)
    {
        var p = so.FindProperty(prop);
        if (p != null) p.intValue = val;
    }

    private static void SetFloat(SerializedObject so, string prop, float val)
    {
        var p = so.FindProperty(prop);
        if (p != null) p.floatValue = val;
    }

    private static void SetBool(SerializedObject so, string prop, bool val)
    {
        var p = so.FindProperty(prop);
        if (p != null) p.boolValue = val;
    }

    private static void SetEnum(SerializedObject so, string prop, int enumIdx)
    {
        var p = so.FindProperty(prop);
        if (p != null) p.enumValueIndex = enumIdx;
    }

    private static void SetColor(SerializedObject so, string prop, Color val)
    {
        var p = so.FindProperty(prop);
        if (p != null) p.colorValue = val;
    }

    private static void SetObject(SerializedObject so, string prop, Object val)
    {
        var p = so.FindProperty(prop);
        if (p != null) p.objectReferenceValue = val;
    }
}
#endif
