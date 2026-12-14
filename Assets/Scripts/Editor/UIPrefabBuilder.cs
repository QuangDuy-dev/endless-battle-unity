#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Visuals;
using EndlessBattle.UI.Common;
using EndlessBattle.UI.Floating;
using EndlessBattle.UI.HUD;
using EndlessBattle.UI.Inventory;
using EndlessBattle.UI.Talents;
using EndlessBattle.UI.Windows;

namespace EndlessBattle.EditorTools
{
    public static class UIPrefabBuilder
    {
        private const string UiSpritesRoot = "Assets/Sprites/UI";
        private const string ForestSpritesRoot = "Assets/Sprites/Background/Forest";
        private const string FontTtfPath = "Assets/Fonts/boldpixels.ttf";
        private const string TmpFontAssetPath = "Assets/Fonts/BoldPixels_TMP.asset";

        private const string ElementRegistryAssetPath = "Assets/Data/Visuals/ElementVisualRegistry.asset";
        private static TMP_FontAsset _boldPixelsTmp;
        private static ElementVisualRegistrySO _elementRegistry;

        private static ElementVisualRegistrySO EnsureElementVisualRegistry()
        {
            if (_elementRegistry != null) return _elementRegistry;
            string dir = Path.GetDirectoryName(ElementRegistryAssetPath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            var reg = AssetDatabase.LoadAssetAtPath<ElementVisualRegistrySO>(ElementRegistryAssetPath);
            if (reg == null)
            {
                reg = ScriptableObject.CreateInstance<ElementVisualRegistrySO>();
                AssetDatabase.CreateAsset(reg, ElementRegistryAssetPath);
            }

            reg.SetEntries(new List<ElementVisualEntry>
            {
                new ElementVisualEntry { element = ElementalType.Fire, displayName = "Hỏa", icon = LoadUiSprite("Elements/elem_fire.png"), tintColor = new Color(1f, 0.48f, 0.24f, 1f) },
                new ElementVisualEntry { element = ElementalType.Water, displayName = "Thủy", icon = LoadUiSprite("Elements/elem_water.png"), tintColor = new Color(0.38f, 0.80f, 1f, 1f) },
                new ElementVisualEntry { element = ElementalType.Earth, displayName = "Thổ", icon = LoadUiSprite("Elements/elem_earth.png"), tintColor = new Color(0.86f, 0.66f, 0.36f, 1f) },
                new ElementVisualEntry { element = ElementalType.Lightning, displayName = "Lôi", icon = LoadUiSprite("Elements/elem_lightning.png"), tintColor = new Color(1f, 0.88f, 0.32f, 1f) },
                new ElementVisualEntry { element = ElementalType.Nature, displayName = "Mộc", icon = LoadUiSprite("Elements/elem_nature.png"), tintColor = new Color(0.46f, 0.90f, 0.44f, 1f) },
            });

            EditorUtility.SetDirty(reg);
            AssetDatabase.SaveAssets();
            _elementRegistry = reg;
            return reg;
        }

        private static ElementBadgeStripUI CreateElementBadgeStrip(Transform parent, string name, bool showLabels, int maxVisible, float iconSize, float fontSize)
        {
            var go = CreateUiChild(name, parent);
            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = showLabels ? 6f : 2f;
            hlg.childAlignment = showLabels ? TextAnchor.MiddleLeft : TextAnchor.UpperRight;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var strip = go.AddComponent<ElementBadgeStripUI>();
            var so = new SerializedObject(strip);
            so.FindProperty("registry").objectReferenceValue = EnsureElementVisualRegistry();
            so.FindProperty("badgeContainer").objectReferenceValue = go.transform;
            so.FindProperty("maxVisibleBadges").intValue = maxVisible;
            so.FindProperty("showLabels").boolValue = showLabels;
            so.FindProperty("iconSize").floatValue = iconSize;
            so.FindProperty("labelFontSize").floatValue = fontSize;
            so.FindProperty("badgeFont").objectReferenceValue = _boldPixelsTmp;
            so.ApplyModifiedPropertiesWithoutUndo();
            return strip;
        }

        [MenuItem("EndlessBattle/Build UI Prefabs")]
        public static void BuildPrefab()
        {
            TagManagerHelper.EnsureLayerExists("UI");
            ConfigureAllUiTextureImporters();
            ConfigureForestTextureImporters();

            _boldPixelsTmp = EnsureBoldPixelsTmpFont();

            var slotPrefab = BuildEquipmentSlotPrefab();
            var chainSlotPrefab = BuildEquipmentChainSlotPrefab();
            var queueIconPrefab = BuildQueueIconPrefab();
            var pixelFxNumPrefab = BuildPixelFxFloatingNumberPrefab();
            var floatingTextPrefab = BuildFloatingDamageTextPrefab();
            BuildEntityHealthBarPrefab();

            BuildHudCanvasPrefab(slotPrefab, chainSlotPrefab, queueIconPrefab, pixelFxNumPrefab, floatingTextPrefab);
            BuildMainMenuCanvasPrefab();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[UIPrefabBuilder] Successfully built Portrait 9:16 UI prefabs & BoldPixels_TMP.");
        }

        private static TMP_FontAsset EnsureBoldPixelsTmpFont()
        {
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontAssetPath);
            if (existing != null && existing.material != null && existing.atlasTexture != null)
            {
                existing.atlasTexture.filterMode = FilterMode.Point;
                return existing;
            }

            var ttf = AssetDatabase.LoadAssetAtPath<Font>(FontTtfPath);
            if (ttf == null)
            {
                Debug.LogWarning($"[UIPrefabBuilder] Could not find {FontTtfPath}; falling back to default TMP font.");
                return TMP_Settings.defaultFontAsset;
            }

            if (existing != null)
            {
                AssetDatabase.DeleteAsset(TmpFontAssetPath);
            }

            var tmpFont = TMP_FontAsset.CreateFontAsset(
                ttf,
                32,
                4,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true);

            if (tmpFont == null)
            {
                Debug.LogWarning("[UIPrefabBuilder] Failed to create TMP_FontAsset from boldpixels.ttf.");
                return TMP_Settings.defaultFontAsset;
            }

            tmpFont.name = "BoldPixels_TMP";
            AssetDatabase.CreateAsset(tmpFont, TmpFontAssetPath);

            if (tmpFont.atlasTexture != null)
            {
                tmpFont.atlasTexture.name = "BoldPixels_TMP Atlas";
                tmpFont.atlasTexture.filterMode = FilterMode.Point;
                AssetDatabase.AddObjectToAsset(tmpFont.atlasTexture, tmpFont);
            }
            if (tmpFont.material != null)
            {
                tmpFont.material.name = "BoldPixels_TMP Material";
                AssetDatabase.AddObjectToAsset(tmpFont.material, tmpFont);
            }

            EditorUtility.SetDirty(tmpFont);
            AssetDatabase.SaveAssets();
            return tmpFont;
        }

        private static void ConfigureAllUiTextureImporters()
        {
            if (!Directory.Exists(UiSpritesRoot)) return;

            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { UiSpritesRoot });
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
                if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
                if (Mathf.Abs(importer.spritePixelsPerUnit - 32f) > 0.01f) { importer.spritePixelsPerUnit = 32f; changed = true; }

                Vector4 desiredBorder = GetNineSliceBorder(Path.GetFileNameWithoutExtension(path));
                if (desiredBorder != Vector4.zero && importer.spriteBorder != desiredBorder)
                {
                    importer.spriteBorder = desiredBorder;
                    changed = true;
                }

