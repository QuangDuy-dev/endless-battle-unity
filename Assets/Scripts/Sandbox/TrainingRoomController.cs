using System.Collections.Generic;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Progression.Inventory;

namespace EndlessBattle.Sandbox
{
    /// <summary>
    /// Isolated Training Room controller for VFX & Equipment QA.
    /// Lives ONLY in Assets/Scenes/Sandboxes/TrainingRoom.unity (excluded from Build Settings, never saves).
    /// </summary>
    public class TrainingRoomController : MonoBehaviour
    {
        private EndlessBattleSceneController sceneCtrl;
        private BattleFieldManager field;
        private InventoryManager inventory;
        private CombatEntity hero;

        private EquipmentDataSO[] allEquipments = new EquipmentDataSO[0];
        private MonsterDataSO groundDummy;
        private MonsterDataSO highDummy;
        private MonsterDataSO superHighDummy;
        private readonly List<CombatEntity> spawnedDummies = new List<CombatEntity>();

        private int selectedEqIndex = 0;
        private ElementalType selectedElement = ElementalType.Fire;
        private bool dummiesAttackBack = false;
        private float currentSpeed = 1f;
        private string activeFormation = "Full 10 ô";
        private Vector2 eqScroll;

        private void Start()
        {
            sceneCtrl = FindAnyObjectByType<EndlessBattleSceneController>();
            field = FindAnyObjectByType<BattleFieldManager>();
            inventory = FindAnyObjectByType<InventoryManager>();
            allEquipments = Resources.LoadAll<EquipmentDataSO>("GameData/Equipment");
            groundDummy = Resources.Load<MonsterDataSO>("GameData/Monsters/Monster_OrcWarrior");
            highDummy = Resources.Load<MonsterDataSO>("GameData/Monsters/Monster_ForestBat");
            superHighDummy = Resources.Load<MonsterDataSO>("GameData/Monsters/Monster_FlameSkull");
            if (groundDummy == null)
            {
                var monsters = Resources.LoadAll<MonsterDataSO>("GameData/Monsters");
                if (monsters != null && monsters.Length > 0) groundDummy = monsters[0];
            }
            if (highDummy == null) highDummy = groundDummy;
            if (superHighDummy == null) superHighDummy = highDummy;

            Invoke(nameof(InitializeTrainingState), 0.35f);
        }

        private void InitializeTrainingState()
        {
            // Lock Training Room: disable ONLY WaveSpawner so stray wave monsters never spawn,
            // while keeping RoundManager & SkillQueue combat loop ticking normally!
            var spawner = FindAnyObjectByType<EndlessBattle.Progression.Waves.WaveSpawner>();
            if (spawner != null) spawner.enabled = false;

            if (field != null)
            {
                var existingEnemies = field.GetAllLivingEnemies();
                for (int i = 0; i < existingEnemies.Count; i++)
                {
                    if (existingEnemies[i] != null)
                    {
                        field.CompleteEnemyDeath(existingEnemies[i]);
                        Destroy(existingEnemies[i].gameObject);
                    }
                }
            }

            if (sceneCtrl != null) hero = sceneCtrl.HeroEntity;
            if (hero != null)
            {
                hero.BaseStats.MaxWeightCapacity = 50;
                hero.BaseStats.MaxEquipmentSlots = 24;
                hero.BaseStats.MaxHP = 5000f;
                hero.RecalculateStats();
                if (hero.Health != null) hero.Health.Initialize(5000f);
            }

            SpawnFormation(0); // Full 10 slots
            if (allEquipments.Length > 0)
            {
                EquipSelected(replaceAll: true);
            }
        }

