#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using EndlessBattle.Core;
using EndlessBattle.UI.HUD;

namespace EndlessBattle.EditorTools
{
    /// <summary>
    /// Applies Android & itch.io Release Readiness settings:
    /// - PlayerSettings product name ("Endless Battle") and Portrait orientation
    /// - Imports AppIcon_EndlessBattle.png (Point, Uncompressed, readable) and assigns Default App Icon
    /// - Attaches/wires FtueOnboardingOverlay on HUDCanvas.prefab and Gameplay.unity
    /// - Ensures MainMenu.unity remains the start scene
    /// </summary>
    public static class ReleaseReadinessBuilder
    {
        private const string AppIconPath = "Assets/Sprites/UI/AppIcon_EndlessBattle.png";
        private const string HudCanvasPrefabPath = "Assets/Prefabs/UI/HUDCanvas.prefab";
        private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";

        [MenuItem("EndlessBattle/Apply Release Settings")]
        public static void ApplyAll()
        {
            ApplyPlayerSettings();
            ConfigureAndAssignAppIcon();
            WireFtueToPrefab();
            WireFtueToGameplayScene();
            WireUpdateCheckerToMainMenuScene();
            NormalizePortraitCanvasScalers();
            EnsureMainMenuStartScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ReleaseReadinessBuilder] ApplyAll complete (ProductName, Portrait, AppIcon, FTUE wired, MainMenu start scene preserved).");
        }

