using System;
using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Procedurally generated stylized low-poly art (replaces the Stage 1 primitive placeholders).
    /// Every model is built once per variant and cached, so hundreds of trees share a handful of meshes.
    /// Nature part: trees, pines, bushes, berries, rocks, cactus, clouds, grass and flowers.
    /// </summary>
    public static partial class AssetLibrary
    {
        public const int Variants = 4;
        static readonly Dictionary<string, AssetMesh> Cache = new Dictionary<string, AssetMesh>();

        static AssetMesh Cached(string key, Func<AssetMesh> build)
        {
            if (Cache.TryGetValue(key, out var m) && m != null && m.Mesh != null) return m;
            m = build();
            Cache[key] = m;
            return m;
        }

        // Palette
        public static readonly Color Bark = new Color(0.40f, 0.27f, 0.17f);
        public static readonly Color BarkDark = new Color(0.31f, 0.20f, 0.13f);
        static readonly Color[] LeafA = { new Color(0.36f, 0.62f, 0.24f), new Color(0.46f, 0.68f, 0.26f), new Color(0.30f, 0.55f, 0.25f), new Color(0.62f, 0.66f, 0.22f) };
        static readonly Color[] LeafB = { new Color(0.27f, 0.50f, 0.20f), new Color(0.36f, 0.58f, 0.22f), new Color(0.22f, 0.44f, 0.21f), new Color(0.80f, 0.52f, 0.18f) };
        static readonly Color PineA = new Color(0.16f, 0.40f, 0.27f), PineB = new Color(0.12f, 0.32f, 0.23f);
        static readonly Color Snow = new Color(0.94f, 0.96f, 1f);
        static readonly Color RockA = new Color(0.56f, 0.55f, 0.53f), RockB = new Color(0.46f, 0.45f, 0.44f);
        static readonly Color SandRockA = new Color(0.76f, 0.62f, 0.44f), SandRockB = new Color(0.66f, 0.52f, 0.36f);
        static readonly Color Moss = new Color(0.40f, 0.56f, 0.27f);
        static readonly Color BushA = new Color(0.30f, 0.56f, 0.26f), BushB = new Color(0.24f, 0.47f, 0.22f);
        static readonly Color BerryRed = new Color(0.82f, 0.12f, 0.22f), BerryBlue = new Color(0.32f, 0.22f, 0.62f);
        static readonly Color CactusA = new Color(0.36f, 0.58f, 0.32f), CactusB = new Color(0.30f, 0.50f, 0.28f);

        public static AssetMesh TreeTrunk(int v) => Cached("trunk" + v, () =>
        {
            // Stage 73 (report 182757): sculpted Blender 5.3 broadleaf trunks — variant 2 is a Silver Birch (white bark + dark roots/lenticels)!
            bool birch = (Mathf.Abs(v) % Variants) == 2;
            Color barkCol = birch ? new Color(0.90f, 0.89f, 0.85f) : Bark;
            Color barkDarkCol = birch ? new Color(0.24f, 0.23f, 0.22f) : BarkDark;
            var bl = BlenderModelLoader72.TryLoadAssetMesh(
                "Models/TreeTrunk" + (birch ? 1 : (Mathf.Abs(v) % 2)),
                VillageLife.Core.MaterialFactory.Get(barkCol),
                VillageLife.Core.MaterialFactory.Get(barkDarkCol));
            if (bl != null) return bl;
            var b = new MeshBuilder();
            var rng = new System.Random(100 + v);
            int bark = b.Col(Bark), dark = b.Col(BarkDark);
            float h = 2.6f + v * 0.25f;
            b.Cylinder(Vector3.zero, 0.30f, 0.18f, h, 7, bark, dark, 0.12f, rng, dark);
            b.Cylinder(new Vector3(0f, -0.05f, 0f), 0.45f, 0.28f, 0.35f, 7, dark, dark, 0.1f, rng);
            b.Beam(new Vector3(0f, h * 0.65f, 0f), new Vector3(0.9f, h * 0.95f, 0.2f), 0.09f, 5, bark);
            b.Beam(new Vector3(0f, h * 0.55f, 0f), new Vector3(-0.7f, h * 0.85f, -0.4f), 0.08f, 5, bark);
            return b.Build("TreeTrunk" + v);
        });

        public static float TreeHeight(int v) => 2.6f + v * 0.25f;

        public static AssetMesh TreeCrown(int v) => Cached("crown" + v, () =>
        {
            // Stage 73: use sculpted Blender 5.3 multi-layered canopies (variant 2 uses slender Birch crown #1)
            bool birch = (Mathf.Abs(v) % Variants) == 2;
            var bl = BlenderModelLoader72.TryLoadAssetMesh(
                "Models/TreeCrown" + (birch ? 1 : (Mathf.Abs(v) % 2)),
                VillageLife.Core.MaterialFactory.Get(LeafA[v % LeafA.Length]),
                VillageLife.Core.MaterialFactory.Get(LeafB[v % LeafB.Length]));
            if (bl != null) return bl;
            var b = new MeshBuilder();
            int a = b.Col(LeafA[v % LeafA.Length]), c = b.Col(LeafB[v % LeafB.Length]);
            float h = TreeHeight(v);
            b.Blob(new Vector3(0f, h + 0.6f, 0f), new Vector3(1.7f, 1.45f, 1.7f), 1, 0.22f, 11 + v, a, c, 0.4f, -0.55f);
            b.Blob(new Vector3(0.95f, h + 0.1f, 0.3f), new Vector3(1.05f, 0.9f, 1.05f), 1, 0.2f, 23 + v, c, a, 0.3f, -0.5f);
            b.Blob(new Vector3(-0.8f, h + 0.25f, -0.5f), new Vector3(1.1f, 0.95f, 1.1f), 1, 0.2f, 37 + v, a, c, 0.4f, -0.5f);
            b.Blob(new Vector3(0.1f, h + 1.65f, -0.1f), new Vector3(0.95f, 0.8f, 0.95f), 1, 0.25f, 41 + v, a, c, 0.25f);
            return b.Build("TreeCrown" + v);
        });

        public static AssetMesh PineTrunk(int v) => Cached("ptrunk" + v, () =>
        {
            var bl = BlenderModelLoader72.TryLoadAssetMesh(
                "Models/PineTrunk0",
                VillageLife.Core.MaterialFactory.Get(BarkDark));
            if (bl != null) return bl;
            var b = new MeshBuilder();
            int bark = b.Col(BarkDark);
            b.Cylinder(Vector3.zero, 0.24f, 0.12f, 1.6f, 6, bark, bark, 0.1f, new System.Random(200 + v));
            return b.Build("PineTrunk" + v);
        });

        public static AssetMesh PineLeaves(int v, bool snowy) => Cached("pine" + v + snowy, () =>
        {
            var bl = snowy
                ? BlenderModelLoader72.TryLoadAssetMesh(
                    "Models/PineLeavesSnow0",
                    VillageLife.Core.MaterialFactory.Get(PineA),
                    VillageLife.Core.MaterialFactory.Get(PineB),
                    VillageLife.Core.MaterialFactory.Get(Snow))
                : BlenderModelLoader72.TryLoadAssetMesh(
                    "Models/PineLeaves0",
                    VillageLife.Core.MaterialFactory.Get(PineA),
                    VillageLife.Core.MaterialFactory.Get(PineB));
            if (bl != null) return bl;
            var b = new MeshBuilder();
            var rng = new System.Random(300 + v);
            int a = b.Col(PineA), c = b.Col(PineB), s = b.Col(Snow);
            int tiers = 3 + v % 2;
            float y = 1.0f;
            for (int i = 0; i < tiers; i++)
            {
                float r = 1.6f - i * 0.36f, hgt = 1.5f - i * 0.15f;
                bool top = i == tiers - 1;
                b.Cylinder(new Vector3(0f, y, 0f), r, 0f, hgt, 8, (i & 1) == 0 ? a : c, a, 0.15f, rng, snowy && top ? s : -1);
                if (snowy && !top) b.Cylinder(new Vector3(0f, y + hgt * 0.62f, 0f), r * 0.42f, 0f, hgt * 0.38f, 8, s, s, 0.1f, rng);
                y += hgt * 0.62f;
            }
            return b.Build("Pine" + v);
        });

        public static AssetMesh Bush(int v) => Cached("bush" + v, () =>
        {
            // Stage 74 (reports 232106, 165006): crisp faceted woodland bushes — all 3 foliage clusters use lush green tones (no dark-brown top blob!)
            var bl = BlenderModelLoader72.TryLoadAssetMesh(
                "Models/Bush" + (Mathf.Abs(v) % 2),
                VillageLife.Core.MaterialFactory.Get(BushA),
                VillageLife.Core.MaterialFactory.Get(BushB),
                VillageLife.Core.MaterialFactory.Get(new Color(0.24f, 0.52f, 0.18f)));
            if (bl != null) return bl;
            var b = new MeshBuilder();
            int a = b.Col(BushA), c = b.Col(BushB);
            b.Blob(new Vector3(0f, 0.45f, 0f), new Vector3(0.75f, 0.55f, 0.75f), 1, 0.25f, 51 + v, a, c, 0.4f, -0.6f);
            b.Blob(new Vector3(0.45f, 0.35f, 0.2f), new Vector3(0.45f, 0.4f, 0.45f), 1, 0.2f, 61 + v, c, a, 0.3f, -0.6f);
            b.Blob(new Vector3(-0.4f, 0.32f, -0.25f), new Vector3(0.5f, 0.4f, 0.45f), 1, 0.2f, 71 + v, a, c, 0.3f, -0.6f);
            return b.Build("Bush" + v);
        });

        public static AssetMesh Berries(int v) => Cached("berries" + v, () =>
        {
            var b = new MeshBuilder();
            var rng = new System.Random(400 + v);
            int col = b.Col(v % 2 == 0 ? BerryRed : BerryBlue, 0.6f);
            for (int i = 0; i < 14; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, el = (float)rng.NextDouble() * 1.05f;
                Vector3 d = new Vector3(Mathf.Cos(a) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Sin(a) * Mathf.Cos(el));
                // Stage 43: seated tightly on the bush foliage surface (never floating above it)
                b.Octa(new Vector3(0f, 0.39f, 0f) + Vector3.Scale(d, new Vector3(0.58f, 0.42f, 0.58f)), 0.068f, col);
            }
            return b.Build("Berries" + v);
        });

        public static AssetMesh Rock(int v, bool sandy) => Cached("rock" + v + sandy, () =>
        {
            var b = new MeshBuilder();
            int a = b.Col(sandy ? SandRockA : RockA), c = b.Col(sandy ? SandRockB : RockB);
            int top = sandy ? -1 : b.Col(Moss);
            b.Blob(new Vector3(0f, 0.25f, 0f), new Vector3(0.9f, 0.6f, 0.75f), 0, 0.3f, 81 + v, a, c, 0.45f, -0.45f, v % 2 == 0 ? top : -1);
            if (v >= 2) b.Blob(new Vector3(0.7f, 0.12f, 0.4f), new Vector3(0.45f, 0.35f, 0.4f), 0, 0.3f, 91 + v, c, a, 0.4f, -0.4f);
            return b.Build("Rock" + v);
        });

        public static AssetMesh Cactus(int v) => Cached("cactus" + v, () =>
        {
            // Stage 74 (reports 222530, 001414): sculpted fluted Blender 5.3 Saguaro cacti — keep all body/arm slots natural cactus green!
            var bl = BlenderModelLoader72.TryLoadAssetMesh(
                "Models/Cactus" + (Mathf.Abs(v) % 2),
                VillageLife.Core.MaterialFactory.Get(CactusA),
                VillageLife.Core.MaterialFactory.Get(CactusB),
                VillageLife.Core.MaterialFactory.Get(CactusA));
            if (bl != null) return bl;
            var b = new MeshBuilder();
            int a = b.Col(CactusA), c = b.Col(CactusB), flower = b.Col(new Color(0.95f, 0.45f, 0.6f));
            b.Cylinder(Vector3.zero, 0.28f, 0.24f, 2.0f, 8, a, c, 0f, null, c);
            b.Blob(new Vector3(0f, 2.0f, 0f), new Vector3(0.24f, 0.18f, 0.24f), 0, 0f, 5, a);
            b.Beam(new Vector3(0f, 1.0f, 0f), new Vector3(0.55f, 1.05f, 0f), 0.14f, 6, c);
            b.Cylinder(new Vector3(0.55f, 1.0f, 0f), 0.14f, 0.12f, 0.7f, 6, a, c);
            if (v % 2 == 1)
            {
                b.Beam(new Vector3(0f, 1.3f, 0f), new Vector3(-0.5f, 1.35f, 0.1f), 0.12f, 6, c);
                b.Cylinder(new Vector3(-0.5f, 1.3f, 0.1f), 0.12f, 0.1f, 0.5f, 6, a, c);
            }
            b.Octa(new Vector3(0f, 2.18f, 0f), 0.1f, flower);
            return b.Build("Cactus" + v);
        });

        public static AssetMesh Cloud(int v) => Cached("cloud67_" + v, () =>
        {
            // Stage 74 (report 222516): sculpted flat-bottomed Blender 5.3 volumetric cumulus clouds (3 tonal layers)!
            var bl = BlenderModelLoader72.TryLoadAssetMesh(
                "Models/Cloud" + (Mathf.Abs(v) % 2),
                VillageLife.Core.MaterialFactory.GetLit(new Color(1.0f, 0.99f, 0.97f), 0.04f, 0f),
                VillageLife.Core.MaterialFactory.GetLit(new Color(0.93f, 0.95f, 0.98f), 0.04f, 0f),
                VillageLife.Core.MaterialFactory.GetLit(new Color(0.80f, 0.85f, 0.93f), 0.04f, 0f));
            if (bl != null) return bl;
            // Stage 67: sculpted multi-layered fluffy cumulus clouds (warm sunlit ivory crown, soft pearl-white body, gentle sky-blue underside)
            var b = new MeshBuilder();
            var rng = new System.Random(567 + v * 31);
            int topSun = b.Col(new Color(1.0f, 0.99f, 0.96f), 0.0f, 0.14f);
            int midWhite = b.Col(new Color(0.95f, 0.96f, 0.99f), 0.0f, 0.06f);
            int underSoft = b.Col(new Color(0.83f, 0.87f, 0.94f), 0.0f);

            // Flat billowing base shelf
            int basePuffs = 5 + (v % 3);
            for (int i = 0; i < basePuffs; i++)
            {
                float t = basePuffs > 1 ? (i / (float)(basePuffs - 1) - 0.5f) : 0f;
                float x = t * (6.2f + v * 0.6f) + ((float)rng.NextDouble() - 0.5f) * 1.1f;
                float z = ((float)rng.NextDouble() - 0.5f) * 2.6f;
                float rx = 2.0f + (1f - Mathf.Abs(t) * 0.55f) * 1.6f;
                float ry = 0.85f + (float)rng.NextDouble() * 0.45f;
                float rz = 1.7f + (float)rng.NextDouble() * 1.1f;
                b.Blob(new Vector3(x, -0.25f, z), new Vector3(rx, ry, rz), 1, 0.14f, 610 + v * 17 + i, underSoft, midWhite, 0.45f, -0.35f, midWhite);
            }
            // Rising cumulus domes in the middle
            int crownPuffs = 3 + (v % 2);
            for (int i = 0; i < crownPuffs; i++)
            {
                float t = crownPuffs > 1 ? (i / (float)(crownPuffs - 1) - 0.5f) : 0f;
                float x = t * 3.8f + ((float)rng.NextDouble() - 0.5f) * 0.9f;
                float z = ((float)rng.NextDouble() - 0.5f) * 1.4f;
                float r = 1.8f + (1f - Mathf.Abs(t)) * 1.25f + (float)rng.NextDouble() * 0.5f;
                float y = 0.55f + (1f - Mathf.Abs(t)) * 0.95f;
                b.Blob(new Vector3(x, y, z), new Vector3(r * 1.05f, r * 0.78f, r * 0.95f), 2, 0.12f, 710 + v * 23 + i, midWhite, topSun, 0.55f, -0.4f, topSun);
            }
            // Delicate trailing wisps at edges
            for (int side = -1; side <= 1; side += 2)
            {
                b.Blob(new Vector3(side * (4.6f + v * 0.35f), -0.1f, ((float)rng.NextDouble() - 0.5f) * 1.8f),
                       new Vector3(1.5f, 0.55f, 1.1f), 1, 0.16f, 810 + v * 11 + side, midWhite, underSoft, 0.4f, -0.3f, topSun);
            }
            return b.BuildSmooth("Cloud67_" + v, 0.02f, 95f);
        });

        // ---------- scenery (merged into one mesh per settlement) ----------

        static readonly Color[] Grass = { new Color(0.42f, 0.66f, 0.27f), new Color(0.52f, 0.72f, 0.30f), new Color(0.35f, 0.58f, 0.25f) };
        static readonly Color[] FlowerColors = { new Color(0.98f, 0.86f, 0.25f), new Color(0.95f, 0.42f, 0.55f), new Color(0.65f, 0.55f, 0.95f), new Color(0.98f, 0.98f, 0.95f), new Color(0.98f, 0.55f, 0.2f) };

        public static void AddGrassTuft(MeshBuilder b, System.Random rng, bool dry)
        {
            Color baseCol = dry ? new Color(0.72f, 0.66f, 0.38f) : Grass[rng.Next(Grass.Length)];
            int col = b.Col(baseCol);
            int blades = 4 + rng.Next(4);
            for (int i = 0; i < blades; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = (float)rng.NextDouble() * 0.25f;
                Vector3 root = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                Vector3 side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.05f;
                float h = 0.3f + (float)rng.NextDouble() * 0.35f;
                Vector3 tip = root + new Vector3(Mathf.Cos(a) * 0.12f, h, Mathf.Sin(a) * 0.12f);
                b.TriDouble(root - side, root + side, tip, col);
            }
        }

        public static void AddFlower(MeshBuilder b, System.Random rng)
        {
            int stem = b.Col(Grass[2]);
            int petal = b.Col(FlowerColors[rng.Next(FlowerColors.Length)], 0.2f);
            int heart = b.Col(new Color(0.98f, 0.8f, 0.2f));
            float h = 0.35f + (float)rng.NextDouble() * 0.25f;
            b.TriDouble(new Vector3(-0.02f, 0f, 0f), new Vector3(0.02f, 0f, 0f), new Vector3(0f, h, 0f), stem);
            Vector3 c = new Vector3(0f, h, 0f);
            for (int i = 0; i < 5; i++)
            {
                float a0 = i * Mathf.PI * 0.4f, a1 = a0 + 0.55f;
                b.TriDouble(c, c + new Vector3(Mathf.Cos(a0), 0.05f, Mathf.Sin(a0)) * 0.13f, c + new Vector3(Mathf.Cos(a1), 0.05f, Mathf.Sin(a1)) * 0.13f, petal);
            }
            b.Octa(c + Vector3.up * 0.02f, 0.035f, heart);
        }

        public static void AddPebbles(MeshBuilder b, System.Random rng, bool sandy)
        {
            int col = b.Col(sandy ? SandRockB : RockB);
            int n = 2 + rng.Next(3);
            for (int i = 0; i < n; i++)
                b.Blob(new Vector3((float)rng.NextDouble() * 0.8f - 0.4f, 0.03f, (float)rng.NextDouble() * 0.8f - 0.4f),
                       Vector3.one * (0.08f + (float)rng.NextDouble() * 0.12f), 0, 0.3f, rng.Next(1000), col, -1, 0f, -0.3f);
        }

        public static void AddReeds(MeshBuilder b, System.Random rng)
        {
            int col = b.Col(new Color(0.45f, 0.58f, 0.28f)), head = b.Col(new Color(0.45f, 0.30f, 0.18f));
            for (int i = 0; i < 6; i++)
            {
                Vector3 root = new Vector3((float)rng.NextDouble() * 0.6f - 0.3f, 0f, (float)rng.NextDouble() * 0.6f - 0.3f);
                float h = 0.8f + (float)rng.NextDouble() * 0.6f;
                b.TriDouble(root + new Vector3(-0.03f, 0f, 0f), root + new Vector3(0.03f, 0f, 0f), root + new Vector3(0.05f, h, 0f), col);
                if (i % 2 == 0) b.Cylinder(root + new Vector3(0.04f, h * 0.75f, 0f), 0.04f, 0.04f, 0.2f, 4, head);
            }
        }

        // ---------- Stage 67: 8 rich new biome plants (lavender, sunflowers, ferns, poppies/daisies, wild rose bush, desert agave, mountain heather, lakeside water lily) ----------

        public static void AddLavender67(MeshBuilder b, System.Random rng)
        {
            int stem = b.Col(new Color(0.38f, 0.56f, 0.34f));
            int lav = b.Col(new Color(0.58f, 0.36f, 0.86f), 0.15f);
            int lavHi = b.Col(new Color(0.74f, 0.56f, 0.96f), 0.15f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f + (float)rng.NextDouble() * 0.4f;
                float r = 0.06f + (float)rng.NextDouble() * 0.26f;
                float h = 0.42f + (float)rng.NextDouble() * 0.28f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                Vector3 tip = p + new Vector3(Mathf.Cos(a) * 0.09f, h, Mathf.Sin(a) * 0.09f);
                b.Beam(p, tip, 0.014f, 3, stem);
                b.Cylinder(Vector3.Lerp(p, tip, 0.62f), 0.042f, 0.015f, h * 0.44f, 5, i % 2 == 0 ? lav : lavHi);
            }
        }

        public static void AddSunflower67(MeshBuilder b, System.Random rng)
        {
            int stem = b.Col(new Color(0.32f, 0.58f, 0.22f));
            int petal = b.Col(new Color(0.99f, 0.80f, 0.10f), 0.15f);
            int seed = b.Col(new Color(0.24f, 0.16f, 0.08f));
            int count = 2 + rng.Next(2);
            for (int k = 0; k < count; k++)
            {
                Vector3 baseP = new Vector3((k - 0.5f) * 0.32f, 0f, ((float)rng.NextDouble() - 0.5f) * 0.25f);
                float h = 0.95f + (float)rng.NextDouble() * 0.45f;
                Vector3 head = baseP + new Vector3(0.05f, h, 0.05f);
                b.Beam(baseP, head, 0.028f, 4, stem);
                b.Ellipsoid(head, new Vector3(0.11f, 0.11f, 0.05f), 2, 6, seed);
                for (int p = 0; p < 8; p++)
                {
                    float a = p * Mathf.PI * 0.25f;
                    Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.02f);
                    b.TriDouble(head, head + dir * 0.24f + new Vector3(-dir.y, dir.x, 0f) * 0.05f, head + dir * 0.24f - new Vector3(-dir.y, dir.x, 0f) * 0.05f, petal);
                }
            }
        }

        public static void AddFern67(MeshBuilder b, System.Random rng)
        {
            int frondA = b.Col(new Color(0.18f, 0.48f, 0.18f));
            int frondB = b.Col(new Color(0.28f, 0.62f, 0.24f));
            int fronds = 7 + rng.Next(3);
            for (int i = 0; i < fronds; i++)
            {
                float a = i * Mathf.PI * 2f / fronds + (float)rng.NextDouble() * 0.25f;
                float len = 0.55f + (float)rng.NextDouble() * 0.32f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x) * 0.14f;
                Vector3 mid = dir * (len * 0.55f) + Vector3.up * (len * 0.48f);
                Vector3 tip = dir * len + Vector3.up * (len * 0.18f);
                int c = i % 2 == 0 ? frondA : frondB;
                b.TriDouble(Vector3.zero, mid - side, mid + side, c);
                b.TriDouble(mid - side * 0.8f, mid + side * 0.8f, tip, c);
            }
        }

        public static void AddPoppyDaisy67(MeshBuilder b, System.Random rng)
        {
            int stem = b.Col(new Color(0.36f, 0.60f, 0.24f));
            bool poppy = rng.Next(2) == 0;
            int petal = b.Col(poppy ? new Color(0.92f, 0.16f, 0.14f) : new Color(0.98f, 0.98f, 0.96f), 0.15f);
            int center = b.Col(poppy ? new Color(0.12f, 0.10f, 0.10f) : new Color(0.98f, 0.78f, 0.14f));
            for (int k = 0; k < 5; k++)
            {
                float a = k * 1.25f + (float)rng.NextDouble() * 0.4f;
                float r = 0.08f + (float)rng.NextDouble() * 0.30f;
                float h = 0.32f + (float)rng.NextDouble() * 0.24f;
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                Vector3 top = p + Vector3.up * h;
                b.Beam(p, top, 0.012f, 3, stem);
                for (int i = 0; i < 5; i++)
                {
                    float pa = i * Mathf.PI * 0.4f;
                    b.TriDouble(top, top + new Vector3(Mathf.Cos(pa), 0.08f, Mathf.Sin(pa)) * 0.11f, top + new Vector3(Mathf.Cos(pa + 0.65f), 0.08f, Mathf.Sin(pa + 0.65f)) * 0.11f, petal);
                }
                b.Octa(top + Vector3.up * 0.02f, 0.032f, center);
            }
        }

        public static void AddRoseBush67(MeshBuilder b, System.Random rng)
        {
            int leafA = b.Col(new Color(0.22f, 0.50f, 0.20f));
            int leafB = b.Col(new Color(0.30f, 0.60f, 0.24f));
            int rose = b.Col(rng.Next(2) == 0 ? new Color(0.92f, 0.20f, 0.36f) : new Color(0.98f, 0.58f, 0.72f), 0.25f);
            b.Blob(new Vector3(0f, 0.34f, 0f), new Vector3(0.52f, 0.38f, 0.48f), 1, 0.24f, rng.Next(900), leafA, leafB, 0.4f, -0.5f);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f;
                b.Octa(new Vector3(Mathf.Cos(a) * 0.44f, 0.30f + (i % 3) * 0.12f, Mathf.Sin(a) * 0.42f), 0.065f, rose);
            }
        }

        public static void AddAgave67(MeshBuilder b, System.Random rng)
        {
            int agaveA = b.Col(new Color(0.34f, 0.58f, 0.46f));
            int agaveB = b.Col(new Color(0.46f, 0.68f, 0.52f));
            int spine = b.Col(new Color(0.92f, 0.74f, 0.32f));
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI * 2f / 9f;
                float tilt = (i % 2 == 0) ? 0.42f : 0.68f;
                Vector3 dir = new Vector3(Mathf.Cos(a), tilt, Mathf.Sin(a)).normalized;
                Vector3 side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.09f;
                b.TriDouble(-side, side, dir * (0.55f + (i % 3) * 0.12f), i % 2 == 0 ? agaveA : agaveB);
            }
            if (rng.Next(3) == 0) b.Cylinder(Vector3.zero, 0.03f, 0.015f, 0.95f, 4, spine);
        }

        public static void AddMountainHeather67(MeshBuilder b, System.Random rng)
        {
            // Stage 68: tiny delicate grass & wildflower tuft (ZERO rock blob base so it never looks like weird stones!)
            int leaf = b.Col(new Color(0.28f, 0.48f, 0.24f));
            int lilac = b.Col(new Color(0.72f, 0.52f, 0.78f));
            for (int i = 0; i < 4; i++)
            {
                float a = i * 1.57f + (float)rng.NextDouble() * 0.5f;
                float h = 0.14f + (float)rng.NextDouble() * 0.10f;
                Vector3 dir = new Vector3(Mathf.Cos(a) * 0.08f, h, Mathf.Sin(a) * 0.08f);
                Vector3 side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * 0.025f;
                b.TriDouble(-side, side, dir, leaf);
                if ((i & 1) == 0) b.Octa(dir, 0.024f, lilac);
            }
        }

        public static void AddWaterLily67(MeshBuilder b, System.Random rng)
        {
            int pad = b.Col(new Color(0.24f, 0.58f, 0.26f), 0.2f);
            int bloom = b.Col(rng.Next(2) == 0 ? new Color(0.99f, 0.72f, 0.84f) : new Color(0.99f, 0.98f, 0.94f), 0.2f);
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = new Vector3((i - 1) * 0.32f, 0.04f, ((i % 2) - 0.5f) * 0.28f);
                b.Cylinder(p, 0.18f, 0.18f, 0.025f, 7, pad);
                if (i == 1) b.Octa(p + Vector3.up * 0.07f, 0.075f, bloom);
            }
        }
    }
}
