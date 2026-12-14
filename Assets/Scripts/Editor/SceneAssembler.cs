#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core;
using EndlessBattle.Persistence;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Progression.Player;
using EndlessBattle.Progression.Waves;
using EndlessBattle.UI.HUD;
using EndlessBattle.UI.Windows;
using EndlessBattle.Visuals;

public static class SceneAssembler
{
    private const string MAIN_MENU_SCENE = "Assets/Scenes/MainMenu.unity";
    private const string GAMEPLAY_SCENE = "Assets/Scenes/Gameplay.unity";
    private const string FOREST_DIR = "Assets/Sprites/Background/Forest";

    private static readonly (string fileName, int sortingOrder, float speedFactor, float alpha)[] ForestLayers =
    {
        ("Layer_0011_0.png", -120, 0.05f, 1.0f),
        ("Layer_0010_1.png", -110, 0.10f, 1.0f),
        ("Layer_0009_2.png", -100, 0.18f, 1.0f),
        ("Layer_0008_3.png", -90,  0.26f, 1.0f),
        ("Layer_0007_Lights.png", -80, 0.30f, 0.35f),
        ("Layer_0006_4.png", -70,  0.38f, 1.0f),
        ("Layer_0005_5.png", -60,  0.48f, 1.0f),
        ("Layer_0004_Lights.png", -50, 0.54f, 0.35f),
        ("Layer_0003_6.png", -40,  0.66f, 1.0f),
        ("Layer_0002_7.png", -30,  0.78f, 1.0f),
        ("Layer_0001_8.png", -20,  0.90f, 1.0f),
        ("Layer_0000_9.png", -10,  1.00f, 1.0f)
    };