        private static void ApplyPlayerSettings()
        {
            // Shared
            PlayerSettings.productName = "CHAINBOUND HERO: Endless Pixel";
            PlayerSettings.companyName = "DuyStudio";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

            // Android
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.chainbound.endlesspixel");
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            // Windows PC (9:16 portrait window so it plays cleanly on desktop)
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.resizableWindow = true;

            // Ensure Scene List order: [0] MainMenu, [1] Gameplay
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(MainMenuScenePath, true),
                new EditorBuildSettingsScene(GameplayScenePath, true)
            };
        }

        private static void ConfigureAndAssignAppIcon()
        {
            if (!File.Exists(AppIconPath))
            {
                Debug.LogWarning($"[ReleaseReadinessBuilder] Missing app icon: {AppIconPath}");
                return;
            }

            AssetDatabase.ImportAsset(AppIconPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(AppIconPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.isReadable = true;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                EditorUtility.SetDirty(importer);
                importer.SaveAndReimport();
            }

            AssetDatabase.Refresh();
            var iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPath);
            if (iconTex != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Any);
                AssignIconsForTarget(NamedBuildTarget.Android, iconTex);
                AssignPlatformIcons(BuildTargetGroup.Android, iconTex);
                AssignIconsForTarget(NamedBuildTarget.Standalone, iconTex);
                Debug.Log($"[ReleaseReadinessBuilder] Assigned App Icon (Unknown/Android Adaptive+Round+Legacy/Standalone): {AppIconPath} ({iconTex.width}x{iconTex.height})");
            }
        }

        private static void AssignPlatformIcons(BuildTargetGroup targetGroup, Texture2D iconTex)
        {
            var kinds = PlayerSettings.GetSupportedIconKindsForPlatform(targetGroup);
            if (kinds == null) return;
            foreach (var kind in kinds)
            {
                var platformIcons = PlayerSettings.GetPlatformIcons(targetGroup, kind);
                if (platformIcons == null || platformIcons.Length == 0) continue;
                for (int i = 0; i < platformIcons.Length; i++)
                {
                    int layers = Mathf.Max(1, platformIcons[i].maxLayerCount);
                    for (int layer = 0; layer < layers; layer++)
                    {
                        platformIcons[i].SetTexture(iconTex, layer);
                    }
                }
                PlayerSettings.SetPlatformIcons(targetGroup, kind, platformIcons);
            }
        }

        private static void AssignIconsForTarget(NamedBuildTarget target, Texture2D iconTex)
        {
            var sizes = PlayerSettings.GetIconSizes(target, IconKind.Application);
            if (sizes == null || sizes.Length == 0) return;
            var icons = new Texture2D[sizes.Length];
            for (int i = 0; i < icons.Length; i++) icons[i] = iconTex;
            PlayerSettings.SetIcons(target, icons, IconKind.Application);
        }

        private static void WireFtueToPrefab()
        {
            if (!File.Exists(HudCanvasPrefabPath))
            {
                Debug.LogWarning($"[ReleaseReadinessBuilder] Missing prefab: {HudCanvasPrefabPath}");
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(HudCanvasPrefabPath);
            try
            {
                AttachOrGetFtue(root);
                PrefabUtility.SaveAsPrefabAsset(root, HudCanvasPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void WireFtueToGameplayScene()
        {
            if (!File.Exists(GameplayScenePath))
            {
                Debug.LogWarning($"[ReleaseReadinessBuilder] Missing scene: {GameplayScenePath}");
                return;
            }

            var scene = EditorSceneManager.OpenScene(GameplayScenePath, OpenSceneMode.Single);
            var battleHud = Object.FindAnyObjectByType<BattleHUD>(FindObjectsInactive.Include);
            if (battleHud != null)
            {
                AttachOrGetFtue(battleHud.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        private static void AttachOrGetFtue(GameObject hudRoot)
        {
            if (hudRoot == null) return;
            var ftue = hudRoot.GetComponent<FtueOnboardingOverlay>();
            if (ftue == null)
            {
                ftue = hudRoot.AddComponent<FtueOnboardingOverlay>();
                EditorUtility.SetDirty(hudRoot);
            }

            // Wire optional button references if matching serialized properties exist on FtueOnboardingOverlay
            var so = new SerializedObject(ftue);
            TryAssignButton(so, "bookButton", FindDeepChild(hudRoot.transform, "SingleMenuButton"));
            TryAssignButton(so, "dungeonButton", FindDeepChild(hudRoot.transform, "DungeonButton"));
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ftue);
        }

        private static void TryAssignButton(SerializedObject so, string propName, Transform target)
        {
            if (target == null) return;
            var prop = so.FindProperty(propName);
            if (prop != null && prop.propertyType == SerializedPropertyType.ObjectReference)
            {
                var btn = target.GetComponent<UnityEngine.UI.Button>();
                if (btn != null)
                {
                    prop.objectReferenceValue = btn;
                }
            }
        }

        private static void WireUpdateCheckerToMainMenuScene()
        {
            if (!File.Exists(MainMenuScenePath))
            {
                Debug.LogWarning($"[ReleaseReadinessBuilder] Missing scene: {MainMenuScenePath}");
                return;
            }

            var scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            var existing = Object.FindAnyObjectByType<UpdateChecker>(FindObjectsInactive.Include);
            if (existing == null)
            {
                var go = new GameObject("UpdateChecker");
                go.AddComponent<UpdateChecker>();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[ReleaseReadinessBuilder] Attached UpdateChecker to MainMenu.unity.");
            }
        }

        private static void NormalizePortraitCanvasScalers()
        {
            // Match Width (0f) so narrow 9:20+ Android screens never clip left/right HUD edges
            SetPrefabCanvasScalerMatchWidth(HudCanvasPrefabPath);
            SetPrefabCanvasScalerMatchWidth("Assets/Prefabs/UI/MainMenuCanvas.prefab");
            SetSceneCanvasScalersMatchWidth(GameplayScenePath);
            SetSceneCanvasScalersMatchWidth(MainMenuScenePath);
        }

        private static void SetPrefabCanvasScalerMatchWidth(string prefabPath)
        {
            if (!File.Exists(prefabPath)) return;
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                bool changed = false;
                foreach (var scaler in root.GetComponentsInChildren<UnityEngine.UI.CanvasScaler>(true))
                {
                    if (scaler.uiScaleMode == UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize &&
                        !Mathf.Approximately(scaler.matchWidthOrHeight, 0f))
                    {
                        scaler.matchWidthOrHeight = 0f;
                        EditorUtility.SetDirty(scaler);
                        changed = true;
                    }
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void SetSceneCanvasScalersMatchWidth(string scenePath)
        {
            if (!File.Exists(scenePath)) return;
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            bool changed = false;
            foreach (var scaler in Object.FindObjectsByType<UnityEngine.UI.CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (scaler.uiScaleMode == UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize &&
                    !Mathf.Approximately(scaler.matchWidthOrHeight, 0f))
                {
                    scaler.matchWidthOrHeight = 0f;
                    EditorUtility.SetDirty(scaler);
                    changed = true;
                }
            }
            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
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
