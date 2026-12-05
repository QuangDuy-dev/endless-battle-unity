using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EndlessBattle.Visuals;
using UnityEditor;
using UnityEngine;

namespace EndlessBattle.EditorTools
{
    /// <summary>
    /// Phase 2 Editor Builder for Character, Forest Background & VFX sprite slicing and VFX prefab generation.
    /// </summary>
    public static class VfxAndCharacterAssetBuilder
    {
        private struct SheetSpec
        {
            public string AssetPath;
            public int CellWidth;
            public int CellHeight;
            public int MaxFrames;
            public Vector2 Pivot;
            public float PixelsPerUnit;

            public SheetSpec(string assetPath, int cellW, int cellH, int maxFrames, Vector2 pivot, float ppu = 32f)
            {
                AssetPath = assetPath;
                CellWidth = cellW;
                CellHeight = cellH;
                MaxFrames = maxFrames;
                Pivot = pivot;
                PixelsPerUnit = ppu;
            }
        }

        private struct VfxPrefabSpec
        {
            public string PrefabName;
            public string SpriteAssetPath;
            public float Fps;
            public bool Loop;
            public Color DefaultTint;
            public int SortingOrder;

            public VfxPrefabSpec(string prefabName, string spriteAssetPath, float fps, bool loop, Color tint, int sortingOrder = 25)
            {
                PrefabName = prefabName;
                SpriteAssetPath = spriteAssetPath;
                Fps = fps;
                Loop = loop;
                DefaultTint = tint;
                SortingOrder = sortingOrder;
            }
        }

        [MenuItem("EndlessBattle/Build VFX & Character Assets")]
        public static void BuildAssetsAndPrefabs()
        {
            ConfigureCharacterSheets();
            ConfigureForestBackgrounds();
            ConfigureVfxSheets();
            EnsureSolidWhiteMaterial();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            BuildAllVfxPrefabs();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VfxAndCharacterAssetBuilder] Completed character/background/VFX slicing and VFX prefab generation.");
        }

        private static void ConfigureCharacterSheets()
        {
            string[] charDirs =
            {
                "Assets/Sprites/Characters/Soldier",
                "Assets/Sprites/Characters/Orc",
                "Assets/Sprites/Characters/Demon",
                "Assets/Sprites/Characters/BloodMonster"
            };

            foreach (string dir in charDirs)
            {
                if (!Directory.Exists(dir)) continue;

                string[] pngs = Directory.GetFiles(dir, "*.png", SearchOption.TopDirectoryOnly);
                foreach (string rawPath in pngs)
                {
                    string assetPath = rawPath.Replace('\\', '/');
                    if (assetPath.Contains("Arrow01"))
                    {
                        ConfigureSingleSprite(assetPath, 32f, new Vector2(0.5f, 0.5f), SpriteMeshType.Tight);
                        continue;
                    }

                    SliceGridSpriteSheet(new SheetSpec(assetPath, 100, 100, 0, new Vector2(0.5f, 0.25f), 32f));
                }
            }
        }

        private static void ConfigureForestBackgrounds()
        {
            const string forestDir = "Assets/Sprites/Background/Forest";
            if (!Directory.Exists(forestDir)) return;

            string[] pngs = Directory.GetFiles(forestDir, "*.png", SearchOption.TopDirectoryOnly);
            foreach (string rawPath in pngs)
            {
                string assetPath = rawPath.Replace('\\', '/');
                ConfigureSingleSprite(assetPath, 32f, new Vector2(0.5f, 0.5f), SpriteMeshType.FullRect);
            }
        }

