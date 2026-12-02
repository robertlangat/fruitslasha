using System.Collections.Generic;
using UnityEngine;

namespace FruitSlasha
{
    /// <summary>
    /// Builds every 3D model in the game from code: whole fruit, fruit halves with a flesh cap, and the bomb.
    /// Models are deformed UV spheres, so halves line up exactly with the whole fruit.
    /// </summary>
    public static class ProceduralMeshes
    {
        const int Rows = 16; // latitude segments (must be even)
        const int Cols = 24; // longitude segments (must be divisible by 4)

        sealed class Builder
        {
            public readonly List<Vector3> Verts = new List<Vector3>();
            public readonly List<Vector3> Param = new List<Vector3>(); // direction used for outward tests
            public readonly List<Vector2> Uvs = new List<Vector2>();
            public readonly List<int>[] Tris;

            public Builder(int submeshes)
            {
                Tris = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) Tris[i] = new List<int>();
            }

            public int Add(Vector3 pos, Vector3 outwardHint, Vector2 uv)
            {
                Verts.Add(pos);
                Param.Add(outwardHint);
                Uvs.Add(uv);
                return Verts.Count - 1;
            }

            /// <summary>Adds a triangle wound so its front face points along the summed outward hints.</summary>
            public void Tri(int sub, int a, int b, int c)
            {
                Vector3 n = Vector3.Cross(Verts[b] - Verts[a], Verts[c] - Verts[a]);
                if (n.sqrMagnitude < 1e-12f) return;
                Vector3 outward = Param[a] + Param[b] + Param[c];
                if (Vector3.Dot(n, outward) < 0f)
                {
                    int t = b;
                    b = c;
                    c = t;
                }
                Tris[sub].Add(a);
                Tris[sub].Add(b);
                Tris[sub].Add(c);
            }

            /// <summary>Adds a double-sided triangle (for thin leaves).</summary>
            public void TwoSided(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
            {
                int a1 = Add(a, normal, Vector2.zero), b1 = Add(b, normal, Vector2.zero), c1 = Add(c, normal, Vector2.zero);
                Tri(sub, a1, b1, c1);
                int a2 = Add(a, -normal, Vector2.zero), b2 = Add(b, -normal, Vector2.zero), c2 = Add(c, -normal, Vector2.zero);
                Tri(sub, a2, b2, c2);
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(Verts);
                mesh.SetUVs(0, Uvs);
                int used = 0;
                for (int i = 0; i < Tris.Length; i++) if (Tris[i].Count > 0) used = i + 1;
                mesh.subMeshCount = Mathf.Max(1, used);
                for (int i = 0; i < mesh.subMeshCount; i++) mesh.SetTriangles(Tris[i], i);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                mesh.UploadMeshData(false);
                return mesh;
            }
        }

        static Vector3 SpherePoint(float theta, float phi)
        {
            float st = Mathf.Sin(theta);
            return new Vector3(st * Mathf.Cos(phi), Mathf.Cos(theta), st * Mathf.Sin(phi));
        }

        /// <summary>Deforms a point on the unit sphere into the fruit's shape.</summary>
        public static Vector3 Shape(Vector3 p, FruitDef d)
        {
            Vector3 q = Vector3.Scale(p, d.Scale);
            switch (d.Shape)
            {
                case FruitShape.Lemon:
                {
                    float ax = Mathf.Abs(p.x);
                    q.x += Mathf.Sign(p.x) * 0.22f * Mathf.Pow(ax, 10f);
                    break;
                }
                case FruitShape.Apple:
                {
                    float r2 = p.x * p.x + p.z * p.z;
                    float dimple = Mathf.Exp(-r2 / 0.04f);
                    q.y -= Mathf.Sign(p.y) * dimple * (p.y > 0f ? 0.2f : 0.12f);
                    q.x *= 1f + 0.06f * p.y;
                    q.z *= 1f + 0.06f * p.y;
                    break;
                }
                case FruitShape.Mango:
                    q.x += 0.1f * (p.y * p.y - 0.35f) + 0.05f * p.y;
                    break;
                case FruitShape.Banana:
                    q.x += d.Bend * (1f - p.y * p.y);
                    break;
                case FruitShape.Coconut:
                    q *= 1f + 0.035f * Mathf.Sin(p.x * 9f + p.y * 7f) * Mathf.Sin(p.z * 8f + 1.3f);
                    break;
                case FruitShape.Pineapple:
                    if (p.y > 0.75f) q.y -= (p.y - 0.75f) * 0.35f;
                    break;
            }
            return q * d.Radius;
        }

        static void AddPatch(Builder b, FruitDef d, float th0, float th1, float ph0, float ph1, int rows, int cols, int sub)
        {
            int start = b.Verts.Count;
            for (int i = 0; i <= rows; i++)
            {
                float th = Mathf.Lerp(th0, th1, i / (float)rows);
                for (int j = 0; j <= cols; j++)
                {
                    float ph = Mathf.Lerp(ph0, ph1, j / (float)cols);
                    Vector3 p = SpherePoint(th, ph);
                    var uv = new Vector2(ph / (2f * Mathf.PI), 1f - th / Mathf.PI);
                    b.Add(Shape(p, d), p, uv);
                }
            }
            int stride = cols + 1;
            for (int i = 0; i < rows; i++)
            {
                for (int j = 0; j < cols; j++)
                {
                    int a = start + i * stride + j;
                    int bb = a + 1;
                    int c = a + stride;
                    int dd = c + 1;
                    b.Tri(sub, a, c, bb);
                    b.Tri(sub, bb, c, dd);
                }
            }
        }