                if (changed) importer.SaveAndReimport();
            }
        }

        private static void ConfigureForestTextureImporters()
        {
            if (!Directory.Exists(ForestSpritesRoot)) return;

            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ForestSpritesRoot });
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);

                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
                if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
                if (Mathf.Abs(importer.spritePixelsPerUnit - 32f) > 0.01f) { importer.spritePixelsPerUnit = 32f; changed = true; }
                if (settings.spriteMeshType != SpriteMeshType.FullRect)
                {
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    importer.SetTextureSettings(settings);
                    changed = true;
                }

                if (changed) importer.SaveAndReimport();
            }
        }

        private static Vector4 GetNineSliceBorder(string fileName)
        {
            if (fileName.StartsWith("UI_Flat_Frame0")) return new Vector4(8, 8, 8, 8);
            if (fileName.StartsWith("UI_Flat_FrameSlot")) return new Vector4(4, 4, 4, 4);
            if (fileName.StartsWith("UI_Flat_Banner")) return new Vector4(6, 4, 6, 4);
            if (fileName.StartsWith("UI_Flat_Bar0")) return new Vector4(4, 2, 4, 2);
            if (fileName.StartsWith("UI_Flat_BarFill")) return new Vector4(2, 1, 2, 1);
            if (fileName.StartsWith("UI_Flat_Button01") || fileName.StartsWith("UI_Flat_Button02")) return new Vector4(4, 4, 4, 4);
            if (fileName.StartsWith("UI_TravelBook_Popup") || fileName.StartsWith("UI_TravelBook_Slot")) return new Vector4(6, 6, 6, 6);
            if (fileName.StartsWith("UI_TravelBook_Frame0")) return new Vector4(8, 8, 8, 8);
            return Vector4.zero;
        }

        private static Sprite LoadUiSprite(string relativePath)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{UiSpritesRoot}/{relativePath}");
        }

        private static EquipmentSlotUI BuildEquipmentSlotPrefab()
        {
            var fallback = LoadUiSprite("Items/sword1.png");
            var prefab = PrefabBuilderUtility.CreateOrUpdatePrefab("Assets/Prefabs/UI/EquipmentSlotUI.prefab", go =>
            {
                go.name = "EquipmentSlotUI";
                go.layer = LayerMask.NameToLayer("UI");
                var rt = go.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(64, 64);

                var bg = go.AddComponent<Image>();
                bg.sprite = LoadUiSprite("Panels/UI_TravelBook_Slot01a.png") ?? LoadUiSprite("Panels/UI_Flat_FrameSlot01a.png");
                bg.type = Image.Type.Sliced;

                var btn = go.AddComponent<Button>();
                btn.targetGraphic = bg;

                var borderGo = CreateUiChild("ElementBorder", go.transform);
                StretchFull(borderGo.GetComponent<RectTransform>(), 2);
                var borderImg = borderGo.AddComponent<Image>();
                borderImg.sprite = LoadUiSprite("Panels/UI_Flat_FrameSlot01b.png");
                borderImg.type = Image.Type.Sliced;
                borderImg.color = new Color(0.35f, 0.35f, 0.4f, 0.7f);

                var iconGo = CreateUiChild("Icon", go.transform);
                StretchFull(iconGo.GetComponent<RectTransform>(), 8);
                var iconImg = iconGo.AddComponent<Image>();
                iconImg.preserveAspect = true;
                iconGo.SetActive(false);

                var selectGo = CreateUiChild("SelectedHighlight", go.transform);
                StretchFull(selectGo.GetComponent<RectTransform>(), 0);
                var selectImg = selectGo.AddComponent<Image>();
                selectImg.sprite = LoadUiSprite("Panels/UI_TravelBook_FrameSelect01a.png") ?? LoadUiSprite("Panels/UI_Flat_FrameSlot02c.png");
                selectImg.type = Image.Type.Sliced;
                selectImg.color = new Color(1f, 0.85f, 0.2f, 0.95f);
                selectGo.SetActive(false);

                var lvlText = CreateTmpChild("LevelText", go.transform, "", 16, TextAlignmentOptions.BottomLeft, Color.yellow);
                lvlText.fontStyle = FontStyles.Bold;
                lvlText.outlineWidth = 0.30f;
                lvlText.outlineColor = new Color32(10, 10, 14, 255);
                SetAnchored(lvlText.rectTransform, 0.04f, 0.02f, 0.44f, 0.44f);

                var elemStrip = CreateElementBadgeStrip(go.transform, "ElementBadges", showLabels: false, maxVisible: 3, iconSize: 13f, fontSize: 11f);
                SetAnchored(elemStrip.GetComponent<RectTransform>(), 0.04f, 0.58f, 0.96f, 0.96f);

                var weightBadgeGo = CreateUiChild("WeightBadge", go.transform);
                SetAnchored(weightBadgeGo.GetComponent<RectTransform>(), 0.32f, 0.00f, 1.00f, 0.45f);
                var weightBadgeImg = weightBadgeGo.AddComponent<Image>();
                weightBadgeImg.color = new Color(0.06f, 0.04f, 0.03f, 0.96f);
                weightBadgeImg.raycastTarget = false;

                var weightText = CreateTmpChild("WeightText", weightBadgeGo.transform, "", 22, TextAlignmentOptions.Center, new Color(1f, 0.91f, 0.40f, 1f));
                weightText.fontStyle = FontStyles.Bold;
                weightText.enableAutoSizing = true;
                weightText.fontSizeMin = 15;
                weightText.fontSizeMax = 24;
                weightText.outlineWidth = 0.16f;
                weightText.outlineColor = new Color32(10, 8, 6, 255);
                StretchFull(weightText.rectTransform, 0);
                weightBadgeGo.SetActive(false);

                var slotComp = go.AddComponent<EquipmentSlotUI>();
                var so = new SerializedObject(slotComp);
                so.FindProperty("backgroundImage").objectReferenceValue = bg;
                so.FindProperty("iconImage").objectReferenceValue = iconImg;
                so.FindProperty("elementBorderImage").objectReferenceValue = borderImg;
                so.FindProperty("selectedHighlight").objectReferenceValue = selectImg;
                so.FindProperty("fallbackItemSprite").objectReferenceValue = fallback;
                so.FindProperty("levelText").objectReferenceValue = lvlText;
                so.FindProperty("weightBadgeRoot").objectReferenceValue = weightBadgeGo;
                so.FindProperty("weightText").objectReferenceValue = weightText;
                so.FindProperty("elementBadgeStrip").objectReferenceValue = elemStrip;
                so.FindProperty("actionButton").objectReferenceValue = btn;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            return prefab.GetComponent<EquipmentSlotUI>();
        }

        private static EquipmentChainSlotUI BuildEquipmentChainSlotPrefab()
        {
            var prefab = PrefabBuilderUtility.CreateOrUpdatePrefab("Assets/Prefabs/UI/EquipmentChainSlotUI.prefab", go =>
            {
                go.name = "EquipmentChainSlotUI";
                go.layer = LayerMask.NameToLayer("UI");
                var rt = go.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(110, 110);

                // Connector Line to the right (□—□)
                var lineGo = CreateUiChild("ConnectorLineRight", go.transform);
                var lineRt = lineGo.GetComponent<RectTransform>();
                lineRt.anchorMin = new Vector2(1f, 0.42f);
                lineRt.anchorMax = new Vector2(1f, 0.58f);
                lineRt.pivot = new Vector2(0f, 0.5f);
                lineRt.anchoredPosition = Vector2.zero;
                lineRt.sizeDelta = new Vector2(36f, 14f);
                var lineImg = lineGo.AddComponent<Image>();
                lineImg.sprite = LoadUiSprite("Panels/UI_TravelBook_Line01a.png");
                lineImg.color = new Color(0.95f, 0.85f, 0.65f, 0.9f);

                // Frame
                var frameImg = go.AddComponent<Image>();
                frameImg.sprite = LoadUiSprite("Panels/UI_TravelBook_Slot01a.png") ?? LoadUiSprite("Panels/UI_Flat_FrameSlot01a.png");
                frameImg.type = Image.Type.Sliced;

                // Element border
                var borderGo = CreateUiChild("ElementBorder", go.transform);
                StretchFull(borderGo.GetComponent<RectTransform>(), 3);
                var borderImg = borderGo.AddComponent<Image>();
                borderImg.sprite = LoadUiSprite("Panels/UI_Flat_FrameSlot01b.png");
                borderImg.type = Image.Type.Sliced;

                // Acting Highlight (Crisp 4px hollow glowing pixel frame BEHIND icon — 100% transparent interior!)
                var actGo = CreateUiChild("ActingHighlight", go.transform);
                StretchFull(actGo.GetComponent<RectTransform>(), -4);
                var actImg = actGo.AddComponent<Image>();
                actImg.sprite = EnsureHollowGlowBorderSprite();
                actImg.type = Image.Type.Sliced;
                actImg.fillCenter = false;
                actImg.color = new Color(1f, 0.90f, 0.28f, 1f);
                actGo.SetActive(false);

                // Item Icon
                var iconGo = CreateUiChild("Icon", go.transform);
                StretchFull(iconGo.GetComponent<RectTransform>(), 14);
                var iconImg = iconGo.AddComponent<Image>();
                iconImg.preserveAspect = true;
                iconGo.SetActive(false);

                // Cooldown Dim + Vertical Fill
                var dimGo = CreateUiChild("CooldownDim", go.transform);
                StretchFull(dimGo.GetComponent<RectTransform>(), 6);
                var dimImg = dimGo.AddComponent<Image>();
                dimImg.color = new Color(0.05f, 0.06f, 0.1f, 0.62f);
                dimGo.SetActive(false);

                var fillGo = CreateUiChild("CooldownFill", go.transform);
                StretchFull(fillGo.GetComponent<RectTransform>(), 6);
                var fillImg = fillGo.AddComponent<Image>();
                fillImg.sprite = LoadUiSprite("Bars/UI_Flat_BarFill01a.png");
                fillImg.type = Image.Type.Filled;
                fillImg.fillMethod = Image.FillMethod.Vertical;
                fillImg.fillOrigin = 0;
                fillImg.color = new Color(0.2f, 0.55f, 0.95f, 0.38f);
                fillGo.SetActive(false);

                // Cast Progress thin bar at bottom
                var castGo = CreateUiChild("CastProgressFill", go.transform);
                SetAnchored(castGo.GetComponent<RectTransform>(), 0.08f, 0.04f, 0.92f, 0.14f);
                var castImg = castGo.AddComponent<Image>();
                castImg.sprite = LoadUiSprite("Bars/UI_Flat_BarFill01e.png") ?? LoadUiSprite("Bars/UI_Flat_BarFill01a.png");
                castImg.type = Image.Type.Filled;
                castImg.fillMethod = Image.FillMethod.Horizontal;
                castImg.color = new Color(1f, 0.78f, 0.2f, 1f);
                castGo.SetActive(false);

                // Labels (Mobile-legible sizing)
                var cdTxt = CreateTmpChild("CooldownText", go.transform, "", 32, TextAlignmentOptions.Center, Color.white);
                cdTxt.outlineWidth = 0.22f;
                cdTxt.outlineColor = new Color32(10, 10, 14, 255);
                StretchFull(cdTxt.rectTransform, 4);

                var orderTxt = CreateTmpChild("QueueOrderText", go.transform, "", 26, TextAlignmentOptions.TopLeft, new Color(1f, 0.9f, 0.35f));
                orderTxt.outlineWidth = 0.20f;
                orderTxt.outlineColor = new Color32(10, 10, 14, 255);
                StretchFull(orderTxt.rectTransform, 6);

                var comp = go.AddComponent<EquipmentChainSlotUI>();
                var so = new SerializedObject(comp);
                so.FindProperty("frameImage").objectReferenceValue = frameImg;
                so.FindProperty("elementBorderImage").objectReferenceValue = borderImg;
                so.FindProperty("iconImage").objectReferenceValue = iconImg;
                so.FindProperty("cooldownDimOverlay").objectReferenceValue = dimImg;
                so.FindProperty("cooldownFillImage").objectReferenceValue = fillImg;
                so.FindProperty("actingHighlightImage").objectReferenceValue = actImg;
                so.FindProperty("castProgressFill").objectReferenceValue = castImg;
                so.FindProperty("connectorLineRight").objectReferenceValue = lineImg;
                so.FindProperty("cooldownText").objectReferenceValue = cdTxt;
                so.FindProperty("queueOrderText").objectReferenceValue = orderTxt;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            return prefab.GetComponent<EquipmentChainSlotUI>();
        }

        private static Image BuildQueueIconPrefab()
        {
            var prefab = PrefabBuilderUtility.CreateOrUpdatePrefab("Assets/Prefabs/UI/QueueSkillIcon.prefab", go =>
            {
                go.name = "QueueSkillIcon";
                go.layer = LayerMask.NameToLayer("UI");
                var rt = go.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(44, 44);

                var img = go.AddComponent<Image>();
                img.sprite = LoadUiSprite("Items/sword1.png");
                img.preserveAspect = true;
            });

            return prefab.GetComponent<Image>();
        }

        private static PixelFxFloatingNumber BuildPixelFxFloatingNumberPrefab()
        {
            var prefab = PrefabBuilderUtility.CreateOrUpdatePrefab("Assets/Prefabs/UI/PixelFxFloatingNumber.prefab", go =>
            {
                go.name = "PixelFxFloatingNumber";

                // Starburst behind crit numbers
                var starGo = new GameObject("CritStarburst");
                starGo.transform.SetParent(go.transform, false);
                var starSr = starGo.AddComponent<SpriteRenderer>();
                starSr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/VFX/PixelFX/pfx_crit_starburst.png");
                starSr.sortingOrder = 36;
                starGo.SetActive(false);

                // 12 pre-allocated glyph SpriteRenderer slots
                const int slotCount = 12;
                var slots = new SpriteRenderer[slotCount];
                for (int i = 0; i < slotCount; i++)
                {
                    var sg = new GameObject($"Glyph_{i:00}");
                    sg.transform.SetParent(go.transform, false);
                    var sr = sg.AddComponent<SpriteRenderer>();
                    sr.sortingOrder = 38;
                    sg.SetActive(false);
                    slots[i] = sr;
                }

                // Crisp TMP fallback in case pfx_font_digits hasn't been sliced yet
                var tmpGo = new GameObject("FallbackTMP");
                tmpGo.transform.SetParent(go.transform, false);
                var tmp = tmpGo.AddComponent<TextMeshPro>();
                tmp.font = _boldPixelsTmp;
                tmp.fontSize = 5.5f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.sortingOrder = 39;
                tmp.color = Color.white;
                tmp.outlineWidth = 0.2f;
                tmp.outlineColor = new Color32(15, 12, 20, 255);

                var comp = go.AddComponent<PixelFxFloatingNumber>();
                var so = new SerializedObject(comp);
                so.FindProperty("fallbackTmpText").objectReferenceValue = tmp;
                so.FindProperty("starburstRenderer").objectReferenceValue = starSr;

                var slotsProp = so.FindProperty("glyphSlots");
                slotsProp.arraySize = slotCount;
                for (int i = 0; i < slotCount; i++)
                {
                    slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = slots[i];
                }

                // Auto-bind sliced pfx_font_digits if available
                var digitSprites = LoadAllSubSprites("Assets/Sprites/VFX/PixelFX/pfx_font_digits.png");
                if (digitSprites.Count >= 17)
                {
                    const string charset = "0123456789-+!CRIT";
                    var entriesProp = so.FindProperty("glyphEntries");
                    entriesProp.arraySize = charset.Length;
                    for (int i = 0; i < charset.Length && i < digitSprites.Count; i++)
                    {
                        var elem = entriesProp.GetArrayElementAtIndex(i);
                        elem.FindPropertyRelative("character").intValue = charset[i];
                        elem.FindPropertyRelative("sprite").objectReferenceValue = digitSprites[i];
                    }
                }

                so.ApplyModifiedPropertiesWithoutUndo();
            });

            return prefab.GetComponent<PixelFxFloatingNumber>();
        }

        private static List<Sprite> LoadAllSubSprites(string assetPath)
        {
            var list = new List<Sprite>();
            var assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (assets == null) return list;
            foreach (var a in assets)
            {
                if (a is Sprite sp) list.Add(sp);
            }
            return list;
        }

        private static FloatingDamageText BuildFloatingDamageTextPrefab()
        {
            var prefab = PrefabBuilderUtility.CreateOrUpdatePrefab("Assets/Prefabs/UI/FloatingDamageText.prefab", go =>
            {
                go.name = "FloatingDamageText";
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.sortingOrder = 40;

                var rt = go.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(240, 60);
                rt.localScale = new Vector3(0.015f, 0.015f, 0.015f);

                var txt = CreateTmpChild("DamageLabel", go.transform, "100", 32, TextAlignmentOptions.Center, Color.white);
                StretchFull(txt.rectTransform, 0);

                var comp = go.AddComponent<FloatingDamageText>();
                var so = new SerializedObject(comp);
                so.FindProperty("textComponent").objectReferenceValue = txt;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            return prefab.GetComponent<FloatingDamageText>();
        }

        private static void BuildEntityHealthBarPrefab()
        {
            PrefabBuilderUtility.CreateOrUpdatePrefab("Assets/Prefabs/UI/EntityHealthBarUI.prefab", go =>
            {
                go.name = "EntityHealthBarUI";
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.sortingOrder = 40;

                var rt = go.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(150, 42);
                rt.localScale = new Vector3(0.0095f, 0.0095f, 0.0095f);

                var nameTxt = CreateTmpChild("NameText", go.transform, "Unit", 20, TextAlignmentOptions.Center, Color.white);
                nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
                nameTxt.overflowMode = TextOverflowModes.Ellipsis;
                SetAnchored(nameTxt.rectTransform, 0f, 0.66f, 1f, 1f);

                var hpSlider = CreateSlider("HealthSlider", go.transform, new Color(0.85f, 0.2f, 0.2f, 1f), out var hpFill);
                SetAnchored(hpSlider.GetComponent<RectTransform>(), 0f, 0.18f, 1f, 0.72f);

                var shieldSlider = CreateSlider("ShieldSlider", go.transform, new Color(0.2f, 0.85f, 1f, 1f), out _);
                SetAnchored(shieldSlider.GetComponent<RectTransform>(), 0f, 0f, 1f, 0.16f);
                shieldSlider.gameObject.SetActive(false);

                var hpTxt = CreateTmpChild("HpText", hpSlider.transform, "100/100", 24, TextAlignmentOptions.Center, Color.white);
                hpTxt.outlineWidth = 0.25f;
                hpTxt.outlineColor = new Color32(10, 10, 14, 255);
                StretchFull(hpTxt.rectTransform, 0);

                var comp = go.AddComponent<EntityHealthBarUI>();
                var so = new SerializedObject(comp);
                so.FindProperty("healthSlider").objectReferenceValue = hpSlider;
                so.FindProperty("shieldSlider").objectReferenceValue = shieldSlider;
                so.FindProperty("healthFillImage").objectReferenceValue = hpFill;
                so.FindProperty("hpText").objectReferenceValue = hpTxt;
                so.FindProperty("nameText").objectReferenceValue = nameTxt;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static void BuildHudCanvasPrefab(
            EquipmentSlotUI slotPrefab,
            EquipmentChainSlotUI chainSlotPrefab,
            Image queueIconPrefab,
            PixelFxFloatingNumber pixelFxNumPrefab,
            FloatingDamageText floatingTextPrefab)
        {
            PrefabBuilderUtility.CreateOrUpdatePrefab("Assets/Prefabs/UI/HUDCanvas.prefab", go =>
            {
                go.name = "HUDCanvas";
                go.layer = LayerMask.NameToLayer("UI");

                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;

                var scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1080, 1920);
                scaler.matchWidthOrHeight = 1f;

                go.AddComponent<GraphicRaycaster>();

                // Centered 9:16 Portrait Safe Frame (1080x1920 logical — never overflows even on 16:9 Editor!)
                var safeRoot = CreatePortraitSafeRoot(go.transform);

                var spawner = go.AddComponent<DamageTextSpawner>();
                var spawnerSo = new SerializedObject(spawner);
                spawnerSo.FindProperty("pixelFxPrefab").objectReferenceValue = pixelFxNumPrefab;
                spawnerSo.FindProperty("textPrefab").objectReferenceValue = floatingTextPrefab;
                spawnerSo.ApplyModifiedPropertiesWithoutUndo();

                // 1. Top Status Strip (Portrait 9:16, crisp Essential 9-slice banner, zero overlap!)
                var topStrip = CreatePanel("TopStatusStrip", safeRoot, "Essential/UI_Flat_Banner02a.png", new Color(0.18f, 0.13f, 0.10f, 0.96f));
                SetAnchored(topStrip.GetComponent<RectTransform>(), 0.02f, 0.906f, 0.98f, 0.992f);

                var waveTxt = CreateTmpChild("WaveText", topStrip.transform, "R1 W1 (1/1)", 40, TextAlignmentOptions.MidlineLeft, new Color(1f, 0.95f, 0.84f));
                waveTxt.outlineWidth = 0.20f;
                waveTxt.outlineColor = new Color32(16, 12, 8, 255);
                SetAnchored(waveTxt.rectTransform, 0.03f, 0.52f, 0.52f, 0.96f);

                var goldTxt = CreateTmpChild("GoldText", topStrip.transform, "Vàng: 0", 40, TextAlignmentOptions.MidlineRight, new Color(1f, 0.86f, 0.30f));
                goldTxt.outlineWidth = 0.20f;
                goldTxt.outlineColor = new Color32(16, 12, 8, 255);
                SetAnchored(goldTxt.rectTransform, 0.50f, 0.52f, 0.97f, 0.96f);

                var heroHpSlider = CreateSlider("HeroHpSlider", topStrip.transform, new Color(0.84f, 0.23f, 0.23f, 1f), out _);
                SetAnchored(heroHpSlider.GetComponent<RectTransform>(), 0.03f, 0.10f, 0.52f, 0.48f);
                var heroHpTxt = CreateTmpChild("HeroHpText", heroHpSlider.transform, "HP: 200/200", 30, TextAlignmentOptions.Center, Color.white);
                heroHpTxt.outlineWidth = 0.24f;
                heroHpTxt.outlineColor = new Color32(16, 10, 10, 255);
                StretchFull(heroHpTxt.rectTransform, 0);

                var heroShieldSlider = CreateSlider("HeroShieldSlider", topStrip.transform, new Color(0.28f, 0.78f, 0.96f, 1f), out _);
                SetAnchored(heroShieldSlider.GetComponent<RectTransform>(), 0.03f, 0.03f, 0.52f, 0.10f);
                heroShieldSlider.gameObject.SetActive(false);

                var expSlider = CreateSlider("ExpSlider", topStrip.transform, new Color(0.86f, 0.62f, 0.16f, 1f), out _);
                SetAnchored(expSlider.GetComponent<RectTransform>(), 0.55f, 0.10f, 0.97f, 0.48f);
                var expTxt = CreateTmpChild("ExpText", expSlider.transform, "Lv.1 (0/100)", 28, TextAlignmentOptions.Center, Color.white);
                expTxt.outlineWidth = 0.24f;
                expTxt.outlineColor = new Color32(18, 12, 6, 255);
                StretchFull(expTxt.rectTransform, 0);

                // 2. Top Equipment Chain HUD (Crisp Essential 9-slice frame, UpperCenter alignment so it NEVER overlaps TopStatusStrip!)
                var chainPanel = CreatePanel("EquipmentChainHUD", safeRoot, "Essential/UI_Flat_Frame02a.png", new Color(0.20f, 0.14f, 0.11f, 0.90f));
                SetAnchored(chainPanel.GetComponent<RectTransform>(), 0.04f, 0.778f, 0.96f, 0.898f);

                var chainGridGo = CreateUiChild("ChainSlotsContainer", chainPanel.transform);
                var chainGridRt = chainGridGo.GetComponent<RectTransform>();
                chainGridRt.anchorMin = Vector2.zero;
                chainGridRt.anchorMax = Vector2.one;
                chainGridRt.offsetMin = new Vector2(14f, 8f);
                chainGridRt.offsetMax = new Vector2(-14f, -10f);
                var chainGrid = chainGridGo.AddComponent<GridLayoutGroup>();
                chainGrid.cellSize = new Vector2(88, 88);
                chainGrid.spacing = new Vector2(18, 6);
                chainGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                chainGrid.constraintCount = EquipmentChainHUD.SLOTS_PER_ROW;
                chainGrid.childAlignment = TextAnchor.UpperCenter;

                var chainHud = chainPanel.AddComponent<EquipmentChainHUD>();
                var chainSo = new SerializedObject(chainHud);
                chainSo.FindProperty("slotsContainer").objectReferenceValue = chainGridGo.transform;
                chainSo.FindProperty("slotPrefab").objectReferenceValue = chainSlotPrefab;
                chainSo.ApplyModifiedPropertiesWithoutUndo();

                // 3. Compact Floating Cast Bar (below chain, auto-hides when idle)
                var castBar = BuildCastBarSubPanel("CastProgressBar", safeRoot, 0.06f, 0.708f, 0.94f, 0.770f);

                // 3b. Event Status Banner (Wave Clear, Loot Drop with Rolled Element, Hero Revive)
                var bannerGo = CreatePanel("StatusBanner", safeRoot, "Panels/UI_Flat_Banner01a.png", new Color(0.10f, 0.09f, 0.13f, 0.90f));
                bannerGo.GetComponent<Image>().raycastTarget = false;
                SetAnchored(bannerGo.GetComponent<RectTransform>(), 0.08f, 0.56f, 0.92f, 0.665f);
                var bannerTxt = CreateTmpChild("StatusBannerText", bannerGo.transform, "", 36, TextAlignmentOptions.Center, new Color(1f, 0.92f, 0.45f));
                bannerTxt.outlineWidth = 0.22f;
                bannerTxt.outlineColor = new Color32(12, 10, 14, 255);
                StretchFull(bannerTxt.rectTransform, 14);
                bannerGo.SetActive(false);

                // 4. Single Corner Menu Button (Bottom-Right, crisp Essential frame + Game Feel bounce!)
                var singleMenuBtn = CreateButton("SingleMenuButton", safeRoot, "", "Essential/UI_Flat_Button01a_1.png", 28, out var menuLabelTxt);
                singleMenuBtn.GetComponent<Image>().color = new Color(0.95f, 0.84f, 0.62f, 1f);
                singleMenuBtn.gameObject.AddComponent<UIButtonBounceFeel>();
                var menuRt = singleMenuBtn.GetComponent<RectTransform>();
                menuRt.anchorMin = new Vector2(1f, 0f);
                menuRt.anchorMax = new Vector2(1f, 0f);
                menuRt.pivot = new Vector2(1f, 0f);
                menuRt.anchoredPosition = new Vector2(-28f, 34f);
                menuRt.sizeDelta = new Vector2(160f, 160f);

                var bookIconGo = CreateUiChild("BookIcon", singleMenuBtn.transform);
                SetAnchored(bookIconGo.GetComponent<RectTransform>(), 0.16f, 0.30f, 0.84f, 0.92f);
                var bookIconImg = bookIconGo.AddComponent<Image>();
                bookIconImg.sprite = LoadUiSprite("Items/book1.png") ?? LoadUiSprite("Panels/UI_TravelBook_BookCover01a.png");
                bookIconImg.preserveAspect = true;
                bookIconImg.raycastTarget = false;

                menuLabelTxt.text = "SỔ TAY";
                menuLabelTxt.fontSize = 32;
                menuLabelTxt.color = new Color(1f, 0.957f, 0.824f, 1f);
                menuLabelTxt.alignment = TextAlignmentOptions.Center;
                menuLabelTxt.outlineWidth = 0.24f;
                menuLabelTxt.outlineColor = new Color32(24, 14, 6, 255);
                SetAnchored(menuLabelTxt.rectTransform, 0.04f, 0.04f, 0.96f, 0.32f);
                menuLabelTxt.rectTransform.SetAsLastSibling();

                // 4b. Dungeon ('PHỤ BẢN') Button right next to 'SỔ TAY' (Bottom-Right dock)
                var dungeonBtn = CreateButton("DungeonMenuButton", safeRoot, "", "Panels/UI_TravelBook_Slot01a.png", 28, out var dungeonLblTxt);
                dungeonBtn.GetComponent<Image>().color = new Color(0.84f, 0.72f, 0.98f, 1f);
                var dgRt = dungeonBtn.GetComponent<RectTransform>();
                dgRt.anchorMin = new Vector2(1f, 0f);
                dgRt.anchorMax = new Vector2(1f, 0f);
                dgRt.pivot = new Vector2(1f, 0f);
                dgRt.anchoredPosition = new Vector2(-206f, 34f);
                dgRt.sizeDelta = new Vector2(160f, 160f);

                var dgIconGo = CreateUiChild("DungeonIcon", dungeonBtn.transform);
                SetAnchored(dgIconGo.GetComponent<RectTransform>(), 0.16f, 0.30f, 0.84f, 0.92f);
                var dgIconImg = dgIconGo.AddComponent<Image>();
                dgIconImg.sprite = LoadUiSprite("Items/amulet.png") ?? LoadUiSprite("Items/gold_chest.png");
                dgIconImg.preserveAspect = true;
                dgIconImg.raycastTarget = false;

                dungeonLblTxt.text = "PHỤ BẢN";
                dungeonLblTxt.fontSize = 29;
                dungeonLblTxt.color = new Color(1f, 0.957f, 0.88f, 1f);
                dungeonLblTxt.alignment = TextAlignmentOptions.Center;
                dungeonLblTxt.outlineWidth = 0.24f;
                dungeonLblTxt.outlineColor = new Color32(28, 12, 36, 255);
                SetAnchored(dungeonLblTxt.rectTransform, 0.04f, 0.04f, 0.96f, 0.32f);
                dungeonLblTxt.rectTransform.SetAsLastSibling();

                // 5. Centered TravelBook Modal Popup & In-Game Dungeon Banner Popup
                var travelBook = BuildTravelBookModal(safeRoot, go, singleMenuBtn, slotPrefab);
                BuildDungeonSelectorModal(safeRoot, go, dungeonBtn);

                // 6. Wire BattleHUD
                var hud = go.AddComponent<BattleHUD>();
                var hudSo = new SerializedObject(hud);
                hudSo.FindProperty("waveText").objectReferenceValue = waveTxt;
                hudSo.FindProperty("goldText").objectReferenceValue = goldTxt;
                hudSo.FindProperty("expText").objectReferenceValue = expTxt;
                hudSo.FindProperty("expSlider").objectReferenceValue = expSlider;
                hudSo.FindProperty("heroHpSlider").objectReferenceValue = heroHpSlider;
                hudSo.FindProperty("heroShieldSlider").objectReferenceValue = heroShieldSlider;
                hudSo.FindProperty("heroHpText").objectReferenceValue = heroHpTxt;
                hudSo.FindProperty("equipmentChainHUD").objectReferenceValue = chainHud;
                hudSo.FindProperty("travelBookMenuUI").objectReferenceValue = travelBook;
                hudSo.FindProperty("castProgressBar").objectReferenceValue = castBar;
                hudSo.FindProperty("statusBannerRoot").objectReferenceValue = bannerGo;
                hudSo.FindProperty("statusBannerText").objectReferenceValue = bannerTxt;
                hudSo.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static TravelBookMenuUI BuildTravelBookModal(Transform parentRoot, GameObject hostGo, Button openMenuBtn, EquipmentSlotUI slotPrefab)
        {
            // Authentic crusenho 2-Page Open Book Spread centered in 9:16 Portrait
            var modalRoot = CreateUiChild("TravelBookModal", parentRoot);
            StretchFull(modalRoot.GetComponent<RectTransform>(), 0);
            var modalCanvas = modalRoot.AddComponent<Canvas>();
            modalCanvas.overrideSorting = true;
            modalCanvas.sortingOrder = 120;
            modalRoot.AddComponent<GraphicRaycaster>();
            modalRoot.AddComponent<CanvasGroup>();

            var scrim = CreateUiChild("BackdropScrim", modalRoot.transform);
            StretchFull(scrim.GetComponent<RectTransform>(), 0);
            var scrimImg = scrim.AddComponent<Image>();
            scrimImg.color = new Color(0.05f, 0.04f, 0.07f, 0.78f);

            // 1. Floating Title Ribbon Banner ABOVE the book (generous mobile sizing)
            var titleRibbon = CreatePanel("BookTitleRibbon", modalRoot.transform, "Panels/UI_TravelBook_Popup01a.png", Color.white);
            SetAnchored(titleRibbon.GetComponent<RectTransform>(), 0.04f, 0.775f, 0.96f, 0.855f);
            var bookTitleTxt = CreateTmpChild("BookTitleText", titleRibbon.transform, "TRANG BỊ", 46, TextAlignmentOptions.Center, new Color(0.22f, 0.13f, 0.09f));
            StretchFull(bookTitleTxt.rectTransform, 6);

            // 2. Top-Left Bookmark Icon Tabs sticking OUT of the top leather edge (4 tabs: Bag, Talent, Settings, Hero)
            var bookmarkBar = CreateUiChild("BookmarkTabsBar", modalRoot.transform);
            SetAnchored(bookmarkBar.GetComponent<RectTransform>(), 0.06f, 0.710f, 0.76f, 0.768f);

            var bagTabBtn = CreateBookmarkTab("Tab_Bag", bookmarkBar.transform, "Items/sword1.png", 0.00f, 0.22f);
            var talentTabBtn = CreateBookmarkTab("Tab_Talent", bookmarkBar.transform, "Buttons/UI_TravelBook_IconStar01a.png", 0.25f, 0.47f);
            var settingsTabBtn = CreateBookmarkTab("Tab_Settings", bookmarkBar.transform, "Buttons/UI_TravelBook_IconGear01a.png", 0.50f, 0.72f);
            var heroTabBtn = CreateBookmarkTab("Tab_Hero", bookmarkBar.transform, "Buttons/UI_TravelBook_IconHero01a.png", 0.75f, 0.97f);

            // 3. Generous 2-Page Open Book Cover for mobile legibility
            var bookCover = CreatePanel("BookCoverFrame", modalRoot.transform, "Panels/UI_TravelBook_BookCover01a.png", Color.white);
            SetAnchored(bookCover.GetComponent<RectTransform>(), 0.02f, 0.18f, 0.98f, 0.72f);

            var pageLeft = CreatePanel("BookPageLeft", bookCover.transform, "Panels/UI_TravelBook_BookPageLeft01a.png", Color.white);
            SetAnchored(pageLeft.GetComponent<RectTransform>(), 0.035f, 0.055f, 0.50f, 0.955f);

            var pageRight = CreatePanel("BookPageRight", bookCover.transform, "Panels/UI_TravelBook_BookPageRight01a.png", Color.white);
            SetAnchored(pageRight.GetComponent<RectTransform>(), 0.50f, 0.055f, 0.965f, 0.955f);

            // Square 1:1 Close button at top-right corner of the book cover
            var closeBtn = CreateButton("CloseBookButton", bookCover.transform, "", "Buttons/UI_Flat_ButtonCross01a.png", 20, out _);
            var closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-14f, 18f);
            closeRt.sizeDelta = new Vector2(78f, 78f);
            closeBtn.GetComponent<Image>().preserveAspect = true;

            // --- TAB 1: TRANG BỊ (2-Page Spread: Left = Weapons/Bag, Right = Status/Details) ---
            var bagTabPanel = CreateUiChild("BagTabPanel", bookCover.transform);
            SetAnchored(bagTabPanel.GetComponent<RectTransform>(), 0.05f, 0.07f, 0.95f, 0.93f);

            // Left Page dark sepia header ("Vũ Khí")
            var leftHdr = CreateSepiaHeader("WeaponsHeader", bagTabPanel.transform, "Vũ Khí & Túi Đồ", 0.01f, 0.90f, 0.47f, 0.985f);
            var chainCapTxt = CreateTmpChild("ChainCapacityText", bagTabPanel.transform, "Chuỗi: 3/3 (Max 24)", 24, TextAlignmentOptions.MidlineLeft, new Color(0.20f, 0.12f, 0.07f));
            SetAnchored(chainCapTxt.rectTransform, 0.01f, 0.835f, 0.47f, 0.895f);

            // Right Page Boss Chest bar
            var rightHdr = CreateSepiaHeader("DetailsHeader", bagTabPanel.transform, "Chi Tiết & Rương", 0.53f, 0.90f, 0.99f, 0.985f);
            var bossChestBtn = CreateButton("OpenBossChestButton", bagTabPanel.transform, "Mở Rương Boss (0)", "Buttons/UI_Flat_Button01a_1.png", 24, out var bossChestBtnTxt);
            SetAnchored(bossChestBtn.GetComponent<RectTransform>(), 0.53f, 0.80f, 0.99f, 0.885f);

            var bossChestResTxt = CreateTmpChild("BossChestResultText", bagTabPanel.transform, "", 22, TextAlignmentOptions.Center, new Color(0.55f, 0.28f, 0.05f));
            SetAnchored(bossChestResTxt.rectTransform, 0.53f, 0.745f, 0.99f, 0.795f);

            var invGridUi = BuildInventoryBookPanel(bagTabPanel.transform, slotPrefab);

            // --- TAB 2: THIÊN PHÚ (2-Page Spread: Left = Hero Stats, Right = 2x4 Talent Grid) ---
            var talentTabPanel = CreateUiChild("TalentTabPanel", bookCover.transform);
            SetAnchored(talentTabPanel.GetComponent<RectTransform>(), 0.05f, 0.07f, 0.95f, 0.93f);

            CreateSepiaHeader("StatsHeader", talentTabPanel.transform, "CHỈ SỐ HERO", 0.01f, 0.90f, 0.47f, 0.985f);
            var statsSummaryTxt = CreateTmpChild("HeroStatsSummaryText", talentTabPanel.transform, "Chỉ số Hero...", 25, TextAlignmentOptions.TopLeft, new Color(0.20f, 0.12f, 0.07f));
            SetAnchored(statsSummaryTxt.rectTransform, 0.02f, 0.06f, 0.46f, 0.87f);

            var talentTreeUi = BuildTalentBookPanel(talentTabPanel.transform);
            talentTabPanel.SetActive(false);

            // --- TAB 3: CÀI ĐẶT (2-Page Spread: Left = Menu List, Right = Volume & Status) ---
            var settingsTabPanel = CreateUiChild("SettingsTabPanel", bookCover.transform);
            SetAnchored(settingsTabPanel.GetComponent<RectTransform>(), 0.05f, 0.07f, 0.95f, 0.93f);

            CreateSepiaHeader("SettingsLeftHeader", settingsTabPanel.transform, "Tùy Chọn", 0.01f, 0.90f, 0.47f, 0.985f);
            var langBtn = CreateButton("LanguageToggleButton", settingsTabPanel.transform, "Ngôn ngữ: Tiếng Việt", "Buttons/UI_Flat_Button01a_1.png", 24, out var langTxt);
            SetAnchored(langBtn.GetComponent<RectTransform>(), 0.02f, 0.72f, 0.46f, 0.84f);

            var saveBtn = CreateButton("ManualSaveButton", settingsTabPanel.transform, "Lưu Tiến Trình", "Buttons/UI_Flat_Button01a_1.png", 24, out _);
            SetAnchored(saveBtn.GetComponent<RectTransform>(), 0.02f, 0.56f, 0.46f, 0.68f);

            var pauseBtn = CreateButton("PauseButton", settingsTabPanel.transform, "Tạm Dừng", "Buttons/UI_Flat_Button02a_1.png", 24, out var pauseTxt);
            SetAnchored(pauseBtn.GetComponent<RectTransform>(), 0.02f, 0.40f, 0.46f, 0.52f);

            var menuBtn = CreateButton("MainMenuButton", settingsTabPanel.transform, "Về Menu Chính", "Buttons/UI_Flat_Button02a_1.png", 24, out _);
            SetAnchored(menuBtn.GetComponent<RectTransform>(), 0.02f, 0.24f, 0.46f, 0.36f);

            CreateSepiaHeader("SettingsRightHeader", settingsTabPanel.transform, "Âm Thanh", 0.53f, 0.90f, 0.99f, 0.985f);
            var volLbl = CreateTmpChild("VolumeLabel", settingsTabPanel.transform, "Âm lượng tổng:", 28, TextAlignmentOptions.MidlineLeft, new Color(0.20f, 0.12f, 0.07f));
            SetAnchored(volLbl.rectTransform, 0.54f, 0.74f, 0.98f, 0.84f);
            var volSlider = CreateSlider("MasterVolumeSlider", settingsTabPanel.transform, new Color(0.84f, 0.56f, 0.18f, 1f), out _);
            SetAnchored(volSlider.GetComponent<RectTransform>(), 0.54f, 0.65f, 0.98f, 0.72f);
            volSlider.interactable = true;
            volSlider.value = 1f;

            var saveFbTxt = CreateTmpChild("SaveFeedbackText", settingsTabPanel.transform, "", 24, TextAlignmentOptions.Center, new Color(0.12f, 0.45f, 0.18f));
            SetAnchored(saveFbTxt.rectTransform, 0.54f, 0.44f, 0.98f, 0.54f);

            settingsTabPanel.SetActive(false);

            // --- TAB 4: THÔNG TIN HERO (2-Page Spread: Left = Portrait/Lv/EXP/HP/Resources, Right = Combat Stats & Resistances) ---
            var heroTabPanel = CreateUiChild("HeroTabPanel", bookCover.transform);
            SetAnchored(heroTabPanel.GetComponent<RectTransform>(), 0.05f, 0.07f, 0.95f, 0.93f);
            var heroStatsTabUi = BuildHeroStatsTabPanel(heroTabPanel.transform);
            heroTabPanel.SetActive(false);

            modalRoot.SetActive(false);

            var travelBook = hostGo.AddComponent<TravelBookMenuUI>();
            var so = new SerializedObject(travelBook);
            so.FindProperty("openMenuButton").objectReferenceValue = openMenuBtn;
            so.FindProperty("closeMenuButton").objectReferenceValue = closeBtn;
            so.FindProperty("bookModalRoot").objectReferenceValue = modalRoot;
            so.FindProperty("bookTitleText").objectReferenceValue = bookTitleTxt;
            so.FindProperty("bagTabButton").objectReferenceValue = bagTabBtn;
            so.FindProperty("talentTabButton").objectReferenceValue = talentTabBtn;
            so.FindProperty("settingsTabButton").objectReferenceValue = settingsTabBtn;
            so.FindProperty("heroTabButton").objectReferenceValue = heroTabBtn;
            so.FindProperty("bagTabPanel").objectReferenceValue = bagTabPanel;
            so.FindProperty("talentTabPanel").objectReferenceValue = talentTabPanel;
            so.FindProperty("settingsTabPanel").objectReferenceValue = settingsTabPanel;
            so.FindProperty("heroTabPanel").objectReferenceValue = heroTabPanel;
            so.FindProperty("heroStatsTabUI").objectReferenceValue = heroStatsTabUi;
            so.FindProperty("inventoryGridUI").objectReferenceValue = invGridUi;
            so.FindProperty("chainCapacityText").objectReferenceValue = chainCapTxt;
            so.FindProperty("openBossChestButton").objectReferenceValue = bossChestBtn;
            so.FindProperty("bossChestButtonText").objectReferenceValue = bossChestBtnTxt;
            so.FindProperty("bossChestResultText").objectReferenceValue = bossChestResTxt;
            so.FindProperty("talentTreeUI").objectReferenceValue = talentTreeUi;
            so.FindProperty("heroStatsSummaryText").objectReferenceValue = statsSummaryTxt;
            so.FindProperty("masterVolumeSlider").objectReferenceValue = volSlider;
            so.FindProperty("languageToggleButton").objectReferenceValue = langBtn;
            so.FindProperty("languageLabel").objectReferenceValue = langTxt;
            so.FindProperty("manualSaveButton").objectReferenceValue = saveBtn;
            so.FindProperty("saveFeedbackText").objectReferenceValue = saveFbTxt;
            so.FindProperty("pauseButton").objectReferenceValue = pauseBtn;
            so.FindProperty("pauseButtonText").objectReferenceValue = pauseTxt;
            so.FindProperty("mainMenuButton").objectReferenceValue = menuBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            return travelBook;
        }

        private static HeroStatsTabUI BuildHeroStatsTabPanel(Transform parent)
        {
            // Left Page: Portrait, Level, EXP Bar, HP Bar, Resources & Loadout
            CreateSepiaHeader("HeroOverviewHeader", parent, "THÔNG TIN HERO", 0.01f, 0.90f, 0.47f, 0.985f);

            var portraitFrame = CreatePanel("PortraitFrame", parent, "Panels/UI_TravelBook_Slot01a.png", Color.white);
            SetAnchored(portraitFrame.GetComponent<RectTransform>(), 0.02f, 0.67f, 0.19f, 0.87f);
            var portraitGo = CreateUiChild("PortraitImage", portraitFrame.transform);
            StretchFull(portraitGo.GetComponent<RectTransform>(), 6);
            var portraitImg = portraitGo.AddComponent<Image>();
            portraitImg.sprite = LoadUiSprite("Buttons/UI_TravelBook_IconHero01a.png");
            portraitImg.preserveAspect = true;

            var lvlTxt = CreateTmpChild("HeroLevelText", parent, "Cấp 1 / 90", 26, TextAlignmentOptions.MidlineLeft, new Color(0.20f, 0.12f, 0.07f));
            lvlTxt.fontStyle = FontStyles.Bold;
            SetAnchored(lvlTxt.rectTransform, 0.21f, 0.78f, 0.47f, 0.87f);

            var expSlider = CreateSlider("HeroExpSlider", parent, new Color(0.28f, 0.64f, 0.92f, 1f), out _);
            SetAnchored(expSlider.GetComponent<RectTransform>(), 0.21f, 0.68f, 0.47f, 0.76f);
            var expTxt = CreateTmpChild("HeroExpText", expSlider.transform, "EXP: 0 / 100", 16, TextAlignmentOptions.Center, Color.white);
            expTxt.fontStyle = FontStyles.Bold;
            expTxt.outlineWidth = 0.24f;
            expTxt.outlineColor = new Color32(12, 10, 8, 255);
            StretchFull(expTxt.rectTransform, 2);

            var hpSlider = CreateSlider("HeroHpSlider", parent, new Color(0.84f, 0.24f, 0.22f, 1f), out _);
            SetAnchored(hpSlider.GetComponent<RectTransform>(), 0.02f, 0.56f, 0.47f, 0.64f);
            var hpTxt = CreateTmpChild("HeroHpText", hpSlider.transform, "Máu: 200 / 200", 18, TextAlignmentOptions.Center, Color.white);
            hpTxt.fontStyle = FontStyles.Bold;
            hpTxt.outlineWidth = 0.24f;
            hpTxt.outlineColor = new Color32(12, 10, 8, 255);
            StretchFull(hpTxt.rectTransform, 2);

            var resTxt = CreateTmpChild("HeroResourcesText", parent, "Vàng: 0\nSao: 0", 22, TextAlignmentOptions.TopLeft, new Color(0.20f, 0.12f, 0.07f));
            SetAnchored(resTxt.rectTransform, 0.03f, 0.06f, 0.46f, 0.52f);

            // Right Page: Full Combat Stats & Active Elemental Resistances
            CreateSepiaHeader("HeroCombatHeader", parent, "CHỈ SỐ CHIẾN ĐẤU", 0.53f, 0.90f, 0.99f, 0.985f);

            var combatTxt = CreateTmpChild("HeroCombatStatsText", parent, "Đang tải...", 20, TextAlignmentOptions.TopLeft, new Color(0.20f, 0.12f, 0.07f));
            SetAnchored(combatTxt.rectTransform, 0.54f, 0.24f, 0.98f, 0.87f);

            var resHdr = CreateTmpChild("ResistanceHeader", parent, "Kháng Nguyên Tố (từ Đồ Thủ):", 18, TextAlignmentOptions.MidlineLeft, new Color(0.28f, 0.16f, 0.08f));
            resHdr.fontStyle = FontStyles.Bold;
            SetAnchored(resHdr.rectTransform, 0.54f, 0.15f, 0.98f, 0.22f);

            var resStrip = CreateElementBadgeStrip(parent, "ResistanceBadges", showLabels: true, maxVisible: 5, iconSize: 18f, fontSize: 14f);
            SetAnchored(resStrip.GetComponent<RectTransform>(), 0.54f, 0.05f, 0.98f, 0.14f);

            var ui = parent.gameObject.AddComponent<HeroStatsTabUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("portraitImage").objectReferenceValue = portraitImg;
            so.FindProperty("levelText").objectReferenceValue = lvlTxt;
            so.FindProperty("expSlider").objectReferenceValue = expSlider;
            so.FindProperty("expText").objectReferenceValue = expTxt;
            so.FindProperty("hpSlider").objectReferenceValue = hpSlider;
            so.FindProperty("hpText").objectReferenceValue = hpTxt;
            so.FindProperty("resourcesText").objectReferenceValue = resTxt;
            so.FindProperty("combatStatsText").objectReferenceValue = combatTxt;
            so.FindProperty("resistanceBadgeStrip").objectReferenceValue = resStrip;
            so.ApplyModifiedPropertiesWithoutUndo();
            return ui;
        }

        private static InventoryGridUI BuildInventoryBookPanel(Transform parent, EquipmentSlotUI slotPrefab)
        {
            var panel = CreateUiChild("InventoryPanel", parent);
            SetAnchored(panel.GetComponent<RectTransform>(), 0f, 0f, 1f, 0.835f);

            // Left Page: Weight bar + Equipped Loadout + 6x4 Bag Storage
            var weightSlider = CreateSlider("WeightSlider", panel.transform, new Color(0.85f, 0.56f, 0.16f, 1f), out _);
            SetAnchored(weightSlider.GetComponent<RectTransform>(), 0.01f, 0.92f, 0.47f, 0.99f);
            var weightTxt = CreateTmpChild("WeightText", weightSlider.transform, "Tải Trọng: 0/10 W | Ô: 0/3", 21, TextAlignmentOptions.Center, Color.white);
            weightTxt.fontStyle = FontStyles.Bold;
            weightTxt.enableAutoSizing = true;
            weightTxt.fontSizeMin = 15;
            weightTxt.fontSizeMax = 21;
            weightTxt.outlineWidth = 0.26f;
            weightTxt.outlineColor = new Color32(18, 12, 6, 255);
            StretchFull(weightTxt.rectTransform, 2);

            var loadoutRoot = CreateUiChild("LoadoutRoot", panel.transform);
            SetAnchored(loadoutRoot.GetComponent<RectTransform>(), 0.01f, 0.74f, 0.47f, 0.90f);
            var loadoutGrid = loadoutRoot.AddComponent<GridLayoutGroup>();
            loadoutGrid.cellSize = new Vector2(58, 58);
            loadoutGrid.spacing = new Vector2(6, 5);
            loadoutGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            loadoutGrid.constraintCount = 6;
            loadoutGrid.childAlignment = TextAnchor.UpperLeft;

            var filterBar = CreateUiChild("BagFilterBar", panel.transform);
            SetAnchored(filterBar.GetComponent<RectTransform>(), 0.01f, 0.65f, 0.47f, 0.72f);
            var filterAllBtn = CreateButton("FilterAllBtn", filterBar.transform, "Tất cả", "Buttons/UI_Flat_Button01a_1.png", 17, out _);
            SetAnchored(filterAllBtn.GetComponent<RectTransform>(), 0f, 0f, 0.32f, 1f);
            var filterEquipBtn = CreateButton("FilterEquipBtn", filterBar.transform, "Trang bị", "Buttons/UI_Flat_Button01a_1.png", 17, out _);
            SetAnchored(filterEquipBtn.GetComponent<RectTransform>(), 0.34f, 0f, 0.66f, 1f);
            var filterUtilBtn = CreateButton("FilterUtilBtn", filterBar.transform, "Rương/Khóa", "Buttons/UI_Flat_Button01a_1.png", 16, out _);
            SetAnchored(filterUtilBtn.GetComponent<RectTransform>(), 0.68f, 0f, 1f, 1f);

            var storageRoot = CreateUiChild("StorageGridRoot", panel.transform);
            SetAnchored(storageRoot.GetComponent<RectTransform>(), 0.01f, 0.02f, 0.47f, 0.635f);
            var storageGrid = storageRoot.AddComponent<GridLayoutGroup>();
            storageGrid.cellSize = new Vector2(54, 54);
            storageGrid.spacing = new Vector2(6, 6);
            storageGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            storageGrid.constraintCount = 6;
            storageGrid.childAlignment = TextAnchor.UpperCenter;

            // Right Page: Item Details Card
            var details = CreatePanel("DetailsPanel", panel.transform, "Panels/UI_TravelBook_Popup01a.png", Color.white);
            SetAnchored(details.GetComponent<RectTransform>(), 0.53f, 0.04f, 0.99f, 0.86f);

            var itemIconGo = CreateUiChild("ItemIcon", details.transform);
            SetAnchored(itemIconGo.GetComponent<RectTransform>(), 0.05f, 0.67f, 0.27f, 0.93f);
            var itemIcon = itemIconGo.AddComponent<Image>();
            itemIcon.sprite = LoadUiSprite("Items/sword1.png");
            itemIcon.preserveAspect = true;

            var itemNameTxt = CreateTmpChild("ItemNameText", details.transform, "Chọn trang bị", 26, TextAlignmentOptions.MidlineLeft, new Color(0.18f, 0.11f, 0.06f));
            itemNameTxt.fontStyle = FontStyles.Bold;
            itemNameTxt.enableAutoSizing = true;
            itemNameTxt.fontSizeMin = 18;
            itemNameTxt.fontSizeMax = 26;
            SetAnchored(itemNameTxt.rectTransform, 0.29f, 0.79f, 0.96f, 0.93f);

            var weightBadgeBg = CreateUiChild("WeightBadgeBg", details.transform);
            SetAnchored(weightBadgeBg.GetComponent<RectTransform>(), 0.29f, 0.69f, 0.64f, 0.78f);
            var weightBadgeBgImg = weightBadgeBg.AddComponent<Image>();
            weightBadgeBgImg.color = new Color(0.24f, 0.14f, 0.05f, 0.95f);
            weightBadgeBgImg.raycastTarget = false;

            var weightBadgeTxt = CreateTmpChild("WeightBadgeText", weightBadgeBg.transform, "Nặng: 2W", 19, TextAlignmentOptions.Center, new Color(1f, 0.89f, 0.42f, 1f));
            weightBadgeTxt.fontStyle = FontStyles.Bold;
            weightBadgeTxt.enableAutoSizing = true;
            weightBadgeTxt.fontSizeMin = 13;
            weightBadgeTxt.fontSizeMax = 20;
            StretchFull(weightBadgeTxt.rectTransform, 4);

            // Multi-element icon badge strip (supports 1..5+ elements cleanly)
            var detailElemStrip = CreateElementBadgeStrip(details.transform, "ElementBadgesStrip", showLabels: true, maxVisible: 6, iconSize: 22f, fontSize: 18f);
            SetAnchored(detailElemStrip.GetComponent<RectTransform>(), 0.05f, 0.61f, 0.95f, 0.69f);

            var statsTxt = CreateTmpChild("StatsText", details.transform, "", 21, TextAlignmentOptions.TopLeft, new Color(0.12f, 0.07f, 0.04f));
            SetAnchored(statsTxt.rectTransform, 0.06f, 0.45f, 0.94f, 0.60f);

            // Scrollable Attack Info & Skill Description panel (high contrast + legible pixel font)
            var attackBox = CreateUiChild("AttackInfoPanel", details.transform);
            SetAnchored(attackBox.GetComponent<RectTransform>(), 0.05f, 0.21f, 0.95f, 0.44f);
            var attackBoxBg = attackBox.AddComponent<Image>();
            attackBoxBg.color = new Color(0.96f, 0.90f, 0.77f, 0.94f);
            attackBoxBg.raycastTarget = true;
            var attackScroll = attackBox.AddComponent<ScrollRect>();
            attackScroll.horizontal = false;
            attackScroll.vertical = true;
            attackScroll.movementType = ScrollRect.MovementType.Clamped;

            var attackViewport = CreateUiChild("Viewport", attackBox.transform);
            StretchFull(attackViewport.GetComponent<RectTransform>(), 6);
            attackViewport.AddComponent<RectMask2D>();

            var attackContent = CreateUiChild("Content", attackViewport.transform);
            var contentRt = attackContent.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;
            var contentFitter = attackContent.AddComponent<ContentSizeFitter>();
            contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var attackTxt = attackContent.AddComponent<TextMeshProUGUI>();
            attackTxt.font = _boldPixelsTmp;
            attackTxt.fontSize = 21;
            attackTxt.lineSpacing = 4f;
            attackTxt.color = new Color(0.10f, 0.06f, 0.03f, 1f);
            attackTxt.alignment = TextAlignmentOptions.TopLeft;
            attackTxt.textWrappingMode = TextWrappingModes.Normal;
            attackTxt.raycastTarget = false;

            attackScroll.viewport = attackViewport.GetComponent<RectTransform>();
            attackScroll.content = contentRt;

            var attackInfoUi = attackBox.AddComponent<EquipmentAttackInfoUI>();
            var attackSo = new SerializedObject(attackInfoUi);
            attackSo.FindProperty("rootContainer").objectReferenceValue = attackBox;
            attackSo.FindProperty("attackInfoText").objectReferenceValue = attackTxt;
            attackSo.FindProperty("scrollRect").objectReferenceValue = attackScroll;
            attackSo.ApplyModifiedPropertiesWithoutUndo();

            var equipBtn = CreateButton("EquipButton", details.transform, "Trang Bị", "Buttons/UI_Flat_Button01a_1.png", 22, out _);
            SetAnchored(equipBtn.GetComponent<RectTransform>(), 0.04f, 0.05f, 0.34f, 0.21f);

            var unequipBtn = CreateButton("UnequipButton", details.transform, "Tháo Ra", "Buttons/UI_Flat_Button02a_1.png", 22, out _);
            SetAnchored(unequipBtn.GetComponent<RectTransform>(), 0.04f, 0.05f, 0.34f, 0.21f);

            var upgradeBtn = CreateButton("UpgradeButton", details.transform, "Nâng", "Buttons/UI_Flat_Button01a_1.png", 22, out _);
            SetAnchored(upgradeBtn.GetComponent<RectTransform>(), 0.36f, 0.05f, 0.66f, 0.21f);

            var openChestBtn = CreateButton("OpenChestButton", details.transform, "Mở Rương", "Buttons/UI_Flat_Button01a_1.png", 22, out var openChestLbl);
            openChestBtn.GetComponent<Image>().color = new Color(0.95f, 0.72f, 0.22f, 1f);
            openChestLbl.color = new Color(0.18f, 0.10f, 0.03f, 1f);
            SetAnchored(openChestBtn.GetComponent<RectTransform>(), 0.04f, 0.05f, 0.66f, 0.21f);
            openChestBtn.gameObject.SetActive(false);

            var sellBtn = CreateButton("SellButton", details.transform, "Bán", "Buttons/UI_Flat_Button02a_1.png", 22, out _);
            SetAnchored(sellBtn.GetComponent<RectTransform>(), 0.68f, 0.05f, 0.96f, 0.21f);

            var invUi = panel.AddComponent<InventoryGridUI>();
            var so = new SerializedObject(invUi);
            so.FindProperty("storageGridRoot").objectReferenceValue = storageRoot.transform;
            so.FindProperty("loadoutRoot").objectReferenceValue = loadoutRoot.transform;
            so.FindProperty("slotPrefab").objectReferenceValue = slotPrefab;
            so.FindProperty("weightSlider").objectReferenceValue = weightSlider;
            so.FindProperty("weightText").objectReferenceValue = weightTxt;
            so.FindProperty("filterAllButton").objectReferenceValue = filterAllBtn;
            so.FindProperty("filterEquipButton").objectReferenceValue = filterEquipBtn;
            so.FindProperty("filterUtilityButton").objectReferenceValue = filterUtilBtn;
            so.FindProperty("detailsPanel").objectReferenceValue = details;
            so.FindProperty("itemIconImage").objectReferenceValue = itemIcon;
            so.FindProperty("fallbackItemSprite").objectReferenceValue = LoadUiSprite("Items/sword1.png");
            so.FindProperty("itemNameText").objectReferenceValue = itemNameTxt;
            so.FindProperty("elementBadgeStrip").objectReferenceValue = detailElemStrip;
            so.FindProperty("weightBadgeText").objectReferenceValue = weightBadgeTxt;
            so.FindProperty("statsText").objectReferenceValue = statsTxt;
            so.FindProperty("attackInfoUI").objectReferenceValue = attackInfoUi;
            so.FindProperty("equipButton").objectReferenceValue = equipBtn;
            so.FindProperty("unequipButton").objectReferenceValue = unequipBtn;
            so.FindProperty("upgradeButton").objectReferenceValue = upgradeBtn;
            so.FindProperty("openChestButton").objectReferenceValue = openChestBtn;
            so.FindProperty("sellButton").objectReferenceValue = sellBtn;
            so.ApplyModifiedPropertiesWithoutUndo();
            return invUi;
        }

        private static TalentTreeUI BuildTalentBookPanel(Transform parent)
        {
            // Right Page of 2-Page Book Spread: Wish Stars header + compact 2x4 Talent Grid (ZERO overflow!)
            var panel = CreateUiChild("TalentPanel", parent);
            SetAnchored(panel.GetComponent<RectTransform>(), 0.53f, 0.02f, 0.99f, 0.985f);

            var starIconGo = CreateUiChild("WishStarIcon", panel.transform);
            SetAnchored(starIconGo.GetComponent<RectTransform>(), 0.01f, 0.91f, 0.10f, 0.99f);
            var starImg = starIconGo.AddComponent<Image>();
            starImg.sprite = LoadUiSprite("Buttons/UI_TravelBook_IconStar01a.png");
            starImg.preserveAspect = true;

            var wishTxt = CreateTmpChild("WishStarsText", panel.transform, "Sao: 0", 19, TextAlignmentOptions.MidlineLeft, new Color(0.55f, 0.32f, 0.02f));
            SetAnchored(wishTxt.rectTransform, 0.12f, 0.91f, 0.56f, 0.99f);

            var lvlTxt = CreateTmpChild("PlayerLevelText", panel.transform, "Cấp: 1/90", 19, TextAlignmentOptions.MidlineRight, new Color(0.20f, 0.13f, 0.08f));
            SetAnchored(lvlTxt.rectTransform, 0.58f, 0.91f, 0.99f, 0.99f);

            var gridGo = CreateUiChild("TalentNodesGrid", panel.transform);
            SetAnchored(gridGo.GetComponent<RectTransform>(), 0.01f, 0.02f, 0.99f, 0.89f);
            var grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(198, 126);
            grid.spacing = new Vector2(10, 10);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;

            var cdr = CreateTalentNodeCard(gridGo.transform, "CDR", "SkillTree/feather.png", out var cdrTxt);
            var life = CreateTalentNodeCard(gridGo.transform, "Lifesteal", "SkillTree/health_potion.png", out var lifeTxt);
            var pPen = CreateTalentNodeCard(gridGo.transform, "PhysPen", "SkillTree/sword.png", out var pPenTxt);
            var mPen = CreateTalentNodeCard(gridGo.transform, "MagPen", "SkillTree/magic_essence.png", out var mPenTxt);
            var amp = CreateTalentNodeCard(gridGo.transform, "DmgAmp", "SkillTree/ruby.png", out var ampTxt);
            var red = CreateTalentNodeCard(gridGo.transform, "DmgRed", "SkillTree/shield.png", out var redTxt);
            var wt = CreateTalentNodeCard(gridGo.transform, "Weight", "SkillTree/gold_chest.png", out var wtTxt);
            var eqSlot = CreateTalentNodeCard(gridGo.transform, "EquipSlot", "SkillTree/diamond.png", out var eqSlotTxt);

            var ui = panel.AddComponent<TalentTreeUI>();
            var so = new SerializedObject(ui);
            so.FindProperty("wishStarsText").objectReferenceValue = wishTxt;
            so.FindProperty("playerLevelText").objectReferenceValue = lvlTxt;
            so.FindProperty("upgradeCdrButton").objectReferenceValue = cdr;
            so.FindProperty("cdrLevelText").objectReferenceValue = cdrTxt;
            so.FindProperty("upgradeLifestealButton").objectReferenceValue = life;
            so.FindProperty("lifestealLevelText").objectReferenceValue = lifeTxt;
            so.FindProperty("upgradePhysicalPenButton").objectReferenceValue = pPen;
            so.FindProperty("physicalPenLevelText").objectReferenceValue = pPenTxt;
            so.FindProperty("upgradeMagicPenButton").objectReferenceValue = mPen;
            so.FindProperty("magicPenLevelText").objectReferenceValue = mPenTxt;
            so.FindProperty("upgradeDamageAmpButton").objectReferenceValue = amp;
            so.FindProperty("damageAmpLevelText").objectReferenceValue = ampTxt;
            so.FindProperty("upgradeDamageReductionButton").objectReferenceValue = red;
            so.FindProperty("damageReductionLevelText").objectReferenceValue = redTxt;
            so.FindProperty("upgradeWeightCapacityButton").objectReferenceValue = wt;
            so.FindProperty("weightCapacityLevelText").objectReferenceValue = wtTxt;
            so.FindProperty("upgradeEquipSlotButton").objectReferenceValue = eqSlot;
            so.FindProperty("equipSlotLevelText").objectReferenceValue = eqSlotTxt;
            so.ApplyModifiedPropertiesWithoutUndo();
            return ui;
        }

        private static Button CreateTalentNodeCard(Transform parent, string nodeName, string iconPath, out TextMeshProUGUI levelText)
        {
            var card = CreatePanel($"Node_{nodeName}", parent, "Panels/UI_TravelBook_Slot01a.png", Color.white);
            var iconGo = CreateUiChild("Icon", card.transform);
            SetAnchored(iconGo.GetComponent<RectTransform>(), 0.04f, 0.18f, 0.24f, 0.82f);
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = LoadUiSprite(iconPath);
            iconImg.preserveAspect = true;

            // High-contrast warm cream text (#FFF3D6) on dark brown card!
            levelText = CreateTmpChild("LevelText", card.transform, $"{nodeName}\nCấp 0", 20, TextAlignmentOptions.MidlineLeft, new Color(1f, 0.953f, 0.839f));
            levelText.outlineWidth = 0.18f;
            levelText.outlineColor = new Color32(16, 10, 6, 255);
            SetAnchored(levelText.rectTransform, 0.25f, 0.08f, 0.74f, 0.92f);

            var btn = CreateButton("UpgradeBtn", card.transform, "+", "Buttons/UI_Flat_ButtonPlus01a.png", 24, out _);
            SetAnchored(btn.GetComponent<RectTransform>(), 0.76f, 0.22f, 0.95f, 0.78f);
            return btn;
        }

        private static CastProgressBar BuildCastBarSubPanel(string name, Transform parent, float minX, float minY, float maxX, float maxY)
        {
            var panel = CreatePanel(name, parent, "Panels/UI_Flat_Frame03a.png", new Color(0.16f, 0.18f, 0.25f, 0.92f));
            SetAnchored(panel.GetComponent<RectTransform>(), minX, minY, maxX, maxY);

            var iconGo = CreateUiChild("SkillIcon", panel.transform);
            SetAnchored(iconGo.GetComponent<RectTransform>(), 0.02f, 0.15f, 0.12f, 0.85f);
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconGo.SetActive(false);

            var skillName = CreateTmpChild("SkillNameText", panel.transform, "Chờ kỹ năng...", 30, TextAlignmentOptions.MidlineLeft, Color.white);
            skillName.outlineWidth = 0.20f;
            skillName.outlineColor = new Color32(10, 10, 14, 255);
            SetAnchored(skillName.rectTransform, 0.14f, 0.48f, 0.70f, 0.94f);

            var castTime = CreateTmpChild("CastTimeText", panel.transform, "0.0s", 26, TextAlignmentOptions.MidlineRight, Color.yellow);
            castTime.outlineWidth = 0.20f;
            castTime.outlineColor = new Color32(10, 10, 14, 255);
            SetAnchored(castTime.rectTransform, 0.70f, 0.48f, 0.98f, 0.94f);

            var slider = CreateSlider("CastSlider", panel.transform, new Color(1f, 0.68f, 0.15f, 1f), out var fillImg);
            SetAnchored(slider.GetComponent<RectTransform>(), 0.14f, 0.12f, 0.98f, 0.45f);

            var cg = panel.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            var comp = panel.AddComponent<CastProgressBar>();
            var so = new SerializedObject(comp);
            so.FindProperty("progressSlider").objectReferenceValue = slider;
            so.FindProperty("fillImage").objectReferenceValue = fillImg;
            so.FindProperty("skillNameText").objectReferenceValue = skillName;
            so.FindProperty("castTimeText").objectReferenceValue = castTime;
            so.FindProperty("skillIcon").objectReferenceValue = iconImg;
            so.FindProperty("canvasGroup").objectReferenceValue = cg;
            so.FindProperty("hideWhenIdle").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            return comp;
        }

        private static void BuildMainMenuCanvasPrefab()
        {
            PrefabBuilderUtility.CreateOrUpdatePrefab("Assets/Prefabs/UI/MainMenuCanvas.prefab", go =>
            {
                go.name = "MainMenuCanvas";
                go.layer = LayerMask.NameToLayer("UI");

                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                var scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1080, 1920);
                scaler.matchWidthOrHeight = 1f;
                go.AddComponent<GraphicRaycaster>();

                var safeRoot = CreatePortraitSafeRoot(go.transform);

                // NO stretched book cover! Let the live scrolling forest + Hero shine in the center!
                var topVignette = CreateUiChild("TopVignette", safeRoot);
                SetAnchored(topVignette.GetComponent<RectTransform>(), 0f, 0.72f, 1f, 1f);
                var tvImg = topVignette.AddComponent<Image>();
                tvImg.color = new Color(0.04f, 0.05f, 0.08f, 0.42f);
                tvImg.raycastTarget = false;

                var bottomDock = CreateUiChild("BottomMenuDock", safeRoot);
                SetAnchored(bottomDock.GetComponent<RectTransform>(), 0f, 0f, 1f, 0.29f);
                var bdImg = bottomDock.AddComponent<Image>();
                bdImg.color = new Color(0.05f, 0.05f, 0.08f, 0.84f);
                bdImg.raycastTarget = false;

                // Top RPG Title Banner
                var banner = CreatePanel("TitleBanner", safeRoot, "Panels/UI_Flat_Banner02a.png", new Color(0.24f, 0.16f, 0.11f, 0.96f));
                SetAnchored(banner.GetComponent<RectTransform>(), 0.05f, 0.78f, 0.95f, 0.94f);
                var titleTxt = CreateTmpChild("TitleText", banner.transform, "CHAINBOUND HERO\n<size=32>ENDLESS PIXEL</size>", 58, TextAlignmentOptions.Center, new Color(1f, 0.88f, 0.38f));
                titleTxt.outlineWidth = 0.24f;
                titleTxt.outlineColor = new Color32(24, 14, 6, 255);
                SetAnchored(titleTxt.rectTransform, 0.06f, 0.12f, 0.94f, 0.92f);

                // Clean Single-Save Mobile Main Menu: strictly 3 buttons (Bắt Đầu, Cài Đặt, Thoát)
                var playBtn = CreateButton("PlayButton", bottomDock.transform, "BẮT ĐẦU", "Buttons/UI_Flat_Button01a_1.png", 40, out var playBtnLbl);
                playBtn.GetComponent<Image>().color = new Color(1f, 0.84f, 0.32f, 1f);
                playBtnLbl.color = new Color(0.16f, 0.10f, 0.04f, 1f);
                playBtnLbl.fontStyle = FontStyles.Bold;
                SetAnchored(playBtn.GetComponent<RectTransform>(), 0.14f, 0.54f, 0.86f, 0.86f);

                var settingsBtn = CreateButton("SettingsButton", bottomDock.transform, "Cài Đặt", "Buttons/UI_Flat_Button01a_1.png", 32, out var settingsLbl);
                settingsBtn.GetComponent<Image>().color = new Color(0.24f, 0.28f, 0.38f, 1f);
                settingsLbl.color = Color.white;
                settingsLbl.outlineWidth = 0.20f;
                settingsLbl.outlineColor = new Color32(10, 12, 18, 255);
                SetAnchored(settingsBtn.GetComponent<RectTransform>(), 0.14f, 0.14f, 0.48f, 0.44f);

                var quitBtn = CreateButton("QuitButton", bottomDock.transform, "Thoát", "Buttons/UI_Flat_Button01a_1.png", 32, out var quitLbl);
                quitBtn.GetComponent<Image>().color = new Color(0.52f, 0.18f, 0.18f, 1f);
                quitLbl.color = Color.white;
                quitLbl.outlineWidth = 0.20f;
                quitLbl.outlineColor = new Color32(18, 8, 8, 255);
                SetAnchored(quitBtn.GetComponent<RectTransform>(), 0.52f, 0.14f, 0.86f, 0.44f);

                // Settings Popup
                var settingsPanel = CreatePanel("SettingsPanel", safeRoot, "Panels/UI_TravelBook_Popup01a.png", Color.white);
                SetAnchored(settingsPanel.GetComponent<RectTransform>(), 0.08f, 0.34f, 0.92f, 0.68f);

                var settingsTitle = CreateTmpChild("SettingsTitle", settingsPanel.transform, "CÀI ĐẶT HỆ THỐNG", 38, TextAlignmentOptions.Center, new Color(0.20f, 0.13f, 0.08f));
                SetAnchored(settingsTitle.rectTransform, 0.08f, 0.76f, 0.92f, 0.92f);

                var volLabel = CreateTmpChild("VolumeLabel", settingsPanel.transform, "Âm lượng tổng:", 30, TextAlignmentOptions.MidlineLeft, new Color(0.20f, 0.13f, 0.08f));
                SetAnchored(volLabel.rectTransform, 0.08f, 0.56f, 0.92f, 0.68f);
                var volSlider = CreateSlider("MasterVolumeSlider", settingsPanel.transform, new Color(0.85f, 0.56f, 0.16f, 1f), out _);
                SetAnchored(volSlider.GetComponent<RectTransform>(), 0.08f, 0.44f, 0.92f, 0.54f);
                volSlider.interactable = true;
                volSlider.value = 1f;

                var closeBtn = CreateButton("SettingsCloseButton", settingsPanel.transform, "Đóng", "Buttons/UI_Flat_Button01a_1.png", 30, out _);
                SetAnchored(closeBtn.GetComponent<RectTransform>(), 0.22f, 0.12f, 0.78f, 0.28f);
                settingsPanel.SetActive(false);

                var menuUi = go.AddComponent<MainMenuUI>();
                var so = new SerializedObject(menuUi);
                so.FindProperty("playButton").objectReferenceValue = playBtn;
                so.FindProperty("playButtonLabel").objectReferenceValue = playBtnLbl;
                so.FindProperty("settingsButton").objectReferenceValue = settingsBtn;
                so.FindProperty("quitButton").objectReferenceValue = quitBtn;
                so.FindProperty("settingsPanel").objectReferenceValue = settingsPanel;
                so.FindProperty("settingsCloseButton").objectReferenceValue = closeBtn;
                so.FindProperty("masterVolumeSlider").objectReferenceValue = volSlider;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static void BuildDungeonSelectorModal(Transform safeRoot, GameObject hostGo, Button openDungeonBtn)
        {
            var modalRoot = CreateUiChild("DungeonSelectorModal", safeRoot);
            StretchFull(modalRoot.GetComponent<RectTransform>(), 0);
            var modalCanvas = modalRoot.AddComponent<Canvas>();
            modalCanvas.overrideSorting = true;
            modalCanvas.sortingOrder = 130;
            modalRoot.AddComponent<GraphicRaycaster>();

            var scrim = CreateUiChild("DungeonScrim", modalRoot.transform);
            StretchFull(scrim.GetComponent<RectTransform>(), 0);
            var scrimImg = scrim.AddComponent<Image>();
            scrimImg.color = new Color(0.04f, 0.03f, 0.08f, 0.84f);

            var card = CreatePanel("DungeonPopupFrame", modalRoot.transform, "Panels/UI_TravelBook_Popup01a.png", Color.white);
            SetAnchored(card.GetComponent<RectTransform>(), 0.04f, 0.15f, 0.96f, 0.86f);

            var title = CreateTmpChild("DungeonHeaderTitle", card.transform, "CHỌN PHỤ BẢN", 44, TextAlignmentOptions.Center, new Color(0.22f, 0.13f, 0.08f));
            title.fontStyle = FontStyles.Bold;
            SetAnchored(title.rectTransform, 0.08f, 0.88f, 0.86f, 0.97f);

            var closeBtn = CreateButton("CloseDungeonBtn", card.transform, "", "Buttons/UI_Flat_ButtonCross01a.png", 20, out _);
            SetAnchored(closeBtn.GetComponent<RectTransform>(), 0.87f, 0.89f, 0.97f, 0.97f);
            closeBtn.GetComponent<Image>().preserveAspect = true;

            var emptyTxt = CreateTmpChild("EmptyStateText", card.transform, "", 28, TextAlignmentOptions.Center, new Color(0.32f, 0.22f, 0.15f, 0.75f));
            SetAnchored(emptyTxt.rectTransform, 0.08f, 0.35f, 0.92f, 0.65f);

            // View 1: Scrollable N-Banner List Section
            var bannerSection = CreateUiChild("BannerListSection", card.transform);
            SetAnchored(bannerSection.GetComponent<RectTransform>(), 0.04f, 0.04f, 0.96f, 0.87f);
            var scrollImg = bannerSection.AddComponent<Image>();
            scrollImg.color = new Color(0.18f, 0.12f, 0.08f, 0.14f);
            var scrollRect = bannerSection.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;

            var viewport = CreateUiChild("Viewport", bannerSection.transform);
            StretchFull(viewport.GetComponent<RectTransform>(), 4);
            viewport.AddComponent<RectMask2D>();

            var content = CreateUiChild("Content", viewport.transform);
            var contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;
            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.viewport = viewport.GetComponent<RectTransform>();
            scrollRect.content = contentRt;

            var bannerTemplate = CreateButton("BannerItemTemplate", content.transform, "Phụ Bản", "Buttons/UI_Flat_Button01a_1.png", 26, out var bannerTplLbl);
            bannerTemplate.GetComponent<Image>().color = new Color(0.92f, 0.82f, 0.66f, 1f);
            bannerTplLbl.color = new Color(0.18f, 0.10f, 0.04f, 1f);
            bannerTplLbl.alignment = TextAlignmentOptions.MidlineLeft;
            bannerTplLbl.margin = new Vector4(18f, 8f, 18f, 8f);
            bannerTplLbl.textWrappingMode = TextWrappingModes.Normal;
            var bannerLe = bannerTemplate.gameObject.AddComponent<LayoutElement>();
            bannerLe.minHeight = 128f;
            bannerLe.preferredHeight = 128f;
            bannerTemplate.gameObject.SetActive(false);

            // View 2: Populated Details Section (hidden initially until user clicks a banner)
            var detailsSection = CreateUiChild("PopulatedDetailsSection", card.transform);
            SetAnchored(detailsSection.GetComponent<RectTransform>(), 0.04f, 0.04f, 0.96f, 0.87f);

            var backBtn = CreateButton("BackToListButton", detailsSection.transform, "< QUAY LẠI", "Buttons/UI_Flat_Button01a_1.png", 24, out var backLbl);
            backBtn.GetComponent<Image>().color = new Color(0.36f, 0.28f, 0.22f, 1f);
            backLbl.color = Color.white;
            backLbl.fontStyle = FontStyles.Bold;
            SetAnchored(backBtn.GetComponent<RectTransform>(), 0.02f, 0.89f, 0.30f, 0.98f);

            var dTitle = CreateTmpChild("DungeonNameText", detailsSection.transform, "Hầm Ngục", 36, TextAlignmentOptions.MidlineLeft, new Color(0.20f, 0.12f, 0.06f));
            dTitle.fontStyle = FontStyles.Bold;
            SetAnchored(dTitle.rectTransform, 0.03f, 0.77f, 0.97f, 0.88f);

            var dDesc = CreateTmpChild("DungeonDescText", detailsSection.transform, "", 25, TextAlignmentOptions.TopLeft, new Color(0.22f, 0.14f, 0.08f));
            dDesc.textWrappingMode = TextWrappingModes.Normal;
            SetAnchored(dDesc.rectTransform, 0.03f, 0.60f, 0.97f, 0.76f);

            var condTxt = CreateTmpChild("ConditionStatusText", detailsSection.transform, "", 24, TextAlignmentOptions.TopLeft, new Color(0.15f, 0.45f, 0.18f));
            condTxt.textWrappingMode = TextWrappingModes.Normal;
            SetAnchored(condTxt.rectTransform, 0.03f, 0.48f, 0.97f, 0.59f);

            var rewTxt = CreateTmpChild("RewardInfoText", detailsSection.transform, "", 25, TextAlignmentOptions.TopLeft, new Color(0.55f, 0.30f, 0.04f));
            rewTxt.fontStyle = FontStyles.Bold;
            rewTxt.textWrappingMode = TextWrappingModes.Normal;
            SetAnchored(rewTxt.rectTransform, 0.03f, 0.39f, 0.97f, 0.47f);

            var diffTitle = CreateTmpChild("DifficultyHeader", detailsSection.transform, "Chọn Mức Độ Khó:", 25, TextAlignmentOptions.MidlineLeft, new Color(0.20f, 0.12f, 0.07f));
            diffTitle.fontStyle = FontStyles.Bold;
            SetAnchored(diffTitle.rectTransform, 0.03f, 0.32f, 0.97f, 0.385f);

            string[] diffNames = { "Dễ\nLv.30", "Thường\nLv.60", "Khó\nLv.90", "Cực Khó\nLv.120" };
            var diffBtns = new Button[4];
            var diffLbls = new TextMeshProUGUI[4];
            for (int i = 0; i < 4; i++)
            {
                float x0 = 0.03f + i * 0.24f;
                diffBtns[i] = CreateButton($"DiffBtn_{i}", detailsSection.transform, diffNames[i], "Buttons/UI_Flat_Button01a_1.png", 23, out diffLbls[i]);
                diffLbls[i].color = Color.white;
                diffLbls[i].fontStyle = FontStyles.Bold;
                SetAnchored(diffBtns[i].GetComponent<RectTransform>(), x0, 0.18f, x0 + 0.225f, 0.315f);
            }

            var feedbackTxt = CreateTmpChild("DungeonFeedbackText", detailsSection.transform, "", 22, TextAlignmentOptions.Center, new Color(0.75f, 0.12f, 0.12f));
            SetAnchored(feedbackTxt.rectTransform, 0.03f, 0.13f, 0.97f, 0.175f);

            var enterBtn = CreateButton("EnterDungeonButton", detailsSection.transform, "VÀO PHỤ BẢN", "Buttons/UI_Flat_Button01a_1.png", 35, out var enterLbl);
            enterBtn.GetComponent<Image>().color = new Color(0.95f, 0.70f, 0.20f, 1f);
            enterLbl.color = new Color(0.18f, 0.10f, 0.03f, 1f);
            enterLbl.fontStyle = FontStyles.Bold;
            SetAnchored(enterBtn.GetComponent<RectTransform>(), 0.14f, 0.02f, 0.86f, 0.12f);

            detailsSection.SetActive(false);

            var exitBtn = CreateButton("ExitDungeonButton", card.transform, "VỀ VÒNG CHÍNH", "Buttons/UI_Flat_Button01a_1.png", 24, out var exitLbl);
            exitBtn.GetComponent<Image>().color = new Color(0.65f, 0.20f, 0.20f, 1f);
            exitLbl.color = Color.white;
            SetAnchored(exitBtn.GetComponent<RectTransform>(), 0.04f, 0.89f, 0.30f, 0.97f);
            exitBtn.gameObject.SetActive(false);

            modalRoot.SetActive(false);

            var dUi = hostGo.AddComponent<DungeonMenuUI>();
            var so = new SerializedObject(dUi);
            so.FindProperty("openDungeonButton").objectReferenceValue = openDungeonBtn;
            so.FindProperty("modalRoot").objectReferenceValue = modalRoot;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;
            so.FindProperty("bannerListSection").objectReferenceValue = bannerSection;
            so.FindProperty("populatedDetailsSection").objectReferenceValue = detailsSection;
            so.FindProperty("emptyStateText").objectReferenceValue = emptyTxt;
            so.FindProperty("listContainer").objectReferenceValue = content.transform;
            so.FindProperty("bannerItemTemplate").objectReferenceValue = bannerTemplate;
            so.FindProperty("backToListButton").objectReferenceValue = backBtn;
            so.FindProperty("dungeonTitleText").objectReferenceValue = dTitle;
            so.FindProperty("dungeonDescText").objectReferenceValue = dDesc;
            so.FindProperty("conditionStatusText").objectReferenceValue = condTxt;
            so.FindProperty("rewardInfoText").objectReferenceValue = rewTxt;
            so.FindProperty("feedbackText").objectReferenceValue = feedbackTxt;
            so.FindProperty("enterDungeonButton").objectReferenceValue = enterBtn;
            so.FindProperty("exitDungeonButton").objectReferenceValue = exitBtn;

            var dbProp = so.FindProperty("difficultyButtons");
            dbProp.arraySize = 4;
            var dlProp = so.FindProperty("difficultyLabels");
            dlProp.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                dbProp.GetArrayElementAtIndex(i).objectReferenceValue = diffBtns[i];
                dlProp.GetArrayElementAtIndex(i).objectReferenceValue = diffLbls[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // --- UI Construction Helpers ---
        private static GameObject CreateUiChild(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            return go;
        }

        private static GameObject CreatePanel(string name, Transform parent, string spriteRelPath, Color tint)
        {
            var go = CreateUiChild(name, parent);
            var img = go.AddComponent<Image>();
            img.sprite = LoadUiSprite(spriteRelPath);
            img.type = Image.Type.Sliced;
            img.color = tint;
            return go;
        }

        private static TextMeshProUGUI CreateTmpChild(string name, Transform parent, string text, int fontSize, TextAlignmentOptions align, Color color)
        {
            var go = CreateUiChild(name, parent);
            var txt = go.AddComponent<TextMeshProUGUI>();
            txt.font = _boldPixelsTmp;
            txt.text = text;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private static Button CreateButton(string name, Transform parent, string label, string spriteRelPath, int fontSize, out TextMeshProUGUI labelText)
        {
            var go = CreatePanel(name, parent, spriteRelPath, Color.white);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            go.AddComponent<UIButtonJuice>();
            labelText = CreateTmpChild("Label", go.transform, label, fontSize, TextAlignmentOptions.Center, new Color(0.16f, 0.11f, 0.07f));
            StretchFull(labelText.rectTransform, 4);
            return btn;
        }

        private static Slider CreateSlider(string name, Transform parent, Color fillColor, out Image fillImage)
        {
            var go = CreateUiChild(name, parent);
            var bgImg = go.AddComponent<Image>();
            bgImg.sprite = LoadUiSprite("Bars/UI_Flat_Bar01a.png");
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.12f, 0.12f, 0.16f, 0.95f);

            var fillArea = CreateUiChild("Fill Area", go.transform);
            StretchFull(fillArea.GetComponent<RectTransform>(), 2);

            var fillGo = CreateUiChild("Fill", fillArea.transform);
            StretchFull(fillGo.GetComponent<RectTransform>(), 0);
            fillImage = fillGo.AddComponent<Image>();
            // Use untinted white fill so custom warm RPG colors (crimson HP / gold EXP) render faithfully!
            fillImage.color = fillColor;

            var slider = go.AddComponent<Slider>();
            slider.fillRect = fillGo.GetComponent<RectTransform>();
            slider.interactable = false;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            return slider;
        }

        private static Button CreateBookmarkTab(string name, Transform parent, string iconRelPath, float minX, float maxX)
        {
            var go = CreatePanel(name, parent, "Panels/UI_TravelBook_Slot01b.png", Color.white);
            SetAnchored(go.GetComponent<RectTransform>(), minX, 0f, maxX, 1f);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            go.AddComponent<UIButtonJuice>();

            var iconGo = CreateUiChild("Icon", go.transform);
            SetAnchored(iconGo.GetComponent<RectTransform>(), 0.16f, 0.14f, 0.84f, 0.86f);
            var iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = LoadUiSprite(iconRelPath);
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            return btn;
        }

        private static Sprite EnsureHollowGlowBorderSprite()
        {
            const string borderPath = UiSpritesRoot + "/Panels/UI_ActingGlowBorder.png";
            if (!File.Exists(borderPath))
            {
                const int size = 32;
                const int thickness = 3;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        bool onBorder = x < thickness || x >= size - thickness || y < thickness || y >= size - thickness;
                        tex.SetPixel(x, y, onBorder ? Color.white : new Color(0f, 0f, 0f, 0f));
                    }
                }
                tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(borderPath));
                File.WriteAllBytes(borderPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(borderPath, ImportAssetOptions.ForceUpdate);
                var imp = AssetImporter.GetAtPath(borderPath) as TextureImporter;
                if (imp != null)
                {
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.filterMode = FilterMode.Point;
                    imp.textureCompression = TextureImporterCompression.Uncompressed;
                    imp.spritePixelsPerUnit = 32f;
                    imp.spriteBorder = new Vector4(4, 4, 4, 4);
                    imp.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(borderPath);
        }

        private static GameObject CreateSepiaHeader(string name, Transform parent, string title, float minX, float minY, float maxX, float maxY)
        {
            var bar = CreatePanel(name, parent, "Panels/UI_TravelBook_Slot01a.png", new Color(0.28f, 0.17f, 0.13f, 1f));
            SetAnchored(bar.GetComponent<RectTransform>(), minX, minY, maxX, maxY);
            var txt = CreateTmpChild("Title", bar.transform, title, 28, TextAlignmentOptions.Center, new Color(1f, 0.95f, 0.84f));
            txt.outlineWidth = 0.18f;
            txt.outlineColor = new Color32(16, 10, 6, 255);
            StretchFull(txt.rectTransform, 4);
            return bar;
        }

        private static Transform CreatePortraitSafeRoot(Transform canvasRoot)
        {
            var safe = CreateUiChild("PortraitSafeRoot", canvasRoot);
            var rt = safe.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(1080f, 0f);
            return safe.transform;
        }

        private static void StretchFull(RectTransform rt, float padding)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padding, padding);
            rt.offsetMax = new Vector2(-padding, -padding);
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
