#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Audio;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Progression;
using EndlessBattle.Data.ScriptableObjects.Skills;
using EndlessBattle.Data.ScriptableObjects.Skills.Deliveries;
using EndlessBattle.Data.ScriptableObjects.Skills.Impacts;
using EndlessBattle.Data.ScriptableObjects.Skills.TargetFilters;
using EndlessBattle.Data.ScriptableObjects.States;
using EndlessBattle.Data.ScriptableObjects.Visuals;

public static class DataCatalogImporter
{
    public const string CatalogRoot = "Assets/Data/Catalog";
    public const string DataRoot = "Assets/Resources/GameData";

    #region JSON DTO Schemas

    [Serializable]
    public class CoreCatalogDto
    {
        public List<StateEntryDto> states = new List<StateEntryDto>();
        public List<FilterEntryDto> filters = new List<FilterEntryDto>();
        public List<DeliveryEntryDto> deliveries = new List<DeliveryEntryDto>();
        public List<ImpactEntryDto> impacts = new List<ImpactEntryDto>();
        public List<VabEntryDto> vabs = new List<VabEntryDto>();
        public List<TalentEntryDto> talents = new List<TalentEntryDto>();
    }

    [Serializable]
    public class StateEntryDto
    {
        public string assetName;
        public string kind; // Stun, Freeze, Dot, Shield, MeteorTrueDamageCharge
        public string stateId;
        public string stateName;
        public bool isDebuff;
        public int maxStacks = 1;
        public float tickValue;
        public float tickInterval = 1f;
        public string damageType = "Magic";
        public string element = "Fire";
        public int thresholdHits = 5;
        public float bonusTrueDamage = 25f;
    }

    [Serializable]
    public class FilterEntryDto
    {
        public string assetName;
        public string kind; // FrontmostEnemy, AllEnemies, RandomEnemies, Self, LowestHpAlly, TierRestricted
        public int targetCount = 1;
        public bool allowGround = true;
        public bool allowHigh = true;
        public bool allowSuperHigh = true;
        public string priorityMode = "HighestThenFarthest";
        public string slotSelectionMode = "FrontmostAndBehind";
    }

    [Serializable]
    public class DeliveryEntryDto
    {
        public string assetName;
        public string kind; // ProjectileFlight, RadialBlast, SkyStrikeSequential, SummonMinion, InstantAura, MeleeDash, Projectile, OverheadDrop
    }

    [Serializable]
    public class ImpactEntryDto
    {
        public string assetName;
        public string kind; // Damage, ApplyState
        public float multiplier = 1f;
        public string damageType = "Physical";
        public string element = "None";
        public string stateAsset;
        public float duration = 3f;
        public float magnitude = 10f;
        public float chance = 100f;
        public bool isPercentage;
        public int onlyOnHitIndex = -1;
        public bool primaryTargetOnly = false;
    }

    [Serializable]
    public class AdditionalVfxPhaseDto
    {
        public string vfxSetId = "";
        public string anchor = "FirstTargetFeet";
        public float delayNormalized = 0.5f;
        public float scaleMultiplier = 1.0f;
    }

    [Serializable]
    public class VabEntryDto
    {
        public string assetName;
        public string animTrigger = "Attack01";
        public string castVfxId = "";
        public string projectileVfxId = "";
        public string impactVfxId = "";
        public string element = "None";
        public string tintHex = "#FFFFFF";
        public float hitStop = 0.04f;
        public string deliveryVfxSetId = "";
        public List<AdditionalVfxPhaseDto> additionalPhases = new List<AdditionalVfxPhaseDto>();
        public string startAnchor = "DefaultByDelivery";
        public string endAnchor = "DefaultByDelivery";
        public float vfxScale = 1.55f;
    }

    [Serializable]
    public class TalentEntryDto
    {
        public string assetName;
        public string id;
        public string name;
        public string description;
        public string statType;
        public float valPerLevel = 1f;
        public int maxLevel = 10;
        public int cost = 1;
        public string iconPath;
    }

    [Serializable]
    public class BackgroundPackDto
    {
        public string assetName;
        public string themeId;
        public string themeName;
        public string description;
        public string spriteFolder;
        public float spritePpu = 32f;
        public string previewSprite;
        public string cameraColorHex = "#0D0F1C";
        public string floorColorHex = "#0D1112";
        public int floorFillSortingOrder = 0;
        public string bgmPath = "";
        public float bgmVolume = 1f;
        public string ambientPath = "";
        public float ambientVolume = 1f;
        public bool isVerified;
        public bool isDefaultTheme;
        public bool createdWithPixelcore;
        public string customBehaviorType = "";
        public List<BgLayerDto> layers = new List<BgLayerDto>();
        public List<LivingPropDto> livingProps = new List<LivingPropDto>();
    }

    [Serializable]
    public class BgLayerDto
    {
        public string fileName;
        public int sortingOrder = -100;
        public float speedFactor = 0.2f;
        public float baseAlpha = 1f;
        public float yOffset = 0f;
        public float ambientDriftSpeed = 0f;
        public float swayAmplitude = 0f;
        public float swayFrequency = 1.6f;
    }

    [Serializable]
    public class LivingPropDto
    {
        public string propName;
        public string motionType = "GlideAndFlap"; // Spin, GlideAndFlap, BobAndPulse, Swing, Flicker, DriftAndFade
        public List<string> frames = new List<string>();
        public int sortingOrder = -85;
        public float[] localPos = new float[] { 0f, 0f };
        public float scale = 0.92f;
        public float[] moveSpeed = new float[] { 0.5f, 0f };
        public float spinSpeed = 0f;
        public float bobAmplitude = 0.12f;
        public float bobFrequency = 2f;
        public float frameInterval = 0.24f;
        public float parallaxSpeedFactor = 0.18f;
        public float wrapHalfWidth = 6.5f;
        public bool flipXWithDirection = true;
        public float swingAngle = 15f;
        public float[] swingPivotOffset = new float[] { 0f, 0f };
        public float minAlpha = 0.45f;
    }