        private static void ConfigureVfxSheets()
        {
            // PixelFX rendered sheets (exact cell dimensions & frame counts from Aseprite JSON)
            var pixelFxSpecs = new[]
            {
                new SheetSpec("Assets/Sprites/VFX/PixelFX/pfx_fire_meteor.png", 272, 232, 151, new Vector2(0.5f, 0.2f), 48f),
                new SheetSpec("Assets/Sprites/VFX/PixelFX/pfx_water_splash.png", 176, 100, 76, new Vector2(0.5f, 0.25f), 48f),
                new SheetSpec("Assets/Sprites/VFX/PixelFX/pfx_earth_spike.png", 272, 150, 103, new Vector2(0.5f, 0.2f), 48f),
                new SheetSpec("Assets/Sprites/VFX/PixelFX/pfx_electric_strike.png", 240, 264, 91, new Vector2(0.5f, 0.15f), 48f),
                new SheetSpec("Assets/Sprites/VFX/PixelFX/pfx_leaf_storm.png", 112, 104, 72, new Vector2(0.5f, 0.25f), 48f),
                new SheetSpec("Assets/Sprites/VFX/PixelFX/pfx_hit_spark.png", 136, 80, 16, new Vector2(0.5f, 0.5f), 48f),
                new SheetSpec("Assets/Sprites/VFX/PixelFX/pfx_shield_aura.png", 148, 104, 34, new Vector2(0.5f, 0.25f), 48f),
                new SheetSpec("Assets/Sprites/VFX/PixelFX/pfx_sword_slash.png", 136, 104, 24, new Vector2(0.5f, 0.5f), 48f),
                new SheetSpec("Assets/Sprites/VFX/PixelFX/pfx_heart_lost.png", 96, 88, 46, new Vector2(0.5f, 0.5f), 32f),
                new SheetSpec("Assets/Sprites/VFX/PixelFX/pfx_crit_starburst.png", 152, 120, 34, new Vector2(0.5f, 0.5f), 32f),
                new SheetSpec("Assets/Sprites/VFX/PixelFX/pfx_damage_spark.png", 76, 68, 12, new Vector2(0.5f, 0.5f), 32f),
                new SheetSpec("Assets/Sprites/VFX/PixelFX/pfx_weapon_summon.png", 128, 128, 24, new Vector2(0.5f, 0.5f), 32f),
                new SheetSpec("Assets/Sprites/VFX/PixelFX/pfx_font_digits.png", 32, 32, 17, new Vector2(0.5f, 0.5f), 32f)
            };

            foreach (SheetSpec spec in pixelFxSpecs)
            {
                if (File.Exists(spec.AssetPath))
                {
                    SliceGridSpriteSheet(spec);
                }
            }

            // Super Pixel Effects Gigapack 1-row horizontal strips
            var gigaSpecs = new[]
            {
                new SheetSpec("Assets/Sprites/VFX/Gigapack/giga_explosion_fire.png", 64, 64, 13, new Vector2(0.5f, 0.35f), 32f),
                new SheetSpec("Assets/Sprites/VFX/Gigapack/giga_lightning_strike.png", 64, 64, 7, new Vector2(0.5f, 0.25f), 32f),
                new SheetSpec("Assets/Sprites/VFX/Gigapack/giga_impact_water.png", 32, 32, 7, new Vector2(0.5f, 0.5f), 32f),
                new SheetSpec("Assets/Sprites/VFX/Gigapack/giga_hit_spark.png", 48, 48, 7, new Vector2(0.5f, 0.5f), 32f),
                new SheetSpec("Assets/Sprites/VFX/Gigapack/giga_shield_aura.png", 64, 64, 18, new Vector2(0.5f, 0.35f), 32f),
                new SheetSpec("Assets/Sprites/VFX/Gigapack/giga_heal_aura.png", 64, 64, 16, new Vector2(0.5f, 0.35f), 32f),
                new SheetSpec("Assets/Sprites/VFX/Gigapack/giga_nature_poison.png", 64, 64, 17, new Vector2(0.5f, 0.35f), 32f),
                new SheetSpec("Assets/Sprites/VFX/Gigapack/giga_earth_dust.png", 32, 32, 21, new Vector2(0.5f, 0.5f), 32f)
            };

            foreach (SheetSpec spec in gigaSpecs)
            {
                if (File.Exists(spec.AssetPath))
                {
                    SliceGridSpriteSheet(spec);
                }
            }
        }

        private static void EnsureSolidWhiteMaterial()
        {
            const string matDir = "Assets/Materials";
            const string matPath = "Assets/Materials/CharacterSolidWhite.mat";
            if (!Directory.Exists(matDir))
            {
                Directory.CreateDirectory(matDir);
            }

            Shader shader = Shader.Find("EndlessBattle/SpriteSolidWhite");
            if (shader == null) return;

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
                EditorUtility.SetDirty(mat);
            }
        }

        private static void ConfigureSingleSprite(string assetPath, float ppu, Vector2 pivot, SpriteMeshType meshType)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.spritePixelsPerUnit = ppu;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            settings.spriteMeshType = meshType;
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
        }

        private static void SliceGridSpriteSheet(SheetSpec spec)
        {
            TextureImporter importer = AssetImporter.GetAtPath(spec.AssetPath) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.spritePixelsPerUnit = spec.PixelsPerUnit;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(spec.AssetPath);
            if (tex == null)
            {
                importer.SaveAndReimport();
                tex = AssetDatabase.LoadAssetAtPath<Texture2D>(spec.AssetPath);
            }
            if (tex == null) return;

            int texW = tex.width;
            int texH = tex.height;
            int cellW = Mathf.Clamp(spec.CellWidth, 1, texW);
            int cellH = Mathf.Clamp(spec.CellHeight, 1, texH);
            int cols = Mathf.Max(1, texW / cellW);
            int rows = Mathf.Max(1, texH / cellH);

            string baseName = Path.GetFileNameWithoutExtension(spec.AssetPath);
            var metas = new List<SpriteMetaData>(cols * rows);
            int count = 0;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    if (spec.MaxFrames > 0 && count >= spec.MaxFrames) break;

                    int x = c * cellW;
                    int y = texH - (r + 1) * cellH;
                    if (y < 0) continue;

                    metas.Add(new SpriteMetaData
                    {
                        name = $"{baseName}_{count:D3}",
                        rect = new Rect(x, y, cellW, cellH),
                        alignment = (int)SpriteAlignment.Custom,
                        pivot = spec.Pivot
                    });
                    count++;
                }
                if (spec.MaxFrames > 0 && count >= spec.MaxFrames) break;
            }

