using UnityEngine;

namespace FruitSlasha
{
    public enum Sfx
    {
        Slice,
        Swipe,
        Combo,
        BombLaunch,
        BombExplode,
        Launch,
        Miss,
        GameOver,
        Click,
        Tick,
        WaveClear,
        Start,
        LifeLost,
    }

    public enum HapticKind { Light, Medium, Heavy }

    /// <summary>Pure simulation state for one fruit or bomb. Views mirror it.</summary>
    public sealed class Projectile
    {
        static int _nextId;

        public int Id;
        public FruitKind Kind;
        public bool IsBomb;
        public Vector2 Position;
        public Vector2 PrevPosition;
        public Vector2 Velocity;
        public float Gravity;
        public float Radius;
        /// <summary>Seconds until the object launches. While &gt; 0 it is invisible and inert.</summary>
        public float Delay;
        public int WaveId;
        public int Lane = -1;
        public bool Sliced;
        public bool Done;
        /// <summary>Presentation object (set by the arena; null in tests).</summary>
        public ObjectView View;

        public bool Launched => Delay <= 0f;

        public static Projectile Create(FruitKind kind, bool bomb, Vector2 start, Vector2 velocity, float gravity,
            float radius, float delay, int waveId, int lane)
        {
            return new Projectile
            {
                Id = ++_nextId,
                Kind = kind,
                IsBomb = bomb,
                Position = start,
                PrevPosition = start,
                Velocity = velocity,
                Gravity = gravity,
                Radius = radius,
                Delay = delay,
                WaveId = waveId,
                Lane = lane,
            };
        }

        public void Step(float dt)
        {
            if (Delay > 0f)
            {
                Delay -= dt;
                if (Delay > 0f) return;
                dt = -Delay;
                Delay = 0f;
                PrevPosition = Position;
            }
            PrevPosition = Position;
            Velocity.y -= Gravity * dt;
            Position += Velocity * dt;
        }
    }

    /// <summary>One continuous touch from finger-down to finger-up.</summary>
    public sealed class SwipeInfo
    {
        public int Id;
        public int FruitsSliced;
        public int BombsHit;
        public float Distance;
        public Vector2 LastSlicePos;
        public bool BladeSounded;
    }

    public sealed class ScoreState
    {
        public int Score;
        public int BestCombo;
        public int FruitsSliced;
        public int CombosMade;
        public int BestStreak;
        public int WavesCleared;

        public void Add(int points)
        {
            if (points > 0) Score += points;
        }
    }

    public static class ScoreRules
    {
        public static int ComboBonus(int fruitsInSwipe, ScoreSettings s)
        {
            return fruitsInSwipe >= s.comboMinFruits ? fruitsInSwipe * s.comboBonusPerFruit : 0;
        }

        public static float StreakMultiplier(int streak, PipelineSettings p)
        {
            int step = Mathf.Max(1, p.streakStep);
            return Mathf.Min(p.maxMultiplier, 1f + (streak / step) * p.multiplierPerStep);
        }
    }

    /// <summary>Geometry used for swipe hit testing. Works on the whole path, so fast swipes never skip fruit.</summary>
    public static class SliceMath
    {
        public static float PointSegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;
            if (len2 < 1e-10f) return Vector2.Distance(p, a);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
            return Vector2.Distance(p, a + ab * t);
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        public static bool SegmentsIntersect(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)
        {
            Vector2 r = p2 - p1;
            Vector2 s = q2 - q1;
            float denom = Cross(r, s);
            if (Mathf.Abs(denom) < 1e-10f) return false;
            Vector2 qp = q1 - p1;
            float t = Cross(qp, s) / denom;
            float u = Cross(qp, r) / denom;
            return t >= 0f && t <= 1f && u >= 0f && u <= 1f;
        }

        public static float SegmentSegmentDistance(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            if (SegmentsIntersect(a, b, c, d)) return 0f;
            float d1 = Mathf.Min(PointSegmentDistance(a, c, d), PointSegmentDistance(b, c, d));
            float d2 = Mathf.Min(PointSegmentDistance(c, a, b), PointSegmentDistance(d, a, b));
            return Mathf.Min(d1, d2);
        }

        /// <summary>
        /// True if the blade segment (a→b, this frame) passes within radius of the object
        /// while it moved from c to d during the same frame.
        /// </summary>
        public static bool BladeHits(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float radius)
        {
            return SegmentSegmentDistance(a, b, c, d) <= radius;
        }
    }

    public static class LaunchMath
    {
        public static float TimeToApex(float height, float gravity)
        {
            return Mathf.Sqrt(2f * Mathf.Max(0.01f, height) / Mathf.Max(0.01f, gravity));
        }

        /// <summary>Velocity that makes a projectile peak exactly at <paramref name="apex"/>.</summary>
        public static Vector2 VelocityToApex(Vector2 start, Vector2 apex, float gravity)
        {
            float t = TimeToApex(apex.y - start.y, gravity);
            return new Vector2((apex.x - start.x) / t, gravity * t);
        }

