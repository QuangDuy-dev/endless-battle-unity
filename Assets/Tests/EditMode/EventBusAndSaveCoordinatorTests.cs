using System.IO;
using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Core.Events;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Persistence;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Progression.Player;
using EndlessBattle.Progression.Waves;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class EventBusAndSaveCoordinatorTests
    {
        private string testDir;
        private LocalJsonSaveService saveService;
        private GameObject coordinatorGO;
        private GameSaveCoordinator coordinator;
        private CombatEntity hero;
        private PlayerProgression progression;
        private InventoryManager inventory;
        private TalentTreeManager talents;
        private RoundManager rounds;

        [SetUp]
        public void Setup()
        {
            testDir = Path.Combine(Application.temporaryCachePath, "SaveCoordinatorTests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testDir);
            saveService = new LocalJsonSaveService(testDir);

            coordinatorGO = new GameObject("CoordinatorHost");
            hero = coordinatorGO.AddComponent<CombatEntity>();
            progression = coordinatorGO.AddComponent<PlayerProgression>();
            inventory = coordinatorGO.AddComponent<InventoryManager>();
            talents = coordinatorGO.AddComponent<TalentTreeManager>();
            rounds = coordinatorGO.AddComponent<RoundManager>();
            coordinator = coordinatorGO.AddComponent<GameSaveCoordinator>();

            progression.BindHero(hero);
            inventory.Bind(hero, progression);
            talents.Bind(progression, hero);

            coordinator.Bind(progression, inventory, talents, rounds, saveService);
        }

        [TearDown]
        public void Teardown()
        {
            CombatEventBus.ClearAll();
            if (coordinatorGO != null) Object.DestroyImmediate(coordinatorGO);
            if (Directory.Exists(testDir)) Directory.Delete(testDir, true);
        }

        [Test]
        public void EventBus_DispatchesOnce_AndDoesNotGhostSpawnOnDeath()
        {
            int directCastCount = 0;
            int pubSubCastCount = 0;
            int spawnCount = 0;
            int deathCount = 0;

            CombatEventBus.ClearAll();

            CombatEventBus.SkillCastingStarted += (ctx) => directCastCount++;
            CombatEventBus.Subscribe<SkillCastContext>((ctx) => pubSubCastCount++);

            CombatEventBus.EntitySpawned += (ctx) => spawnCount++;
            CombatEventBus.EntityDied += (ctx) => deathCount++;

            // 1. Trigger skill cast
            CombatEventBus.TriggerSkillCastingStarted(new SkillCastContext
            {
                Caster = hero,
                CastDuration = 0.5f,
                Targets = new System.Collections.Generic.List<object>()
            });

            Assert.AreEqual(1, directCastCount, "Direct event must fire exactly once!");
            Assert.AreEqual(1, pubSubCastCount, "Generic subscriber must fire exactly once!");

            // 2. Trigger Entity Died
            CombatEventBus.TriggerEntityDied(new EntityLifecycleContext
            {
                Entity = hero,
                IsPlayerSide = true,
                SlotIndex = 1
            });

            Assert.AreEqual(1, deathCount, "EntityDied event must fire once!");
            Assert.AreEqual(0, spawnCount, "TriggerEntityDied MUST NEVER trigger EntitySpawned!");
        }

        [Test]
        public void GameSaveCoordinator_SavesAndRestoresAllSubsystems()
        {
            // Configure state
            progression.SetLevelAndStats(15, 250f, 3, 5000);
            rounds.StartRound(4); // Round 4

            // Talent
            progression.AddWishStars(5);
            talents.UpgradeTalent("talent_cdr"); // Level 1 CDR

            // Save to slot 1
            bool saved = coordinator.SaveGame(1);
            Assert.IsTrue(saved, "SaveGame slot 1 must succeed");
            Assert.IsTrue(coordinator.SaveService.HasSave(1));

            // Mutate current in-memory state
            progression.SetLevelAndStats(1, 0f, 0, 0);
            rounds.StartRound(1);
            Assert.AreEqual(1, progression.CurrentLevel);
            Assert.AreEqual(1, rounds.CurrentRound);

            // Load from slot 1
            bool loaded = coordinator.LoadGame(1);
            Assert.IsTrue(loaded, "LoadGame slot 1 must succeed");

            // Verify restored state
            Assert.AreEqual(15, progression.CurrentLevel);
            Assert.AreEqual(5000, progression.Gold);
            Assert.AreEqual(4, rounds.CurrentRound);
            Assert.AreEqual(1, talents.GetTalentLevel("talent_cdr"));
        }

        [Test]
        public void AutoSave_TriggersOnWaveCompletion()
        {
            coordinator.ActiveSlotIndex = 2;
            coordinator.AutoSaveOnWaveClear = true;

            Assert.IsFalse(coordinator.SaveService.HasSave(2));

            // Trigger wave completion event
            CombatEventBus.TriggerWaveCompleted(new WaveEventContext
            {
                RoundIndex = 2,
                WaveIndex = 3,
                TotalWaves = 10,
                EnemiesRemaining = 0
            });

            // Active slot 2 must now be auto-saved!
            Assert.IsTrue(coordinator.SaveService.HasSave(2), "Active slot 2 must be auto-saved on wave completion!");
        }
    }
}