    public static void AssembleGameplayScene()
    {
        EnsureDirectory(MAIN_MENU_SCENE);
        EnsureDirectory(GAMEPLAY_SCENE);

        // Lock Portrait 9:16 player settings (1080x1920)
        PlayerSettings.defaultScreenWidth = 1080;
        PlayerSettings.defaultScreenHeight = 1920;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

        BuildMainMenuScene();
        BuildGameplayScene();
        RegisterBuildSettingsAndStartScene();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SceneAssembler] Successfully assembled Portrait 9:16 MainMenu.unity and Gameplay.unity.");
    }

    private static void BuildMainMenuScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Frame the forest path & walking Hero clearly ABOVE BottomMenuDock (0..34%)
        CreateCamera("Main Camera", new Vector3(0f, -1.35f, -10f), 6.8f, new Color(0.051f, 0.067f, 0.071f, 1f));
        CreateEventSystem();
        CreateParallaxForest(startScrolling: true);

        // Alive Hero walking on the forest path in MainMenu
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Player.prefab");
        if (playerPrefab != null)
        {
            var menuHero = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            menuHero.name = "MenuHeroShowcase";
            menuHero.transform.position = new Vector3(0f, -3.55f, 0f);
            var combat = menuHero.GetComponent<EndlessBattle.Combat.Entities.CombatEntity>();
            if (combat != null) Object.DestroyImmediate(combat);
            var anim = menuHero.GetComponent<SpriteSheetAnimator>();
            if (anim != null) anim.SetMoving(true);
        }

        var menuPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/MainMenuCanvas.prefab");
        if (menuPrefab != null)
        {
            var menuInstance = (GameObject)PrefabUtility.InstantiatePrefab(menuPrefab);
            menuInstance.name = "MainMenuCanvas";
        }
        else
        {
            BuildFallbackMainMenuCanvas();
        }

        EditorSceneManager.SaveScene(scene, MAIN_MENU_SCENE);
    }

    private static void BuildFallbackMainMenuCanvas()
    {
        Font uiFont = LoadUIFont();

        var canvasGo = new GameObject("MainMenuCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        var bgGo = CreateUIObject("Background", canvasGo.transform);
        StretchFull(bgGo.GetComponent<RectTransform>());
        var bgImg = bgGo.AddComponent<Image>();
        bgImg.color = new Color(0.08f, 0.06f, 0.12f, 0.72f);

        var titleGo = CreateUIObject("TitleText", canvasGo.transform);
        var titleRt = titleGo.GetComponent<RectTransform>();
        titleRt.anchorMin = new Vector2(0.5f, 0.80f);
        titleRt.anchorMax = new Vector2(0.5f, 0.90f);
        titleRt.sizeDelta = new Vector2(920f, 120f);
        var titleTxt = titleGo.AddComponent<Text>();
        titleTxt.text = "ENDLESS BATTLE";
        titleTxt.font = uiFont;
        titleTxt.fontSize = 64;
        titleTxt.alignment = TextAnchor.MiddleCenter;
        titleTxt.color = new Color(1f, 0.85f, 0.35f, 1f);

        var slotButtons = new Button[3];
        var slotLabels = new Text[3];
        for (int i = 0; i < 3; i++)
        {
            float yPos = 0.64f - i * 0.08f;
            var (btn, lbl) = CreateButton(
                $"SlotButton_{i + 1}",
                canvasGo.transform,
                new Vector2(0.5f, yPos),
                new Vector2(820f, 96f),
                $"Slot {i + 1}: Trống (Mới)",
                uiFont,
                new Color(0.20f, 0.18f, 0.30f, 0.95f));
            slotButtons[i] = btn;
            slotLabels[i] = lbl;
        }

        var (continueBtn, _) = CreateButton("ContinueButton", canvasGo.transform, new Vector2(0.5f, 0.35f), new Vector2(680f, 96f), "TIẾP TỤC", uiFont, new Color(0.18f, 0.52f, 0.32f, 1f));
        var (newGameBtn, _) = CreateButton("NewGameButton", canvasGo.transform, new Vector2(0.5f, 0.27f), new Vector2(680f, 96f), "CHƠI MỚI", uiFont, new Color(0.22f, 0.40f, 0.68f, 1f));
        var (settingsBtn, _) = CreateButton("SettingsButton", canvasGo.transform, new Vector2(0.5f, 0.19f), new Vector2(680f, 84f), "CÀI ĐẶT", uiFont, new Color(0.32f, 0.30f, 0.42f, 1f));
        var (quitBtn, _) = CreateButton("QuitButton", canvasGo.transform, new Vector2(0.5f, 0.12f), new Vector2(680f, 84f), "THOÁT", uiFont, new Color(0.55f, 0.20f, 0.22f, 1f));

        var settingsPanel = CreateUIObject("SettingsPanel", canvasGo.transform);
        var spRt = settingsPanel.GetComponent<RectTransform>();
        spRt.anchorMin = new Vector2(0.10f, 0.25f);
        spRt.anchorMax = new Vector2(0.90f, 0.75f);
        spRt.offsetMin = Vector2.zero;
        spRt.offsetMax = Vector2.zero;
        var spImg = settingsPanel.AddComponent<Image>();
        spImg.color = new Color(0.14f, 0.12f, 0.22f, 0.96f);

        var (langBtn, langTxt) = CreateButton("LanguageButton", settingsPanel.transform, new Vector2(0.5f, 0.62f), new Vector2(540f, 80f), "Ngôn ngữ: Tiếng Việt", uiFont, new Color(0.25f, 0.35f, 0.52f, 1f));
        var (closeSettingsBtn, _) = CreateButton("CloseSettingsButton", settingsPanel.transform, new Vector2(0.5f, 0.22f), new Vector2(360f, 76f), "ĐÓNG", uiFont, new Color(0.5f, 0.25f, 0.25f, 1f));

        var volSliderGo = CreateUIObject("MasterVolumeSlider", settingsPanel.transform);
        var vsRt = volSliderGo.GetComponent<RectTransform>();
        vsRt.anchorMin = new Vector2(0.5f, 0.42f);
        vsRt.anchorMax = new Vector2(0.5f, 0.42f);
        vsRt.sizeDelta = new Vector2(540f, 40f);
        var volSlider = volSliderGo.AddComponent<Slider>();
        volSlider.minValue = 0f;
        volSlider.maxValue = 1f;
        volSlider.value = 0.8f;

        settingsPanel.SetActive(false);

        var ctrlGo = new GameObject("MainMenuController");
        var ctrl = ctrlGo.AddComponent<MainMenuSceneController>();
        var so = new SerializedObject(ctrl);
        var sbProp = so.FindProperty("slotButtons");
        if (sbProp != null)
        {
            sbProp.arraySize = 3;
            for (int i = 0; i < 3; i++) sbProp.GetArrayElementAtIndex(i).objectReferenceValue = slotButtons[i];
        }
        var slProp = so.FindProperty("slotLabels");
        if (slProp != null)
        {
            slProp.arraySize = 3;
            for (int i = 0; i < 3; i++) slProp.GetArrayElementAtIndex(i).objectReferenceValue = slotLabels[i];
        }
        AssignObj(so, "continueButton", continueBtn);
        AssignObj(so, "newGameButton", newGameBtn);
        AssignObj(so, "settingsButton", settingsBtn);
        AssignObj(so, "quitButton", quitBtn);
        AssignObj(so, "settingsPanel", settingsPanel);
        AssignObj(so, "masterVolumeSlider", volSlider);
        AssignObj(so, "languageToggleButton", langBtn);
        AssignObj(so, "languageLabel", langTxt);
        AssignObj(so, "closeSettingsButton", closeSettingsBtn);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildGameplayScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Portrait 9:16 Camera (Ortho 6.8 -> ~7.65w x 13.6h units, characters fill frame nicely)
        CreateCamera("Main Camera", new Vector3(0f, 0.35f, -10f), 6.8f, new Color(0.051f, 0.067f, 0.071f, 1f));
        CreateEventSystem();

        // 1. 12-Layer Free Pixel Art Forest Parallax
        var parallax = CreateParallaxForest(startScrolling: false);

        // 2. Spatial Slot Markers (Portrait 9:16)
        CreateSpatialSlotMarkers();

        // 3. Instantiate Portrait HUDCanvas Prefab
        var hudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/HUDCanvas.prefab");
        if (hudPrefab != null)
        {
            var hudInstance = (GameObject)PrefabUtility.InstantiatePrefab(hudPrefab);
            hudInstance.name = "HUDCanvas";
        }
        else
        {
            Debug.LogWarning("[SceneAssembler] HUDCanvas.prefab not found; creating minimal Portrait fallback HUDCanvas.");
            var hudInstance = new GameObject("HUDCanvas");
            var c = hudInstance.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = hudInstance.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            hudInstance.AddComponent<GraphicRaycaster>();
            hudInstance.AddComponent<BattleHUD>();
        }

        // 4. Instantiate Player Prefab at P_Center (-2.6, -1.2, 0)
        var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Player.prefab");
        if (playerPrefab != null)
        {
            var playerGo = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            playerGo.name = "Player";
            playerGo.transform.position = new Vector3(-2.05f, -3.55f, 0f);
        }
        else
        {
            Debug.LogError("[SceneAssembler] Player.prefab not found at Assets/Prefabs/Characters/Player.prefab!");
        }

        // 5. VfxPoolManager with auto-discovered VFX prefabs
        var vfxMgrGo = new GameObject("VfxPoolManager");
        var vfxMgr = vfxMgrGo.AddComponent<VfxPoolManager>();
        PopulateVfxPoolManager(vfxMgr);

        // 6. GameController & Master Scene Loop
        var gcGo = new GameObject("GameController");
        var battleField = gcGo.AddComponent<BattleFieldManager>();
        var progression = gcGo.AddComponent<PlayerProgression>();
        var talents = gcGo.AddComponent<TalentTreeManager>();
        var inventory = gcGo.AddComponent<InventoryManager>();
        var spawner = gcGo.AddComponent<WaveSpawner>();
        var rounds = gcGo.AddComponent<RoundManager>();
        var saveCoord = gcGo.AddComponent<GameSaveCoordinator>();
        var weaponShowcase = gcGo.AddComponent<WeaponCastShowcase>();
        var feelDirector = gcGo.AddComponent<GameFeelDirector>();
        var deliveryVfxDirector = gcGo.AddComponent<SkillDeliveryVfxDirector>();
        var sceneCtrl = gcGo.AddComponent<EndlessBattleSceneController>();

        // Ensure Live Tuning GameFeelConfigSO asset exists and wire it
        const string feelCfgPath = "Assets/Resources/GameData/GameFeelConfig.asset";
        var feelCfg = AssetDatabase.LoadAssetAtPath<GameFeelConfigSO>(feelCfgPath);
        if (feelCfg == null)
        {
            EnsureDirectory(feelCfgPath);
            feelCfg = ScriptableObject.CreateInstance<GameFeelConfigSO>();
            AssetDatabase.CreateAsset(feelCfg, feelCfgPath);
        }
        var feelSo = new SerializedObject(feelDirector);
        AssignObj(feelSo, "config", feelCfg);
        feelSo.ApplyModifiedPropertiesWithoutUndo();

        var enemyPrefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Characters/Enemies" });
        GameObject defaultEnemyPrefab = enemyPrefabs != null && enemyPrefabs.Length > 0
            ? AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(enemyPrefabs[0]))
            : null;
        var healthBarPrefab = AssetDatabase.LoadAssetAtPath<EntityHealthBarUI>("Assets/Prefabs/UI/EntityHealthBarUI.prefab")
            ?? AssetDatabase.LoadAssetAtPath<EntityHealthBarUI>("Assets/Prefabs/UI/EntityHealthBar.prefab");

        var so = new SerializedObject(sceneCtrl);
        AssignObj(so, "playerPrefab", playerPrefab);
        AssignObj(so, "defaultEnemyPrefab", defaultEnemyPrefab);
        AssignObj(so, "healthBarPrefab", healthBarPrefab);
        AssignObj(so, "battleField", battleField);
        AssignObj(so, "playerProgression", progression);
        AssignObj(so, "talentTreeManager", talents);
        AssignObj(so, "inventoryManager", inventory);
        AssignObj(so, "waveSpawner", spawner);
        AssignObj(so, "roundManager", rounds);
        AssignObj(so, "saveCoordinator", saveCoord);
        AssignObj(so, "vfxPoolManager", vfxMgr);
        AssignObj(so, "parallaxForest", parallax);
        AssignObj(so, "weaponCastShowcase", weaponShowcase);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, GAMEPLAY_SCENE);
    }

    private static ParallaxForestController CreateParallaxForest(bool startScrolling)
    {
        var root = new GameObject("ParallaxForest");
        root.transform.position = new Vector3(0f, 6.35f, 5f);
        var ctrl = root.AddComponent<ParallaxForestController>();

        var layerConfigs = new List<ParallaxLayerConfig>();
        const float layerScale = 0.92f;

        var allThemes = Resources.LoadAll<EndlessBattle.Data.ScriptableObjects.Visuals.BackgroundThemeSO>("GameData/Backgrounds");
        EndlessBattle.Data.ScriptableObjects.Visuals.BackgroundThemeSO defaultTheme = null;
        if (allThemes != null)
        {
            // Prefer theme flagged IsDefaultTheme; fallback to verified theme with highest layer count.
            int bestLayerCount = -1;
            foreach (var t in allThemes)
            {
                if (t == null) continue;
                if (t.IsDefaultTheme)
                {
                    defaultTheme = t;
                    break;
                }
                if (!t.IsVerified || t.Layers == null) continue;
                int count = t.Layers.Count;
                if (count > bestLayerCount)
                {
                    bestLayerCount = count;
                    defaultTheme = t;
                }
            }
            if (defaultTheme == null && allThemes.Length > 0) defaultTheme = allThemes[0];
        }
        if (defaultTheme != null && defaultTheme.Layers != null && defaultTheme.Layers.Count > 0)
        {
            for (int i = 0; i < defaultTheme.Layers.Count; i++)
            {
                var entry = defaultTheme.Layers[i];
                if (entry == null || entry.Sprite == null) continue;
                float width = entry.Sprite.bounds.size.x * layerScale;
                var layerParent = new GameObject($"Layer_{i:00}_{entry.LayerName}");
                layerParent.transform.SetParent(root.transform, false);

                var tileA = CreateForestTile("TileA", layerParent.transform, entry.Sprite, entry.SortingOrder, entry.BaseAlpha, layerScale, -width);
                var tileB = CreateForestTile("TileB", layerParent.transform, entry.Sprite, entry.SortingOrder, entry.BaseAlpha, layerScale, 0f);
                var tileC = CreateForestTile("TileC", layerParent.transform, entry.Sprite, entry.SortingOrder, entry.BaseAlpha, layerScale, width);

                layerConfigs.Add(new ParallaxLayerConfig
                {
                    TileA = tileA,
                    TileB = tileB,
                    TileC = tileC,
                    SpeedFactor = entry.SpeedFactor,
                    TileWidth = width,
                    AmbientDriftSpeed = entry.AmbientDriftSpeed,
                    SwayAmplitude = entry.SwayAmplitude,
                    SwayFrequency = entry.SwayFrequency > 0.01f ? entry.SwayFrequency : 1.6f,
                    BaseYOffset = entry.YOffset
                });
            }
        }
        else
        {
            for (int i = 0; i < ForestLayers.Length; i++)
            {
                var spec = ForestLayers[i];
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{FOREST_DIR}/{spec.fileName}");
                if (sprite == null) continue;

                float width = sprite.bounds.size.x * layerScale;

                var layerParent = new GameObject($"Layer_{i:00}_{Path.GetFileNameWithoutExtension(spec.fileName)}");
                layerParent.transform.SetParent(root.transform, false);

                var tileA = CreateForestTile("TileA", layerParent.transform, sprite, spec.sortingOrder, spec.alpha, layerScale, -width);
                var tileB = CreateForestTile("TileB", layerParent.transform, sprite, spec.sortingOrder, spec.alpha, layerScale, 0f);
                var tileC = CreateForestTile("TileC", layerParent.transform, sprite, spec.sortingOrder, spec.alpha, layerScale, width);

                layerConfigs.Add(new ParallaxLayerConfig
                {
                    TileA = tileA,
                    TileB = tileB,
                    TileC = tileC,
                    SpeedFactor = spec.speedFactor,
                    TileWidth = width
                });
            }
        }

        ctrl.SetLayers(layerConfigs.ToArray());
        ctrl.SetScrolling(startScrolling);

        var so = new SerializedObject(ctrl);
        var layersProp = so.FindProperty("layers");
        if (layersProp != null)
        {
            layersProp.arraySize = layerConfigs.Count;
            for (int i = 0; i < layerConfigs.Count; i++)
            {
                var elem = layersProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("TileA").objectReferenceValue = layerConfigs[i].TileA;
                elem.FindPropertyRelative("TileB").objectReferenceValue = layerConfigs[i].TileB;
                elem.FindPropertyRelative("TileC").objectReferenceValue = layerConfigs[i].TileC;
                elem.FindPropertyRelative("SpeedFactor").floatValue = layerConfigs[i].SpeedFactor;
                elem.FindPropertyRelative("TileWidth").floatValue = layerConfigs[i].TileWidth;
                elem.FindPropertyRelative("AmbientDriftSpeed").floatValue = layerConfigs[i].AmbientDriftSpeed;
                elem.FindPropertyRelative("SwayAmplitude").floatValue = layerConfigs[i].SwayAmplitude;
                elem.FindPropertyRelative("SwayFrequency").floatValue = layerConfigs[i].SwayFrequency;
                elem.FindPropertyRelative("BaseYOffset").floatValue = layerConfigs[i].BaseYOffset;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        int floorOrder = defaultTheme != null ? defaultTheme.EffectiveFloorFillSortingOrder : -125;
        Color floorColor = defaultTheme != null ? defaultTheme.FloorFillColor : new Color(0.051f, 0.067f, 0.071f, 1f);
        CreateForestFloorFill(floorOrder, floorColor);
        return ctrl;
    }

    private static void CreateForestFloorFill(int sortingOrder, Color floorColor)
    {
        const string fillPath = FOREST_DIR + "/GroundFill.png";
        if (!File.Exists(fillPath))
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(fillPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(fillPath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(fillPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 4f;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }

        var fillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(fillPath);
        if (fillSprite == null) return;

        var fillGo = new GameObject("ForestFloorFill");
        fillGo.transform.position = new Vector3(0f, -5.55f, 5f);
        fillGo.transform.localScale = new Vector3(50f, 9.2f, 1f);
        var sr = fillGo.AddComponent<SpriteRenderer>();
        sr.sprite = fillSprite;
        sr.sortingOrder = sortingOrder;
        sr.color = floorColor;
    }

    private static Transform CreateForestTile(string name, Transform parent, Sprite sprite, int sortingOrder, float alpha, float scale, float offsetX)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(offsetX, 0f, 0f);
        go.transform.localScale = Vector3.one * scale;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = sortingOrder;
        sr.color = new Color(1f, 1f, 1f, alpha);
        return go.transform;
    }

    private static void PopulateVfxPoolManager(VfxPoolManager vfxMgr)
    {
        if (!Directory.Exists("Assets/Prefabs/VFX")) return;

        var guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/VFX" });
        var entries = new List<(string key, VfxPlaybackInstance prefab)>();

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go == null) continue;
            var inst = go.GetComponent<VfxPlaybackInstance>();
            if (inst == null) continue;

            string key = Path.GetFileNameWithoutExtension(path).Replace("VFX_", "").Replace("_", "").ToLowerInvariant();
            entries.Add((key, inst));
        }

        var so = new SerializedObject(vfxMgr);
        var prop = so.FindProperty("vfxPrefabs");
        if (prop != null)
        {
            prop.arraySize = entries.Count;
            for (int i = 0; i < entries.Count; i++)
            {
                var elem = prop.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("Key").stringValue = entries[i].key;
                elem.FindPropertyRelative("Prefab").objectReferenceValue = entries[i].prefab;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CreateSpatialSlotMarkers()
    {
        var markersRoot = new GameObject("SlotMarkers");

        CreateMarker(markersRoot.transform, "Slot_P_Back", new Vector3(-2.85f, -4.35f, 0f));
        CreateMarker(markersRoot.transform, "Slot_P_Center", new Vector3(-2.05f, -4.35f, 0f));
        CreateMarker(markersRoot.transform, "Slot_P_Front", new Vector3(-1.25f, -4.35f, 0f));

        for (int i = 0; i < 4; i++)
        {
            CreateMarker(markersRoot.transform, $"Slot_G{i + 1}", new Vector3(0.8f + i * 1.0f, -1.2f, 0f));
        }
        for (int i = 0; i < 4; i++)
        {
            CreateMarker(markersRoot.transform, $"Slot_H{i + 1}", new Vector3(0.8f + i * 1.0f, 0.9f, 0f));
        }
        for (int i = 0; i < 2; i++)
        {
            CreateMarker(markersRoot.transform, $"Slot_SH{i + 1}", new Vector3(1.5f + i * 1.7f, 3.1f, 0f));
        }
    }

    private static void CreateMarker(Transform parent, string name, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        go.transform.position = pos;
    }

    private static void RegisterBuildSettingsAndStartScene()
    {
        var scenes = new[]
        {
            new EditorBuildSettingsScene(MAIN_MENU_SCENE, true),
            new EditorBuildSettingsScene(GAMEPLAY_SCENE, true)
        };
        EditorBuildSettings.scenes = scenes;

        var startScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MAIN_MENU_SCENE);
        if (startScene != null)
        {
            EditorSceneManager.playModeStartScene = startScene;
        }
    }

    private static void CreateCamera(string name, Vector3 pos, float orthoSize, Color bgColor)
    {
        // Background clear camera so 9:16 pillarbox bars stay crisp dark charcoal on wide screens
        var clearCamGo = new GameObject("PillarboxClearCamera");
        var clearCam = clearCamGo.AddComponent<Camera>();
        clearCam.depth = -100;
        clearCam.cullingMask = 0;
        clearCam.clearFlags = CameraClearFlags.SolidColor;
        clearCam.backgroundColor = new Color(0.03f, 0.035f, 0.05f, 1f);

        var camGo = new GameObject(name);
        var cam = camGo.AddComponent<Camera>();
        cam.depth = 0;
        cam.orthographic = true;
        cam.orthographicSize = orthoSize;
        cam.backgroundColor = bgColor;
        cam.clearFlags = CameraClearFlags.SolidColor;
        camGo.AddComponent<PortraitViewportEnforcer>();
        camGo.AddComponent<AudioListener>();
        camGo.tag = "MainCamera";
        camGo.transform.position = pos;
    }

    private static void CreateEventSystem()
    {
        var esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
        var mod = esGo.AddComponent<InputSystemUIInputModule>();
        if (mod.actionsAsset == null)
        {
            mod.AssignDefaultActions();
        }
    }

    private static Font LoadUIFont()
    {
        var custom = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/boldpixels.ttf");
        if (custom != null) return custom;
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static (Button, Text) CreateButton(
        string name,
        Transform parent,
        Vector2 anchorCenter,
        Vector2 size,
        string label,
        Font font,
        Color bgColor)
    {
        var go = CreateUIObject(name, parent);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorCenter;
        rt.anchorMax = anchorCenter;
        rt.sizeDelta = size;

        var img = go.AddComponent<Image>();
        img.color = bgColor;
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;

        var txtGo = CreateUIObject("Label", go.transform);
        StretchFull(txtGo.GetComponent<RectTransform>());
        var txt = txtGo.AddComponent<Text>();
        txt.text = label;
        txt.font = font;
        txt.fontSize = 28;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = Color.white;

        return (btn, txt);
    }

    private static void AssignObj(SerializedObject so, string propName, Object obj)
    {
        var prop = so.FindProperty(propName);
        if (prop != null) prop.objectReferenceValue = obj;
    }

    private static void EnsureDirectory(string filePath)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }
}
#endif
