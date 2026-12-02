using UnityEngine;

namespace FruitSlasha
{
    /// <summary>Generates fruit skin and flesh textures at startup (no image files needed).</summary>
    public static class ProceduralTextures
    {
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 982451653;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xFFFF) / 65535f;
            }
        }

        static float ValueNoise(float x, float y, int seed, int wrapX)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = ((x0 % wrapX) + wrapX) % wrapX, xb = ((x0 + 1) % wrapX + wrapX) % wrapX;
            float a = Hash(xa, y0, seed), b = Hash(xb, y0, seed);
            float c = Hash(xa, y0 + 1, seed), d = Hash(xb, y0 + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static Texture2D NewTex(int w, int h, string name, TextureWrapMode wrapU)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapModeU = wrapU,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 1,
            };
            return t;
        }

        /// <summary>Skin texture in sphere UV space (u = around, v = bottom→top).</summary>
        public static Texture2D Skin(FruitDef d)
        {
            const int w = 128, h = 64;
            var tex = NewTex(w, h, d.Name + "_Skin", TextureWrapMode.Repeat);
            var px = new Color[w * h];
            int seed = (int)d.Kind * 31 + 7;
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    Color c = d.Skin;
                    switch (d.SkinPattern)
                    {
                        case SkinPattern.Dimpled:
                        {
                            float n = ValueNoise(x * 0.5f, y * 0.5f, seed, w / 2);
                            float fine = Hash(x, y, seed);
                            c = Color.Lerp(d.Skin, d.Skin2, n * 0.7f + fine * 0.25f);
                            break;
                        }
                        case SkinPattern.Striped:
                        {
                            float wobble = Mathf.Sin(v * Mathf.PI * 4f + u * 6f) * 0.035f + (ValueNoise(x * 0.25f, y * 0.25f, seed, w / 4) - 0.5f) * 0.05f;
                            float s = Mathf.Repeat((u + wobble) * 9f, 1f);
                            float stripe = Mathf.SmoothStep(0f, 1f, Mathf.Abs(s - 0.5f) * 2.4f);
                            c = Color.Lerp(d.Skin2, d.Skin, stripe);
                            c = Color.Lerp(c, d.Skin2 * 0.85f, Hash(x, y, seed) * 0.12f);
                            break;
                        }
                        case SkinPattern.Diamond:
                        {
                            float a = Mathf.Repeat(u * 12f + v * 7f, 1f);
                            float b = Mathf.Repeat(u * 12f - v * 7f, 1f);
                            float edge = Mathf.Min(Mathf.Min(a, 1f - a), Mathf.Min(b, 1f - b));
                            float centre = 1f - Mathf.Clamp01(edge * 4.5f);
                            c = edge < 0.07f ? d.Skin2 : Color.Lerp(d.Skin * 1.12f, d.Skin * 0.85f, centre);
                            if (edge > 0.2f) c = Color.Lerp(c, new Color(0.45f, 0.62f, 0.2f), 0.25f);
                            break;
                        }
                        case SkinPattern.Fibrous:
                        {
                            float n = ValueNoise(x * 1.5f, y * 0.2f, seed, Mathf.CeilToInt(w * 1.5f));
                            float fine = Hash(x, y, seed);
                            c = Color.Lerp(d.Skin, d.Skin2, n * 0.8f + fine * 0.3f);
                            break;
                        }
                        case SkinPattern.Gradient:
                        {
                            float g = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v * 1.3f - 0.15f + 0.15f * Mathf.Sin(u * Mathf.PI * 2f)));
                            c = Color.Lerp(d.Skin2, d.Skin, g);
                            if (Hash(x, y, seed) > 0.985f) c = Color.Lerp(c, Color.white, 0.4f);
                            break;
                        }
                        case SkinPattern.Speckled:
                        {
                            float n = ValueNoise(x * 0.3f, y * 0.3f, seed, Mathf.CeilToInt(w * 0.3f));
                            c = Color.Lerp(d.Skin, d.Skin * 0.9f, n);
                            float spot = Hash(x / 2, y / 2, seed + 3);
                            if (spot > 0.965f) c = Color.Lerp(c, d.Skin2, 0.75f);
                            break;
                        }
                        default:
                            c = Color.Lerp(d.Skin * 0.9f, d.Skin, v);
                            break;
                    }
                    // Slightly darker near the poles for depth.
                    float pole = Mathf.Abs(v - 0.5f) * 2f;
                    c = Color.Lerp(c, c * 0.82f, Mathf.Pow(pole, 6f));
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>Flesh texture for the cut face; centre is (0.5, 0.5), rim at radius 0.5.</summary>
        public static Texture2D Flesh(FruitDef d)
        {
            const int s = 128;
            var tex = NewTex(s, s, d.Name + "_Flesh", TextureWrapMode.Clamp);
            tex.wrapModeU = TextureWrapMode.Clamp;
            var px = new Color[s * s];
            int seed = (int)d.Kind * 17 + 3;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float fx = (x + 0.5f) / s - 0.5f, fy = (y + 0.5f) / s - 0.5f;
                    float r = Mathf.Sqrt(fx * fx + fy * fy) * 2f; // 0 centre .. 1 rim
                    float ang = Mathf.Atan2(fy, fx);
                    Color c;
                    float skinW = d.Kind == FruitKind.Coconut ? 0.14f : d.Kind == FruitKind.Watermelon ? 0.08f : 0.06f;
                    float pithW = d.Kind == FruitKind.Coconut ? 0.06f : d.Kind == FruitKind.Watermelon ? 0.16f : 0.08f;
                    if (r > 1f - skinW) c = d.Skin;
                    else if (r > 1f - skinW - pithW) c = d.Pith;
                    else
                    {
                        c = d.Flesh;
                        float inner = r / (1f - skinW - pithW);
                        switch (d.FleshPattern)
                        {
                            case FleshPattern.Segments:
                            {
                                float seg = Mathf.Repeat(ang / (Mathf.PI * 2f) * 10f, 1f);
                                float line = Mathf.Min(seg, 1f - seg);
                                if (line < 0.06f && inner > 0.12f) c = d.Pith;
                                if (inner < 0.12f) c = d.Pith;
                                c = Color.Lerp(c, c * 1.1f, Hash(x, y, seed) * 0.3f);
                                break;
                            }
                            case FleshPattern.Seeds:
                            {
                                c = Color.Lerp(d.Flesh, d.Flesh * 0.88f, inner * 0.4f);
                                int cell = Mathf.FloorToInt((ang + Mathf.PI) / (Mathf.PI * 2f) * 12f);
                                float seedAng = (cell + 0.5f) / 12f * Mathf.PI * 2f - Mathf.PI;
                                float seedR = 0.55f + 0.12f * (Hash(cell, 1, seed) - 0.5f);
                                Vector2 sp = new Vector2(Mathf.Cos(seedAng), Mathf.Sin(seedAng)) * seedR * 0.5f * (1f - skinW - pithW);
                                Vector2 dp = new Vector2(fx, fy) - sp;
                                if (dp.sqrMagnitude < 0.00045f) c = new Color(0.12f, 0.08f, 0.06f);
                                break;
                            }
                            case FleshPattern.SeedRing:
                            {
                                if (inner < 0.28f) c = d.Pith;
                                else if (inner < 0.42f && Hash(x / 2, y / 2, seed) > 0.55f) c = new Color(0.1f, 0.08f, 0.05f);
                                else c = Color.Lerp(d.Flesh * 1.1f, d.Flesh * 0.9f, inner);
                                break;
                            }
                            case FleshPattern.Core:
                            {
                                float star = 0.22f + 0.06f * Mathf.Cos(ang * 5f);
                                if (inner < star) c = Color.Lerp(d.Flesh, new Color(0.9f, 0.85f, 0.6f), 0.6f);
                                Vector2 seedPos = new Vector2(Mathf.Cos(Mathf.Round(ang / (Mathf.PI * 0.4f)) * Mathf.PI * 0.4f), Mathf.Sin(Mathf.Round(ang / (Mathf.PI * 0.4f)) * Mathf.PI * 0.4f)) * 0.06f;
                                if ((new Vector2(fx, fy) - seedPos).sqrMagnitude < 0.0006f && inner < 0.3f) c = new Color(0.3f, 0.18f, 0.08f);
                                break;
                            }
                            case FleshPattern.Pit:
                            {
                                float e = (fx * fx) / 0.03f + (fy * fy) / 0.08f;
                                if (e < 1f) c = new Color(0.95f, 0.85f, 0.55f);
                                else c = Color.Lerp(d.Flesh * 1.05f, d.Flesh * 0.92f, inner);
                                break;
                            }
                            case FleshPattern.Ring:
                            {
                                if (d.Kind == FruitKind.Coconut)
                                    c = inner < 0.65f ? new Color(0.93f, 0.95f, 0.96f) : d.Flesh;
                                else
                                    c = inner < 0.25f ? d.Pith : Color.Lerp(d.Flesh, d.Flesh * 0.9f, Mathf.Repeat(ang * 3f, 1f) * 0.3f);
                                break;
                            }
                            default:
                                c = Color.Lerp(d.Flesh, d.Flesh * 0.93f, inner);
                                if (inner < 0.2f && Hash(x / 2, y / 2, seed) > 0.8f) c = new Color(0.55f, 0.45f, 0.3f);
                                break;
                        }
                    }
                    c.a = 1f;
                    px[y * s + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>Soft white ring used for the bomb warning halo.</summary>
        public static Texture2D Ring()
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "Ring", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float fx = (x + 0.5f) / s - 0.5f, fy = (y + 0.5f) / s - 0.5f;
                    float r = Mathf.Sqrt(fx * fx + fy * fy) * 2f;
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.8f) / 0.1f, 2f));
                    float glow = Mathf.Clamp01(1f - r) * 0.35f;
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(ring + glow));
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>Crisp anti-aliased white disc (UI life markers).</summary>
        public static Texture2D Circle()
        {
            const int s = 96;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { name = "Circle", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float fx = x + 0.5f - s * 0.5f, fy = y + 0.5f - s * 0.5f;
                    float d = Mathf.Sqrt(fx * fx + fy * fy);
                    px[y * s + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(s * 0.5f - 1f - d));
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }

        public static Texture2D Solid(Color c)
        {
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "Solid" };
            var px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = c;
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
