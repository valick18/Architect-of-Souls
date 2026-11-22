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
            var b = new MeshBuilder();
            int a = b.Col(LeafA[v % LeafA.Length]), c = b.Col(LeafB[v % LeafB.Length]);
            float h = TreeHeight(v);
            b.Blob(new Vector3(0f, h + 0.6f, 0f), new Vector3(1.7f, 1.45f, 1.7f), 1, 0.22f, 11 + v, a, c, 0.4f, -0.55f);
            b.Blob(new Vector3(0.95f, h + 0.1f, 0.3f), new Vector3(1.05f, 0.9f, 1.05f), 1, 0.2f, 23 + v, c, a, 0.3f, -0.5f);
            b.Blob(new Vector3(-0.8f, h + 0.25f, -0.5f), new Vector3(1.1f, 0.95f, 1.1f), 1, 0.2f, 37 + v, a, c, 0.4f, -0.5f);
            b.Blob(new Vector3(0.1f, h + 1.65f, -0.1f), new Vector3(0.95f, 0.8f, 0.95f), 1, 0.2f, 41 + v, a, c, 0.25f);
            return b.Build("TreeCrown" + v);
        });

        public static AssetMesh PineTrunk(int v) => Cached("ptrunk" + v, () =>
        {
            var b = new MeshBuilder();
            int bark = b.Col(BarkDark);
            b.Cylinder(Vector3.zero, 0.24f, 0.12f, 1.6f, 6, bark, bark, 0.1f, new System.Random(200 + v));
            return b.Build("PineTrunk" + v);
        });

        public static AssetMesh PineLeaves(int v, bool snowy) => Cached("pine" + v + snowy, () =>
        {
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

        public static AssetMesh Cloud(int v) => Cached("cloud" + v, () =>
        {
            var b = new MeshBuilder();
            var rng = new System.Random(500 + v);
            int a = b.Col(new Color(0.98f, 0.98f, 1f), 0f), c = b.Col(new Color(0.88f, 0.90f, 0.95f), 0f);
            int puffs = 4 + v;
            for (int i = 0; i < puffs; i++)
            {
                float x = (i - puffs * 0.5f) * 2.4f + (float)rng.NextDouble();
                float r = 2.2f + (float)rng.NextDouble() * 1.6f;
                b.Blob(new Vector3(x, (float)rng.NextDouble() * 0.8f, (float)rng.NextDouble() * 2f - 1f), new Vector3(r, r * 0.65f, r), 1, 0.15f, 600 + v * 10 + i, a, c, 0.3f, -0.35f);
            }
            return b.Build("Cloud" + v);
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
    }
}
