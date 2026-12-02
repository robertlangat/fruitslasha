using System.Collections.Generic;
using UnityEngine;

namespace FruitSlasha
{
    /// <summary>Places a wave's fruit along one reachable line so a single swipe can cut them all.</summary>
    public static class OneShotFormation
    {
        public struct Result
        {
            public List<Vector2> Points;
            public Vector2 Center;
            public Vector2 Direction;
            public Vector2 BombPoint;
        }

        public static Result Build(PlayField f, int count, OneShotSettings s)
        {
            float uw = f.UsableHalfWidth;
            var center = new Vector2(
                f.CenterX + Random.Range(-0.18f, 0.18f) * uw,
                f.Bottom + f.Height * Random.Range(s.centerHeightMin, s.centerHeightMax));
            // Long lines don't fit across a portrait screen, so tilt them enough to keep fruit spaced out.
            float avail = uw * 2f * 0.8f;
            float want = count > 1 ? s.fruitSpacing * (count - 1) : 0f;
            float minAng = want > avail ? Mathf.Acos(avail / want) * Mathf.Rad2Deg : 0f;
            minAng = Mathf.Min(minAng, 62f);
            float maxAng = Mathf.Min(Mathf.Max(minAng + 6f, s.maxTiltDegrees), 65f);
            float angle = Random.Range(minAng, maxAng) * (Random.value < 0.5f ? -1f : 1f) * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var perp = new Vector2(-dir.y, dir.x);

            float maxLen = avail / Mathf.Max(0.35f, Mathf.Abs(dir.x));
            float len = Mathf.Min(want, maxLen);
            float curve = Random.Range(-s.maxCurve, s.maxCurve);

            var pts = new List<Vector2>(count);
            float minY = f.Bottom + f.Height * 0.3f, maxY = f.Top - f.Height * 0.18f;
            for (int i = 0; i < count; i++)
            {
                float t = count > 1 ? i / (float)(count - 1) - 0.5f : 0f;
                Vector2 p = center + dir * (t * len) + perp * (curve * (1f - 4f * t * t));
                p.x = Mathf.Clamp(p.x, f.SafeLeft + 0.55f, f.SafeRight - 0.55f);
                p.y = Mathf.Clamp(p.y, minY, maxY);
                pts.Add(p);
            }

            // Decoy bomb sits on the side away from the line's bulge.
            float side = curve >= 0f ? -1f : 1f;
            Vector2 bomb = center + perp * (side * s.bombOffset) + dir * (Random.Range(-0.3f, 0.3f) * len);
            bomb.x = Mathf.Clamp(bomb.x, f.SafeLeft + 0.5f, f.SafeRight - 0.5f);
            bomb.y = Mathf.Clamp(bomb.y, minY - f.Height * 0.12f, maxY + f.Height * 0.08f);

            return new Result { Points = pts, Center = center, Direction = dir, BombPoint = bomb };
        }
    }

    /// <summary>
    /// One Shot: each wave allows exactly one swipe. Fruit is launched so every piece peaks at the
    /// same moment along one line. Slice them all in that swipe to clear the wave; missing any fruit
    /// or hitting a bomb ends the run.
    /// </summary>
    public sealed class OneShotMode : GameModeBase
    {
        enum Phase { Waiting, Flying, Cleared }

        Phase _phase;
        float _timer;
        int _wave;
        readonly List<Projectile> _waveFruit = new List<Projectile>();
        int _consumedSwipeId = -1;

        OneShotSettings S => Config.oneShot;
        public override GameModeId Id => GameModeId.OneShot;
        public override string StatusText => _wave > 0 ? $"WAVE {_wave}  -  ONE SWIPE" : "ONE SWIPE PER WAVE";
        public int Wave => _wave;
        public IReadOnlyList<Projectile> WaveFruit => _waveFruit;

        protected override void OnBegin()
        {
            _phase = Phase.Waiting;
            _timer = 0.2f;
        }

        protected override void OnTick(float dt)
        {
            switch (_phase)
            {
                case Phase.Waiting:
                    _timer -= dt;
                    if (_timer <= 0f) LaunchWave();
                    break;
                case Phase.Cleared:
                    _timer -= dt;
                    if (_timer <= 0f && Arena.InFlightCount == 0)
                    {
                        _phase = Phase.Waiting;
                        _timer = 0.15f;
                    }
                    break;
            }
        }

