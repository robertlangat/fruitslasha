using System;
using System.Collections.Generic;
using UnityEngine;

namespace FruitSlasha
{
    /// <summary>
    /// Runs a game: moves fruit and bombs, turns swipes into slices, spawns halves and effects,
    /// and forwards every gameplay event to the active mode. All four modes share this slicing system.
    /// </summary>
    public sealed class Arena : MonoBehaviour, IArena
    {
        public event Action<GameModeBase> RunFinished;

        Camera _cam;
        VisualLibrary _lib;
        Effects _fx;
        UIManager _ui;
        AudioManager _audio;
        SwipeInput _input;
        GameConfig _cfg;
        PlayField _field;

        readonly List<Projectile> _projectiles = new List<Projectile>();
        readonly List<HalfView> _halves = new List<HalfView>();
        Pool<ObjectView> _fruitPool, _bombPool;
        Pool<HalfView> _halfPool;
        Transform _objectsRoot;

        GameModeBase _mode;
        bool _running;
        float _finishTimer = -1f;
        SwipeInfo _swipe;
        int _swipeCounter;
        float _launchSfxCooldown;

        static readonly Predicate<Projectile> IsDone = p => p.Done;

        public GameModeBase Mode => _mode;
        public IReadOnlyList<Projectile> Projectiles => _projectiles;
        public SwipeInput Input => _input;
        public Camera Camera => _cam;
        public bool Running => _running;
        public PlayField Field => _field;
        public int ActiveObjectsCreated => _fruitPool.Created + _bombPool.Created + _halfPool.Created;

