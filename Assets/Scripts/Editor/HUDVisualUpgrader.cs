#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.UI.HUD;

namespace EndlessBattle.EditorTools
{
    /// <summary>
    /// Configures the 5 Obsidian & Gold Trim HUD sprites and applies them cleanly via SerializedObject
    /// to EquipmentChainSlotUI.prefab, HUDCanvas.prefab, Gameplay.unity, and MainMenu.unity.
    /// </summary>
    public static class HUDVisualUpgrader
    {
        private const string HudSpritesDir = "Assets/Sprites/UI/HUD";
        private const string ChainLinkPath = HudSpritesDir + "/HUD_ChainLink.png";
        private const string PanelObsidianPath = HudSpritesDir + "/HUD_Panel_Obsidian.png";
        private const string SlotFramePath = HudSpritesDir + "/HUD_Slot_Frame.png";
        private const string BarFramePath = HudSpritesDir + "/HUD_Bar_Frame.png";
        private const string BarFillWhitePath = HudSpritesDir + "/HUD_Bar_Fill_White.png";

        private const string ChainSlotPrefabPath = "Assets/Prefabs/UI/EquipmentChainSlotUI.prefab";
        private const string HudCanvasPrefabPath = "Assets/Prefabs/UI/HUDCanvas.prefab";
        private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";

        private const float DefaultPpu = 32f;

        private static readonly Color HpFillColor = new Color(0.86f, 0.24f, 0.24f, 1f);
        private static readonly Color ShieldFillColor = new Color(0.28f, 0.78f, 0.96f, 1f);
        private static readonly Color ExpFillColor = new Color(0.90f, 0.64f, 0.16f, 1f);
        private static readonly Color CastFillColor = new Color(0.28f, 0.82f, 1f, 1f);

        [MenuItem("EndlessBattle/Upgrade HUD Visuals")]
        public static void UpgradeAll()
        {
            ConfigureHudSprite(ChainLinkPath, Vector4.zero);
            ConfigureHudSprite(PanelObsidianPath, new Vector4(10, 10, 10, 10)); // L=10, B=10, R=10, T=10
            ConfigureHudSprite(SlotFramePath, new Vector4(6, 6, 6, 6));         // L=6, B=6, R=6, T=6
            ConfigureHudSprite(BarFramePath, new Vector4(6, 4, 6, 4));          // L=6, B=4, R=6, T=4
            ConfigureHudSprite(BarFillWhitePath, Vector4.zero);

            AssetDatabase.Refresh();

            var chainLink = AssetDatabase.LoadAssetAtPath<Sprite>(ChainLinkPath);
            var panelObsidian = AssetDatabase.LoadAssetAtPath<Sprite>(PanelObsidianPath);
            var slotFrame = AssetDatabase.LoadAssetAtPath<Sprite>(SlotFramePath);
            var barFrame = AssetDatabase.LoadAssetAtPath<Sprite>(BarFramePath);
            var barFillWhite = AssetDatabase.LoadAssetAtPath<Sprite>(BarFillWhitePath);

            UpgradeChainSlotPrefab(chainLink, slotFrame);
            UpgradeHudCanvasPrefab(panelObsidian, barFrame, barFillWhite);

            UpgradeScene(GameplayScenePath, panelObsidian, barFrame, barFillWhite, isGameplay: true);
            UpgradeScene(MainMenuScenePath, panelObsidian, barFrame, barFillWhite, isGameplay: false);

            EnsureMainMenuStartScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[HUDVisualUpgrader] UpgradeAll complete (Obsidian & Gold HUD + Floating Equipment Chain).");
        }

