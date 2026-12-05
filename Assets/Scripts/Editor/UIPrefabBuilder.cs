#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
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

        private static TMP_FontAsset _boldPixelsTmp;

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

                var lvlText = CreateTmpChild("LevelText", go.transform, "", 14, TextAlignmentOptions.TopLeft, Color.yellow);
                StretchFull(lvlText.rectTransform, 4);

                var weightText = CreateTmpChild("WeightText", go.transform, "", 13, TextAlignmentOptions.BottomRight, Color.white);
                StretchFull(weightText.rectTransform, 4);

                var slotComp = go.AddComponent<EquipmentSlotUI>();
                var so = new SerializedObject(slotComp);
                so.FindProperty("backgroundImage").objectReferenceValue = bg;
                so.FindProperty("iconImage").objectReferenceValue = iconImg;
                so.FindProperty("elementBorderImage").objectReferenceValue = borderImg;
                so.FindProperty("selectedHighlight").objectReferenceValue = selectImg;
                so.FindProperty("fallbackItemSprite").objectReferenceValue = fallback;
                so.FindProperty("levelText").objectReferenceValue = lvlText;
                so.FindProperty("weightText").objectReferenceValue = weightText;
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

                // Acting Highlight (Sparkling FrameSelect)
                var actGo = CreateUiChild("ActingHighlight", go.transform);
                StretchFull(actGo.GetComponent<RectTransform>(), -4);
                var actImg = actGo.AddComponent<Image>();
                actImg.sprite = LoadUiSprite("Panels/UI_TravelBook_FrameSelect01a.png") ?? LoadUiSprite("Panels/UI_Flat_FrameSlot02c.png");
                actImg.type = Image.Type.Sliced;
                actImg.color = new Color(1f, 0.9f, 0.3f, 1f);
                actGo.SetActive(false);

                // Cast Progress thin bar at bottom
                var castGo = CreateUiChild("CastProgressFill", go.transform);
                SetAnchored(castGo.GetComponent<RectTransform>(), 0.08f, 0.04f, 0.92f, 0.14f);
                var castImg = castGo.AddComponent<Image>();
                castImg.sprite = LoadUiSprite("Bars/UI_Flat_BarFill01e.png") ?? LoadUiSprite("Bars/UI_Flat_BarFill01a.png");
                castImg.type = Image.Type.Filled;
                castImg.fillMethod = Image.FillMethod.Horizontal;
                castImg.color = new Color(1f, 0.78f, 0.2f, 1f);
                castGo.SetActive(false);

                // Labels
                var cdTxt = CreateTmpChild("CooldownText", go.transform, "", 22, TextAlignmentOptions.Center, Color.white);
                StretchFull(cdTxt.rectTransform, 4);

                var orderTxt = CreateTmpChild("QueueOrderText", go.transform, "", 18, TextAlignmentOptions.TopLeft, new Color(1f, 0.9f, 0.35f));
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
                rt.sizeDelta = new Vector2(110, 34);
                rt.localScale = new Vector3(0.008f, 0.008f, 0.008f);

                var nameTxt = CreateTmpChild("NameText", go.transform, "Unit", 14, TextAlignmentOptions.Center, Color.white);
                nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
                nameTxt.overflowMode = TextOverflowModes.Ellipsis;
                SetAnchored(nameTxt.rectTransform, 0f, 0.6f, 1f, 1f);

                var hpSlider = CreateSlider("HealthSlider", go.transform, new Color(0.85f, 0.2f, 0.2f, 1f), out var hpFill);
                SetAnchored(hpSlider.GetComponent<RectTransform>(), 0f, 0.16f, 1f, 0.58f);

                var shieldSlider = CreateSlider("ShieldSlider", go.transform, new Color(0.2f, 0.85f, 1f, 1f), out _);
                SetAnchored(shieldSlider.GetComponent<RectTransform>(), 0f, 0f, 1f, 0.15f);
                shieldSlider.gameObject.SetActive(false);

                var hpTxt = CreateTmpChild("HpText", hpSlider.transform, "100/100", 14, TextAlignmentOptions.Center, Color.white);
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

                // 1. Top Status Strip (Portrait 9:16, warm RPG palette)
                var topStrip = CreatePanel("TopStatusStrip", safeRoot, "Panels/UI_Flat_Banner01a.png", new Color(0.16f, 0.12f, 0.10f, 0.94f));
                SetAnchored(topStrip.GetComponent<RectTransform>(), 0.02f, 0.92f, 0.98f, 0.988f);

                var waveTxt = CreateTmpChild("WaveText", topStrip.transform, "R1 W1 (1/1)", 26, TextAlignmentOptions.MidlineLeft, new Color(1f, 0.95f, 0.84f));
                SetAnchored(waveTxt.rectTransform, 0.03f, 0.54f, 0.48f, 0.94f);

                var goldTxt = CreateTmpChild("GoldText", topStrip.transform, "Vàng: 0", 26, TextAlignmentOptions.MidlineRight, new Color(1f, 0.84f, 0.30f));
                SetAnchored(goldTxt.rectTransform, 0.52f, 0.54f, 0.97f, 0.94f);

                var heroHpSlider = CreateSlider("HeroHpSlider", topStrip.transform, new Color(0.84f, 0.23f, 0.23f, 1f), out _);
                SetAnchored(heroHpSlider.GetComponent<RectTransform>(), 0.03f, 0.12f, 0.52f, 0.48f);
                var heroHpTxt = CreateTmpChild("HeroHpText", heroHpSlider.transform, "HP: 200/200", 20, TextAlignmentOptions.Center, Color.white);
                StretchFull(heroHpTxt.rectTransform, 0);

                var heroShieldSlider = CreateSlider("HeroShieldSlider", topStrip.transform, new Color(0.28f, 0.78f, 0.96f, 1f), out _);
                SetAnchored(heroShieldSlider.GetComponent<RectTransform>(), 0.03f, 0.04f, 0.52f, 0.12f);
                heroShieldSlider.gameObject.SetActive(false);

                var expSlider = CreateSlider("ExpSlider", topStrip.transform, new Color(0.90f, 0.69f, 0.23f, 1f), out _);
                SetAnchored(expSlider.GetComponent<RectTransform>(), 0.55f, 0.12f, 0.97f, 0.48f);
                var expTxt = CreateTmpChild("ExpText", expSlider.transform, "Lv.1 (0/100)", 20, TextAlignmentOptions.Center, new Color(0.14f, 0.10f, 0.06f));
                StretchFull(expTxt.rectTransform, 0);

                // 2. Top Equipment Chain HUD (Compact warm wood strip)
                var chainPanel = CreatePanel("EquipmentChainHUD", safeRoot, "Panels/UI_TravelBook_Frame01a.png", new Color(0.18f, 0.13f, 0.11f, 0.86f));
                SetAnchored(chainPanel.GetComponent<RectTransform>(), 0.06f, 0.815f, 0.94f, 0.912f);

                var chainGridGo = CreateUiChild("ChainSlotsContainer", chainPanel.transform);
                var chainGridRt = chainGridGo.GetComponent<RectTransform>();
                chainGridRt.anchorMin = Vector2.zero;
                chainGridRt.anchorMax = Vector2.one;
                chainGridRt.offsetMin = new Vector2(12f, 6f);
                chainGridRt.offsetMax = new Vector2(-12f, -8f);
                var chainGrid = chainGridGo.AddComponent<GridLayoutGroup>();
                chainGrid.cellSize = new Vector2(96, 96);
                chainGrid.spacing = new Vector2(28, 8);
                chainGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                chainGrid.constraintCount = EquipmentChainHUD.SLOTS_PER_ROW;
                chainGrid.childAlignment = TextAnchor.MiddleCenter;

                var chainHud = chainPanel.AddComponent<EquipmentChainHUD>();
                var chainSo = new SerializedObject(chainHud);
                chainSo.FindProperty("slotsContainer").objectReferenceValue = chainGridGo.transform;
                chainSo.FindProperty("slotPrefab").objectReferenceValue = chainSlotPrefab;
                chainSo.ApplyModifiedPropertiesWithoutUndo();

                // 3. Compact Floating Cast Bar (below chain, auto-hides when idle)
                var castBar = BuildCastBarSubPanel("CastProgressBar", safeRoot, 0.14f, 0.755f, 0.86f, 0.805f);

                // 4. Single Corner Menu Button (Bottom-Right, crisp pixel-art Spellbook icon)
                var singleMenuBtn = CreateButton("SingleMenuButton", safeRoot, "", "Panels/UI_TravelBook_Slot01a.png", 22, out var menuLabelTxt);
                singleMenuBtn.GetComponent<Image>().color = new Color(0.95f, 0.82f, 0.58f, 1f);
                var menuRt = singleMenuBtn.GetComponent<RectTransform>();
                menuRt.anchorMin = new Vector2(1f, 0f);
                menuRt.anchorMax = new Vector2(1f, 0f);
                menuRt.pivot = new Vector2(1f, 0f);
                menuRt.anchoredPosition = new Vector2(-28f, 34f);
                menuRt.sizeDelta = new Vector2(144f, 144f);

                var bookIconGo = CreateUiChild("BookIcon", singleMenuBtn.transform);
                SetAnchored(bookIconGo.GetComponent<RectTransform>(), 0.16f, 0.28f, 0.84f, 0.90f);
                var bookIconImg = bookIconGo.AddComponent<Image>();
                bookIconImg.sprite = LoadUiSprite("Items/book1.png") ?? LoadUiSprite("Panels/UI_TravelBook_BookCover01a.png");
                bookIconImg.preserveAspect = true;
                bookIconImg.raycastTarget = false;

                menuLabelTxt.text = "SỔ TAY";
                menuLabelTxt.fontSize = 24;
                menuLabelTxt.color = new Color(1f, 0.957f, 0.824f, 1f);
                menuLabelTxt.alignment = TextAlignmentOptions.Center;
                menuLabelTxt.outlineWidth = 0.24f;
                menuLabelTxt.outlineColor = new Color32(24, 14, 6, 255);
                SetAnchored(menuLabelTxt.rectTransform, 0.04f, 0.04f, 0.96f, 0.30f);
                menuLabelTxt.rectTransform.SetAsLastSibling();

                // 5. Centered TravelBook Modal Popup
                var travelBook = BuildTravelBookModal(safeRoot, go, singleMenuBtn, slotPrefab);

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

            // 1. Floating Title Ribbon Banner ABOVE the book (exact Image 1 silhouette!)
            var titleRibbon = CreatePanel("BookTitleRibbon", modalRoot.transform, "Panels/UI_TravelBook_Popup01a.png", Color.white);
            SetAnchored(titleRibbon.GetComponent<RectTransform>(), 0.05f, 0.735f, 0.95f, 0.805f);
            var bookTitleTxt = CreateTmpChild("BookTitleText", titleRibbon.transform, "TRANG BỊ", 38, TextAlignmentOptions.Center, new Color(0.22f, 0.13f, 0.09f));
            StretchFull(bookTitleTxt.rectTransform, 6);

            // 2. Top-Left Bookmark Icon Tabs sticking OUT of the top leather edge!
            var bookmarkBar = CreateUiChild("BookmarkTabsBar", modalRoot.transform);
            SetAnchored(bookmarkBar.GetComponent<RectTransform>(), 0.07f, 0.675f, 0.56f, 0.725f);

            var bagTabBtn = CreateBookmarkTab("Tab_Bag", bookmarkBar.transform, "Items/sword1.png", 0.00f, 0.30f);
            var talentTabBtn = CreateBookmarkTab("Tab_Talent", bookmarkBar.transform, "Buttons/UI_TravelBook_IconStar01a.png", 0.33f, 0.63f);
            var settingsTabBtn = CreateBookmarkTab("Tab_Settings", bookmarkBar.transform, "Buttons/UI_TravelBook_IconGear01a.png", 0.66f, 0.96f);

            // 3. Authentic Horizontal 2-Page Open Book Cover (~1015 x 825 -> ~1.23:1 true book proportion!)
            var bookCover = CreatePanel("BookCoverFrame", modalRoot.transform, "Panels/UI_TravelBook_BookCover01a.png", Color.white);
            SetAnchored(bookCover.GetComponent<RectTransform>(), 0.03f, 0.255f, 0.97f, 0.688f);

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
            closeRt.anchoredPosition = new Vector2(-14f, 16f);
            closeRt.sizeDelta = new Vector2(64f, 64f);
            closeBtn.GetComponent<Image>().preserveAspect = true;

            // --- TAB 1: TRANG BỊ (2-Page Spread: Left = Weapons/Bag, Right = Status/Details) ---
            var bagTabPanel = CreateUiChild("BagTabPanel", bookCover.transform);
            SetAnchored(bagTabPanel.GetComponent<RectTransform>(), 0.05f, 0.08f, 0.95f, 0.93f);

            // Left Page dark sepia header ("Vũ Khí")
            var leftHdr = CreateSepiaHeader("WeaponsHeader", bagTabPanel.transform, "Vũ Khí & Túi Đồ", 0.01f, 0.90f, 0.47f, 0.985f);
            var chainCapTxt = CreateTmpChild("ChainCapacityText", bagTabPanel.transform, "Chuỗi: 3/3 (Max 24)", 17, TextAlignmentOptions.MidlineLeft, new Color(0.24f, 0.15f, 0.10f));
            SetAnchored(chainCapTxt.rectTransform, 0.01f, 0.84f, 0.47f, 0.895f);

            // Right Page Boss Chest bar
            var rightHdr = CreateSepiaHeader("DetailsHeader", bagTabPanel.transform, "Chi Tiết & Rương", 0.53f, 0.90f, 0.99f, 0.985f);
            var bossChestBtn = CreateButton("OpenBossChestButton", bagTabPanel.transform, "Mở Rương Boss (0)", "Buttons/UI_Flat_Button01a_1.png", 17, out var bossChestBtnTxt);
            SetAnchored(bossChestBtn.GetComponent<RectTransform>(), 0.53f, 0.80f, 0.99f, 0.885f);

            var bossChestResTxt = CreateTmpChild("BossChestResultText", bagTabPanel.transform, "", 15, TextAlignmentOptions.Center, new Color(0.55f, 0.28f, 0.05f));
            SetAnchored(bossChestResTxt.rectTransform, 0.53f, 0.745f, 0.99f, 0.795f);

            var invGridUi = BuildInventoryBookPanel(bagTabPanel.transform, slotPrefab);

            // --- TAB 2: THIÊN PHÚ (2-Page Spread: Left = Hero Stats, Right = 2x4 Talent Grid) ---
            var talentTabPanel = CreateUiChild("TalentTabPanel", bookCover.transform);
            SetAnchored(talentTabPanel.GetComponent<RectTransform>(), 0.05f, 0.08f, 0.95f, 0.93f);

            CreateSepiaHeader("StatsHeader", talentTabPanel.transform, "CHỈ SỐ HERO", 0.01f, 0.90f, 0.47f, 0.985f);
            var statsSummaryTxt = CreateTmpChild("HeroStatsSummaryText", talentTabPanel.transform, "Chỉ số Hero...", 19, TextAlignmentOptions.TopLeft, new Color(0.22f, 0.14f, 0.09f));
            SetAnchored(statsSummaryTxt.rectTransform, 0.02f, 0.06f, 0.46f, 0.87f);

            var talentTreeUi = BuildTalentBookPanel(talentTabPanel.transform);
            talentTabPanel.SetActive(false);

            // --- TAB 3: CÀI ĐẶT (2-Page Spread: Left = Menu List, Right = Volume & Status) ---
            var settingsTabPanel = CreateUiChild("SettingsTabPanel", bookCover.transform);
            SetAnchored(settingsTabPanel.GetComponent<RectTransform>(), 0.05f, 0.08f, 0.95f, 0.93f);

            CreateSepiaHeader("SettingsLeftHeader", settingsTabPanel.transform, "Tùy Chọn", 0.01f, 0.90f, 0.47f, 0.985f);
            var langBtn = CreateButton("LanguageToggleButton", settingsTabPanel.transform, "Ngôn ngữ: Tiếng Việt", "Buttons/UI_Flat_Button01a_1.png", 19, out var langTxt);
            SetAnchored(langBtn.GetComponent<RectTransform>(), 0.02f, 0.72f, 0.46f, 0.84f);

            var saveBtn = CreateButton("ManualSaveButton", settingsTabPanel.transform, "Lưu Tiến Trình", "Buttons/UI_Flat_Button01a_1.png", 19, out _);
            SetAnchored(saveBtn.GetComponent<RectTransform>(), 0.02f, 0.56f, 0.46f, 0.68f);

            var pauseBtn = CreateButton("PauseButton", settingsTabPanel.transform, "Tạm Dừng", "Buttons/UI_Flat_Button02a_1.png", 19, out var pauseTxt);
            SetAnchored(pauseBtn.GetComponent<RectTransform>(), 0.02f, 0.40f, 0.46f, 0.52f);

            var menuBtn = CreateButton("MainMenuButton", settingsTabPanel.transform, "Về Menu Chính", "Buttons/UI_Flat_Button02a_1.png", 19, out _);
            SetAnchored(menuBtn.GetComponent<RectTransform>(), 0.02f, 0.24f, 0.46f, 0.36f);

            CreateSepiaHeader("SettingsRightHeader", settingsTabPanel.transform, "Âm Thanh", 0.53f, 0.90f, 0.99f, 0.985f);
            var volLbl = CreateTmpChild("VolumeLabel", settingsTabPanel.transform, "Âm lượng tổng:", 22, TextAlignmentOptions.MidlineLeft, new Color(0.22f, 0.14f, 0.09f));
            SetAnchored(volLbl.rectTransform, 0.54f, 0.74f, 0.98f, 0.84f);
            var volSlider = CreateSlider("MasterVolumeSlider", settingsTabPanel.transform, new Color(0.84f, 0.56f, 0.18f, 1f), out _);
            SetAnchored(volSlider.GetComponent<RectTransform>(), 0.54f, 0.65f, 0.98f, 0.72f);
            volSlider.interactable = true;
            volSlider.value = 1f;

            var saveFbTxt = CreateTmpChild("SaveFeedbackText", settingsTabPanel.transform, "", 18, TextAlignmentOptions.Center, new Color(0.12f, 0.45f, 0.18f));
            SetAnchored(saveFbTxt.rectTransform, 0.54f, 0.44f, 0.98f, 0.54f);

            settingsTabPanel.SetActive(false);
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
            so.FindProperty("bagTabPanel").objectReferenceValue = bagTabPanel;
            so.FindProperty("talentTabPanel").objectReferenceValue = talentTabPanel;
            so.FindProperty("settingsTabPanel").objectReferenceValue = settingsTabPanel;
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

        private static InventoryGridUI BuildInventoryBookPanel(Transform parent, EquipmentSlotUI slotPrefab)
        {
            var panel = CreateUiChild("InventoryPanel", parent);
            SetAnchored(panel.GetComponent<RectTransform>(), 0f, 0f, 1f, 0.835f);

            // Left Page: Weight bar + Equipped Loadout + 6x4 Bag Storage
            var weightSlider = CreateSlider("WeightSlider", panel.transform, new Color(0.85f, 0.56f, 0.16f, 1f), out _);
            SetAnchored(weightSlider.GetComponent<RectTransform>(), 0.01f, 0.92f, 0.47f, 0.99f);
            var weightTxt = CreateTmpChild("WeightText", weightSlider.transform, "Tải Trọng: 0/10 W | Ô: 0/3", 15, TextAlignmentOptions.Center, Color.white);
            StretchFull(weightTxt.rectTransform, 0);

            var loadoutRoot = CreateUiChild("LoadoutRoot", panel.transform);
            SetAnchored(loadoutRoot.GetComponent<RectTransform>(), 0.01f, 0.72f, 0.47f, 0.89f);
            var loadoutGrid = loadoutRoot.AddComponent<GridLayoutGroup>();
            loadoutGrid.cellSize = new Vector2(62, 62);
            loadoutGrid.spacing = new Vector2(8, 6);
            loadoutGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            loadoutGrid.constraintCount = 6;
            loadoutGrid.childAlignment = TextAnchor.UpperLeft;

            var storageRoot = CreateUiChild("StorageGridRoot", panel.transform);
            SetAnchored(storageRoot.GetComponent<RectTransform>(), 0.01f, 0.04f, 0.47f, 0.69f);
            var storageGrid = storageRoot.AddComponent<GridLayoutGroup>();
            storageGrid.cellSize = new Vector2(60, 60);
            storageGrid.spacing = new Vector2(8, 8);
            storageGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            storageGrid.constraintCount = 6;
            storageGrid.childAlignment = TextAnchor.UpperCenter;

            // Right Page: Item Details Card
            var details = CreatePanel("DetailsPanel", panel.transform, "Panels/UI_TravelBook_Popup01a.png", Color.white);
            SetAnchored(details.GetComponent<RectTransform>(), 0.53f, 0.04f, 0.99f, 0.86f);

            var itemIconGo = CreateUiChild("ItemIcon", details.transform);
            SetAnchored(itemIconGo.GetComponent<RectTransform>(), 0.06f, 0.66f, 0.28f, 0.92f);
            var itemIcon = itemIconGo.AddComponent<Image>();
            itemIcon.sprite = LoadUiSprite("Items/sword1.png");
            itemIcon.preserveAspect = true;

            var itemNameTxt = CreateTmpChild("ItemNameText", details.transform, "Chọn trang bị", 20, TextAlignmentOptions.MidlineLeft, new Color(0.20f, 0.13f, 0.07f));
            SetAnchored(itemNameTxt.rectTransform, 0.31f, 0.76f, 0.95f, 0.92f);

            var elemBadgeTxt = CreateTmpChild("ElementBadgeText", details.transform, "Hệ: Hỏa | 2W", 16, TextAlignmentOptions.MidlineLeft, new Color(0.32f, 0.22f, 0.14f));
            SetAnchored(elemBadgeTxt.rectTransform, 0.31f, 0.62f, 0.95f, 0.75f);

            var statsTxt = CreateTmpChild("StatsText", details.transform, "", 16, TextAlignmentOptions.TopLeft, new Color(0.18f, 0.13f, 0.08f));
            SetAnchored(statsTxt.rectTransform, 0.06f, 0.24f, 0.94f, 0.60f);

            var equipBtn = CreateButton("EquipButton", details.transform, "Trang Bị", "Buttons/UI_Flat_Button01a_1.png", 16, out _);
            SetAnchored(equipBtn.GetComponent<RectTransform>(), 0.04f, 0.05f, 0.34f, 0.21f);

            var unequipBtn = CreateButton("UnequipButton", details.transform, "Tháo Ra", "Buttons/UI_Flat_Button02a_1.png", 16, out _);
            SetAnchored(unequipBtn.GetComponent<RectTransform>(), 0.04f, 0.05f, 0.34f, 0.21f);

            var upgradeBtn = CreateButton("UpgradeButton", details.transform, "Nâng", "Buttons/UI_Flat_Button01a_1.png", 16, out _);
            SetAnchored(upgradeBtn.GetComponent<RectTransform>(), 0.36f, 0.05f, 0.66f, 0.21f);

            var sellBtn = CreateButton("SellButton", details.transform, "Bán", "Buttons/UI_Flat_Button02a_1.png", 16, out _);
            SetAnchored(sellBtn.GetComponent<RectTransform>(), 0.68f, 0.05f, 0.96f, 0.21f);

            var invUi = panel.AddComponent<InventoryGridUI>();
            var so = new SerializedObject(invUi);
            so.FindProperty("storageGridRoot").objectReferenceValue = storageRoot.transform;
            so.FindProperty("loadoutRoot").objectReferenceValue = loadoutRoot.transform;
            so.FindProperty("slotPrefab").objectReferenceValue = slotPrefab;
            so.FindProperty("weightSlider").objectReferenceValue = weightSlider;
            so.FindProperty("weightText").objectReferenceValue = weightTxt;
            so.FindProperty("detailsPanel").objectReferenceValue = details;
            so.FindProperty("itemIconImage").objectReferenceValue = itemIcon;
            so.FindProperty("fallbackItemSprite").objectReferenceValue = LoadUiSprite("Items/sword1.png");
            so.FindProperty("itemNameText").objectReferenceValue = itemNameTxt;
            so.FindProperty("elementBadgeText").objectReferenceValue = elemBadgeTxt;
            so.FindProperty("statsText").objectReferenceValue = statsTxt;
            so.FindProperty("equipButton").objectReferenceValue = equipBtn;
            so.FindProperty("unequipButton").objectReferenceValue = unequipBtn;
            so.FindProperty("upgradeButton").objectReferenceValue = upgradeBtn;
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
            levelText = CreateTmpChild("LevelText", card.transform, $"{nodeName}\nCấp 0", 14, TextAlignmentOptions.MidlineLeft, new Color(1f, 0.953f, 0.839f));
            SetAnchored(levelText.rectTransform, 0.25f, 0.08f, 0.74f, 0.92f);

            var btn = CreateButton("UpgradeBtn", card.transform, "+", "Buttons/UI_Flat_ButtonPlus01a.png", 18, out _);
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

            var skillName = CreateTmpChild("SkillNameText", panel.transform, "Chờ kỹ năng...", 18, TextAlignmentOptions.MidlineLeft, Color.white);
            SetAnchored(skillName.rectTransform, 0.14f, 0.50f, 0.72f, 0.92f);

            var castTime = CreateTmpChild("CastTimeText", panel.transform, "0.0s", 16, TextAlignmentOptions.MidlineRight, Color.yellow);
            SetAnchored(castTime.rectTransform, 0.74f, 0.50f, 0.98f, 0.92f);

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
                SetAnchored(bottomDock.GetComponent<RectTransform>(), 0f, 0f, 1f, 0.36f);
                var bdImg = bottomDock.AddComponent<Image>();
                bdImg.color = new Color(0.04f, 0.05f, 0.07f, 0.62f);
                bdImg.raycastTarget = false;

                // Top RPG Title Banner
                var banner = CreatePanel("TitleBanner", safeRoot, "Panels/UI_Flat_Banner02a.png", new Color(0.24f, 0.16f, 0.11f, 0.96f));
                SetAnchored(banner.GetComponent<RectTransform>(), 0.06f, 0.78f, 0.94f, 0.93f);
                var titleTxt = CreateTmpChild("TitleText", banner.transform, "ENDLESS BATTLE\n<size=28>TRAVELBOOK HERO</size>", 46, TextAlignmentOptions.Center, new Color(1f, 0.88f, 0.38f));
                titleTxt.outlineWidth = 0.22f;
                titleTxt.outlineColor = new Color32(28, 16, 8, 255);
                SetAnchored(titleTxt.rectTransform, 0.08f, 0.14f, 0.92f, 0.90f);

                // Compact Save Slot Selector Pills (Horizontal 3-pill strip)
                var selectedSlotTxt = CreateTmpChild("SelectedSlotText", bottomDock.transform, "Ô Lưu Đang Chọn: Slot 1", 24, TextAlignmentOptions.Center, new Color(1f, 0.94f, 0.80f));
                SetAnchored(selectedSlotTxt.rectTransform, 0.08f, 0.82f, 0.92f, 0.95f);

                var slotBtns = new Button[3];
                var slotTxts = new TextMeshProUGUI[3];
                for (int i = 0; i < 3; i++)
                {
                    float minX = 0.06f + i * 0.30f;
                    slotBtns[i] = CreateButton($"Slot{i + 1}Button", bottomDock.transform, $"Slot {i + 1}", "Buttons/UI_Flat_Button01a_1.png", 24, out slotTxts[i]);
                    SetAnchored(slotBtns[i].GetComponent<RectTransform>(), minX, 0.62f, minX + 0.28f, 0.79f);
                }

                // Prominent Primary CTA Button
                var playBtn = CreateButton("PlayButton", bottomDock.transform, "BẮT ĐẦU CHIẾN ĐẤU", "Buttons/UI_Flat_Button01a_1.png", 34, out _);
                playBtn.GetComponent<Image>().color = new Color(1f, 0.86f, 0.42f, 1f);
                SetAnchored(playBtn.GetComponent<RectTransform>(), 0.10f, 0.34f, 0.90f, 0.56f);

                // Secondary Action Buttons
                var settingsBtn = CreateButton("SettingsButton", bottomDock.transform, "Cài Đặt", "Buttons/UI_Flat_Button02a_1.png", 26, out _);
                SetAnchored(settingsBtn.GetComponent<RectTransform>(), 0.10f, 0.10f, 0.48f, 0.28f);

                var quitBtn = CreateButton("QuitButton", bottomDock.transform, "Thoát", "Buttons/UI_Flat_Button02a_1.png", 26, out _);
                SetAnchored(quitBtn.GetComponent<RectTransform>(), 0.52f, 0.10f, 0.90f, 0.28f);

                // Settings Popup
                var settingsPanel = CreatePanel("SettingsPanel", safeRoot, "Panels/UI_TravelBook_Popup01a.png", Color.white);
                SetAnchored(settingsPanel.GetComponent<RectTransform>(), 0.08f, 0.32f, 0.92f, 0.68f);

                var settingsTitle = CreateTmpChild("SettingsTitle", settingsPanel.transform, "CÀI ĐẶT HỆ THỐNG", 32, TextAlignmentOptions.Center, new Color(0.20f, 0.13f, 0.08f));
                SetAnchored(settingsTitle.rectTransform, 0.08f, 0.76f, 0.92f, 0.92f);

                var volLabel = CreateTmpChild("VolumeLabel", settingsPanel.transform, "Âm lượng tổng:", 26, TextAlignmentOptions.MidlineLeft, new Color(0.20f, 0.13f, 0.08f));
                SetAnchored(volLabel.rectTransform, 0.08f, 0.56f, 0.92f, 0.68f);
                var volSlider = CreateSlider("MasterVolumeSlider", settingsPanel.transform, new Color(0.85f, 0.56f, 0.16f, 1f), out _);
                SetAnchored(volSlider.GetComponent<RectTransform>(), 0.08f, 0.44f, 0.92f, 0.54f);
                volSlider.interactable = true;
                volSlider.value = 1f;

                var closeBtn = CreateButton("SettingsCloseButton", settingsPanel.transform, "Đóng", "Buttons/UI_Flat_Button01a_1.png", 26, out _);
                SetAnchored(closeBtn.GetComponent<RectTransform>(), 0.22f, 0.12f, 0.78f, 0.28f);
                settingsPanel.SetActive(false);

                var menuUi = go.AddComponent<MainMenuUI>();
                var so = new SerializedObject(menuUi);
                so.FindProperty("playButton").objectReferenceValue = playBtn;
                so.FindProperty("settingsButton").objectReferenceValue = settingsBtn;
                so.FindProperty("quitButton").objectReferenceValue = quitBtn;
                so.FindProperty("selectedSlotText").objectReferenceValue = selectedSlotTxt;
                so.FindProperty("settingsPanel").objectReferenceValue = settingsPanel;
                so.FindProperty("settingsCloseButton").objectReferenceValue = closeBtn;
                so.FindProperty("masterVolumeSlider").objectReferenceValue = volSlider;

                var slotButtonsProp = so.FindProperty("slotButtons");
                slotButtonsProp.arraySize = 3;
                var slotLabelsProp = so.FindProperty("slotLabels");
                slotLabelsProp.arraySize = 3;
                for (int i = 0; i < 3; i++)
                {
                    slotButtonsProp.GetArrayElementAtIndex(i).objectReferenceValue = slotBtns[i];
                    slotLabelsProp.GetArrayElementAtIndex(i).objectReferenceValue = slotTxts[i];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            });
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

        private static GameObject CreateSepiaHeader(string name, Transform parent, string title, float minX, float minY, float maxX, float maxY)
        {
            var bar = CreatePanel(name, parent, "Panels/UI_TravelBook_Slot01a.png", new Color(0.28f, 0.17f, 0.13f, 1f));
            SetAnchored(bar.GetComponent<RectTransform>(), minX, minY, maxX, maxY);
            var txt = CreateTmpChild("Title", bar.transform, title, 20, TextAlignmentOptions.Center, new Color(1f, 0.95f, 0.84f));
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