        private void Update()
        {
            // Keep Hero & Dummies immortal in Training Room
            if (hero != null && hero.Health != null && hero.Health.CurrentHP < hero.TotalStats.MaxHP * 0.5f)
            {
                hero.Health.Heal(hero.TotalStats.MaxHP);
            }

            for (int i = 0; i < spawnedDummies.Count; i++)
            {
                var d = spawnedDummies[i];
                if (d == null || !d.IsAlive) continue;
                if (d.Health != null && d.Health.CurrentHP < 50000f)
                {
                    d.Health.Heal(999999f);
                }
                if (d.SkillQueue != null)
                {
                    d.SkillQueue.IsQueuePaused = !dummiesAttackBack;
                }
            }
        }

        private void ClearDummies()
        {
            for (int i = 0; i < spawnedDummies.Count; i++)
            {
                if (spawnedDummies[i] != null)
                {
                    field?.CompleteEnemyDeath(spawnedDummies[i]);
                    Destroy(spawnedDummies[i].gameObject);
                }
            }
            spawnedDummies.Clear();
        }

        private void SpawnFormation(int mode)
        {
            if (field == null || groundDummy == null) return;
            ClearDummies();

            int[] slots = mode switch
            {
                1 => new[] { 0, 1, 2, 3 },                               // 4 Ground
                2 => new[] { 8, 9 },                                     // 2 SuperHigh
                3 => new[] { 0, 1, 2, 3, 4, 5, 6, 7 },                   // Ground + High
                _ => new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }              // Full 10
            };
            activeFormation = mode switch
            {
                1 => "4 ô Ground",
                2 => "2 ô SuperHigh",
                3 => "Ground + High (8 ô)",
                _ => "Full 10 ô"
            };

            for (int i = 0; i < slots.Length; i++)
            {
                int slotIdx = slots[i];
                MonsterDataSO dataForSlot = slotIdx >= 8 ? superHighDummy : (slotIdx >= 4 ? highDummy : groundDummy);
                if (field.SpawnEnemy(dataForSlot, slotIdx, out var entity, 1, 1) && entity != null)
                {
                    entity.name = $"TrainingDummy_Slot{slotIdx}";
                    entity.BaseStats.MaxHP = 999999f;
                    entity.BaseStats.PhysicalAttack = 25f;
                    entity.RecalculateStats();
                    if (entity.Health != null) entity.Health.Initialize(999999f);
                    if (entity.SkillQueue != null) entity.SkillQueue.IsQueuePaused = !dummiesAttackBack;
                    spawnedDummies.Add(entity);
                }
            }
        }

        private void EquipSelected(bool replaceAll)
        {
            if (inventory == null || allEquipments == null || allEquipments.Length == 0) return;
            var eq = allEquipments[Mathf.Clamp(selectedEqIndex, 0, allEquipments.Length - 1)];
            if (eq == null) return;

            if (replaceAll)
            {
                var eqCopy = new List<InventoryItem>(inventory.EquippedItems);
                for (int i = 0; i < eqCopy.Count; i++)
                {
                    inventory.UnequipItem(eqCopy[i].InstanceId);
                }
                if (hero != null && hero.SkillQueue != null) hero.SkillQueue.Clear();
                inventory.Clear();
                inventory.ApplyAllEquipmentStatsToHero();
            }

            var item = EquipmentGenerator.Generate(eq, 1, 1, selectedElement);
            if (item != null && inventory.AddItem(item))
            {
                inventory.EquipItem(item.InstanceId);
                if (hero != null && hero.SkillQueue != null)
                {
                    hero.SkillQueue.SetInitialStartDelay(0f);
                }
            }
        }

        private void ResetCooldowns()
        {
            if (hero != null && hero.SkillQueue != null)
            {
                hero.SkillQueue.CancelActiveCastAndReturnReady();
            }
        }

        public void StartAll15VfxVisualAudit(string outDir)
        {
            StartCoroutine(All15VfxAuditRoutine(outDir));
        }

