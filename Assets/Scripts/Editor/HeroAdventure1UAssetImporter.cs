#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace EndlessBattle.EditorTools
{
    /// <summary>
    /// Configures and slices all HeroAdventure 1U albedo sprite sheets and paired *_N.png normal maps
    /// under Assets/Sprites/Characters/HeroAdventure1U.
    /// Safe to run repeatedly from MenuItem or -executeMethod.
    /// </summary>
    public static class HeroAdventure1UAssetImporter
    {
        public const string RootFolder = "Assets/Sprites/Characters/HeroAdventure1U";
        public const float DefaultPixelsPerUnit = 32f;

        [MenuItem("EndlessBattle/Assets/Import HeroAdventure 1U Sprites")]
        public static void ImportAll()
        {
            if (!Directory.Exists(RootFolder))
            {
                Debug.LogWarning($"[HeroAdventure1UAssetImporter] Root folder not found: {RootFolder}");
                return;
            }

            string[] allPngs = Directory.GetFiles(RootFolder, "*.png", SearchOption.AllDirectories);
            Array.Sort(allPngs, StringComparer.OrdinalIgnoreCase);

            var normalPaths = new List<string>();
            var albedoPaths = new List<string>();

            foreach (string file in allPngs)
            {
                string norm = file.Replace('\\', '/');
                if (norm.EndsWith("_N.png", StringComparison.OrdinalIgnoreCase))
                    normalPaths.Add(norm);
                else
                    albedoPaths.Add(norm);
            }

            int normalsConfigured = 0;
            int albedosConfigured = 0;
            int normalsAttached = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                // Pass 1: Configure all *_N.png normal maps first.
                foreach (string normalPath in normalPaths)
                {
                    if (ConfigureNormalMap(normalPath))
                        normalsConfigured++;
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // Pass 2: Configure & slice all albedo strips and attach _NormalMap secondary texture.
            foreach (string albedoPath in albedoPaths)
            {
                bool attached;
                if (ConfigureAlbedoSheet(albedoPath, out attached))
                    albedosConfigured++;
                if (attached)
                    normalsAttached++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            Debug.Log(
                $"[HeroAdventure1UAssetImporter] Done. " +
                $"Normals configured: {normalsConfigured}/{normalPaths.Count}, " +
                $"Albedos configured: {albedosConfigured}/{albedoPaths.Count}, " +
                $"Normal maps attached: {normalsAttached}/{albedoPaths.Count}");
        }

        private static bool ConfigureNormalMap(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            }
            if (importer == null)
            {
                Debug.LogWarning($"[HeroAdventure1UAssetImporter] Failed to get TextureImporter for normal map: {assetPath}");
                return false;
            }

            bool dirty = importer.textureType != TextureImporterType.NormalMap
                      || importer.sRGBTexture
                      || importer.filterMode != FilterMode.Point
                      || importer.textureCompression != TextureImporterCompression.Uncompressed
                      || importer.mipmapEnabled;

            if (!dirty) return false;

            importer.textureType = TextureImporterType.NormalMap;
            importer.sRGBTexture = false;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return true;
        }

        private static bool ConfigureAlbedoSheet(string assetPath, out bool normalAttached)
        {
            normalAttached = false;

            if (!TryReadPngSize(assetPath, out int width, out int height) || height <= 0 || width <= 0)
            {
                Debug.LogWarning($"[HeroAdventure1UAssetImporter] Could not read PNG dimensions for: {assetPath}");
                return false;
            }

            int cellSize = height;
            int frameCount = Mathf.Max(1, width / cellSize);
            if (width % cellSize != 0)
            {
                Debug.LogWarning($"[HeroAdventure1UAssetImporter] Sheet width ({width}) is not divisible by height ({height}) for: {assetPath}. Using {frameCount} frames.");
            }

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            }
            if (importer == null)
            {
                Debug.LogWarning($"[HeroAdventure1UAssetImporter] Failed to get TextureImporter for albedo: {assetPath}");
                return false;
            }

            string dir = Path.GetDirectoryName(assetPath)?.Replace('\\', '/') ?? string.Empty;
            string sheetName = Path.GetFileNameWithoutExtension(assetPath);
            string normalPath = $"{dir}/{sheetName}_N.png";
            Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = DefaultPixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;

            var texSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(texSettings);
            texSettings.spriteMeshType = SpriteMeshType.FullRect;
            texSettings.spriteExtrude = 1;
            texSettings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            texSettings.spritePivot = new Vector2(0.5f, 0f);
            importer.SetTextureSettings(texSettings);

            if (normalTex != null)
            {
                importer.secondarySpriteTextures = new[]
                {
                    new SecondarySpriteTexture
                    {
                        name = "_NormalMap",
                        texture = normalTex
                    }
                };
                normalAttached = true;
            }

            // Slice via ISpriteEditorDataProvider (Unity 6 supported API).
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider != null)
            {
                dataProvider.InitSpriteEditorDataProvider();

                var existingRects = dataProvider.GetSpriteRects();
                var existingByName = new Dictionary<string, SpriteRect>(StringComparer.Ordinal);
                if (existingRects != null)
                {
                    foreach (var r in existingRects)
                    {
                        if (!string.IsNullOrEmpty(r.name))
                            existingByName[r.name] = r;
                    }
                }

                var rects = new SpriteRect[frameCount];
                var nameFileIds = new List<SpriteNameFileIdPair>(frameCount);

                for (int i = 0; i < frameCount; i++)
                {
                    string rectName = $"{sheetName}_{i}";
                    GUID spriteId = existingByName.TryGetValue(rectName, out var oldRect) && !oldRect.spriteID.Empty()
                        ? oldRect.spriteID
                        : GUID.Generate();

                    rects[i] = new SpriteRect
                    {
                        name = rectName,
                        rect = new Rect(i * cellSize, 0f, cellSize, cellSize),
                        alignment = SpriteAlignment.BottomCenter,
                        pivot = new Vector2(0.5f, 0f),
                        border = Vector4.zero,
                        spriteID = spriteId
                    };

                    nameFileIds.Add(new SpriteNameFileIdPair(rectName, spriteId));
                }

                dataProvider.SetSpriteRects(rects);

                var nameFileIdProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
                if (nameFileIdProvider != null)
                    nameFileIdProvider.SetNameFileIdPairs(nameFileIds);

                dataProvider.Apply();
            }

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
            return true;
        }

        private static bool TryReadPngSize(string filePath, out int width, out int height)
        {
            width = 0;
            height = 0;
            try
            {
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (fs.Length < 24) return false;
                    byte[] header = new byte[24];
                    int read = fs.Read(header, 0, 24);
                    if (read < 24) return false;

                    // Verify PNG signature: 89 50 4E 47 0D 0A 1A 0A
                    if (header[0] != 0x89 || header[1] != 0x50 || header[2] != 0x4E || header[3] != 0x47)
                        return false;

                    width = ReadBigEndianInt32(header, 16);
                    height = ReadBigEndianInt32(header, 20);
                    return width > 0 && height > 0;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[HeroAdventure1UAssetImporter] PNG read error for {filePath}: {ex.Message}");
                return false;
            }
        }

        private static int ReadBigEndianInt32(byte[] data, int offset)
        {
            return (data[offset] << 24)
                 | (data[offset + 1] << 16)
                 | (data[offset + 2] << 8)
                 | data[offset + 3];
        }
    }
}
#endif
