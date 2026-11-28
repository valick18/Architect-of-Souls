using UnityEngine;
using VillageLife.Economy;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 27: new trees (birch, oak, spruce, willow, maple, palm, linden), wild plants people gather (porcini,
    /// chanterelles, honey fungus, hazel with nuts, medicinal herbs, wild apple, raspberry, blueberry, wild strawberry,
    /// wild garlic), the inedible fly agaric for the forest floor, garden fruit trees (apple, pear, cherry, plum,
    /// walnut) and the garden itself (a wattle fence, beds, a bench and a watering can).
    /// </summary>
    public static partial class AssetLibrary
    {
        static readonly Color BirchBark = new Color(0.92f, 0.9f, 0.84f), BirchMark = new Color(0.16f, 0.15f, 0.14f);
        static readonly Color BirchLeafA = new Color(0.55f, 0.75f, 0.3f), BirchLeafB = new Color(0.46f, 0.68f, 0.26f);
        static readonly Color OakLeafA = new Color(0.25f, 0.46f, 0.18f), OakLeafB = new Color(0.2f, 0.38f, 0.15f);
        static readonly Color WillowA = new Color(0.58f, 0.72f, 0.34f), WillowB = new Color(0.5f, 0.64f, 0.3f);
        // Stage 74 (report 163545): harmonious maple autumn/crimson foliage pairs (never red+green checkerboard!)
        static readonly Color[] MapleA = { new Color(0.86f, 0.34f, 0.12f), new Color(0.92f, 0.64f, 0.16f), new Color(0.76f, 0.18f, 0.14f), new Color(0.82f, 0.46f, 0.14f) };
        static readonly Color[] MapleB = { new Color(0.72f, 0.24f, 0.10f), new Color(0.80f, 0.50f, 0.12f), new Color(0.60f, 0.13f, 0.11f), new Color(0.68f, 0.34f, 0.11f) };
        static readonly Color LindenA = new Color(0.4f, 0.62f, 0.25f), LindenB = new Color(0.34f, 0.55f, 0.22f);
        static readonly Color PalmLeaf = new Color(0.3f, 0.6f, 0.25f), PalmBark = new Color(0.55f, 0.42f, 0.28f);

        // ---------------------------------------------------------------- trees (trunk + crown, like TreeTrunk / TreeCrown)

        public static float FloraTreeHeight(int flora, int v)
        {
            switch ((FloraKind)flora)
            {
                case FloraKind.Birch: return 3.4f + v * 0.25f;
                case FloraKind.Oak: return 2.4f + v * 0.2f;
                case FloraKind.Spruce: return 1.4f;
                case FloraKind.Willow: return 2.2f + v * 0.15f;
                case FloraKind.Palm: return 3.6f + v * 0.3f;
                case FloraKind.Linden: return 2.9f + v * 0.2f;
            }
            return 2.8f + v * 0.2f;
        }

        public static AssetMesh FloraTrunk(int flora, int v) => Cached("ftrunk" + flora + "_" + v, () =>
        {
            var b = new MeshBuilder();
            var rng = new System.Random(500 + flora * 17 + v);
            float h = FloraTreeHeight(flora, v);
            switch ((FloraKind)flora)
            {
                case FloraKind.Birch:
                {
                    int bark = b.Col(BirchBark), mark = b.Col(BirchMark);
                    b.Cylinder(Vector3.zero, 0.2f, 0.11f, h, 7, bark, bark, 0.05f, rng, bark);
                    for (int i = 0; i < 7; i++)
                    {
                        float y = 0.3f + i * h / 8f, a = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float r = Mathf.Lerp(0.2f, 0.11f, y / h) + 0.005f;
                        b.Box(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), new Vector3(0.09f, 0.035f, 0.09f), mark);
                    }
                    b.Beam(new Vector3(0f, h * 0.7f, 0f), new Vector3(0.6f, h * 0.95f, 0.1f), 0.05f, 4, bark);
                    break;
                }
                case FloraKind.Oak:
                {
                    int bark = b.Col(BarkDark), dark = b.Col(new Color(0.25f, 0.17f, 0.11f));
                    b.Cylinder(Vector3.zero, 0.5f, 0.32f, h, 8, bark, dark, 0.15f, rng, dark);
                    b.Cylinder(new Vector3(0f, -0.05f, 0f), 0.7f, 0.45f, 0.4f, 8, dark, dark, 0.12f, rng);
                    b.Beam(new Vector3(0f, h * 0.7f, 0f), new Vector3(1.3f, h * 1.05f, 0.4f), 0.16f, 5, bark);
                    b.Beam(new Vector3(0f, h * 0.65f, 0f), new Vector3(-1.2f, h * 1.0f, -0.5f), 0.15f, 5, bark);
                    b.Beam(new Vector3(0f, h * 0.8f, 0f), new Vector3(0.2f, h * 1.1f, -1.1f), 0.13f, 5, bark);
                    break;
                }
                case FloraKind.Spruce:
                {
                    int bark = b.Col(BarkDark);
                    b.Cylinder(Vector3.zero, 0.26f, 0.12f, 2.2f, 6, bark, bark, 0.1f, rng);
                    break;
                }
                case FloraKind.Palm:
                {
                    int bark = b.Col(PalmBark), ring = b.Col(new Color(0.45f, 0.33f, 0.2f));
                    Vector3 p = Vector3.zero;
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 q = p + new Vector3(0.09f + i * 0.02f, h / 6f, 0f);
                        b.Capsule(p, q, 0.2f - i * 0.015f, 0.18f - i * 0.015f, 7, 1, i % 2 == 0 ? bark : ring);
                        p = q;
                    }
                    break;
                }
                default:   // willow, maple, linden: an ordinary trunk with a few boughs
                {
                    int bark = b.Col(flora == (int)FloraKind.Willow ? new Color(0.45f, 0.36f, 0.25f) : Bark), dark = b.Col(BarkDark);
                    b.Cylinder(Vector3.zero, 0.34f, 0.2f, h, 7, bark, dark, 0.12f, rng, dark);
                    b.Beam(new Vector3(0f, h * 0.6f, 0f), new Vector3(0.9f, h * 0.95f, 0.3f), 0.1f, 5, bark);
                    b.Beam(new Vector3(0f, h * 0.55f, 0f), new Vector3(-0.8f, h * 0.9f, -0.4f), 0.09f, 5, bark);
                    break;
                }
            }
            return b.Build("FloraTrunk" + flora + "_" + v);
        });

        public static AssetMesh FloraCrown(int flora, int v, bool snowy) => Cached("fcrown" + flora + "_" + v + snowy, () =>
        {
            var b = new MeshBuilder();
            var rng = new System.Random(600 + flora * 23 + v);
            float h = FloraTreeHeight(flora, v);
            switch ((FloraKind)flora)
            {
                case FloraKind.Birch:
                {
                    int a = b.Col(BirchLeafA), c = b.Col(BirchLeafB);
                    b.Blob(new Vector3(0f, h + 0.3f, 0f), new Vector3(1.05f, 1.5f, 1.05f), 1, 0.25f, 31 + v, a, c, 0.4f, -0.5f);
                    b.Blob(new Vector3(0.45f, h - 0.5f, 0.2f), new Vector3(0.75f, 0.9f, 0.75f), 1, 0.22f, 37 + v, c, a, 0.35f, -0.5f);
                    b.Blob(new Vector3(-0.4f, h + 1.3f, -0.1f), new Vector3(0.6f, 0.8f, 0.6f), 1, 0.2f, 43 + v, a, c, 0.3f);
                    break;
                }
                case FloraKind.Oak:
                {
                    int a = b.Col(OakLeafA), c = b.Col(OakLeafB);
                    b.Blob(new Vector3(0f, h + 0.9f, 0f), new Vector3(2.3f, 1.5f, 2.3f), 1, 0.25f, 51 + v, a, c, 0.4f, -0.6f);
                    b.Blob(new Vector3(1.4f, h + 0.5f, 0.5f), new Vector3(1.3f, 1.0f, 1.3f), 1, 0.22f, 57 + v, c, a, 0.35f, -0.55f);
                    b.Blob(new Vector3(-1.3f, h + 0.55f, -0.6f), new Vector3(1.35f, 1.0f, 1.35f), 1, 0.22f, 63 + v, a, c, 0.35f, -0.55f);
                    b.Blob(new Vector3(0.2f, h + 0.5f, -1.4f), new Vector3(1.2f, 0.95f, 1.2f), 1, 0.22f, 69 + v, c, a, 0.35f, -0.55f);
                    break;
                }
                case FloraKind.Spruce:
                {
                    int a = b.Col(new Color(0.1f, 0.3f, 0.2f)), c = b.Col(new Color(0.08f, 0.25f, 0.17f)), s = b.Col(Snow);
                    int tiers = 5;
                    float y = 0.6f;
                    for (int i = 0; i < tiers; i++)
                    {
                        float r = 1.25f - i * 0.21f, hgt = 1.25f - i * 0.08f;
                        bool top = i == tiers - 1;
                        b.Cylinder(new Vector3(0f, y, 0f), r, 0f, hgt, 9, (i & 1) == 0 ? a : c, a, 0.12f, rng, snowy && top ? s : -1);
                        if (snowy && !top) b.Cylinder(new Vector3(0f, y + hgt * 0.6f, 0f), r * 0.4f, 0f, hgt * 0.4f, 9, s, s, 0.08f, rng);
                        y += hgt * 0.58f;
                    }
                    break;
                }
                case FloraKind.Willow:
                {
                    int a = b.Col(WillowA), c = b.Col(WillowB);
                    b.Blob(new Vector3(0f, h + 0.7f, 0f), new Vector3(1.9f, 1.1f, 1.9f), 1, 0.2f, 71 + v, a, c, 0.4f, -0.4f);
                    for (int i = 0; i < 16; i++)
                    {
                        float ang = i * Mathf.PI * 2f / 16f + (float)rng.NextDouble() * 0.2f, r = 1.5f + (float)rng.NextDouble() * 0.4f;
                        Vector3 top = new Vector3(Mathf.Cos(ang) * r, h + 0.6f, Mathf.Sin(ang) * r);
                        b.Beam(top, top + new Vector3(Mathf.Cos(ang) * 0.25f, -1.6f - (float)rng.NextDouble() * 0.8f, Mathf.Sin(ang) * 0.25f), 0.11f, 4, i % 2 == 0 ? a : c);
                    }
                    break;
                }
                case FloraKind.Palm:
                {
                    int a = b.Col(PalmLeaf), c = b.Col(new Color(0.24f, 0.5f, 0.2f)), nut = b.Col(new Color(0.42f, 0.3f, 0.16f));
                    Vector3 top = new Vector3(0.09f * 6f + 0.3f, h, 0f);
                    for (int i = 0; i < 7; i++)
                    {
                        float ang = i * Mathf.PI * 2f / 7f;
                        Vector3 d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        Vector3 mid = top + d * 1.0f + Vector3.up * 0.25f, end = top + d * 2.0f - Vector3.up * 0.55f;
                        b.Beam(top, mid, 0.16f, 4, i % 2 == 0 ? a : c);
                        b.Beam(mid, end, 0.12f, 4, i % 2 == 0 ? c : a);
                    }
                    for (int i = 0; i < 3; i++) b.Ellipsoid(top + new Vector3(Mathf.Cos(i * 2.1f) * 0.18f, -0.2f, Mathf.Sin(i * 2.1f) * 0.18f), Vector3.one * 0.14f, 3, 6, nut);
                    break;
                }
                case FloraKind.Maple:
                {
                    int idx = Mathf.Abs(v) % MapleA.Length;
                    int a = b.Col(MapleA[idx]), c = b.Col(MapleB[idx]);
                    // Rich multi-tiered organic maple crown (5 layered clusters, smooth autumn palette)
                    b.Blob(new Vector3(0f, h + 0.85f, 0f), new Vector3(1.65f, 1.35f, 1.65f), 1, 0.22f, 81 + v, a, c, 0.38f, -0.52f);
                    b.Blob(new Vector3(1.05f, h + 0.25f, 0.35f), new Vector3(1.12f, 0.92f, 1.08f), 1, 0.20f, 87 + v, c, a, 0.32f, -0.48f);
                    b.Blob(new Vector3(-0.98f, h + 0.32f, -0.42f), new Vector3(1.15f, 0.95f, 1.12f), 1, 0.20f, 93 + v, a, c, 0.32f, -0.48f);
                    b.Blob(new Vector3(-0.35f, h + 0.22f, 0.98f), new Vector3(1.02f, 0.85f, 1.02f), 1, 0.18f, 99 + v, c, a, 0.30f, -0.45f);
                    b.Blob(new Vector3(0.28f, h + 1.55f, -0.22f), new Vector3(0.95f, 0.78f, 0.95f), 1, 0.18f, 105 + v, a, c, 0.28f, -0.42f);
                    break;
                }
                default:   // linden: a tall rounded crown
                {
                    int a = b.Col(LindenA), c = b.Col(LindenB), bloom = b.Col(new Color(0.95f, 0.92f, 0.55f));
                    b.Blob(new Vector3(0f, h + 1.0f, 0f), new Vector3(1.6f, 2.0f, 1.6f), 1, 0.22f, 97 + v, a, c, 0.35f, -0.6f);
                    b.Blob(new Vector3(0.8f, h + 0.3f, 0.4f), new Vector3(0.9f, 0.8f, 0.9f), 1, 0.2f, 101 + v, c, a, 0.3f, -0.5f);
                    for (int i = 0; i < 10; i++)
                    {
                        Vector3 d = Random3(rng);
                        b.Octa(new Vector3(0f, h + 1.0f, 0f) + Vector3.Scale(d, new Vector3(1.55f, 1.9f, 1.55f)), 0.08f, bloom);
                    }
                    break;
                }
            }
            return b.Build("FloraCrown" + flora + "_" + v);
        });

        static Vector3 Random3(System.Random rng)
        {
            float a = (float)rng.NextDouble() * Mathf.PI * 2f, el = ((float)rng.NextDouble() - 0.3f) * 1.4f;
            return new Vector3(Mathf.Cos(a) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(a) * Mathf.Cos(el));
        }

        // ---------------------------------------------------------------- wild plants: the base (always seen) and the harvest (hidden when picked)

        public static AssetMesh FloraPlantBase(int flora, int v) => Cached("fbase" + flora + "_" + v, () =>
        {
            var b = new MeshBuilder();
            var rng = new System.Random(700 + flora * 29 + v);
            int leaf = b.Col(BushA), leafB = b.Col(BushB), moss = b.Col(Moss);
            switch ((FloraKind)flora)
            {
                case FloraKind.Porcini:
                case FloraKind.Chanterelle:
                case FloraKind.Honeyagaric:
                    b.Blob(new Vector3(0f, 0.02f, 0f), new Vector3(0.7f, 0.08f, 0.6f), 0, 0.3f, 7 + v, moss, leafB, 0.3f, -0.2f);
                    for (int i = 0; i < 3; i++) b.Beam(new Vector3(-0.5f + i * 0.4f, 0.05f, -0.3f), new Vector3(-0.45f + i * 0.42f, 0.28f, -0.35f), 0.03f, 3, leaf);
                    break;
                case FloraKind.Hazel:
                    b.Blob(new Vector3(0f, 0.6f, 0f), new Vector3(0.85f, 0.75f, 0.85f), 1, 0.25f, 111 + v, leaf, leafB, 0.4f, -0.6f);
                    b.Blob(new Vector3(0.55f, 0.45f, 0.25f), new Vector3(0.5f, 0.5f, 0.5f), 1, 0.2f, 117 + v, leafB, leaf, 0.3f, -0.6f);
                    for (int i = 0; i < 4; i++) b.Beam(new Vector3(-0.2f + i * 0.13f, 0f, 0f), new Vector3(-0.3f + i * 0.2f, 0.8f, 0.05f), 0.04f, 4, b.Col(Bark));
                    break;
                case FloraKind.WildBanana:
                {
                    int bark = b.Col(new Color(0.46f, 0.34f, 0.22f)), frond = b.Col(new Color(0.26f, 0.58f, 0.20f)), frondB = b.Col(new Color(0.32f, 0.64f, 0.24f));
                    b.Cylinder(Vector3.zero, 0.16f, 0.11f, 2.35f, 7, bark, bark, 0.08f, rng);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f + v * 0.4f;
                        Vector3 tip = new Vector3(Mathf.Cos(a) * 1.45f, 2.15f, Mathf.Sin(a) * 1.45f);
                        b.Beam(new Vector3(0f, 2.35f, 0f), tip, 0.14f, 4, (i & 1) == 0 ? frond : frondB);
                    }
                    break;
                }
                case FloraKind.WildApple:
                case FloraKind.WildPear:
                case FloraKind.WildCherry:
                case FloraKind.WildSweetCherry:
                case FloraKind.WildApricot:
                case FloraKind.WildWalnut:
                {
                    int bark = b.Col(Bark), a = b.Col(new Color(0.36f, 0.59f, 0.25f)), c = b.Col(new Color(0.28f, 0.49f, 0.20f));
                    float hT = flora == (int)FloraKind.WildWalnut ? 1.85f : 1.55f;
                    b.Cylinder(Vector3.zero, 0.18f, 0.12f, hT, 6, bark, bark, 0.1f, rng);
                    b.Beam(new Vector3(0f, hT * 0.72f, 0f), new Vector3(0.6f, hT + 0.1f, 0.1f), 0.06f, 4, bark);
                    b.Blob(new Vector3(0f, hT + 0.55f, 0f), new Vector3(1.25f, 0.95f, 1.25f), 1, 0.22f, 121 + v + flora, a, c, 0.35f, -0.5f);
                    break;
                }
                case FloraKind.Herbs:
                {
                    int stem = b.Col(new Color(0.4f, 0.6f, 0.28f));
                    for (int i = 0; i < 12; i++)
                    {
                        float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = (float)rng.NextDouble() * 0.45f;
                        Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        b.Beam(p, p + new Vector3(0.03f, 0.35f + (float)rng.NextDouble() * 0.2f, 0f), 0.02f, 3, stem);
                    }
                    break;
                }
                case FloraKind.WildGarlic:
                    for (int i = 0; i < 10; i++)
                    {
                        float a = i * 0.63f, r = 0.12f + (i % 3) * 0.14f;
                        Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        b.SetTRS(p, Quaternion.Euler(30f, a * Mathf.Rad2Deg, 0f), Vector3.one);
                        b.Ellipsoid(new Vector3(0f, 0.15f, 0f), new Vector3(0.05f, 0.16f, 0.015f), 2, 5, i % 2 == 0 ? leaf : leafB);
                        b.ResetTransform();
                    }
                    break;
                case FloraKind.Blueberry:
                case FloraKind.Strawberry:
                    b.Blob(new Vector3(0f, 0.18f, 0f), new Vector3(0.6f, 0.22f, 0.6f), 1, 0.3f, 131 + v, flora == (int)FloraKind.Blueberry ? b.Col(new Color(0.28f, 0.48f, 0.26f)) : leaf, leafB, 0.4f, -0.6f);
                    break;
                default:   // raspberry: a taller cane bush
                    b.Blob(new Vector3(0f, 0.55f, 0f), new Vector3(0.65f, 0.65f, 0.65f), 1, 0.3f, 141 + v, leaf, leafB, 0.4f, -0.6f);
                    for (int i = 0; i < 5; i++) b.Beam(new Vector3(-0.3f + i * 0.15f, 0f, 0f), new Vector3(-0.35f + i * 0.17f, 1.0f, 0.1f), 0.03f, 3, b.Col(new Color(0.5f, 0.3f, 0.25f)));
                    break;
            }
            return b.Build("FloraBase" + flora + "_" + v);
        });

        public static AssetMesh FloraHarvest(int flora, int v) => Cached("fharvest" + flora + "_" + v, () =>
        {
            var b = new MeshBuilder();
            var rng = new System.Random(800 + flora * 31 + v);
            switch ((FloraKind)flora)
            {
                case FloraKind.Porcini:
                {
                    int stem = b.Col(new Color(0.94f, 0.9f, 0.8f)), cap = b.Col(new Color(0.52f, 0.32f, 0.16f), 0.3f);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 1.7f + v, r = 0.15f + (i % 2) * 0.25f, s = 0.8f + (i % 3) * 0.25f;
                        Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        b.Cylinder(p, 0.07f * s, 0.055f * s, 0.18f * s, 7, stem);
                        b.Ellipsoid(p + new Vector3(0f, 0.2f * s, 0f), new Vector3(0.14f, 0.07f, 0.14f) * s, 3, 8, cap);
                    }
                    break;
                }
                case FloraKind.Chanterelle:
                {
                    int col = b.Col(new Color(0.98f, 0.66f, 0.15f), 0.2f);
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * 0.9f + v, r = 0.1f + (i % 3) * 0.14f;
                        Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        b.Cylinder(p, 0.025f, 0.08f, 0.14f, 7, col);
                    }
                    break;
                }
                case FloraKind.Honeyagaric:
                {
                    int stem = b.Col(new Color(0.85f, 0.78f, 0.6f)), cap = b.Col(new Color(0.75f, 0.55f, 0.3f), 0.2f);
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * 0.7f, r = 0.05f + (i % 3) * 0.07f, hgt = 0.16f + (i % 4) * 0.04f;
                        Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        b.Beam(p, p + new Vector3(Mathf.Cos(a) * 0.04f, hgt, Mathf.Sin(a) * 0.04f), 0.018f, 4, stem);
                        b.Ellipsoid(p + new Vector3(Mathf.Cos(a) * 0.04f, hgt, Mathf.Sin(a) * 0.04f), new Vector3(0.06f, 0.025f, 0.06f), 2, 6, cap);
                    }
                    break;
                }
                case FloraKind.Hazel:
                {
                    int nut = b.Col(new Color(0.62f, 0.44f, 0.22f), 0.4f), husk = b.Col(new Color(0.55f, 0.7f, 0.3f));
                    for (int i = 0; i < 12; i++)
                    {
                        Vector3 d = Random3(rng);
                        Vector3 p = new Vector3(0f, 0.6f, 0f) + Vector3.Scale(d, new Vector3(0.86f, 0.7f, 0.86f));
                        b.Ellipsoid(p, new Vector3(0.05f, 0.06f, 0.05f), 2, 5, nut);
                        b.Octa(p + new Vector3(0f, 0.05f, 0f), 0.04f, husk);
                    }
                    break;
                }
                case FloraKind.Herbs:
                {
                    int y = b.Col(new Color(0.98f, 0.85f, 0.2f)), w = b.Col(new Color(0.96f, 0.96f, 0.92f)), p2 = b.Col(new Color(0.7f, 0.45f, 0.85f));
                    for (int i = 0; i < 12; i++)
                    {
                        float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = (float)rng.NextDouble() * 0.45f;
                        b.Octa(new Vector3(Mathf.Cos(a) * r + 0.03f, 0.42f + (float)rng.NextDouble() * 0.15f, Mathf.Sin(a) * r), 0.05f, i % 3 == 0 ? y : i % 3 == 1 ? w : p2);
                    }
                    break;
                }
                case FloraKind.WildGarlic:
                {
                    int w = b.Col(new Color(0.97f, 0.97f, 0.95f));
                    for (int i = 0; i < 6; i++) b.Octa(new Vector3(Mathf.Cos(i * 1.05f) * 0.25f, 0.34f, Mathf.Sin(i * 1.05f) * 0.25f), 0.045f, w);
                    break;
                }
                case FloraKind.WildBanana:
                {
                    int ban = b.Col(new Color(0.96f, 0.84f, 0.16f), 0.45f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        b.Ellipsoid(new Vector3(Mathf.Cos(a) * 0.36f, 2.02f, Mathf.Sin(a) * 0.36f), new Vector3(0.11f, 0.24f, 0.11f), 2, 6, ban);
                    }
                    break;
                }
                case FloraKind.WildApple:
                case FloraKind.WildPear:
                case FloraKind.WildCherry:
                case FloraKind.WildSweetCherry:
                case FloraKind.WildApricot:
                case FloraKind.WildWalnut:
                {
                    Color c1 = flora == (int)FloraKind.WildPear ? new Color(0.76f, 0.82f, 0.22f)
                             : flora == (int)FloraKind.WildCherry ? new Color(0.84f, 0.10f, 0.18f)
                             : flora == (int)FloraKind.WildSweetCherry ? new Color(0.54f, 0.06f, 0.16f)
                             : flora == (int)FloraKind.WildApricot ? new Color(0.98f, 0.62f, 0.16f)
                             : flora == (int)FloraKind.WildWalnut ? new Color(0.52f, 0.34f, 0.18f)
                             : new Color(0.86f, 0.20f, 0.15f);
                    int fc1 = b.Col(c1, 0.5f), fc2 = b.Col(Color.Lerp(c1, new Color(0.95f, 0.86f, 0.30f), 0.35f), 0.5f);
                    float cy = flora == (int)FloraKind.WildWalnut ? 2.4f : 2.1f;
                    for (int i = 0; i < 12; i++)
                    {
                        Vector3 d = Random3(rng);
                        b.Ellipsoid(new Vector3(0f, cy, 0f) + Vector3.Scale(d, new Vector3(1.22f, 0.9f, 1.22f)), Vector3.one * 0.095f, 2, 6, i % 3 == 0 ? fc2 : fc1);
                    }
                    break;
                }
                default:   // raspberries, blueberries, wild strawberries
                {
                    bool blue = flora == (int)FloraKind.Blueberry, low = blue || flora == (int)FloraKind.Strawberry;
                    int col = b.Col(blue ? new Color(0.22f, 0.25f, 0.55f) : flora == (int)FloraKind.Strawberry ? new Color(0.92f, 0.12f, 0.15f) : new Color(0.85f, 0.18f, 0.32f), 0.6f);
                    for (int i = 0; i < 16; i++)
                    {
                        Vector3 d = Random3(rng);
                        Vector3 c = low ? new Vector3(0f, 0.18f, 0f) : new Vector3(0f, 0.55f, 0f);
                        Vector3 r = low ? new Vector3(0.62f, 0.2f, 0.62f) : new Vector3(0.68f, 0.66f, 0.68f);
                        b.Octa(c + Vector3.Scale(d, r), low ? 0.045f : 0.06f, col);
                    }
                    break;
                }
            }
            return b.Build("FloraHarvest" + flora + "_" + v);
        });

        /// <summary>The inedible fly agaric (decoration of the forest floor).</summary>
        public static AssetMesh FlyAgaric(int v) => Cached("flyagaric" + v, () =>
        {
            var b = new MeshBuilder();
            int stem = b.Col(new Color(0.96f, 0.95f, 0.9f)), cap = b.Col(new Color(0.88f, 0.12f, 0.1f), 0.4f), dot = b.Col(Color.white);
            for (int i = 0; i < 2 + v % 2; i++)
            {
                Vector3 p = new Vector3(i * 0.22f - 0.1f, 0f, (i % 2) * 0.18f);
                float s = 1f - i * 0.25f;
                b.Cylinder(p, 0.045f * s, 0.035f * s, 0.24f * s, 7, stem);
                b.Ellipsoid(p + new Vector3(0f, 0.25f * s, 0f), new Vector3(0.14f, 0.07f, 0.14f) * s, 3, 8, cap);
                for (int k = 0; k < 5; k++) b.Octa(p + new Vector3(Mathf.Cos(k * 1.25f) * 0.08f * s, 0.3f * s, Mathf.Sin(k * 1.25f) * 0.08f * s), 0.018f * s, dot);
            }
            return b.Build("FlyAgaric" + v);
        });

        // ---------------------------------------------------------------- garden trees

        static Color FruitColor(int flora)
        {
            switch ((FloraKind)flora)
            {
                case FloraKind.GardenPear: return new Color(0.84f, 0.8f, 0.3f);
                case FloraKind.GardenCherry: return new Color(0.72f, 0.05f, 0.1f);
                case FloraKind.GardenPlum: return new Color(0.35f, 0.18f, 0.48f);
                case FloraKind.GardenWalnut: return new Color(0.45f, 0.58f, 0.25f);
            }
            return new Color(0.88f, 0.2f, 0.14f);
        }

        public static AssetMesh GardenTree(int flora, int v) => Cached("gtree" + flora + "_" + v, () =>
        {
            var b = new MeshBuilder();
            var rng = new System.Random(900 + flora * 37 + v);
            int bark = b.Col(Bark), a = b.Col(flora == (int)FloraKind.GardenCherry ? new Color(0.3f, 0.55f, 0.22f) : new Color(0.36f, 0.6f, 0.25f)), c = b.Col(new Color(0.3f, 0.52f, 0.2f));
            float h = flora == (int)FloraKind.GardenWalnut ? 1.9f : flora == (int)FloraKind.GardenPear ? 1.7f : 1.4f;
            b.Cylinder(Vector3.zero, 0.16f, 0.1f, h, 6, bark, bark, 0.08f, rng);
            b.Beam(new Vector3(0f, h * 0.75f, 0f), new Vector3(0.5f, h * 1.1f, 0.1f), 0.05f, 4, bark);
            b.Beam(new Vector3(0f, h * 0.7f, 0f), new Vector3(-0.45f, h * 1.05f, -0.2f), 0.05f, 4, bark);
            Vector3 crown = new Vector3(0f, h + 0.55f, 0f);
            Vector3 size = flora == (int)FloraKind.GardenPear ? new Vector3(0.95f, 1.2f, 0.95f) : flora == (int)FloraKind.GardenWalnut ? new Vector3(1.4f, 1.0f, 1.4f) : new Vector3(1.1f, 0.85f, 1.1f);
            b.Blob(crown, size, 1, 0.22f, 151 + v + flora, a, c, 0.35f, -0.5f);
            return b.Build("GardenTree" + flora + "_" + v);
        });

        public static float GardenCrownY(int flora) => (flora == (int)FloraKind.GardenWalnut ? 1.9f : flora == (int)FloraKind.GardenPear ? 1.7f : 1.4f) + 0.55f;

        public static AssetMesh GardenFruit(int flora, int v) => Cached("gfruit" + flora + "_" + v, () =>
        {
            var b = new MeshBuilder();
            var rng = new System.Random(950 + flora * 41 + v);
            int col = b.Col(FruitColor(flora), 0.55f);
            Vector3 crown = new Vector3(0f, GardenCrownY(flora), 0f);
            // Stage 44: seat garden fruit tightly inside the crown foliage surface (never floating in air!)
            Vector3 size = flora == (int)FloraKind.GardenPear ? new Vector3(0.76f, 0.96f, 0.76f) : flora == (int)FloraKind.GardenWalnut ? new Vector3(1.12f, 0.80f, 1.12f) : new Vector3(0.88f, 0.68f, 0.88f);
            float r = flora == (int)FloraKind.GardenCherry ? 0.05f : 0.085f;
            int n = flora == (int)FloraKind.GardenCherry ? 22 : 14;
            for (int i = 0; i < n; i++)
            {
                Vector3 d = Random3(rng);
                Vector3 p = crown + Vector3.Scale(d, size);
                if (flora == (int)FloraKind.GardenPear) b.Ellipsoid(p, new Vector3(r, r * 1.35f, r), 2, 6, col);
                else b.Ellipsoid(p, Vector3.one * r, 2, 6, col);
            }
            return b.Build("GardenFruit" + flora + "_" + v);
        });

        /// <summary>The garden: a low wattle fence (5.6 x 4.4) with a gate towards the village, soil round the plots, a bench.</summary>
        public static AssetMesh Garden() => Cached("garden27", () =>
        {
            var b = new MeshBuilder();
            int wattle = b.Col(new Color(0.55f, 0.42f, 0.26f)), post = b.Col(LogDark), soil = b.Col(new Color(0.36f, 0.25f, 0.16f)), grass = b.Col(new Color(0.42f, 0.62f, 0.3f)), plank = b.Col(Plank);
            float hx = 2.8f, hz = 2.2f;
            b.Box(new Vector3(0f, 0.02f, 0f), new Vector3(hx * 2f - 0.2f, 0.04f, hz * 2f - 0.2f), grass);
            for (int ix = -1; ix <= 1; ix++)
                for (int iz = -1; iz <= 1; iz += 2)
                    b.Cylinder(new Vector3(ix * 1.6f, 0.03f, iz * 1.0f), 0.55f, 0.5f, 0.05f, 8, soil);
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float s = side % 2 == 0 ? -1f : 1f;
                float len = alongX ? hx : hz;
                for (int k = -6; k <= 6; k++)
                {
                    float t = k / 6f * len;
                    if (alongX && s > 0f && Mathf.Abs(t) < 0.6f) continue;   // the gate (front, +Z)
                    Vector3 p = alongX ? new Vector3(t, 0f, s * hz) : new Vector3(s * hx, 0f, t);
                    b.Cylinder(p, 0.045f, 0.04f, 0.75f, 5, post);
                }
                for (int r = 0; r < 3; r++)
                {
                    float y = 0.2f + r * 0.2f;
                    if (alongX && s > 0f)
                    {
                        b.Beam(new Vector3(-hx, y, hz), new Vector3(-0.6f, y, hz), 0.04f, 4, wattle);
                        b.Beam(new Vector3(0.6f, y, hz), new Vector3(hx, y, hz), 0.04f, 4, wattle);
                    }
                    else if (alongX) b.Beam(new Vector3(-hx, y, s * hz), new Vector3(hx, y, s * hz), 0.04f, 4, wattle);
                    else b.Beam(new Vector3(s * hx, y, -hz), new Vector3(s * hx, y, hz), 0.04f, 4, wattle);
                }
            }
            // a bench and a watering can by the gate
            b.Box(new Vector3(-1.6f, 0.38f, hz - 0.35f), new Vector3(1.1f, 0.06f, 0.3f), plank);
            for (int s = -1; s <= 1; s += 2) b.Box(new Vector3(-1.6f + s * 0.45f, 0.18f, hz - 0.35f), new Vector3(0.08f, 0.36f, 0.26f), post);
            int can = b.Col(new Color(0.45f, 0.5f, 0.52f), 0.5f);
            b.Cylinder(new Vector3(1.5f, 0f, hz - 0.35f), 0.12f, 0.1f, 0.24f, 7, can);
            b.Beam(new Vector3(1.6f, 0.15f, hz - 0.35f), new Vector3(1.8f, 0.28f, hz - 0.35f), 0.02f, 4, can);
            return b.Build("Garden");
        });
    }
}
