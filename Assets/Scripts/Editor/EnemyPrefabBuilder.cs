#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Visuals;

public static class EnemyPrefabBuilder
{
    private const string CATALOG_MONSTERS_DIR = "Assets/Data/Catalog/Monsters";
    private const string ENEMY_PREFAB_DIR = "Assets/Prefabs/Characters/Enemies";
    private const float TARGET_MOB_WORLD_HEIGHT = 2.5f;
    private const float TARGET_BOSS_WORLD_HEIGHT = 5.0f;

    [Serializable]
    private sealed class MonsterCatalogDto
    {
        public string monsterId;
        public string spritePath;
        public string visualPrefabPath;
        public bool isBoss;
        public string bodySize;
        public float visualScaleMultiplier = 1f;
        public PlayerPrefabBuilder.VisualProfileDto visualProfile;
    }

    private static readonly (string legacyPrefabName, string sourceMonsterId)[] LegacyDefaultAliases =
    {
        ("Enemy_Orc", "mon_goblin_raider"),
        ("Enemy_Demon", "mon_toxic_slime"),
        ("Boss_BloodMonster", "mon_orc_warlord"),
    };

    public static void BuildPrefab()
    {
        TagManagerHelper.EnsureTagExists("Enemy");

        if (!Directory.Exists(CATALOG_MONSTERS_DIR))
        {
            Debug.LogError($"[EnemyPrefabBuilder] Catalog directory not found: '{CATALOG_MONSTERS_DIR}'");
            return;
        }

        var entriesById = new Dictionary<string, MonsterCatalogDto>(StringComparer.OrdinalIgnoreCase);
        var dataFiles = Directory.GetFiles(CATALOG_MONSTERS_DIR, "data.json", SearchOption.AllDirectories)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        int builtCount = 0;
        for (int i = 0; i < dataFiles.Length; i++)
        {
            string json = File.ReadAllText(dataFiles[i]);
            var dto = JsonConvert.DeserializeObject<MonsterCatalogDto>(json);
            if (dto == null || string.IsNullOrEmpty(dto.spritePath) || string.IsNullOrEmpty(dto.visualPrefabPath))
            {
                Debug.LogWarning($"[EnemyPrefabBuilder] Skipping incomplete monster catalog entry: '{dataFiles[i]}'");
                continue;
            }

            if (!string.IsNullOrEmpty(dto.monsterId))
            {
                entriesById[dto.monsterId] = dto;
            }

            BuildEnemyFromCatalog(dto, dto.visualPrefabPath);
            builtCount++;
        }

        // Preserve legacy default prefab aliases using the same catalog-driven builder helper.
        int aliasCount = 0;
        for (int i = 0; i < LegacyDefaultAliases.Length; i++)
        {
            var (legacyName, sourceId) = LegacyDefaultAliases[i];
            if (entriesById.TryGetValue(sourceId, out var sourceDto))
            {
                string aliasPath = $"{ENEMY_PREFAB_DIR}/{legacyName}.prefab";
                BuildEnemyFromCatalog(sourceDto, aliasPath);
                aliasCount++;
            }
            else
            {
                Debug.LogWarning($"[EnemyPrefabBuilder] Legacy alias '{legacyName}' could not find source monsterId '{sourceId}'.");
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[EnemyPrefabBuilder] Built {builtCount} catalog Enemy/Boss prefabs + {aliasCount} legacy alias prefabs from '{CATALOG_MONSTERS_DIR}'.");
    }

    private static void BuildEnemyFromCatalog(MonsterCatalogDto dto, string prefabPath)
    {
        string normalizedPrefabPath = prefabPath.Replace('\\', '/');
        string prefabName = Path.GetFileNameWithoutExtension(normalizedPrefabPath);
        string spritePath = dto.spritePath.Replace('\\', '/');
        string spriteDir = Path.GetDirectoryName(spritePath)?.Replace('\\', '/') ?? string.Empty;

        string idlePath = File.Exists(spritePath) ? spritePath : FindBestClipSheet(spriteDir, "Idle");
        string walkPath = FindBestClipSheet(spriteDir, "Walk");
        string attackPath = FindBestClipSheet(spriteDir, "Attack");
        string hurtPath = FindBestClipSheet(spriteDir, "Hurt");
        string deathPath = FindBestClipSheet(spriteDir, "Death");

        var idle = PlayerPrefabBuilder.LoadSprites(idlePath);
        var walk = !string.IsNullOrEmpty(walkPath) ? PlayerPrefabBuilder.LoadSprites(walkPath) : null;
        if (walk == null || walk.Length == 0)
        {
            walk = idle;
        }
        var attack = !string.IsNullOrEmpty(attackPath) ? PlayerPrefabBuilder.LoadSprites(attackPath) : null;
        var hurt = !string.IsNullOrEmpty(hurtPath) ? PlayerPrefabBuilder.LoadSprites(hurtPath) : null;
        var death = !string.IsNullOrEmpty(deathPath) ? PlayerPrefabBuilder.LoadSprites(deathPath) : null;

        if (idle == null || idle.Length == 0)
        {
            Debug.LogWarning($"[EnemyPrefabBuilder] Missing idle sprites for '{prefabName}' at '{idlePath}'. Run HeroAdventure1UAssetImporter.ImportAll() first.");
        }

        // Tier-1 JSON override priority: explicit visualProfile.targetWorldHeight, else default * visualScaleMultiplier
        float baseTargetHeight = dto.isBoss ? TARGET_BOSS_WORLD_HEIGHT : TARGET_MOB_WORLD_HEIGHT;
        float scaleMult = dto.visualScaleMultiplier > 0.01f ? dto.visualScaleMultiplier : 1f;
        float targetHeight = (dto.visualProfile != null && dto.visualProfile.targetWorldHeight > 0.01f)
            ? dto.visualProfile.targetWorldHeight
            : baseTargetHeight * scaleMult;
        float normalizedScale = PlayerPrefabBuilder.ComputeNormalizedScale(idle, targetHeight, 2.5f);

        PrefabBuilderUtility.CreateOrUpdatePrefab(normalizedPrefabPath, go =>
        {
            go.name = prefabName;
            go.tag = "Enemy";
            go.transform.localScale = Vector3.one * normalizedScale;

            var visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(go.transform, false);

            var sr = visualGo.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;
            sr.flipX = true;
            if (idle != null && idle.Length > 0)
            {
                sr.sprite = idle[0];
            }
            var whiteMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/CharacterSolidWhite.mat");
            if (whiteMat == null)
            {
                whiteMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/SpriteSolidWhite.mat");
            }
            if (whiteMat != null) sr.sharedMaterial = whiteMat;

            var col = go.AddComponent<BoxCollider2D>();
            go.AddComponent<CombatEntity>();

            var anchors = go.AddComponent<EntityVisualAnchors>();
            // Tier-2 automatic opaque pixel bounds measurement from PNG first
            PlayerPrefabBuilder.FitAnchorsAndColliderFromPng(anchors, sr, col, idlePath);

            // Tier-1 explicit JSON overrides when supplied in data.json visualProfile
            PlayerPrefabBuilder.ApplyVisualProfile(dto.visualProfile, anchors, col, sr.flipX);

            var anim = go.AddComponent<SpriteSheetAnimator>();
            var so = new SerializedObject(anim);
            PlayerPrefabBuilder.AssignProp(so, "targetRenderer", sr);
            PlayerPrefabBuilder.AssignProp(so, "flipX", true);
            PlayerPrefabBuilder.AssignSpriteArray(so, "idleFrames", idle);
            PlayerPrefabBuilder.AssignSpriteArray(so, "walkFrames", walk);
            PlayerPrefabBuilder.AssignSpriteArray(so, "attackFrames", attack);
            PlayerPrefabBuilder.AssignSpriteArray(so, "attackDefenseFrames", null);
            PlayerPrefabBuilder.AssignSpriteArray(so, "hurtFrames", hurt);
            PlayerPrefabBuilder.AssignSpriteArray(so, "deathFrames", death);
            so.ApplyModifiedPropertiesWithoutUndo();
        });
    }

    /// <summary>
    /// Auto-discovers the best animation sheet inside spriteDir matching the given action token
    /// (e.g. Idle, Walk, Attack, Hurt, Death), ignoring *_N.png normal maps and preferring
    /// _V2 &gt; _SF &gt; base suffixes.
    /// </summary>
    private static string FindBestClipSheet(string spriteDir, string clipToken)
    {
        if (string.IsNullOrEmpty(spriteDir) || !Directory.Exists(spriteDir)) return null;

        var candidates = Directory.GetFiles(spriteDir, "*.png", SearchOption.TopDirectoryOnly)
            .Select(p => p.Replace('\\', '/'))
            .Where(p =>
            {
                string fileName = Path.GetFileNameWithoutExtension(p);
                if (fileName.EndsWith("_N", StringComparison.OrdinalIgnoreCase)) return false;
                return fileName.IndexOf($"_{clipToken}", StringComparison.OrdinalIgnoreCase) >= 0;
            })
            .OrderByDescending(GetVariantPriority)
            .ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return candidates.Length > 0 ? candidates[0] : null;
    }

    private static int GetVariantPriority(string assetPath)
    {
        string fileName = Path.GetFileNameWithoutExtension(assetPath);
        if (fileName.EndsWith("_V2", StringComparison.OrdinalIgnoreCase)) return 3;
        if (fileName.EndsWith("_SF", StringComparison.OrdinalIgnoreCase)) return 2;
        return 1;
    }
}
#endif
