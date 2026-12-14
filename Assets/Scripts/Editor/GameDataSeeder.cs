#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Thin compatibility entry point that delegates all content creation to DataCatalogImporter.
/// Zero hardcoded entities: all game data lives in Assets/Data/Catalog/**/*.json.
/// </summary>
public static class GameDataSeeder
{
    private const string DataRoot = DataCatalogImporter.DataRoot;
    private const string TestDummyEqPath = DataRoot + "/Equipment/Eq_TestDummyStick.asset";
    private const string TestDummySkillPath = DataRoot + "/Skills/Skill_TestDummy.asset";

    [MenuItem("EndlessBattle/Seed All Game Data")]
    public static void SeedAllData()
    {
        DataCatalogImporter.ImportAll();
    }

    [MenuItem("EndlessBattle/Remove Test Dummy Weapon")]
    public static void RemoveTestDummyWeapon()
    {
        bool changed = false;
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(TestDummyEqPath) != null)
        {
            AssetDatabase.DeleteAsset(TestDummyEqPath);
            changed = true;
        }
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(TestDummySkillPath) != null)
        {
            AssetDatabase.DeleteAsset(TestDummySkillPath);
            changed = true;
        }
        if (changed)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GameDataSeeder] Removed [Sandbox] Test Dummy Stick and Skill_TestDummy.");
        }
    }

    public static T CreateOrUpdateAsset<T>(string assetPath, Action<T> configure) where T : ScriptableObject
    {
        string dir = Path.GetDirectoryName(assetPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
        var asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, assetPath);
        }
        configure?.Invoke(asset);
        EditorUtility.SetDirty(asset);
        return asset;
    }
}
#endif
