using UnityEngine;
using VillageLife.Economy;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 18: models of the food economy: bare field plots (dry or flooded paddy), every crop at every stage,
    /// the windmill (with separate turning sails), bakery, dairy, smokehouse, apiary with hives, drying shed and
    /// pantry, and one small prop per food kind for the storehouse display.
    /// </summary>
    public static partial class AssetLibrary
    {
        static readonly Color Soil = new Color(0.45f, 0.32f, 0.20f), SoilDark = new Color(0.34f, 0.24f, 0.15f), Paddy = new Color(0.32f, 0.5f, 0.62f);
        static readonly Color Whitewash = new Color(0.9f, 0.86f, 0.78f), RoofRed = new Color(0.62f, 0.27f, 0.18f), RoofRedDark = new Color(0.5f, 0.21f, 0.14f);
        static readonly Color Sack = new Color(0.85f, 0.76f, 0.56f), SackDark = new Color(0.72f, 0.62f, 0.44f);

        // ---------------------------------------------------------------- fields

        /// <summary>Field without plants: soil slab, furrows (or a flooded paddy with dikes) and a fence.</summary>
        public static AssetMesh FarmPlot(bool paddy) => Cached("farmplot" + paddy, () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int soil = b.Col(Soil), dark = b.Col(SoilDark), fence = b.Col(LogDark), water = b.Col(Paddy, 0.85f), dike = b.Col(new Color(0.42f, 0.5f, 0.28f));
            const float half = 3.8f;
            // Stage 70: taller brown soil slab (+0.26f above ground) so distant/orbital views never clip green terrain through farms
            b.Box(new Vector3(0f, -0.14f, 0f), new Vector3(half * 2f, 0.80f, half * 2f), dark, paddy ? dike : soil);
            if (paddy)
            {
                for (int i = 0; i < 2; i++)
                    for (int k = 0; k < 2; k++)
                        b.Box(new Vector3(-1.85f + i * 3.7f, 0.28f, -1.85f + k * 3.7f), new Vector3(3.3f, 0.04f, 3.3f), water);
            }
            else
                for (int row = 0; row < 7; row++)
                    b.Box(new Vector3(0f, 0.27f, -half + 0.6f + row * 1.08f), new Vector3(half * 2f - 0.6f, 0.12f, 0.45f), dark);
            for (int i = 0; i <= 8; i++)
            {
                float t = -half + i * half * 0.25f;
                b.Beam(new Vector3(t, -0.3f, -half), new Vector3(t, 0.7f, -half), 0.05f, 4, fence);
                b.Beam(new Vector3(t, -0.3f, half), new Vector3(t, 0.7f, half), 0.05f, 4, fence);
                b.Beam(new Vector3(-half, -0.3f, t), new Vector3(-half, 0.7f, t), 0.05f, 4, fence);
                b.Beam(new Vector3(half, -0.3f, t), new Vector3(half, 0.7f, t), 0.05f, 4, fence);
            }
            b.Beam(new Vector3(-half, 0.5f, -half), new Vector3(half, 0.5f, -half), 0.04f, 4, fence);
            b.Beam(new Vector3(-half, 0.5f, half), new Vector3(half, 0.5f, half), 0.04f, 4, fence);
            b.Beam(new Vector3(-half, 0.5f, -half), new Vector3(-half, 0.5f, half), 0.04f, 4, fence);
            b.Beam(new Vector3(half, 0.5f, -half), new Vector3(half, 0.5f, half), 0.04f, 4, fence);
            return b.Build("FarmPlot");
        });

        /// <summary>
        /// One plant of a crop at a growth stage (1 seed / seedling, 2 sprouts, 3 growing, 4 ripening, 5 ready).
        /// Ready plants show their produce: golden ears, rice panicles, potato flowers and tubers, carrot tops with
        /// the orange root, cabbage heads, red beet leaves, onion stalks, a flower meadow in bloom.
        /// </summary>
        public static AssetMesh CropPlant(CropKind crop, int stage, int variant) => Cached("crop" + (int)crop + "_" + stage + "_" + variant, () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            var rng = new System.Random((int)crop * 31 + stage * 7 + variant);
            float g = stage <= 1 ? 0.15f : stage == 2 ? 0.35f : stage == 3 ? 0.7f : 1f;
            Color green = stage >= 4 && crop == CropKind.Wheat ? new Color(0.78f, 0.68f, 0.3f) : new Color(0.36f, 0.62f, 0.24f);
            int leaf = b.Col(green), leafDark = b.Col(new Color(0.26f, 0.48f, 0.2f)), seed = b.Col(SoilDark);
            if (stage <= 1) { b.Box(new Vector3(0f, 0.02f, 0f), new Vector3(0.12f, 0.04f, 0.12f), seed); b.TriDouble(new Vector3(-0.03f, 0f, 0f), new Vector3(0.03f, 0f, 0f), new Vector3(0f, 0.08f, 0f), leaf); return b.Build("Seedling"); }
            switch (crop)
            {
                case CropKind.Wheat:
                case CropKind.Rice:
                {
                    int ear = b.Col(crop == CropKind.Wheat ? new Color(0.95f, 0.8f, 0.35f) : new Color(0.86f, 0.82f, 0.5f));
                    // Stage 74 (report 165138): lush dense 11-stalk tufts with fuller golden ears so fields look richly planted
                    for (int i = 0; i < 11; i++)
                    {
                        float a = i * 0.58f + variant * 1.1f, r = 0.05f + (i % 3) * 0.09f + (float)rng.NextDouble() * 0.06f;
                        Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        float h = (crop == CropKind.Rice ? 0.62f : 0.88f) * g * (0.85f + (float)rng.NextDouble() * 0.28f);
                        Vector3 top = p + new Vector3(Mathf.Cos(a) * 0.06f * g, h, Mathf.Sin(a) * 0.06f * g);
                        b.Beam(p, top, 0.018f, 3, i % 2 == 0 ? leaf : leafDark);
                        if (stage >= 4) b.Cylinder(top - Vector3.up * 0.03f, 0.042f, 0.022f, crop == CropKind.Rice ? 0.15f : 0.20f, 4, ear);
                    }
                    break;
                }
                case CropKind.Potato:
                case CropKind.Beet:
                {
                    int flower = b.Col(crop == CropKind.Potato ? new Color(0.92f, 0.88f, 0.98f) : new Color(0.6f, 0.15f, 0.25f));
                    for (int i = 0; i < 9; i++)
                    {
                        float a = i * Mathf.PI * 2f / 9f + variant;
                        b.TriDouble(new Vector3(0f, 0.02f, 0f), new Vector3(Mathf.Cos(a) * 0.30f * g, 0.20f * g, Mathf.Sin(a) * 0.30f * g), new Vector3(Mathf.Cos(a + 0.45f) * 0.24f * g, 0.34f * g, Mathf.Sin(a + 0.45f) * 0.24f * g), i % 2 == 0 ? leaf : leafDark);
                    }
                    if (stage >= 4)
                    {
                        if (crop == CropKind.Potato) b.Ellipsoid(new Vector3(0f, 0.38f, 0f), new Vector3(0.065f, 0.05f, 0.065f), 3, 5, flower);
                        else b.Ellipsoid(new Vector3(0f, 0.05f, 0f), new Vector3(0.12f, 0.09f, 0.12f), 3, 6, flower);
                    }
                    break;
                }
                case CropKind.Carrot:
                case CropKind.Onion:
                {
                    int root = b.Col(crop == CropKind.Carrot ? new Color(0.98f, 0.5f, 0.12f) : new Color(0.9f, 0.82f, 0.6f));
                    for (int i = 0; i < (crop == CropKind.Onion ? 6 : 10); i++)
                    {
                        float a = i * 0.68f + variant;
                        Vector3 top = new Vector3(Mathf.Cos(a) * 0.14f * g, (crop == CropKind.Onion ? 0.48f : 0.36f) * g, Mathf.Sin(a) * 0.14f * g);
                        b.Beam(Vector3.zero, top, crop == CropKind.Onion ? 0.020f : 0.012f, 3, leaf);
                    }
                    if (stage >= 4) b.Ellipsoid(new Vector3(0f, 0.04f, 0f), new Vector3(0.08f, 0.065f, 0.08f), 3, 6, root);
                    break;
                }
                case CropKind.Cabbage:
                {
                    int head = b.Col(new Color(0.62f, 0.8f, 0.45f)), outer = b.Col(new Color(0.42f, 0.66f, 0.38f));
                    float s = 0.10f + 0.21f * g;
                    b.Ellipsoid(new Vector3(0f, s * 0.6f, 0f), new Vector3(s * 1.38f, s * 0.52f, s * 1.38f), 3, 7, outer);
                    if (stage >= 3) b.Ellipsoid(new Vector3(0f, s * 0.9f, 0f), new Vector3(s * 1.05f, s * 0.88f, s * 1.05f), 4, 8, head);
                    break;
                }
                case CropKind.Grapes:   // Stage 21: a vine on a stake and a wire, bunches when it ripens
                {
                    int stake = b.Col(LogDark), grape = b.Col(new Color(0.42f, 0.16f, 0.45f));
                    b.Beam(Vector3.zero, new Vector3(0f, 1.1f, 0f), 0.025f, 4, stake);
                    b.Beam(new Vector3(-0.3f, 0.95f, 0f), new Vector3(0.3f, 0.95f, 0f), 0.01f, 3, stake);
                    for (int i = 0; i < 6; i++)
                    {
                        float x = -0.28f + i * 0.11f, y = 0.35f + 0.6f * g * ((i % 3) / 2f + 0.5f) * 0.8f;
                        b.Ellipsoid(new Vector3(x, Mathf.Min(1f, y), 0.03f * ((i & 1) * 2 - 1)), new Vector3(0.11f, 0.08f, 0.05f) * (0.5f + g * 0.6f), 2, 6, i % 2 == 0 ? leaf : leafDark);
                    }
                    if (stage >= 4)
                        for (int i = 0; i < 3; i++)
                            b.Ellipsoid(new Vector3(-0.18f + i * 0.18f, 0.72f, 0.06f), new Vector3(0.05f, 0.09f, 0.05f), 3, 6, grape);
                    break;
                }
                case CropKind.Flowers:
                {
                    Color[] petals = { new Color(0.95f, 0.3f, 0.35f), new Color(0.98f, 0.85f, 0.25f), new Color(0.6f, 0.45f, 0.95f), new Color(1f, 1f, 1f), new Color(1f, 0.55f, 0.75f) };
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 1.25f + variant * 0.7f, r = 0.05f + (float)rng.NextDouble() * 0.16f;
                        Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        float h = 0.35f * g * (0.7f + (float)rng.NextDouble() * 0.5f);
                        b.Beam(p, p + Vector3.up * h, 0.008f, 3, leaf);
                        if (stage >= 4) b.Ellipsoid(p + Vector3.up * h, new Vector3(0.05f, 0.025f, 0.05f), 2, 6, b.Col(petals[(i + variant) % petals.Length]));
                    }
                    break;
                }
            }
            return b.Build("Crop");
        });

        // ---------------------------------------------------------------- food crafts

        /// <summary>Stone windmill tower with a conical thatch cap; the sails are a separate model (they turn).</summary>
        public static AssetMesh Windmill() => Cached("windmill", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(Stone), stoneDark = b.Col(StoneDark), roof = b.Col(Thatch), roofDark = b.Col(ThatchDark), wood = b.Col(LogDark), door = b.Col(Plank), sack = b.Col(Sack);
            b.Cylinder(new Vector3(0f, -0.3f, 0f), 1.75f, 1.25f, 5.2f, 12, stone, stoneDark, 0.04f, new System.Random(3), stoneDark);
            b.Cylinder(new Vector3(0f, 4.9f, 0f), 1.45f, 0.05f, 1.9f, 12, roof, roofDark);
            b.Box(new Vector3(0f, 0.75f, 1.62f), new Vector3(0.8f, 1.5f, 0.12f), door);
            b.Box(new Vector3(0f, 3.0f, 1.45f), new Vector3(0.45f, 0.5f, 0.12f), wood);
            b.Beam(new Vector3(0f, 5.2f, 0.8f), new Vector3(0f, 5.2f, 1.7f), 0.12f, 6, wood);   // axle
            b.Cylinder(new Vector3(-1.4f, 0f, 1.2f), 0.28f, 0.24f, 0.55f, 6, sack);
            b.Cylinder(new Vector3(-1.0f, 0f, 1.6f), 0.26f, 0.22f, 0.5f, 6, sack);
            return b.Build("Windmill");
        });

        /// <summary>Four lattice sails around the hub, in the local XY plane (they turn around local Z).</summary>
        public static AssetMesh WindmillSails() => Cached("windmillsails", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int wood = b.Col(Log), cloth = b.Col(new Color(0.92f, 0.88f, 0.8f));
            b.Ellipsoid(Vector3.zero, new Vector3(0.22f, 0.22f, 0.2f), 3, 6, wood);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f), side = new Vector3(-dir.y, dir.x, 0f);
                b.Beam(Vector3.zero, dir * 3.4f, 0.06f, 4, wood);
                Vector3 p0 = dir * 0.7f, p1 = dir * 3.3f;
                b.Quad(p0, p1, p1 + side * 0.75f, p0 + side * 0.75f, cloth, -Vector3.forward);
                for (int k = 1; k < 5; k++) b.Beam(dir * (0.7f + k * 0.52f), dir * (0.7f + k * 0.52f) + side * 0.78f, 0.025f, 3, wood);
            }
            return b.Build("Sails");
        });

        static void SmallHouse(MeshBuilder b, float w, float d, float wallH, int wall, int beam, int roof, int roofDark)
        {
            b.Box(new Vector3(0f, wallH * 0.5f, 0f), new Vector3(w, wallH, d), wall, beam);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    b.Box(new Vector3(x * w * 0.5f, wallH * 0.5f, z * d * 0.5f), new Vector3(0.16f, wallH + 0.02f, 0.16f), beam);
            Vector3 inside = new Vector3(0f, wallH + 0.4f, 0f);
            float rx = w * 0.5f + 0.35f, rz = d * 0.5f + 0.35f, top = wallH + d * 0.45f;
            b.Quad(new Vector3(-rx, wallH - 0.1f, -rz), new Vector3(rx, wallH - 0.1f, -rz), new Vector3(rx, top, 0f), new Vector3(-rx, top, 0f), roof, inside);
            b.Quad(new Vector3(-rx, wallH - 0.1f, rz), new Vector3(rx, wallH - 0.1f, rz), new Vector3(rx, top, 0f), new Vector3(-rx, top, 0f), roofDark, inside);
            b.TriDouble(new Vector3(-w * 0.5f, wallH, -d * 0.5f), new Vector3(-w * 0.5f, wallH, d * 0.5f), new Vector3(-w * 0.5f, top - 0.1f, 0f), wall);
            b.TriDouble(new Vector3(w * 0.5f, wallH, -d * 0.5f), new Vector3(w * 0.5f, wallH, d * 0.5f), new Vector3(w * 0.5f, top - 0.1f, 0f), wall);
        }

        /// <summary>Whitewashed bakery with a red tile roof, a brick oven with a glowing mouth, a chimney and bread on a table.</summary>
        public static AssetMesh Bakery() => Cached("bakery", () =>
        {
            // Stage 81: Clean, symmetrical medieval European half-timbered bakery with stone plinth, built-in side brick oven, tiled gable roof, warm windows & bread stall!
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(Stone), stoneDark = b.Col(StoneDark);
            int wall = b.Col(new Color(0.92f, 0.88f, 0.78f)), beam = b.Col(LogDark);
            int roof = b.Col(RoofRed), roofDark = b.Col(RoofRedDark);
            int brick = b.Col(new Color(0.68f, 0.34f, 0.24f)), brickDark = b.Col(new Color(0.48f, 0.23f, 0.17f));
            int fire = b.Col(new Color(1f, 0.58f, 0.14f), 0.1f, 2.8f);
            int glass = b.Col(new Color(0.98f, 0.84f, 0.44f), 0.2f, 1.1f);
            int bread = b.Col(new Color(0.84f, 0.56f, 0.24f)), plank = b.Col(Plank), awning = b.Col(new Color(0.82f, 0.32f, 0.22f));

            // Level stone foundation & main half-timbered hall
            b.Box(new Vector3(0f, 0.18f, 0f), new Vector3(4.5f, 0.36f, 3.6f), stoneDark);
            b.Box(new Vector3(0f, 1.38f, 0f), new Vector3(4.1f, 2.10f, 3.2f), wall);
            // Corner & mid timber framing posts
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    b.Box(new Vector3(x * 2.02f, 1.38f, z * 1.58f), new Vector3(0.18f, 2.12f, 0.18f), beam);
            b.Box(new Vector3(0f, 2.38f, 1.60f), new Vector3(4.18f, 0.16f, 0.14f), beam);
            b.Box(new Vector3(0f, 2.38f, -1.60f), new Vector3(4.18f, 0.16f, 0.14f), beam);
            // Crisp symmetrical gable roof (aligned cleanly over the walls)
            AddGableRoof(b, 4.55f, 3.70f, 2.42f, 3.75f, roof, roofDark, wall, 0f, 0f);
            // Tall sturdy brick chimney on the right side
            b.Box(new Vector3(1.55f, 3.25f, -0.45f), new Vector3(0.68f, 2.45f, 0.68f), brick);
            b.Box(new Vector3(1.55f, 4.52f, -0.45f), new Vector3(0.82f, 0.16f, 0.82f), brickDark);
            // Center wooden arched door + warm bakery windows with shutters
            b.Box(new Vector3(0f, 1.08f, 1.62f), new Vector3(0.92f, 1.48f, 0.10f), plank);
            b.Box(new Vector3(0f, 1.84f, 1.63f), new Vector3(1.06f, 0.12f, 0.12f), beam);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                b.Box(new Vector3(sx * 1.28f, 1.45f, 1.62f), new Vector3(0.68f, 0.64f, 0.08f), glass);
                b.Box(new Vector3(sx * 1.28f, 1.08f, 1.65f), new Vector3(0.78f, 0.10f, 0.14f), beam);
            }
            // Built-in side brick bread oven integrated cleanly into the right wall (no floating egg!)
            b.Box(new Vector3(2.22f, 0.65f, 0.45f), new Vector3(0.78f, 0.68f, 1.15f), stone);
            b.Ellipsoid(new Vector3(2.22f, 1.05f, 0.45f), new Vector3(0.46f, 0.48f, 0.56f), 8, 10, brick);
            b.Box(new Vector3(2.22f, 1.02f, 0.98f), new Vector3(0.42f, 0.36f, 0.10f), fire);
            // Front bread display counter under a tidy red awning on the left side
            b.Box(new Vector3(-1.22f, 0.55f, 2.02f), new Vector3(1.38f, 0.62f, 0.58f), plank);
            b.Box(new Vector3(-1.22f, 0.88f, 2.02f), new Vector3(1.48f, 0.08f, 0.66f), beam);
            b.Box(new Vector3(-1.22f, 2.08f, 1.98f), new Vector3(1.56f, 0.10f, 0.78f), awning);
            for (int i = 0; i < 4; i++)
                b.Ellipsoid(new Vector3(-1.68f + i * 0.31f, 0.99f, 2.02f), new Vector3(0.12f, 0.07f, 0.18f), 5, 7, bread);
            return b.Build("Bakery");
        });

        /// <summary>Dairy: timber house with a cheese rack (yellow wheels) and milk churns at the door.</summary>
        public static AssetMesh Dairy() => Cached("dairy", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int wall = b.Col(Log), beam = b.Col(LogDark), roof = b.Col(Thatch), roofDark = b.Col(ThatchDark), cheese = b.Col(new Color(0.98f, 0.82f, 0.32f)), churn = b.Col(new Color(0.72f, 0.74f, 0.76f), 0.5f), shelf = b.Col(Plank);
            SmallHouse(b, 4f, 3f, 2.1f, wall, beam, roof, roofDark);
            b.Box(new Vector3(0f, 0.9f, 1.55f), new Vector3(0.9f, 1.8f, 0.1f), shelf);
            for (int lvl = 0; lvl < 3; lvl++)
            {
                b.Box(new Vector3(-1.4f, 0.35f + lvl * 0.45f, 2.05f), new Vector3(1.2f, 0.05f, 0.5f), shelf);
                for (int i = 0; i < 3; i++) b.Cylinder(new Vector3(-1.8f + i * 0.4f, 0.38f + lvl * 0.45f, 2.05f), 0.17f, 0.17f, 0.14f, 8, cheese);
            }
            for (int i = 0; i < 3; i++) b.Cylinder(new Vector3(1.0f + i * 0.4f, 0f, 2.0f), 0.16f, 0.12f, 0.6f, 8, churn);
            return b.Build("Dairy");
        });

        /// <summary>Small log smokehouse with a smoke vent, hanging hams and fish on a rack outside.</summary>
        public static AssetMesh Smokehouse() => Cached("smokehouse", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int wall = b.Col(LogDark), beam = b.Col(new Color(0.3f, 0.2f, 0.12f)), roof = b.Col(new Color(0.35f, 0.3f, 0.26f)), roofDark = b.Col(new Color(0.28f, 0.24f, 0.2f));
            int ham = b.Col(new Color(0.65f, 0.3f, 0.22f)), fish = b.Col(new Color(0.75f, 0.6f, 0.35f)), rack = b.Col(Log);
            SmallHouse(b, 2.6f, 2.4f, 1.9f, wall, beam, roof, roofDark);
            b.Box(new Vector3(0f, 3.1f, 0f), new Vector3(0.5f, 0.5f, 0.5f), beam);
            // Stage 73 (report 174244): proper framed wooden entrance door + stone doorstep on the front (+Z) wall
            int doorWood = b.Col(Door), stepStone = b.Col(StoneDark), iron = b.Col(Iron, 0.5f);
            b.Box(new Vector3(-0.48f, 0.08f, 1.32f), new Vector3(0.95f, 0.16f, 0.42f), stepStone);
            b.Box(new Vector3(-0.48f, 0.80f, 1.22f), new Vector3(0.84f, 1.48f, 0.08f), beam);
            b.Box(new Vector3(-0.48f, 0.78f, 1.25f), new Vector3(0.70f, 1.36f, 0.07f), doorWood);
            b.Box(new Vector3(-0.22f, 0.78f, 1.30f), new Vector3(0.06f, 0.12f, 0.05f), iron);
            // Drying rack neatly beside the door on the right front
            b.Beam(new Vector3(0.28f, 0f, 1.65f), new Vector3(0.28f, 1.55f, 1.65f), 0.05f, 4, rack);
            b.Beam(new Vector3(1.32f, 0f, 1.65f), new Vector3(1.32f, 1.55f, 1.65f), 0.05f, 4, rack);
            b.Beam(new Vector3(0.28f, 1.50f, 1.65f), new Vector3(1.32f, 1.50f, 1.65f), 0.04f, 4, rack);
            for (int i = 0; i < 4; i++)
            {
                float x = 0.45f + i * 0.24f;
                if (i % 2 == 0) b.Ellipsoid(new Vector3(x, 1.18f, 1.65f), new Vector3(0.11f, 0.22f, 0.10f), 3, 6, ham);
                else b.Ellipsoid(new Vector3(x, 1.20f, 1.65f), new Vector3(0.05f, 0.22f, 0.03f), 3, 5, fish);
            }
            return b.Build("Smokehouse");
        });

        /// <summary>Stage 88: Rich Ukrainian folk Apiary — woven wattle fence with gate, wildflower meadow, 6 gabled painted beehives, honey-extraction shelter & golden honey jars.</summary>
        public static AssetMesh Apiary() => Cached("apiary", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int grass = b.Col(new Color(0.34f, 0.56f, 0.24f));
            int grassDark = b.Col(new Color(0.26f, 0.45f, 0.19f));
            int wattle = b.Col(new Color(0.50f, 0.36f, 0.20f));
            int post = b.Col(LogDark);
            int stand = b.Col(Log);
            int roofWood = b.Col(new Color(0.46f, 0.26f, 0.16f));
            int roofSlate = b.Col(new Color(0.32f, 0.36f, 0.40f));
            int thatch = b.Col(Thatch);
            int honey = b.Col(new Color(0.96f, 0.72f, 0.14f), 0.75f, 0.18f);
            int flowerY = b.Col(new Color(0.98f, 0.84f, 0.22f));
            int flowerP = b.Col(new Color(0.68f, 0.44f, 0.88f));
            int flowerW = b.Col(new Color(0.96f, 0.95f, 0.90f));
            Color[] paint = {
                new Color(0.96f, 0.80f, 0.28f),
                new Color(0.38f, 0.62f, 0.88f),
                new Color(0.93f, 0.91f, 0.84f),
                new Color(0.56f, 0.76f, 0.38f),
                new Color(0.92f, 0.58f, 0.34f),
                new Color(0.76f, 0.66f, 0.88f)
            };

            // Lush meadow base with stone footpath
            b.Box(new Vector3(0f, -0.14f, 0f), new Vector3(6.2f, 0.30f, 5.0f), grassDark, grass);
            int pathCol = b.Col(new Color(0.58f, 0.50f, 0.36f));
            for (int st = 0; st < 4; st++)
                b.Cylinder(new Vector3(0f, 0.02f, 2.2f - st * 0.65f), 0.32f, 0.30f, 0.05f, 7, pathCol);

            // 6 detailed gabled cottage-roof beehives on 4-legged wooden stands
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = HivePos(i);
                int body = b.Col(paint[i % paint.Length]);
                int rCol = (i % 2 == 0) ? roofWood : roofSlate;
                // 4 corner stand legs + base tray
                for (int lx = -1; lx <= 1; lx += 2)
                    for (int lz = -1; lz <= 1; lz += 2)
                        b.Box(p + new Vector3(lx * 0.22f, 0.18f, lz * 0.22f), new Vector3(0.08f, 0.38f, 0.08f), post);
                b.Box(p + new Vector3(0f, 0.38f, 0f), new Vector3(0.68f, 0.06f, 0.68f), stand);
                // Painted hive box with brood & honey super bands
                b.Box(p + new Vector3(0f, 0.66f, 0f), new Vector3(0.60f, 0.50f, 0.58f), body);
                b.Box(p + new Vector3(0f, 0.96f, 0f), new Vector3(0.64f, 0.16f, 0.62f), body);
                b.Box(p + new Vector3(0f, 0.88f, 0f), new Vector3(0.65f, 0.04f, 0.63f), post);
                // Landing board & dark bee entrance slit
                b.Box(p + new Vector3(0f, 0.44f, 0.34f), new Vector3(0.38f, 0.04f, 0.14f), stand);
                b.Box(p + new Vector3(0f, 0.50f, 0.30f), new Vector3(0.28f, 0.05f, 0.04f), post);
                // Proper pitched gable mini-roof on each hive
                Vector3 hiIn = p + new Vector3(0f, 1.15f, 0f);
                b.Quad(p + new Vector3(-0.40f, 1.04f, -0.38f), p + new Vector3(0.40f, 1.04f, -0.38f), p + new Vector3(0.40f, 1.28f, 0f), p + new Vector3(-0.40f, 1.28f, 0f), rCol, hiIn);
                b.Quad(p + new Vector3(-0.40f, 1.04f, 0.38f), p + new Vector3(0.40f, 1.04f, 0.38f), p + new Vector3(0.40f, 1.28f, 0f), p + new Vector3(-0.40f, 1.28f, 0f), rCol, hiIn);
                b.Tri(p + new Vector3(-0.32f, 1.04f, -0.30f), p + new Vector3(-0.32f, 1.04f, 0.30f), p + new Vector3(-0.32f, 1.26f, 0f), body, hiIn);
                b.Tri(p + new Vector3(0.32f, 1.04f, -0.30f), p + new Vector3(0.32f, 1.04f, 0.30f), p + new Vector3(0.32f, 1.26f, 0f), body, hiIn);
            }

            // Simple wooden beekeeper bench + clay honey pots on a tree stump (no bulky stall/kiosk!)
            b.Box(new Vector3(2.15f, 0.42f, 1.45f), new Vector3(1.10f, 0.08f, 0.36f), stand);
            b.Box(new Vector3(1.72f, 0.21f, 1.45f), new Vector3(0.09f, 0.42f, 0.28f), post);
            b.Box(new Vector3(2.58f, 0.21f, 1.45f), new Vector3(0.09f, 0.42f, 0.28f), post);
            b.Cylinder(new Vector3(2.25f, 0.0f, 0.35f), 0.30f, 0.26f, 0.48f, 8, post);
            b.Cylinder(new Vector3(2.18f, 0.48f, 0.32f), 0.11f, 0.09f, 0.24f, 8, honey);
            b.Cylinder(new Vector3(2.38f, 0.48f, 0.44f), 0.09f, 0.08f, 0.20f, 8, honey);

            // Woven wattle fence on all 4 sides with front opening & archway posts
            for (int i = 0; i <= 10; i++)
            {
                float tx = -3.0f + i * 0.6f;
                b.Beam(new Vector3(tx, 0f, -2.4f), new Vector3(tx, 0.72f, -2.4f), 0.045f, 5, post);
                if (Mathf.Abs(tx) > 0.65f)
                    b.Beam(new Vector3(tx, 0f, 2.4f), new Vector3(tx, 0.72f, 2.4f), 0.045f, 5, post);
            }
            for (int i = 1; i < 8; i++)
            {
                float tz = -2.4f + i * 0.6f;
                b.Beam(new Vector3(-3.0f, 0f, tz), new Vector3(-3.0f, 0.72f, tz), 0.045f, 5, post);
                b.Beam(new Vector3(3.0f, 0f, tz), new Vector3(3.0f, 0.72f, tz), 0.045f, 5, post);
            }
            for (int rail = 0; rail < 2; rail++)
            {
                float ry = 0.28f + rail * 0.30f;
                b.Box(new Vector3(0f, ry, -2.4f), new Vector3(6.05f, 0.08f, 0.06f), wattle);
                b.Box(new Vector3(-1.85f, ry, 2.4f), new Vector3(2.35f, 0.08f, 0.06f), wattle);
                b.Box(new Vector3(1.85f, ry, 2.4f), new Vector3(2.35f, 0.08f, 0.06f), wattle);
                b.Box(new Vector3(-3.0f, ry, 0f), new Vector3(0.06f, 0.08f, 4.85f), wattle);
                b.Box(new Vector3(3.0f, ry, 0f), new Vector3(0.06f, 0.08f, 4.85f), wattle);
            }
            // Front gate posts with decorative pitched arch beam
            b.Beam(new Vector3(-0.68f, 0f, 2.4f), new Vector3(-0.68f, 1.35f, 2.4f), 0.07f, 5, post);
            b.Beam(new Vector3(0.68f, 0f, 2.4f), new Vector3(0.68f, 1.35f, 2.4f), 0.07f, 5, post);
            b.Box(new Vector3(0f, 1.40f, 2.4f), new Vector3(1.62f, 0.12f, 0.18f), roofWood);

            // Colorful meadow flower clusters inside the apiary
            Vector3[] flPos = {
                new Vector3(-2.55f, 0.10f, 1.85f), new Vector3(-1.85f, 0.10f, 1.95f),
                new Vector3(-2.55f, 0.10f, -1.85f), new Vector3(1.45f, 0.10f, -1.90f),
                new Vector3(0.85f, 0.10f, 1.80f), new Vector3(-0.60f, 0.10f, -1.85f)
            };
            for (int f = 0; f < flPos.Length; f++)
            {
                int fc = (f % 3 == 0) ? flowerY : (f % 3 == 1) ? flowerP : flowerW;
                b.Ellipsoid(flPos[f], new Vector3(0.28f, 0.10f, 0.24f), 2, 6, grassDark);
                b.Ellipsoid(flPos[f] + new Vector3(0.06f, 0.09f, 0.04f), new Vector3(0.11f, 0.07f, 0.11f), 2, 5, fc);
                b.Ellipsoid(flPos[f] + new Vector3(-0.10f, 0.08f, -0.05f), new Vector3(0.09f, 0.06f, 0.09f), 2, 5, flowerY);
            }
            return b.Build("Apiary");
        });

        /// <summary>Stage 88 R3: Clean, harmonious classic European Watermill — dressed stone lower story, warm timber-framed upper story, classic pitched tile roof, porch, flume & smooth 20-spoke wheel (axle at X=2.75, Y=1.30).</summary>
        public static AssetMesh Watermill() => Cached("watermill", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(new Color(0.64f, 0.61f, 0.56f));
            int stoneDark = b.Col(new Color(0.45f, 0.43f, 0.40f));
            int plaster = b.Col(new Color(0.93f, 0.89f, 0.80f));
            int beam = b.Col(LogDark);
            int plank = b.Col(Plank);
            int roof = b.Col(new Color(0.62f, 0.28f, 0.18f));
            int roofDark = b.Col(new Color(0.46f, 0.20f, 0.13f));
            int door = b.Col(new Color(0.36f, 0.22f, 0.12f));
            int glow = b.Col(new Color(1.0f, 0.85f, 0.46f), 0.12f, 1.15f);
            int water = b.Col(new Color(0.24f, 0.58f, 0.84f), 0.85f, 0.18f);
            int sack = b.Col(Sack);
            int iron = b.Col(new Color(0.24f, 0.26f, 0.30f), 0.55f);

            // Clean stone riverside foundation & flowing water channel under the wheel
            b.Box(new Vector3(-0.15f, 0.16f, 0f), new Vector3(4.65f, 0.42f, 4.10f), stoneDark, stone);
            b.Box(new Vector3(2.80f, 0.04f, 0f), new Vector3(1.30f, 0.10f, 4.30f), water);

            // Ground stone mill floor + slightly overhanging warm timber-framed upper loft (clean, classic proportions!)
            b.Box(new Vector3(-0.15f, 0.96f, 0f), new Vector3(4.15f, 1.32f, 3.45f), stone, stoneDark);
            b.Box(new Vector3(-0.15f, 2.34f, 0f), new Vector3(4.32f, 1.46f, 3.62f), plaster);
            b.Box(new Vector3(-0.15f, 1.62f, 0f), new Vector3(4.44f, 0.14f, 3.74f), beam);
            for (int sx = -1; sx <= 1; sx++)
            {
                b.Box(new Vector3(-0.15f + sx * 2.08f, 2.34f, 1.82f), new Vector3(0.14f, 1.48f, 0.08f), beam);
                b.Box(new Vector3(-0.15f + sx * 2.08f, 2.34f, -1.82f), new Vector3(0.14f, 1.48f, 0.08f), beam);
            }
            for (int sz = -1; sz <= 1; sz++)
            {
                b.Box(new Vector3(-2.32f, 2.34f, sz * 1.72f), new Vector3(0.08f, 1.48f, 0.14f), beam);
                b.Box(new Vector3(2.02f, 2.34f, sz * 1.72f), new Vector3(0.08f, 1.48f, 0.14f), beam);
            }

            // Crisp symmetrical steep terracotta gable roof + neat brick chimney
            Vector3 mIn = new Vector3(-0.15f, 3.5f, 0f);
            b.Quad(new Vector3(-2.58f, 3.04f, -2.14f), new Vector3(2.28f, 3.04f, -2.14f), new Vector3(2.28f, 4.72f, 0f), new Vector3(-2.58f, 4.72f, 0f), roof, mIn);
            b.Quad(new Vector3(-2.58f, 3.04f, 2.14f), new Vector3(2.28f, 3.04f, 2.14f), new Vector3(2.28f, 4.72f, 0f), new Vector3(-2.58f, 4.72f, 0f), roofDark, mIn);
            b.Tri(new Vector3(-2.31f, 3.06f, -1.81f), new Vector3(-2.31f, 3.06f, 1.81f), new Vector3(-2.31f, 4.68f, 0f), plaster, mIn);
            b.Tri(new Vector3(2.01f, 3.06f, -1.81f), new Vector3(2.01f, 3.06f, 1.81f), new Vector3(2.01f, 4.68f, 0f), plaster, mIn);
            b.Box(new Vector3(-0.15f, 4.75f, 0f), new Vector3(4.90f, 0.12f, 0.14f), roofDark);
            b.Box(new Vector3(-1.35f, 4.25f, -0.75f), new Vector3(0.52f, 1.35f, 0.52f), stoneDark, stone);

            // Front arched oak doorway + neat small canopy + warm glowing windows on all 4 sides
            b.Box(new Vector3(-0.15f, 0.98f, 1.76f), new Vector3(1.06f, 1.50f, 0.10f), beam);
            b.Box(new Vector3(-0.15f, 0.95f, 1.80f), new Vector3(0.86f, 1.38f, 0.06f), door);
            b.Box(new Vector3(-0.15f, 1.80f, 2.02f), new Vector3(1.36f, 0.10f, 0.56f), roofDark);
            foreach (float wx in new[] { -1.35f, 1.05f })
            {
                b.Box(new Vector3(wx, 2.34f, 1.83f), new Vector3(0.68f, 0.72f, 0.08f), beam);
                b.Box(new Vector3(wx, 2.34f, 1.86f), new Vector3(0.52f, 0.56f, 0.05f), glow);
                b.Box(new Vector3(wx, 2.34f, -1.83f), new Vector3(0.68f, 0.72f, 0.08f), beam);
                b.Box(new Vector3(wx, 2.34f, -1.86f), new Vector3(0.52f, 0.56f, 0.05f), glow);
            }
            b.Box(new Vector3(-2.33f, 2.34f, 0f), new Vector3(0.08f, 0.76f, 0.82f), beam);
            b.Box(new Vector3(-2.36f, 2.34f, 0f), new Vector3(0.05f, 0.60f, 0.66f), glow);

            // Iron wheel axle (X=2.75, Y=1.30) + flour sacks (no blue overhead chute above the wheel!)
            b.Beam(new Vector3(1.90f, 1.30f, 0f), new Vector3(2.82f, 1.30f, 0f), 0.12f, 8, iron);
            b.Cylinder(new Vector3(-1.55f, 0.36f, 1.98f), 0.26f, 0.21f, 0.52f, 7, sack);
            b.Cylinder(new Vector3(-1.12f, 0.36f, 2.04f), 0.24f, 0.20f, 0.48f, 7, sack);
            return b.Build("Watermill");
        });

        /// <summary>Stage 88 R3: Smooth, crisp 20-segment wooden paddle wheel with iron hub & neat wide paddles (turns around local Z).</summary>
        public static AssetMesh WaterWheel() => Cached("waterwheel", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int wood = b.Col(new Color(0.54f, 0.35f, 0.18f));
            int dark = b.Col(LogDark);
            int iron = b.Col(new Color(0.24f, 0.26f, 0.30f), 0.55f);
            const int N = 20;
            // Smooth 20-segment double wooden rim
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < N; i++)
                {
                    float a0 = i * Mathf.PI * 2f / N, a1 = (i + 1) * Mathf.PI * 2f / N;
                    float mid = (a0 + a1) * 0.5f;
                    Vector3 p = new Vector3(Mathf.Cos(mid) * 1.24f, Mathf.Sin(mid) * 1.24f, side * 0.24f);
                    b.SetTRS(p, Quaternion.Euler(0f, 0f, mid * Mathf.Rad2Deg), Vector3.one);
                    b.Box(Vector3.zero, new Vector3(0.14f, 0.42f, 0.08f), dark);
                    b.ResetTransform();
                }
            // 8 clean radial spokes
            for (int i = 0; i < 4; i++)
            {
                float deg = i * 45f;
                b.SetTRS(Vector3.zero, Quaternion.Euler(0f, 0f, deg), Vector3.one);
                b.Box(Vector3.zero, new Vector3(2.42f, 0.09f, 0.14f), dark);
                b.ResetTransform();
            }
            // 16 clean wide wooden paddle buckets between the two rims
            for (int i = 0; i < 16; i++)
            {
                float deg = i * (360f / 16f);
                float rad = deg * Mathf.Deg2Rad;
                Vector3 r = new Vector3(Mathf.Cos(rad) * 1.28f, Mathf.Sin(rad) * 1.28f, 0f);
                b.SetTRS(r, Quaternion.Euler(0f, 0f, deg), Vector3.one);
                b.Box(Vector3.zero, new Vector3(0.32f, 0.07f, 0.56f), wood);
                b.ResetTransform();
            }
            // Crisp iron-banded central hub
            b.SetTRS(Vector3.zero, Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            b.Cylinder(new Vector3(0f, -0.30f, 0f), 0.24f, 0.24f, 0.60f, 12, iron);
            b.ResetTransform();
            return b.Build("WaterWheel");
        });

        /// <summary>Stage 88: Rich Vineyard Estate Winery — stone cellar base, half-timbered upper house, vine-draped grape pergola with purple clusters, heavy screw-beam wine press & tiered oak barrel rack.</summary>
        public static AssetMesh Winery() => Cached("winery", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(Stone);
            int stoneDark = b.Col(new Color(0.45f, 0.43f, 0.40f));
            int wall = b.Col(new Color(0.94f, 0.89f, 0.78f));
            int beam = b.Col(LogDark);
            int plank = b.Col(Plank);
            int roof = b.Col(RoofRed);
            int roofDark = b.Col(RoofRedDark);
            int barrel = b.Col(new Color(0.50f, 0.32f, 0.17f));
            int hoop = b.Col(new Color(0.24f, 0.25f, 0.28f), 0.5f);
            int vat = b.Col(Log);
            int must = b.Col(new Color(0.42f, 0.08f, 0.26f), 0.5f);
            int vine = b.Col(new Color(0.24f, 0.52f, 0.20f));
            int grape = b.Col(new Color(0.42f, 0.14f, 0.48f));
            int glow = b.Col(new Color(0.98f, 0.82f, 0.44f), 0.15f, 1.1f);
            int door = b.Col(new Color(0.36f, 0.21f, 0.11f));

            // Stone courtyard plinth
            b.Box(new Vector3(0f, -0.06f, 0.35f), new Vector3(5.6f, 0.36f, 4.9f), stoneDark, stone);

            // Stone cellar lower story + warm cream timber-framed upper story
            b.Box(new Vector3(0f, 0.62f, -0.35f), new Vector3(4.5f, 1.08f, 3.25f), stone);
            b.Box(new Vector3(0f, 1.85f, -0.35f), new Vector3(4.4f, 1.42f, 3.15f), wall);
            b.Box(new Vector3(0f, 1.16f, -0.35f), new Vector3(4.56f, 0.12f, 3.30f), beam);
            for (int sx = -2; sx <= 2; sx++)
            {
                b.Box(new Vector3(sx * 1.06f, 1.85f, 1.24f), new Vector3(0.12f, 1.44f, 0.08f), beam);
                b.Box(new Vector3(sx * 1.06f, 1.85f, -1.94f), new Vector3(0.12f, 1.44f, 0.08f), beam);
            }
            // Terracotta gable roof + brick chimney
            Vector3 inside = new Vector3(0f, 2.85f, -0.35f);
            b.Quad(new Vector3(-2.55f, 2.52f, -2.20f), new Vector3(2.55f, 2.52f, -2.20f), new Vector3(2.55f, 3.95f, -0.35f), new Vector3(-2.55f, 3.95f, -0.35f), roof, inside);
            b.Quad(new Vector3(-2.55f, 2.52f, 1.50f), new Vector3(2.55f, 2.52f, 1.50f), new Vector3(2.55f, 3.95f, -0.35f), new Vector3(-2.55f, 3.95f, -0.35f), roofDark, inside);
            b.Tri(new Vector3(-2.20f, 2.54f, -1.92f), new Vector3(-2.20f, 2.54f, 1.22f), new Vector3(-2.20f, 3.90f, -0.35f), wall, inside);
            b.Tri(new Vector3(2.20f, 2.54f, -1.92f), new Vector3(2.20f, 2.54f, 1.22f), new Vector3(2.20f, 3.90f, -0.35f), wall, inside);
            b.Box(new Vector3(1.45f, 3.55f, -0.95f), new Vector3(0.52f, 1.45f, 0.52f), stoneDark, stone);

            // Arched cellar doorway & warm lit shuttered windows on all 4 facades
            b.Box(new Vector3(0f, 0.92f, 1.28f), new Vector3(1.16f, 1.62f, 0.12f), stoneDark);
            b.Box(new Vector3(0f, 0.88f, 1.32f), new Vector3(0.92f, 1.46f, 0.08f), door);
            foreach (float wx in new[] { -1.38f, 1.38f })
            {
                b.Box(new Vector3(wx, 1.85f, 1.24f), new Vector3(0.68f, 0.68f, 0.08f), beam);
                b.Box(new Vector3(wx, 1.85f, 1.27f), new Vector3(0.52f, 0.52f, 0.05f), glow);
                b.Box(new Vector3(wx, 1.85f, -1.94f), new Vector3(0.68f, 0.68f, 0.08f), beam);
                b.Box(new Vector3(wx, 1.85f, -1.97f), new Vector3(0.52f, 0.52f, 0.05f), glow);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(new Vector3(side * 2.22f, 1.85f, -0.35f), new Vector3(0.08f, 0.72f, 0.78f), beam);
                b.Box(new Vector3(side * 2.25f, 1.85f, -0.35f), new Vector3(0.05f, 0.56f, 0.62f), glow);
            }

            // Lush timber grapevine pergola extending over the front courtyard
            for (int px = -1; px <= 1; px += 2)
                b.Beam(new Vector3(px * 2.15f, 0.12f, 2.52f), new Vector3(px * 2.15f, 2.12f, 2.52f), 0.08f, 5, beam);
            b.Box(new Vector3(0f, 2.14f, 2.52f), new Vector3(4.55f, 0.12f, 0.14f), beam);
            for (int r = -3; r <= 3; r++)
                b.Box(new Vector3(r * 0.66f, 2.22f, 1.92f), new Vector3(0.09f, 0.08f, 1.38f), plank);
            // Draped green grape leaves & hanging purple grape clusters along the pergola
            for (int v = -3; v <= 3; v++)
            {
                float vx = v * 0.62f;
                b.Ellipsoid(new Vector3(vx, 2.34f, 2.15f + (v % 2) * 0.22f), new Vector3(0.42f, 0.16f, 0.45f), 2, 6, vine);
                if (v % 2 == 0)
                    b.Ellipsoid(new Vector3(vx, 2.02f, 2.35f), new Vector3(0.11f, 0.18f, 0.11f), 2, 5, grape);
            }

            // Heavy wooden screw-beam wine press on front-left with grape vat
            b.Cylinder(new Vector3(-1.42f, 0.12f, 2.02f), 0.62f, 0.66f, 0.68f, 10, vat);
            b.Cylinder(new Vector3(-1.42f, 0.78f, 2.02f), 0.56f, 0.56f, 0.05f, 10, must);
            b.Beam(new Vector3(-2.08f, 0.12f, 2.02f), new Vector3(-2.08f, 1.72f, 2.02f), 0.07f, 5, beam);
            b.Beam(new Vector3(-0.76f, 0.12f, 2.02f), new Vector3(-0.76f, 1.72f, 2.02f), 0.07f, 5, beam);
            b.Box(new Vector3(-1.42f, 1.66f, 2.02f), new Vector3(1.52f, 0.16f, 0.18f), beam);
            b.Cylinder(new Vector3(-1.42f, 0.80f, 2.02f), 0.08f, 0.08f, 1.05f, 7, hoop);
            b.Box(new Vector3(-1.42f, 1.32f, 2.02f), new Vector3(0.85f, 0.07f, 0.07f), hoop);

            // Tiered pyramid of 5 oak wine barrels on wooden cradle rack on front-right
            b.Box(new Vector3(1.38f, 0.18f, 2.05f), new Vector3(1.75f, 0.14f, 0.85f), beam);
            Vector3[] bPos = {
                new Vector3(0.80f, 0.48f, 2.05f), new Vector3(1.38f, 0.48f, 2.05f), new Vector3(1.96f, 0.48f, 2.05f),
                new Vector3(1.09f, 0.96f, 2.05f), new Vector3(1.67f, 0.96f, 2.05f)
            };
            for (int i = 0; i < bPos.Length; i++)
            {
                b.SetTRS(bPos[i], Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                b.Cylinder(new Vector3(0f, -0.36f, 0f), 0.27f, 0.27f, 0.72f, 9, barrel);
                b.Cylinder(new Vector3(0f, -0.24f, 0f), 0.285f, 0.285f, 0.05f, 9, hoop);
                b.Cylinder(new Vector3(0f, 0.20f, 0f), 0.285f, 0.285f, 0.05f, 9, hoop);
                b.ResetTransform();
            }
            return b.Build("Winery");
        });

        /// <summary>Hive positions in the apiary model (bees fly out of them).</summary>
        public static Vector3 HivePos(int i) => new Vector3(-2.1f + (i % 3) * 1.6f, 0f, i < 3 ? -1.0f : 0.6f);

        /// <summary>Stage 88: Rich Drying Shed & Pantry — stone plinth, covered timber drying veranda with shingled roof, multi-tier fruit drying racks, hanging herb/garlic braids, wooden barrels & jam shelf.</summary>
        public static AssetMesh Pantry() => Cached("pantry", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(Stone);
            int wall = b.Col(Whitewash);
            int beam = b.Col(LogDark);
            int plank = b.Col(Plank);
            int roof = b.Col(new Color(0.70f, 0.54f, 0.26f));
            int roofDark = b.Col(new Color(0.52f, 0.39f, 0.18f));
            int doorCol = b.Col(new Color(0.38f, 0.23f, 0.12f));
            int winGlow = b.Col(new Color(0.98f, 0.82f, 0.44f), 0.1f, 0.95f);
            int apple = b.Col(new Color(0.86f, 0.26f, 0.18f));
            int pear = b.Col(new Color(0.92f, 0.80f, 0.24f));
            int plum = b.Col(new Color(0.44f, 0.18f, 0.48f));
            int herb = b.Col(new Color(0.30f, 0.54f, 0.22f));
            int jar = b.Col(new Color(0.62f, 0.14f, 0.24f), 0.65f);
            int lid = b.Col(new Color(0.94f, 0.90f, 0.80f));

            // Stone foundation extending under the front drying veranda
            b.Box(new Vector3(0f, -0.06f, 0.30f), new Vector3(4.5f, 0.36f, 4.2f), stone);
            // Main whitewashed cottage body with timber corner posts & stone chimney
            b.Box(new Vector3(0f, 1.08f, -0.35f), new Vector3(3.85f, 1.98f, 2.75f), wall);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Box(new Vector3(sx * 1.90f, 1.08f, -0.35f + sz * 1.36f), new Vector3(0.18f, 2.02f, 0.18f), beam);
            // Main steep gable roof
            Vector3 inside = new Vector3(0f, 2.4f, -0.35f);
            b.Quad(new Vector3(-2.22f, 2.02f, -1.96f), new Vector3(2.22f, 2.02f, -1.96f), new Vector3(2.22f, 3.35f, -0.35f), new Vector3(-2.22f, 3.35f, -0.35f), roof, inside);
            b.Quad(new Vector3(-2.22f, 2.02f, 1.26f), new Vector3(2.22f, 2.02f, 1.26f), new Vector3(2.22f, 3.35f, -0.35f), new Vector3(-2.22f, 3.35f, -0.35f), roofDark, inside);
            b.Tri(new Vector3(-1.92f, 2.04f, -1.72f), new Vector3(-1.92f, 2.04f, 1.02f), new Vector3(-1.92f, 3.30f, -0.35f), wall, inside);
            b.Tri(new Vector3(1.92f, 2.04f, -1.72f), new Vector3(1.92f, 2.04f, 1.02f), new Vector3(1.92f, 3.30f, -0.35f), wall, inside);
            b.Box(new Vector3(-1.15f, 3.05f, -0.85f), new Vector3(0.48f, 1.35f, 0.48f), stone);

            // Covered front drying veranda (lean-to roof + 3 timber posts + hanging herb bundles!)
            b.Quad(new Vector3(-2.15f, 1.88f, 1.02f), new Vector3(2.15f, 1.88f, 1.02f), new Vector3(2.15f, 1.56f, 2.36f), new Vector3(-2.15f, 1.56f, 2.36f), roofDark, new Vector3(0f, 1.2f, 1.65f));
            foreach (float px in new[] { -1.92f, 0.05f, 1.92f })
                b.Beam(new Vector3(px, 0.12f, 2.26f), new Vector3(px, 1.60f, 2.26f), 0.07f, 5, beam);
            b.Box(new Vector3(0f, 1.56f, 2.26f), new Vector3(4.05f, 0.10f, 0.10f), beam);
            // Hanging dried herb & berry bundles under the veranda eaves
            for (int h = 0; h < 5; h++)
                b.Cylinder(new Vector3(-1.55f + h * 0.78f, 1.24f, 2.18f), 0.09f, 0.03f, 0.30f, 6, (h % 2 == 0) ? herb : apple);

            // Grounded wooden drying rack frame on the right half of veranda with 3 tiers of fruit
            for (int rx = 0; rx < 2; rx++)
                for (int rz = 0; rz < 2; rz++)
                    b.Box(new Vector3(0.32f + rx * 1.42f, 0.68f, 1.42f + rz * 0.66f), new Vector3(0.08f, 1.15f, 0.08f), beam);
            for (int lvl = 0; lvl < 3; lvl++)
            {
                float ly = 0.38f + lvl * 0.34f;
                b.Box(new Vector3(1.03f, ly, 1.75f), new Vector3(1.52f, 0.05f, 0.72f), plank);
                for (int i = 0; i < 5; i++)
                {
                    int fc = (i + lvl) % 3 == 0 ? apple : (i + lvl) % 3 == 1 ? pear : plum;
                    b.Ellipsoid(new Vector3(0.45f + i * 0.29f, ly + 0.06f, 1.75f), new Vector3(0.09f, 0.05f, 0.10f), 2, 5, fc);
                }
            }

            // Wooden door, jam jar shelf on left of veranda, and shuttered warm windows on all sides
            b.Box(new Vector3(-0.98f, 0.84f, 1.04f), new Vector3(0.84f, 1.46f, 0.08f), beam);
            b.Box(new Vector3(-0.98f, 0.82f, 1.07f), new Vector3(0.68f, 1.34f, 0.05f), doorCol);
            // Jam bench + colorful jars on far left
            b.Box(new Vector3(-1.68f, 0.42f, 1.65f), new Vector3(0.46f, 0.06f, 0.92f), plank);
            b.Box(new Vector3(-1.68f, 0.22f, 1.30f), new Vector3(0.36f, 0.36f, 0.08f), beam);
            b.Box(new Vector3(-1.68f, 0.22f, 2.00f), new Vector3(0.36f, 0.36f, 0.08f), beam);
            for (int i = 0; i < 3; i++)
            {
                b.Cylinder(new Vector3(-1.68f, 0.45f, 1.38f + i * 0.26f), 0.10f, 0.10f, 0.26f, 7, jar);
                b.Cylinder(new Vector3(-1.68f, 0.71f, 1.38f + i * 0.26f), 0.11f, 0.11f, 0.04f, 7, lid);
            }
            // Side & back windows with timber shutters
            foreach (float sx in new[] { -1.94f, 1.94f })
            {
                b.Box(new Vector3(sx, 1.18f, -0.35f), new Vector3(0.08f, 0.68f, 0.74f), beam);
                b.Box(new Vector3(sx + (sx > 0 ? 0.03f : -0.03f), 1.18f, -0.35f), new Vector3(0.04f, 0.52f, 0.58f), winGlow);
            }
            b.Box(new Vector3(0f, 1.18f, -1.74f), new Vector3(0.82f, 0.68f, 0.08f), beam);
            b.Box(new Vector3(0f, 1.18f, -1.77f), new Vector3(0.66f, 0.52f, 0.05f), winGlow);
            return b.Build("Pantry");
        });

        // ---------------------------------------------------------------- food props for the storehouse

        /// <summary>One stack of a food kind as it stands in the storehouse (sacks, crates, loaves, wheels, jars...).</summary>
        public static AssetMesh FoodProp(FoodKind k) => Cached("foodprop" + (int)k, () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int crate = b.Col(Plank), crateDark = b.Col(LogDark), sack = b.Col(Sack), sackDark = b.Col(SackDark);
            void Crate() { b.Box(new Vector3(0f, 0.15f, 0f), new Vector3(0.6f, 0.3f, 0.45f), crateDark, crate); }
            void Fill(Color c, float r, int n)
            {
                int col = b.Col(c);
                for (int i = 0; i < n; i++)
                    b.Ellipsoid(new Vector3(-0.2f + (i % 3) * 0.2f, 0.32f + (i / 3) * 0.06f, -0.1f + (i % 2) * 0.2f), new Vector3(r, r * 0.9f, r), 2, 6, col);
            }
            switch (k)
            {
                case FoodKind.Wheat: b.Cylinder(Vector3.zero, 0.24f, 0.2f, 0.55f, 7, sack); b.Ellipsoid(new Vector3(0f, 0.58f, 0f), new Vector3(0.14f, 0.08f, 0.14f), 2, 6, b.Col(new Color(0.95f, 0.8f, 0.35f))); break;
                case FoodKind.Rice: b.Cylinder(Vector3.zero, 0.24f, 0.2f, 0.5f, 7, sackDark); b.Ellipsoid(new Vector3(0f, 0.52f, 0f), new Vector3(0.14f, 0.06f, 0.14f), 2, 6, b.Col(new Color(0.96f, 0.95f, 0.9f))); break;
                case FoodKind.Flour: b.Cylinder(Vector3.zero, 0.25f, 0.22f, 0.5f, 7, b.Col(new Color(0.96f, 0.95f, 0.92f))); b.Box(new Vector3(0f, 0.25f, 0.23f), new Vector3(0.2f, 0.1f, 0.01f), b.Col(new Color(0.4f, 0.3f, 0.2f))); break;
                case FoodKind.Bread: Crate(); Fill(new Color(0.78f, 0.52f, 0.24f), 0.11f, 6); break;
                case FoodKind.Potato: Crate(); Fill(new Color(0.72f, 0.56f, 0.34f), 0.09f, 6); break;
                case FoodKind.Carrot: Crate(); Fill(new Color(0.98f, 0.5f, 0.12f), 0.07f, 6); break;
                case FoodKind.Cabbage: Crate(); Fill(new Color(0.6f, 0.8f, 0.45f), 0.14f, 3); break;
                case FoodKind.Beet: Crate(); Fill(new Color(0.55f, 0.12f, 0.22f), 0.09f, 6); break;
                case FoodKind.Onion: Crate(); Fill(new Color(0.88f, 0.75f, 0.5f), 0.08f, 6); break;
                case FoodKind.Fruit: Crate(); Fill(new Color(0.86f, 0.25f, 0.2f), 0.09f, 6); break;
                case FoodKind.Berries: b.Cylinder(Vector3.zero, 0.22f, 0.26f, 0.25f, 8, b.Col(new Color(0.7f, 0.55f, 0.3f))); Fill(new Color(0.55f, 0.15f, 0.55f), 0.06f, 6); break;
                case FoodKind.Meat: case FoodKind.SmokedMeat: b.Box(new Vector3(0f, 0.04f, 0f), new Vector3(0.6f, 0.08f, 0.4f), crate); Fill(k == FoodKind.Meat ? new Color(0.78f, 0.3f, 0.28f) : new Color(0.5f, 0.24f, 0.16f), 0.12f, 3); break;
                case FoodKind.Fish: case FoodKind.SmokedFish: Crate(); { int f = b.Col(k == FoodKind.Fish ? new Color(0.55f, 0.65f, 0.72f) : new Color(0.72f, 0.55f, 0.3f)); for (int i = 0; i < 3; i++) b.Ellipsoid(new Vector3(0f, 0.32f + i * 0.05f, -0.12f + i * 0.12f), new Vector3(0.24f, 0.04f, 0.06f), 2, 6, f); } break;
                case FoodKind.Milk: { int c = b.Col(new Color(0.72f, 0.74f, 0.76f), 0.5f); b.Cylinder(Vector3.zero, 0.15f, 0.11f, 0.55f, 8, c); b.Cylinder(new Vector3(0.32f, 0f, 0f), 0.13f, 0.1f, 0.45f, 8, c); } break;
                case FoodKind.Cheese: { int c = b.Col(new Color(0.98f, 0.82f, 0.32f)); for (int i = 0; i < 3; i++) b.Cylinder(new Vector3(0f, i * 0.15f, 0f), 0.22f, 0.22f, 0.14f, 9, c); } break;
                case FoodKind.Butter: b.Box(new Vector3(0f, 0.1f, 0f), new Vector3(0.3f, 0.2f, 0.3f), b.Col(new Color(1f, 0.92f, 0.55f))); break;
                case FoodKind.Eggs: b.Cylinder(Vector3.zero, 0.24f, 0.28f, 0.14f, 8, b.Col(new Color(0.7f, 0.55f, 0.3f))); Fill(new Color(0.96f, 0.92f, 0.82f), 0.06f, 6); break;
                case FoodKind.Honey: case FoodKind.Jam:
                {
                    int jar = b.Col(k == FoodKind.Honey ? new Color(1f, 0.7f, 0.15f) : new Color(0.6f, 0.12f, 0.25f), 0.6f), lid = b.Col(new Color(0.9f, 0.88f, 0.8f));
                    for (int i = 0; i < 3; i++) { b.Cylinder(new Vector3(-0.22f + i * 0.22f, 0f, 0f), 0.09f, 0.09f, 0.24f, 7, jar); b.Cylinder(new Vector3(-0.22f + i * 0.22f, 0.24f, 0f), 0.1f, 0.1f, 0.03f, 7, lid); }
                    break;
                }
                case FoodKind.Grapes: Crate(); Fill(new Color(0.42f, 0.16f, 0.45f), 0.07f, 6); break;
                case FoodKind.Wine:
                {
                    int barrel = b.Col(new Color(0.5f, 0.33f, 0.18f)), hoop = b.Col(new Color(0.3f, 0.3f, 0.32f), 0.4f);
                    b.SetTRS(new Vector3(0f, 0.25f, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
                    b.Cylinder(new Vector3(0f, -0.3f, 0f), 0.24f, 0.24f, 0.6f, 9, barrel);
                    b.Cylinder(new Vector3(0f, -0.22f, 0f), 0.255f, 0.255f, 0.05f, 9, hoop);
                    b.Cylinder(new Vector3(0f, 0.17f, 0f), 0.255f, 0.255f, 0.05f, 9, hoop);
                    b.ResetTransform();
                    break;
                }
                case FoodKind.DriedFruit: b.Box(new Vector3(0f, 0.03f, 0f), new Vector3(0.6f, 0.05f, 0.45f), crate); Fill(new Color(0.62f, 0.38f, 0.2f), 0.06f, 6); break;
                // Stage 27: from the woods and the gardens
                case FoodKind.Mushrooms: b.Cylinder(Vector3.zero, 0.22f, 0.26f, 0.25f, 8, b.Col(new Color(0.7f, 0.55f, 0.3f))); Fill(new Color(0.55f, 0.36f, 0.2f), 0.08f, 6); break;
                case FoodKind.Nuts: b.Cylinder(Vector3.zero, 0.24f, 0.2f, 0.45f, 7, sackDark); Fill(new Color(0.6f, 0.42f, 0.22f), 0.05f, 3); break;
                case FoodKind.Herbs: { int h = b.Col(new Color(0.42f, 0.62f, 0.3f)), y = b.Col(new Color(0.95f, 0.85f, 0.3f)); for (int i = 0; i < 4; i++) { b.Beam(new Vector3(-0.2f + i * 0.13f, 0.05f, 0f), new Vector3(-0.2f + i * 0.13f, 0.45f, 0.05f), 0.035f, 4, h); b.Octa(new Vector3(-0.2f + i * 0.13f, 0.48f, 0.05f), 0.04f, y); } } break;
                case FoodKind.Cherries: Crate(); Fill(new Color(0.7f, 0.05f, 0.12f), 0.05f, 6); break;
                case FoodKind.Plums: Crate(); Fill(new Color(0.32f, 0.18f, 0.45f), 0.07f, 6); break;
                case FoodKind.Pears: Crate(); Fill(new Color(0.82f, 0.8f, 0.35f), 0.09f, 6); break;
            }
            return b.Build("Food_" + k);
        });
    }
}
