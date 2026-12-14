using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Visuals;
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
            BuildElementalVfxSets();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VfxAndCharacterAssetBuilder] Completed character/background/VFX slicing, VFX prefabs, and ElementalVfxSetSO auto-binding.");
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

                    StripBakedGroundShadow(assetPath, 100, 100);
                    float autoPivotY = MeasureFeetPivotNormalized(assetPath, 100, 100, 0.25f);
                    SliceGridSpriteSheet(new SheetSpec(assetPath, 100, 100, 0, new Vector2(0.5f, autoPivotY), 32f));
                }
            }
        }

        /// <summary>
        /// Strips the Tiny RPG Character Pack's baked-in flat ground shadow oval (#534545)
        /// from the lower shadow band of each 100x100 cell while leaving all character body pixels intact.
        /// </summary>
        private static void StripBakedGroundShadow(string assetPath, int cellW, int cellH)
        {
            if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath)) return;

            byte[] bytes = File.ReadAllBytes(assetPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes))
            {
                UnityEngine.Object.DestroyImmediate(tex);
                return;
            }

            Color32[] pixels = tex.GetPixels32();
            int w = tex.width;
            int h = tex.height;
            bool modified = false;

            int cols = Mathf.Max(1, w / cellW);
            int rows = Mathf.Max(1, h / cellH);

            for (int r = 0; r < rows; r++)
            {
                int cellBottomY = h - (r + 1) * cellH;
                if (cellBottomY < 0) continue;

                for (int c = 0; c < cols; c++)
                {
                    int cellLeftX = c * cellW;
                    // Find bottom-most painted row in this cell
                    int minY = cellH;
                    for (int ly = 0; ly < cellH; ly++)
                    {
                        int rowOff = (cellBottomY + ly) * w + cellLeftX;
                        for (int lx = 0; lx < cellW && cellLeftX + lx < w; lx++)
                        {
                            if (pixels[rowOff + lx].a > 12)
                            {
                                minY = ly;
                                break;
                            }
                        }
                        if (minY < cellH) break;
                    }
                    if (minY >= cellH) continue;

                    // Only inspect the bottom 8 rows above minY where the flat #534545 ground oval lives
                    int bandMax = Mathf.Min(cellH, minY + 8);
                    for (int ly = minY; ly < bandMax; ly++)
                    {
                        int rowOff = (cellBottomY + ly) * w + cellLeftX;
                        for (int lx = 0; lx < cellW && cellLeftX + lx < w; lx++)
                        {
                            Color32 p = pixels[rowOff + lx];
                            if (p.a > 0 &&
                                Mathf.Abs(p.r - 0x53) <= 3 &&
                                Mathf.Abs(p.g - 0x45) <= 3 &&
                                Mathf.Abs(p.b - 0x45) <= 3)
                            {
                                pixels[rowOff + lx] = new Color32(0, 0, 0, 0);
                                modified = true;
                            }
                        }
                    }
                }
            }

            if (modified)
            {
                tex.SetPixels32(pixels);
                tex.Apply();
                File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            }

            UnityEngine.Object.DestroyImmediate(tex);
        }

        /// <summary>
        /// Scans the raw PNG pixels of the first cell to find the exact painted bottom-most
        /// and top-most opaque pixel rows (independent of cell resolution or transparent padding).
        /// </summary>
        public static bool TryMeasureFirstCellPaintedRows(string assetPath, int cellW, int cellH, out int minY, out int maxY, out int actualCellH)
        {
            minY = 0;
            maxY = cellH - 1;
            actualCellH = cellH;
            if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath)) return false;

            byte[] bytes = File.ReadAllBytes(assetPath);
            var temp = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!temp.LoadImage(bytes))
            {
                UnityEngine.Object.DestroyImmediate(temp);
                return false;
            }

            int w = Mathf.Min(cellW > 0 ? cellW : temp.width, temp.width);
            int h = Mathf.Min(cellH > 0 ? cellH : temp.height, temp.height);
            actualCellH = h;

            // Top-left cell in Unity bottom-up texture coordinates
            int startY = temp.height - h;
            Color32[] pixels = temp.GetPixels32();
            int texW = temp.width;

            int foundMin = h;
            int foundMax = -1;
            for (int y = 0; y < h; y++)
            {
                int rowOffset = (startY + y) * texW;
                for (int x = 0; x < w; x++)
                {
                    if (pixels[rowOffset + x].a > 12)
                    {
                        if (y < foundMin) foundMin = y;
                        if (y > foundMax) foundMax = y;
                    }
                }
            }

            UnityEngine.Object.DestroyImmediate(temp);
            if (foundMax < foundMin) return false;

            minY = foundMin;
            maxY = foundMax;
            return true;
        }

        private static float MeasureFeetPivotNormalized(string assetPath, int cellW, int cellH, float fallbackPivotY)
        {
            if (TryMeasureFirstCellPaintedRows(assetPath, cellW, cellH, out int minY, out _, out int actualCellH) && actualCellH > 0)
            {
                return Mathf.Clamp01((float)minY / actualCellH);
            }
            return fallbackPivotY;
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

        private static Material EnsureElementalPaletteMaterial()
        {
            const string matDir = "Assets/Materials";
            const string matPath = "Assets/Materials/VfxElementalPalette.mat";
            if (!Directory.Exists(matDir))
            {
                Directory.CreateDirectory(matDir);
            }

            Shader shader = Shader.Find("EndlessBattle/SpriteElementalPalette");
            if (shader == null) return null;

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
            return mat;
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

        [Serializable]
        private class SheetMetaJson
        {
            public string setId;
            public string element;
            public int cellWidth = 128;
            public int cellHeight = 128;
            public int frameCount = 16;
            public float fps = 24f;
            public float pixelsPerUnit = 48f;
            public float pivotX = 0.5f;
            public float pivotY = 0.4f;
            public int sortingOrder = 28;
            public bool loop = false;
        }

        [MenuItem("EndlessBattle/Build Elemental VFX Sets")]
        public static void BuildElementalVfxSets()
        {
            const string setsRoot = "Assets/Sprites/VFX/Sets";
            const string prefabSetsRoot = "Assets/Prefabs/VFX/Sets";
            const string dataSetsRoot = "Assets/Resources/GameData/VFXSets";

            if (!Directory.Exists(setsRoot)) return;
            Directory.CreateDirectory(prefabSetsRoot);
            Directory.CreateDirectory(dataSetsRoot);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string[] setDirs = Directory.GetDirectories(setsRoot);
            foreach (string rawSetDir in setDirs)
            {
                string setId = Path.GetFileName(rawSetDir);
                string[] jsonFiles = Directory.GetFiles(rawSetDir, "*_sheet.json", SearchOption.TopDirectoryOnly);
                if (jsonFiles.Length == 0) continue;

                string outPrefabDir = $"{prefabSetsRoot}/{setId}";
                Directory.CreateDirectory(outPrefabDir);

                var variantList = new List<(ElementalType elem, VfxPlaybackInstance prefab)>();
                VfxPlaybackInstance defaultPrefab = null;

                foreach (string rawJsonPath in jsonFiles)
                {
                    var meta = JsonConvert.DeserializeObject<SheetMetaJson>(File.ReadAllText(rawJsonPath));
                    if (meta == null || string.IsNullOrEmpty(meta.element)) continue;

                    string pngPath = Path.Combine(rawSetDir, $"{meta.element}.png").Replace('\\', '/');
                    if (!File.Exists(pngPath)) continue;

                    SliceGridSpriteSheet(new SheetSpec(
                        pngPath,
                        meta.cellWidth,
                        meta.cellHeight,
                        meta.frameCount,
                        new Vector2(meta.pivotX, meta.pivotY),
                        meta.pixelsPerUnit));

                    Sprite[] frames = LoadSortedSprites(pngPath);
                    if (frames == null || frames.Length == 0) continue;

                    string prefabName = $"VFX_{setId}_{meta.element}";
                    string prefabPath = $"{outPrefabDir}/{prefabName}.prefab";

                    var go = new GameObject(prefabName);
                    try
                    {
                        var sr = go.AddComponent<SpriteRenderer>();
                        sr.sprite = frames[0];
                        sr.color = Color.white;
                        sr.sortingOrder = meta.sortingOrder;
                        sr.drawMode = SpriteDrawMode.Simple;

                        var playback = go.AddComponent<VfxPlaybackInstance>();
                        var so = new SerializedObject(playback);
                        so.FindProperty("spriteRenderer").objectReferenceValue = sr;
                        so.FindProperty("frameRate").floatValue = Mathf.Max(1f, meta.fps);
                        so.FindProperty("loop").boolValue = meta.loop;

                        var framesProp = so.FindProperty("frames");
                        framesProp.arraySize = frames.Length;
                        for (int i = 0; i < frames.Length; i++)
                        {
                            framesProp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                        }
                        so.ApplyModifiedPropertiesWithoutUndo();

                        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(go);
                    }

                    var savedPrefab = AssetDatabase.LoadAssetAtPath<VfxPlaybackInstance>(prefabPath);
                    if (savedPrefab == null) continue;

                    if (string.Equals(meta.element, "Neutral", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(meta.element, "None", StringComparison.OrdinalIgnoreCase))
                    {
                        defaultPrefab = savedPrefab;
                    }
                    else if (Enum.TryParse(meta.element, true, out ElementalType parsedElem) && parsedElem != ElementalType.None)
                    {
                        variantList.Add((parsedElem, savedPrefab));
                        if (defaultPrefab == null) defaultPrefab = savedPrefab;
                    }
                }

                string soPath = $"{dataSetsRoot}/VfxSet_{setId}.asset";
                var vfxSet = AssetDatabase.LoadAssetAtPath<ElementalVfxSetSO>(soPath);
                if (vfxSet == null)
                {
                    vfxSet = ScriptableObject.CreateInstance<ElementalVfxSetSO>();
                    AssetDatabase.CreateAsset(vfxSet, soPath);
                }

                var setSo = new SerializedObject(vfxSet);
                setSo.FindProperty("setId").stringValue = setId;
                setSo.FindProperty("defaultPrefab").objectReferenceValue = defaultPrefab;
                var varsProp = setSo.FindProperty("variants");
                varsProp.arraySize = variantList.Count;
                for (int i = 0; i < variantList.Count; i++)
                {
                    var elemProp = varsProp.GetArrayElementAtIndex(i);
                    elemProp.FindPropertyRelative("Element").enumValueIndex = (int)variantList[i].elem;
                    elemProp.FindPropertyRelative("Prefab").objectReferenceValue = variantList[i].prefab;
                }
                setSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(vfxSet);
                Debug.Log($"[VfxAndCharacterAssetBuilder] Auto-bound ElementalVfxSetSO '{soPath}' with {variantList.Count} elemental variants.");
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
