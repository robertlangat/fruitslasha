using System.Collections.Generic;
using UnityEngine;

namespace FruitSlasha
{
    /// <summary>
    /// Juice bursts, splats, bomb sparks, camera shake, the game background and Pipeline lane guides.
    /// Particle bursts all go through two shared ParticleSystems (Emit), so nothing is instantiated in play.
    /// </summary>
    public sealed class Effects : MonoBehaviour
    {
        VisualLibrary _lib;
        Camera _cam;
        ParticleSystem _juice;
        ParticleSystem _sparks;
        SpriteRenderer _background;
        readonly List<SpriteRenderer> _lanes = new List<SpriteRenderer>();
        Pool<SpriteRenderer> _splatPool;
        readonly List<SpriteRenderer> _activeSplats = new List<SpriteRenderer>();
        readonly List<float> _splatAge = new List<float>();
        Vector3 _camBase;
        float _shakeTime, _shakeDuration, _shakeMagnitude;

        const float SplatLife = 2.4f;
        const float BackgroundZ = 12f;

        public void Init(VisualLibrary lib, Camera cam)
        {
            _lib = lib;
            _cam = cam;
            _camBase = cam.transform.position;
            _juice = MakeSystem("Juice", 900, 1.4f, new ParticleSystem.MinMaxCurve(0.45f, 0.9f), new ParticleSystem.MinMaxCurve(2f, 7f));
            _sparks = MakeSystem("Sparks", 300, 0.4f, new ParticleSystem.MinMaxCurve(0.3f, 0.7f), new ParticleSystem.MinMaxCurve(4f, 11f));

            var bg = new GameObject("GameBackground");
            bg.transform.SetParent(transform, false);
            _background = bg.AddComponent<SpriteRenderer>();
            _background.sprite = lib.GameBackground;
            _background.sortingOrder = -100;
            bg.transform.position = new Vector3(0f, 0f, BackgroundZ);
            FitBackground();

            _splatPool = new Pool<SpriteRenderer>(() =>
            {
                var go = new GameObject("Splat");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _lib.Splat;
                sr.sortingOrder = -40;
                return sr;
            }, 12);

            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("Lane" + i);
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _lib.White;
                sr.color = new Color(1f, 1f, 1f, 0.06f);
                sr.sortingOrder = -60;
                go.SetActive(false);
                _lanes.Add(sr);
            }
        }

        ParticleSystem MakeSystem(string name, int max, float gravity, ParticleSystem.MinMaxCurve life, ParticleSystem.MinMaxCurve speed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 0f, -0.6f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.startLifetime = life;
            main.startSpeed = speed;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.2f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(VisualLibrary.SpriteShader()) { mainTexture = _lib.Dot.texture };
            renderer.sharedMaterial = mat;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingOrder = 20;
            ps.Play();
            return ps;
        }

        public void FitBackground()
        {
            if (_background == null || _cam == null) return;
            float dist = BackgroundZ - _cam.transform.position.z;
            float halfH = dist * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfW = halfH * _cam.aspect;
            var size = _background.sprite.bounds.size;
            float scale = Mathf.Max(halfW * 2f / size.x, halfH * 2f / size.y) * 1.08f;
            _background.transform.localScale = Vector3.one * scale;
        }

        public void ShowGameBackground(bool on)
        {
            if (_background != null) _background.gameObject.SetActive(on);
        }

        public void Juice(Vector2 pos, Color color, float radius)
        {
            var ep = new ParticleSystem.EmitParams
            {
                position = new Vector3(pos.x, pos.y, -0.6f),
                applyShapeToPosition = true,
            };
            color.a = 1f;
            ep.startColor = color;
            _juice.Emit(ep, 18);
            ep.startSize = 0.32f * Mathf.Max(0.6f, radius * 2f);
            ep.startColor = Color.Lerp(color, Color.white, 0.15f);
            _juice.Emit(ep, 5);
        }

        public void Splat(Vector2 pos, Color color, float radius)
        {
            var sr = _splatPool.Get();
            sr.gameObject.SetActive(true);
            sr.transform.position = new Vector3(pos.x, pos.y, BackgroundZ - 0.5f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            float s = radius * Random.Range(2.6f, 3.4f);
            sr.transform.localScale = new Vector3(s, s, 1f);
            color.a = 0.8f;
            sr.color = color;
            _activeSplats.Add(sr);
            _splatAge.Add(0f);
            if (_activeSplats.Count > 14)
            {
                _splatPool.Release(_activeSplats[0]);
                _activeSplats.RemoveAt(0);
                _splatAge.RemoveAt(0);
            }
        }

        public void Explosion(Vector2 pos)
        {
            var ep = new ParticleSystem.EmitParams
            {
                position = new Vector3(pos.x, pos.y, -0.8f),
                applyShapeToPosition = true,
                startColor = new Color(1f, 0.75f, 0.2f),
            };
            _sparks.Emit(ep, 40);
            ep.startColor = new Color(1f, 0.3f, 0.15f);
            ep.startSize = 0.35f;
            _sparks.Emit(ep, 16);
            ep.startColor = new Color(0.35f, 0.32f, 0.38f);
            ep.startSize = 0.5f;
            _sparks.Emit(ep, 10);
        }

        public void Shake(float duration, float magnitude)
        {
            _shakeDuration = duration;
            _shakeTime = duration;
            _shakeMagnitude = magnitude;
        }

        public void SetLanes(float[] xs, float height)
        {
            for (int i = 0; i < _lanes.Count; i++)
            {
                bool on = xs != null && i < xs.Length;
                _lanes[i].gameObject.SetActive(on);
                if (!on) continue;
                _lanes[i].transform.position = new Vector3(xs[i], 0f, 6f);
                _lanes[i].transform.localScale = new Vector3(1.25f, height * 1.6f, 1f);
            }
        }

        public void ClearAll()
        {
            for (int i = 0; i < _activeSplats.Count; i++) _splatPool.Release(_activeSplats[i]);
            _activeSplats.Clear();
            _splatAge.Clear();
            _juice.Clear();
            _sparks.Clear();
            SetLanes(null, 0f);
            _shakeTime = 0f;
            if (_cam != null) _cam.transform.position = _camBase;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _activeSplats.Count - 1; i >= 0; i--)
            {
                _splatAge[i] += dt;
                float t = _splatAge[i] / SplatLife;
                if (t >= 1f)
                {
                    _splatPool.Release(_activeSplats[i]);
                    _activeSplats.RemoveAt(i);
                    _splatAge.RemoveAt(i);
                    continue;
                }
                var c = _activeSplats[i].color;
                c.a = 0.8f * (1f - t * t);
                _activeSplats[i].color = c;
            }

            if (_cam == null) return;
            if (_shakeTime > 0f && dt > 0f)
            {
                _shakeTime -= dt;
                float k = Mathf.Clamp01(_shakeTime / Mathf.Max(0.01f, _shakeDuration));
                Vector2 off = Random.insideUnitCircle * _shakeMagnitude * k;
                _cam.transform.position = _camBase + new Vector3(off.x, off.y, 0f);
            }
            else if (_shakeTime <= 0f)
            {
                _cam.transform.position = _camBase;
            }
        }
    }
}
