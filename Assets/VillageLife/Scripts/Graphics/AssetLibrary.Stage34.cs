using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>Stage 34 models: the moving rope and bucket of the well, a market stall, a cargo boat with two rowers and
    /// the golden halo of a messiah's statue.</summary>
    public static partial class AssetLibrary
    {
        /// <summary>A rope one unit long down along -Y (scaled to its length by the well).</summary>
        public static AssetMesh WellRope34() => Cached("wellrope34", () =>
        {
            var b = new MeshBuilder();
            b.Beam(Vector3.zero, new Vector3(0f, -1f, 0f), 0.013f, 4, b.Col(new Color(0.85f, 0.78f, 0.55f)));
            return b.Build("WellRope34");
        });

        /// <summary>A wooden bucket with two iron hoops, full of water, hanging from its handle at the origin.</summary>
        public static AssetMesh WellBucket34() => Cached("wellbucket34", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int wood = b.Col(Log), iron = b.Col(new Color(0.30f, 0.30f, 0.33f), 0.5f), water = b.Col(new Color(0.22f, 0.45f, 0.70f), 0.9f);
            b.Beam(new Vector3(-0.15f, -0.11f, 0f), new Vector3(0f, 0f, 0f), 0.009f, 3, iron);
            b.Beam(new Vector3(0f, 0f, 0f), new Vector3(0.15f, -0.11f, 0f), 0.009f, 3, iron);
            b.Cylinder(new Vector3(0f, -0.37f, 0f), 0.13f, 0.155f, 0.26f, 10, wood, water);
            b.Cylinder(new Vector3(0f, -0.17f, 0f), 0.158f, 0.158f, 0.025f, 10, iron);
            b.Cylinder(new Vector3(0f, -0.33f, 0f), 0.138f, 0.138f, 0.025f, 10, iron);
            return b.Build("WellBucket34");
        });

        /// <summary>A market stall: a table with a front board, posts, a striped sloping awning and goods (four looks).</summary>
        public static AssetMesh MarketStall34(int variant) => Cached("stall34_" + (Mathf.Abs(variant) % 4), () =>
        {
            int v = Mathf.Abs(variant) % 4;
            var b = new MeshBuilder { TwoSided = true };
            int wood = b.Col(Log), dark = b.Col(LogDark), plank = b.Col(Plank);
            Color[] awnings = { new Color(0.85f, 0.25f, 0.20f), new Color(0.25f, 0.45f, 0.80f), new Color(0.90f, 0.72f, 0.20f), new Color(0.30f, 0.62f, 0.35f) };
            Color[] goods = { new Color(0.85f, 0.18f, 0.15f), new Color(0.78f, 0.55f, 0.28f), new Color(0.72f, 0.42f, 0.30f), new Color(0.95f, 0.82f, 0.35f) };
            int a1 = b.Col(awnings[v]), a2 = b.Col(new Color(0.95f, 0.93f, 0.88f)), g = b.Col(goods[v]), g2 = b.Col(goods[(v + 1) % 4]);
            b.Box(new Vector3(0f, 0.78f, 0f), new Vector3(1.8f, 0.08f, 0.8f), plank);
            b.Box(new Vector3(0f, 0.45f, 0.39f), new Vector3(1.8f, 0.6f, 0.04f), wood);
            for (int x = -1; x <= 1; x += 2)
            {
                b.Beam(new Vector3(x * 0.86f, 0f, -0.36f), new Vector3(x * 0.86f, 0.78f, -0.36f), 0.04f, 5, dark);
                b.Beam(new Vector3(x * 0.88f, 0f, -0.42f), new Vector3(x * 0.88f, 2.05f, -0.42f), 0.045f, 5, dark);
                b.Beam(new Vector3(x * 0.88f, 0f, 0.62f), new Vector3(x * 0.88f, 1.72f, 0.62f), 0.045f, 5, dark);
            }
            for (int i = 0; i < 6; i++)
            {
                float x0 = -0.98f + i * 0.3267f, x1 = x0 + 0.3267f;
                b.Quad(new Vector3(x0, 2.05f, -0.48f), new Vector3(x1, 2.05f, -0.48f), new Vector3(x1, 1.72f, 0.72f), new Vector3(x0, 1.72f, 0.72f), (i & 1) == 0 ? a1 : a2, new Vector3(0f, 1f, 0f));
            }
            for (int i = 0; i < 7; i++)
                b.Ellipsoid(new Vector3(-0.72f + i * 0.2f, 0.88f, (i % 2) * 0.2f - 0.08f), new Vector3(0.09f, 0.07f, 0.09f), 2, 6, (i % 3 == 0) ? g2 : g);
            b.Cylinder(new Vector3(0.62f, 0.82f, -0.18f), 0.13f, 0.16f, 0.15f, 8, wood, g);
            b.Cylinder(new Vector3(-0.6f, 0f, -0.75f), 0.18f, 0.2f, 0.42f, 8, dark, g2);   // a barrel of goods behind
            return b.Build("MarketStall34");
        });

        /// <summary>A cargo boat along +Z: planked hull, two thwarts with rowers, oars, sacks of goods.</summary>
        public static AssetMesh Boat34() => Cached("boat34", () =>
        {
            // Stage 74 (reports 232437, 233156): sleek Blender 5.3 sailing ship with stern rudder & helm wheel (NO plastic cone rowers!)
            var bl = BlenderModelLoader72.TryLoadAssetMesh(
                "Models/ShipDetailed74",
                VillageLife.Core.MaterialFactory.Get(Log),
                VillageLife.Core.MaterialFactory.Get(LogDark),
                VillageLife.Core.MaterialFactory.Get(Plank),
                VillageLife.Core.MaterialFactory.Get(new Color(0.95f, 0.92f, 0.84f)),
                VillageLife.Core.MaterialFactory.Get(new Color(0.82f, 0.22f, 0.18f)));
            if (bl != null) return bl;
            var b = new MeshBuilder { TwoSided = true };
            int hull = b.Col(LogDark), rim = b.Col(Log), seat = b.Col(Plank), sack = b.Col(new Color(0.82f, 0.76f, 0.60f));
            int skin = b.Col(new Color(0.86f, 0.66f, 0.52f)), shirt = b.Col(new Color(0.50f, 0.35f, 0.60f)), shirt2 = b.Col(new Color(0.30f, 0.50f, 0.35f));
            int hair = b.Col(new Color(0.30f, 0.20f, 0.12f));
            b.Box(new Vector3(0f, 0f, -0.05f), new Vector3(0.9f, 0.1f, 2.7f), hull);
            for (int s = -1; s <= 1; s += 2)
            {
                b.Box(new Vector3(s * 0.48f, 0.18f, -0.05f), new Vector3(0.07f, 0.36f, 2.6f), hull);
                b.Box(new Vector3(s * 0.49f, 0.38f, -0.05f), new Vector3(0.1f, 0.045f, 2.6f), rim);
                b.Quad(new Vector3(s * 0.52f, -0.04f, 1.25f), new Vector3(s * 0.52f, 0.4f, 1.25f), new Vector3(0f, 0.46f, 1.85f), new Vector3(0f, -0.02f, 1.75f), hull, new Vector3(0f, 0.2f, 1f));
                b.Beam(new Vector3(s * 0.15f, 0.6f, 0.45f), new Vector3(s * 1.35f, -0.04f, 0.72f), 0.025f, 4, rim);    // oars
                b.Box(new Vector3(s * 1.38f, -0.05f, 0.74f), new Vector3(0.05f, 0.03f, 0.32f), rim);
            }
            b.Box(new Vector3(0f, 0.18f, -1.36f), new Vector3(1.0f, 0.36f, 0.07f), hull);
            b.Box(new Vector3(0f, 0.27f, 0.45f), new Vector3(0.92f, 0.05f, 0.24f), seat);
            b.Box(new Vector3(0f, 0.27f, -0.65f), new Vector3(0.92f, 0.05f, 0.24f), seat);
            b.Ellipsoid(new Vector3(0.05f, 0.24f, 1.05f), new Vector3(0.26f, 0.16f, 0.22f), 3, 8, sack);
            b.Ellipsoid(new Vector3(-0.15f, 0.22f, -1.05f), new Vector3(0.22f, 0.14f, 0.2f), 3, 8, sack);
            b.Ellipsoid(new Vector3(0.2f, 0.22f, -1.08f), new Vector3(0.2f, 0.13f, 0.18f), 3, 8, sack);
            b.Cylinder(new Vector3(0f, 0.3f, 0.45f), 0.17f, 0.13f, 0.48f, 8, shirt);
            b.Ellipsoid(new Vector3(0f, 0.9f, 0.45f), new Vector3(0.11f, 0.13f, 0.11f), 3, 8, skin);
            b.Ellipsoid(new Vector3(0f, 0.97f, 0.43f), new Vector3(0.115f, 0.07f, 0.12f), 2, 8, hair);
            b.Cylinder(new Vector3(0f, 0.3f, -0.65f), 0.17f, 0.13f, 0.48f, 8, shirt2);
            b.Ellipsoid(new Vector3(0f, 0.9f, -0.65f), new Vector3(0.11f, 0.13f, 0.11f), 3, 8, skin);
            b.Ellipsoid(new Vector3(0f, 0.97f, -0.67f), new Vector3(0.115f, 0.07f, 0.12f), 2, 8, hair);
            return b.Build("Boat34");
        });

        /// <summary>A golden halo ring for the statue of a messiah.</summary>
        public static AssetMesh Halo34() => Cached("halo34", () =>
        {
            var b = new MeshBuilder();
            int gold = b.Col(new Color(1f, 0.84f, 0.35f), 0.6f, 0.8f);
            for (int i = 0; i < 18; i++)
            {
                var rot = Quaternion.Euler(0f, i * 20f, 0f);
                b.SetTRS(rot * new Vector3(0.17f, 0f, 0f), rot, Vector3.one);
                b.Box(Vector3.zero, new Vector3(0.035f, 0.025f, 0.065f), gold);
            }
            b.ResetTransform();
            return b.Build("Halo34");
        });
    }
}