    [Serializable]
    public class SkillInlineDto
    {
        public string assetName;
        public string skillId;
        public string skillName;
        public string description;
        public string category = "Melee";
        public int weight = 1;
        public float castDuration = 0.6f;
        public float cooldown = 2f;
        public float cooldownDuration = 0f;
        public int hitCount = 1;
        public string filterAsset;
        public string targetFilterAsset;
        public string deliveryAsset;
        public List<string> impactAssets = new List<string>();
        public List<ImpactEntryDto> impacts = new List<ImpactEntryDto>();
        public string vabAsset;
        public string visualAudioAsset;
        public string iconPath;
    }

    [Serializable]
    public class EquipmentPackDto
    {
        public string assetName;
        public string equipmentId;
        public string equipmentName;
        public string description;
        public string category = "Melee";
        public string element = "None";
        public int weight = 1;
        public int requiredLevel = 1;
        public string primaryStatType = "PhysicalAttack";
        public float primaryBase = 15f;
        public float primaryPerLevel = 3f;
        public string iconPath;
        public string customBehaviorType = "";
        public List<ImpactEntryDto> inlineImpacts = new List<ImpactEntryDto>();
        public SkillInlineDto inlineSkill;
        public SkillInlineDto skill;
    }

    [Serializable]
    public class MonsterPackDto
    {
        public string assetName;
        public string monsterId;
        public string monsterName;
        public float hp = 150f;
        public float pAtk = 20f;
        public float mAtk = 5f;
        public float pDef = 10f;
        public float mDef = 10f;
        public string element = "None";
        public string weakness = "None";
        public string bodySize = "Size1x1";
        public string preferredTier = "Ground";
        public bool isBoss;
        public int expReward = 30;
        public int goldReward = 12;
        public string spritePath;
        public string visualPrefabPath;
        public float visualScaleMultiplier = 1f;
        public string role = "Normal";
        public int maxWeightCapacity = 2;
        public int maxEquipmentSlots = 3;
        public float enemyCooldownMultiplier = 1.45f;
        public float equipmentDropChance = 0.25f;
        public string customBehaviorType = "";
        public List<string> skillAssets = new List<string>();
        public List<SkillInlineDto> inlineSkills = new List<SkillInlineDto>();
    }

    [Serializable]
    public class RoundPackDto
    {
        public string assetName;
        public string roundMode = "MainEndless";
        public string roundId = "";
        public string roundDisplayName = "";
        public string dungeonTitle = "";
        public string description = "";
        public string dungeonDescription = "";
        public int recommendedHeroLevel = 0;
        public int roundIndex = 1;
        public int dungeonBaseLevel = 30;
        public int normalMonsterMaxWeightOverride = 0;
        public string bossAsset;
        public string backgroundAsset;
        public List<string> equipmentPoolAssets = new List<string>();
        public List<WaveDto> waves = new List<WaveDto>();
    }

    [Serializable]
    public class WaveDto
    {
        public string assetName;
        public int waveIndex = 1;
        public int levelOverride = 0;
        public List<SubWaveDto> subWaves = new List<SubWaveDto>();
    }

    [Serializable]
    public class SubWaveDto
    {
        public int index = 1;
        public List<SpawnEntryDto> entries = new List<SpawnEntryDto>();
    }

    [Serializable]
    public class SpawnEntryDto
    {
        public string monsterAsset;
        public int slotIndex;
        public float delay;
        public int levelOverride = 0;
    }

    #endregion

    [MenuItem("EndlessBattle/Import Data Catalog")]
    public static void ImportAll()
    {
        if (!Directory.Exists(CatalogRoot))
        {
            Debug.LogWarning($"[DataCatalogImporter] Catalog directory not found: {CatalogRoot}");
            return;
        }

        EnsureDir(DataRoot);
        var rollTable = CreateOrUpdateAsset<SubStatRollTableSO>($"{DataRoot}/SubStatRollTable.asset", null);
        CreateOrUpdateAsset<MonsterStatCurveSO>($"{DataRoot}/MonsterStatCurve.asset", null);
        CreateOrUpdateAsset<StateComboRegistrySO>($"{DataRoot}/StateComboRegistry.asset", null);

        // 1. Core shared definitions
        string corePath = $"{CatalogRoot}/Core/core.json";
        if (File.Exists(corePath))
        {
            var core = JsonConvert.DeserializeObject<CoreCatalogDto>(File.ReadAllText(corePath));
            ImportCore(core);
        }

        // 2. Backgrounds
        ImportPacks<BackgroundPackDto>("Backgrounds", ImportBackgroundPack);

        // 2b. Audio Mix & Catalog (Data-Driven)
        ImportAudioAssets();

        // 3. Equipment
        ImportPacks<EquipmentPackDto>("Equipment", dto => ImportEquipmentPack(dto, rollTable));

        // 4. Monsters
        ImportPacks<MonsterPackDto>("Monsters", ImportMonsterPack);

        // 5. Rounds
        ImportPacks<RoundPackDto>("Rounds", ImportRoundPack);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[DataCatalogImporter] Successfully imported all JSON Catalog Packs into ScriptableObjects.");
    }

