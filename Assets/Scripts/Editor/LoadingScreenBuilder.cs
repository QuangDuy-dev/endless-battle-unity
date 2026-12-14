#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Core;
using EndlessBattle.UI.Loading;

namespace EndlessBattle.EditorTools
{
    /// <summary>
    /// Configures Loading UI sprite import settings, generates LoadingScreenConfig.asset,
    /// builds LoadingOverlay.prefab (and Resources/UI/LoadingOverlay.prefab), and ensures
    /// MainMenu.unity remains the start scene.
    /// </summary>
    public static class LoadingScreenBuilder
    {
        private const string LoadingSpritesDir = "Assets/Sprites/UI/Loading";
        private const string BgAlbedoSpritePath = LoadingSpritesDir + "/LoadingBg_CampfireRest_Albedo.png";
        private const string BgNormalSpritePath = LoadingSpritesDir + "/LoadingBg_CampfireRest_Normal.png";
        private const string BgFallbackSpritePath = LoadingSpritesDir + "/LoadingBg_CampfireRest.png";
        private const string LitMaterialPath = "Assets/Materials/LoadingBg_Lit.mat";
        private const string BarFrameSpritePath = LoadingSpritesDir + "/LoadingBar_Frame.png";
        private const string BarFillSpritePath = LoadingSpritesDir + "/LoadingBar_Fill.png";
        private const string IndicatorSpritePath = LoadingSpritesDir + "/LoadingIndicator_CampfireSword.png";
        private const string LogoSpritePath = "Assets/Sprites/UI/Logo_ChainboundHero.png";

        private const string ConfigAssetPath = "Assets/Data/UI/LoadingScreenConfig.asset";
        private const string PrefabPath = "Assets/Prefabs/UI/LoadingOverlay.prefab";
        private const string ResourcesPrefabPath = "Assets/Resources/UI/LoadingOverlay.prefab";
        private const string TmpFontAssetPath = "Assets/Fonts/BoldPixels_TMP.asset";
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";

        private const float DefaultPpu = 32f;
        private const float WorldBackdropPpu = 16f;
        private const int IndicatorFrameCount = 6;

