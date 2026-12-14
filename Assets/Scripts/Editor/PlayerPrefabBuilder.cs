#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Visuals;

public static class PlayerPrefabBuilder
{
    private const string PREFAB_PATH = "Assets/Prefabs/Characters/Player.prefab";
    private const string SPRITE_DIR = "Assets/Sprites/Characters/HeroAdventure1U/Heroes/Hero_Knight";
    private const string HERO_PROFILE_PATH = "Assets/Data/Catalog/Hero/hero_visual_profile.json";
    private const float TARGET_HERO_WORLD_HEIGHT = 2.6f;

    [Serializable]
    public sealed class AnchorOverrideDto
    {
        public bool hasOverride;
        public float centerX;
        public float feetY;
        public float centerY;
        public float headY;
    }

    [Serializable]
    public sealed class ColliderOverrideDto
    {
        public float[] offset;
        public float[] size;
    }

    [Serializable]
    public sealed class VisualProfileDto
    {
        public float targetWorldHeight;
        public AnchorOverrideDto anchorOverride;
        public ColliderOverrideDto colliderOverride;
    }

    public static void BuildPrefab()
    {
        TagManagerHelper.EnsureTagExists("Player");

        string idlePath = $"{SPRITE_DIR}/Soldier_Idle.png";
        var idle = LoadSprites(idlePath);
        var walk = LoadSprites($"{SPRITE_DIR}/Soldier_Walk.png");
        var attack = LoadSprites($"{SPRITE_DIR}/Soldier_Attack01.png");
        var attackDefense = LoadSprites($"{SPRITE_DIR}/Soldier_AttackDefense.png");
        var hurt = LoadSprites($"{SPRITE_DIR}/Soldier_Hurt.png");
        var death = LoadSprites($"{SPRITE_DIR}/Soldier_Death.png");

        VisualProfileDto heroProfile = File.Exists(HERO_PROFILE_PATH)
            ? JsonConvert.DeserializeObject<VisualProfileDto>(File.ReadAllText(HERO_PROFILE_PATH))
            : null;
        float targetHeight = (heroProfile != null && heroProfile.targetWorldHeight > 0.01f)
            ? heroProfile.targetWorldHeight
            : TARGET_HERO_WORLD_HEIGHT;
        float normalizedScale = ComputeNormalizedScale(idle, targetHeight, 2.6f);
        float loggedCenterX = 0f;

        PrefabBuilderUtility.CreateOrUpdatePrefab(PREFAB_PATH, go =>
        {
            go.name = "Player";
            go.tag = "Player";
            go.transform.localScale = Vector3.one * normalizedScale;

            var visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(go.transform, false);

            var sr = visualGo.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;
            sr.flipX = false;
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
            FitAnchorsAndColliderFromPng(anchors, sr, col, idlePath);
            ApplyVisualProfile(heroProfile, anchors, col, sr.flipX);
            loggedCenterX = anchors.LocalCenterX;

            var anim = go.AddComponent<SpriteSheetAnimator>();
            var so = new SerializedObject(anim);
            AssignProp(so, "targetRenderer", sr);
            AssignProp(so, "flipX", false);
            AssignSpriteArray(so, "idleFrames", idle);
            AssignSpriteArray(so, "walkFrames", walk);
            AssignSpriteArray(so, "attackFrames", attack);
            AssignSpriteArray(so, "attackDefenseFrames", attackDefense);
            AssignSpriteArray(so, "hurtFrames", hurt);
            AssignSpriteArray(so, "deathFrames", death);
            so.ApplyModifiedPropertiesWithoutUndo();
        });

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[PlayerPrefabBuilder] Built Player.prefab successfully (scale={normalizedScale:F2}, localCenterX={loggedCenterX:F4}).");
    }

