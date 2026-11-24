using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VillageLife.Core;
using VillageLife.Graphics;

namespace VillageLife.Afterlife
{
    /// <summary>
    /// Stage 60: Rich handcrafted atmospheric details for both realms (100% VillageLife MeshBuilder / AssetLibrary):
    /// - HEAVEN: Blossom-draped marble pergolas, golden celestial harps, floating miniature sky-islets with trees,
    ///   lakeside wooden/marble piers &amp; lotus lily-pads, delicate pastel translucent rainbow ribbon, soaring white
    ///   doves with animated wings, and drifting cherry-blossom petals.
    /// - HELL: Colossal fossilized bone ribcage arches over the obsidian bridge &amp; magma canyons, swaying hanging
    ///   iron cages with trapped ember-souls, runic obsidian obelisks with orbiting crystal shards, boiling torment
    ///   cauldrons with sulfurous vapor, skeletal bone cairns &amp; iron impaling spikes, circling dark shadow ravens,
    ///   and drifting volcanic ashfall.
    /// </summary>
    public sealed partial class AfterlifeManager55
    {
        sealed class FlyingBird60
        {
            public Transform Root, WingL, WingR;
            public Vector3 Center;
            public float Radius, Speed, Height, Phase, FlapSpeed;
        }

        readonly List<FlyingBird60> _heavenDoves = new List<FlyingBird60>();
        readonly List<FlyingBird60> _hellRavens = new List<FlyingBird60>();
        readonly List<Transform> _floatingIslets = new List<Transform>();
        readonly List<float> _isletBaseY = new List<float>();
        readonly List<Transform> _swayingCages = new List<Transform>();
        readonly List<Transform> _obsidianOrbiters = new List<Transform>();

        // ================================================================== HEAVEN BEAUTY DETAILS

        void BuildHeavenDecor60(Transform root)
        {
            // 1. Blossom-draped marble pergolas arching over the grand avenues!
            AssetMesh pergola = BuildFloralPergola60();
            float[] mainPergolaZ = { 6f, 70f, 114f };
            for (int i = 0; i < mainPergolaZ.Length; i++)
            {
                float z = mainPergolaZ[i];
                pergola.Spawn("HeavenPergolaM" + i, root, new Vector3(0f, SampleHeavenHeight(0f, z), z), Quaternion.identity, Vector3.one);
            }
            float[] crossPergolaX = { -42f, 42f, -92f, 92f };
            for (int i = 0; i < crossPergolaX.Length; i++)
            {
                float x = crossPergolaX[i];
                pergola.Spawn("HeavenPergolaC" + i, root, new Vector3(x, SampleHeavenHeight(x, CrossRoadZ), CrossRoadZ), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 0.88f);
            }

            // 2. Ornate Golden Celestial Harp Monuments flanking the Courtyard & Grand Sanctuary steps!
            AssetMesh harp = BuildGoldenHarpMonument60();
            Vector3[] harpSpots =
            {
                new Vector3(-19f, 0f, PlazaZ), new Vector3(19f, 0f, PlazaZ),
                new Vector3(-14f, 0f, 152f), new Vector3(14f, 0f, 152f)
            };
            float[] harpYaw = { 90f, -90f, 145f, -145f };
            for (int i = 0; i < harpSpots.Length; i++)
            {
                Vector3 hp = harpSpots[i];
                hp.y = SampleHeavenHeight(hp.x, hp.z);
                harp.Spawn("CelestialHarp" + i, root, hp, Quaternion.Euler(0f, harpYaw[i], 0f), Vector3.one);
            }

            // 3. Lakeside wooden & marble viewing piers + lotus lily-pads floating on BOTH lakes!
            AssetMesh pier = BuildLakePier60();
            pier.Spawn("EastLakePier", root, new Vector3(44f, -0.15f, 62f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            pier.Spawn("WestLakePier", root, new Vector3(-49f, -0.15f, 58f), Quaternion.Euler(0f, -90f, 0f), Vector3.one);
            BuildLakeLotusPads60().Spawn("HeavenLotusPads", root, Vector3.zero, Quaternion.identity, Vector3.one, false);

            // 4. Six enchanting miniature floating Sky-Islets hovering gracefully around the outer rim!
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f + 0.52f;
                float r = 232f + (i % 2) * 22f;
                float y = 26f + (i % 3) * 14f;
                var isl = BuildFloatingSkyIslet60(i).Spawn("SkyIslet" + i, root,
                    new Vector3(Mathf.Cos(a) * r, y, IslandCZ + Mathf.Sin(a) * r),
                    Quaternion.Euler(0f, i * 63f, 0f), Vector3.one);
                _floatingIslets.Add(isl.transform);
                _isletBaseY.Add(y);
            }

            // 5. Delicate translucent pastel Celestial Rainbow arching over the Eastern Lake & Waterfall!
            SpawnCelestialRainbow60(root, new Vector3(110f, -6f, 68f), Quaternion.Euler(0f, -38f, 0f), 115f, 14f);

            // 6. Twelve soaring White Doves with gently flapping wings circling above the sanctuary!
            for (int i = 0; i < 12; i++)
            {
                Vector3 c = i < 6 ? new Vector3(0f, 0f, PlazaZ + 10f) : new Vector3(80f, 0f, 70f);
                SpawnBird60(root, true, c, 24f + (i % 4) * 14f, 18f + (i % 5) * 4.5f, 0.22f + (i % 3) * 0.06f, i * 1.15f);
            }

            // 7. Soft falling cherry-blossom petals across the garden
            SpawnAmbientParticles("HeavenPetals", root, new Vector3(0f, 22f, 70f), new Vector3(190f, 14f, 190f),
                new Color(1.0f, 0.80f, 0.88f, 0.68f), 0.16f, 0.34f, 8.5f, 34f, 0.55f);

            // 8. Stage 61 extra beauty architecture (gazebos, arched bridge, rose beds, bell towers, cascades)
            BuildHeavenDecor61(root);
        }

        static AssetMesh BuildFloralPergola60()
        {
            var b = new MeshBuilder { TwoSided = true };
            int marble = b.Col(new Color(0.96f, 0.94f, 0.90f), 0.20f);
            int shade = b.Col(new Color(0.84f, 0.82f, 0.77f), 0.18f);
            int gold = b.Col(new Color(0.94f, 0.78f, 0.30f), 0.62f, 0.14f);
            int leaf = b.Col(new Color(0.38f, 0.68f, 0.28f));
            int pink = b.Col(new Color(0.99f, 0.72f, 0.82f), 0.15f);
            int ivory = b.Col(new Color(1.0f, 0.96f, 0.86f), 0.15f, 0.25f);

            // Four paired marble columns spanning the 12.5m wide avenue
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 6.5f;
                for (int dz = -1; dz <= 1; dz += 2)
                {
                    float sz = dz * 1.4f;
                    b.Box(new Vector3(sx, 0.22f, sz), new Vector3(0.95f, 0.44f, 0.95f), shade, marble);
                    b.Cylinder(new Vector3(sx, 0.44f, sz), 0.30f, 0.26f, 4.9f, 8, marble, shade);
                    b.Box(new Vector3(sx, 5.45f, sz), new Vector3(0.76f, 0.24f, 0.76f), gold);
                }
                b.Box(new Vector3(sx, 5.72f, 0f), new Vector3(0.55f, 0.32f, 3.8f), marble, gold);
            }

            // Gently arched golden-wood trellis rafters spanning overhead
            for (int k = -2; k <= 2; k++)
            {
                float rz = k * 0.75f;
                b.Beam(new Vector3(-6.7f, 5.75f, rz), new Vector3(0f, 7.15f, rz), 0.11f, 5, gold);
                b.Beam(new Vector3(0f, 7.15f, rz), new Vector3(6.7f, 5.75f, rz), 0.11f, 5, gold);
            }
            // Cascading blossom garlands draped along the arch
            var rng = new System.Random(6012);
            for (int i = 0; i < 19; i++)
            {
                float t = (i / 18f) * 2f - 1f; // -1..1
                float bx = t * 6.4f;
                float by = 5.78f + (1f - Mathf.Abs(t)) * 1.38f;
                float bz = ((i % 3) - 1) * 1.15f;
                int col = (i % 3 == 0) ? leaf : (i % 3 == 1 ? pink : ivory);
                b.Blob(new Vector3(bx, by + 0.15f, bz), new Vector3(0.75f, 0.42f, 0.65f), 0, 0.24f, 6020 + i, col, leaf, 0.35f);
                if (i % 2 == 0)
                {
                    float hang = 0.6f + (float)rng.NextDouble() * 0.75f;
                    b.Beam(new Vector3(bx, by, bz), new Vector3(bx, by - hang, bz), 0.045f, 4, leaf);
                    b.Octa(new Vector3(bx, by - hang, bz), 0.16f, (i % 4 == 0) ? ivory : pink);
                }
            }
            return b.Build("HeavenPergola60");
        }

