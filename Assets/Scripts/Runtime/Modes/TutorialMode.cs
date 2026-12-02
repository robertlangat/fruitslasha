using UnityEngine;

namespace FruitSlasha
{
    /// <summary>
    /// First-run tutorial: three short practice steps (slice, avoid a bomb, make a combo).
    /// Nothing is scored and nothing is lost; a failed step simply repeats.
    /// </summary>
    public sealed class TutorialMode : GameModeBase
    {
        public const int StepCount = 3;

        int _step;
        float _timer;
        bool _waiting;
        bool _succeeded;
        bool _failed;

        public override GameModeId Id => GameModeId.Classic;
        public override string DisplayName => "How to play";
        public override bool SavesScores => false;
        public override bool IsTutorial => true;
        protected override float StartDelay => 0.6f;
        public bool Completed { get; private set; }
        public int Step => _step;

        public override string StatusText => _step < StepCount ? $"PRACTICE {_step + 1}/{StepCount}" : "";

        static readonly string[] Prompts =
        {
            "SWIPE ACROSS THE FRUIT\nTO SLICE IT",
            "BOMBS EXPLODE!\nLET THIS ONE FALL",
            "SLICE 3 FRUITS IN ONE SWIPE\nFOR A COMBO BONUS",
        };

        protected override void OnBegin()
        {
            _step = 0;
            _timer = 0.2f;
            _waiting = false;
        }

        protected override void OnTick(float dt)
        {
            _timer -= dt;
            if (_timer > 0f) return;

            if (_step >= StepCount)
            {
                Completed = true;
                EndRun("READY!", "Tutorial complete");
                return;
            }

            if (!_waiting)
            {
                LaunchStep();
                return;
            }

            if (Arena.InFlightCount > 0) return;

            // The step's objects have all left the screen.
            if (_step == 1 && !_failed) _succeeded = true;
            if (_succeeded) NextStep();
            else Retry();
        }

        void LaunchStep()
        {
            _waiting = true;
            _succeeded = false;
            _failed = false;
            Arena.Banner(Prompts[_step], Palette.Cream, 60f);
            var f = Arena.Field;
            float g = 6.5f;
            switch (_step)
            {
                case 0:
                    LaunchTo(FruitKind.Orange, false, new Vector2(f.CenterX, f.Bottom + f.Height * 0.5f), g, 0f);
                    break;
                case 1:
                    LaunchTo(FruitKind.Orange, true, new Vector2(f.CenterX, f.Bottom + f.Height * 0.5f), g, 0f);
                    break;
                case 2:
                {
                    float s = Mathf.Min(1.2f, f.UsableHalfWidth * 0.55f);
                    float y = f.Bottom + f.Height * 0.5f;
                    LaunchTo(FruitKind.Watermelon, false, new Vector2(f.CenterX - s, y), g, 0f);
                    LaunchTo(FruitKind.Mango, false, new Vector2(f.CenterX, y), g, 0f);
                    LaunchTo(FruitKind.Pineapple, false, new Vector2(f.CenterX + s, y), g, 0f);
                    break;
                }
            }
        }

        void LaunchTo(FruitKind kind, bool bomb, Vector2 apex, float g, float delay)
        {
            var start = new Vector2(apex.x, Arena.Field.LaunchY);
            Arena.Launch(kind, bomb, start, LaunchMath.VelocityToApex(start, apex, g), g, delay, _step, -1);
        }

        void NextStep()
        {
            _step++;
            _waiting = false;
            _timer = 0.7f;
            Arena.PlaySfx(Sfx.WaveClear);
            Arena.Banner(_step >= StepCount ? "YOU'RE READY!" : "NICE!", Palette.Lime, 0.9f);
            if (_step >= StepCount) _timer = 1.2f;
        }

        void Retry()
        {
            _waiting = false;
            _timer = 0.9f;
            Arena.Banner(_step == 1 ? "OOPS! AVOID THE BOMB" : "TRY AGAIN!", Palette.Gold, 0.9f);
        }

        public override void OnFruitSliced(Projectile p, SwipeInfo swipe)
        {
            base.OnFruitSliced(p, swipe);
            if (_step == 0) _succeeded = true;
        }

        public override void OnBombHit(Projectile p, SwipeInfo swipe)
        {
            _failed = true;
        }

        public override void OnSwipeEnded(SwipeInfo swipe)
        {
            base.OnSwipeEnded(swipe);
            if (_step == 2 && swipe.FruitsSliced >= Config.score.comboMinFruits) _succeeded = true;
        }

        protected override int PointsForSlice(Projectile p) => 0;
    }
}