        public static Mesh BuildWhole(FruitDef d)
        {
            var b = new Builder(2);
            AddPatch(b, d, 0f, Mathf.PI, 0f, 2f * Mathf.PI, Rows, Cols, 0);
            AddDecoration(b, d);
            return b.ToMesh(d.Name);
        }

        /// <summary>
        /// Builds one half of the fruit: the part where the split-axis coordinate has the given sign,
        /// plus a flat flesh cap (submesh 1) whose UVs map into the flesh texture.
        /// </summary>
        public static Mesh BuildHalf(FruitDef d, bool positive)
        {
            var b = new Builder(2);
            bool axisY = Mathf.Abs(d.SplitAxis.y) > 0.5f;
            float sign = positive ? 1f : -1f;
            List<Vector3> ring = new List<Vector3>();
            if (axisY)
            {
                if (positive) AddPatch(b, d, 0f, Mathf.PI * 0.5f, 0f, 2f * Mathf.PI, Rows / 2, Cols, 0);
                else AddPatch(b, d, Mathf.PI * 0.5f, Mathf.PI, 0f, 2f * Mathf.PI, Rows / 2, Cols, 0);
                for (int k = 0; k < Cols; k++)
                {
                    float a = k * 2f * Mathf.PI / Cols;
                    ring.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
                }
            }
            else
            {
                if (positive) AddPatch(b, d, 0f, Mathf.PI, -Mathf.PI * 0.5f, Mathf.PI * 0.5f, Rows, Cols / 2, 0);
                else AddPatch(b, d, 0f, Mathf.PI, Mathf.PI * 0.5f, Mathf.PI * 1.5f, Rows, Cols / 2, 0);
                int k2 = Rows * 2;
                for (int k = 0; k < k2; k++)
                {
                    float a = k * Mathf.PI / Rows;
                    ring.Add(new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)));
                }
            }

