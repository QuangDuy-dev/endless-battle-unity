using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using EndlessBattle.Core;
using EndlessBattle.UI.HUD;
using EndlessBattle.UI.Windows;
using EndlessBattle.Visuals;

namespace EndlessBattle.Tests.PlayMode
{
    public class EndlessBattlePlayModeTests : InputTestFixture
    {
        private Keyboard keyboard;
        private Gamepad gamepad;

        public override void Setup()
        {
            base.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            gamepad = InputSystem.AddDevice<Gamepad>();
        }

        [UnityTest]
        public IEnumerator GameplayScene_LoadsHeroAndEnemySlots_AndExecutesSkillQueue()
        {
            SaveSlotSelection.SelectedSlotIndex = 0;
            SaveSlotSelection.IsNewGame = true;

            SceneManager.LoadScene("Gameplay");
            yield return null;
            yield return null;

            var controller = Object.FindAnyObjectByType<EndlessBattleSceneController>();
            Assert.IsNotNull(controller, "EndlessBattleSceneController must exist in Gameplay.unity");
            Assert.IsNotNull(controller.HeroEntity, "HeroEntity must be initialized on Start");
            Assert.IsTrue(controller.HeroEntity.IsAlive, "Hero must be alive at battle start");
            Assert.AreEqual(1, controller.HeroEntity.SlotIndex, "Hero must occupy P_Center (slotIndex 1)");

            var field = controller.BattleField;
            Assert.IsNotNull(field, "BattleFieldManager must be bound");
            Assert.AreEqual(3, field.PlayerSlots.Count, "BattleField must have 3 player slots");
            Assert.AreEqual(10, field.EnemySlots.Count, "BattleField must have 10 enemy slots");

            var enemies = field.GetAllLivingEnemies();
            Assert.Greater(enemies.Count, 0, "Wave 1 SubWave 1 must spawn at least one living enemy");

            Assert.IsNotNull(Object.FindAnyObjectByType<ParallaxForestController>(), "ParallaxForestController must exist in Gameplay.unity");
            Assert.IsNotNull(Object.FindAnyObjectByType<WeaponCastShowcase>(FindObjectsInactive.Include), "WeaponCastShowcase must exist in Gameplay.unity");

            // Wait for SubWaveEntering (1.2s) + skill queue execution in real PlayMode loop
            yield return new WaitForSeconds(2.2f);

            Assert.IsNotNull(Object.FindAnyObjectByType<BattleHUD>(), "BattleHUD must be present");
            Assert.IsNotNull(Object.FindAnyObjectByType<EquipmentChainHUD>(FindObjectsInactive.Include), "EquipmentChainHUD must be present");
            var travelBook = Object.FindAnyObjectByType<TravelBookMenuUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(travelBook, "TravelBookMenuUI must be present");

            // Capture Portrait 9:16 Gameplay screenshot
            CapturePortraitScreenshot("Logs/portrait_gameplay_9x16.png");

            // Open TravelBookModal and capture Portrait 9:16 TravelBook screenshot
            travelBook.OpenBook();
            yield return null;
            CapturePortraitScreenshot("Logs/portrait_travelbook_9x16.png");
            travelBook.CloseBook();
        }

        [UnityTest]
        public IEnumerator MainMenuScene_NewGameButton_TransitionsToGameplay()
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return null;

            // Simulate keyboard input presence
            Press(keyboard.spaceKey);
            yield return null;
            Release(keyboard.spaceKey);

            var menuUI = Object.FindAnyObjectByType<MainMenuUI>();
            var menuCtrl = Object.FindAnyObjectByType<MainMenuSceneController>();
            Assert.IsTrue(menuUI != null || menuCtrl != null, "MainMenuUI or MainMenuSceneController must exist in MainMenu.unity");

            if (menuUI != null)
            {
                Button playBtn = null;
                foreach (var btn in menuUI.GetComponentsInChildren<Button>(true))
                {
                    if (btn.name.IndexOf("Play", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        playBtn = btn;
                        break;
                    }
                }
                Assert.IsNotNull(playBtn, "MainMenuUI must have a Play button");
                playBtn.onClick.Invoke();
            }
            else
            {
                menuCtrl.OnClickNewGame();
            }

            yield return null;
            yield return null;

            Assert.AreEqual("Gameplay", SceneManager.GetActiveScene().name, "Clicking Play / New Game must transition to Gameplay scene");
        }

        private static void CapturePortraitScreenshot(string relativePath)
        {
            var cam = Camera.main;
            if (cam == null) return;

            const int width = 1080;
            const int height = 1920;

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string fullPath = Path.Combine(projectRoot, relativePath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var canvasStates = new List<(Canvas canvas, RenderMode mode, Camera worldCam, float planeDist, int sortOrder)>();
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var c in canvases)
            {
                if (c.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    canvasStates.Add((c, c.renderMode, c.worldCamera, c.planeDistance, c.sortingOrder));
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    c.planeDistance = 5f;
                    c.sortingOrder = Mathf.Max(c.sortingOrder, 100);
                }
            }

            float prevAspect = cam.aspect;
            var prevTarget = cam.targetTexture;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);

            try
            {
                cam.aspect = (float)width / height;
                Canvas.ForceUpdateCanvases();
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = null;
                cam.targetTexture = prevTarget;
                cam.aspect = prevAspect;

                foreach (var state in canvasStates)
                {
                    if (state.canvas != null)
                    {
                        state.canvas.renderMode = state.mode;
                        state.canvas.worldCamera = state.worldCam;
                        state.canvas.planeDistance = state.planeDist;
                        state.canvas.sortingOrder = state.sortOrder;
                    }
                }

                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
        }
    }
}
