using UnityEngine;

namespace FruitSlasha
{
    public sealed class FruitVisual
    {
        public FruitDef Def;
        public Mesh Whole;
        public Mesh HalfA;
        public Mesh HalfB;
        public Material[] WholeMaterials;
        public Material[] HalfMaterials;
    }

    /// <summary>Loads sprites and builds all meshes and materials once at startup.</summary>
    public sealed class VisualLibrary
    {
        public FruitVisual[] Fruits;
        public Mesh BombMesh;
        public Material[] BombMaterials;
        public Vector3 BombFuseTip;
        public float BombRadius = 0.42f;

        public Material SpriteMaterial;
        public Sprite Dot, Splat, RingSprite, Circle, White, Round, Logo, MenuBackground, GameBackground;

        public static Shader LitShader()
        {
            return Shader.Find("Legacy Shaders/Specular")
                   ?? Shader.Find("Standard")
                   ?? Shader.Find("Unlit/Texture");
        }

        public static Shader SpriteShader() => Shader.Find("Sprites/Default");

        static Material Lit(Color color, Texture tex, float spec, float shininess)
        {
            var m = new Material(LitShader()) { color = color };
            if (tex != null) m.mainTexture = tex;
            if (m.HasProperty("_SpecColor")) m.SetColor("_SpecColor", new Color(spec, spec, spec, 1f));
            if (m.HasProperty("_Shininess")) m.SetFloat("_Shininess", shininess);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.55f);
            m.enableInstancing = true;
            return m;
        }

        public static Sprite LoadSprite(string path, float ppu = 100f, Vector4 border = default)
        {
            var tex = Resources.Load<Texture2D>(path);
            if (tex == null)
            {
                Debug.LogWarning($"[FruitSlasha] Missing texture Resources/{path}");
                tex = ProceduralTextures.Solid(Color.white);
            }
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu, 0,
                SpriteMeshType.FullRect, border);
        }

        public static VisualLibrary Build()
        {
            var lib = new VisualLibrary();
            lib.SpriteMaterial = new Material(SpriteShader());
            lib.Dot = LoadSprite("Art/fx_dot");
            lib.Splat = LoadSprite("Art/fx_splat");
            lib.Round = LoadSprite("Art/ui_round", 100f, new Vector4(48, 48, 48, 48));
            lib.Logo = LoadSprite("Art/logo");
            lib.MenuBackground = LoadSprite("Art/bg_menu");
            lib.GameBackground = LoadSprite("Art/bg_game");
            var ringTex = ProceduralTextures.Ring();
            lib.RingSprite = Sprite.Create(ringTex, new Rect(0, 0, ringTex.width, ringTex.height), new Vector2(0.5f, 0.5f), 128f);
            var circle = ProceduralTextures.Circle();
            lib.Circle = Sprite.Create(circle, new Rect(0, 0, circle.width, circle.height), new Vector2(0.5f, 0.5f), 96f);
            var white = ProceduralTextures.Solid(Color.white);
            lib.White = Sprite.Create(white, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

            lib.Fruits = new FruitVisual[FruitCatalog.Count];
            for (int i = 0; i < FruitCatalog.Count; i++)
            {
                var d = FruitCatalog.Defs[i];
                var skin = ProceduralTextures.Skin(d);
                var flesh = ProceduralTextures.Flesh(d);
                var skinMat = Lit(Color.white, skin, 0.45f, 0.18f);
                var decoMat = Lit(d.Deco, null, 0.2f, 0.3f);
                var fleshMat = Lit(Color.white, flesh, 0.25f, 0.5f);
                var whole = ProceduralMeshes.BuildWhole(d);
                lib.Fruits[i] = new FruitVisual
                {
                    Def = d,
                    Whole = whole,
                    HalfA = ProceduralMeshes.BuildHalf(d, true),
                    HalfB = ProceduralMeshes.BuildHalf(d, false),
                    WholeMaterials = whole.subMeshCount > 1 ? new[] { skinMat, decoMat } : new[] { skinMat },
                    HalfMaterials = new[] { skinMat, fleshMat },
                };
            }

            lib.BombMesh = ProceduralMeshes.BuildBomb(lib.BombRadius, out lib.BombFuseTip);
            lib.BombMaterials = new[]
            {
                Lit(new Color(0.13f, 0.12f, 0.16f), null, 0.8f, 0.08f),
                Lit(new Color(0.9f, 0.12f, 0.12f), null, 0.5f, 0.2f),
                Lit(new Color(0.85f, 0.75f, 0.55f), null, 0.1f, 0.5f),
            };
            return lib;
        }

        public FruitVisual Get(FruitKind kind) => Fruits[(int)kind];
    }
}
