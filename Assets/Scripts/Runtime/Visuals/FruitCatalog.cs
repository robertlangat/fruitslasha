using UnityEngine;

namespace FruitSlasha
{
    public enum FruitKind
    {
        Orange,
        Lemon,
        Apple,
        Mango,
        Banana,
        Pineapple,
        Coconut,
        Watermelon,
        Kiwi,
    }

    public enum FruitShape { Round, Lemon, Apple, Mango, Banana, Coconut, Pineapple }
    public enum SkinPattern { Smooth, Dimpled, Striped, Diamond, Fibrous, Gradient, Speckled }
    public enum FleshPattern { Segments, Seeds, Core, Pit, Plain, Ring, SeedRing }
    public enum Decoration { None, Leaf, StemLeaf, Stem, Crown }

    /// <summary>Look and feel of one fruit. Meshes and textures are generated from these numbers at startup.</summary>
    public sealed class FruitDef
    {
        public FruitKind Kind;
        public string Name;
        public FruitShape Shape;
        public Vector3 Scale = Vector3.one;
        public float Radius = 0.5f;
        public float HitRadius = 0.5f;
        public float Bend;
        public Color Skin, Skin2, Flesh, Pith, Juice, Deco;
        public SkinPattern SkinPattern;
        public FleshPattern FleshPattern;
        public Decoration Decoration;
        /// <summary>Local axis the fruit is cut across (X = sideways, Y = across a long fruit).</summary>
        public Vector3 SplitAxis = Vector3.right;
        public float SlicePitch = 1f;
    }

    public static class FruitCatalog
    {
        public static readonly FruitDef[] Defs = Build();
        public static int Count => Defs.Length;

        public static FruitDef Get(FruitKind kind) => Defs[(int)kind];

        public static FruitKind Random() => (FruitKind)UnityEngine.Random.Range(0, Defs.Length);