        public int FruitCountForWave(int wave) =>
            Mathf.Min(S.fruitsMax, S.fruitsStart + (wave - 1) / Mathf.Max(1, S.wavesPerExtraFruit));

        void LaunchWave()
        {
            _wave++;
            _waveFruit.Clear();
            int count = FruitCountForWave(_wave);
            var f = Arena.Field;
            var form = OneShotFormation.Build(f, count, S);
            float g = Mathf.Min(S.gravityMax, S.gravity * (1f + S.gravityGrowthPerWave * (_wave - 1)));

            bool withBomb = _wave >= S.bombsFromWave && Random.value < S.bombChance;
            // Every object peaks at the same time so the line is complete for one swipe.
            float tMax = 0f;
            foreach (var p in form.Points) tMax = Mathf.Max(tMax, LaunchMath.TimeToApex(p.y - f.LaunchY, g));
            if (withBomb) tMax = Mathf.Max(tMax, LaunchMath.TimeToApex(form.BombPoint.y - f.LaunchY, g));

            foreach (var apex in form.Points)
                _waveFruit.Add(LaunchTo(apex, false, g, tMax));
            if (withBomb) LaunchTo(form.BombPoint, true, g, tMax);

            _phase = Phase.Flying;
            Arena.Banner($"WAVE {_wave}", Palette.Magenta, 0.8f);
        }

        Projectile LaunchTo(Vector2 apex, bool bomb, float g, float tMax)
        {
            var f = Arena.Field;
            float t = LaunchMath.TimeToApex(apex.y - f.LaunchY, g);
            float sx = Mathf.Clamp(apex.x + Random.Range(-0.7f, 0.7f), f.SafeLeft + 0.3f, f.SafeRight - 0.3f);
            var start = new Vector2(sx, f.LaunchY);
            var v = LaunchMath.VelocityToApex(start, apex, g);
            return Arena.Launch(FruitCatalog.Random(), bomb, start, v, g, tMax - t, _wave, -1);
        }

        bool AnyWaveFruitVisible()
        {
            var f = Arena.Field;
            foreach (var p in _waveFruit)
                if (p.Launched && !p.Done && p.Position.y > f.Bottom) return true;
            foreach (var p in _waveFruit)
                if (p.Sliced) return true;
            return false;
        }

        int RemainingFruit()
        {
            int n = 0;
            foreach (var p in _waveFruit) if (!p.Sliced) n++;
            return n;
        }

        public override bool CanSlice(SwipeInfo swipe) =>
            base.CanSlice(swipe) && _phase == Phase.Flying && swipe.Id != _consumedSwipeId;

        public override void OnFruitSliced(Projectile p, SwipeInfo swipe)
        {
            base.OnFruitSliced(p, swipe);
            if (_phase != Phase.Flying || RemainingFruit() > 0) return;

            // Wave cleared with this one swipe.
            _consumedSwipeId = swipe.Id;
            _phase = Phase.Cleared;
            _timer = S.delayBetweenWaves;
            Score.WavesCleared++;
            int bonus = S.waveClearBonusPerFruit * _waveFruit.Count;
            Score.Add(bonus);
            Arena.Banner($"WAVE CLEAR  +{bonus}", Palette.Lime, 1f);
            Arena.PlaySfx(Sfx.WaveClear);
        }

        public override void OnSwipeEnded(SwipeInfo swipe)
        {
            base.OnSwipeEnded(swipe);
            if (IsOver || _phase != Phase.Flying || swipe.Id == _consumedSwipeId) return;
            bool counts = swipe.FruitsSliced > 0 ||
                          (swipe.Distance >= Config.slice.oneShotMinSwipeDistance && AnyWaveFruitVisible());
            if (!counts) return;
            _consumedSwipeId = swipe.Id;
            int left = RemainingFruit();
            if (left > 0)
                EndRun("MISSED!", left == 1 ? "One fruit survived your swipe" : $"{left} fruit survived your swipe");
        }

        public override void OnFruitMissed(Projectile p)
        {
            if (_phase == Phase.Flying && _waveFruit.Contains(p))
            {
                Arena.MissMarker(p.Position);
                EndRun("MISSED!", "A fruit fell unsliced");
            }
        }

        public override void OnBombHit(Projectile p, SwipeInfo swipe)
        {
            EndRun("BOOM!", "You sliced a bomb");
        }
    }
}
