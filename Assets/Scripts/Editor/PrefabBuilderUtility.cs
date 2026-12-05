#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class PrefabBuilderUtility
{
    public static GameObject CreateOrUpdatePrefab(string prefabPath, Action<GameObject> configure)
    {
        var dir = Path.GetDirectoryName(prefabPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var go = new GameObject();
        try
        {
            configure?.Invoke(go);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Debug.Log($"[PrefabBuilderUtility] Saved Prefab: {prefabPath}");
            return prefab;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
#endif
