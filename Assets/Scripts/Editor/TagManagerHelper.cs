#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

public static class TagManagerHelper
{
    public static void EnsureTagExists(string tag)
    {
        if (string.IsNullOrEmpty(tag)) return;

        // Skip if tag already exists (built-in or custom)
        if (InternalEditorUtility.tags.Contains(tag)) return;

        var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (asset == null || asset.Length == 0) return;

        var tagManager = new SerializedObject(asset[0]);
        var tagsProp = tagManager.FindProperty("tags");
        if (tagsProp == null) return;

        for (int i = 0; i < tagsProp.arraySize; i++)
        {
            if (tagsProp.GetArrayElementAtIndex(i).stringValue == tag)
            {
                return;
            }
        }

        tagsProp.InsertArrayElementAtIndex(tagsProp.arraySize);
        tagsProp.GetArrayElementAtIndex(tagsProp.arraySize - 1).stringValue = tag;
        tagManager.ApplyModifiedProperties();
        Debug.Log($"[TagManagerHelper] Registered tag safely: {tag}");
    }

    public static void EnsureLayerExists(string layer)
    {
        if (string.IsNullOrEmpty(layer)) return;

        // Skip if layer already exists (built-in or custom)
        if (LayerMask.NameToLayer(layer) != -1) return;

        var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (asset == null || asset.Length == 0) return;

        var tagManager = new SerializedObject(asset[0]);
        var layersProp = tagManager.FindProperty("layers");
        if (layersProp == null) return;

        for (int i = 0; i < layersProp.arraySize; i++)
        {
            var prop = layersProp.GetArrayElementAtIndex(i);
            if (prop.stringValue == layer) return;
        }

        // Find first empty custom layer slot (8..31)
        for (int i = 8; i < layersProp.arraySize && i < 32; i++)
        {
            var prop = layersProp.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(prop.stringValue))
            {
                prop.stringValue = layer;
                tagManager.ApplyModifiedProperties();
                Debug.Log($"[TagManagerHelper] Registered layer safely: {layer} at index {i}");
                return;
            }
        }

        Debug.LogError($"[TagManagerHelper] Cannot register layer '{layer}': all 24 custom layers (8-31) are occupied.");
    }
}
#endif
