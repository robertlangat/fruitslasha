using UnityEngine;

namespace FruitSlasha
{
    /// <summary>
    /// Classic: start with 3 lives. Each fruit that falls off-screen unsliced and each bomb hit costs a life.
    /// The run ends when all lives are gone. Waves get faster and denser over time.
    /// </summary>
    public sealed class ClassicMode : GameModeBase
    {
        int _lives;
        float _spawnTimer;

        ClassicSettings S => Config.classic;
        public override GameModeId Id => GameModeId.Classic;
        public override int Lives => _lives;
        public override int MaxLives => Config != null ? S.startLives : 0;

        protected override void OnBegin()
        {
            _lives = S.startLives;
            _spawnTimer = 0.25f;
        }

        protected override void OnTick(float dt)
        {
            var curve = S.difficulty;
            float interval = curve.WaveInterval(Elapsed);
            _spawnTimer -= dt;
            bool fieldEmpty = Arena.InFlightCount == 0 && _spawnTimer < interval * 0.55f;
            if (_spawnTimer <= 0f || fieldEmpty)
            {
                WaveSpawner.SpawnRandomWave(Arena, curve, Elapsed, ++WaveCounter);
                _spawnTimer = interval;
            }
        }

        public override void OnFruitMissed(Projectile p)
        {
            Arena.MissMarker(p.Position);
            LoseLives(S.livesLostPerMissedFruit, "A fruit got away");
        }

        public override void OnBombHit(Projectile p, SwipeInfo swipe)
        {
            if (S.bombEndsRun)
            {
                _lives = 0;
                EndRun("BOOM!", "You sliced a bomb");
                return;
            }
            Arena.Popup(p.Position, "-" + S.livesLostPerBomb + " LIFE", Palette.Danger, 1.2f);
            LoseLives(S.livesLostPerBomb, "A bomb took your last life");
        }

        void LoseLives(int amount, string reason)
        {
            if (amount <= 0 || IsOver) return;
            _lives = Mathf.Max(0, _lives - amount);
            Arena.PlaySfx(Sfx.LifeLost);
            Arena.Haptic(HapticKind.Medium);
            if (_lives <= 0) EndRun("GAME OVER", reason);
        }
    }

    /// <summary>
    /// Time: score as much as possible in 60 seconds. Missed fruit is free; a bomb burns 5 seconds.
    /// </summary>
    public sealed class TimeMode : GameModeBase
    {
        float _remaining;
        float _spawnTimer;
        int _lastTick = -1;

        TimeSettings S => Config.time;
        public override GameModeId Id => GameModeId.Time;
        public override float TimeRemaining => _remaining;

        protected override void OnBegin()
        {
            _remaining = S.durationSeconds;
            _spawnTimer = 0.2f;
        }

        protected override void OnTick(float dt)
        {
            _remaining -= dt;
            int sec = Mathf.CeilToInt(_remaining);
            if (_remaining <= S.warningSeconds && sec > 0 && sec != _lastTick)
            {
                _lastTick = sec;
                Arena.PlaySfx(Sfx.Tick);
            }
            if (_remaining <= 0f)
            {
                _remaining = 0f;
                EndRun("TIME'S UP", $"{S.durationSeconds:0} seconds are over");
                return;
            }

            var curve = S.difficulty;
            float interval = curve.WaveInterval(Elapsed);
            _spawnTimer -= dt;
            bool fieldEmpty = Arena.InFlightCount == 0 && _spawnTimer < interval * 0.6f;
            if (_spawnTimer <= 0f || fieldEmpty)
            {
                WaveSpawner.SpawnRandomWave(Arena, curve, Elapsed, ++WaveCounter);
                _spawnTimer = interval;
            }
        }

        public override void OnBombHit(Projectile p, SwipeInfo swipe)
        {
            _remaining -= S.bombTimePenaltySeconds;
            Arena.Popup(p.Position, $"-{S.bombTimePenaltySeconds:0}s", Palette.Danger, 1.4f);
            if (_remaining <= 0f)
            {
                _remaining = 0f;
                EndRun("TIME'S UP", "A bomb burned your last seconds");
            }
        }
    }
}
