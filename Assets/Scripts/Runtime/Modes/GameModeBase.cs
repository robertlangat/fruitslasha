using UnityEngine;

namespace FruitSlasha
{
    /// <summary>
    /// Rules for one game mode. Modes are plain C# (no MonoBehaviour) and only talk to the play area
    /// through <see cref="IArena"/>, so they can be unit-tested with a fake arena.
    /// </summary>
    public abstract class GameModeBase
    {
        protected IArena Arena;
        protected GameConfig Config;
        protected int WaveCounter;
        float _startTimer;

        public ScoreState Score { get; } = new ScoreState();
        public bool IsOver { get; private set; }
        public string OverTitle { get; private set; } = "GAME OVER";
        public string OverReason { get; private set; } = "";
        public float Elapsed { get; private set; }
        public bool Started => _startTimer <= 0f;

        public abstract GameModeId Id { get; }
        public virtual string DisplayName => ModeInfo.Name(Id);
        public virtual bool SavesScores => true;
        public virtual bool IsTutorial => false;
        protected virtual float StartDelay => 1.0f;

        // HUD hooks
        public virtual int Lives => -1;
        public virtual int MaxLives => 0;
        public virtual float TimeRemaining => -1f;
        public virtual string StatusText => "";

        public void Begin(IArena arena, GameConfig config)
        {
            Arena = arena;
            Config = config;
            _startTimer = StartDelay;
            OnBegin();
            if (_startTimer > 0f) Arena.Banner(DisplayName.ToUpperInvariant(), ModeInfo.Accent(Id), _startTimer);
        }

        public void Tick(float dt)
        {
            if (IsOver) return;
            if (_startTimer > 0f)
            {
                _startTimer -= dt;
                if (_startTimer <= 0f)
                {
                    if (!IsTutorial)
                    {
                        Arena.Banner("GO!", Palette.Lime, 0.6f);
                        Arena.PlaySfx(Sfx.Start);
                    }
                    OnStarted();
                }
                return;
            }
            Elapsed += dt;
            OnTick(dt);
        }

        protected virtual void OnBegin() { }
        protected virtual void OnStarted() { }
        protected abstract void OnTick(float dt);

        /// <summary>Whether the given swipe may cut anything right now.</summary>
        public virtual bool CanSlice(SwipeInfo swipe) => !IsOver && Started;

        public virtual void OnSwipeBegan(SwipeInfo swipe) { }

        public virtual void OnFruitSliced(Projectile p, SwipeInfo swipe)
        {
            int pts = PointsForSlice(p);
            Score.Add(pts);
            Score.FruitsSliced++;
            if (pts > 0) Arena.Popup(p.Position, "+" + pts, Palette.Cream, 0.8f);
        }

        protected virtual int PointsForSlice(Projectile p) => Config.score.pointsPerFruit;

        public virtual void OnFruitMissed(Projectile p) { }

        public virtual void OnBombHit(Projectile p, SwipeInfo swipe) { }

        /// <summary>Awards the combo bonus when 3+ fruits were cut in one continuous swipe.</summary>
        public virtual void OnSwipeEnded(SwipeInfo swipe)
        {
            if (IsOver) return;
            int bonus = ScoreRules.ComboBonus(swipe.FruitsSliced, Config.score);
            if (bonus <= 0) return;
            Score.Add(bonus);
            Score.CombosMade++;
            if (swipe.FruitsSliced > Score.BestCombo) Score.BestCombo = swipe.FruitsSliced;
            Arena.ShowCombo(swipe.FruitsSliced, bonus, swipe.LastSlicePos);
        }

        protected void EndRun(string title, string reason)
        {
            if (IsOver) return;
            IsOver = true;
            OverTitle = title;
            OverReason = reason;
            if (IsTutorial) return;
            Arena.PlaySfx(Sfx.GameOver);
            Arena.Haptic(HapticKind.Medium);
        }

        public static GameModeBase Create(GameModeId id)
        {
            switch (id)
            {
                case GameModeId.Time: return new TimeMode();
                case GameModeId.Pipeline: return new PipelineMode();
                case GameModeId.OneShot: return new OneShotMode();
                default: return new ClassicMode();
            }
        }
    }

    /// <summary>Random arcing waves used by Classic and Time.</summary>
    public static class WaveSpawner
    {
        public static void LaunchArc(IArena arena, FruitKind kind, bool bomb, float gravity, float delay, int waveId)
        {
            var f = arena.Field;
            float uw = f.UsableHalfWidth;
            float cx = f.CenterX;
            float sx = cx + Random.Range(-0.85f, 0.85f) * uw;
            float apexY = f.Bottom + f.Height * Random.Range(0.52f, 0.84f);
            float ax = cx + Mathf.Clamp((sx - cx) * 0.35f + Random.Range(-0.45f, 0.45f) * uw, -0.72f * uw, 0.72f * uw);
            var start = new Vector2(sx, f.LaunchY);
            var v = LaunchMath.VelocityToApex(start, new Vector2(ax, apexY), gravity);
            arena.Launch(kind, bomb, start, v, gravity, delay, waveId, -1);
        }

        /// <summary>Launches one wave. Returns the number of fruit (not bombs) launched.</summary>
        public static int SpawnRandomWave(IArena arena, DifficultyCurve curve, float elapsed, int waveId)
        {
            int fruits = curve.FruitCount(elapsed);
            int bombs = Mathf.Min(curve.BombCount(elapsed), Mathf.Max(0, fruits));
            float g = curve.Gravity(elapsed);
            bool stagger = Random.value < curve.staggerChance;
            int total = fruits + bombs;
            // Decide bomb slots so a bomb never comes first in a staggered wave.
            float delay = 0f;
            int bombsLeft = bombs;
            for (int i = 0; i < total; i++)
            {
                int remaining = total - i;
                bool bomb = bombsLeft > 0 && i > 0 && Random.value < bombsLeft / (float)remaining;
                if (bombsLeft > 0 && remaining == bombsLeft) bomb = true;
                if (bomb) bombsLeft--;
                LaunchArc(arena, FruitCatalog.Random(), bomb, g, delay, waveId);
                if (stagger) delay += Random.Range(0.14f, 0.32f);
            }
            return fruits;
        }
    }
}