    private static void ImportPacks<T>(string category, Action<T> handler)
    {
        string dir = $"{CatalogRoot}/{category}";
        if (!Directory.Exists(dir)) return;

        var files = Directory.GetFiles(dir, "data.json", SearchOption.AllDirectories);
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            var dto = JsonConvert.DeserializeObject<T>(File.ReadAllText(file));
            if (dto != null) handler(dto);
        }
    }

    private static void ImportCore(CoreCatalogDto core)
    {
        if (core == null) return;

        // Ensure centralized StatusRuleConfigSO exists in Resources/GameData/StatusRuleConfig.asset
        CreateOrUpdateAsset<StatusRuleConfigSO>($"{DataRoot}/StatusRuleConfig.asset", cfg =>
        {
            cfg.BurnHitCount = 5;
            cfg.BurnDuration = 1.0f;
            cfg.BurnDamagePercentPerHit = 0.05f;
            cfg.PoisonHitCount = 5;
            cfg.PoisonDuration = 3.0f;
            cfg.PoisonDamagePercentPerHit = 0.10f;
            cfg.StunExtraCooldownSeconds = 2.0f;
            cfg.DefaultWeaponLockDuration = 10.0f;
        });

        foreach (var s in core.states)
        {
            switch (s.kind)
            {
                case "Stun": SeedState<StunStateSO>(s); break;
                case "Freeze": SeedState<FreezeStateSO>(s); break;
                case "Dot":
                    SeedState<DotStateSO>(s, so => so.Configure(s.tickValue, s.tickInterval, ParseEnum<DamageType>(s.damageType), ParseEnum<ElementalType>(s.element)));
                    break;
                case "Shield": SeedState<ShieldStateSO>(s); break;
                case "MeteorTrueDamageCharge":
                    SeedState<TrueDamageChargeStateSO>(s, so => so.Configure(s.thresholdHits, s.bonusTrueDamage));
                    break;
            }
        }

        foreach (var f in core.filters)
        {
            switch (f.kind)
            {
                case "FrontmostEnemy": CreateOrUpdateAsset<FrontmostEnemyFilterSO>($"{DataRoot}/Skills/Filters/{f.assetName}.asset", null); break;
                case "AllEnemies": CreateOrUpdateAsset<AllEnemiesFilterSO>($"{DataRoot}/Skills/Filters/{f.assetName}.asset", null); break;
                case "RandomEnemies": CreateOrUpdateAsset<RandomEnemiesFilterSO>($"{DataRoot}/Skills/Filters/{f.assetName}.asset", so => so.SetTargetCount(f.targetCount)); break;
                case "Self": CreateOrUpdateAsset<SelfFilterSO>($"{DataRoot}/Skills/Filters/{f.assetName}.asset", null); break;
                case "LowestHpAlly": CreateOrUpdateAsset<LowestHpAllyFilterSO>($"{DataRoot}/Skills/Filters/{f.assetName}.asset", null); break;
                case "TierRestricted": CreateOrUpdateAsset<TierRestrictedFilterSO>($"{DataRoot}/Skills/Filters/{f.assetName}.asset", so => so.Configure(f.allowGround, f.allowHigh, f.allowSuperHigh)); break;
                case "PriorityTarget": CreateOrUpdateAsset<PriorityTargetFilterSO>($"{DataRoot}/Skills/Filters/{f.assetName}.asset", so => so.Configure(ParseEnum<TargetPriorityMode>(f.priorityMode))); break;
                case "SlotRule": CreateOrUpdateAsset<SlotRuleFilterSO>($"{DataRoot}/Skills/Filters/{f.assetName}.asset", so => so.Configure(new List<SlotTier> { SlotTier.Ground }, EmptyTierBehavior.WaitInQueue, ParseEnum<SlotSelectionMode>(f.slotSelectionMode))); break;
            }
        }

        foreach (var d in core.deliveries)
        {
            string path = $"{DataRoot}/Skills/Deliveries/{d.assetName}.asset";
            switch (d.kind)
            {
                case "ProjectileFlight": CreateOrUpdateAsset<ProjectileFlightDeliverySO>(path, null); break;
                case "RadialBlast": CreateOrUpdateAsset<RadialBlastDeliverySO>(path, null); break;
                case "SkyStrikeSequential": CreateOrUpdateAsset<SkyStrikeSequentialDeliverySO>(path, null); break;
                case "SummonMinion": CreateOrUpdateAsset<SummonMinionDeliverySO>(path, null); break;
                case "InstantAura": CreateOrUpdateAsset<InstantAuraDeliverySO>(path, null); break;
                case "MeleeDash": CreateOrUpdateAsset<MeleeDashDeliverySO>(path, null); break;
                case "Projectile": CreateOrUpdateAsset<ProjectileDeliverySO>(path, null); break;
                case "OverheadDrop": CreateOrUpdateAsset<OverheadDropDeliverySO>(path, null); break;
            }
        }

        foreach (var imp in core.impacts) ImportImpact(imp);

        foreach (var v in core.vabs)
        {
            var elem = ParseEnum<ElementalType>(v.element);
            CreateOrUpdateAsset<VisualAudioBindingSO>($"{DataRoot}/Visuals/{v.assetName}.asset", vab =>
            {
                var so = new SerializedObject(vab);
                SetString(so, "animationTrigger", v.animTrigger);
                SetString(so, "castVfxId", v.castVfxId);
                SetString(so, "projectileVfxId", v.projectileVfxId);
                SetString(so, "impactVfxId", v.impactVfxId);
                SetEnum(so, "element", (int)elem);
                SetColor(so, "tintColor", ParseColor(v.tintHex, Color.white));
                SetFloat(so, "hitStopDuration", v.hitStop);
                SetEnum(so, "startAnchor", (int)ParseEnum<VfxAnchor>(v.startAnchor));
                SetEnum(so, "endAnchor", (int)ParseEnum<VfxAnchor>(v.endAnchor));
                SetFloat(so, "vfxScale", v.vfxScale > 0.05f ? v.vfxScale : 1.55f);
                SetFloat(so, "castShowcaseScale", 0.95f);
                SetFloat(so, "castShowcaseHoldDuration", 0.65f);

                var setProp = so.FindProperty("deliveryVfxSet");
                if (setProp != null)
                {
                    setProp.objectReferenceValue = !string.IsNullOrEmpty(v.deliveryVfxSetId)
                        ? AssetDatabase.LoadAssetAtPath<ElementalVfxSetSO>($"{DataRoot}/VFXSets/VfxSet_{v.deliveryVfxSetId}.asset")
                        : null;
                }
                var phasesProp = so.FindProperty("additionalHitPhases");
                if (phasesProp != null)
                {
                    phasesProp.ClearArray();
                    if (v.additionalPhases != null)
                    {
                        for (int p = 0; p < v.additionalPhases.Count; p++)
                        {
                            var ph = v.additionalPhases[p];
                            if (ph == null || string.IsNullOrEmpty(ph.vfxSetId)) continue;
                            int idx = phasesProp.arraySize;
                            phasesProp.InsertArrayElementAtIndex(idx);
                            var el = phasesProp.GetArrayElementAtIndex(idx);
                            el.FindPropertyRelative("vfxSet").objectReferenceValue =
                                AssetDatabase.LoadAssetAtPath<ElementalVfxSetSO>($"{DataRoot}/VFXSets/VfxSet_{ph.vfxSetId}.asset");
                            el.FindPropertyRelative("anchor").enumValueIndex = (int)ParseEnum<VfxAnchor>(ph.anchor);
                            el.FindPropertyRelative("delayNormalized").floatValue = ph.delayNormalized;
                            el.FindPropertyRelative("scaleMultiplier").floatValue = ph.scaleMultiplier > 0.05f ? ph.scaleMultiplier : 1f;
                        }
                    }
                }

                string deliveryPrefabName = "VFX_SwordSlash";
                if (elem == ElementalType.Lightning) deliveryPrefabName = "VFX_Electric";
                else if (elem == ElementalType.Fire) deliveryPrefabName = "VFX_Fire";
                else if (elem == ElementalType.Earth) deliveryPrefabName = "VFX_Earth";
                else if (elem == ElementalType.Water) deliveryPrefabName = "VFX_Water";
                else if (elem == ElementalType.Nature) deliveryPrefabName = "VFX_Leaf";

                SetObject(so, "deliveryVfxPrefab", AssetDatabase.LoadAssetAtPath<EndlessBattle.Visuals.VfxPlaybackInstance>($"Assets/Prefabs/VFX/{deliveryPrefabName}.prefab"));
                SetObject(so, "impactVfxPrefab", AssetDatabase.LoadAssetAtPath<EndlessBattle.Visuals.VfxPlaybackInstance>("Assets/Prefabs/VFX/VFX_HitSpark.prefab"));
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        foreach (var t in core.talents)
        {
            CreateOrUpdateAsset<TalentNodeSO>($"{DataRoot}/Talents/{t.assetName}.asset", node =>
            {
                node.Configure(t.id, t.name, ParseEnum<StatType>(t.statType), t.valPerLevel, t.maxLevel, t.cost);
                var so = new SerializedObject(node);
                SetString(so, "description", t.description);
                if (!string.IsNullOrEmpty(t.iconPath))
                {
                    var sp = AssetDatabase.LoadAssetAtPath<Sprite>(t.iconPath);
                    if (sp != null) SetObject(so, "icon", sp);
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }
    }

    private static ImpactActionSO ImportImpact(ImpactEntryDto imp)
    {
        if (imp.kind == "ApplyState")
        {
            var state = AssetDatabase.LoadAssetAtPath<StateEffectSO>($"{DataRoot}/States/{imp.stateAsset}.asset");
            return CreateOrUpdateAsset<ApplyStateImpactSO>($"{DataRoot}/Skills/Impacts/{imp.assetName}.asset", i =>
            {
                i.Configure(state, imp.duration, imp.magnitude, imp.chance, imp.isPercentage);
            });
        }
        if (imp.kind == "IndependentDot")
        {
            return CreateOrUpdateAsset<ApplyIndependentDotImpactSO>($"{DataRoot}/Skills/Impacts/{imp.assetName}.asset", i =>
            {
                i.Configure(string.IsNullOrEmpty(imp.stateAsset) ? "Burn" : imp.stateAsset, imp.onlyOnHitIndex > 0 ? imp.onlyOnHitIndex : 0, imp.duration, imp.magnitude);
            });
        }
        if (imp.kind == "LockRandomWeapon")
        {
            return CreateOrUpdateAsset<LockRandomWeaponImpactSO>($"{DataRoot}/Skills/Impacts/{imp.assetName}.asset", i =>
            {
                i.Configure(imp.duration);
            });
        }
        if (imp.kind == "SummonMinion")
        {
            var minion = AssetDatabase.LoadAssetAtPath<MonsterDataSO>($"{DataRoot}/Monsters/{imp.stateAsset}.asset");
            return CreateOrUpdateAsset<SummonMinionImpactSO>($"{DataRoot}/Skills/Impacts/{imp.assetName}.asset", i =>
            {
                i.Configure(minion, PlayerSlotType.P_Front, -1, 1, true);
            });
        }

        return CreateOrUpdateAsset<DamageImpactSO>($"{DataRoot}/Skills/Impacts/{imp.assetName}.asset", i =>
        {
            i.Configure(imp.multiplier, ParseEnum<DamageType>(imp.damageType), ParseEnum<ElementalType>(imp.element), true, imp.onlyOnHitIndex, imp.primaryTargetOnly);
        });
    }

    private static void ImportBackgroundPack(BackgroundPackDto dto)
    {
        if (!string.IsNullOrEmpty(dto.spriteFolder))
        {
            EnsurePixelSpriteImports(dto.spriteFolder, dto.spritePpu > 0.1f ? dto.spritePpu : 32f);
        }

        var entries = new List<BackgroundLayerEntry>();
        foreach (var l in dto.layers)
        {
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{dto.spriteFolder}/{l.fileName}");
            entries.Add(new BackgroundLayerEntry
            {
                LayerName = Path.GetFileNameWithoutExtension(l.fileName),
                Sprite = sp,
                SortingOrder = l.sortingOrder,
                SpeedFactor = l.speedFactor,
                BaseAlpha = l.baseAlpha,
                YOffset = l.yOffset,
                AmbientDriftSpeed = l.ambientDriftSpeed,
                SwayAmplitude = l.swayAmplitude,
                SwayFrequency = l.swayFrequency
            });
        }

        var props = new List<LivingPropConfig>();
        foreach (var p in dto.livingProps)
        {
            var frameSprites = new List<Sprite>();
            foreach (var f in p.frames)
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>($"{dto.spriteFolder}/{f}");
                if (sp != null) frameSprites.Add(sp);
            }
            props.Add(new LivingPropConfig
            {
                PropName = p.propName,
                MotionType = ParseEnum<LivingPropMotionType>(p.motionType),
                Frames = frameSprites,
                SortingOrder = p.sortingOrder,
                LocalPosition = p.localPos != null && p.localPos.Length >= 2 ? new Vector2(p.localPos[0], p.localPos[1]) : Vector2.zero,
                Scale = p.scale,
                MoveSpeed = p.moveSpeed != null && p.moveSpeed.Length >= 2 ? new Vector2(p.moveSpeed[0], p.moveSpeed[1]) : Vector2.zero,
                SpinSpeed = p.spinSpeed,
                BobAmplitude = p.bobAmplitude,
                BobFrequency = p.bobFrequency,
                FrameInterval = p.frameInterval,
                ParallaxSpeedFactor = p.parallaxSpeedFactor,
                WrapHalfWidth = p.wrapHalfWidth,
                FlipXWithDirection = p.flipXWithDirection,
                SwingAngle = p.swingAngle,
                SwingPivotOffset = p.swingPivotOffset != null && p.swingPivotOffset.Length >= 2 ? new Vector2(p.swingPivotOffset[0], p.swingPivotOffset[1]) : Vector2.zero,
                MinAlpha = p.minAlpha
            });
        }

        Sprite preview = !string.IsNullOrEmpty(dto.previewSprite)
            ? AssetDatabase.LoadAssetAtPath<Sprite>($"{dto.spriteFolder}/{dto.previewSprite}")
            : null;
        AudioClip bgmClip = !string.IsNullOrEmpty(dto.bgmPath)
            ? AssetDatabase.LoadAssetAtPath<AudioClip>(dto.bgmPath)
            : null;
        AudioClip ambClip = !string.IsNullOrEmpty(dto.ambientPath)
            ? AssetDatabase.LoadAssetAtPath<AudioClip>(dto.ambientPath)
            : null;

        CreateOrUpdateAsset<BackgroundThemeSO>($"{DataRoot}/Backgrounds/{dto.assetName}.asset", bg =>
        {
            bg.Configure(
                dto.themeId,
                dto.themeName,
                dto.description,
                entries,
                ParseColor(dto.cameraColorHex, new Color(0.05f, 0.06f, 0.11f, 1f)),
                dto.isVerified,
                dto.createdWithPixelcore,
                preview,
                ParseColor(dto.floorColorHex, new Color(0.051f, 0.067f, 0.071f, 1f)),
                props,
                dto.customBehaviorType,
                dto.isDefaultTheme,
                dto.floorFillSortingOrder);
            bg.ConfigureAudio(bgmClip, dto.bgmVolume, ambClip, dto.ambientVolume);
        });
    }

    private static void ImportAudioAssets()
    {
        CreateOrUpdateAsset<AudioMixConfigSO>($"{DataRoot}/Audio/AudioMixConfig.asset", _ => { });

        var mainMenuBgm = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/bgm_main_menu.wav");
        var bossBgm = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/bgm_boss_battle.wav");

        var sfxMap = new (string id, string path, float vol)[]
        {
            ("hit",        "Assets/Audio/SFX/sfx_hit.wav",        1.0f),
            ("crit",       "Assets/Audio/SFX/sfx_crit.wav",       1.05f),
            ("swing",      "Assets/Audio/SFX/sfx_swing.wav",      0.85f),
            ("shield",     "Assets/Audio/SFX/sfx_shield.wav",     0.95f),
            ("death",      "Assets/Audio/SFX/sfx_death.wav",      1.0f),
            ("boss_intro", "Assets/Audio/SFX/sfx_boss_intro.wav", 1.1f),
            ("ui_click",   "Assets/Audio/SFX/sfx_ui_click.wav",   0.85f),
            ("ui_hover",   "Assets/Audio/SFX/sfx_ui_hover.wav",   0.55f),
            ("book_open",  "Assets/Audio/SFX/sfx_book_open.wav",  0.90f),
            ("page_flip",  "Assets/Audio/SFX/sfx_page_flip.wav",  0.80f),
            ("equip",      "Assets/Audio/SFX/sfx_equip.wav",      0.95f),
            ("level_up",   "Assets/Audio/SFX/sfx_level_up.wav",   1.0f),
            ("wave_clear", "Assets/Audio/SFX/sfx_wave_clear.wav", 0.95f),
            ("victory",    "Assets/Audio/SFX/sfx_victory.wav",    1.0f),
        };

        var sfxEntries = new List<SfxEntry>(sfxMap.Length);
        foreach (var item in sfxMap)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(item.path);
            sfxEntries.Add(new SfxEntry
            {
                id = item.id,
                clip = clip,
                volumeScale = item.vol,
                cooldownOverride = -1f,
                pitchJitterOverride = -1f
            });
        }

        var elemMap = new (ElementalType elem, string path, float vol)[]
        {
            (ElementalType.Fire,      "Assets/Audio/SFX/sfx_elem_fire.wav",      0.95f),
            (ElementalType.Water,     "Assets/Audio/SFX/sfx_elem_water.wav",     0.90f),
            (ElementalType.Lightning, "Assets/Audio/SFX/sfx_elem_lightning.wav", 0.95f),
            (ElementalType.Earth,     "Assets/Audio/SFX/sfx_elem_earth.wav",     1.00f),
            (ElementalType.Nature,    "Assets/Audio/SFX/sfx_elem_nature.wav",    0.90f),
        };

        var elemEntries = new List<ElementalSfxEntry>(elemMap.Length);
        foreach (var item in elemMap)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(item.path);
            elemEntries.Add(new ElementalSfxEntry
            {
                element = item.elem,
                clip = clip,
                volumeScale = item.vol
            });
        }

        CreateOrUpdateAsset<AudioCatalogSO>($"{DataRoot}/Audio/AudioCatalog.asset", cat =>
        {
            cat.Configure(mainMenuBgm, bossBgm, sfxEntries, elemEntries);
        });
    }

    private static void ImportEquipmentPack(EquipmentPackDto dto, SubStatRollTableSO rollTable)
    {
        if (dto.inlineImpacts != null)
        {
            foreach (var imp in dto.inlineImpacts) ImportImpact(imp);
        }

        var skDto = dto.inlineSkill ?? dto.skill;
        if (skDto != null)
        {
            if (string.IsNullOrEmpty(skDto.iconPath) && !string.IsNullOrEmpty(dto.iconPath))
            {
                skDto.iconPath = dto.iconPath;
            }
            if (skDto.impacts != null && skDto.impacts.Count > 0)
            {
                if (skDto.impactAssets == null) skDto.impactAssets = new List<string>();
                foreach (var imp in skDto.impacts)
                {
                    if (imp == null) continue;
                    ImportImpact(imp);
                    if (!string.IsNullOrEmpty(imp.assetName) && !skDto.impactAssets.Contains(imp.assetName))
                    {
                        skDto.impactAssets.Add(imp.assetName);
                    }
                }
            }
        }

        SkillDefinitionSO skill = skDto != null ? ImportSkill(skDto) : null;
        CreateOrUpdateAsset<EquipmentDataSO>($"{DataRoot}/Equipment/{dto.assetName}.asset", eq =>
        {
            eq.SetRuntimeValues(
                dto.equipmentId,
                dto.equipmentName,
                ParseEnum<EquipmentCategory>(dto.category),
                ParseEnum<ElementalType>(dto.element),
                dto.weight,
                new PrimaryStatDefinition(ParseEnum<StatType>(dto.primaryStatType), dto.primaryBase, dto.primaryPerLevel),
                skill,
                rollTable);

            var so = new SerializedObject(eq);
            SetString(so, "description", dto.description);
            SetInt(so, "requiredLevel", dto.requiredLevel);
            SetBool(so, "randomizeElementOnDrop", true);
            SetString(so, "customBehaviorType", dto.customBehaviorType ?? "");
            if (!string.IsNullOrEmpty(dto.iconPath))
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(dto.iconPath);
                if (sp != null) SetObject(so, "icon", sp);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    private static void ImportMonsterPack(MonsterPackDto dto)
    {
        var skills = new List<SkillDefinitionSO>();
        foreach (var skDto in dto.inlineSkills)
        {
            skills.Add(ImportSkill(skDto));
        }
        foreach (var skName in dto.skillAssets)
        {
            var sk = AssetDatabase.LoadAssetAtPath<SkillDefinitionSO>($"{DataRoot}/Skills/{skName}.asset");
            if (sk != null && !skills.Contains(sk)) skills.Add(sk);
        }

        CreateOrUpdateAsset<MonsterDataSO>($"{DataRoot}/Monsters/{dto.assetName}.asset", m =>
        {
            m.SetRuntimeValues(
                dto.monsterId,
                dto.monsterName,
                dto.hp,
                dto.pAtk,
                dto.mAtk,
                dto.pDef,
                dto.mDef,
                ParseEnum<ElementalType>(dto.element),
                ParseEnum<BodySize>(dto.bodySize),
                ParseEnum<SlotTier>(dto.preferredTier),
                dto.isBoss);

            foreach (var sk in skills) m.AddSkill(sk);

            m.ConfigureSharedPoolSettings(
                ParseEnum<MonsterRole>(dto.role),
                dto.maxWeightCapacity,
                dto.maxEquipmentSlots,
                dto.enemyCooldownMultiplier,
                dto.equipmentDropChance);

            var so = new SerializedObject(m);
            SetEnum(so, "weaknessElementalType", (int)ParseEnum<ElementalType>(dto.weakness));
            SetInt(so, "expReward", dto.expReward);
            SetInt(so, "goldReward", dto.goldReward);
            SetFloat(so, "visualScaleMultiplier", dto.visualScaleMultiplier);
            SetString(so, "customBehaviorType", dto.customBehaviorType ?? "");
            if (!string.IsNullOrEmpty(dto.spritePath))
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(dto.spritePath);
                if (sp != null) SetObject(so, "sprite", sp);
            }
            if (!string.IsNullOrEmpty(dto.visualPrefabPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(dto.visualPrefabPath);
                if (prefab != null) SetObject(so, "visualPrefab", prefab);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    private static void ImportRoundPack(RoundPackDto dto)
    {
        var waves = new List<WaveDataSO>();
        foreach (var wDto in dto.waves)
        {
            var subWaves = new List<SubWaveData>();
            foreach (var sw in wDto.subWaves)
            {
                var entries = new List<MonsterSpawnEntry>();
                foreach (var e in sw.entries)
                {
                    var mon = AssetDatabase.LoadAssetAtPath<MonsterDataSO>($"{DataRoot}/Monsters/{e.monsterAsset}.asset");
                    if (mon != null)
                    {
                        var entry = new MonsterSpawnEntry(mon, e.slotIndex, e.delay);
                        entry.LevelOverride = Mathf.Max(0, e.levelOverride);
                        entries.Add(entry);
                    }
                }
                subWaves.Add(new SubWaveData(sw.index, entries, null, 4.0f, 2.0f));
            }
            var waveSo = CreateOrUpdateAsset<WaveDataSO>($"{DataRoot}/Progression/{wDto.assetName}.asset", w =>
            {
                w.SetSubWaves(wDto.waveIndex, subWaves);
                var wSo = new SerializedObject(w);
                var lvlProp = wSo.FindProperty("levelOverride");
                if (lvlProp != null) lvlProp.intValue = Mathf.Max(0, wDto.levelOverride);
                wSo.ApplyModifiedPropertiesWithoutUndo();
            });
            waves.Add(waveSo);
        }

        var boss = !string.IsNullOrEmpty(dto.bossAsset)
            ? AssetDatabase.LoadAssetAtPath<MonsterDataSO>($"{DataRoot}/Monsters/{dto.bossAsset}.asset")
            : null;
        var bg = !string.IsNullOrEmpty(dto.backgroundAsset)
            ? AssetDatabase.LoadAssetAtPath<BackgroundThemeSO>($"{DataRoot}/Backgrounds/{dto.backgroundAsset}.asset")
            : null;

        var eqPool = new List<EquipmentDataSO>();
        foreach (var eqName in dto.equipmentPoolAssets)
        {
            var eq = AssetDatabase.LoadAssetAtPath<EquipmentDataSO>($"{DataRoot}/Equipment/{eqName}.asset");
            if (eq != null) eqPool.Add(eq);
        }

        CreateOrUpdateAsset<RoundDataSO>($"{DataRoot}/Progression/{dto.assetName}.asset", r =>
        {
            r.SetRuntimeValues(dto.roundIndex, waves, boss, eqPool, bg, null);
            var rSo = new SerializedObject(r);
            var modeProp = rSo.FindProperty("roundMode");
            if (modeProp != null && Enum.TryParse<RoundModeType>(dto.roundMode, true, out var parsedMode))
            {
                modeProp.enumValueIndex = (int)parsedMode;
            }
            if (!string.IsNullOrEmpty(dto.roundId)) rSo.FindProperty("roundId").stringValue = dto.roundId;
            string resolvedTitle = !string.IsNullOrEmpty(dto.dungeonTitle) ? dto.dungeonTitle : dto.roundDisplayName;
            string resolvedDesc = !string.IsNullOrEmpty(dto.dungeonDescription) ? dto.dungeonDescription : dto.description;
            if (!string.IsNullOrEmpty(resolvedTitle)) rSo.FindProperty("roundDisplayName").stringValue = resolvedTitle;
            if (!string.IsNullOrEmpty(resolvedDesc))
            {
                rSo.FindProperty("description").stringValue = resolvedDesc;
                var dgDescProp = rSo.FindProperty("dungeonDescription");
                if (dgDescProp != null) dgDescProp.stringValue = resolvedDesc;
            }
            var recLvlProp = rSo.FindProperty("recommendedHeroLevel");
            if (recLvlProp != null)
            {
                recLvlProp.intValue = dto.recommendedHeroLevel > 0
                    ? dto.recommendedHeroLevel
                    : Mathf.Max(1, dto.dungeonBaseLevel);
            }
            var dgLvl = rSo.FindProperty("dungeonBaseLevel");
            if (dgLvl != null) dgLvl.intValue = Mathf.Max(1, dto.dungeonBaseLevel);
            var wOvr = rSo.FindProperty("normalMonsterMaxWeightOverride");
            if (wOvr != null) wOvr.intValue = Mathf.Max(0, dto.normalMonsterMaxWeightOverride);
            rSo.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    private static SkillDefinitionSO ImportSkill(SkillInlineDto dto)
    {
        string filterName = !string.IsNullOrEmpty(dto.filterAsset) ? dto.filterAsset : dto.targetFilterAsset;
        string vabName = !string.IsNullOrEmpty(dto.vabAsset) ? dto.vabAsset : dto.visualAudioAsset;
        float resolvedCooldown = dto.cooldownDuration > 0f ? dto.cooldownDuration : dto.cooldown;

        var filter = !string.IsNullOrEmpty(filterName)
            ? AssetDatabase.LoadAssetAtPath<TargetFilterSO>($"{DataRoot}/Skills/Filters/{filterName}.asset")
            : null;
        var delivery = !string.IsNullOrEmpty(dto.deliveryAsset)
            ? AssetDatabase.LoadAssetAtPath<DeliveryMethodSO>($"{DataRoot}/Skills/Deliveries/{dto.deliveryAsset}.asset")
            : null;
        var vab = !string.IsNullOrEmpty(vabName)
            ? AssetDatabase.LoadAssetAtPath<VisualAudioBindingSO>($"{DataRoot}/Visuals/{vabName}.asset")
            : null;

        var impacts = new List<ImpactActionSO>();
        if (dto.impactAssets != null)
        {
            foreach (var impName in dto.impactAssets)
            {
                var imp = AssetDatabase.LoadAssetAtPath<ImpactActionSO>($"{DataRoot}/Skills/Impacts/{impName}.asset");
                if (imp != null) impacts.Add(imp);
            }
        }

        return CreateOrUpdateAsset<SkillDefinitionSO>($"{DataRoot}/Skills/{dto.assetName}.asset", sk =>
        {
            sk.SetRuntimeValues(dto.skillId, dto.skillName, dto.castDuration, resolvedCooldown, filter, delivery, impacts, dto.hitCount);
            var so = new SerializedObject(sk);
            SetString(so, "description", dto.description);
            SetEnum(so, "category", (int)ParseEnum<EquipmentCategory>(dto.category));
            SetInt(so, "weight", dto.weight);
            SetBool(so, "waitIfNoValidTargets", true);
            SetObject(so, "visualAudio", vab);
            if (!string.IsNullOrEmpty(dto.iconPath))
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(dto.iconPath);
                if (sp != null) SetObject(so, "icon", sp);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    private static T SeedState<T>(StateEntryDto s, Action<T> extra = null) where T : StateEffectSO
    {
        return CreateOrUpdateAsset<T>($"{DataRoot}/States/{s.assetName}.asset", st =>
        {
            var so = new SerializedObject(st);
            SetString(so, "stateId", s.stateId);
            SetString(so, "stateName", s.stateName);
            SetBool(so, "isDebuff", s.isDebuff);
            SetInt(so, "maxStacks", s.maxStacks);
            so.ApplyModifiedPropertiesWithoutUndo();
            extra?.Invoke(st);
        });
    }

    private static void EnsurePixelSpriteImports(string folderPath, float ppu)
    {
        if (!Directory.Exists(folderPath)) return;
        foreach (var file in Directory.GetFiles(folderPath, "*.png"))
        {
            string assetPath = file.Replace('\\', '/');
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
                importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            }
            if (importer == null) continue;

            // Preserve multi-sprite sheets and HeroAdventure 1U assets configured by HeroAdventure1UAssetImporter.
            if (assetPath.StartsWith("Assets/Sprites/Characters/HeroAdventure1U/", StringComparison.OrdinalIgnoreCase)
                || importer.spriteImportMode == SpriteImportMode.Multiple)
            {
                continue;
            }

            bool dirty = importer.textureType != TextureImporterType.Sprite
                      || importer.spriteImportMode != SpriteImportMode.Single
                      || Math.Abs(importer.spritePixelsPerUnit - ppu) > 0.01f
                      || importer.filterMode != FilterMode.Point
                      || importer.textureCompression != TextureImporterCompression.Uncompressed;
            if (dirty)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = ppu;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }
        }
    }

    private static T CreateOrUpdateAsset<T>(string assetPath, Action<T> configure) where T : ScriptableObject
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

    private static T ParseEnum<T>(string value) where T : struct
    {
        return Enum.TryParse<T>(value, true, out var parsed) ? parsed : default;
    }

    private static Color ParseColor(string hex, Color fallback)
    {
        if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var col)) return col;
        return fallback;
    }

    private static void EnsureDir(string dir)
    {
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
    }

    private static void SetString(SerializedObject so, string prop, string val) { var p = so.FindProperty(prop); if (p != null) p.stringValue = val; }
    private static void SetInt(SerializedObject so, string prop, int val) { var p = so.FindProperty(prop); if (p != null) p.intValue = val; }
    private static void SetFloat(SerializedObject so, string prop, float val) { var p = so.FindProperty(prop); if (p != null) p.floatValue = val; }
    private static void SetBool(SerializedObject so, string prop, bool val) { var p = so.FindProperty(prop); if (p != null) p.boolValue = val; }
    private static void SetEnum(SerializedObject so, string prop, int val) { var p = so.FindProperty(prop); if (p != null) p.enumValueIndex = val; }
    private static void SetColor(SerializedObject so, string prop, Color val) { var p = so.FindProperty(prop); if (p != null) p.colorValue = val; }
    private static void SetObject(SerializedObject so, string prop, UnityEngine.Object val) { var p = so.FindProperty(prop); if (p != null) p.objectReferenceValue = val; }
}

public class CatalogJsonPostprocessor : AssetPostprocessor
{
    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
    {
        foreach (var path in importedAssets)
        {
            string norm = path.Replace('\\', '/');
            if (norm.StartsWith(DataCatalogImporter.CatalogRoot, StringComparison.OrdinalIgnoreCase) &&
                norm.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            {
                EditorApplication.delayCall -= ImportDelayed;
                EditorApplication.delayCall += ImportDelayed;
                break;
            }
        }
    }

    private static void ImportDelayed()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            DataCatalogImporter.ImportAll();
        }
    }
}
#endif