        private static void ConfigureHudSprite(string assetPath, Vector4 nineSliceBorder)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogWarning($"[HUDVisualUpgrader] Missing HUD sprite: {assetPath}");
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
            importer.spriteBorder = nineSliceBorder;

            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        private static void UpgradeChainSlotPrefab(Sprite chainLink, Sprite slotFrame)
        {
            if (!File.Exists(ChainSlotPrefabPath))
            {
                Debug.LogWarning($"[HUDVisualUpgrader] Missing prefab: {ChainSlotPrefabPath}");
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(ChainSlotPrefabPath);
            try
            {
                var comp = root.GetComponent<EquipmentChainSlotUI>();
                if (comp != null)
                {
                    var so = new SerializedObject(comp);
                    var frameImg = so.FindProperty("frameImage").objectReferenceValue as Image;
                    if (frameImg != null && slotFrame != null)
                    {
                        frameImg.sprite = slotFrame;
                        frameImg.type = Image.Type.Sliced;
                        frameImg.color = Color.white;
                        EditorUtility.SetDirty(frameImg);
                    }

                    var connectorImg = so.FindProperty("connectorLineRight").objectReferenceValue as Image;
                    if (connectorImg != null && chainLink != null)
                    {
                        connectorImg.sprite = chainLink;
                        connectorImg.type = Image.Type.Simple;
                        connectorImg.preserveAspect = false;
                        connectorImg.color = Color.white;
                        connectorImg.raycastTarget = false;
                        var lrt = connectorImg.rectTransform;
                        lrt.anchorMin = new Vector2(1f, 0.5f);
                        lrt.anchorMax = new Vector2(1f, 0.5f);
                        lrt.pivot = new Vector2(0f, 0.5f);
                        lrt.anchoredPosition = new Vector2(-4f, 0f);
                        lrt.sizeDelta = new Vector2(46f, 24f);
                        connectorImg.transform.SetAsFirstSibling();
                        EditorUtility.SetDirty(connectorImg);
                    }

                    var cdTxt = so.FindProperty("cooldownText").objectReferenceValue as TextMeshProUGUI;
                    if (cdTxt != null)
                    {
                        cdTxt.fontSize = 22f;
                        cdTxt.fontStyle = FontStyles.Bold;
                        cdTxt.alignment = TextAlignmentOptions.Bottom;
                        cdTxt.outlineWidth = 0.28f;
                        cdTxt.outlineColor = new Color32(8, 6, 4, 255);
                        var crt = cdTxt.rectTransform;
                        crt.anchorMin = new Vector2(0f, 0f);
                        crt.anchorMax = new Vector2(1f, 0.45f);
                        crt.offsetMin = new Vector2(2f, 2f);
                        crt.offsetMax = new Vector2(-2f, 0f);
                        EditorUtility.SetDirty(cdTxt);
                    }

                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(comp);
                }

                PrefabUtility.SaveAsPrefabAsset(root, ChainSlotPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void UpgradeHudCanvasPrefab(Sprite panelObsidian, Sprite barFrame, Sprite barFillWhite)
        {
            if (!File.Exists(HudCanvasPrefabPath))
            {
                Debug.LogWarning($"[HUDVisualUpgrader] Missing prefab: {HudCanvasPrefabPath}");
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(HudCanvasPrefabPath);
            try
            {
                ApplyHudVisualsToHierarchy(root.transform, panelObsidian, barFrame, barFillWhite);
                PrefabUtility.SaveAsPrefabAsset(root, HudCanvasPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void UpgradeScene(string scenePath, Sprite panelObsidian, Sprite barFrame, Sprite barFillWhite, bool isGameplay)
        {
            if (!File.Exists(scenePath)) return;

            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            bool modified = false;

            if (isGameplay)
            {
                var battleHuds = Object.FindObjectsByType<BattleHUD>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var hud in battleHuds)
                {
                    ApplyHudVisualsToHierarchy(hud.transform, panelObsidian, barFrame, barFillWhite);
                    modified = true;
                }
            }
            else
            {
                // Keep MainMenu clean; apply obsidian bar frame/fill to volume slider if present
                var sliders = Object.FindObjectsByType<Slider>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var slider in sliders)
                {
                    ApplySliderSprites(slider, barFrame, barFillWhite, ExpFillColor);
                    modified = true;
                }
            }

            if (modified)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        private static void ApplyHudVisualsToHierarchy(Transform root, Sprite panelObsidian, Sprite barFrame, Sprite barFillWhite)
        {
            // 1. TopStatusStrip -> Obsidian & Gold panel
            var topStrip = FindDeepChild(root, "TopStatusStrip");
            if (topStrip != null && panelObsidian != null)
            {
                var img = topStrip.GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = panelObsidian;
                    img.type = Image.Type.Sliced;
                    img.color = Color.white;
                    EditorUtility.SetDirty(img);
                }

                ApplySliderSprites(FindDeepChild(topStrip, "HeroHpSlider")?.GetComponent<Slider>(), barFrame, barFillWhite, HpFillColor);
                ApplySliderSprites(FindDeepChild(topStrip, "HeroShieldSlider")?.GetComponent<Slider>(), barFrame, barFillWhite, ShieldFillColor);
                ApplySliderSprites(FindDeepChild(topStrip, "ExpSlider")?.GetComponent<Slider>(), barFrame, barFillWhite, ExpFillColor);

                ApplyCrispBarText(FindDeepChild(topStrip, "HeroHpText")?.GetComponent<TextMeshProUGUI>());
                ApplyCrispBarText(FindDeepChild(topStrip, "ExpText")?.GetComponent<TextMeshProUGUI>());
            }

            // 1b. Cover thin bottom-edge clear-color blue strip cleanly behind HUD buttons
            var safeRoot = FindDeepChild(root, "PortraitSafeRoot") ?? root;
            var existingFooter = safeRoot.Find("BottomEdgeFiller");
            GameObject footerGo;
            if (existingFooter != null)
            {
                footerGo = existingFooter.gameObject;
            }
            else
            {
                footerGo = new GameObject("BottomEdgeFiller", typeof(RectTransform), typeof(Image));
                footerGo.layer = safeRoot.gameObject.layer;
                footerGo.transform.SetParent(safeRoot, false);
            }
            var frt = footerGo.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(1f, 0.032f);
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            var fimg = footerGo.GetComponent<Image>();
            fimg.color = new Color(0.11f, 0.09f, 0.07f, 1f);
            fimg.raycastTarget = false;
            footerGo.transform.SetAsFirstSibling();
            EditorUtility.SetDirty(footerGo);

            // 2. EquipmentChainHUD -> Remove gray backdrop box & widen spacing to 32px so chains shine
            var chainHudObj = FindDeepChild(root, "EquipmentChainHUD");
            if (chainHudObj != null)
            {
                var bgImg = chainHudObj.GetComponent<Image>();
                if (bgImg != null)
                {
                    bgImg.color = new Color(0f, 0f, 0f, 0f);
                    bgImg.raycastTarget = false;
                    bgImg.enabled = false;
                    EditorUtility.SetDirty(bgImg);
                }

                var chainHud = chainHudObj.GetComponent<EquipmentChainHUD>();
                if (chainHud != null)
                {
                    var so = new SerializedObject(chainHud);
                    var hProp = so.FindProperty("slotHorizontalSpacing");
                    var vProp = so.FindProperty("slotVerticalSpacing");
                    if (hProp != null) hProp.floatValue = 38f;
                    if (vProp != null) vProp.floatValue = 12f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(chainHud);
                }

                var container = FindDeepChild(chainHudObj, "ChainSlotsContainer");
                if (container != null)
                {
                    var grid = container.GetComponent<GridLayoutGroup>();
                    if (grid != null)
                    {
                        grid.spacing = new Vector2(38f, 12f);
                        EditorUtility.SetDirty(grid);
                    }
                }
            }

            // 3. CastProgressBar -> Obsidian & Gold panel + Cast cyan bar
            var castBarObj = FindDeepChild(root, "CastProgressBar");
            if (castBarObj != null)
            {
                var img = castBarObj.GetComponent<Image>();
                if (img != null && panelObsidian != null)
                {
                    img.sprite = panelObsidian;
                    img.type = Image.Type.Sliced;
                    img.color = Color.white;
                    EditorUtility.SetDirty(img);
                }

                ApplySliderSprites(FindDeepChild(castBarObj, "CastSlider")?.GetComponent<Slider>(), barFrame, barFillWhite, CastFillColor);
            }
        }

        private static void ApplyCrispBarText(TextMeshProUGUI tmp)
        {
            if (tmp == null) return;
            tmp.fontStyle = FontStyles.Bold;
            tmp.outlineWidth = 0.28f;
            tmp.outlineColor = new Color32(8, 6, 4, 255);
            EditorUtility.SetDirty(tmp);
        }

        private static void ApplySliderSprites(Slider slider, Sprite barFrame, Sprite barFillWhite, Color fillColor)
        {
            if (slider == null) return;

            var bg = slider.transform.Find("Background")?.GetComponent<Image>();
            if (bg != null && barFrame != null)
            {
                bg.sprite = barFrame;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white;
                EditorUtility.SetDirty(bg);
            }

            if (slider.fillRect != null)
            {
                var fillImg = slider.fillRect.GetComponent<Image>();
                if (fillImg != null && barFillWhite != null)
                {
                    fillImg.sprite = barFillWhite;
                    fillImg.type = Image.Type.Simple;
                    fillImg.color = fillColor;
                    EditorUtility.SetDirty(fillImg);
                }
            }
        }

        private static void EnsureMainMenuStartScene()
        {
            var mainMenuAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScenePath);
            if (mainMenuAsset != null)
            {
                EditorSceneManager.playModeStartScene = mainMenuAsset;
            }
        }

        private static Transform FindDeepChild(Transform parent, string targetName)
        {
            if (parent == null) return null;
            if (parent.name == targetName) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                var found = FindDeepChild(parent.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
#endif