        private System.Collections.IEnumerator All15VfxAuditRoutine(string outDir)
        {
            if (!System.IO.Directory.Exists(outDir)) System.IO.Directory.CreateDirectory(outDir);
            Time.timeScale = 1f;
            SpawnFormation(0); // Full 10 dummies
            yield return new WaitForSeconds(0.25f);

            for (int i = 0; i < allEquipments.Length; i++)
            {
                var eq = allEquipments[i];
                if (eq == null) continue;
                selectedEqIndex = i;
                selectedElement = (ElementalType)((i % 5) + 1);
                EquipSelected(replaceAll: true);
                ResetCooldowns();

                yield return new WaitForSeconds(0.32f);
                string path = System.IO.Path.Combine(outDir, $"qa_vfx_{eq.EquipmentId}.png");
                ScreenCapture.CaptureScreenshot(path);
                yield return new WaitForEndOfFrame();

                if (eq.GrantedSkill != null && eq.GrantedSkill.HitCount >= 2 && eq.GrantedSkill.VisualAudio != null &&
                    eq.GrantedSkill.VisualAudio.AdditionalHitPhases != null && eq.GrantedSkill.VisualAudio.AdditionalHitPhases.Count > 0)
                {
                    yield return new WaitForSeconds(0.35f);
                    string path2 = System.IO.Path.Combine(outDir, $"qa_vfx_{eq.EquipmentId}_hit2.png");
                    ScreenCapture.CaptureScreenshot(path2);
                    yield return new WaitForEndOfFrame();
                }

                yield return new WaitForSeconds(0.18f);
            }

            Debug.Log("[QA_ALL15_VISUAL_AUDIT_DONE] Captured all " + allEquipments.Length + " weapons to " + outDir);
        }

        public void SpawnBossForTraining(string monsterAssetName, int anchorSlot = 4)
        {
            if (field == null) return;
            ClearDummies();
            var bossData = Resources.Load<MonsterDataSO>("GameData/Monsters/" + monsterAssetName);
            if (bossData == null) return;
            if (field.SpawnEnemy(bossData, anchorSlot, out var entity, 1, 20) && entity != null)
            {
                entity.name = "TrainingBoss_" + monsterAssetName;
                entity.BaseStats.MaxHP = 999999f;
                entity.RecalculateStats();
                if (entity.Health != null) entity.Health.Initialize(999999f);
                if (entity.SkillQueue != null)
                {
                    entity.SkillQueue.SetInitialStartDelay(0.2f);
                    entity.SkillQueue.IsQueuePaused = !dummiesAttackBack;
                }
                var vfxPool = FindAnyObjectByType<EndlessBattle.Visuals.VfxPoolManager>();
                var showcase = entity.GetComponent<EndlessBattle.Visuals.WeaponCastShowcase>();
                if (showcase == null) showcase = entity.gameObject.AddComponent<EndlessBattle.Visuals.WeaponCastShowcase>();
                showcase.BindToEntity(entity, vfxPool, null, null);
                spawnedDummies.Add(entity);
                activeFormation = "Boss: " + bossData.MonsterName;
            }
        }

        public void StartBossSkillVisualAudit(string bossAssetName, string[] skillAssetNames, string outDir)
        {
            StartCoroutine(BossSkillAuditRoutine(bossAssetName, skillAssetNames, outDir));
        }

        private System.Collections.IEnumerator BossSkillAuditRoutine(string bossAssetName, string[] skillAssetNames, string outDir)
        {
            if (!System.IO.Directory.Exists(outDir)) System.IO.Directory.CreateDirectory(outDir);
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.6f); // Wait for Start() to finish initial setup
            if (hero != null && hero.SkillQueue != null) hero.SkillQueue.IsQueuePaused = true;
            dummiesAttackBack = true;
            SpawnBossForTraining(bossAssetName, 0);
            yield return new WaitForSeconds(0.25f);

            var boss = spawnedDummies.Count > 0 ? spawnedDummies[0] : null;
            if (boss == null || boss.SkillQueue == null) yield break;

