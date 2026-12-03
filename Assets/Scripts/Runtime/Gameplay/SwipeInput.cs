using UnityEngine;
using UnityEngine.EventSystems;

namespace FruitSlasha
{
    /// <summary>
    /// Reads one finger (or the mouse in the editor) and reports the swipe as a series of
    /// world-space segments, one per frame. The arena tests each whole segment against every object,
    /// so a fast flick that jumps across the screen in one frame still cuts everything it crossed.
    /// </summary>
    public sealed class SwipeInput : MonoBehaviour
    {
        public bool Began { get; private set; }
        public bool Ended { get; private set; }
        public bool HasSegment { get; private set; }
        public bool IsDown => _tracking;
        public Vector2 SegmentStart { get; private set; }
        public Vector2 SegmentEnd { get; private set; }

        int _fingerId = -1;
        bool _tracking;
        bool _usingMouse;
        Vector2 _last;
        TrailRenderer _trail;
        Transform _trailT;

        public void Init(Material trailMaterial, float trailTime)
        {
            var go = new GameObject("SwipeTrail");
            go.transform.SetParent(transform, false);
            _trailT = go.transform;
            _trail = go.AddComponent<TrailRenderer>();
            _trail.sharedMaterial = trailMaterial;
            _trail.time = trailTime;
            _trail.minVertexDistance = 0.03f;
            _trail.widthMultiplier = 0.24f;
            _trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            _trail.numCapVertices = 4;
            _trail.numCornerVertices = 2;
            _trail.sortingOrder = 10;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.75f, 1f, 0.85f), 0.6f), new GradientColorKey(Palette.Lime, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            _trail.colorGradient = g;
            _trail.emitting = false;
        }

        /// <summary>Stops the current swipe without reporting an end (used on pause / game over).</summary>
        public void Cancel()
        {
            _tracking = false;
            _fingerId = -1;
            Began = Ended = HasSegment = false;
            if (_trail != null) _trail.emitting = false;
        }

        static bool OverUI(int pointerId)
        {
            var es = EventSystem.current;
            return es != null && es.IsPointerOverGameObject(pointerId);
        }

        static Vector2 ToWorld(Camera cam, Vector2 screen)
        {
            Ray r = cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            if (Mathf.Abs(r.direction.z) < 1e-5f) return new Vector2(r.origin.x, r.origin.y);
            float t = -r.origin.z / r.direction.z;
            Vector3 w = r.origin + r.direction * t;
            return new Vector2(w.x, w.y);
        }

        // Scripted input (used only by the automated screenshot run).
        bool _injActive, _injDown;
        Vector2 _injPos;

        public void InjectDown(Vector2 world)
        {
            _injActive = true;
            _injDown = true;
            _injPos = world;
        }

        public void InjectMove(Vector2 world) => _injPos = world;

        public void InjectUp() => _injDown = false;

        bool PollInjected()
        {
            if (!_injActive) return false;
            if (!_tracking)
            {
                if (_injDown)
                {
                    _tracking = true;
                    _usingMouse = false;
                    _last = _injPos;
                    Began = true;
                    _trailT.position = new Vector3(_injPos.x, _injPos.y, -1f);
                    _trail.Clear();
                    _trail.emitting = true;
                }
                else _injActive = false;
                return true;
            }
            if ((_injPos - _last).sqrMagnitude > 1e-8f)
            {
                SegmentStart = _last;
                SegmentEnd = _injPos;
                HasSegment = true;
                _last = _injPos;
            }
            _trailT.position = new Vector3(_injPos.x, _injPos.y, -1f);
            if (!_injDown)
            {
                Ended = true;
                _tracking = false;
                _injActive = false;
                _trail.emitting = false;
            }
            return true;
        }

        /// <summary>Call once per frame from the arena before hit testing.</summary>
        public void Poll(Camera cam)
        {
            Began = Ended = HasSegment = false;
            if (PollInjected()) return;

            bool began = false, held = false, ended = false;
            Vector2 screen = Vector2.zero;

            if (Input.touchCount > 0 || (_tracking && !_usingMouse))
            {
                if (!_tracking)
                {
                    for (int i = 0; i < Input.touchCount; i++)
                    {
                        Touch t = Input.GetTouch(i);
                        if (t.phase != TouchPhase.Began) continue;
                        if (OverUI(t.fingerId)) continue;
                        _fingerId = t.fingerId;
                        _usingMouse = false;
                        began = true;
                        screen = t.position;
                        break;
                    }
                }
                else
                {
                    bool found = false;
                    for (int i = 0; i < Input.touchCount; i++)
                    {
                        Touch t = Input.GetTouch(i);
                        if (t.fingerId != _fingerId) continue;
                        found = true;
                        screen = t.position;
                        if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) ended = true;
                        else held = true;
                        break;
                    }
                    if (!found)
                    {
                        ended = true;
                        screen = Vector2.negativeInfinity;
                    }
                }
            }
            else if (!Application.isMobilePlatform || _usingMouse)
            {
                if (!_tracking && Input.GetMouseButtonDown(0) && !OverUI(-1))
                {
                    began = true;
                    _usingMouse = true;
                    screen = Input.mousePosition;
                }
                else if (_tracking && _usingMouse)
                {
                    screen = Input.mousePosition;
                    if (Input.GetMouseButtonUp(0) || !Input.GetMouseButton(0)) ended = true;
                    else held = true;
                }
            }

            if (began)
            {
                Vector2 w = ToWorld(cam, screen);
                _tracking = true;
                _last = w;
                Began = true;
                _trailT.position = new Vector3(w.x, w.y, -1f);
                _trail.Clear();
                _trail.emitting = true;
                return;
            }

            if (!_tracking) return;

            if (held || ended)
            {
                if (!float.IsNegativeInfinity(screen.x))
                {
                    Vector2 w = ToWorld(cam, screen);
                    if ((w - _last).sqrMagnitude > 1e-8f)
                    {
                        SegmentStart = _last;
                        SegmentEnd = w;
                        HasSegment = true;
                        _last = w;
                    }
                    _trailT.position = new Vector3(w.x, w.y, -1f);
                }
            }

            if (ended)
            {
                Ended = true;
                _tracking = false;
                _fingerId = -1;
                _trail.emitting = false;
            }
        }
    }
}
