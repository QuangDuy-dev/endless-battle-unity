#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Core;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Sandbox;

namespace EndlessBattle.EditorTools
{
    [InitializeOnLoad]
    public static class TrailerShowcaseRecorder
    {
        private const string SessionKey = "EndlessBattle_RecordTrailer";
        private const string SandboxScenePath = "Assets/Scenes/Sandboxes/TrainingRoom.unity";
        private const string OutputRoot = @"C:\Users\ADMIN\.gemini\antigravity\brain\f64f62c3-d67e-4e1a-ab53-4e290392f5e8\scratch\trailer_frames";

        static TrailerShowcaseRecorder()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem("EndlessBattle/Marketing/Record 9x16 Skill VFX Clips")]
        public static void StartRecording()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.ExitPlaymode();
                return;
            }

            if (Directory.Exists(OutputRoot))
            {
                Directory.Delete(OutputRoot, true);
            }
            Directory.CreateDirectory(OutputRoot);

            EditorSceneManager.OpenScene(SandboxScenePath, OpenSceneMode.Single);
            SessionState.SetBool(SessionKey, true);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(SessionKey, false))
            {
                SessionState.SetBool(SessionKey, false);
                var go = new GameObject("__TrailerCaptureDriver");
                go.hideFlags = HideFlags.DontSave;
                go.AddComponent<TrailerCaptureDriver>();
            }
        }

        private sealed class TrailerCaptureDriver : MonoBehaviour
        {
            private struct ClipSpec
            {
                public string Folder;
                public string[] EquipmentAssets;
                public ElementalType Element;
                public float DurationSeconds;
            }

            private IEnumerator Start()
            {
                Time.captureFramerate = 30;
                yield return new WaitForSeconds(0.8f);

                var sceneCtrl = FindAnyObjectByType<EndlessBattleSceneController>();
                var inventory = FindAnyObjectByType<InventoryManager>();
                var hero = sceneCtrl != null ? sceneCtrl.HeroEntity : null;
                var cam = Camera.main;

                if (hero == null || inventory == null || cam == null)
                {
                    Debug.LogError("[TrailerShowcaseRecorder] Missing hero, inventory, or Camera.main in TrainingRoom.");
                    File.WriteAllText(Path.Combine(OutputRoot, "error.txt"), "Missing hero, inventory, or Camera.main");
                    EditorApplication.ExitPlaymode();
                    yield break;
                }

                // Hide any ScreenSpace-Overlay canvases so gameplay VFX stay clean
                var canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
                foreach (var c in canvases)
                {
                    if (c != null) c.enabled = false;
                }

                var clips = new[]
                {
                    new ClipSpec
                    {
                        Folder = "clip_01_fire_cataclysm",
                        EquipmentAssets = new[] { "Eq_BossDragonCataclysm", "Eq_BossDragonBreath" },
                        Element = ElementalType.Fire,
                        DurationSeconds = 4.0f
                    },
                    new ClipSpec
                    {
                        Folder = "clip_02_meteor_quake",
                        EquipmentAssets = new[] { "Eq_BossGolemMeteor", "Eq_BossGolemQuake" },
                        Element = ElementalType.Fire,
                        DurationSeconds = 4.0f
                    },
                    new ClipSpec
                    {
                        Folder = "clip_03_hydra_frost",
                        EquipmentAssets = new[] { "Eq_BossHydraDeluge", "Eq_FrostOrb", "Eq_RainBow" },
                        Element = ElementalType.Water,
                        DurationSeconds = 4.0f
                    },
                    new ClipSpec
                    {
                        Folder = "clip_04_lich_climax",
                        EquipmentAssets = new[] { "Eq_BossLichDoom", "Eq_BossLichBolt", "Eq_CataclysmStunSeal" },
                        Element = ElementalType.Lightning,
                        DurationSeconds = 4.0f
                    }
                };

                const int width = 1080;
                const int height = 1080;
                var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);

                float origOrtho = cam.orthographicSize;
                // Slightly wider ortho so Hero + Enemies + Skill VFX fit cleanly in 1:1
                cam.orthographicSize = Mathf.Max(origOrtho, 5.8f);

                for (int c = 0; c < clips.Length; c++)
                {
                    var spec = clips[c];
                    string clipDir = Path.Combine(OutputRoot, spec.Folder);
                    Directory.CreateDirectory(clipDir);

                    EquipSet(inventory, hero, spec.EquipmentAssets, spec.Element);
                    yield return new WaitForSeconds(0.15f);

                    int totalFrames = Mathf.RoundToInt(spec.DurationSeconds * 30f);
                    for (int f = 0; f < totalFrames; f++)
                    {
                        yield return new WaitForEndOfFrame();

                        var prevTarget = cam.targetTexture;
                        var prevActive = RenderTexture.active;
                        cam.targetTexture = rt;
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                        tex.Apply(false);
                        cam.targetTexture = prevTarget;
                        RenderTexture.active = prevActive;

                        byte[] png = tex.EncodeToPNG();
                        File.WriteAllBytes(Path.Combine(clipDir, $"frame_{f:D4}.png"), png);
                    }

                    Debug.Log($"[TrailerShowcaseRecorder] Recorded {spec.Folder} ({totalFrames} frames).");
                }

                cam.orthographicSize = origOrtho;
                Destroy(tex);
                rt.Release();
                Destroy(rt);

                File.WriteAllText(Path.Combine(OutputRoot, "done.txt"), DateTime.UtcNow.ToString("O"));
                Debug.Log("[TrailerShowcaseRecorder] All 4 Skill/VFX clips recorded successfully.");
                EditorApplication.ExitPlaymode();
            }

            private static void EquipSet(InventoryManager inventory, CombatEntity hero, string[] assetNames, ElementalType element)
            {
                var eqCopy = new List<InventoryItem>(inventory.EquippedItems);
                for (int i = 0; i < eqCopy.Count; i++)
                {
                    inventory.UnequipItem(eqCopy[i].InstanceId);
                }
                if (hero.SkillQueue != null) hero.SkillQueue.Clear();
                inventory.Clear();
                inventory.ApplyAllEquipmentStatsToHero();

                for (int i = 0; i < assetNames.Length; i++)
                {
                    var eq = Resources.Load<EquipmentDataSO>("GameData/Equipment/" + assetNames[i]);
                    if (eq == null)
                    {
                        Debug.LogWarning($"[TrailerShowcaseRecorder] Missing equipment resource: {assetNames[i]}");
                        continue;
                    }
                    var item = EquipmentGenerator.Generate(eq, 1, 1, element);
                    if (item != null && inventory.AddItem(item))
                    {
                        inventory.EquipItem(item.InstanceId);
                    }
                }

                if (hero.SkillQueue != null)
                {
                    hero.SkillQueue.SetInitialStartDelay(0f);
                    hero.SkillQueue.CancelActiveCastAndReturnReady();
                }
            }
        }
    }
}
#endif