        public static Vector2 PositionAt(Vector2 start, Vector2 velocity, float gravity, float t)
        {
            return new Vector2(start.x + velocity.x * t, start.y + velocity.y * t - 0.5f * gravity * t * t);
        }
    }

    /// <summary>Visible play area on the z = 0 gameplay plane, in world units.</summary>
    public sealed class PlayField
    {
        public float HalfWidth;
        public float HalfHeight;
        /// <summary>Left/right edges after Android safe-area insets.</summary>
        public float SafeLeft;
        public float SafeRight;

        public PlayField(float halfWidth, float halfHeight)
        {
            HalfWidth = halfWidth;
            HalfHeight = halfHeight;
            SafeLeft = -halfWidth;
            SafeRight = halfWidth;
        }

        public float Bottom => -HalfHeight;
        public float Top => HalfHeight;
        public float Height => HalfHeight * 2f;
        public float CenterX => (SafeLeft + SafeRight) * 0.5f;
        public float UsableHalfWidth => (SafeRight - SafeLeft) * 0.5f;
        /// <summary>Objects launch from just below the visible area.</summary>
        public float LaunchY => Bottom - 1.0f;
        /// <summary>Falling objects below this are gone.</summary>
        public float KillY => Bottom - 1.2f;

        public static PlayField FromCamera(Camera cam)
        {
            float dist = Mathf.Abs(cam.transform.position.z);
            float halfH = dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfW = halfH * cam.aspect;
            var field = new PlayField(halfW, halfH);
            Rect sa = UnityEngine.Screen.safeArea;
            float sw = UnityEngine.Screen.width;
            if (sw > 0f)
            {
                field.SafeLeft = -halfW + 2f * halfW * (sa.xMin / sw);
                field.SafeRight = -halfW + 2f * halfW * (sa.xMax / sw);
            }
            return field;
        }
    }

    /// <summary>What a game mode may ask of the play area. Implemented by Arena and by test fakes.</summary>
    public interface IArena
    {
        PlayField Field { get; }
        Projectile Launch(FruitKind kind, bool bomb, Vector2 start, Vector2 velocity, float gravity, float delay, int waveId, int lane);
        int InFlightCount { get; }
        void Banner(string text, Color color, float seconds);
        void Popup(Vector2 worldPos, string text, Color color, float scale);
        void ShowCombo(int fruits, int bonus, Vector2 worldPos);
        void MissMarker(Vector2 worldPos);
        void PlaySfx(Sfx sfx);
        void Haptic(HapticKind kind);
        void SetLaneGuides(float[] laneXs);
    }

    public static class Palette
    {
        public static readonly Color Lime = new Color(0.714f, 0.949f, 0.290f);
        public static readonly Color Mango = new Color(1f, 0.541f, 0.122f);
        public static readonly Color Magenta = new Color(1f, 0.239f, 0.498f);
        public static readonly Color Cream = new Color(1f, 0.957f, 0.878f);
        public static readonly Color Ink = new Color(0.086f, 0.055f, 0.133f);
        public static readonly Color Night = new Color(0.063f, 0.204f, 0.259f);
        public static readonly Color Dusk = new Color(0.157f, 0.071f, 0.259f);
        public static readonly Color Danger = new Color(1f, 0.25f, 0.2f);
        public static readonly Color Gold = new Color(1f, 0.84f, 0.25f);
    }

    public static class ModeInfo
    {
        public static readonly GameModeId[] All =
        {
            GameModeId.Classic, GameModeId.Time, GameModeId.Pipeline, GameModeId.OneShot,
        };

        public static string Name(GameModeId id)
        {
            switch (id)
            {
                case GameModeId.Classic: return "Classic";
                case GameModeId.Time: return "Time";
                case GameModeId.Pipeline: return "Pipeline";
                case GameModeId.OneShot: return "One Shot";
                default: return id.ToString();
            }
        }

        public static string Tagline(GameModeId id)
        {
            var c = GameConfig.Instance;
            switch (id)
            {
                case GameModeId.Classic:
                    return $"{c.classic.startLives} lives. Missed fruit and bombs cost a life.";
                case GameModeId.Time:
                    return $"{c.time.durationSeconds:0} seconds. Bombs burn {c.time.bombTimePenaltySeconds:0} seconds.";
                case GameModeId.Pipeline:
                    return "Fruit streams up three lanes. Keep your streak alive.";
                case GameModeId.OneShot:
                    return "One swipe per wave. Slice every fruit or it's over.";
                default: return "";
            }
        }

        public static Color Accent(GameModeId id)
        {
            switch (id)
            {
                case GameModeId.Classic: return Palette.Lime;
                case GameModeId.Time: return Palette.Gold;
                case GameModeId.Pipeline: return Palette.Mango;
                default: return Palette.Magenta;
            }
        }
    }
}
