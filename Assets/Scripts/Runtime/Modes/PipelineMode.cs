using UnityEngine;

namespace FruitSlasha
{
    /// <summary>
    /// Pipeline: fruit shoots straight up through left, centre and right lanes in a repeating
    /// L-C-R-C pattern. Waves get faster. Uninterrupted slices build a streak multiplier.
    /// Missing a fruit or hitting a bomb costs a life and resets the streak.
    /// </summary>
    public sealed class PipelineMode : GameModeBase
    {
        static readonly int[] LanePattern = { 0, 1, 2, 1 };

        int _lives;
        int _streak;
        int _wave;
        int _waveLength;
        int _launchedInWave;
        int _patternIndex;
        float _timer;
        bool _betweenWaves;
        bool _lastWasBomb;
        float[] _lanes;

        PipelineSettings S => Config.pipeline;
        public override GameModeId Id => GameModeId.Pipeline;
        public override int Lives => _lives;
        public override int MaxLives => Config != null ? S.startLives : 0;
        public int Streak => _streak;
        public int Wave => _wave;
        public float Multiplier => ScoreRules.StreakMultiplier(_streak, S);
        public float[] LanePositions => _lanes;

        public override string StatusText =>
            _streak > 0 ? $"WAVE {_wave}   STREAK {_streak}  x{Multiplier:0.#}" : $"WAVE {_wave}";

        float Ramp => Mathf.Clamp01((_wave - 1) / (float)Mathf.Max(1, S.wavesToMaxSpeed));
        float Interval => Mathf.Lerp(S.launchIntervalStart, S.launchIntervalEnd, Ramp);
        float Gravity => Mathf.Lerp(S.gravityStart, S.gravityEnd, Ramp);

        protected override void OnBegin()
        {
            _lives = S.startLives;
            var f = Arena.Field;
            float s = f.UsableHalfWidth * S.laneSpacing;
            _lanes = new[] { f.CenterX - s, f.CenterX, f.CenterX + s };
            Arena.SetLaneGuides(_lanes);
            _wave = 0;
            _timer = 0.2f;
            StartWave();
        }

        void StartWave()
        {
            _wave++;
            _launchedInWave = 0;
            _waveLength = Mathf.RoundToInt(Mathf.Lerp(S.waveLengthStart, S.waveLengthEnd, Ramp));
            _betweenWaves = false;
            _lastWasBomb = false;
            if (_wave > 1) Arena.Banner($"WAVE {_wave}", Palette.Mango, 1f);
        }

        protected override void OnTick(float dt)
        {
            _timer -= dt;
            if (_timer > 0f) return;

            if (_betweenWaves)
            {
                StartWave();
                _timer = 0.5f;
                return;
            }

            if (_launchedInWave >= _waveLength)
            {
                if (Arena.InFlightCount == 0)
                {
                    _betweenWaves = true;
                    _timer = S.pauseBetweenWaves;
                }
                return;
            }

            LaunchNext();
            _timer = Interval;
        }

        void LaunchNext()
        {
            int lane = LanePattern[_patternIndex % LanePattern.Length];
            _patternIndex++;
            float chance = Mathf.Lerp(S.bombChanceStart, S.bombChanceEnd, Ramp);
            bool bomb = !_lastWasBomb && _launchedInWave >= 2 && Random.value < chance;
            _lastWasBomb = bomb;

            var f = Arena.Field;
            float g = Gravity;
            float x = _lanes[lane];
            float apexY = f.Bottom + f.Height * Mathf.Clamp(S.apexHeight + Random.Range(-0.04f, 0.04f), 0.3f, 0.88f);
            var start = new Vector2(x, f.LaunchY);
            var v = LaunchMath.VelocityToApex(start, new Vector2(x, apexY), g);
            Arena.Launch(FruitCatalog.Random(), bomb, start, v, g, 0f, _wave, lane);
            _launchedInWave++;
        }

        public override void OnFruitSliced(Projectile p, SwipeInfo swipe)
        {
            float before = Multiplier;
            _streak++;
            if (_streak > Score.BestStreak) Score.BestStreak = _streak;
            base.OnFruitSliced(p, swipe);
            float after = Multiplier;
            if (after > before) Arena.Banner($"STREAK x{after:0.#}", Palette.Gold, 0.9f);
        }

        protected override int PointsForSlice(Projectile p) =>
            Mathf.RoundToInt(Config.score.pointsPerFruit * Multiplier);

        public override void OnFruitMissed(Projectile p)
        {
            Arena.MissMarker(p.Position);
            LoseLife("A fruit slipped through the pipeline");
        }

        public override void OnBombHit(Projectile p, SwipeInfo swipe)
        {
            LoseLife("A bomb took your last life");
        }

        void LoseLife(string reason)
        {
            if (IsOver) return;
            bool hadStreak = _streak >= S.streakStep;
            _streak = 0;
            _lives = Mathf.Max(0, _lives - 1);
            Arena.PlaySfx(Sfx.LifeLost);
            Arena.Haptic(HapticKind.Medium);
            if (_lives <= 0)
            {
                EndRun("GAME OVER", reason);
                return;
            }
            if (hadStreak) Arena.Banner("STREAK LOST", Palette.Danger, 0.9f);
        }
    }
}