        public int InFlightCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _projectiles.Count; i++) if (!_projectiles[i].Done) n++;
                return n;
            }
        }

        public void Init(Camera cam, VisualLibrary lib, Effects fx, UIManager ui, AudioManager audio, SwipeInput input)
        {
            _cam = cam;
            _lib = lib;
            _fx = fx;
            _ui = ui;
            _audio = audio;
            _input = input;
            _cfg = GameConfig.Instance;
            _field = PlayField.FromCamera(cam);

            _objectsRoot = new GameObject("Objects").transform;
            _objectsRoot.SetParent(transform, false);
            _fruitPool = new Pool<ObjectView>(() => ObjectView.CreateFruit(_objectsRoot), 16);
            _bombPool = new Pool<ObjectView>(() =>
            {
                var b = ObjectView.CreateBomb(_objectsRoot, _lib);
                b.Fuse.clip = _audio != null ? _audio.FuseClip : null;
                return b;
            }, 4);
            _halfPool = new Pool<HalfView>(() => HalfView.Create(_objectsRoot), 24);
        }

        // ------------------------------------------------------------------ lifecycle

        public void StartRun(GameModeBase mode)
        {
            ClearAll();
            _field = PlayField.FromCamera(_cam);
            _fx.FitBackground();
            _mode = mode;
            _running = true;
            _finishTimer = -1f;
            _swipe = null;
            _input.Cancel();
            mode.Begin(this, _cfg);
        }

        public void StopAndClear()
        {
            _running = false;
            _mode = null;
            _finishTimer = -1f;
            _input.Cancel();
            ClearAll();
        }

        void ClearAll()
        {
            for (int i = 0; i < _projectiles.Count; i++) ReleaseView(_projectiles[i]);
            _projectiles.Clear();
            for (int i = 0; i < _halves.Count; i++) _halfPool.Release(_halves[i]);
            _halves.Clear();
            _fx.ClearAll();
            _ui.ClearPopups();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || _mode == null) return;

            if (_running) _mode.Tick(dt);
            StepProjectiles(dt);
            if (_running) ProcessInput(dt);
            StepHalves(dt);

            if (_running && _mode.IsOver)
            {
                _running = false;
                _finishTimer = 1.1f;
                if (_swipe != null)
                {
                    _swipe = null;
                    _input.Cancel();
                }
            }
            else if (!_running && _finishTimer > 0f)
            {
                _finishTimer -= dt;
                if (_finishTimer <= 0f)
                {
                    _finishTimer = -1f;
                    RunFinished?.Invoke(_mode);
                }
            }
        }

        /// <summary>Called when the app pauses: drop any in-progress swipe so it can't resume mid-air.</summary>
        public void CancelSwipe()
        {
            _input.Cancel();
            _swipe = null;
        }

        // ------------------------------------------------------------------ simulation

        void StepProjectiles(float dt)
        {
            _launchSfxCooldown -= dt;
            for (int i = 0; i < _projectiles.Count; i++)
            {
                var p = _projectiles[i];
                if (p.Done) continue;
                bool wasPending = !p.Launched;
                p.Step(dt);
                if (!p.Launched) continue;
                var view = p.View;
                if (wasPending) OnLaunched(p);
                if (view != null) view.Sync(dt);

                if (p.Velocity.y < 0f && p.Position.y < _field.KillY - p.Radius)
                {
                    p.Done = true;
                    ReleaseView(p);
                    if (!p.IsBomb && !p.Sliced && _running && !_mode.IsOver)
                    {
                        _mode.OnFruitMissed(p);
                    }
                }
            }
            _projectiles.RemoveAll(IsDone);
        }

        void OnLaunched(Projectile p)
        {
            if (p.View != null) p.View.gameObject.SetActive(true);
            if (p.IsBomb)
            {
                _audio?.Play(Sfx.BombLaunch, 0.8f);
                if (p.View != null && p.View.Fuse != null && p.View.Fuse.clip != null && SaveData.SfxOn) p.View.Fuse.Play();
            }
            else if (_launchSfxCooldown <= 0f)
            {
                _launchSfxCooldown = 0.08f;
                _audio?.Play(Sfx.Launch, 0.55f, UnityEngine.Random.Range(0.9f, 1.15f));
            }
        }

        void ProcessInput(float dt)
        {
            _input.Poll(_cam);

            if (_input.Began)
            {
                _swipe = new SwipeInfo { Id = ++_swipeCounter };
                _mode.OnSwipeBegan(_swipe);
            }

            if (_swipe != null && _input.HasSegment)
            {
                Vector2 a = _input.SegmentStart, b = _input.SegmentEnd;
                float len = (b - a).magnitude;
                _swipe.Distance += len;
                float speed = len / dt;
                if (speed >= _cfg.slice.minSliceSpeed && _mode.CanSlice(_swipe))
                {
                    if (!_swipe.BladeSounded)
                    {
                        _swipe.BladeSounded = true;
                        _audio?.Play(Sfx.Swipe, 0.5f, UnityEngine.Random.Range(0.9f, 1.2f));
                    }
                    Vector2 dir = (b - a) / Mathf.Max(len, 1e-5f);
                    float pad = _cfg.slice.hitPadding;
                    for (int i = 0; i < _projectiles.Count; i++)
                    {
                        var p = _projectiles[i];
                        if (p.Done || p.Sliced || !p.Launched) continue;
                        if (!SliceMath.BladeHits(a, b, p.PrevPosition, p.Position, p.Radius + pad)) continue;
                        if (p.IsBomb) HitBomb(p);
                        else SliceFruit(p, dir);
                        if (_mode.IsOver) break;
                    }
                }
            }

            if (_input.Ended && _swipe != null)
            {
                var s = _swipe;
                _swipe = null;
                if (!_mode.IsOver) _mode.OnSwipeEnded(s);
            }
        }

        void SliceFruit(Projectile p, Vector2 dir)
        {
            p.Sliced = true;
            p.Done = true;
            _swipe.FruitsSliced++;
            _swipe.LastSlicePos = p.Position;

            var vis = _lib.Get(p.Kind);
            SpawnHalves(p, vis, dir);
            _fx.Juice(p.Position, vis.Def.Juice, vis.Def.Radius);
            _fx.Splat(p.Position, vis.Def.Juice, vis.Def.Radius);
            _audio?.Play(Sfx.Slice, 0.9f, vis.Def.SlicePitch * UnityEngine.Random.Range(0.94f, 1.06f));
            ReleaseView(p);
            _mode.OnFruitSliced(p, _swipe);
        }

        void SpawnHalves(Projectile p, FruitVisual vis, Vector2 dir)
        {
            Vector3 n = new Vector3(-dir.y, dir.x, 0f);
            Vector3 axis = vis.Def.SplitAxis;
            Quaternion rot = Quaternion.FromToRotation(axis, n) * Quaternion.AngleAxis(UnityEngine.Random.Range(0f, 360f), axis);
            Vector3 pos = new Vector3(p.Position.x, p.Position.y, 0f);
            Vector3 inherited = new Vector3(p.Velocity.x, p.Velocity.y, 0f) * 0.55f + new Vector3(dir.x, dir.y, 0f) * 1.2f;
            for (int s = 0; s < 2; s++)
            {
                float sign = s == 0 ? 1f : -1f;
                var h = _halfPool.Get();
                h.gameObject.SetActive(true);
                h.Filter.sharedMesh = s == 0 ? vis.HalfA : vis.HalfB;
                h.Renderer.sharedMaterials = vis.HalfMaterials;
                h.transform.SetPositionAndRotation(pos + n * (0.06f * sign), rot);
                h.Velocity = inherited + n * (1.9f * sign);
                h.Velocity.y += 0.8f;
                Vector3 tumble = new Vector3(dir.x, dir.y, 0f) * sign + UnityEngine.Random.insideUnitSphere * 0.3f;
                h.SpinAxis = tumble.sqrMagnitude > 1e-4f ? tumble.normalized : Vector3.forward;
                h.SpinSpeed = UnityEngine.Random.Range(160f, 320f);
                h.Gravity = Mathf.Max(9f, p.Gravity);
                _halves.Add(h);
            }
        }

        void HitBomb(Projectile p)
        {
            p.Sliced = true;
            p.Done = true;
            _swipe.BombsHit++;
            _fx.Explosion(p.Position);
            _fx.Shake(0.4f, 0.28f);
            _ui.Flash(new Color(1f, 0.95f, 0.85f, 0.85f));
            _audio?.Play(Sfx.BombExplode, 1f);
            Haptics.Play(HapticKind.Heavy);
            ReleaseView(p);
            _mode.OnBombHit(p, _swipe);
        }

        void StepHalves(float dt)
        {
            float kill = _field.KillY - 1f;
            for (int i = _halves.Count - 1; i >= 0; i--)
            {
                var h = _halves[i];
                h.Step(dt);
                if (h.transform.position.y < kill)
                {
                    _halfPool.Release(h);
                    _halves.RemoveAt(i);
                }
            }
        }

        void ReleaseView(Projectile p)
        {
            var v = p.View;
            if (v == null) return;
            p.View = null;
            v.Projectile = null;
            if (v.Fuse != null) v.Fuse.Stop();
            if (v.Halo != null) _bombPool.Release(v);
            else _fruitPool.Release(v);
        }

        // ------------------------------------------------------------------ IArena

        public Projectile Launch(FruitKind kind, bool bomb, Vector2 start, Vector2 velocity, float gravity, float delay, int waveId, int lane)
        {
            float radius = bomb ? _lib.BombRadius * 1.05f : FruitCatalog.Get(kind).HitRadius;
            var p = Projectile.Create(kind, bomb, start, velocity, gravity, radius, delay, waveId, lane);
            var view = bomb ? _bombPool.Get() : _fruitPool.Get();
            if (bomb) view.SetupBomb(p);
            else view.SetupFruit(p, _lib.Get(kind));
            p.View = view;
            _projectiles.Add(p);
            if (p.Launched) OnLaunched(p);
            else view.gameObject.SetActive(false);
            return p;
        }

        public void Banner(string text, Color color, float seconds) => _ui.Banner(text, color, seconds);

        public void Popup(Vector2 worldPos, string text, Color color, float scale) =>
            _ui.Popup(_cam.WorldToScreenPoint(new Vector3(worldPos.x, worldPos.y, 0f)), text, color, scale);

        public void ShowCombo(int fruits, int bonus, Vector2 worldPos)
        {
            Vector2 clamped = new Vector2(
                Mathf.Clamp(worldPos.x, _field.SafeLeft + 1.4f, _field.SafeRight - 1.4f),
                Mathf.Clamp(worldPos.y, _field.Bottom + 2f, _field.Top - 2.5f));
            var screen = _cam.WorldToScreenPoint(new Vector3(clamped.x, clamped.y, 0f));
            _ui.Popup(screen, fruits + " FRUIT COMBO", Palette.Gold, 1.25f);
            _ui.Popup(screen + new Vector3(0f, -Screen.height * 0.045f, 0f), "+" + bonus, Palette.Lime, 1.1f);
            _audio?.Play(Sfx.Combo, 0.9f, 1f + Mathf.Min(0.3f, (fruits - 3) * 0.05f));
            Haptics.Play(HapticKind.Light);
        }

        public void MissMarker(Vector2 worldPos)
        {
            Vector2 pos = new Vector2(Mathf.Clamp(worldPos.x, _field.SafeLeft + 0.5f, _field.SafeRight - 0.5f), _field.Bottom + 0.6f);
            Popup(pos, "X", Palette.Danger, 1.6f);
            _audio?.Play(Sfx.Miss, 0.8f);
        }

        public void PlaySfx(Sfx sfx) => _audio?.Play(sfx);

        public void Haptic(HapticKind kind) => Haptics.Play(kind);

        public void SetLaneGuides(float[] laneXs) => _fx.SetLanes(laneXs, _field.Height);
    }
}