    /// <summary>
    /// Reads raw PNG bytes directly (works even when TextureImporter.isReadable == false) to measure
    /// exact opaque pixel bounds inside sr.sprite.rect and populate EntityVisualAnchors + BoxCollider2D.
    /// Falls back cleanly to EntityVisualAnchors.AutoFitFromSpriteRenderer if the PNG cannot be read.
    /// </summary>
    internal static void FitAnchorsAndColliderFromPng(
        EntityVisualAnchors anchors,
        SpriteRenderer sr,
        BoxCollider2D col,
        string pngAssetPath)
    {
        if (anchors == null || sr == null || sr.sprite == null) return;

        if (!string.IsNullOrEmpty(pngAssetPath) && File.Exists(pngAssetPath))
        {
            byte[] bytes = File.ReadAllBytes(pngAssetPath);
            var temp = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (temp.LoadImage(bytes))
                {
                    Rect rect = sr.sprite.rect;
                    int rx = Mathf.Clamp(Mathf.RoundToInt(rect.x), 0, temp.width);
                    int ry = Mathf.Clamp(Mathf.RoundToInt(rect.y), 0, temp.height);
                    int rw = Mathf.Clamp(Mathf.RoundToInt(rect.width), 0, temp.width - rx);
                    int rh = Mathf.Clamp(Mathf.RoundToInt(rect.height), 0, temp.height - ry);

                    if (rw > 0 && rh > 0)
                    {
                        Color32[] pixels = temp.GetPixels32();
                        int texW = temp.width;
                        int minX = rw, maxX = -1, minY = rh, maxY = -1;

                        for (int y = 0; y < rh; y++)
                        {
                            int rowOffset = (ry + y) * texW + rx;
                            for (int x = 0; x < rw; x++)
                            {
                                if (pixels[rowOffset + x].a > 12)
                                {
                                    if (x < minX) minX = x;
                                    if (x > maxX) maxX = x;
                                    if (y < minY) minY = y;
                                    if (y > maxY) maxY = y;
                                }
                            }
                        }

                        if (maxX >= minX && maxY >= minY)
                        {
                            float ppu = Mathf.Max(1f, sr.sprite.pixelsPerUnit);
                            Vector2 pivot = sr.sprite.pivot;
                            float centerX = ((minX + maxX + 1f) * 0.5f - pivot.x) / ppu;
                            float feetY = (minY - pivot.y) / ppu;
                            float centerY = ((minY + maxY + 1f) * 0.5f - pivot.y) / ppu;
                            float headY = (maxY + 1f - pivot.y) / ppu;

                            anchors.SetMeasuredLocalBounds(centerX, feetY, centerY, headY);
                            if (col != null)
                            {
                                float effX = sr.flipX ? -centerX : centerX;
                                col.offset = new Vector2(effX, centerY);
                                col.size = new Vector2(
                                    Mathf.Max(0.25f, (maxX - minX + 1f) / ppu),
                                    Mathf.Max(0.25f, (maxY - minY + 1f) / ppu));
                            }
                            return;
                        }
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }
        }

        anchors.AutoFitFromSpriteRenderer(sr, col);
    }

    internal static void ApplyVisualProfile(
        VisualProfileDto profile,
        EntityVisualAnchors anchors,
        BoxCollider2D col,
        bool flipX)
    {
        if (profile == null) return;

        var ao = profile.anchorOverride;
        if (ao != null && ao.hasOverride)
        {
            if (anchors != null)
            {
                anchors.SetMeasuredLocalBounds(ao.centerX, ao.feetY, ao.centerY, ao.headY);
            }
            if (col != null)
            {
                float effX = flipX ? -ao.centerX : ao.centerX;
                col.offset = new Vector2(effX, ao.centerY);
            }
        }

        var co = profile.colliderOverride;
        if (co != null && col != null)
        {
            if (co.offset != null && co.offset.Length >= 2)
            {
                col.offset = new Vector2(co.offset[0], co.offset[1]);
            }
            if (co.size != null && co.size.Length >= 2)
            {
                col.size = new Vector2(co.size[0], co.size[1]);
            }
        }
    }

    internal static float ComputeNormalizedScale(Sprite[] idleFrames, float targetWorldHeight, float fallbackScale)
    {
        if (idleFrames == null || idleFrames.Length == 0 || idleFrames[0] == null)
        {
            return fallbackScale;
        }
        float spriteHeight = idleFrames[0].bounds.size.y;
        if (spriteHeight <= 0.01f)
        {
            return fallbackScale;
        }
        return Mathf.Clamp(targetWorldHeight / spriteHeight, 0.5f, 6.0f);
    }

    internal static Sprite[] LoadSprites(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath)) return Array.Empty<Sprite>();
        var assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (assets == null || assets.Length == 0) return Array.Empty<Sprite>();
        return assets.OfType<Sprite>()
            .OrderBy(s => ExtractTrailingIndex(s.name))
            .ThenBy(s => s.name, StringComparer.Ordinal)
            .ToArray();
    }

    private static int ExtractTrailingIndex(string spriteName)
    {
        if (string.IsNullOrEmpty(spriteName)) return int.MaxValue;
        int sep = spriteName.LastIndexOf('_');
        if (sep >= 0 && sep + 1 < spriteName.Length && int.TryParse(spriteName.Substring(sep + 1), out int idx))
        {
            return idx;
        }
        return int.MaxValue;
    }

    internal static void AssignProp(SerializedObject so, string propName, UnityEngine.Object obj)
    {
        var prop = so.FindProperty(propName);
        if (prop != null) prop.objectReferenceValue = obj;
    }

    internal static void AssignProp(SerializedObject so, string propName, float val)
    {
        var prop = so.FindProperty(propName);
        if (prop != null) prop.floatValue = val;
    }

    internal static void AssignProp(SerializedObject so, string propName, bool val)
    {
        var prop = so.FindProperty(propName);
        if (prop != null) prop.boolValue = val;
    }

    internal static void AssignSpriteArray(SerializedObject so, string propName, Sprite[] sprites)
    {
        var prop = so.FindProperty(propName);
        if (prop == null) return;
        int count = sprites != null ? sprites.Length : 0;
        prop.arraySize = count;
        for (int i = 0; i < count; i++)
        {
            prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }
    }
}
#endif