#pragma warning disable CS0618
            importer.spritesheet = metas.ToArray();
#pragma warning restore CS0618
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        private static void BuildAllVfxPrefabs()
        {
            const string prefabDir = "Assets/Prefabs/VFX";
            if (!Directory.Exists(prefabDir))
            {
                Directory.CreateDirectory(prefabDir);
            }

            var prefabSpecs = new[]
            {
                new VfxPrefabSpec("VFX_Fire", "Assets/Sprites/VFX/Gigapack/giga_explosion_fire.png", 18f, false, Color.white, 25),
                new VfxPrefabSpec("VFX_Water", "Assets/Sprites/VFX/PixelFX/pfx_water_splash.png", 30f, false, Color.white, 25),
                new VfxPrefabSpec("VFX_Earth", "Assets/Sprites/VFX/PixelFX/pfx_earth_spike.png", 30f, false, Color.white, 25),
                new VfxPrefabSpec("VFX_Electric", "Assets/Sprites/VFX/PixelFX/pfx_electric_strike.png", 30f, false, Color.white, 25),
                new VfxPrefabSpec("VFX_Leaf", "Assets/Sprites/VFX/PixelFX/pfx_leaf_storm.png", 30f, false, Color.white, 25),
                new VfxPrefabSpec("VFX_HitSpark", "Assets/Sprites/VFX/PixelFX/pfx_hit_spark.png", 30f, false, Color.white, 25),
                new VfxPrefabSpec("VFX_ShieldAura", "Assets/Sprites/VFX/Gigapack/giga_shield_aura.png", 20f, false, Color.white, 25),
                new VfxPrefabSpec("VFX_MeteorImpact", "Assets/Sprites/VFX/PixelFX/pfx_fire_meteor.png", 30f, false, Color.white, 25),
                new VfxPrefabSpec("VFX_SwordSlash", "Assets/Sprites/VFX/PixelFX/pfx_sword_slash.png", 30f, false, Color.white, 25),
                new VfxPrefabSpec("VFX_HealAura", "Assets/Sprites/VFX/Gigapack/giga_heal_aura.png", 16f, false, Color.white, 25),
                new VfxPrefabSpec("VFX_HeartLost", "Assets/Sprites/VFX/PixelFX/pfx_heart_lost.png", 30f, false, Color.white, 35),
                new VfxPrefabSpec("VFX_CritStarburst", "Assets/Sprites/VFX/PixelFX/pfx_crit_starburst.png", 30f, false, Color.white, 35),
                new VfxPrefabSpec("VFX_DamageSpark", "Assets/Sprites/VFX/PixelFX/pfx_damage_spark.png", 30f, false, Color.white, 35),
                new VfxPrefabSpec("VFX_WeaponSummon", "Assets/Sprites/VFX/PixelFX/pfx_weapon_summon.png", 40f, false, Color.white, 17)
            };

            foreach (VfxPrefabSpec spec in prefabSpecs)
            {
                Sprite[] frames = LoadSortedSprites(spec.SpriteAssetPath);
                if (frames == null || frames.Length == 0)
                {
                    Debug.LogWarning($"[VfxAndCharacterAssetBuilder] No sliced sprites found at {spec.SpriteAssetPath}");
                    continue;
                }

                var go = new GameObject(spec.PrefabName);
                try
                {
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = frames[0];
                    sr.color = spec.DefaultTint;
                    sr.sortingOrder = spec.SortingOrder;
                    sr.drawMode = SpriteDrawMode.Simple;

                    var playback = go.AddComponent<VfxPlaybackInstance>();
                    var so = new SerializedObject(playback);
                    so.FindProperty("spriteRenderer").objectReferenceValue = sr;
                    so.FindProperty("frameRate").floatValue = spec.Fps;
                    so.FindProperty("loop").boolValue = spec.Loop;

                    SerializedProperty framesProp = so.FindProperty("frames");
                    framesProp.arraySize = frames.Length;
                    for (int i = 0; i < frames.Length; i++)
                    {
                        framesProp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();

                    string prefabPath = $"{prefabDir}/{spec.PrefabName}.prefab";
                    PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }

        private static Sprite[] LoadSortedSprites(string assetPath)
        {
            return AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<Sprite>()
                .OrderBy(s => s.name, StringComparer.Ordinal)
                .ToArray();
        }
    }
}
