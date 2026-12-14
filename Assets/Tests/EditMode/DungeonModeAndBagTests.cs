using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.Save;
using EndlessBattle.Data.ScriptableObjects.Equipment;
using EndlessBattle.Data.ScriptableObjects.Inventory;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Progression;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Progression.Player;
using EndlessBattle.Progression.Waves;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class DungeonModeAndBagTests
    {
        private readonly List<Object> cleanup = new List<Object>();

        [TearDown]
        public void Teardown()
        {
            for (int i = cleanup.Count - 1; i >= 0; i--)
            {
                if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
            }
            cleanup.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            cleanup.Add(obj);
            return obj;
        }

        [Test]
        public void UnifiedBag36Slots_StacksDungeonKeys_AndOpensRewardChestGacha()
        {
            var heroGo = Track(new GameObject("Hero"));
            var fieldGo = Track(new GameObject("Field"));
            var field = fieldGo.AddComponent<BattleFieldManager>();
            field.SetupDefaultSlots();
            var hero = heroGo.AddComponent<CombatEntity>();
            var prog = heroGo.AddComponent<PlayerProgression>();
            hero.InitializeAsHero(field);
            prog.BindHero(hero);

            var invGo = Track(new GameObject("Inventory"));
            var inv = invGo.AddComponent<InventoryManager>();
            inv.Bind(hero, prog);

            Assert.AreEqual(36, InventoryManager.STORAGE_CAPACITY);

            // Key stacking
            var keySO = Track(ScriptableObject.CreateInstance<DungeonKeySO>());
            keySO.Configure("key_test", "Chìa Test", "Mô tả", null, 99, 30);

            Assert.IsTrue(inv.AddItem(new InventoryItem(keySO, 2)));
            Assert.IsTrue(inv.AddItem(new InventoryItem(keySO, 3)));
            Assert.AreEqual(5, inv.GetKeyCount("key_test"));
            int usedSlots = 0;
            for (int i = 0; i < inv.Storage.Count; i++)
            {
                if (inv.Storage[i] != null) usedSlots++;
            }
            Assert.AreEqual(1, usedSlots, "Duplicate keys should stack in 1 bag slot.");

            Assert.IsTrue(inv.ConsumeKey("key_test", 4));
            Assert.AreEqual(1, inv.GetKeyCount("key_test"));
            Assert.IsFalse(inv.ConsumeKey("key_test", 2));
            Assert.IsTrue(inv.ConsumeKey("key_test", 1));
            Assert.AreEqual(0, inv.GetKeyCount("key_test"));

            // RewardChest inspection & Gacha opening
            var sword = Track(ScriptableObject.CreateInstance<EquipmentDataSO>());
            sword.SetRuntimeValues("eq_chest_sword", "Kiếm Rương", EquipmentCategory.Melee, ElementalType.Fire, 1,
                new PrimaryStatDefinition(StatType.PhysicalAttack, 25f, 3f), null);

            var chestSO = Track(ScriptableObject.CreateInstance<RewardChestSO>());
            chestSO.Configure("chest_test", "Rương Báu", "Mở Gacha", null, 2, 150, 150, 1.0f,
                new List<ChestLootEntry>
                {
                    new ChestLootEntry { Equipment = sword, Weight = 100f, ForcedElement = ElementalType.Water }
                });

            var chestItem = new InventoryItem(chestSO);
            Assert.IsTrue(inv.AddItem(chestItem));

            // DTO roundtrip check
            var dto = chestItem.ToDTO();
            Assert.AreEqual((int)InventoryItemKind.RewardChest, dto.ItemKind);
            Assert.AreEqual("chest_test", dto.ItemAssetId);

            int startGold = prog.Gold;
            int startStars = prog.WishStars;
            Assert.IsTrue(inv.OpenRewardChestItem(chestItem.InstanceId, 10, out var openRes));
            Assert.IsTrue(openRes.Opened);
            Assert.AreEqual(150, openRes.GoldAwarded);
            Assert.AreEqual(1, openRes.WishStarsAwarded);
            Assert.AreEqual(2, openRes.RolledEquipments.Count);
            Assert.AreEqual(ElementalType.Water, openRes.RolledEquipments[0].EffectiveElement);
            Assert.AreEqual(startGold + 150, prog.Gold);
            Assert.AreEqual(startStars + 1, prog.WishStars);
            Assert.IsNull(inv.FindItem(chestItem.InstanceId), "Opened chest must be consumed from bag.");
        }

        [Test]
        public void WaveSpawner_RespectsContinuousTrickleCap_AndBossCoexistPolicy()
        {
            var fieldGo = Track(new GameObject("Field"));
            var field = fieldGo.AddComponent<BattleFieldManager>();
            field.SetupDefaultSlots();

            var spawnerGo = Track(new GameObject("Spawner"));
            var spawner = spawnerGo.AddComponent<WaveSpawner>();
            spawner.Bind(field);

            var goblin = Track(ScriptableObject.CreateInstance<MonsterDataSO>());
            goblin.SetRuntimeValues("mon_gob", "Goblin", 100f, 10f, 0f, 5f, 5f);

            var bossSolo = Track(ScriptableObject.CreateInstance<MonsterDataSO>());
            bossSolo.SetRuntimeValues("mon_solo_boss", "Solo Titan", 500f, 25f, 0f, 10f, 10f,
                ElementalType.Fire, BodySize.Size2x2, SlotTier.Ground, true);
            bossSolo.SetCoexistPolicy(BossCoexistPolicy.SoloOnly);

            var bossNoOther = Track(ScriptableObject.CreateInstance<MonsterDataSO>());
            bossNoOther.SetRuntimeValues("mon_exclusive_boss", "Rival Dragon", 450f, 20f, 15f, 8f, 8f,
                ElementalType.Lightning, BodySize.Size1x2, SlotTier.High, true);
            bossNoOther.SetCoexistPolicy(BossCoexistPolicy.NoOtherBosses);

            // Continuous trickle capped at 2 simultaneous out of 4 total
            var wave = Track(ScriptableObject.CreateInstance<WaveDataSO>());
            var trickleSub = new SubWaveData(1, new List<MonsterSpawnEntry>())
            {
                SpawnMode = SubWaveSpawnMode.ContinuousNormalOnly,
                SubWaveTrickleQuota = 4
            };
            wave.SetSubWaves(1, new List<SubWaveData> { trickleSub });
            wave.SetNormalTrickle(new NormalTrickleConfig
            {
                Enabled = true,
                TotalNormalQuota = 4,
                MaxSimultaneousOnBoard = 2,
                SpawnIntervalSec = 0.5f,
                NormalCandidates = new List<MonsterDataSO> { goblin }
            });

            spawner.ConfigureWaveTrickle(wave);
            spawner.StartSubWave(trickleSub);
            spawner.Tick(0.6f);
            spawner.Tick(0.6f);
            spawner.Tick(0.6f);
            Assert.AreEqual(2, field.GetAllLivingEnemies().Count, "Board cap MaxSimultaneousOnBoard=2 must hold.");

            // Clear board and test SoloOnly + NoOtherBosses BossRush queue
            field.ClearAllEntities();
            var rushSub = new SubWaveData(2, new List<MonsterSpawnEntry>
            {
                new MonsterSpawnEntry(bossNoOther, 4, 0f),
                new MonsterSpawnEntry(bossSolo, 0, 0f)
            })
            {
                SpawnMode = SubWaveSpawnMode.BossRush
            };

            spawner.StartSubWave(rushSub);
            Assert.AreEqual(1, field.GetAllLivingEnemies().Count, "SoloOnly boss must wait while another enemy is alive.");
            Assert.AreEqual(bossNoOther, field.GetAllLivingEnemies()[0].MonsterData);
            Assert.IsFalse(spawner.IsSpawningComplete, "Waiting BossRush unit must keep SubWave incomplete.");

            // Defeat first boss -> waiting SoloOnly boss spawns cleanly
            field.GetAllLivingEnemies()[0].Health.TakeDamage(9999f, DamageType.TrueDamage, ElementalType.None, false);
            spawner.Tick(0.1f);
            Assert.AreEqual(1, field.GetAllLivingEnemies().Count);
            Assert.AreEqual(bossSolo, field.GetAllLivingEnemies()[0].MonsterData);
            Assert.IsTrue(spawner.IsSpawningComplete);
        }

        [Test]
        public void RoundManager_DungeonMode_Scales4Tiers_AwardsChest_AndPreservesMainRound()
        {
            Assert.AreEqual(3, RoundDataSO.GetEquivalentRoundForDifficulty(DungeonDifficultyTier.Easy_Lv30));
            Assert.AreEqual(6, RoundDataSO.GetEquivalentRoundForDifficulty(DungeonDifficultyTier.Normal_Lv60));
            Assert.AreEqual(9, RoundDataSO.GetEquivalentRoundForDifficulty(DungeonDifficultyTier.Hard_Lv90));
            Assert.AreEqual(12, RoundDataSO.GetEquivalentRoundForDifficulty(DungeonDifficultyTier.Nightmare_Lv120));

            var fieldGo = Track(new GameObject("Field"));
            var field = fieldGo.AddComponent<BattleFieldManager>();
            field.SetupDefaultSlots();

            var heroGo = Track(new GameObject("Hero"));
            var hero = heroGo.AddComponent<CombatEntity>();
            var prog = heroGo.AddComponent<PlayerProgression>();
            hero.InitializeAsHero(field);
            prog.BindHero(hero);
            field.AssignPlayerEntity(PlayerSlotType.P_Center, hero);

            var rmGo = Track(new GameObject("RoundManager"));
            var spawner = rmGo.AddComponent<WaveSpawner>();
            var rm = rmGo.AddComponent<RoundManager>();
            spawner.Bind(field);
            rm.Bind(field, spawner, hero, prog);
            rm.SetStatCurve(Track(ScriptableObject.CreateInstance<MonsterStatCurveSO>()));

            var goblin = Track(ScriptableObject.CreateInstance<MonsterDataSO>());
            goblin.SetRuntimeValues("mon_dg_gob", "Dungeon Goblin", 80f, 10f, 0f, 4f, 4f);

            var mainWave = Track(ScriptableObject.CreateInstance<WaveDataSO>());
            mainWave.SetRuntimeValues(1, new List<MonsterSpawnEntry> { new MonsterSpawnEntry(goblin, 0) });
            var mainRound = Track(ScriptableObject.CreateInstance<RoundDataSO>());
            mainRound.SetRuntimeValues(4, new List<WaveDataSO> { mainWave });
            rm.LoadRoundData(mainRound);
            rm.StartRoundAtWave(4, 1);
            int savedMainRound = rm.CurrentRound;
            Assert.AreEqual(4, savedMainRound);
            field.ClearAllEntities();

            var dgChest = Track(ScriptableObject.CreateInstance<RewardChestSO>());
            dgChest.Configure("chest_dg", "Rương Phụ Bản", "Thưởng", null, 1, 50, 50, 0f, null);

            var dgWave = Track(ScriptableObject.CreateInstance<WaveDataSO>());
            dgWave.SetRuntimeValues(1, new List<MonsterSpawnEntry> { new MonsterSpawnEntry(goblin, 0) });

            var dgRound = Track(ScriptableObject.CreateInstance<RoundDataSO>());
            dgRound.ConfigureAsDungeon("dg_test", "Phụ Bản Thử", "Mô tả",
                new List<WaveDataSO> { dgWave }, null, null, new DungeonEntryCondition(), dgChest, 2, 300,
                1f, 1f, 1f, 90);

            RoundDataSO clearedDg = null;
            rm.OnDungeonCleared += (r, _) => clearedDg = r;

            rm.StartDungeon(dgRound, DungeonDifficultyTier.Hard_Lv90);
            Assert.IsTrue(rm.IsDungeonMode);
            Assert.AreEqual(9, rm.EffectiveScaleRound);

            var spawned = field.GetFrontmostEnemy();
            Assert.IsNotNull(spawned);
            // Hard_Lv90 scales HP far above base 80
            Assert.Greater(spawned.Health.MaxHP, 500f);

            // Kill dungeon enemy -> Dungeon clears without altering Main Round 4
            spawned.Health.TakeDamage(999999f, DamageType.TrueDamage, ElementalType.None, false);
            Assert.AreEqual(dgRound, clearedDg);
            Assert.AreEqual(4, rm.CurrentRound, "Dungeon clear must preserve MainEndless CurrentRound.");

            // Returning from Dungeon restores MainEndless cleanly
            rm.StartRound(rm.CurrentRound);
            Assert.IsFalse(rm.IsDungeonMode);
            Assert.AreEqual(4, rm.CurrentRound);
        }
    }
}