        static AssetMesh BuildGoldenHarpMonument60()
        {
            var b = new MeshBuilder { TwoSided = true };
            int marble = b.Col(new Color(0.95f, 0.93f, 0.89f), 0.22f);
            int shade = b.Col(new Color(0.82f, 0.80f, 0.76f), 0.18f);
            int gold = b.Col(new Color(0.96f, 0.80f, 0.28f), 0.72f, 0.25f);
            int stringCol = b.Col(new Color(1.0f, 0.95f, 0.72f), 0.5f, 1.3f);

            // Stepped octagonal marble pedestal
            b.Cylinder(new Vector3(0f, -0.05f, 0f), 1.85f, 1.75f, 0.35f, 8, shade, marble);
            b.Cylinder(new Vector3(0f, 0.30f, 0f), 1.35f, 1.25f, 0.95f, 8, marble, gold);
            // Sculpted grand golden harp frame (column, soundboard, curved neck)
            b.Beam(new Vector3(-0.75f, 1.25f, 0f), new Vector3(-0.95f, 4.75f, 0f), 0.14f, 6, gold);
            b.Beam(new Vector3(0.65f, 1.25f, 0f), new Vector3(0.92f, 3.85f, 0f), 0.18f, 6, gold);
            b.Beam(new Vector3(-0.95f, 4.75f, 0f), new Vector3(0.05f, 4.40f, 0f), 0.13f, 6, gold);
            b.Beam(new Vector3(0.05f, 4.40f, 0f), new Vector3(0.92f, 3.85f, 0f), 0.13f, 6, gold);
            b.Octa(new Vector3(-0.95f, 5.05f, 0f), 0.22f, stringCol);
            // Shimmering harp strings
            for (int s = 0; s < 6; s++)
            {
                float t = (s + 1f) / 7f;
                float x = Mathf.Lerp(-0.75f, 0.72f, t);
                float topY = Mathf.Lerp(4.65f, 3.92f, t);
                b.Beam(new Vector3(x, 1.30f, 0f), new Vector3(x, topY, 0f), 0.022f, 4, stringCol);
            }
            return b.Build("GoldenHarpMonument60");
        }

