using System;
using System.Collections.Generic;
using UnityEngine;

namespace FruitSlasha
{
    /// <summary>Simple component pool so fruit, halves and effects are reused instead of instantiated.</summary>
    public sealed class Pool<T> where T : Component
    {
        readonly Func<T> _create;
        readonly Stack<T> _free = new Stack<T>();
        public int Created { get; private set; }

        public Pool(Func<T> create, int prewarm)
        {
            _create = create;
            for (int i = 0; i < prewarm; i++)
            {
                var item = Make();
                item.gameObject.SetActive(false);
                _free.Push(item);
            }
        }

        T Make()
        {
            Created++;
            return _create();
        }

        public T Get() => _free.Count > 0 ? _free.Pop() : Make();

        public void Release(T item)
        {
            if (item == null) return;
            item.gameObject.SetActive(false);
            _free.Push(item);
        }
    }

    /// <summary>Renders one fruit or bomb and mirrors its Projectile.</summary>
    public sealed class ObjectView : MonoBehaviour
    {
        public MeshFilter Filter;
        public MeshRenderer Renderer;
        public Projectile Projectile;
        public FruitVisual Visual;

        // Bomb-only parts
        public Transform Spark;
        public SpriteRenderer Halo;
        public AudioSource Fuse;

        Vector3 _spinAxis;
        float _spinSpeed;
        float _pulse;

        public static ObjectView CreateFruit(Transform parent)
        {
            var go = new GameObject("Fruit");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<ObjectView>();
            v.Filter = go.AddComponent<MeshFilter>();
            v.Renderer = go.AddComponent<MeshRenderer>();
            ConfigureRenderer(v.Renderer);
            return v;
        }

        public static ObjectView CreateBomb(Transform parent, VisualLibrary lib)
        {
            var go = new GameObject("Bomb");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<ObjectView>();
            v.Filter = go.AddComponent<MeshFilter>();
            v.Renderer = go.AddComponent<MeshRenderer>();
            ConfigureRenderer(v.Renderer);
            v.Filter.sharedMesh = lib.BombMesh;
            v.Renderer.sharedMaterials = lib.BombMaterials;

            var halo = new GameObject("Halo");
            halo.transform.SetParent(go.transform, false);
            halo.transform.localPosition = new Vector3(0f, 0f, 0.6f);
            v.Halo = halo.AddComponent<SpriteRenderer>();
            v.Halo.sprite = lib.RingSprite;
            v.Halo.color = new Color(1f, 0.15f, 0.1f, 0.85f);
            v.Halo.sortingOrder = -5;
            halo.transform.localScale = Vector3.one * lib.BombRadius * 3.1f;

            var spark = new GameObject("Spark");
            spark.transform.SetParent(go.transform, false);
            spark.transform.localPosition = lib.BombFuseTip + new Vector3(0f, 0f, -0.15f);
            var sr = spark.AddComponent<SpriteRenderer>();
            sr.sprite = lib.Dot;
            sr.color = new Color(1f, 0.85f, 0.3f, 1f);
            sr.sortingOrder = 5;
            v.Spark = spark.transform;

            v.Fuse = go.AddComponent<AudioSource>();
            v.Fuse.playOnAwake = false;
            v.Fuse.loop = true;
            v.Fuse.spatialBlend = 0f;
            v.Fuse.volume = 0.32f;
            return v;
        }

        static void ConfigureRenderer(MeshRenderer r)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        public void SetupFruit(Projectile p, FruitVisual vis)
        {
            Projectile = p;
            Visual = vis;
            Filter.sharedMesh = vis.Whole;
            Renderer.sharedMaterials = vis.WholeMaterials;
            transform.localScale = Vector3.one;
            transform.rotation = Quaternion.Euler(UnityEngine.Random.Range(-25f, 25f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(-30f, 30f));
            _spinAxis = new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(-0.4f, 0.4f), UnityEngine.Random.Range(-1f, 1f)).normalized;
            if (_spinAxis.sqrMagnitude < 0.01f) _spinAxis = Vector3.forward;
            _spinSpeed = UnityEngine.Random.Range(60f, 200f) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
            Sync(0f);
        }

        public void SetupBomb(Projectile p)
        {
            Projectile = p;
            Visual = null;
            transform.rotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-20f, 20f));
            _spinAxis = Vector3.forward;
            _spinSpeed = UnityEngine.Random.Range(40f, 110f) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
            _pulse = UnityEngine.Random.value * 10f;
            Sync(0f);
        }

        public void Sync(float dt)
        {
            var p = Projectile;
            transform.position = new Vector3(p.Position.x, p.Position.y, 0f);
            if (dt > 0f) transform.Rotate(_spinAxis, _spinSpeed * dt, Space.World);
            if (p.IsBomb)
            {
                _pulse += dt;
                float s = 0.32f + 0.12f * Mathf.Abs(Mathf.Sin(_pulse * 18f)) + 0.05f * Mathf.Sin(_pulse * 47f);
                if (Spark != null) Spark.localScale = Vector3.one * s;
                if (Halo != null)
                {
                    var c = Halo.color;
                    c.a = 0.55f + 0.35f * Mathf.Abs(Mathf.Sin(_pulse * 5f));
                    Halo.color = c;
                    Halo.transform.rotation = Quaternion.identity;
                }
            }
        }
    }

    /// <summary>One flying half of a sliced fruit.</summary>
    public sealed class HalfView : MonoBehaviour
    {
        public MeshFilter Filter;
        public MeshRenderer Renderer;
        public Vector3 Velocity;
        public Vector3 SpinAxis;
        public float SpinSpeed;
        public float Gravity;

        public static HalfView Create(Transform parent)
        {
            var go = new GameObject("FruitHalf");
            go.transform.SetParent(parent, false);
            var h = go.AddComponent<HalfView>();
            h.Filter = go.AddComponent<MeshFilter>();
            h.Renderer = go.AddComponent<MeshRenderer>();
            h.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            h.Renderer.receiveShadows = false;
            h.Renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            h.Renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return h;
        }

        public void Step(float dt)
        {
            Velocity.y -= Gravity * dt;
            transform.position += Velocity * dt;
            transform.Rotate(SpinAxis, SpinSpeed * dt, Space.World);
        }
    }
}
