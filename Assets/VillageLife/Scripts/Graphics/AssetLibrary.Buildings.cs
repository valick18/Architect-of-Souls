using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>Buildings, construction sites, camp props, carried goods and effect meshes.</summary>
    public static partial class AssetLibrary
    {
        public static readonly Color Wattle = new Color(0.58f, 0.43f, 0.28f);
        public static readonly Color WattleDark = new Color(0.48f, 0.35f, 0.23f);
        public static readonly Color Thatch = new Color(0.86f, 0.70f, 0.38f);
        public static readonly Color ThatchDark = new Color(0.74f, 0.58f, 0.30f);
        public static readonly Color Log = new Color(0.55f, 0.38f, 0.22f);
        public static readonly Color LogDark = new Color(0.44f, 0.30f, 0.18f);
        public static readonly Color Plank = new Color(0.64f, 0.48f, 0.30f);
        public static readonly Color Stone = new Color(0.60f, 0.58f, 0.55f);
        public static readonly Color StoneDark = new Color(0.47f, 0.46f, 0.44f);
        public static readonly Color Door = new Color(0.30f, 0.20f, 0.13f);
        public static readonly Color WindowGlow = new Color(1f, 0.78f, 0.42f);

        /// <summary>Level 1: round wattle hut with a thatched cone roof. Level 2: log house with gable roof and chimney.</summary>
        public static AssetMesh Hut(int level) => Hut(level, 0);

        /// <summary>Stage 13: four looks of every home (palette swaps plus porches, shutters, sheds, flowers ...).</summary>
        public static AssetMesh Hut(int level, int variant)
        {
            int v = ((variant % HouseVariants) + HouseVariants) % HouseVariants;
            return Cached("hut" + level + "v" + v, () => level >= 2 ? BuildHouse(v) : BuildHut(v));
        }

        static AssetMesh BuildHut(int v)
        {
            var b = NewBuilder(HutRemap(v));
            var rng = new System.Random(7);
            int wall = b.Col(Wattle), wallDark = b.Col(WattleDark), roof = b.Col(Thatch), roofDark = b.Col(ThatchDark);
            int door = b.Col(Door), stone = b.Col(StoneDark), win = b.Col(WindowGlow, 0.2f, 1.6f);
            b.Cylinder(new Vector3(0f, -0.2f, 0f), 2.05f, 2.05f, 0.35f, 12, stone, stone, 0.03f, rng);
            b.Cylinder(new Vector3(0f, 0.1f, 0f), 1.8f, 1.7f, 1.7f, 12, wall, wallDark, 0.02f, rng, wallDark);
            b.Cylinder(new Vector3(0f, 1.6f, 0f), 2.45f, 0f, 2.3f, 12, roof, roofDark, 0.06f, rng, roofDark);
            b.Cylinder(new Vector3(0f, 1.45f, 0f), 2.5f, 2.3f, 0.25f, 12, roofDark, roofDark, 0.05f, rng);
            b.Cylinder(new Vector3(0f, 3.6f, 0f), 0.22f, 0.05f, 0.55f, 6, roofDark);
            b.Box(new Vector3(0f, 0.75f, 1.72f), new Vector3(0.75f, 1.3f, 0.12f), door);
            // Stage 41 + 73 (report 183150): primitive Lv1 hut has doorway lintel & threshold stone, NO glass windows!
            int trim = b.Col(LogDark);
            b.Box(new Vector3(0f, 0.12f, 1.88f), new Vector3(0.95f, 0.14f, 0.42f), stone);
            b.Box(new Vector3(0f, 1.44f, 1.78f), new Vector3(0.96f, 0.12f, 0.18f), trim);
            b.Beam(new Vector3(-0.5f, 0.1f, 1.9f), new Vector3(-0.5f, 1.55f, 1.9f), 0.07f, 5, trim);
            b.Beam(new Vector3(0.5f, 0.1f, 1.9f), new Vector3(0.5f, 1.55f, 1.9f), 0.07f, 5, trim);
            b.Beam(new Vector3(-0.55f, 1.55f, 1.9f), new Vector3(0.55f, 1.55f, 1.9f), 0.075f, 5, trim);
            HutExtras(b, v);
            return b.Build("Hut" + v);
        }

        static AssetMesh BuildHouse(int v)
        {
            var b = NewBuilder(HouseRemap(v));
            int log = b.Col(Log), logDark = b.Col(LogDark), roof = b.Col(new Color(0.55f, 0.30f, 0.20f)), roofDark = b.Col(new Color(0.45f, 0.24f, 0.16f));
            int stone = b.Col(Stone), stoneDark = b.Col(StoneDark), door = b.Col(Door), win = b.Col(WindowGlow, 0.2f, 1.6f);
            b.Box(new Vector3(0f, -0.05f, 0f), new Vector3(4.6f, 0.5f, 3.8f), stoneDark, stone);
            for (int i = 0; i < 6; i++)
            {
                float y = 0.35f + i * 0.36f;
                int c = (i & 1) == 0 ? log : logDark;
                b.Beam(new Vector3(-2.15f, y, 1.75f), new Vector3(2.15f, y, 1.75f), 0.19f, 6, c);
                b.Beam(new Vector3(-2.15f, y, -1.75f), new Vector3(2.15f, y, -1.75f), 0.19f, 6, c);
                b.Beam(new Vector3(-2.0f, y + 0.18f, -1.9f), new Vector3(-2.0f, y + 0.18f, 1.9f), 0.19f, 6, c);
                b.Beam(new Vector3(2.0f, y + 0.18f, -1.9f), new Vector3(2.0f, y + 0.18f, 1.9f), 0.19f, 6, c);
            }
            b.Box(new Vector3(0f, 1.3f, 0f), new Vector3(3.9f, 2.2f, 3.4f), logDark);
            // Gable roof: two slanted slabs + triangular gables
            float ry = 2.55f, ridge = 4.1f, over = 2.5f, half = 2.3f;
            Vector3 inside = new Vector3(0f, 3f, 0f);
            b.Quad(new Vector3(-over, ry, -half - 0.3f), new Vector3(over, ry, -half - 0.3f), new Vector3(over, ridge, 0f), new Vector3(-over, ridge, 0f), roof, inside);
            b.Quad(new Vector3(-over, ry, half + 0.3f), new Vector3(over, ry, half + 0.3f), new Vector3(over, ridge, 0f), new Vector3(-over, ridge, 0f), roofDark, inside);
            b.Quad(new Vector3(-over, ry - 0.18f, -half - 0.3f), new Vector3(over, ry - 0.18f, -half - 0.3f), new Vector3(over, ry, -half - 0.3f), new Vector3(-over, ry, -half - 0.3f), roofDark, inside);
            b.Quad(new Vector3(-over, ry - 0.18f, half + 0.3f), new Vector3(over, ry - 0.18f, half + 0.3f), new Vector3(over, ry, half + 0.3f), new Vector3(-over, ry, half + 0.3f), roofDark, inside);
            b.Tri(new Vector3(-2.1f, ry, -1.9f), new Vector3(-2.1f, ry, 1.9f), new Vector3(-2.1f, ridge - 0.1f, 0f), logDark, inside);
            b.Tri(new Vector3(2.1f, ry, -1.9f), new Vector3(2.1f, ry, 1.9f), new Vector3(2.1f, ridge - 0.1f, 0f), logDark, inside);
            b.Box(new Vector3(1.3f, 3.7f, -0.9f), new Vector3(0.6f, 1.6f, 0.6f), stone, stoneDark);
            // Stage 41: chimney cap, roof ridge beam, stone doorstep, window sills & mullions
            b.Box(new Vector3(1.3f, 4.54f, -0.9f), new Vector3(0.74f, 0.12f, 0.74f), stoneDark);
            b.Beam(new Vector3(-over - 0.06f, ridge + 0.04f, 0f), new Vector3(over + 0.06f, ridge + 0.04f, 0f), 0.10f, 6, roofDark);
            b.Box(new Vector3(0f, 0.18f, 2.08f), new Vector3(1.25f, 0.16f, 0.45f), stone);
            b.Box(new Vector3(0f, 0.95f, 1.98f), new Vector3(0.9f, 1.5f, 0.12f), door);
            b.Box(new Vector3(0f, 1.74f, 2.01f), new Vector3(1.06f, 0.11f, 0.16f), logDark);
            b.Box(new Vector3(-1.2f, 1.45f, 1.98f), new Vector3(0.55f, 0.5f, 0.1f), win);
            b.Box(new Vector3(-1.2f, 1.18f, 2.03f), new Vector3(0.66f, 0.07f, 0.16f), logDark);
            b.Box(new Vector3(-1.2f, 1.45f, 2.03f), new Vector3(0.05f, 0.52f, 0.05f), logDark);
            b.Box(new Vector3(1.2f, 1.45f, 1.98f), new Vector3(0.55f, 0.5f, 0.1f), win);
            b.Box(new Vector3(1.2f, 1.18f, 2.03f), new Vector3(0.66f, 0.07f, 0.16f), logDark);
            b.Box(new Vector3(1.2f, 1.45f, 2.03f), new Vector3(0.05f, 0.52f, 0.05f), logDark);
            b.Box(new Vector3(2.12f, 1.45f, 0f), new Vector3(0.1f, 0.5f, 0.6f), win);
            b.Box(new Vector3(2.16f, 1.18f, 0f), new Vector3(0.16f, 0.07f, 0.72f), logDark);
            HouseExtras(b, v);
            return b.Build("House" + v);
        }

        public static AssetMesh Storehouse() => Cached("store", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int log = b.Col(Log), logDark = b.Col(LogDark), plank = b.Col(Plank), roof = b.Col(Thatch), roofDark = b.Col(ThatchDark);
            int barrel = b.Col(new Color(0.50f, 0.33f, 0.18f)), hoop = b.Col(new Color(0.30f, 0.30f, 0.32f), 0.4f), sack = b.Col(new Color(0.85f, 0.76f, 0.56f));
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    b.Beam(new Vector3(x * 2f, -0.2f, z * 1.5f), new Vector3(x * 2f, 0.7f, z * 1.5f), 0.15f, 6, logDark);
            b.Box(new Vector3(0f, 0.75f, 0f), new Vector3(4.6f, 0.2f, 3.6f), plank);
            // Fix pack: an open-front store (back and end walls, posts and a lintel in front, shelves along the back wall):
            // what the village holds is shown inside it by StoreGoodsView, not piled round the house
            b.Box(new Vector3(0f, 1.75f, -1.45f), new Vector3(4.0f, 1.8f, 0.12f), log, logDark);     // back wall
            b.Box(new Vector3(-1.95f, 1.75f, -0.2f), new Vector3(0.12f, 1.8f, 2.6f), log, logDark);   // end walls
            b.Box(new Vector3(1.95f, 1.75f, -0.2f), new Vector3(0.12f, 1.8f, 2.6f), log, logDark);
            b.Beam(new Vector3(-0.6f, 0.85f, 1.05f), new Vector3(-0.6f, 2.5f, 1.05f), 0.08f, 6, logDark);   // front posts
            b.Beam(new Vector3(0.6f, 0.85f, 1.05f), new Vector3(0.6f, 2.5f, 1.05f), 0.08f, 6, logDark);
            b.Box(new Vector3(0f, 2.57f, 1.05f), new Vector3(4.0f, 0.16f, 0.14f), logDark);           // lintel
            for (int s = 0; s < 2; s++) b.Box(new Vector3(0f, 1.42f + s * 0.6f, -1.15f), new Vector3(3.76f, 0.05f, 0.5f), plank);   // shelves
            for (int i = 0; i < 5; i++) b.Box(new Vector3(-1.85f + i * 0.925f, 1.75f, -0.92f), new Vector3(0.06f, 1.8f, 0.06f), logDark);   // shelf uprights
            Vector3 inside = new Vector3(0f, 3f, 0f);
            b.Quad(new Vector3(-2.4f, 2.6f, -1.9f), new Vector3(2.4f, 2.6f, -1.9f), new Vector3(2.4f, 3.7f, -0.2f), new Vector3(-2.4f, 3.7f, -0.2f), roof, inside);
            b.Quad(new Vector3(-2.4f, 2.6f, 1.5f), new Vector3(2.4f, 2.6f, 1.5f), new Vector3(2.4f, 3.7f, -0.2f), new Vector3(-2.4f, 3.7f, -0.2f), roofDark, inside);
            b.Tri(new Vector3(-2.0f, 2.65f, -1.5f), new Vector3(-2.0f, 2.65f, 1.1f), new Vector3(-2.0f, 3.6f, -0.2f), logDark, inside);
            b.Tri(new Vector3(2.0f, 2.65f, -1.5f), new Vector3(2.0f, 2.65f, 1.1f), new Vector3(2.0f, 3.6f, -0.2f), logDark, inside);
            // Stage 41: roof ridge beam, porch barrels and grain sacks
            b.Beam(new Vector3(-2.45f, 3.73f, -0.2f), new Vector3(2.45f, 3.73f, -0.2f), 0.09f, 6, logDark);
            b.Cylinder(new Vector3(-1.55f, 0.85f, 1.38f), 0.24f, 0.22f, 0.62f, 10, barrel, logDark);
            b.Cylinder(new Vector3(-1.55f, 1.02f, 1.38f), 0.255f, 0.255f, 0.05f, 10, hoop);
            b.Cylinder(new Vector3(-1.55f, 1.30f, 1.38f), 0.245f, 0.245f, 0.05f, 10, hoop);
            b.Ellipsoid(new Vector3(1.52f, 1.05f, 1.38f), new Vector3(0.28f, 0.24f, 0.22f), 4, 8, sack);
            b.Ellipsoid(new Vector3(1.18f, 1.00f, 1.44f), new Vector3(0.22f, 0.20f, 0.20f), 4, 8, sack);
            return b.Build("Storehouse");
        });

        /// <summary>Stakes, a rope ring and a log pile marking a building site.</summary>
        public static AssetMesh ConstructionSite(float radius) => Cached("site" + Mathf.RoundToInt(radius * 10f), () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int stake = b.Col(LogDark), rope = b.Col(new Color(0.85f, 0.78f, 0.55f)), log = b.Col(Log), dirt = b.Col(new Color(0.50f, 0.40f, 0.28f));
            b.Cylinder(new Vector3(0f, -0.25f, 0f), radius + 0.2f, radius + 0.1f, 0.3f, 14, dirt);
            const int n = 8;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, a2 = (i + 1) * Mathf.PI * 2f / n;
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                Vector3 q = new Vector3(Mathf.Cos(a2), 0f, Mathf.Sin(a2)) * radius;
                b.Beam(p, p + Vector3.up * 0.9f, 0.06f, 4, stake);
                b.Beam(p + Vector3.up * 0.75f, q + Vector3.up * 0.75f, 0.025f, 3, rope);
            }
            for (int i = 0; i < 4; i++)
                b.Beam(new Vector3(-radius * 0.9f, 0.15f + (i % 2) * 0.25f, 0.4f + i * 0.26f), new Vector3(-radius * 0.9f + 1.5f, 0.15f + (i % 2) * 0.25f, 0.4f + i * 0.26f), 0.13f, 6, log);
            return b.Build("ConstructionSite");
        });

        public static AssetMesh CampfireBase() => Cached("campfire", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(Stone), stoneDark = b.Col(StoneDark), log = b.Col(LogDark), ash = b.Col(new Color(0.18f, 0.16f, 0.15f));
            int ember = b.Col(new Color(1f, 0.35f, 0.08f), 0.2f, 2.5f);
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI * 2f / 9f;
                b.Blob(new Vector3(Mathf.Cos(a) * 0.85f, 0.1f, Mathf.Sin(a) * 0.85f), new Vector3(0.24f, 0.18f, 0.22f), 0, 0.25f, 700 + i, (i & 1) == 0 ? stone : stoneDark, -1, 0f, -0.4f);
            }
            b.Cylinder(new Vector3(0f, -0.05f, 0f), 0.7f, 0.65f, 0.08f, 10, ash);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.3f;
                b.Beam(new Vector3(Mathf.Cos(a) * 0.58f, 0.06f, Mathf.Sin(a) * 0.58f), new Vector3(-Mathf.Cos(a) * 0.14f, 0.24f, -Mathf.Sin(a) * 0.14f), 0.075f, 5, log);
            }
            for (int i = 0; i < 6; i++) b.Octa(new Vector3(Mathf.Cos(i) * 0.3f, 0.06f, Mathf.Sin(i * 1.3f) * 0.3f), 0.07f, ember);
            // log benches around the fire
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f + 0.5f;
                Vector3 c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.4f;
                Vector3 t = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.8f;
                b.Beam(c - t + Vector3.up * 0.2f, c + t + Vector3.up * 0.2f, 0.2f, 7, b.Col(Log));
            }
            return b.Build("Campfire");
        });

        public static AssetMesh Flame() => Cached("flame", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int outer = b.Col(new Color(1f, 0.45f, 0.08f), 0f, 3.2f), inner = b.Col(new Color(1f, 0.85f, 0.35f), 0f, 4f);
            b.Cylinder(Vector3.zero, 0.42f, 0f, 1.1f, 6, outer, outer, 0.2f, new System.Random(3));
            b.Cylinder(new Vector3(0.12f, 0f, 0.05f), 0.26f, 0f, 0.8f, 5, inner, inner, 0.2f, new System.Random(4));
            b.Cylinder(new Vector3(-0.15f, 0f, -0.1f), 0.22f, 0f, 0.7f, 5, outer, outer, 0.2f, new System.Random(5));
            return b.Build("Flame");
        });

        /// <summary>Stage 32 (report «мені не подобається як виглядає місце із ягодами»): the food of the camp was a wide
        /// ten-sided wooden tub with three red crystals on its lid; it read as a stump or a table. Now it is a woven basket:
        /// a tapered body with darker weave bands and a rim, a handle arch, and a heap of round red and dark-blue berries
        /// with a few leaves, a little smaller (StockpileView scales it with the food in store).</summary>
        public static AssetMesh FoodBasket() => Cached("basket32", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int weave = b.Col(new Color(0.76f, 0.58f, 0.34f)), dark = b.Col(new Color(0.55f, 0.40f, 0.22f));
            int red = b.Col(BerryRed, 0.55f), blue = b.Col(BerryBlue, 0.55f), heap = b.Col(new Color(0.62f, 0.1f, 0.18f), 0.4f);
            int leaf = b.Col(new Color(0.3f, 0.55f, 0.22f));
            b.Cylinder(Vector3.zero, 0.3f, 0.4f, 0.38f, 14, weave, dark);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.07f + i * 0.1f, r = 0.3f + (0.1f * (y + 0.02f) / 0.38f);
                b.Cylinder(new Vector3(0f, y, 0f), r + 0.012f, r + 0.015f, 0.035f, 14, dark);
            }
            b.Cylinder(new Vector3(0f, 0.36f, 0f), 0.42f, 0.42f, 0.05f, 14, dark);   // the rim
            b.Ellipsoid(new Vector3(0f, 0.38f, 0f), new Vector3(0.36f, 0.1f, 0.36f), 4, 12, heap);
            var rng = new System.Random(321);
            for (int i = 0; i < 16; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, rr = (float)Mathf.Sqrt((float)rng.NextDouble()) * 0.3f;
                float y = 0.4f + (0.3f - rr) * 0.3f;
                b.Ellipsoid(new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), Vector3.one * 0.055f, 3, 6, i % 4 == 0 ? blue : red);
            }
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f + 0.4f;
                Vector3 c = new Vector3(Mathf.Cos(a) * 0.15f, 0.47f, Mathf.Sin(a) * 0.15f), d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                b.TriDouble(c, c + d * 0.16f + new Vector3(-d.z, 0.03f, d.x) * 0.06f, c + d * 0.16f - new Vector3(-d.z, -0.03f, d.x) * 0.06f, leaf);
            }
            for (int i = 0; i < 6; i++)   // the handle
            {
                float t0 = i / 6f * Mathf.PI, t1 = (i + 1) / 6f * Mathf.PI;
                b.Beam(new Vector3(Mathf.Cos(t0) * 0.4f, 0.38f + Mathf.Sin(t0) * 0.36f, 0f), new Vector3(Mathf.Cos(t1) * 0.4f, 0.38f + Mathf.Sin(t1) * 0.36f, 0f), 0.025f, 4, dark);
            }
            return b.Build("FoodBasket");
        });

        public static AssetMesh LogPiece() => Cached("log", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            b.Beam(new Vector3(-0.8f, 0f, 0f), new Vector3(0.8f, 0f, 0f), 0.16f, 7, b.Col(Log));
            return b.Build("Log");
        });

        /// <summary>Fix pack: a dressed stone block (the stone stock on the store floor).</summary>
        public static AssetMesh StoneBlock() => Cached("stoneblock", () =>
        {
            var b = new MeshBuilder();
            b.Box(Vector3.zero, new Vector3(0.32f, 0.28f, 0.32f), b.Col(new Color(0.62f, 0.6f, 0.57f)), b.Col(new Color(0.5f, 0.49f, 0.47f)));
            return b.Build("StoneBlock");
        });

        public static AssetMesh FishingDock() => Cached("dock", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int plank = b.Col(Plank), post = b.Col(LogDark), rope = b.Col(new Color(0.85f, 0.78f, 0.55f));
            for (int i = 0; i < 6; i++) b.Box(new Vector3(-1.1f + i * 0.44f, 0.3f, 0f), new Vector3(0.4f, 0.08f, 1.1f), (i & 1) == 0 ? plank : post);
            b.Beam(new Vector3(1.2f, -0.6f, 0.55f), new Vector3(1.2f, 0.9f, 0.55f), 0.09f, 5, post);
            b.Beam(new Vector3(1.2f, -0.6f, -0.55f), new Vector3(1.2f, 0.9f, -0.55f), 0.09f, 5, post);
            b.Beam(new Vector3(-0.3f, 0.35f, 0.4f), new Vector3(1.8f, 1.6f, 0.8f), 0.03f, 4, post);
            b.Beam(new Vector3(1.8f, 1.6f, 0.8f), new Vector3(1.9f, -0.2f, 0.8f), 0.008f, 3, rope);
            return b.Build("Dock");
        });

        public static AssetMesh FishProp() => Cached("fish", () =>
        {
            // Stage 74 (report 222743): sculpted sleek Blender 5.3 3D fish (silvery-blue back, belly, fins, eyes)!
            var bl = BlenderModelLoader72.TryLoadAssetMesh(
                "Models/Fish0",
                VillageLife.Core.MaterialFactory.GetLit(new Color(0.24f, 0.52f, 0.76f), 0.65f, 0.25f),
                VillageLife.Core.MaterialFactory.GetLit(new Color(0.84f, 0.89f, 0.94f), 0.72f, 0.30f),
                VillageLife.Core.MaterialFactory.GetLit(new Color(0.36f, 0.60f, 0.78f), 0.45f, 0.10f),
                VillageLife.Core.MaterialFactory.GetLit(new Color(0.04f, 0.04f, 0.05f), 0.88f, 0.05f));
            if (bl != null) return bl;
            var b = new MeshBuilder { TwoSided = true };
            int silver = b.Col(new Color(0.70f, 0.76f, 0.82f), 0.7f), fin = b.Col(new Color(0.55f, 0.62f, 0.70f), 0.5f);
            b.Blob(new Vector3(0f, 0.1f, 0f), new Vector3(0.32f, 0.1f, 0.12f), 1, 0f, 1, silver);
            b.Tri(new Vector3(-0.3f, 0.1f, 0f), new Vector3(-0.48f, 0.22f, 0f), new Vector3(-0.48f, -0.02f, 0f), fin, new Vector3(0f, 0.1f, 0.05f));
            b.Tri(new Vector3(-0.3f, 0.1f, 0f), new Vector3(-0.48f, -0.02f, 0f), new Vector3(-0.48f, 0.22f, 0f), fin, new Vector3(0f, 0.1f, -0.05f));
            return b.Build("Fish");
        });

        public static AssetMesh WaterSpring() => Cached("spring", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(Stone), dark = b.Col(StoneDark), water = b.Col(new Color(0.35f, 0.65f, 0.95f), 0.9f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f;
                b.Blob(new Vector3(Mathf.Cos(a) * 0.75f, 0.05f, Mathf.Sin(a) * 0.75f), new Vector3(0.25f, 0.2f, 0.22f), 0, 0.3f, 800 + i, (i & 1) == 0 ? stone : dark, -1, 0f, -0.4f);
            }
            b.Cylinder(new Vector3(0f, 0f, 0f), 0.6f, 0.6f, 0.06f, 10, water);
            return b.Build("Spring");
        });

        public static AssetMesh Den() => Cached("den", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int dark = b.Col(new Color(0.26f, 0.24f, 0.23f)), darker = b.Col(new Color(0.16f, 0.15f, 0.15f)), bone = b.Col(new Color(0.93f, 0.91f, 0.84f));
            b.Blob(new Vector3(0f, 0.6f, -0.3f), new Vector3(3.0f, 1.9f, 2.4f), 1, 0.25f, 901, dark, darker, 0.4f, -0.3f);
            b.Blob(new Vector3(0f, 0.5f, 1.6f), new Vector3(1.0f, 0.9f, 0.5f), 0, 0.1f, 902, darker);
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f;
                b.Blob(new Vector3(Mathf.Cos(a) * 3.2f, 0.25f, Mathf.Sin(a) * 3.0f), new Vector3(0.8f, 0.55f, 0.7f), 0, 0.3f, 910 + i, dark, darker, 0.5f, -0.4f);
            }
            for (int i = 0; i < 4; i++)
                b.Beam(new Vector3(-1.2f + i * 0.8f, 0.06f, 2.3f), new Vector3(-0.9f + i * 0.8f, 0.06f, 2.8f), 0.05f, 4, bone);
            return b.Build("Den");
        });

        public static AssetMesh CarryLogs() => Cached("carrylogs", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int log = b.Col(Log);
            for (int i = 0; i < 3; i++) b.Beam(new Vector3(-0.35f, i * 0.12f, (i - 1) * 0.12f), new Vector3(0.35f, i * 0.12f, (i - 1) * 0.12f), 0.07f, 6, log);
            return b.Build("CarryLogs");
        });

        public static AssetMesh CarryBasket() => Cached("carrybasket", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int weave = b.Col(new Color(0.72f, 0.55f, 0.32f)), berry = b.Col(BerryRed, 0.5f);
            b.Cylinder(Vector3.zero, 0.16f, 0.2f, 0.2f, 8, weave);
            for (int i = 0; i < 5; i++) b.Octa(new Vector3(Mathf.Cos(i * 1.3f) * 0.1f, 0.21f, Mathf.Sin(i * 1.3f) * 0.1f), 0.05f, berry);
            return b.Build("CarryBasket");
        });

        /// <summary>Zig-zag emissive bolt from (0,0,0) up to (0,height,0).</summary>
        public static AssetMesh Lightning(int seed, float height)
        {
            var b = new MeshBuilder { TwoSided = true };
            var rng = new System.Random(seed);
            int col = b.Col(new Color(0.75f, 0.85f, 1f), 0f, 6f);
            Vector3 p = Vector3.zero;
            int steps = 9;
            for (int i = 0; i < steps; i++)
            {
                Vector3 q = new Vector3(((float)rng.NextDouble() - 0.5f) * 3f, height * (i + 1) / steps, ((float)rng.NextDouble() - 0.5f) * 3f);
                if (i == steps - 1) q = new Vector3(0f, height, 0f);
                b.Beam(p, q, 0.12f, 4, col);
                p = q;
            }
            return b.Build("Lightning");
        }

        /// <summary>Open-ended cylinder used with the glow material for divine light beams.</summary>
        public static Mesh BeamMesh() => Cached("beam", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            b.Cylinder(Vector3.zero, 1f, 1f, 1f, 16, b.Col(Color.white));
            return b.Build("Beam");
        }).Mesh;
    }
}
