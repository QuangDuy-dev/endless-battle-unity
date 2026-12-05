#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Visuals;

public static class PlayerPrefabBuilder
{
    private const string PREFAB_PATH = "Assets/Prefabs/Characters/Player.prefab";
    private const string SPRITE_DIR = "Assets/Sprites/Characters/Soldier";

    public static void BuildPrefab()
    {
        TagManagerHelper.EnsureTagExists("Player");

        var idle = LoadSprites($"{SPRITE_DIR}/Soldier_Idle.png");
        var walk = LoadSprites($"{SPRITE_DIR}/Soldier_Walk.png");
        var attack = LoadSprites($"{SPRITE_DIR}/Soldier_Attack01.png");
        var hurt = LoadSprites($"{SPRITE_DIR}/Soldier_Hurt.png");
        var death = LoadSprites($"{SPRITE_DIR}/Soldier_Death.png");

        PrefabBuilderUtility.CreateOrUpdatePrefab(PREFAB_PATH, go =>
        {
            go.name = "Player";
            go.tag = "Player";
            go.transform.localScale = Vector3.one * 2.5f;

            var shadowGo = CreateContactShadow(go.transform, new Vector3(0f, -0.34f, 0f), new Vector3(0.55f, 0.16f, 1f));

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
            col.size = new Vector2(1.0f, 1.5f);

            go.AddComponent<CombatEntity>();

            var anim = go.AddComponent<SpriteSheetAnimator>();
            var so = new SerializedObject(anim);
            AssignProp(so, "targetRenderer", sr);
            AssignProp(so, "flipX", false);
            AssignSpriteArray(so, "idleFrames", idle);
            AssignSpriteArray(so, "walkFrames", walk);
            AssignSpriteArray(so, "attackFrames", attack);
            AssignSpriteArray(so, "hurtFrames", hurt);
            AssignSpriteArray(so, "deathFrames", death);
            so.ApplyModifiedPropertiesWithoutUndo();
        });

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[PlayerPrefabBuilder] Built Player.prefab successfully.");
    }

    internal static GameObject CreateContactShadow(Transform parent, Vector3 localPos, Vector3 localScale)
    {
        const string shadowPath = "Assets/Sprites/UI/ContactShadow.png";
        if (!System.IO.File.Exists(shadowPath))
        {
            int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - dist);
                    a = a * a * 0.58f;
                    tex.SetPixel(x, y, new Color(0f, 0f, 0f, a));
                }
            }
            tex.Apply();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(shadowPath));
            System.IO.File.WriteAllBytes(shadowPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(shadowPath, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(shadowPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 32f;
                imp.filterMode = FilterMode.Bilinear;
                imp.SaveAndReimport();
            }
        }

        var shadowGo = new GameObject("ContactShadow");
        shadowGo.transform.SetParent(parent, false);
        shadowGo.transform.localPosition = localPos;
        shadowGo.transform.localScale = localScale;
        var sr = shadowGo.AddComponent<SpriteRenderer>();
        sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(shadowPath);
        sr.sortingOrder = 8;
        return shadowGo;
    }

    internal static Sprite[] LoadSprites(string assetPath)
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
        if (assets == null || assets.Length == 0) return Array.Empty<Sprite>();
        return assets.OfType<Sprite>().OrderBy(s => s.name, StringComparer.Ordinal).ToArray();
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