        static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        static FruitDef[] Build()
        {
            return new[]
            {
                new FruitDef
                {
                    Kind = FruitKind.Orange, Name = "Orange", Shape = FruitShape.Round,
                    Scale = new Vector3(1f, 0.96f, 1f), Radius = 0.5f, HitRadius = 0.5f,
                    Skin = C(255, 140, 20), Skin2 = C(232, 110, 10), Flesh = C(255, 168, 40), Pith = C(255, 238, 196),
                    Juice = C(255, 150, 25), Deco = C(70, 160, 50),
                    SkinPattern = SkinPattern.Dimpled, FleshPattern = FleshPattern.Segments, Decoration = Decoration.Leaf,
                    SlicePitch = 1.0f,
                },
                new FruitDef
                {
                    Kind = FruitKind.Lemon, Name = "Lemon", Shape = FruitShape.Lemon,
                    Scale = new Vector3(1.2f, 0.85f, 0.85f), Radius = 0.42f, HitRadius = 0.48f,
                    Skin = C(255, 228, 40), Skin2 = C(240, 205, 25), Flesh = C(255, 240, 120), Pith = C(255, 250, 220),
                    Juice = C(255, 240, 90), Deco = C(90, 170, 60),
                    SkinPattern = SkinPattern.Dimpled, FleshPattern = FleshPattern.Segments, Decoration = Decoration.None,
                    SlicePitch = 1.15f,
                },
                new FruitDef
                {
                    Kind = FruitKind.Apple, Name = "Apple", Shape = FruitShape.Apple,
                    Scale = new Vector3(1f, 0.92f, 1f), Radius = 0.48f, HitRadius = 0.48f,
                    Skin = C(214, 28, 36), Skin2 = C(245, 110, 60), Flesh = C(255, 246, 210), Pith = C(255, 250, 225),
                    Juice = C(255, 240, 190), Deco = C(110, 70, 30),
                    SkinPattern = SkinPattern.Speckled, FleshPattern = FleshPattern.Core, Decoration = Decoration.StemLeaf,
                    SlicePitch = 1.05f,
                },
                new FruitDef
                {
                    Kind = FruitKind.Mango, Name = "Mango", Shape = FruitShape.Mango,
                    Scale = new Vector3(0.85f, 1.1f, 0.8f), Radius = 0.5f, HitRadius = 0.52f,
                    Skin = C(245, 120, 35), Skin2 = C(110, 185, 50), Flesh = C(255, 185, 25), Pith = C(255, 205, 80),
                    Juice = C(255, 180, 30), Deco = C(90, 70, 30),
                    SkinPattern = SkinPattern.Gradient, FleshPattern = FleshPattern.Pit, Decoration = Decoration.Stem,
                    SlicePitch = 0.95f,
                },
                new FruitDef
                {
                    Kind = FruitKind.Banana, Name = "Banana", Shape = FruitShape.Banana,
                    Scale = new Vector3(0.3f, 1f, 0.3f), Radius = 0.7f, HitRadius = 0.56f, Bend = 0.34f,
                    Skin = C(255, 222, 50), Skin2 = C(120, 85, 30), Flesh = C(255, 248, 215), Pith = C(255, 235, 120),
                    Juice = C(255, 245, 200), Deco = C(95, 80, 35),
                    SkinPattern = SkinPattern.Speckled, FleshPattern = FleshPattern.Plain, Decoration = Decoration.Stem,
                    SplitAxis = Vector3.up, SlicePitch = 1.1f,
                },
                new FruitDef
                {
                    Kind = FruitKind.Pineapple, Name = "Pineapple", Shape = FruitShape.Pineapple,
                    Scale = new Vector3(0.82f, 1.12f, 0.82f), Radius = 0.55f, HitRadius = 0.58f,
                    Skin = C(222, 156, 40), Skin2 = C(110, 72, 20), Flesh = C(255, 225, 80), Pith = C(240, 190, 60),
                    Juice = C(255, 228, 80), Deco = C(60, 150, 55),
                    SkinPattern = SkinPattern.Diamond, FleshPattern = FleshPattern.Ring, Decoration = Decoration.Crown,
                    SplitAxis = Vector3.up, SlicePitch = 0.85f,
                },
                new FruitDef
                {
                    Kind = FruitKind.Coconut, Name = "Coconut", Shape = FruitShape.Coconut,
                    Scale = new Vector3(1f, 1.02f, 1f), Radius = 0.5f, HitRadius = 0.5f,
                    Skin = C(110, 68, 34), Skin2 = C(70, 42, 20), Flesh = C(250, 248, 240), Pith = C(120, 78, 40),
                    Juice = C(240, 240, 235), Deco = C(70, 42, 20),
                    SkinPattern = SkinPattern.Fibrous, FleshPattern = FleshPattern.Ring, Decoration = Decoration.None,
                    SlicePitch = 0.75f,
                },
                new FruitDef
                {
                    Kind = FruitKind.Watermelon, Name = "Watermelon", Shape = FruitShape.Round,
                    Scale = new Vector3(1.2f, 0.95f, 0.95f), Radius = 0.68f, HitRadius = 0.72f,
                    Skin = C(30, 110, 40), Skin2 = C(120, 195, 80), Flesh = C(240, 52, 66), Pith = C(235, 248, 205),
                    Juice = C(240, 50, 70), Deco = C(30, 110, 40),
                    SkinPattern = SkinPattern.Striped, FleshPattern = FleshPattern.Seeds, Decoration = Decoration.None,
                    SlicePitch = 0.7f,
                },
                new FruitDef
                {
                    Kind = FruitKind.Kiwi, Name = "Kiwi", Shape = FruitShape.Round,
                    Scale = new Vector3(1.1f, 0.9f, 0.9f), Radius = 0.42f, HitRadius = 0.46f,
                    Skin = C(130, 92, 52), Skin2 = C(100, 70, 38), Flesh = C(140, 205, 50), Pith = C(240, 248, 210),
                    Juice = C(150, 215, 60), Deco = C(100, 70, 38),
                    SkinPattern = SkinPattern.Fibrous, FleshPattern = FleshPattern.SeedRing, Decoration = Decoration.None,
                    SlicePitch = 1.2f,
                },
            };
        }
    }
}
