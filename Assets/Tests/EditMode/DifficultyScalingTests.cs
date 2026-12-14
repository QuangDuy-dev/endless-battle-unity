using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using EndlessBattle.Combat.Entities;
using EndlessBattle.Combat.Spatial;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.ScriptableObjects.Monsters;
using EndlessBattle.Data.ScriptableObjects.Progression;
using EndlessBattle.Progression.Player;
using EndlessBattle.Progression.Waves;

namespace EndlessBattle.Tests.EditMode
{
    [TestFixture]
    public class DifficultyScalingTests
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
        public void StatCurve_AlignsRoundPace_KeepsDefPenetrable_AndEscalatesEndgame()
        {
            var curve = Track(ScriptableObject.CreateInstance<MonsterStatCurveSO>());

            // Round 1 Wave 1 starts cleanly at 1.0x HP/ATK/DEF
            Assert.AreEqual(1.0f, curve.GetHpMultiplier(1, 1), 0.01f);
            Assert.AreEqual(1.0f, curve.GetAtkMultiplier(1, 1), 0.01f);
            Assert.AreEqual(1.0f, curve.GetDefMultiplier(1, 1), 0.01f);

            // Round 5 (~Lv41-50) & Round 9 (~Lv81-90) scale strongly on HP/ATK while DEF stays sublinear
            float r5Hp = curve.GetHpMultiplier(5, 1);
            float r9Hp = curve.GetHpMultiplier(9, 1);
            float r9Def = curve.GetDefMultiplier(9, 1);
            Assert.Greater(r5Hp, 6.0f);
            Assert.Greater(r9Hp, 45.0f);
            Assert.Less(r9Def, 8.0f, "Sublinear DEF prevents asymptotic 100/(100+Def) unkillable stalemate.");

            // Round 10+ (Endgame post-Lv90) escalates faster per step than Round 8->9
            float stepR8ToR9 = curve.GetHpMultiplier(9, 1) / curve.GetHpMultiplier(8, 1);
            float stepR9ToR10 = curve.GetHpMultiplier(10, 1) / curve.GetHpMultiplier(9, 1);
            Assert.Greater(stepR9ToR10, stepR8ToR9 * 1.25f);
        }

        [Test]
        public void DropItemLevel_RespectsRoundLevelCap_UpTo90()
        {
            Assert.AreEqual(10, MonsterStatCurveSO.GetRoundLevelCap(1));
            Assert.AreEqual(50, MonsterStatCurveSO.GetRoundLevelCap(5));
            Assert.AreEqual(90, MonsterStatCurveSO.GetRoundLevelCap(9));
            Assert.AreEqual(90, MonsterStatCurveSO.GetRoundLevelCap(15));

            // Hero over-leveled at Lv 25 in Round 1 still drops max Lv 10 item!
            Assert.AreEqual(10, MonsterStatCurveSO.CalculateDropItemLevel(25, 1));
            Assert.AreEqual(18, MonsterStatCurveSO.CalculateDropItemLevel(18, 2));
            Assert.AreEqual(90, MonsterStatCurveSO.CalculateDropItemLevel(90, 12));
        }

        [Test]
        public void EconomyAndEnemyWeight_ScaleWithRound_WithIntentionalCheckpointPushback()
        {
            var curve = Track(ScriptableObject.CreateInstance<MonsterStatCurveSO>());

            // Simulated Round 1 EXP check: Base Round 1 (~2800 EXP) * ExpMult < Lv1->10 total (~9236 EXP)
            float r1ApproxExp = 2800f * curve.GetExpMultiplier(1, 5);
            float expForLv1To10 = 0f;
            for (int lvl = 1; lvl < 10; lvl++) expForLv1To10 += PlayerProgression.ExpRequiredForLevel(lvl);

            Assert.Greater(r1ApproxExp, expForLv1To10 * 0.45f);
            Assert.Less(r1ApproxExp, expForLv1To10 * 0.85f, "Single clean Round 1 run intentionally stops short of Lv10 so players earn 'kẹt round' tension.");

            // Enemy bonus weight & cooldown cadence scale smoothly across rounds
            Assert.AreEqual(0, curve.GetBonusEnemyWeight(1));
            Assert.GreaterOrEqual(curve.GetBonusEnemyWeight(5), 2);
            Assert.Less(curve.GetEnemyCooldownScale(9), 1.0f);
        }

        [Test]
        public void CombatEntity_AppliesStatCurve_AndRoundManagerResolvesRound2Fallback()
        {
            var curve = Track(ScriptableObject.CreateInstance<MonsterStatCurveSO>());
            var orc = Track(ScriptableObject.CreateInstance<MonsterDataSO>());
            orc.SetRuntimeValues("mon_orc", "Orc", 100f, 20f, 5f, 10f, 10f);
            orc.ConfigureSharedPoolSettings(MonsterRole.Normal, 2, 2, 1.5f);

            var fieldGo = Track(new GameObject("Field"));
            var field = fieldGo.AddComponent<BattleFieldManager>();
            field.SetupDefaultSlots();

            var wave1 = Track(ScriptableObject.CreateInstance<WaveDataSO>());
            wave1.SetRuntimeValues(1, new List<MonsterSpawnEntry> { new MonsterSpawnEntry(orc, 0) });

            var round1 = Track(ScriptableObject.CreateInstance<RoundDataSO>());
            round1.SetRuntimeValues(1, new List<WaveDataSO> { wave1 });

            var spawnerGo = Track(new GameObject("Spawner"));
            var spawner = spawnerGo.AddComponent<WaveSpawner>();
            spawner.Bind(field);

            var rmGo = Track(new GameObject("RoundManager"));
            var rm = rmGo.AddComponent<RoundManager>();
            rm.Bind(field, spawner, null, null);
            rm.LoadRounds(new[] { round1 });
            rm.SetStatCurve(curve);

            rm.StartRoundAtWave(5, 1);
            var enemies = field.GetAllLivingEnemies();
            Assert.AreEqual(1, enemies.Count);
            Assert.Greater(enemies[0].TotalStats.MaxHP, 600f, "Round 5 Orc spawned via RoundManager fallback must retain Orc template and scale via MonsterStatCurveSO.");
            Assert.Greater(enemies[0].BonusEnemyWeight, 0);
            Assert.Greater(enemies[0].ScaledExpReward, orc.ExpReward * 10);
        }
    }
}