        [MenuItem("EndlessBattle/Build Loading Screen")]
        public static void BuildAll()
        {
            TagManagerHelper.EnsureLayerExists("UI");

            ConfigureNormalMap(BgNormalSpritePath);
            ConfigureAlbedoWithNormal(BgAlbedoSpritePath, BgNormalSpritePath);
            if (File.Exists(BgFallbackSpritePath))
            {
                ConfigureSingleSprite(BgFallbackSpritePath, useNineSlice: false);
            }
            ConfigureSingleSprite(BarFrameSpritePath, useNineSlice: true);
            ConfigureSingleSprite(BarFillSpritePath, useNineSlice: false);
            ConfigureIndicatorSpriteSheet(IndicatorSpritePath, IndicatorFrameCount);
            if (File.Exists(LogoSpritePath))
            {
                ConfigureSingleSprite(LogoSpritePath, useNineSlice: false);
            }

            AssetDatabase.Refresh();

            var bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BgAlbedoSpritePath)
                           ?? AssetDatabase.LoadAssetAtPath<Sprite>(BgFallbackSpritePath);
            var litMat = CreateOrUpdateLitMaterial();
            var barFrameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BarFrameSpritePath);
            var barFillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BarFillSpritePath);
            var indicatorFrames = LoadSortedSprites(IndicatorSpritePath);
            var tmpFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontAssetPath) ?? TMP_Settings.defaultFontAsset;

            var config = CreateOrUpdateConfigAsset(bgSprite, litMat, barFrameSprite, barFillSprite, indicatorFrames, tmpFont);

            BuildOverlayPrefab(PrefabPath, config, tmpFont);
            BuildOverlayPrefab(ResourcesPrefabPath, config, tmpFont);

            EnsureMainMenuStartScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[LoadingScreenBuilder] BuildAll complete. Indicator frames={indicatorFrames.Length}, Config={ConfigAssetPath}, Prefab={PrefabPath}");
        }

        private static void ConfigureNormalMap(string assetPath)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning($"[LoadingScreenBuilder] Missing normal map file: {assetPath}");
                return;
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.NormalMap;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        private static void ConfigureAlbedoWithNormal(string albedoPath, string normalPath)
        {
            if (!File.Exists(albedoPath))
            {
                Debug.LogWarning($"[LoadingScreenBuilder] Missing albedo file: {albedoPath}");
                return;
            }

            AssetDatabase.ImportAsset(albedoPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(albedoPath) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spritePixelsPerUnit = WorldBackdropPpu;

            var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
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
            }

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        private static Material CreateOrUpdateLitMaterial()
        {
            string dir = Path.GetDirectoryName(LitMaterialPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(LitMaterialPath);
            var shader = Shader.Find("EndlessBattle/CampfireLit2D");
            if (shader == null)
            {
                Debug.LogWarning("[LoadingScreenBuilder] Could not find EndlessBattle/CampfireLit2D shader.");
                shader = Shader.Find("Sprites/Default");
            }

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, LitMaterialPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BgNormalSpritePath);
            if (normalTex != null)
            {
                mat.SetTexture("_NormalMap", normalTex);
            }

            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static void ConfigureSingleSprite(string assetPath, bool useNineSlice)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning($"[LoadingScreenBuilder] Missing sprite file: {assetPath}");
                return;
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spritePixelsPerUnit = DefaultPpu;

            if (useNineSlice)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                if (tex != null)
                {
                    // Vector4(left, bottom, right, top) — matches 48x16 LoadingBar_Frame (L=8, B=4, R=8, T=4)
                    int bx = Mathf.Clamp(tex.width / 6, 2, 12);
                    int by = Mathf.Clamp(tex.height / 4, 2, 12);
                    importer.spriteBorder = new Vector4(bx, by, bx, by);
                }
            }

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        private static void ConfigureIndicatorSpriteSheet(string assetPath, int expectedFrames)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning($"[LoadingScreenBuilder] Missing indicator sprite sheet: {assetPath}");
                return;
            }

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spritePixelsPerUnit = DefaultPpu;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);

            // Determine layout: horizontal strip (6x1) or grid (3x2)
            int cols = expectedFrames;
            int rows = 1;
            if (tex.width < tex.height * expectedFrames && tex.width % 3 == 0 && tex.height % 2 == 0)
            {
                cols = 3;
                rows = 2;
            }

            int cellW = tex.width / cols;
            int cellH = tex.height / rows;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider != null)
            {
                dataProvider.InitSpriteEditorDataProvider();

                var existing = dataProvider.GetSpriteRects();
                var existingIds = new Dictionary<string, GUID>(StringComparer.Ordinal);
                if (existing != null)
                {
                    foreach (var r in existing)
                    {
                        if (!string.IsNullOrEmpty(r.name))
                        {
                            existingIds[r.name] = r.spriteID;
                        }
                    }
                }

                var rects = new List<SpriteRect>(expectedFrames);
                int idx = 0;
                for (int row = 0; row < rows; row++)
                {
                    // Unity texture Y=0 is bottom, so row 0 from top is (rows - 1 - row)
                    int y = (rows - 1 - row) * cellH;
                    for (int col = 0; col < cols; col++)
                    {
                        if (idx >= expectedFrames) break;
                        string frameName = $"CampfireSword_{idx:D2}";
                        var rect = new SpriteRect
                        {
                            name = frameName,
                            rect = new Rect(col * cellW, y, cellW, cellH),
                            alignment = SpriteAlignment.Center,
                            pivot = new Vector2(0.5f, 0.5f),
                            spriteID = existingIds.TryGetValue(frameName, out var guid) ? guid : GUID.Generate()
                        };
                        rects.Add(rect);
                        idx++;
                    }
                }

                dataProvider.SetSpriteRects(rects.ToArray());
                dataProvider.Apply();
            }

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        private static Sprite[] LoadSortedSprites(string assetPath)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            return assets
                .OfType<Sprite>()
                .OrderBy(s => s.name, StringComparer.Ordinal)
                .ToArray();
        }

        private static LoadingScreenConfigSO CreateOrUpdateConfigAsset(
            Sprite bgSprite,
            Material litMat,
            Sprite barFrameSprite,
            Sprite barFillSprite,
            Sprite[] indicatorFrames,
            TMP_FontAsset tmpFont)
        {
            string dir = Path.GetDirectoryName(ConfigAssetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var config = AssetDatabase.LoadAssetAtPath<LoadingScreenConfigSO>(ConfigAssetPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<LoadingScreenConfigSO>();
                AssetDatabase.CreateAsset(config, ConfigAssetPath);
            }

            var so = new SerializedObject(config);
            so.FindProperty("fadeDuration").floatValue = 0.25f;
            so.FindProperty("startupMinDisplayTime").floatValue = 1.6f;
            so.FindProperty("transitionMinDisplayTime").floatValue = 0.45f;
            so.FindProperty("indicatorFps").floatValue = 8f;
            so.FindProperty("tipRotationInterval").floatValue = 3.0f;
            so.FindProperty("requireTapToContinue").boolValue = true;

            so.FindProperty("startupTitle").stringValue = "CHAINBOUND HERO";
            so.FindProperty("startupSubtitle").stringValue = "ENDLESS PIXEL";
            so.FindProperty("loadingLabelFormat").stringValue = "Đang tải... {0}%";
            so.FindProperty("tapToContinuePrompt").stringValue = "Nhấn bất kỳ để vào game";
            so.FindProperty("transitionLabel").stringValue = "Đang chuyển cảnh...";

            var tipsProp = so.FindProperty("tips");
            string[] defaultTips =
            {
                "Mẹo: Kết hợp trang bị cùng hệ nguyên tố để kích hoạt Cộng Hưởng Nguyên Tố!",
                "Mẹo: Mở Sổ Tay để nâng cấp Thiên Phú và sắp xếp lại Túi Đồ chiến đấu.",
                "Mẹo: Boss Phụ Bản rơi Chìa Khóa và Rương báu theo độ khó bạn chọn.",
                "Mẹo: Vũ khí nặng có thời gian hồi chiêu dài hơn nhưng sát thương bùng nổ."
            };
            tipsProp.arraySize = defaultTips.Length;
            for (int i = 0; i < defaultTips.Length; i++)
            {
                tipsProp.GetArrayElementAtIndex(i).stringValue = defaultTips[i];
            }

            so.FindProperty("startupBackground").objectReferenceValue = bgSprite;
            so.FindProperty("litBackdropMaterial").objectReferenceValue = litMat;
            so.FindProperty("barFrameSprite").objectReferenceValue = barFrameSprite;
            so.FindProperty("barFillSprite").objectReferenceValue = barFillSprite;

            var framesProp = so.FindProperty("indicatorFrames");
            framesProp.arraySize = indicatorFrames != null ? indicatorFrames.Length : 0;
            for (int i = 0; i < framesProp.arraySize; i++)
            {
                framesProp.GetArrayElementAtIndex(i).objectReferenceValue = indicatorFrames[i];
            }

            so.FindProperty("fontAsset").objectReferenceValue = tmpFont;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            return config;
        }

        private static void BuildOverlayPrefab(string prefabPath, LoadingScreenConfigSO config, TMP_FontAsset tmpFont)
        {
            PrefabBuilderUtility.CreateOrUpdatePrefab(prefabPath, go =>
            {
                go.name = "LoadingOverlay";
                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer >= 0) go.layer = uiLayer;

                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 999;

                var scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1080f, 1920f);
                scaler.matchWidthOrHeight = 0f;

                go.AddComponent<GraphicRaycaster>();

                var cg = go.AddComponent<CanvasGroup>();
                cg.alpha = 0f;
                cg.blocksRaycasts = false;
                cg.interactable = false;

                // 1. Startup Root (Campfire Rest BG + Logo + Progress Bar + Tips)
                var startupRoot = CreateUiChild("StartupRoot", go.transform, uiLayer);
                StretchFull(startupRoot.GetComponent<RectTransform>());

                var pillarBackdrop = CreateUiChild("PillarBackdrop", startupRoot.transform, uiLayer);
                StretchFull(pillarBackdrop.GetComponent<RectTransform>());
                var pillarImg = pillarBackdrop.AddComponent<Image>();
                pillarImg.color = new Color(0.03f, 0.035f, 0.05f, 1f);
                pillarImg.raycastTarget = true;

                var safeRoot = CreatePortraitSafeRoot(startupRoot.transform, uiLayer);
                safeRoot.gameObject.AddComponent<RectMask2D>();

                var bgGo = CreateUiChild("StartupBackground", safeRoot, uiLayer);
                StretchFull(bgGo.GetComponent<RectTransform>());
                var bgRawImg = bgGo.AddComponent<RawImage>();
                bgRawImg.color = Color.white;
                bgRawImg.raycastTarget = false;

                var bgFitter = bgGo.AddComponent<AspectRatioFitter>();
                bgFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                bgFitter.aspectRatio = 270f / 480f;

                var topScrim = CreateUiChild("TopScrim", safeRoot, uiLayer);
                SetAnchored(topScrim.GetComponent<RectTransform>(), 0f, 0.72f, 1f, 1f);
                var topScrimImg = topScrim.AddComponent<Image>();
                topScrimImg.color = new Color(0.04f, 0.04f, 0.07f, 0.42f);
                topScrimImg.raycastTarget = false;

                var bottomScrim = CreateUiChild("BottomScrim", safeRoot, uiLayer);
                SetAnchored(bottomScrim.GetComponent<RectTransform>(), 0.03f, 0.015f, 0.97f, 0.235f);
                var bottomScrimImg = bottomScrim.AddComponent<Image>();
                bottomScrimImg.color = new Color(0.03f, 0.04f, 0.07f, 0.86f);
                bottomScrimImg.raycastTarget = false;

                var logoSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LogoSpritePath);
                if (logoSprite != null)
                {
                    var logoGo = CreateUiChild("StartupLogo", safeRoot, uiLayer);
                    SetAnchored(logoGo.GetComponent<RectTransform>(), 0.04f, 0.71f, 0.96f, 0.97f);
                    var logoImg = logoGo.AddComponent<Image>();
                    logoImg.sprite = logoSprite;
                    logoImg.preserveAspect = true;
                    logoImg.color = Color.white;
                    logoImg.raycastTarget = false;
                }

                var titleTxt = CreateTmpChild("StartupTitle", safeRoot, config.StartupTitle, 84, TextAlignmentOptions.Center, new Color(1f, 0.88f, 0.38f), tmpFont, uiLayer);
                titleTxt.fontStyle = FontStyles.Bold;
                titleTxt.outlineWidth = 0.26f;
                titleTxt.outlineColor = new Color32(18, 10, 4, 255);
                SetAnchored(titleTxt.rectTransform, 0.04f, 0.82f, 0.96f, 0.93f);
                if (logoSprite != null) titleTxt.gameObject.SetActive(false);

                var subtitleTxt = CreateTmpChild("StartupSubtitle", safeRoot, config.StartupSubtitle, 44, TextAlignmentOptions.Center, new Color(0.96f, 0.90f, 0.76f), tmpFont, uiLayer);
                subtitleTxt.outlineWidth = 0.24f;
                subtitleTxt.outlineColor = new Color32(14, 10, 8, 255);
                SetAnchored(subtitleTxt.rectTransform, 0.08f, 0.76f, 0.92f, 0.83f);
                if (logoSprite != null) subtitleTxt.gameObject.SetActive(false);

                var percentTxt = CreateTmpChild("ProgressPercentText", safeRoot, "Đang tải... 0%", 52, TextAlignmentOptions.Center, new Color(1f, 0.95f, 0.82f), tmpFont, uiLayer);
                percentTxt.outlineWidth = 0.28f;
                percentTxt.outlineColor = new Color32(10, 8, 6, 255);
                SetAnchored(percentTxt.rectTransform, 0.06f, 0.166f, 0.94f, 0.228f);

                var barFrameGo = CreateUiChild("ProgressBarFrame", safeRoot, uiLayer);
                SetAnchored(barFrameGo.GetComponent<RectTransform>(), 0.08f, 0.114f, 0.92f, 0.162f);
                var barFrameImg = barFrameGo.AddComponent<Image>();
                barFrameImg.sprite = config.BarFrameSprite;
                barFrameImg.type = config.BarFrameSprite != null && config.BarFrameSprite.border != Vector4.zero
                    ? Image.Type.Sliced
                    : Image.Type.Simple;
                barFrameImg.color = Color.white;
                barFrameImg.raycastTarget = false;

                var barFillGo = CreateUiChild("ProgressBarFill", barFrameGo.transform, uiLayer);
                var fillRt = barFillGo.GetComponent<RectTransform>();
                fillRt.anchorMin = Vector2.zero;
                fillRt.anchorMax = Vector2.one;
                Vector4 border = config.BarFrameSprite != null ? config.BarFrameSprite.border : new Vector4(8f, 4f, 8f, 4f);
                float uiScale = 100f / DefaultPpu;
                fillRt.offsetMin = new Vector2(border.x * uiScale, border.y * uiScale);
                fillRt.offsetMax = new Vector2(-border.z * uiScale, -border.w * uiScale);
                var barFillImg = barFillGo.AddComponent<Image>();
                barFillImg.sprite = config.BarFillSprite;
                barFillImg.type = Image.Type.Filled;
                barFillImg.fillMethod = Image.FillMethod.Horizontal;
                barFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
                barFillImg.fillAmount = 0f;
                barFillImg.color = Color.white;
                barFillImg.raycastTarget = false;

                var tipTxt = CreateTmpChild("TipText", safeRoot, string.Empty, 44, TextAlignmentOptions.Center, new Color(0.96f, 0.93f, 0.85f), tmpFont, uiLayer);
                tipTxt.textWrappingMode = TextWrappingModes.Normal;
                tipTxt.lineSpacing = 10f;
                tipTxt.outlineWidth = 0.26f;
                tipTxt.outlineColor = new Color32(10, 10, 14, 255);
                SetAnchored(tipTxt.rectTransform, 0.05f, 0.020f, 0.95f, 0.110f);

                // 2. In-Game Transition Root (Fade + Centered Card + Animated CampfireSword Indicator)
                var transitionRoot = CreateUiChild("TransitionRoot", go.transform, uiLayer);
                StretchFull(transitionRoot.GetComponent<RectTransform>());

                var transitionBg = CreateUiChild("TransitionBackdrop", transitionRoot.transform, uiLayer);
                StretchFull(transitionBg.GetComponent<RectTransform>());
                var transitionBgImg = transitionBg.AddComponent<Image>();
                transitionBgImg.color = new Color(0.03f, 0.04f, 0.07f, 0.96f);
                transitionBgImg.raycastTarget = true;

                var transSafeRoot = CreatePortraitSafeRoot(transitionRoot.transform, uiLayer);

                var transitionCard = CreateUiChild("TransitionCard", transSafeRoot, uiLayer);
                SetAnchored(transitionCard.GetComponent<RectTransform>(), 0.14f, 0.35f, 0.86f, 0.65f);
                var cardImg = transitionCard.AddComponent<Image>();
                cardImg.color = new Color(0.05f, 0.06f, 0.10f, 0.94f);
                cardImg.raycastTarget = false;
                var cardOutline = transitionCard.AddComponent<Outline>();
                cardOutline.effectColor = new Color(0.45f, 0.34f, 0.20f, 0.90f);
                cardOutline.effectDistance = new Vector2(4f, -4f);

                var indicatorGo = CreateUiChild("CampfireSwordIndicator", transitionCard.transform, uiLayer);
                var indRt = indicatorGo.GetComponent<RectTransform>();
                indRt.anchorMin = new Vector2(0.5f, 0.62f);
                indRt.anchorMax = new Vector2(0.5f, 0.62f);
                indRt.pivot = new Vector2(0.5f, 0.5f);
                indRt.sizeDelta = new Vector2(240f, 240f);
                var indicatorImg = indicatorGo.AddComponent<Image>();
                if (config.IndicatorFrames != null && config.IndicatorFrames.Length > 0)
                {
                    indicatorImg.sprite = config.IndicatorFrames[0];
                }
                indicatorImg.preserveAspect = true;
                indicatorImg.raycastTarget = false;

                var transLabelTxt = CreateTmpChild("TransitionLabel", transitionCard.transform, config.TransitionLabel, 54, TextAlignmentOptions.Center, new Color(0.98f, 0.92f, 0.78f), tmpFont, uiLayer);
                transLabelTxt.outlineWidth = 0.28f;
                transLabelTxt.outlineColor = new Color32(10, 8, 6, 255);
                SetAnchored(transLabelTxt.rectTransform, 0.06f, 0.08f, 0.94f, 0.34f);

                startupRoot.SetActive(false);
                transitionRoot.SetActive(false);

                // Wire CampfireBackdropRig & SceneTransitionManager via SerializedObject
                var rig = go.AddComponent<CampfireBackdropRig>();
                var rigSo = new SerializedObject(rig);
                rigSo.FindProperty("targetRawImage").objectReferenceValue = bgRawImg;
                rigSo.FindProperty("targetAspectFitter").objectReferenceValue = bgFitter;
                rigSo.FindProperty("backdropAlbedoSprite").objectReferenceValue = config.StartupBackground;
                rigSo.FindProperty("litSpriteMaterial").objectReferenceValue = config.LitBackdropMaterial;
                rigSo.ApplyModifiedPropertiesWithoutUndo();

                var mgr = go.AddComponent<SceneTransitionManager>();
                var so = new SerializedObject(mgr);
                so.FindProperty("config").objectReferenceValue = config;
                so.FindProperty("overlayCanvasGroup").objectReferenceValue = cg;
                so.FindProperty("startupRoot").objectReferenceValue = startupRoot;
                so.FindProperty("transitionRoot").objectReferenceValue = transitionRoot;
                so.FindProperty("campfireBackdropRig").objectReferenceValue = rig;
                so.FindProperty("startupBackgroundRawImage").objectReferenceValue = bgRawImg;
                so.FindProperty("startupBackgroundAspectFitter").objectReferenceValue = bgFitter;
                so.FindProperty("startupTitleText").objectReferenceValue = titleTxt;
                so.FindProperty("startupSubtitleText").objectReferenceValue = subtitleTxt;
                so.FindProperty("progressBarFrameImage").objectReferenceValue = barFrameImg;
                so.FindProperty("progressBarFillImage").objectReferenceValue = barFillImg;
                so.FindProperty("progressPercentText").objectReferenceValue = percentTxt;
                so.FindProperty("tipText").objectReferenceValue = tipTxt;
                so.FindProperty("transitionBackdropImage").objectReferenceValue = transitionBgImg;
                so.FindProperty("transitionIndicatorImage").objectReferenceValue = indicatorImg;
                so.FindProperty("transitionLabelText").objectReferenceValue = transLabelTxt;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static void EnsureMainMenuStartScene()
        {
            var scenes = new List<EditorBuildSettingsScene>();
            if (File.Exists(MainMenuScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(MainMenuScenePath, true));
            }
            if (File.Exists(GameplayScenePath))
            {
                scenes.Add(new EditorBuildSettingsScene(GameplayScenePath, true));
            }
            if (scenes.Count > 0)
            {
                EditorBuildSettings.scenes = scenes.ToArray();
            }

            var mainMenuAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScenePath);
            if (mainMenuAsset != null)
            {
                EditorSceneManager.playModeStartScene = mainMenuAsset;
            }
        }

        private static GameObject CreateUiChild(string name, Transform parent, int uiLayer)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (uiLayer >= 0) go.layer = uiLayer;
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Transform CreatePortraitSafeRoot(Transform parent, int uiLayer)
        {
            var safe = CreateUiChild("PortraitSafeRoot", parent, uiLayer);
            var rt = safe.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(1080f, 0f);
            return safe.transform;
        }

        private static TextMeshProUGUI CreateTmpChild(
            string name,
            Transform parent,
            string text,
            float fontSize,
            TextAlignmentOptions alignment,
            Color color,
            TMP_FontAsset font,
            int uiLayer)
        {
            var go = CreateUiChild(name, parent, uiLayer);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.enableAutoSizing = false;
            tmp.fontSize = fontSize;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.raycastTarget = false;
            tmp.rectTransform.localScale = Vector3.one;
            if (font != null) tmp.font = font;
            return tmp;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetAnchored(RectTransform rt, float minX, float minY, float maxX, float maxY)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
#endif