        static AssetMesh BuildLakePier60()
        {
            var b = new MeshBuilder { TwoSided = true };
            int wood = b.Col(new Color(0.72f, 0.56f, 0.38f), 0.12f);
            int woodDark = b.Col(new Color(0.54f, 0.40f, 0.26f), 0.10f);
            int marble = b.Col(new Color(0.94f, 0.92f, 0.87f), 0.20f);
            int glow = b.Col(new Color(1.0f, 0.90f, 0.55f), 0.3f, 2.0f);

            // Wooden boardwalk stretching 11u out over the azure lake
            for (int p = 0; p < 14; p++)
                b.Box(new Vector3(0f, 0.32f, p * 0.82f), new Vector3(3.4f, 0.12f, 0.72f), (p & 1) == 0 ? wood : woodDark);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 4; k++)
                {
                    float pz = k * 3.5f + 0.4f;
                    b.Cylinder(new Vector3(side * 1.55f, -2.2f, pz), 0.16f, 0.14f, 3.4f, 6, woodDark);
                    if (k == 3)
                    {
                        b.Box(new Vector3(side * 1.55f, 1.35f, pz), new Vector3(0.32f, 0.36f, 0.32f), marble);
                        b.Octa(new Vector3(side * 1.55f, 1.65f, pz), 0.18f, glow);
                    }
                }
                b.Beam(new Vector3(side * 1.55f, 1.05f, 0.4f), new Vector3(side * 1.55f, 1.05f, 10.9f), 0.055f, 4, wood);
            }
            return b.Build("HeavenLakePier60");
        }

        static AssetMesh BuildLakeLotusPads60()
        {
            var b = new MeshBuilder { TwoSided = true };
            var rng = new System.Random(6044);
            int padA = b.Col(new Color(0.28f, 0.62f, 0.26f), 0.14f);
            int padB = b.Col(new Color(0.22f, 0.52f, 0.22f), 0.14f);
            int lotusPink = b.Col(new Color(0.99f, 0.70f, 0.82f), 0.20f, 0.18f);
            int lotusWhite = b.Col(new Color(0.99f, 0.97f, 0.92f), 0.20f, 0.22f);
            int heart = b.Col(new Color(1.0f, 0.86f, 0.28f), 0.3f, 0.6f);

            void ScatterLake(Vector3 center, float rx, float rz, int count)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float rad = 0.22f + Mathf.Sqrt((float)rng.NextDouble()) * 0.68f;
                    float x = center.x + Mathf.Cos(a) * rx * rad;
                    float z = center.z + Mathf.Sin(a) * rz * rad;
                    float sz = 0.48f + (float)rng.NextDouble() * 0.45f;
                    b.SetTRS(new Vector3(x, -0.31f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), Vector3.one);
                    b.Cylinder(Vector3.zero, sz, sz, 0.05f, 7, (i & 1) == 0 ? padA : padB);
                    if (i % 2 == 0)
                    {
                        int pc = (i % 4 == 0) ? lotusWhite : lotusPink;
                        for (int k = 0; k < 5; k++)
                        {
                            float pa = k * Mathf.PI * 0.4f;
                            Vector3 p0 = new Vector3(0f, 0.08f, 0f);
                            Vector3 p1 = new Vector3(Mathf.Cos(pa) * 0.26f, 0.24f, Mathf.Sin(pa) * 0.26f);
                            Vector3 p2 = new Vector3(Mathf.Cos(pa + 0.55f) * 0.26f, 0.24f, Mathf.Sin(pa + 0.55f) * 0.26f);
                            b.TriDouble(p0, p1, p2, pc);
                        }
                        b.Octa(new Vector3(0f, 0.16f, 0f), 0.08f, heart);
                    }
                }
            }

            ScatterLake(new Vector3(86f, 0f, 62f), 40f, 28f, 44);
            ScatterLake(new Vector3(-84f, 0f, 58f), 32f, 24f, 34);
            b.ResetTransform();
            return b.Build("HeavenLotusPads60");
        }

        static AssetMesh BuildFloatingSkyIslet60(int idx)
        {
            var b = new MeshBuilder();
            int grass = b.Col(new Color(0.46f, 0.74f, 0.30f));
            int rockA = b.Col(new Color(0.76f, 0.74f, 0.70f));
            int rockB = b.Col(new Color(0.62f, 0.60f, 0.58f));
            int bark = b.Col(AssetLibrary.Bark);
            int crown = b.Col(idx % 2 == 0 ? new Color(0.99f, 0.78f, 0.86f) : new Color(0.96f, 0.82f, 0.34f));
            int crownB = b.Col(idx % 2 == 0 ? new Color(1.0f, 0.90f, 0.93f) : new Color(0.99f, 0.90f, 0.50f));
            int glow = b.Col(new Color(0.70f, 0.92f, 1.0f), 0.4f, 1.2f);
            var rng = new System.Random(6060 + idx * 17);

            b.Cylinder(new Vector3(0f, -1.4f, 0f), 10.5f, 12.2f, 2.2f, 10, rockA, grass, 0.14f, rng, rockB);
            b.Cylinder(new Vector3(0f, -15.5f, 0f), 0.1f, 10.2f, 14.2f, 10, rockB, rockA, 0.18f, rng, rockA);
            // Tree on the floating islet
            b.Cylinder(new Vector3(0f, 0.7f, 0f), 0.45f, 0.24f, 4.2f, 6, bark);
            b.Blob(new Vector3(0f, 5.6f, 0f), new Vector3(3.1f, 2.5f, 3.1f), 1, 0.22f, 6080 + idx, crown, crownB, 0.4f, -0.5f);
            b.Blob(new Vector3(1.8f, 4.5f, 0.9f), new Vector3(1.9f, 1.6f, 1.9f), 0, 0.20f, 6090 + idx, crownB, crown);
            // Tiny shimmering sky-crystal beside the tree
            b.Octa(new Vector3(-3.2f, 2.4f, 1.5f), 0.65f, glow);
            return b.Build("SkyIslet60_" + idx);
        }

        static void SpawnCelestialRainbow60(Transform parent, Vector3 pos, Quaternion rot, float radius, float width)
        {
            var mat = MaterialFactory.NewGlow(Color.white, 0.38f, false, true);
            if (mat == null) return;
            Color[] bands =
            {
                new Color(1.00f, 0.42f, 0.42f, 1f),
                new Color(1.00f, 0.70f, 0.36f, 1f),
                new Color(1.00f, 0.94f, 0.44f, 1f),
                new Color(0.48f, 0.92f, 0.58f, 1f),
                new Color(0.45f, 0.80f, 1.00f, 1f),
                new Color(0.68f, 0.56f, 0.98f, 1f)
            };
            const int Segs = 40;
            int rows = bands.Length;
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            for (int r = 0; r < rows; r++)
            {
                float rad = radius - r * (width / (rows - 1));
                for (int s = 0; s <= Segs; s++)
                {
                    float ft = s / (float)Segs;
                    float ang = Mathf.Lerp(0.08f, Mathf.PI - 0.08f, ft);
                    verts.Add(new Vector3(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad * 0.68f, 0f));
                    float endFade = Mathf.Sin(ft * Mathf.PI);
                    float edgeFade = (r == 0 || r == rows - 1) ? 0.15f : 0.72f;
                    Color c = bands[r];
                    c.a = endFade * endFade * edgeFade;
                    cols.Add(c);
                }
            }
            int stride = Segs + 1;
            for (int r = 0; r < rows - 1; r++)
                for (int s = 0; s < Segs; s++)
                {
                    int a = r * stride + s, b = a + 1, d = a + stride, c = d + 1;
                    // Double-sided translucent ribbon
                    tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d);
                    tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(a); tris.Add(d); tris.Add(c);
                }
            var mesh = new Mesh { name = "CelestialRainbow60" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("CelestialRainbow");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // ================================================================== HELL EERIE & HAUNTING DETAILS

        void BuildHellDecor60(Transform root)
        {
            // 1. Colossal Fossilized Ribcage Bone Arches curving over the 160u Obsidian Bridge & Magma Canyons!
            AssetMesh ribArch = BuildBoneRibArch60();
            float[] bridgeRibZ = { -46f, -86f, -126f };
            for (int i = 0; i < bridgeRibZ.Length; i++)
                ribArch.Spawn("BridgeBoneArch" + i, root, new Vector3(0f, 0f, bridgeRibZ[i]), Quaternion.identity, Vector3.one);
            // Giant ribcage arches spanning the East & West Magma Rivers!
            float eastRiverX = 68f + Mathf.Sin(CrossRoadZ * 0.032f) * 18f;
            float westRiverX = -70f + Mathf.Cos(CrossRoadZ * 0.029f + 0.5f) * 17f;
            ribArch.Spawn("EastCanyonRibArch", root, new Vector3(eastRiverX, 0f, CrossRoadZ), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.15f);
            ribArch.Spawn("WestCanyonRibArch", root, new Vector3(westRiverX, 0f, CrossRoadZ), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.15f);

            // 2. Swaying Hanging Iron Cages & Gibbets with trapped glowing ember-souls!
            Vector3[] gibbetSpots =
            {
                new Vector3(-7.4f, 0f, -34f), new Vector3(7.4f, 0f, -34f),
                new Vector3(-7.4f, 0f, -72f), new Vector3(7.4f, 0f, -72f),
                new Vector3(-19f, 0f, 16f), new Vector3(19f, 0f, 16f),
                new Vector3(-24f, 0f, 66f), new Vector3(24f, 0f, 66f),
                new Vector3(-17f, 0f, 142f), new Vector3(17f, 0f, 142f)
            };
            for (int i = 0; i < gibbetSpots.Length; i++)
            {
                Vector3 gp = gibbetSpots[i];
                gp.y = SampleHellHeight(gp.x, gp.z);
                float yaw = gp.x < 0f ? 90f : -90f;
                SpawnHangingCageGibbet60(root, gp, yaw);
            }

            // 3. Runic Obsidian Obelisks with hovering rotating fractured shards!
            Vector3[] obeliskSpots =
            {
                new Vector3(-24f, 0f, PlazaZ), new Vector3(24f, 0f, PlazaZ),
                new Vector3(-14f, 0f, 118f), new Vector3(14f, 0f, 118f),
                new Vector3(-22f, 0f, TempleZ - 14f), new Vector3(22f, 0f, TempleZ - 14f),
                new Vector3(-24f, 0f, TempleZ + 14f), new Vector3(24f, 0f, TempleZ + 14f)
            };
            for (int i = 0; i < obeliskSpots.Length; i++)
            {
                Vector3 op = obeliskSpots[i];
                op.y = SampleHellHeight(op.x, op.z);
                SpawnRunicObelisk60(root, op);
            }

            // 4. Boiling Torment Cauldrons with eerie amber-green sulfurous mist!
            AssetMesh cauldron = BuildTormentCauldron60();
            Vector3[] cauldronSpots =
            {
                new Vector3(-11f, 0f, PlazaZ + 20f), new Vector3(11f, 0f, PlazaZ + 20f),
                new Vector3(-13f, 0f, TempleZ - 4f), new Vector3(13f, 0f, TempleZ - 4f)
            };
            for (int i = 0; i < cauldronSpots.Length; i++)
            {
                Vector3 cp = cauldronSpots[i];
                cp.y = SampleHellHeight(cp.x, cp.z);
                cauldron.Spawn("TormentCauldron" + i, root, cp, Quaternion.Euler(0f, i * 47f, 0f), Vector3.one);
                SpawnAmbientParticles("CauldronMist" + i, root, cp + Vector3.up * 1.9f, new Vector3(1.5f, 0.4f, 1.5f),
                    new Color(0.68f, 0.92f, 0.24f, 0.48f), 0.26f, 0.65f, 3.8f, 10f, 1.3f);
            }

            // 5. Batched eerie Boneyards (bleached bone cairns, skull heaps & crooked iron spikes across Hell!)
            BuildHellBoneyardDetails60().Spawn("HellBoneyard60", root);

            // 6. Twelve circling Dark Shadow Ravens / Winged Specters gliding above the Gates & Citadel!
            for (int i = 0; i < 12; i++)
            {
                Vector3 c = i < 6 ? new Vector3(0f, 0f, 12f) : new Vector3(0f, 0f, TempleZ);
                SpawnBird60(root, false, c, 28f + (i % 4) * 16f, 22f + (i % 5) * 5f, -(0.20f + (i % 3) * 0.05f), i * 1.2f);
            }

            // 7. Drifting volcanic ashfall alongside the rising bright embers
            SpawnAmbientParticles("HellAshfall", root, new Vector3(0f, 28f, 80f), new Vector3(230f, 18f, 230f),
                new Color(0.28f, 0.22f, 0.22f, 0.45f), 0.14f, 0.32f, 9.0f, 45f, 0.6f);

            // 8. Stage 61 Dark Lord + extra boiling cauldrons, torture wheels, bone altars, geysers & chains
            BuildHellDecor61(root);
        }

        static AssetMesh BuildBoneRibArch60()
        {
            var b = new MeshBuilder();
            int bone = b.Col(new Color(0.76f, 0.72f, 0.62f), 0.12f);
            int boneDark = b.Col(new Color(0.56f, 0.52f, 0.44f), 0.10f);
            int baseRock = b.Col(new Color(0.18f, 0.14f, 0.15f), 0.16f);

            // Three staggered pairs of colossal curving bleached skeletal ribs arching 12m overhead!
            for (int pair = -1; pair <= 1; pair++)
            {
                float pz = pair * 3.4f;
                float heightScale = pair == 0 ? 1.0f : 0.84f;
                for (int side = -1; side <= 1; side += 2)
                {
                    b.Blob(new Vector3(side * 6.8f, 0.2f, pz), new Vector3(1.2f, 0.8f, 1.2f), 0, 0.28f, 6100 + pair * 7 + side, baseRock);
                    Vector3 prev = new Vector3(side * 6.7f, 0.1f, pz);
                    const int Steps = 7;
                    for (int k = 1; k <= Steps; k++)
                    {
                        float t = k / (float)Steps;
                        float ang = t * Mathf.PI * 0.48f;
                        float x = side * Mathf.Lerp(6.7f, 0.9f, Mathf.Pow(t, 1.35f));
                        float y = Mathf.Sin(ang) * 12.6f * heightScale;
                        float z = pz + Mathf.Sin(t * Mathf.PI) * 0.65f * pair;
                        Vector3 cur = new Vector3(x, y, z);
                        float rad = Mathf.Lerp(0.44f, 0.13f, t);
                        b.Beam(prev, cur, rad, 6, (k & 1) == 0 ? bone : boneDark);
                        prev = cur;
                    }
                }
            }
            return b.Build("HellBoneRibArch60");
        }

        void SpawnHangingCageGibbet60(Transform parent, Vector3 pos, float yaw)
        {
            var g = new GameObject("HangingGibbet").transform;
            g.SetParent(parent, false);
            g.localPosition = pos;
            g.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // Tall curved iron gallows post
            var pb = new MeshBuilder();
            int iron = pb.Col(new Color(0.21f, 0.19f, 0.21f), 0.50f);
            int rust = pb.Col(new Color(0.32f, 0.18f, 0.14f), 0.35f);
            pb.Box(new Vector3(0f, 0.25f, 0f), new Vector3(1.1f, 0.5f, 1.1f), iron);
            pb.Beam(new Vector3(0f, 0.3f, 0f), new Vector3(0f, 6.4f, 0f), 0.16f, 6, iron);
            pb.Beam(new Vector3(0f, 6.3f, 0f), new Vector3(0f, 6.5f, 2.35f), 0.12f, 5, iron);
            pb.Beam(new Vector3(0f, 4.9f, 0f), new Vector3(0f, 6.4f, 1.35f), 0.08f, 4, rust);
            pb.Cylinder(new Vector3(0f, 6.4f, 0f), 0.16f, 0f, 0.7f, 4, iron);
            pb.Build("GibbetPost60").Spawn("Post", g);

            // Pivoted swaying iron cage with open bars and trapped glowing ember-soul wisp inside!
            var pivot = new GameObject("CagePivot").transform;
            pivot.SetParent(g, false);
            pivot.localPosition = new Vector3(0f, 6.45f, 2.25f);
            var cb = new MeshBuilder();
            int cIron = cb.Col(new Color(0.20f, 0.18f, 0.20f), 0.55f);
            int soul = cb.Col(new Color(1.0f, 0.45f, 0.10f), 0.25f, 2.8f);
            cb.Beam(Vector3.zero, new Vector3(0f, -1.65f, 0f), 0.045f, 4, cIron); // chain
            cb.Cylinder(new Vector3(0f, -1.80f, 0f), 0.65f, 0.32f, 0.22f, 6, cIron); // cage cap
            cb.Cylinder(new Vector3(0f, -3.55f, 0f), 0.62f, 0.65f, 0.16f, 6, cIron); // cage floor
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI * 2f / 6f;
                Vector3 top = new Vector3(Mathf.Cos(a) * 0.62f, -1.78f, Mathf.Sin(a) * 0.62f);
                Vector3 bot = new Vector3(Mathf.Cos(a) * 0.62f, -3.45f, Mathf.Sin(a) * 0.62f);
                cb.Beam(top, bot, 0.036f, 4, cIron);
            }
            // Trapped glowing ember-soul inside the bars
            cb.Octa(new Vector3(0f, -2.65f, 0f), 0.28f, soul);
            cb.Build("HangingCage60").Spawn("Cage", pivot);
            _swayingCages.Add(pivot);
        }

        void SpawnRunicObelisk60(Transform parent, Vector3 pos)
        {
            var g = new GameObject("RunicObelisk").transform;
            g.SetParent(parent, false);
            g.localPosition = pos;

            var b = new MeshBuilder();
            int obs = b.Col(new Color(0.14f, 0.11f, 0.13f), 0.35f);
            int obsLight = b.Col(new Color(0.22f, 0.17f, 0.19f), 0.28f);
            int rune = b.Col(new Color(1.0f, 0.34f, 0.06f), 0.25f, 2.8f);

            b.Cylinder(new Vector3(0f, -0.2f, 0f), 1.9f, 1.5f, 0.8f, 6, obsLight, obs);
            b.Cylinder(new Vector3(0f, 0.6f, 0f), 1.15f, 0.68f, 7.2f, 6, obs, obsLight, 0f, null, obsLight);
            b.Cylinder(new Vector3(0f, 7.8f, 0f), 0.68f, 0f, 1.9f, 6, obs);
            // Glowing vertical rune inlays on 3 faces
            for (int k = 0; k < 3; k++)
            {
                float a = k * Mathf.PI * 2f / 3f;
                for (int s = 0; s < 3; s++)
                {
                    float y = 2.0f + s * 1.9f;
                    float r = Mathf.Lerp(1.06f, 0.78f, s / 2.5f);
                    b.Octa(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), 0.22f, rune);
                }
            }
            b.Build("RunicObelisk60").Spawn("Body", g);

            // Orbiting fractured obsidian shards floating around the apex!
            var orb = new GameObject("ShardRing").transform;
            orb.SetParent(g, false);
            orb.localPosition = new Vector3(0f, 8.8f, 0f);
            var sb = new MeshBuilder();
            int sObs = sb.Col(new Color(0.16f, 0.12f, 0.14f), 0.40f);
            int sGlow = sb.Col(new Color(1.0f, 0.42f, 0.10f), 0.25f, 2.5f);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f;
                Vector3 p = new Vector3(Mathf.Cos(a) * 1.45f, (k & 1) == 0 ? 0.3f : -0.3f, Mathf.Sin(a) * 1.45f);
                sb.SetTRS(p, Quaternion.Euler(20f * k, k * 45f, 15f), new Vector3(0.32f, 0.95f, 0.32f));
                sb.Octa(Vector3.zero, 1f, k % 2 == 0 ? sObs : sGlow);
            }
            sb.ResetTransform();
            sb.Build("ObeliskShards60").Spawn("Shards", orb, Vector3.zero, Quaternion.identity, Vector3.one, false);
            _obsidianOrbiters.Add(orb);
        }

        static AssetMesh BuildTormentCauldron60()
        {
            var b = new MeshBuilder { TwoSided = true };
            int iron = b.Col(new Color(0.19f, 0.17f, 0.19f), 0.55f);
            int ironRim = b.Col(new Color(0.29f, 0.24f, 0.25f), 0.58f);
            int ember = b.Col(new Color(1.0f, 0.42f, 0.08f), 0.25f, 2.6f);
            int brew = b.Col(new Color(0.72f, 0.94f, 0.22f), 0.50f, 2.2f); // eerie bubbling sulfur-lava brew!

            // Glowing coal bed underneath
            b.Cylinder(new Vector3(0f, -0.05f, 0f), 2.15f, 1.95f, 0.32f, 8, iron, ember);
            // Three heavy forged legs
            for (int k = 0; k < 3; k++)
            {
                float a = k * Mathf.PI * 2f / 3f;
                b.Beam(new Vector3(Mathf.Cos(a) * 1.55f, 0f, Mathf.Sin(a) * 1.55f),
                       new Vector3(Mathf.Cos(a) * 1.15f, 0.95f, Mathf.Sin(a) * 1.15f), 0.22f, 5, iron);
            }
            // Bulging riveted cauldron body (Lathe profile)
            Vector2[] profile =
            {
                new Vector2(0.05f, 0.55f), new Vector2(1.35f, 0.72f), new Vector2(1.85f, 1.35f),
                new Vector2(1.75f, 2.10f), new Vector2(1.48f, 2.45f), new Vector2(1.68f, 2.62f)
            };
            b.Lathe(profile, 10, iron, Vector3.zero);
            b.Cylinder(new Vector3(0f, 2.42f, 0f), 1.58f, 1.66f, 0.22f, 10, ironRim, brew);
            // Bubbling froth spheres on the surface
            b.Octa(new Vector3(0.45f, 2.68f, 0.25f), 0.22f, brew);
            b.Octa(new Vector3(-0.55f, 2.66f, -0.35f), 0.18f, brew);
            b.Octa(new Vector3(0.10f, 2.70f, -0.50f), 0.16f, brew);
            return b.Build("TormentCauldron60");
        }

        static AssetMesh BuildHellBoneyardDetails60()
        {
            var b = new MeshBuilder();
            var rng = new System.Random(6099);
            int bone = b.Col(new Color(0.78f, 0.74f, 0.65f), 0.10f);
            int boneDark = b.Col(new Color(0.56f, 0.52f, 0.45f), 0.10f);
            int iron = b.Col(new Color(0.22f, 0.19f, 0.20f), 0.52f);

            // 135 scattered skeletal cairns, protruding bleached ribs & crooked iron impaling stakes!
            for (int i = 0; i < 135; i++)
            {
                float a = i * 2.39996f + 0.85f;
                float r = 18f + Mathf.Sqrt((i + 1) / 135f) * 165f;
                float x = Mathf.Cos(a) * r, z = IslandCZ + Mathf.Sin(a) * r;
                if (Mathf.Abs(x) < 10f && z < TempleZ + 22f) continue;
                if (Mathf.Abs(z - CrossRoadZ) < 9f && Mathf.Abs(x) < 126f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(0f, PlazaZ)) < 26f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(0f, TempleZ)) < 28f) continue;
                float y = SampleHellHeight(x, z);
                if (y < 0.12f) continue;

                b.SetTRS(new Vector3(x, y, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), Vector3.one * (0.9f + (float)rng.NextDouble() * 0.6f));
                if (i % 3 == 0)
                {
                    // Bleached skeletal ribcluster erupting from ash
                    for (int k = 0; k < 3; k++)
                    {
                        float ox = (k - 1) * 0.45f;
                        b.Beam(new Vector3(ox, -0.1f, 0f), new Vector3(ox * 1.1f, 1.35f, 0.55f), 0.08f, 5, (k & 1) == 0 ? bone : boneDark);
                        b.Beam(new Vector3(ox * 1.1f, 1.35f, 0.55f), new Vector3(ox * 1.1f, 1.85f, 1.15f), 0.055f, 5, bone);
                    }
                    b.Blob(new Vector3(0f, 0.22f, -0.25f), new Vector3(0.32f, 0.28f, 0.34f), 0, 0.18f, 6200 + i, bone, boneDark);
                }
                else if (i % 3 == 1)
                {
                    // Crooked forged-iron impaling stakes
                    b.Beam(new Vector3(0f, -0.2f, 0f), new Vector3(0.25f, 2.8f, 0.15f), 0.08f, 4, iron);
                    b.Beam(new Vector3(0.55f, -0.2f, -0.35f), new Vector3(0.15f, 2.1f, -0.65f), 0.065f, 4, iron);
                    b.Beam(new Vector3(-0.45f, -0.2f, 0.35f), new Vector3(-0.75f, 1.8f, 0.55f), 0.06f, 4, iron);
                }
                else
                {
                    // Small eerie skull-and-bone cairn
                    b.Blob(new Vector3(0f, 0.18f, 0f), new Vector3(0.42f, 0.24f, 0.38f), 0, 0.25f, 6300 + i, boneDark, bone);
                    b.Blob(new Vector3(0.22f, 0.22f, 0.15f), new Vector3(0.24f, 0.22f, 0.24f), 0, 0.14f, 6350 + i, bone);
                    b.Blob(new Vector3(-0.20f, 0.20f, -0.18f), new Vector3(0.22f, 0.20f, 0.22f), 0, 0.14f, 6390 + i, bone);
                }
            }
            b.ResetTransform();
            return b.Build("HellBoneyard60");
        }

        // ================================================================== SHARED LOW-POLY BIRDS (DOVES & RAVENS)

        static AssetMesh _doveBody, _doveWingL, _doveWingR;
        static AssetMesh _ravenBody, _ravenWingL, _ravenWingR;

        void SpawnBird60(Transform parent, bool dove, Vector3 center, float radius, float height, float speed, float phase)
        {
            if (dove && _doveBody == null)
            {
                _doveBody = BuildBirdBody60(new Color(0.98f, 0.98f, 1.0f), new Color(0.95f, 0.78f, 0.28f), 0.95f);
                _doveWingL = BuildBirdWing60(true, new Color(0.96f, 0.97f, 1.0f), 0.95f);
                _doveWingR = BuildBirdWing60(false, new Color(0.96f, 0.97f, 1.0f), 0.95f);
            }
            if (!dove && _ravenBody == null)
            {
                _ravenBody = BuildBirdBody60(new Color(0.14f, 0.11f, 0.13f), new Color(1.0f, 0.42f, 0.10f), 1.35f);
                _ravenWingL = BuildBirdWing60(true, new Color(0.18f, 0.13f, 0.15f), 1.35f);
                _ravenWingR = BuildBirdWing60(false, new Color(0.18f, 0.13f, 0.15f), 1.35f);
            }
            var root = new GameObject(dove ? "HeavenDove" : "HellRaven").transform;
            root.SetParent(parent, false);
            (dove ? _doveBody : _ravenBody).Spawn("Body", root, Vector3.zero, Quaternion.identity, Vector3.one, false);
            var wL = (dove ? _doveWingL : _ravenWingL).Spawn("WingL", root, Vector3.zero, Quaternion.identity, Vector3.one, false).transform;
            var wR = (dove ? _doveWingR : _ravenWingR).Spawn("WingR", root, Vector3.zero, Quaternion.identity, Vector3.one, false).transform;

            var b = new FlyingBird60
            {
                Root = root, WingL = wL, WingR = wR, Center = center, Radius = radius,
                Height = height, Speed = speed, Phase = phase, FlapSpeed = dove ? 7.5f : 5.2f
            };
            if (dove) _heavenDoves.Add(b); else _hellRavens.Add(b);
        }

        static AssetMesh BuildBirdBody60(Color col, Color beak, float scale)
        {
            var b = new MeshBuilder { TwoSided = true };
            b.SetTRS(Vector3.zero, Quaternion.identity, Vector3.one * scale);
            int c = b.Col(col, 0.12f);
            int bk = b.Col(beak, 0.25f, col.r < 0.3f ? 1.5f : 0f);
            b.Ellipsoid(Vector3.zero, new Vector3(0.20f, 0.16f, 0.46f), 2, 6, c);
            b.Octa(new Vector3(0f, 0.04f, 0.56f), 0.11f, bk);
            b.TriDouble(new Vector3(0f, 0f, -0.35f), new Vector3(-0.24f, 0.04f, -0.82f), new Vector3(0.24f, 0.04f, -0.82f), c);
            b.ResetTransform();
            return b.Build("BirdBody60_" + scale);
        }

        static AssetMesh BuildBirdWing60(bool left, Color col, float scale)
        {
            var b = new MeshBuilder { TwoSided = true };
            b.SetTRS(Vector3.zero, Quaternion.identity, Vector3.one * scale);
            int c = b.Col(col, 0.10f);
            float s = left ? -1f : 1f;
            b.TriDouble(new Vector3(0f, 0f, 0.22f), new Vector3(0f, 0f, -0.22f), new Vector3(s * 0.68f, 0.06f, 0.05f), c);
            b.TriDouble(new Vector3(s * 0.68f, 0.06f, 0.05f), new Vector3(0f, 0f, -0.22f), new Vector3(s * 1.18f, -0.04f, -0.18f), c);
            b.ResetTransform();
            return b.Build("BirdWing60_" + (left ? "L" : "R") + scale);
        }

        // ================================================================== STAGE 60 AMBIENT ANIMATION

        void AnimateDecor60(float dt)
        {
            float t = Time.unscaledTime;

            if (ViewingRealm == 1)
            {
                for (int i = 0; i < _floatingIslets.Count && i < _isletBaseY.Count; i++)
                {
                    var isl = _floatingIslets[i];
                    if (isl == null) continue;
                    var lp = isl.localPosition;
                    lp.y = _isletBaseY[i] + Mathf.Sin(t * 0.55f + i * 1.4f) * 2.2f;
                    isl.localPosition = lp;
                }
                AnimateBirds60(_heavenDoves, t);
            }
            else if (ViewingRealm == 2)
            {
                for (int i = 0; i < _swayingCages.Count; i++)
                {
                    var cg = _swayingCages[i];
                    if (cg == null) continue;
                    float swayX = Mathf.Sin(t * 1.35f + i * 1.7f) * 6.5f;
                    float swayZ = Mathf.Cos(t * 1.05f + i * 1.1f) * 4.5f;
                    cg.localRotation = Quaternion.Euler(swayX, 0f, swayZ);
                }
                for (int i = 0; i < _obsidianOrbiters.Count; i++)
                    if (_obsidianOrbiters[i] != null) _obsidianOrbiters[i].Rotate(0f, dt * 36f, 0f, Space.Self);
                AnimateBirds60(_hellRavens, t);
            }
            AnimateDecor61(dt);
        }

        static void AnimateBirds60(List<FlyingBird60> birds, float t)
        {
            for (int i = 0; i < birds.Count; i++)
            {
                var bd = birds[i];
                if (bd.Root == null) continue;
                float ang = t * bd.Speed + bd.Phase;
                float x = bd.Center.x + Mathf.Cos(ang) * bd.Radius;
                float z = bd.Center.z + Mathf.Sin(ang) * bd.Radius;
                float y = bd.Height + Mathf.Sin(t * 0.9f + bd.Phase) * 2.4f;
                bd.Root.localPosition = new Vector3(x, y, z);
                float dir = bd.Speed >= 0f ? 1f : -1f;
                Vector3 tang = new Vector3(-Mathf.Sin(ang) * dir, 0f, Mathf.Cos(ang) * dir);
                if (tang.sqrMagnitude > 1e-4f) bd.Root.localRotation = Quaternion.LookRotation(tang, Vector3.up);
                float flap = Mathf.Sin(t * bd.FlapSpeed + bd.Phase * 2f) * 32f;
                if (bd.WingL != null) bd.WingL.localRotation = Quaternion.Euler(0f, 0f, -flap);
                if (bd.WingR != null) bd.WingR.localRotation = Quaternion.Euler(0f, 0f, flap);
            }
        }
    }
}
