using System.IO;
using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Data.Save;
using EndlessBattle.Persistence;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class AtomicSaveRecoveryTests
    {
        private string testDir;
        private LocalJsonSaveService saveService;

        [SetUp]
        public void Setup()
        {
            testDir = Path.Combine(Application.temporaryCachePath, "EndlessBattleSaveTests_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(testDir);
            saveService = new LocalJsonSaveService(testDir);
        }

        [TearDown]
        public void Teardown()
        {
            if (Directory.Exists(testDir))
            {
                Directory.Delete(testDir, true);
            }
        }

        [Test]
        public void AtomicSave_WritesFileAndCleansUpTemp()
        {
            var data = new SaveDataDTO();
            data.PlayerStats.Level = 25;
            data.PlayerStats.Gold = 1500;
            data.Progression.CurrentRound = 3;

            bool success = saveService.Save(0, data);
            Assert.IsTrue(success, "Save must succeed");

            string mainPath = saveService.GetSaveFilePath(0);
            string tmpPath = Path.Combine(testDir, "save_slot_0.tmp");

            Assert.IsTrue(File.Exists(mainPath), "Main save file must exist");
            Assert.IsFalse(File.Exists(tmpPath), "Temp file must be cleaned up");

            var loaded = saveService.Load(0);
            Assert.IsNotNull(loaded);
            Assert.AreEqual(25, loaded.PlayerStats.Level);
            Assert.AreEqual(1500, loaded.PlayerStats.Gold);
            Assert.AreEqual(3, loaded.Progression.CurrentRound);
        }

        [Test]
        public void CorruptedSave_RecoversAutomaticallyFromBackup()
        {
            // 1. Initial valid save
            var v1 = new SaveDataDTO();
            v1.PlayerStats.Level = 10;
            v1.PlayerStats.Gold = 500;
            saveService.Save(0, v1);

            // 2. Second valid save -> Creates .bak of v1!
            var v2 = new SaveDataDTO();
            v2.PlayerStats.Level = 20;
            v2.PlayerStats.Gold = 1000;
            saveService.Save(0, v2);

            string mainPath = saveService.GetSaveFilePath(0);
            string bakPath = Path.Combine(testDir, "save_slot_0.bak");

            Assert.IsTrue(File.Exists(mainPath));
            Assert.IsTrue(File.Exists(bakPath), "Backup file .bak must be created on second save");

            // 3. Corrupt main file (write broken content)
            File.WriteAllText(mainPath, "{INVALID_CORRUPTED_JSON_DATA!@#$");

            // 4. Load must detect corruption and recover from .bak!
            var recovered = saveService.Load(0);
            Assert.IsNotNull(recovered, "Must successfully recover from backup!");
            Assert.AreEqual(10, recovered.PlayerStats.Level, "Recovered data must match backup version (Level 10)");
            Assert.AreEqual(500, recovered.PlayerStats.Gold);

            // 5. Verify main file was restored
            string restoredContent = File.ReadAllText(mainPath);
            Assert.IsFalse(restoredContent.Contains("INVALID_CORRUPTED"), "Main file must be restored with valid backup JSON");
        }
    }
}