            for (int i = 0; i < skillAssetNames.Length; i++)
            {
                var sk = Resources.Load<EndlessBattle.Data.ScriptableObjects.Skills.SkillDefinitionSO>("GameData/Skills/" + skillAssetNames[i]);
                if (sk == null) continue;
                boss.SkillQueue.Clear();
                boss.SkillQueue.RegisterSkill(sk);
                boss.SkillQueue.SetInitialStartDelay(0f);
                boss.SkillQueue.IsQueuePaused = false;

                yield return new WaitForSeconds(0.35f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(outDir, $"qa_boss_{i + 1}_{skillAssetNames[i]}.png"));
                yield return new WaitForEndOfFrame();
                yield return new WaitForSeconds(0.45f);
            }
            Debug.Log("[QA_BOSS_VISUAL_AUDIT_DONE] Captured all " + skillAssetNames.Length + " boss skills!");
        }

        private void OnGUI()
        {
            GUI.Box(new Rect(10, 10, 320, 440), "PHÒNG TẬP VFX (SANDBOX)");
            GUILayout.BeginArea(new Rect(18, 36, 304, 408));

            GUILayout.Label($"Đội hình: {activeFormation} | Tốc độ: {currentSpeed:F1}x");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Full 10")) SpawnFormation(0);
            if (GUILayout.Button("4 Ground")) SpawnFormation(1);
            if (GUILayout.Button("2 SuperHigh")) SpawnFormation(2);
            if (GUILayout.Button("8 G+H")) SpawnFormation(3);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Boss Rồng")) { dummiesAttackBack = true; SpawnBossForTraining("Monster_StormDragon", 0); }
            if (GUILayout.Button("Golem")) { dummiesAttackBack = true; SpawnBossForTraining("Monster_MagmaGolem", 0); }
            if (GUILayout.Button("Hydra")) { dummiesAttackBack = true; SpawnBossForTraining("Monster_AncientHydra", 0); }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Boss Orc")) { dummiesAttackBack = true; SpawnBossForTraining("Monster_OrcWarlord", 0); }
            if (GUILayout.Button("Boss Lich")) { dummiesAttackBack = true; SpawnBossForTraining("Monster_LichLord", 0); }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("0.5x")) { currentSpeed = 0.5f; Time.timeScale = 0.5f; }
            if (GUILayout.Button("1.0x")) { currentSpeed = 1.0f; Time.timeScale = 1.0f; }
            if (GUILayout.Button("2.0x")) { currentSpeed = 2.0f; Time.timeScale = 2.0f; }
            if (GUILayout.Button("Reset CD")) ResetCooldowns();
            GUILayout.EndHorizontal();

            dummiesAttackBack = GUILayout.Toggle(dummiesAttackBack, " Bù nhìn đánh lại Hero (Test Khiên / Thủ)");

            GUILayout.Space(6);
            GUILayout.Label($"Hệ Nguyên Tố: {selectedElement}");
            GUILayout.BeginHorizontal();
            foreach (ElementalType e in new[] { ElementalType.Fire, ElementalType.Water, ElementalType.Earth, ElementalType.Lightning, ElementalType.Nature, ElementalType.None })
            {
                if (GUILayout.Button(e.ToString().Substring(0, Mathf.Min(4, e.ToString().Length))))
                {
                    selectedElement = e;
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label($"Chọn Trang Bị ({allEquipments.Length} món):");
            eqScroll = GUILayout.BeginScrollView(eqScroll, GUILayout.Height(190));
            for (int i = 0; i < allEquipments.Length; i++)
            {
                var eq = allEquipments[i];
                if (eq == null) continue;
                string prefix = i == selectedEqIndex ? "▶ " : "   ";
                if (GUILayout.Button($"{prefix}{eq.EquipmentName} ({eq.Weight}W)"))
                {
                    selectedEqIndex = i;
                }
            }
            GUILayout.EndScrollView();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Gắn (Thay thế)")) EquipSelected(replaceAll: true);
            if (GUILayout.Button("Thêm vào chuỗi")) EquipSelected(replaceAll: false);
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }
    }
}