            Vector3 axis = axisY ? Vector3.up : Vector3.right;
            Vector3 capOut = -axis * sign;
            Vector3 center = Shape(Vector3.zero, d);
            int ci = b.Add(center, capOut, new Vector2(0.5f, 0.5f));
            int first = b.Verts.Count;
            foreach (var p in ring)
            {
                Vector2 uv = axisY ? new Vector2(0.5f + 0.5f * p.x, 0.5f + 0.5f * p.z)
                                   : new Vector2(0.5f + 0.5f * p.z, 0.5f + 0.5f * p.y);
                b.Add(Shape(p, d), capOut, uv);
            }
            for (int k = 0; k < ring.Count; k++)
            {
                int a = first + k;
                int n = first + (k + 1) % ring.Count;
                b.Tri(1, ci, a, n);
            }
            return b.ToMesh(d.Name + (positive ? "_HalfA" : "_HalfB"));
        }

        static void AddDecoration(Builder b, FruitDef d)
        {
            Vector3 top = Shape(new Vector3(0f, 1f, 0f), d);
            switch (d.Decoration)
            {
                case Decoration.Leaf:
                    AddLeaf(b, top + new Vector3(0f, -0.02f, 0f), new Vector3(0.7f, 0.7f, -0.1f).normalized, 0.32f, 0.16f);
                    AddStem(b, top, 0.05f, 0.025f);
                    break;
                case Decoration.StemLeaf:
                    AddStem(b, top - new Vector3(0f, 0.05f, 0f), 0.2f, 0.03f);
                    AddLeaf(b, top + new Vector3(0f, 0.1f, 0f), new Vector3(0.8f, 0.45f, -0.2f).normalized, 0.3f, 0.15f);
                    break;
                case Decoration.Stem:
                    AddStem(b, top - new Vector3(0f, 0.04f, 0f), 0.12f, 0.035f);
                    break;
                case Decoration.Crown:
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i / 9f * Mathf.PI * 2f;
                        float tilt = i % 2 == 0 ? 0.55f : 0.3f;
                        var dir = new Vector3(Mathf.Cos(a) * tilt, 1f, Mathf.Sin(a) * tilt).normalized;
                        AddLeaf(b, top - new Vector3(0f, 0.05f, 0f), dir, i % 2 == 0 ? 0.42f : 0.55f, 0.13f);
                    }
                    break;
            }
        }

        static void AddLeaf(Builder b, Vector3 basePos, Vector3 dir, float length, float width)
        {
            Vector3 side = Vector3.Cross(dir, Vector3.forward);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side.Normalize();
            Vector3 normal = Vector3.Cross(dir, side).normalized;
            Vector3 mid = basePos + dir * length * 0.5f;
            Vector3 tip = basePos + dir * length;
            Vector3 l = mid - side * width * 0.5f + normal * 0.02f;
            Vector3 r = mid + side * width * 0.5f + normal * 0.02f;
            b.TwoSided(1, basePos, l, tip, normal);
            b.TwoSided(1, basePos, tip, r, normal);
        }

        static void AddStem(Builder b, Vector3 basePos, float height, float radius)
        {
            const int sides = 6;
            int start = b.Verts.Count;
            for (int i = 0; i <= 1; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float r = i == 0 ? radius : radius * 0.7f;
                    b.Add(basePos + dir * r + Vector3.up * (height * i) + new Vector3(height * 0.25f * i, 0f, 0f), dir, Vector2.zero);
                }
            }
            for (int s = 0; s < sides; s++)
            {
                int a = start + s, n = start + (s + 1) % sides;
                int a2 = a + sides, n2 = n + sides;
                b.Tri(1, a, a2, n);
                b.Tri(1, n, a2, n2);
            }
            int capC = b.Add(basePos + Vector3.up * height + new Vector3(height * 0.25f, 0f, 0f), Vector3.up, Vector2.zero);
            for (int s = 0; s < sides; s++)
            {
                int a = start + sides + s, n = start + sides + (s + 1) % sides;
                int a2 = b.Add(b.Verts[a], Vector3.up, Vector2.zero);
                int n2 = b.Add(b.Verts[n], Vector3.up, Vector2.zero);
                b.Tri(1, capC, a2, n2);
            }
        }

        /// <summary>
        /// Bomb: dark sphere (submesh 0), red spikes (submesh 1), fuse (submesh 2).
        /// The spiky silhouette makes it readable even at small sizes.
        /// </summary>
        public static Mesh BuildBomb(float radius, out Vector3 fuseTip)
        {
            var b = new Builder(3);
            var d = new FruitDef { Shape = FruitShape.Round, Scale = Vector3.one, Radius = radius };
            AddPatch(b, d, 0f, Mathf.PI, 0f, 2f * Mathf.PI, Rows, Cols, 0);

            // Spikes on a Fibonacci sphere, skipping the very top where the fuse sits.
            const int spikes = 14;
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int i = 0; i < spikes; i++)
            {
                float y = 1f - (i + 0.5f) / spikes * 2f;
                if (y > 0.8f) continue;
                float rr = Mathf.Sqrt(1f - y * y);
                float th = golden * i;
                var dir = new Vector3(Mathf.Cos(th) * rr, y, Mathf.Sin(th) * rr);
                AddCone(b, dir * radius * 0.92f, dir, radius * 0.38f, radius * 0.17f, 2);
            }

            // Fuse: short bent tube from the top.
            Vector3 p0 = new Vector3(0f, radius * 0.95f, 0f);
            Vector3 p1 = new Vector3(radius * 0.12f, radius * 1.35f, 0f);
            Vector3 p2 = new Vector3(radius * 0.38f, radius * 1.55f, 0f);
            AddTube(b, new[] { p0, p1, p2 }, radius * 0.08f, 1);
            fuseTip = p2;
            return b.ToMesh("Bomb");
        }

        static void AddCone(Builder b, Vector3 basePos, Vector3 dir, float length, float radius, int sub)
        {
            const int sides = 6;
            Vector3 side = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 side2 = Vector3.Cross(dir, side).normalized;
            Vector3 tip = basePos + dir * length;
            int start = b.Verts.Count;
            for (int s = 0; s < sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                Vector3 off = (side * Mathf.Cos(a) + side2 * Mathf.Sin(a)) * radius;
                b.Add(basePos + off, off.normalized + dir * 0.3f, Vector2.zero);
            }
            for (int s = 0; s < sides; s++)
            {
                int a = start + s, n = start + (s + 1) % sides;
                Vector3 mid = (b.Verts[a] + b.Verts[n]) * 0.5f - basePos;
                int t = b.Add(tip, mid.normalized + dir * 0.3f, Vector2.zero);
                b.Tri(sub, a, n, t);
            }
        }

        static void AddTube(Builder b, Vector3[] path, float radius, int sub)
        {
            const int sides = 6;
            int start = b.Verts.Count;
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 fwd = i < path.Length - 1 ? path[i + 1] - path[i] : path[i] - path[i - 1];
                fwd.Normalize();
                Vector3 side = Vector3.Cross(fwd, Vector3.forward).normalized;
                Vector3 side2 = Vector3.Cross(fwd, side).normalized;
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    Vector3 off = side * Mathf.Cos(a) + side2 * Mathf.Sin(a);
                    b.Add(path[i] + off * radius, off, Vector2.zero);
                }
            }
            for (int i = 0; i < path.Length - 1; i++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = start + i * sides + s;
                    int n = start + i * sides + (s + 1) % sides;
                    b.Tri(sub, a, a + sides, n);
                    b.Tri(sub, n, a + sides, n + sides);
                }
            }
        }

        /// <summary>Unit quad in the XY plane facing the camera (-Z), with white vertex colours.</summary>
        public static Mesh BuildQuad()
        {
            var mesh = new Mesh { name = "Quad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f),
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
