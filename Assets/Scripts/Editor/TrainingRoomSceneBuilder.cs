#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using EndlessBattle.Sandbox;

namespace EndlessBattle.EditorTools
{
    public static class TrainingRoomSceneBuilder
    {
        private const string GameplayScenePath = "Assets/Scenes/Gameplay.unity";
        private const string SandboxScenePath = "Assets/Scenes/Sandboxes/TrainingRoom.unity";

        [MenuItem("EndlessBattle/Open Training Room (VFX Sandbox)")]
        public static void BuildAndOpenTrainingRoom()
        {
            string dir = Path.GetDirectoryName(SandboxScenePath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            if (!File.Exists(SandboxScenePath))
            {
                AssetDatabase.CopyAsset(GameplayScenePath, SandboxScenePath);
                AssetDatabase.Refresh();
            }

            var scene = EditorSceneManager.OpenScene(SandboxScenePath, OpenSceneMode.Single);
            var existing = Object.FindAnyObjectByType<TrainingRoomController>();
            if (existing == null)
            {
                var go = new GameObject("TrainingRoomController");
                go.AddComponent<TrainingRoomController>();
            }

            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[TrainingRoomSceneBuilder] Ready at {SandboxScenePath} (isolated from BuildSettings).");
        }
    }
}
#endif
