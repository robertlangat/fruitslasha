using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FruitSlasha.Tests
{
    /// <summary>Stand-in play area that records what the modes ask for.</summary>
    sealed class FakeArena : IArena
    {
        public readonly List<Projectile> Launched = new List<Projectile>();
        public readonly List<string> Banners = new List<string>();
        public int Combos;
        public float[] Lanes;

        public PlayField Field { get; } = new PlayField(2.7f, 5.77f);

        public Projectile Launch(FruitKind kind, bool bomb, Vector2 start, Vector2 velocity, float gravity, float delay, int waveId, int lane)
        {
            var p = Projectile.Create(kind, bomb, start, velocity, gravity, 0.5f, delay, waveId, lane);
            Launched.Add(p);
            return p;
        }

        public int InFlightCount
        {
            get
            {
                int n = 0;
                foreach (var p in Launched) if (!p.Done) n++;
                return n;
            }
        }

        public void Banner(string text, Color color, float seconds) => Banners.Add(text);
        public void Popup(Vector2 worldPos, string text, Color color, float scale) { }
        public void ShowCombo(int fruits, int bonus, Vector2 worldPos) => Combos++;
        public void MissMarker(Vector2 worldPos) { }
        public void PlaySfx(Sfx sfx) { }
        public void Haptic(HapticKind kind) { }
        public void SetLaneGuides(float[] laneXs) => Lanes = laneXs;

        public void FinishAll()
        {
            foreach (var p in Launched) p.Done = true;
        }
    }

    public class GameRulesTests
    {
        GameConfig _cfg;
        FakeArena _arena;

        [SetUp]
        public void SetUp()
        {
            Random.InitState(1234);
            _cfg = ScriptableObject.CreateInstance<GameConfig>();
            GameConfig.SetInstance(_cfg);
            _arena = new FakeArena();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_cfg);
            GameConfig.SetInstance(null);
        }

        T Start<T>(T mode) where T : GameModeBase
        {
            mode.Begin(_arena, _cfg);
            mode.Tick(1.05f); // past the "READY / GO" delay
            Assert.IsTrue(mode.Started);
            return mode;
        }

        static Projectile Fruit() => Projectile.Create(FruitKind.Orange, false, Vector2.zero, Vector2.zero, 9f, 0.5f, 0f, 0, -1);
        static Projectile Bomb() => Projectile.Create(FruitKind.Orange, true, Vector2.zero, Vector2.zero, 9f, 0.5f, 0f, 0, -1);

        static void Slice(GameModeBase mode, Projectile p, SwipeInfo s)
        {
            p.Sliced = true;
            p.Done = true;
            s.FruitsSliced++;
            mode.OnFruitSliced(p, s);
        }

        // ------------------------------------------------------------ slicing geometry

        [Test]
        public void FastSwipe_PathCrossingFruit_Hits_EvenWhenEndpointsAreFar()
        {
            // One frame jumps from far left to far right; the fruit sits in the middle.
            Assert.IsTrue(SliceMath.BladeHits(new Vector2(-5f, 0f), new Vector2(5f, 0.2f), Vector2.zero, Vector2.zero, 0.5f));
        }

        [Test]
        public void Swipe_PassingBesideFruit_Misses()
        {
            Assert.IsFalse(SliceMath.BladeHits(new Vector2(-5f, 2f), new Vector2(5f, 2f), Vector2.zero, Vector2.zero, 0.5f));
        }

        [Test]
        public void MovingFruit_CrossingBladeDuringFrame_Hits()
        {
            // Blade is vertical at x = 0; fruit moves from x = -1 to x = +1 this frame.
            Assert.IsTrue(SliceMath.BladeHits(new Vector2(0f, -1f), new Vector2(0f, 1f), new Vector2(-1f, 0f), new Vector2(1f, 0f), 0.1f));
        }

        [Test]
        public void LaunchMath_PeaksAtRequestedApex()
        {
            var start = new Vector2(-1f, -7f);
            var apex = new Vector2(1.5f, 2f);
            float g = 9f;
            var v = LaunchMath.VelocityToApex(start, apex, g);
            float t = LaunchMath.TimeToApex(apex.y - start.y, g);
            var at = LaunchMath.PositionAt(start, v, g, t);
            Assert.AreEqual(apex.x, at.x, 1e-3f);
            Assert.AreEqual(apex.y, at.y, 1e-3f);
        }

        [Test]
        public void Projectile_WaitsForDelayBeforeMoving()
        {
            var p = Projectile.Create(FruitKind.Apple, false, Vector2.zero, new Vector2(0f, 10f), 9f, 0.5f, 0.5f, 0, -1);
            p.Step(0.25f);
            Assert.IsFalse(p.Launched);
            Assert.AreEqual(Vector2.zero, p.Position);
            p.Step(0.5f);
            Assert.IsTrue(p.Launched);
            Assert.Greater(p.Position.y, 0f);
        }

        // ------------------------------------------------------------ scoring

        [Test]
        public void ComboBonus_RequiresThreeFruitInOneSwipe()
        {
            Assert.AreEqual(0, ScoreRules.ComboBonus(2, _cfg.score));
            Assert.AreEqual(30, ScoreRules.ComboBonus(3, _cfg.score));
            Assert.AreEqual(50, ScoreRules.ComboBonus(5, _cfg.score));
        }

        [Test]
        public void EachFruitCountsOnce_AndComboAwardedAtSwipeEnd()
        {
            var mode = Start(new ClassicMode());
            var s = new SwipeInfo { Id = 1 };
            for (int i = 0; i < 4; i++) Slice(mode, Fruit(), s);
            Assert.AreEqual(40, mode.Score.Score);
            Assert.AreEqual(4, mode.Score.FruitsSliced);
            mode.OnSwipeEnded(s);
            Assert.AreEqual(80, mode.Score.Score);
            Assert.AreEqual(4, mode.Score.BestCombo);
            Assert.AreEqual(1, _arena.Combos);
        }

        [Test]
        public void TwoFruitSwipe_GetsNoCombo()
        {
            var mode = Start(new ClassicMode());
            var s = new SwipeInfo { Id = 1 };
            Slice(mode, Fruit(), s);
            Slice(mode, Fruit(), s);
            mode.OnSwipeEnded(s);
            Assert.AreEqual(20, mode.Score.Score);
            Assert.AreEqual(0, _arena.Combos);
        }

        [Test]
        public void HudValues_AreSafeBeforeModeStarts()
        {
            foreach (var id in ModeInfo.All)
            {
                var mode = GameModeBase.Create(id);
                Assert.DoesNotThrow(() => { var _ = mode.MaxLives + mode.Lives + mode.TimeRemaining + mode.StatusText.Length; });
            }
        }

        // ------------------------------------------------------------ Classic

        [Test]
        public void Classic_ThreeMissedFruit_EndsRun()
        {
            var mode = Start(new ClassicMode());
            Assert.AreEqual(3, mode.Lives);
            mode.OnFruitMissed(Fruit());
            mode.OnFruitMissed(Fruit());
            Assert.IsFalse(mode.IsOver);
            Assert.AreEqual(1, mode.Lives);
            mode.OnFruitMissed(Fruit());
            Assert.IsTrue(mode.IsOver);
        }

        [Test]
        public void Classic_BombCostsOneLife()
        {
            var mode = Start(new ClassicMode());
            mode.OnBombHit(Bomb(), new SwipeInfo { Id = 1 });
            Assert.AreEqual(2, mode.Lives);
            Assert.IsFalse(mode.IsOver);
        }

        [Test]
        public void Classic_BombEndsRun_WhenConfigured()
        {
            _cfg.classic.bombEndsRun = true;
            var mode = Start(new ClassicMode());
            mode.OnBombHit(Bomb(), new SwipeInfo { Id = 1 });
            Assert.IsTrue(mode.IsOver);
        }

        [Test]
        public void Classic_SpawnsWavesOverTime()
        {
            var mode = Start(new ClassicMode());
            for (int i = 0; i < 60; i++) mode.Tick(0.1f);
            Assert.Greater(_arena.Launched.Count, 2);
        }

        // ------------------------------------------------------------ Time

        [Test]
        public void Time_EndsAfterDuration_AndMissesAreFree()
        {
            var mode = Start(new TimeMode());
            mode.OnFruitMissed(Fruit());
            Assert.IsFalse(mode.IsOver);
            for (int i = 0; i < 59; i++) mode.Tick(1f);
            Assert.IsFalse(mode.IsOver);
            mode.Tick(1.01f);
            Assert.IsTrue(mode.IsOver);
            Assert.AreEqual("TIME'S UP", mode.OverTitle);
        }

        [Test]
        public void Time_BombDeductsFiveSeconds()
        {
            var mode = Start(new TimeMode());
            float before = mode.TimeRemaining;
            mode.OnBombHit(Bomb(), new SwipeInfo { Id = 1 });
            Assert.AreEqual(before - 5f, mode.TimeRemaining, 1e-4f);
        }

        // ------------------------------------------------------------ Pipeline

        [Test]
        public void Pipeline_LaunchesThroughAlternatingLanes()
        {
            var mode = Start(new PipelineMode());
            Assert.IsNotNull(_arena.Lanes);
            Assert.AreEqual(3, _arena.Lanes.Length);
            for (int i = 0; i < 40 && _arena.Launched.Count < 4; i++) mode.Tick(0.1f);
            Assert.GreaterOrEqual(_arena.Launched.Count, 4);
            int[] expected = { 0, 1, 2, 1 };
            for (int i = 0; i < 4; i++) Assert.AreEqual(expected[i], _arena.Launched[i].Lane);
        }

        [Test]
        public void Pipeline_StreakRaisesMultiplier_AndMissResetsIt()
        {
            var mode = Start(new PipelineMode());
            var s = new SwipeInfo { Id = 1 };
            for (int i = 0; i < 5; i++) Slice(mode, Fruit(), s);
            Assert.AreEqual(5, mode.Streak);
            Assert.AreEqual(1.5f, mode.Multiplier, 1e-4f);
            int before = mode.Score.Score;
            Slice(mode, Fruit(), s);
            Assert.AreEqual(before + 15, mode.Score.Score);

            mode.OnFruitMissed(Fruit());
            Assert.AreEqual(0, mode.Streak);
            Assert.AreEqual(2, mode.Lives);
            mode.OnBombHit(Bomb(), s);
            Assert.AreEqual(1, mode.Lives);
            mode.OnFruitMissed(Fruit());
            Assert.IsTrue(mode.IsOver);
        }

        // ------------------------------------------------------------ One Shot

        OneShotMode StartOneShotWave()
        {
            var mode = Start(new OneShotMode());
            mode.Tick(0.3f); // launches wave 1
            Assert.AreEqual(1, mode.Wave);
            Assert.AreEqual(3, mode.WaveFruit.Count);
            return mode;
        }

        [Test]
        public void OneShot_WaveFruitAllPeakTogether_InsideTheScreen()
        {
            var mode = StartOneShotWave();
            var f = _arena.Field;
            float peak = -1f;
            foreach (var p in mode.WaveFruit)
            {
                float tApex = p.Delay + p.Velocity.y / p.Gravity;
                if (peak < 0f) peak = tApex;
                Assert.AreEqual(peak, tApex, 1e-3f, "all fruit should reach the top of their arc at the same moment");
                var apex = LaunchMath.PositionAt(p.Position, p.Velocity, p.Gravity, p.Velocity.y / p.Gravity);
                Assert.That(apex.x, Is.InRange(f.SafeLeft, f.SafeRight));
                Assert.That(apex.y, Is.InRange(f.Bottom, f.Top));
            }
        }

        [Test]
        public void OneShot_SlicingEveryFruitInOneSwipe_ClearsWave()
        {
            var mode = StartOneShotWave();
            var s = new SwipeInfo { Id = 7, Distance = 4f };
            Assert.IsTrue(mode.CanSlice(s));
            foreach (var p in mode.WaveFruit) Slice(mode, p, s);
            mode.OnSwipeEnded(s);
            Assert.IsFalse(mode.IsOver);
            Assert.AreEqual(1, mode.Score.WavesCleared);
            Assert.IsFalse(mode.CanSlice(s), "the same swipe cannot be reused for the next wave");
        }

        [Test]
        public void OneShot_SwipeThatMissesAFruit_EndsRun()
        {
            var mode = StartOneShotWave();
            var s = new SwipeInfo { Id = 3, Distance = 4f };
            Slice(mode, mode.WaveFruit[0], s);
            Slice(mode, mode.WaveFruit[1], s);
            Assert.IsFalse(mode.IsOver);
            mode.OnSwipeEnded(s);
            Assert.IsTrue(mode.IsOver);
        }

        [Test]
        public void OneShot_FruitFallingUnsliced_EndsRun()
        {
            var mode = StartOneShotWave();
            mode.OnFruitMissed(mode.WaveFruit[0]);
            Assert.IsTrue(mode.IsOver);
        }

        [Test]
        public void OneShot_Bomb_EndsRun()
        {
            var mode = StartOneShotWave();
            mode.OnBombHit(Bomb(), new SwipeInfo { Id = 1 });
            Assert.IsTrue(mode.IsOver);
        }

        [Test]
        public void OneShot_AddsFruitAsWavesProgress()
        {
            var mode = new OneShotMode();
            mode.Begin(_arena, _cfg);
            Assert.AreEqual(3, mode.FruitCountForWave(1));
            Assert.AreEqual(4, mode.FruitCountForWave(3));
            Assert.AreEqual(_cfg.oneShot.fruitsMax, mode.FruitCountForWave(100));
        }

        // ------------------------------------------------------------ Tutorial

        [Test]
        public void Tutorial_CompletesAfterThreeSteps()
        {
            var mode = new TutorialMode();
            mode.Begin(_arena, _cfg);
            mode.Tick(0.7f);
            mode.Tick(0.3f); // launch step 1
            var s = new SwipeInfo { Id = 1 };
            Slice(mode, _arena.Launched[0], s);
            mode.OnSwipeEnded(s);
            mode.Tick(0.1f); // all done -> next step
            Assert.AreEqual(1, mode.Step);
            mode.Tick(1f); // launch bomb
            _arena.FinishAll(); // bomb fell without being hit
            mode.Tick(0.1f);
            Assert.AreEqual(2, mode.Step);
            mode.Tick(1f); // launch three fruit
            var s2 = new SwipeInfo { Id = 2 };
            for (int i = _arena.Launched.Count - 3; i < _arena.Launched.Count; i++) Slice(mode, _arena.Launched[i], s2);
            mode.OnSwipeEnded(s2);
            mode.Tick(0.1f);
            Assert.AreEqual(3, mode.Step);
            mode.Tick(2f);
            Assert.IsTrue(mode.IsOver);
            Assert.IsTrue(mode.Completed);
        }
    }

    public class SaveDataTests
    {
        [Test]
        public void PersonalBests_AreStoredPerMode()
        {
            var keep = new Dictionary<GameModeId, (int, int)>();
            foreach (var m in ModeInfo.All) keep[m] = (SaveData.BestScore(m), SaveData.BestCombo(m));
            try
            {
                SaveData.ResetScores();
                Assert.IsTrue(SaveData.Submit(GameModeId.Classic, 120, 4));
                Assert.IsFalse(SaveData.Submit(GameModeId.Classic, 80, 2));
                Assert.IsTrue(SaveData.Submit(GameModeId.Time, 50, 3));
                Assert.AreEqual(120, SaveData.BestScore(GameModeId.Classic));
                Assert.AreEqual(4, SaveData.BestCombo(GameModeId.Classic));
                Assert.AreEqual(50, SaveData.BestScore(GameModeId.Time));
                Assert.AreEqual(0, SaveData.BestScore(GameModeId.OneShot));
            }
            finally
            {
                SaveData.ResetScores();
                foreach (var kv in keep)
                {
                    if (kv.Value.Item1 > 0 || kv.Value.Item2 > 0) SaveData.Submit(kv.Key, kv.Value.Item1, kv.Value.Item2);
                }
            }
        }
    }
}
