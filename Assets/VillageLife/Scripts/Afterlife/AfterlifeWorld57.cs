using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Afterlife
{
    /// <summary>
    /// Stage 59: Grand 20x-Scale Authentic VillageLife Heaven &amp; Hell Worlds.
    /// - ~420-unit sculpted floating Heaven Sanctuary &amp; ~440-unit Volcanic Underworld (~24x surface area)
    /// - 160-unit grand ceremonial approach bridges + 550+ units of dressed-stone avenues
    /// - 100% VillageLife native art pipeline (MeshBuilder, AssetLibrary, CharacterBuilder, Water shader,
    ///   batched low-poly forests/flora/crags for silky 150+ FPS, directional sunlight + soft shadows)
    /// </summary>
    public sealed partial class AfterlifeManager55
    {
        const float IslandCZ = 175f;
        const float GateZ = -15f;
        const float BridgeStartZ = -175f;
        const float PlazaZ = 40f;
        const float CrossRoadZ = 95f;
        const float TempleZ = 185f;

        readonly List<Transform> _flameTips = new List<Transform>();
        readonly List<Vector3> _flameBase = new List<Vector3>();
        readonly List<Transform> _haloSpinners = new List<Transform>();
        Material _magmaPulseMat;

        // ------------------------------------------------------------------ Exact Sculpted Terrain Samplers

        static float HeavenCoastRadius(float ang)
        {
            float n1 = Noise3D.Value(new Vector3(Mathf.Cos(ang) * 1.9f + 3.1f, 0.4f, Mathf.Sin(ang) * 1.9f + 1.7f), 101);
            float n2 = Noise3D.Value(new Vector3(Mathf.Cos(ang) * 4.2f - 1.2f, 0.8f, Mathf.Sin(ang) * 4.2f + 2.4f), 107);
            float r = 198f + (n1 - 0.5f) * 34f + (n2 - 0.5f) * 12f;
            // Ensure the south gate landing (-PI/2) aligns cleanly with GateZ = -15 (dist 190 from IslandCZ = 175)
            float southFactor = Mathf.Pow(Mathf.Max(0f, -Mathf.Sin(ang)), 8f);
            return Mathf.Lerp(r, 192f, southFactor);
        }

        // Stage 74 (report 173046): proper GLSL-style smoothstep returning [0..1] (Unity's Mathf.SmoothStep takes t in [0..1], NOT edge values!)
        static float Smooth01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static float SampleHeavenHeight(float x, float z)
        {
            // Grand Ceremonial Bridge approach corridor & flat Gate Landing lip (y = -0.02f so marble Gate Apron at y = 0.06f NEVER Z-fights!)
            if (z < GateZ + 8f && Mathf.Abs(x) < 12f) return -0.02f;

            Vector2 rel = new Vector2(x, z - IslandCZ);
            float dist = rel.magnitude;
            float ang = Mathf.Atan2(rel.y, rel.x);
            float maxR = HeavenCoastRadius(ang);
            float normR = dist / Mathf.Max(1f, maxR);
            if (normR > 1.05f) return -6f;

            // Sweeping low-poly rolling paradise hills & gentle valleys
            float macro = (Noise3D.Value(new Vector3(x * 0.014f + 2.3f, 0.5f, z * 0.014f - 1.4f), 202) - 0.38f) * 16f;
            float detail = (Noise3D.Value(new Vector3(x * 0.042f - 4.1f, 1.2f, z * 0.042f + 3.2f), 203) - 0.5f) * 4.2f;
            float h = Mathf.Max(0.4f, macro + detail + 3.8f);

            // Central Grand Courtyard around (0, 40) & wide flat Gate Landing Plaza around (0, -20..30) so bridge joins seamlessly with ZERO notch!
            float dPlaza = Vector2.Distance(new Vector2(x, z), new Vector2(0f, PlazaZ));
            float plazaMask = 1f - Smooth01(24f, 44f, dPlaza);
            float gateLandingMask = (z >= GateZ - 16f && z <= GateZ + 32f) ? (1f - Smooth01(22f, 38f, Mathf.Abs(x))) : 0f;
            float mainAveMask = (z >= GateZ - 4f && z <= 138f) ? (1f - Smooth01(8.5f, 18f, Mathf.Abs(x))) : 0f;
            float crossAveMask = (Mathf.Abs(x) <= 135f) ? (1f - Smooth01(5.5f, 14f, Mathf.Abs(z - CrossRoadZ))) : 0f;
            float flatMask = Mathf.Max(Mathf.Max(plazaMask, gateLandingMask), Mathf.Max(mainAveMask, crossAveMask));
            h = Mathf.Lerp(h, -0.02f, flatMask);

            // Northern Grand Sanctuary Acropolis Terrace around (0, 185) at y = 7.5
            float dTemple = Vector2.Distance(new Vector2(x, z), new Vector2(0f, TempleZ));
            float templeMask = 1f - Smooth01(26f, 48f, dTemple);
            h = Mathf.Lerp(h, 7.5f, templeMask);

            // Smooth ceremonial ramp from z = 132 to 162 ascending to the acropolis
            if (z > 130f && z < 166f && Mathf.Abs(x) < 12f)
            {
                float rt = Smooth01(132f, 162f, z);
                float rw = 1f - Smooth01(6.5f, 12f, Mathf.Abs(x));
                h = Mathf.Lerp(h, rt * 7.5f, rw);
            }

            // Scenic hilltop overlooks for East & West Pavilions at (±115, 160)
            for (int side = -1; side <= 1; side += 2)
            {
                float dp = Vector2.Distance(new Vector2(x, z), new Vector2(side * 115f, 160f));
                if (dp < 28f) h = Mathf.Lerp(h, 6.2f, 1f - Smooth01(12f, 26f, dp));
            }

            // Eastern Azure Lake basin around (86, 62), oval 46 x 34
            float dxE = (x - 86f) / 46f, dzE = (z - 62f) / 34f;
            float dEastLake = Mathf.Sqrt(dxE * dxE + dzE * dzE);
            if (dEastLake < 1.25f)
                h = Mathf.Lerp(h, -2.6f, 1f - Smooth01(0.55f, 1.22f, dEastLake));

            // Flowing stream from Eastern Lake to exact eastern cliff edge at (x = 155, z = 62)
            if (x > 114f && x < 162f)
            {
                float streamZ = 62f + Mathf.Sin((x - 114f) * 0.05f) * 3.5f;
                float ds = Mathf.Abs(z - streamZ);
                if (ds < 11f) h = Mathf.Lerp(h, -1.75f, 1f - Smooth01(4.0f, 10.5f, ds));
            }

            // Western Blossom Lake basin around (-84, 58), oval 38 x 29
            float dxW = (x + 84f) / 38f, dzW = (z - 58f) / 29f;
            float dWestLake = Mathf.Sqrt(dxW * dxW + dzW * dzW);
            if (dWestLake < 1.25f)
                h = Mathf.Lerp(h, -2.4f, 1f - Smooth01(0.55f, 1.22f, dWestLake));

            // Gentle cliff-edge lip taper (Stage 74 reports 164821, 171133, 173046: skip across the southern gate terrace!)
            if (normR > 0.88f && !(z <= GateZ + 32f && Mathf.Abs(x) < 42f))
                h -= Smooth01(0.88f, 1.02f, normR) * 3.8f;

            return h;
        }

        static float HellCoastRadius(float ang)
        {
            float n1 = Noise3D.Value(new Vector3(Mathf.Cos(ang) * 2.1f + 7.2f, 0.9f, Mathf.Sin(ang) * 2.1f + 4.3f), 301);
            float n2 = Noise3D.Value(new Vector3(Mathf.Cos(ang) * 4.6f - 2.1f, 0.3f, Mathf.Sin(ang) * 4.6f + 1.1f), 309);
            float r = 208f + (n1 - 0.5f) * 38f + (n2 - 0.5f) * 14f;
            float southFactor = Mathf.Pow(Mathf.Max(0f, -Mathf.Sin(ang)), 8f);
            return Mathf.Lerp(r, 192f, southFactor);
        }

        static float HellMagmaChannelMask(float x, float z)
        {
            // Keep the East-West Cross-Road bridge spans at z ≈ 95 cleanly clear on top, river runs underneath!
            float eastCurveX = 68f + Mathf.Sin(z * 0.032f) * 18f;
            float dEast = Mathf.Abs(x - eastCurveX);
            float eastM = (z > 5f && z < 320f) ? (1f - Smooth01(5.5f, 15f, dEast)) : 0f;

            float westCurveX = -70f + Mathf.Cos(z * 0.029f + 0.5f) * 17f;
            float dWest = Mathf.Abs(x - westCurveX);
            float westM = (z > 8f && z < 315f) ? (1f - Smooth01(5.5f, 15f, dWest)) : 0f;

            return Mathf.Max(eastM, westM);
        }

        static float SampleHellHeight(float x, float z)
        {
            if (z < GateZ + 8f && Mathf.Abs(x) < 12f) return 0.04f;

            Vector2 rel = new Vector2(x, z - IslandCZ);
            float dist = rel.magnitude;
            float ang = Mathf.Atan2(rel.y, rel.x);
            float maxR = HellCoastRadius(ang);
            float normR = dist / Mathf.Max(1f, maxR);
            if (normR > 1.05f) return -6f;

            // Dramatic stepped volcanic basalt mesas & ridges
            float macro = Noise3D.Value(new Vector3(x * 0.016f + 5.1f, 0.3f, z * 0.016f - 2.2f), 401) * 18f;
            float crag = (Noise3D.Value(new Vector3(x * 0.05f - 1.3f, 1.1f, z * 0.05f + 6.4f), 402) - 0.5f) * 5.2f;
            float h = 1.6f + macro + crag;
            h = Mathf.Lerp(h, Mathf.Round(h * 0.45f) / 0.45f, 0.35f);

            // Flat central caldera plaza, wide Gate Landing Plaza & main ceremonial avenue
            float dPlaza = Vector2.Distance(new Vector2(x, z), new Vector2(0f, PlazaZ));
            float plazaMask = 1f - Smooth01(24f, 44f, dPlaza);
            float gateLandingMask = (z >= GateZ - 16f && z <= GateZ + 32f) ? (1f - Smooth01(22f, 38f, Mathf.Abs(x))) : 0f;
            float mainAveMask = (z >= GateZ - 4f && z <= 138f) ? (1f - Smooth01(8.5f, 18f, Mathf.Abs(x))) : 0f;
            float crossAveMask = (Mathf.Abs(x) <= 135f) ? (1f - Smooth01(5.5f, 14f, Mathf.Abs(z - CrossRoadZ))) : 0f;
            h = Mathf.Lerp(h, 0.04f, Mathf.Max(Mathf.Max(plazaMask, gateLandingMask), Mathf.Max(mainAveMask, crossAveMask)));

            // Northern Obsidian Citadel Terrace around (0, 185) at y = 8.2
            float dDais = Vector2.Distance(new Vector2(x, z), new Vector2(0f, TempleZ));
            float daisMask = 1f - Smooth01(26f, 48f, dDais);
            h = Mathf.Lerp(h, 8.2f, daisMask);

            if (z > 130f && z < 166f && Mathf.Abs(x) < 12f)
            {
                float rt = Smooth01(132f, 162f, z);
                float rw = 1f - Smooth01(6.5f, 12f, Mathf.Abs(x));
                h = Mathf.Lerp(h, rt * 8.2f, rw);
            }

            // Side monolith outpost plateaus at (±115, 160)
            for (int side = -1; side <= 1; side += 2)
            {
                float dp = Vector2.Distance(new Vector2(x, z), new Vector2(side * 115f, 160f));
                if (dp < 28f) h = Mathf.Lerp(h, 6.8f, 1f - Smooth01(12f, 26f, dp));
            }

            // Recessed magma rivers carved cleanly below the basalt banks
            float ch = HellMagmaChannelMask(x, z);
            if (ch > 0.01f) h = Mathf.Lerp(h, -2.2f, ch);

            if (normR > 0.88f && !(z <= GateZ + 32f && Mathf.Abs(x) < 42f))
                h -= Smooth01(0.88f, 1.02f, normR) * 5.2f;

            return h;
        }

        // ------------------------------------------------------------------ Colossal Sculpted Terrain Mesh

        static AssetMesh BuildIslandTerrain(bool heaven)
        {
            const int Rings = 44;
            const int Segs = 96;

            var b = new MeshBuilder();
            int grassA = b.Col(BiomeInfo.GetColor(Biome.Grassland));
            int grassB = b.Col(new Color(0.43f, 0.69f, 0.29f));
            int grassSun = b.Col(new Color(0.58f, 0.78f, 0.36f));
            int pathStone = b.Col(new Color(0.87f, 0.83f, 0.73f), 0.12f);
            int sandShore = b.Col(BiomeInfo.GetColor(Biome.Beach));
            int cliffLight = b.Col(new Color(0.76f, 0.74f, 0.70f));
            int cliffDark = b.Col(new Color(0.60f, 0.59f, 0.58f));

            int basaltA = b.Col(new Color(0.24f, 0.20f, 0.20f), 0.12f);
            int basaltB = b.Col(new Color(0.19f, 0.16f, 0.17f), 0.12f);
            int ashPath = b.Col(new Color(0.32f, 0.27f, 0.26f), 0.10f);
            int scorch = b.Col(new Color(0.38f, 0.21f, 0.15f), 0.10f);
            int lavaGlow = b.Col(new Color(1.0f, 0.42f, 0.08f), 0.25f, 2.2f);
            int obsidianCliff = b.Col(new Color(0.14f, 0.12f, 0.13f), 0.18f);

            var pts = new Vector3[Rings + 1, Segs];
            Vector3 center = new Vector3(0f, heaven ? SampleHeavenHeight(0f, IslandCZ) : SampleHellHeight(0f, IslandCZ), IslandCZ);

            for (int r = 1; r <= Rings; r++)
            {
                // Slightly denser rings near center and cliffs for crisp terrain silhouettes
                float fr = r / (float)Rings;
                for (int s = 0; s < Segs; s++)
                {
                    float ang = s * Mathf.PI * 2f / Segs;
                    float maxR = heaven ? HeavenCoastRadius(ang) : HellCoastRadius(ang);
                    float rad = maxR * fr;
                    float x = Mathf.Cos(ang) * rad;
                    float z = IslandCZ + Mathf.Sin(ang) * rad;
                    float y = heaven ? SampleHeavenHeight(x, z) : SampleHellHeight(x, z);
                    pts[r, s] = new Vector3(x, y, z);
                }
            }

            int PickTopColor(Vector3 p, Vector3 n, int hash)
            {
                if (heaven)
                {
                    if (p.y < -0.20f) return sandShore;
                    if (n.y < 0.72f) return (hash & 1) == 0 ? cliffLight : cliffDark;
                    if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(0f, PlazaZ)) < 25f) return pathStone;
                    if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(0f, TempleZ)) < 26f) return pathStone;
                    if (Mathf.Abs(p.x) < 6.4f && p.z >= GateZ - 3f && p.z <= TempleZ) return pathStone;
                    if (Mathf.Abs(p.z - CrossRoadZ) < 5.0f && Mathf.Abs(p.x) < 126f) return pathStone;
                    int mod = Mathf.Abs(hash) % 5;
                    return mod == 0 ? grassSun : (mod <= 2 ? grassA : grassB);
                }
                else
                {
                    if (p.y < -0.85f) return lavaGlow;
                    if (p.y < -0.18f) return scorch;
                    if (n.y < 0.70f) return obsidianCliff;
                    if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(0f, PlazaZ)) < 25f) return ashPath;
                    if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(0f, TempleZ)) < 26f) return ashPath;
                    if (Mathf.Abs(p.x) < 6.4f && p.z >= GateZ - 3f && p.z <= TempleZ) return ashPath;
                    if (Mathf.Abs(p.z - CrossRoadZ) < 5.0f && Mathf.Abs(p.x) < 126f) return ashPath;
                    return (hash & 1) == 0 ? basaltA : basaltB;
                }
            }

            void EmitTopTri(Vector3 a, Vector3 bPt, Vector3 c, int hash)
            {
                Vector3 n = Vector3.Cross(bPt - a, c - a);
                if (n.y < 0f) { var tmp = bPt; bPt = c; c = tmp; n = -n; }
                Vector3 mid = (a + bPt + c) / 3f;
                int col = PickTopColor(mid, n.normalized, hash);
                b.RawTri(a, bPt, c, col);
            }

            for (int s = 0; s < Segs; s++)
                EmitTopTri(center, pts[1, s], pts[1, (s + 1) % Segs], s * 7);

            for (int r = 1; r < Rings; r++)
            {
                for (int s = 0; s < Segs; s++)
                {
                    int sn = (s + 1) % Segs;
                    Vector3 p00 = pts[r, s], p01 = pts[r, sn], p10 = pts[r + 1, s], p11 = pts[r + 1, sn];
                    int h = r * 31 + s * 13;
                    if (((r + s) & 1) == 0)
                    {
                        EmitTopTri(p00, p10, p11, h);
                        EmitTopTri(p00, p11, p01, h + 1);
                    }
                    else
                    {
                        EmitTopTri(p00, p10, p01, h);
                        EmitTopTri(p10, p11, p01, h + 1);
                    }
                }
            }

            // Monumental sculpted cliff skirt & rocky underside
            int underA = heaven ? cliffLight : obsidianCliff;
            int underB = heaven ? cliffDark : basaltB;
            var under1 = new Vector3[Segs];
            var under2 = new Vector3[Segs];
            for (int s = 0; s < Segs; s++)
            {
                float ang = s * Mathf.PI * 2f / Segs;
                float maxR = heaven ? HeavenCoastRadius(ang) : HellCoastRadius(ang);
                float jag = Noise3D.Value(new Vector3(Mathf.Cos(ang) * 3.5f, 2f, Mathf.Sin(ang) * 3.5f), heaven ? 501 : 601);
                float r1 = maxR * (heaven ? 0.86f : 1.05f);
                float r2 = maxR * (heaven ? 0.45f : 1.14f);
                under1[s] = new Vector3(Mathf.Cos(ang) * r1, heaven ? -18f - jag * 14f : -7f - jag * 3f, IslandCZ + Mathf.Sin(ang) * r1);
                under2[s] = new Vector3(Mathf.Cos(ang) * r2, heaven ? -48f - jag * 16f : -16f, IslandCZ + Mathf.Sin(ang) * r2);
            }
            Vector3 keelApex = new Vector3(0f, heaven ? -74f : -18f, IslandCZ);
            Vector3 inside = new Vector3(0f, -6f, IslandCZ);
            for (int s = 0; s < Segs; s++)
            {
                int sn = (s + 1) % Segs;
                int c = (s & 1) == 0 ? underA : underB;
                b.Quad(pts[Rings, s], pts[Rings, sn], under1[sn], under1[s], c, inside);
                b.Quad(under1[s], under1[sn], under2[sn], under2[s], (s & 1) == 0 ? underB : underA, inside);
                if (heaven) b.Tri(under2[s], under2[sn], keelApex, c, inside);
            }

            return b.Build(heaven ? "HeavenTerrain59" : "HellTerrain59");
        }

        // ------------------------------------------------------------------ HEAVEN («Великий Небесний Сад»)

        void BuildHeavenWorld(Transform root)
        {
            // 1. Colossal sculpted floating paradise island (~410u diameter!) + exact MeshCollider for zero-clip walking!
            var heavenTerrGo = BuildIslandTerrain(true).Spawn("HeavenTerrain", root);
            RegisterTerrainCollider63(heavenTerrGo, true);
            BuildObstacles63(true);

            // 2. Smooth oval Water Lakes & inner East Stream (strictly inside island — no water spilling off the island edge!)
            SpawnOvalWater("HeavenEastLake", root, new Vector3(86f, -0.35f, 62f), 43f, 31f);
            SpawnOvalWater("HeavenWestLake", root, new Vector3(-84f, -0.35f, 58f), 35f, 26f);
            SpawnRectWater("HeavenEastStream", root, new Vector3(124f, -0.42f, 62f), 30f, 10.0f);

            // 3. Grand 160-unit Ceremonial Bridge (z = -175 to -15, width 12.5) + lanterns along the whole avenue!
            BuildHeavenBridge().Spawn("HeavenBridge", root);
            for (int i = 0; i < 14; i++)
            {
                float z = -22f - i * 11.2f;
                AssetLibrary.CemeteryLantern().Spawn("BridgeLanternL" + i, root, new Vector3(-5.8f, 0.42f, z), Quaternion.identity, Vector3.one * 1.15f);
                AssetLibrary.CemeteryLantern().Spawn("BridgeLanternR" + i, root, new Vector3(5.8f, 0.42f, z), Quaternion.identity, Vector3.one * 1.15f);
            }

            // 4. Monumental Golden Arch (Золоті Ворота Раю) at z = -15
            BuildGoldenGate().Spawn("GoldenGate", root, new Vector3(0f, 0f, GateZ), Quaternion.identity, Vector3.one);
            var veilMat = MaterialFactory.NewGlow(new Color(1.0f, 0.94f, 0.72f, 0.22f), 0.85f, true);
            if (veilMat != null)
            {
                var vGo = new GameObject("GateVeil");
                vGo.transform.SetParent(root, false);
                vGo.transform.localPosition = new Vector3(0f, 5.0f, GateZ);
                vGo.AddComponent<MeshFilter>().sharedMesh = BuildQuadMesh("GateVeilMesh", 8.6f, 9.8f);
                var mr = vGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = veilMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 5. Six Winged Guardian Angels built with real CharacterBuilder + sculpted feathered wings (placed flush on plinths/ground — zero clipping!)
            BuildAngelCharacter(root, new Vector3(-7.4f, Mathf.Max(0.56f, SampleTerrainSurfaceY(true, -7.4f, GateZ - 0.3f) + 0.56f), GateZ - 0.3f), 165f, 1.48f, 0);
            BuildAngelCharacter(root, new Vector3(7.4f, Mathf.Max(0.56f, SampleTerrainSurfaceY(true, 7.4f, GateZ - 0.3f) + 0.56f), GateZ - 0.3f), 195f, 1.48f, 1);
            BuildAngelCharacter(root, new Vector3(-9.5f, SampleTerrainSurfaceY(true, -9.5f, PlazaZ - 14f), PlazaZ - 14f), 155f, 1.28f, 2);
            BuildAngelCharacter(root, new Vector3(9.5f, SampleTerrainSurfaceY(true, 9.5f, PlazaZ - 14f), PlazaZ - 14f), 205f, 1.28f, 2);
            BuildAngelCharacter(root, new Vector3(-11f, SampleTerrainSurfaceY(true, -11f, TempleZ - 20f), TempleZ - 20f), 160f, 1.38f, 0);
            BuildAngelCharacter(root, new Vector3(11f, SampleTerrainSurfaceY(true, 11f, TempleZ - 20f), TempleZ - 20f), 200f, 1.38f, 1);

            // 6. Grand Courtyard Fountain at (0, 40) with animated Water!
            BuildHeavenFountain().Spawn("HeavenFountain", root, new Vector3(0f, 0f, PlazaZ), Quaternion.identity, Vector3.one);
            SpawnOvalWater("FountainWater", root, new Vector3(0f, 1.02f, PlazaZ), 5.6f, 5.6f);

            // 7. Northern Grand Sanctuary Rotunda at (0, 185) + East & West Hilltop Pavilions!
            BuildHeavenRotunda(1.65f).Spawn("GrandHeavenRotunda", root, new Vector3(0f, SampleHeavenHeight(0f, TempleZ), TempleZ), Quaternion.identity, Vector3.one);
            BuildHeavenRotunda(0.95f).Spawn("WestPavilion", root, new Vector3(-115f, SampleHeavenHeight(-115f, 160f), 160f), Quaternion.identity, Vector3.one);
            BuildHeavenRotunda(0.95f).Spawn("EastPavilion", root, new Vector3(115f, SampleHeavenHeight(115f, 160f), 160f), Quaternion.identity, Vector3.one);

            // 8. Avenue lanterns & courtyard benches (VillageLife AssetLibrary!)
            for (int i = 0; i < 10; i++)
            {
                float z = 0f + i * 16f;
                if (Mathf.Abs(z - PlazaZ) < 18f) continue;
                AssetLibrary.CemeteryLantern().Spawn("AveLampL" + i, root, new Vector3(-6.8f, SampleHeavenHeight(-6.8f, z), z), Quaternion.identity, Vector3.one);
                AssetLibrary.CemeteryLantern().Spawn("AveLampR" + i, root, new Vector3(6.8f, SampleHeavenHeight(6.8f, z), z), Quaternion.identity, Vector3.one);
            }
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f + Mathf.PI * 0.125f;
                float bx = Mathf.Cos(a) * 14.5f, bz = PlazaZ + Mathf.Sin(a) * 14.5f;
                AssetLibrary.CemeteryBench().Spawn("PlazaBench" + i, root, new Vector3(bx, SampleHeavenHeight(bx, bz), bz), Quaternion.Euler(0f, -a * Mathf.Rad2Deg - 90f, 0f), Vector3.one);
            }

            // 9. Batched Lush Paradise Forests (~280 trees), Bushes, Mossy Boulders & 1,600+ Grass/Flowers!
            BuildHeavenBatchedForest().Spawn("HeavenForest59", root);
            BuildHeavenMeadowScenery().Spawn("HeavenMeadowFlora59", root, Vector3.zero, Quaternion.identity, Vector3.one, false);

            // 10. Stage 90 (report_20261210_112327): ONE colossal, continuous, smooth-shaded pure-white cloud bed
            // cradling the entire Heaven island seamlessly (replaces scattered grey-faceted cloud chunks!).
            SpawnHeavenGiantCloud90(root);

            // 11. Subtle golden sunlight motes drifting through the garden
            SpawnAmbientParticles("HeavenMotes", root, new Vector3(0f, 6f, 60f), new Vector3(180f, 14f, 180f),
                new Color(1.0f, 0.94f, 0.68f, 0.50f), 0.18f, 0.42f, 5.5f, 38f, 0.75f);

            // 12. Stage 60 enchanting Heaven details + Stage 63 Radiant Divine Spirit above the Sanctuary!
            BuildHeavenDecor60(root);
            BuildDivineSpirit63(root);
        }

        /// <summary>Stage 90 (report_20261210_112327): ONE massive smooth-shaded continuous pure-white cloud base cradling the entire Heaven island.</summary>
        void SpawnHeavenGiantCloud90(Transform root)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            void AddSmoothDome(Vector3 center, float rx, float ry, float rz)
            {
                const int latSegs = 10, lonSegs = 18;
                int baseV = verts.Count;
                for (int iy = 0; iy <= latSegs; iy++)
                {
                    float phi = (iy / (float)latSegs - 0.5f) * Mathf.PI;
                    float sp = Mathf.Sin(phi), cp = Mathf.Cos(phi);
                    float yShape = sp < 0f ? sp * 0.72f : sp;
                    for (int ix = 0; ix <= lonSegs; ix++)
                    {
                        float th = (ix / (float)lonSegs) * Mathf.PI * 2f;
                        float ct = Mathf.Cos(th), st = Mathf.Sin(th);
                        verts.Add(center + new Vector3(cp * ct * rx, yShape * ry, cp * st * rz));
                        norms.Add(new Vector3(cp * ct / rx, sp / ry, cp * st / rz).normalized);
                    }
                }
                int stride = lonSegs + 1;
                for (int iy = 0; iy < latSegs; iy++)
                    for (int ix = 0; ix < lonSegs; ix++)
                    {
                        int a = baseV + iy * stride + ix, b = a + 1, c = a + stride, d = c + 1;
                        tris.Add(a); tris.Add(c); tris.Add(b);
                        tris.Add(b); tris.Add(c); tris.Add(d);
                    }
            }

            // 1. Massive smooth continuous cloud bed cradling the Heaven island (organic gently undulating skirt, zero flower-petal discs!)
            AddSmoothDome(new Vector3(0f, -54f, IslandCZ), 240f, 40f, 240f);
            AddSmoothDome(new Vector3(0f, -68f, IslandCZ), 205f, 34f, 205f);

            // 2. Soft organically varied overlapping cloud billows hugging strictly under the rim
            var cRng = new System.Random(7773);
            for (int i = 0; i < 36; i++)
            {
                float a = i * Mathf.PI * 2f / 36f + ((float)cRng.NextDouble() - 0.5f) * 0.08f;
                float r = HeavenCoastRadius(a) + 4f + (float)cRng.NextDouble() * 24f;
                float x = Mathf.Cos(a) * r;
                float z = IslandCZ + Mathf.Sin(a) * r;
                float puffR = 28f + (float)cRng.NextDouble() * 26f;
                float ry = puffR * (0.28f + (float)cRng.NextDouble() * 0.14f);
                float y = (Mathf.Abs(x) < 42f && z < GateZ + 28f) ? (-34f - ry) : (-12f - ry - (float)cRng.NextDouble() * 8f);
                AddSmoothDome(new Vector3(x, y, z), puffR, ry, puffR * (0.85f + (float)cRng.NextDouble() * 0.25f));
            }

            var mesh = new Mesh { name = "HeavenGiantCloud90" };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var go = new GameObject("HeavenGiantCloud90");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialFactory.GetLit(new Color(0.98f, 0.99f, 1.00f), 0.02f, 0.24f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        static AssetMesh BuildHeavenBatchedForest()
        {
            var b = new MeshBuilder();
            var rng = new System.Random(5901);
            int bark = b.Col(AssetLibrary.Bark), barkDark = b.Col(AssetLibrary.BarkDark);
            int[] leafA =
            {
                b.Col(new Color(0.36f, 0.66f, 0.25f)), // meadow green
                b.Col(new Color(0.46f, 0.74f, 0.28f)), // sunlit emerald
                b.Col(new Color(0.95f, 0.79f, 0.32f)), // golden oak
                b.Col(new Color(0.98f, 0.78f, 0.85f)), // cherry blossom
                b.Col(new Color(0.18f, 0.44f, 0.28f))  // cypress / pine
            };
            int[] leafB =
            {
                b.Col(new Color(0.27f, 0.54f, 0.21f)),
                b.Col(new Color(0.35f, 0.62f, 0.23f)),
                b.Col(new Color(0.98f, 0.88f, 0.46f)),
                b.Col(new Color(0.99f, 0.90f, 0.93f)),
                b.Col(new Color(0.13f, 0.35f, 0.23f))
            };
            int rockA = b.Col(new Color(0.58f, 0.57f, 0.55f)), rockB = b.Col(new Color(0.47f, 0.46f, 0.45f)), moss = b.Col(new Color(0.40f, 0.58f, 0.27f));

            // 290 varied trees planted flush on the sculpted rolling hills!
            for (int i = 0; i < 290; i++)
            {
                float a = i * 2.39996f + 0.25f;
                float r = 24f + Mathf.Sqrt((i + 1) / 290f) * 165f;
                float x = Mathf.Cos(a) * r;
                float z = IslandCZ + Mathf.Sin(a) * r;
                if (Mathf.Abs(x) < 12f && z < TempleZ + 28f) continue;
                if (Mathf.Abs(z - CrossRoadZ) < 11f && Mathf.Abs(x) < 130f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(0f, PlazaZ)) < 29f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(0f, TempleZ)) < 32f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(-115f, 160f)) < 16f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(115f, 160f)) < 16f) continue;
                float maxR = HeavenCoastRadius(Mathf.Atan2(z - IslandCZ, x));
                if (Vector2.Distance(new Vector2(x, z), new Vector2(0f, IslandCZ)) > maxR - 10f) continue;

                float y = SampleHeavenHeight(x, z);
                if (y < 0.2f) continue;

                float sc = 1.05f + (float)rng.NextDouble() * 0.85f;
                b.SetTRS(new Vector3(x, y - 0.18f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), Vector3.one * sc);

                int kind = i % 5;
                if (kind == 4)
                {
                    // VillageLife tiered pine / cypress
                    b.Cylinder(Vector3.zero, 0.24f, 0.12f, 1.8f, 6, barkDark);
                    float py = 1.2f;
                    for (int t = 0; t < 3; t++)
                    {
                        float pr = 1.65f - t * 0.38f, ph = 1.6f - t * 0.15f;
                        b.Cylinder(new Vector3(0f, py, 0f), pr, 0f, ph, 7, (t & 1) == 0 ? leafA[4] : leafB[4], leafA[4], 0.12f, rng);
                        py += ph * 0.62f;
                    }
                }
                else
                {
                    float h = 2.7f + (i % 3) * 0.35f;
                    b.Cylinder(Vector3.zero, 0.32f, 0.17f, h, 6, bark, barkDark, 0.10f, rng, barkDark);
                    b.Beam(new Vector3(0f, h * 0.62f, 0f), new Vector3(0.85f, h * 0.96f, 0.2f), 0.09f, 4, bark);
                    int ca = leafA[kind], cb = leafB[kind];
                    b.Blob(new Vector3(0f, h + 0.7f, 0f), new Vector3(1.75f, 1.45f, 1.75f), 1, 0.22f, 1000 + i, ca, cb, 0.40f, -0.55f);
                    b.Blob(new Vector3(0.9f, h + 0.15f, 0.3f), new Vector3(1.05f, 0.90f, 1.05f), 0, 0.20f, 2000 + i, cb, ca, 0.35f, -0.5f);
                    b.Blob(new Vector3(-0.8f, h + 0.25f, -0.45f), new Vector3(1.1f, 0.92f, 1.1f), 0, 0.20f, 3000 + i, ca, cb, 0.35f, -0.5f);
                }
            }

            // 130 bushes & mossy rocks
            for (int i = 0; i < 130; i++)
            {
                float a = i * 2.39996f + 1.4f;
                float r = 20f + Mathf.Sqrt((i + 1) / 130f) * 165f;
                float x = Mathf.Cos(a) * r, z = IslandCZ + Mathf.Sin(a) * r;
                if (Mathf.Abs(x) < 9.5f && z < TempleZ + 22f) continue;
                float y = SampleHeavenHeight(x, z);
                if (y < 0.15f) continue;
                b.SetTRS(new Vector3(x, y - 0.08f, z), Quaternion.Euler(0f, i * 47f, 0f), Vector3.one * (0.9f + (i % 4) * 0.35f));
                if (i % 3 == 0)
                    b.Blob(new Vector3(0f, 0.30f, 0f), new Vector3(1.15f, 0.72f, 0.95f), 0, 0.30f, 4000 + i, rockA, rockB, 0.45f, -0.45f, moss);
                else
                    b.Blob(new Vector3(0f, 0.48f, 0f), new Vector3(0.88f, 0.62f, 0.88f), 0, 0.25f, 5000 + i, leafA[0], leafB[0], 0.40f, -0.55f);
            }

            b.ResetTransform();
            return b.Build("HeavenBatchedForest59");
        }

        static AssetMesh BuildHeavenMeadowScenery()
        {
            var b = new MeshBuilder();
            var rng = new System.Random(5911);
            for (int i = 0; i < 1450; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 14f + Mathf.Sqrt((float)rng.NextDouble()) * 172f;
                float x = Mathf.Cos(a) * r, z = IslandCZ + Mathf.Sin(a) * r;
                if (Mathf.Abs(x) < 7.5f && z < TempleZ + 20f) continue;
                if (Mathf.Abs(z - CrossRoadZ) < 6.2f && Mathf.Abs(x) < 126f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(0f, PlazaZ)) < 25f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(0f, TempleZ)) < 26f) continue;
                float y = SampleHeavenHeight(x, z);
                if (y < 0.15f) continue;
                b.SetTRS(new Vector3(x, y, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), Vector3.one * (1.0f + (float)rng.NextDouble() * 0.55f));
                int pick = rng.Next(10);
                if (pick < 6) AssetLibrary.AddGrassTuft(b, rng, false);
                else if (pick < 9) AssetLibrary.AddFlower(b, rng);
                else AssetLibrary.AddPebbles(b, rng, false);
            }
            b.ResetTransform();
            return b.Build("HeavenMeadowScenery59");
        }

        static AssetMesh BuildHeavenBridge()
        {
            var b = new MeshBuilder { TwoSided = true };
            int marble = b.Col(new Color(0.94f, 0.92f, 0.87f), 0.18f);
            int marbleDark = b.Col(new Color(0.80f, 0.78f, 0.73f), 0.15f);
            int paver = b.Col(new Color(0.88f, 0.84f, 0.74f), 0.12f);
            int gold = b.Col(new Color(0.92f, 0.76f, 0.28f), 0.65f, 0.15f);

            float len = GateZ - BridgeStartZ + 4f; // 164 units long!
            float midZ = (BridgeStartZ + GateZ) * 0.5f;

            // Grand dressed-stone deck (top at y = 0.00f) + raised golden carpet (top at y = 0.11f) + flush marble Gate Apron (top at y = 0.08f, cleanly above terrain y = 0.00f -> ZERO Z-fighting!)
            b.Box(new Vector3(0f, -0.55f, midZ), new Vector3(12.5f, 1.1f, len), marbleDark, paver);
            b.Box(new Vector3(0f, 0.08f, midZ), new Vector3(4.2f, 0.06f, len - 2f), gold);
            // Stage 74 (report 171133 + Z-fighting fix): marble Gate Apron top at y = 0.06f, cleanly above terrain y = 0.00f
            b.Box(new Vector3(0f, -0.30f, GateZ + 4.5f), new Vector3(18.5f, 0.72f, 12.5f), marbleDark, paver);

            // Carved marble balustrades & ceremonial pillars along both sides
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 5.9f;
                b.Box(new Vector3(sx, 0.28f, midZ), new Vector3(0.65f, 0.56f, len), marble, marbleDark);
                b.Box(new Vector3(sx, 1.18f, midZ), new Vector3(0.45f, 0.16f, len), marble, gold);
                for (int p = 0; p < 38; p++)
                {
                    float pz = GateZ - 3.5f - p * 4.2f;
                    if (pz < BridgeStartZ) break;
                    b.Cylinder(new Vector3(sx, 0.56f, pz), 0.14f, 0.12f, 0.58f, 6, marble);
                }
            }
            // Monumental stone viaduct piers descending into the clouds
            for (int k = 0; k < 10; k++)
            {
                float pz = GateZ - 12f - k * 16.5f;
                if (pz < BridgeStartZ) break;
                b.Box(new Vector3(-4.6f, -12f, pz), new Vector3(2.2f, 23f, 2.6f), marbleDark);
                b.Box(new Vector3(4.6f, -12f, pz), new Vector3(2.2f, 23f, 2.6f), marbleDark);
                b.Box(new Vector3(0f, -2.0f, pz), new Vector3(11.6f, 1.8f, 2.2f), marble);
            }
            // Ceremonial starting portal steps at the far south end (z = -175)
            b.Box(new Vector3(0f, -0.2f, BridgeStartZ - 1.5f), new Vector3(15f, 0.8f, 4.5f), marbleDark, marble);
            return b.Build("HeavenBridge59");
        }

        static AssetMesh BuildGoldenGate()
        {
            var b = new MeshBuilder { TwoSided = true };
            int marble = b.Col(new Color(0.95f, 0.93f, 0.88f), 0.22f);
            int marbleShade = b.Col(new Color(0.82f, 0.80f, 0.75f), 0.18f);
            int gold = b.Col(new Color(0.95f, 0.78f, 0.26f), 0.72f, 0.22f);
            int goldBright = b.Col(new Color(1.0f, 0.90f, 0.45f), 0.55f, 1.4f);

            // Grand scale archway matching the 12.5m wide ceremonial bridge!
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * 4.9f;
                b.Box(new Vector3(px, 0.35f, 0f), new Vector3(2.7f, 0.70f, 2.7f), marbleShade, marble);
                b.Box(new Vector3(px, 0.85f, 0f), new Vector3(2.2f, 0.32f, 2.2f), marble, gold);
                b.Cylinder(new Vector3(px, 1.0f, 0f), 0.84f, 0.72f, 8.2f, 10, marble, marbleShade, 0f, null, marbleShade);
                b.Cylinder(new Vector3(px, 3.0f, 0f), 0.90f, 0.90f, 0.24f, 10, gold);
                b.Cylinder(new Vector3(px, 6.8f, 0f), 0.84f, 0.84f, 0.24f, 10, gold);
                b.Box(new Vector3(px, 9.45f, 0f), new Vector3(2.2f, 0.50f, 2.2f), marble, gold);
                b.Box(new Vector3(px, 9.85f, 0f), new Vector3(2.5f, 0.30f, 2.5f), gold);

                // Angel guardian plinth
                b.Box(new Vector3(side * 7.4f, 0.26f, -0.3f), new Vector3(2.3f, 0.52f, 2.3f), marbleShade, marble);
            }

            const int Segs = 16;
            for (int i = 0; i < Segs; i++)
            {
                float a0 = Mathf.Lerp(0f, Mathf.PI, (i + 0.5f) / Segs);
                float ax = Mathf.Cos(a0) * 4.9f;
                float ay = 9.75f + Mathf.Sin(a0) * 3.85f;
                b.SetTRS(new Vector3(ax, ay, 0f), Quaternion.Euler(0f, 0f, a0 * Mathf.Rad2Deg - 90f), Vector3.one);
                b.Box(Vector3.zero, new Vector3(1.25f, 0.88f, 1.35f), (i & 1) == 0 ? gold : marble);
                b.Box(new Vector3(0f, 0.50f, 0f), new Vector3(1.35f, 0.16f, 1.48f), gold);
            }
            b.ResetTransform();

            Vector3 crest = new Vector3(0f, 14.4f, 0f);
            b.Octa(crest, 0.65f, goldBright);
            for (int r = 0; r < 8; r++)
            {
                float ang = r * Mathf.PI / 4f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                b.Beam(crest + dir * 0.55f, crest + dir * (r % 2 == 0 ? 1.65f : 1.15f), 0.07f, 5, gold);
            }
            return b.Build("GoldenGate59");
        }

        static AssetMesh BuildHeavenFountain()
        {
            var b = new MeshBuilder { TwoSided = true };
            int marble = b.Col(new Color(0.95f, 0.93f, 0.88f), 0.24f);
            int marbleShade = b.Col(new Color(0.82f, 0.80f, 0.75f), 0.20f);
            int gold = b.Col(new Color(0.94f, 0.78f, 0.28f), 0.70f, 0.20f);
            int glow = b.Col(new Color(1.0f, 0.95f, 0.72f), 0.3f, 1.8f);

            b.Cylinder(new Vector3(0f, -0.10f, 0f), 6.8f, 6.6f, 0.36f, 10, marbleShade, marble);
            b.Cylinder(new Vector3(0f, 0.24f, 0f), 6.0f, 6.2f, 0.92f, 10, marble, marbleShade);
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 0.2f + Mathf.PI * 0.1f;
                b.SetTRS(new Vector3(Mathf.Cos(a) * 5.8f, 1.22f, Mathf.Sin(a) * 5.8f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), Vector3.one);
                b.Box(Vector3.zero, new Vector3(0.58f, 0.30f, 3.85f), marble, gold);
            }
            b.ResetTransform();
            b.Cylinder(new Vector3(0f, 0.80f, 0f), 1.15f, 0.78f, 2.3f, 8, marble, marbleShade);
            b.Cylinder(new Vector3(0f, 3.0f, 0f), 1.8f, 2.2f, 0.42f, 8, gold, marble);
            b.Cylinder(new Vector3(0f, 3.38f, 0f), 0.48f, 0.28f, 1.5f, 8, marble);
            b.Octa(new Vector3(0f, 5.15f, 0f), 0.46f, glow);
            return b.Build("HeavenFountain59");
        }

        static AssetMesh BuildHeavenRotunda(float scale)
        {
            var b = new MeshBuilder { TwoSided = true };
            b.SetTRS(Vector3.zero, Quaternion.identity, Vector3.one * scale);
            int marble = b.Col(new Color(0.95f, 0.93f, 0.88f), 0.22f);
            int marbleShade = b.Col(new Color(0.83f, 0.80f, 0.75f), 0.18f);
            int floor = b.Col(new Color(0.90f, 0.85f, 0.74f), 0.16f);
            int gold = b.Col(new Color(0.94f, 0.76f, 0.26f), 0.68f, 0.18f);
            int roofTile = b.Col(new Color(0.90f, 0.72f, 0.30f), 0.45f);
            int glow = b.Col(new Color(1.0f, 0.94f, 0.72f), 0.3f, 2.0f);

            b.Cylinder(new Vector3(0f, -0.55f, 0f), 7.2f, 7.0f, 0.75f, 12, marbleShade, marble);
            b.Cylinder(new Vector3(0f, 0.20f, 0f), 6.3f, 6.2f, 0.34f, 12, marble, marbleShade);
            b.Cylinder(new Vector3(0f, 0.54f, 0f), 5.6f, 5.6f, 0.28f, 12, marble, floor);

            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2f / 10f;
                Vector3 p = new Vector3(Mathf.Cos(a) * 4.75f, 0.82f, Mathf.Sin(a) * 4.75f);
                b.Cylinder(p, 0.38f, 0.36f, 0.22f, 8, marbleShade);
                b.Cylinder(p + Vector3.up * 0.22f, 0.30f, 0.26f, 4.4f, 8, marble, marbleShade, 0f, null, marbleShade);
                b.Cylinder(p + Vector3.up * 4.62f, 0.32f, 0.42f, 0.28f, 8, gold);
            }

            b.Cylinder(new Vector3(0f, 5.68f, 0f), 5.45f, 5.55f, 0.62f, 12, marble, gold);
            Vector2[] domeProfile =
            {
                new Vector2(5.65f, 6.28f), new Vector2(5.10f, 7.35f), new Vector2(3.85f, 8.65f),
                new Vector2(2.10f, 9.60f), new Vector2(0.55f, 10.05f), new Vector2(0.02f, 10.22f)
            };
            b.Lathe(domeProfile, 12, roofTile, Vector3.zero);
            b.Cylinder(new Vector3(0f, 10.18f, 0f), 0.14f, 0.04f, 1.55f, 6, gold);
            b.Octa(new Vector3(0f, 11.9f, 0f), 0.34f, glow);

            b.Cylinder(new Vector3(0f, 0.82f, 0f), 0.90f, 0.68f, 1.05f, 8, marble, gold);
            b.Octa(new Vector3(0f, 2.2f, 0f), 0.36f, glow);
            b.ResetTransform();
            return b.Build("HeavenRotunda59_" + Mathf.RoundToInt(scale * 100f));
        }

        void BuildWaterfall(Transform root, Vector3 topEdge)
        {
            // Stage 63: Sculpted low-poly marble cliff spillway + curved cascading water ribbons + foaming mist (zero stretched flat quads!)
            var b = new MeshBuilder { TwoSided = true };
            int marble = b.Col(new Color(0.92f, 0.90f, 0.85f), 0.20f);
            int shade = b.Col(new Color(0.76f, 0.74f, 0.70f), 0.16f);
            int water = b.Col(new Color(0.32f, 0.76f, 0.96f), 0.85f, 0.22f);
            int waterDeep = b.Col(new Color(0.22f, 0.62f, 0.90f), 0.82f, 0.18f);
            int foam = b.Col(new Color(0.95f, 0.98f, 1.0f), 0.25f, 0.55f);

            // Stone spillway lip flanking the stream exit at the cliff edge
            b.Box(new Vector3(-1.2f, -0.45f, -5.8f), new Vector3(5.5f, 2.2f, 1.4f), shade, marble);
            b.Box(new Vector3(-1.2f, -0.45f, 5.8f), new Vector3(5.5f, 2.2f, 1.4f), shade, marble);
            b.Box(new Vector3(-0.6f, -1.35f, 0f), new Vector3(4.5f, 0.9f, 11.2f), shade, marble);

            // Smooth parabolic water cascade curving cleanly off the cliff into the cloud sea
            const int Steps = 14;
            for (int i = 0; i < Steps; i++)
            {
                float t0 = i / (float)Steps, t1 = (i + 1) / (float)Steps;
                float x0 = Mathf.Lerp(0.4f, 9.5f, Mathf.Sqrt(t0)), x1 = Mathf.Lerp(0.4f, 9.5f, Mathf.Sqrt(t1));
                float y0 = -t0 * t0 * 44f, y1 = -t1 * t1 * 44f;
                float w0 = Mathf.Lerp(4.8f, 3.6f, t0), w1 = Mathf.Lerp(4.8f, 3.6f, t1);
                int c = (i & 1) == 0 ? water : waterDeep;
                Vector3 a0 = new Vector3(x0, y0, -w0), b0 = new Vector3(x0, y0, w0);
                Vector3 a1 = new Vector3(x1, y1, -w1), b1 = new Vector3(x1, y1, w1);
                b.RawTri(a0, b0, b1, c);
                b.RawTri(a0, b1, a1, c);
            }
            // White foaming crest puffs along the spillway lip
            for (int k = -2; k <= 2; k++)
                b.Blob(new Vector3(1.1f + (k & 1) * 0.35f, -0.35f, k * 2.1f), new Vector3(1.05f, 0.55f, 1.15f), 0, 0.28f, 6310 + k, foam);
            b.Build("HeavenWaterfall63").Spawn("HeavenWaterfall63", root, topEdge, Quaternion.identity, Vector3.one, false);

            // Billowing waterfall mist at lip & lower cloud plunge
            SpawnAmbientParticles("WaterfallLipMist63", root, topEdge + new Vector3(1.8f, 0.2f, 0f), new Vector3(1.5f, 0.8f, 8.5f),
                new Color(0.94f, 0.98f, 1.0f, 0.55f), 0.6f, 1.5f, 2.2f, 16f, 0.9f);
            SpawnAmbientParticles("WaterfallPlungeMist63", root, topEdge + new Vector3(9.2f, -38f, 0f), new Vector3(4.5f, 3.0f, 9.5f),
                new Color(0.92f, 0.97f, 1.0f, 0.50f), 1.6f, 3.8f, 3.5f, 18f, 2.4f);
        }

        // ------------------------------------------------------------------ HELL («Велике Вулканічне Чистилище»)

        void BuildHellWorld(Transform root)
        {
            // 1. Colossal sculpted volcanic basalt island (~430u diameter!) + exact MeshCollider for zero-clip walking!
            var hellTerrGo = BuildIslandTerrain(false).Spawn("HellTerrain", root);
            RegisterTerrainCollider63(hellTerrGo, false);
            BuildObstacles63(false);

            // 2. Stage 74 + 90: Organic Swirling Volcanic Magma Sea encircled by a colossal 360-degree Obsidian Caldera Mountain Wall!
            SpawnOrganicMagmaSea74(root, new Vector3(0f, -4.4f, IslandCZ));
            SpawnHellCalderaWall90(root);

            // 3. Epic Northern Volcanic Mountain Range (3 towering sculpted low-poly volcanoes!)
            BuildVolcanoMountain(1.0f, 733).Spawn("HellMainVolcano", root, new Vector3(0f, -5f, 435f), Quaternion.identity, Vector3.one);
            BuildVolcanoMountain(0.72f, 749).Spawn("HellWestVolcano", root, new Vector3(-130f, -5f, 405f), Quaternion.Euler(0f, 45f, 0f), Vector3.one);
            BuildVolcanoMountain(0.66f, 761).Spawn("HellEastVolcano", root, new Vector3(135f, -5f, 412f), Quaternion.Euler(0f, -38f, 0f), Vector3.one);
            SpawnAmbientParticles("VolcanoPlume", root, new Vector3(0f, 88f, 435f), new Vector3(18f, 4f, 18f),
                new Color(1.0f, 0.42f, 0.12f, 0.65f), 2.2f, 5.2f, 7.5f, 32f, 5.5f);

            // 4. Grand 160-unit Obsidian Causeway (z = -175 to -15, width 12.5) + flickering iron braziers
            BuildHellBridge().Spawn("HellBridge", root);
            for (int i = 0; i < 12; i++)
            {
                float z = -23f - i * 13.0f;
                SpawnBrazier(root, new Vector3(-5.8f, 0.42f, z), i < 3);
                SpawnBrazier(root, new Vector3(5.8f, 0.42f, z), i < 3 && i % 2 == 1);
            }

            // 5. Monumental Gothic Basalt & Iron Gates of Hell (z = -15)
            BuildHellGate().Spawn("HellGate", root, new Vector3(0f, 0f, GateZ), Quaternion.identity, Vector3.one);
            SpawnBrazier(root, new Vector3(-8.8f, 0.55f, GateZ - 1.2f), true);
            SpawnBrazier(root, new Vector3(8.8f, 0.55f, GateZ - 1.2f), true);
            var heatVeil = MaterialFactory.NewGlow(new Color(1.0f, 0.30f, 0.08f, 0.20f), 0.90f, true);
            if (heatVeil != null)
            {
                var vGo = new GameObject("HellGateVeil");
                vGo.transform.SetParent(root, false);
                vGo.transform.localPosition = new Vector3(0f, 5.2f, GateZ);
                vGo.AddComponent<MeshFilter>().sharedMesh = BuildQuadMesh("HellVeilMesh59", 8.6f, 10.2f);
                var mr = vGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = heatVeil;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 6. Arched Obsidian Cross-Bridges spanning the East & West Magma Rivers along CrossRoadZ = 95!
            float eastRiverX = 68f + Mathf.Sin(CrossRoadZ * 0.032f) * 18f;
            float westRiverX = -70f + Mathf.Cos(CrossRoadZ * 0.029f + 0.5f) * 17f;
            BuildMagmaFootbridge().Spawn("EastLavaBridge", root, new Vector3(eastRiverX, 0f, CrossRoadZ), Quaternion.identity, Vector3.one);
            BuildMagmaFootbridge().Spawn("WestLavaBridge", root, new Vector3(westRiverX, 0f, CrossRoadZ), Quaternion.identity, Vector3.one);

            // 7. Grand Courtyard Fire Pits (6 pits) + Northern Grand Obsidian Citadel (0, 185) + Side Outposts
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f + 0.25f;
                float px = Mathf.Cos(a) * 15.5f, pz = PlazaZ + Mathf.Sin(a) * 15.5f;
                SpawnFirePit(root, new Vector3(px, SampleHellHeight(px, pz), pz), i % 2 == 0);
            }
            BuildHellDais(1.7f).Spawn("GrandHellCitadel", root, new Vector3(0f, SampleHellHeight(0f, TempleZ), TempleZ), Quaternion.identity, Vector3.one);
            BuildHellDais(0.95f).Spawn("WestOutpost", root, new Vector3(-115f, SampleHellHeight(-115f, 160f), 160f), Quaternion.identity, Vector3.one);
            BuildHellDais(0.95f).Spawn("EastOutpost", root, new Vector3(115f, SampleHellHeight(115f, 160f), 160f), Quaternion.identity, Vector3.one);

            // 8. Winged Underworld Guardians built with CharacterBuilder + Horns + Tail + Bat Wings!
            BuildDemonCharacter(root, new Vector3(-7.4f, Mathf.Max(0.56f, SampleTerrainSurfaceY(false, -7.4f, GateZ - 0.3f) + 0.56f), GateZ - 0.3f), 165f, 1.55f, false);
            BuildDemonCharacter(root, new Vector3(7.4f, Mathf.Max(0.56f, SampleTerrainSurfaceY(false, 7.4f, GateZ - 0.3f) + 0.56f), GateZ - 0.3f), 195f, 1.55f, false);
            BuildDemonCharacter(root, new Vector3(-11f, SampleTerrainSurfaceY(false, -11f, TempleZ - 20f), TempleZ - 20f), 160f, 1.48f, false);
            BuildDemonCharacter(root, new Vector3(11f, SampleTerrainSurfaceY(false, 11f, TempleZ - 20f), TempleZ - 20f), 200f, 1.48f, false);
            for (int d = 0; d < 6; d++)
            {
                float a = d * Mathf.PI * 2f / 6f;
                float px = Mathf.Cos(a) * 26f, pz = PlazaZ + Mathf.Sin(a) * 24f;
                BuildDemonCharacter(root, new Vector3(px, SampleTerrainSurfaceY(false, px, pz), pz), 0f, 1.28f, true);
            }

            // 9. Batched Volcanic Landscape (~160 charred dead trees, ~190 jagged basalt crags, ~750 ember rocks!)
            BuildHellBatchedLandscape().Spawn("HellBatchedLandscape59", root);

            // 10. Rising volcanic embers across the colossal caldera
            SpawnAmbientParticles("HellEmbers", root, new Vector3(0f, 3f, 80f), new Vector3(220f, 10f, 220f),
                new Color(1.0f, 0.48f, 0.12f, 0.80f), 0.18f, 0.40f, 6.0f, 65f, 1.85f);

            // 11. Stage 60 eerie & haunting Hell details (bone rib arches, swaying iron cages, runic obelisks, cauldrons, boneyard, shadow ravens, ashfall)
            BuildHellDecor60(root);
        }

        static AssetMesh BuildHellBatchedLandscape()
        {
            var b = new MeshBuilder();
            var rng = new System.Random(5955);
            int bark = b.Col(new Color(0.22f, 0.18f, 0.17f), 0.08f);
            int barkDark = b.Col(new Color(0.14f, 0.11f, 0.11f), 0.08f);
            int basaltA = b.Col(new Color(0.21f, 0.17f, 0.18f), 0.16f);
            int basaltB = b.Col(new Color(0.14f, 0.11f, 0.12f), 0.20f);
            int ember = b.Col(new Color(0.95f, 0.42f, 0.10f), 0.2f, 2.0f);

            // 340 dead volcanic trees & jagged basalt crags across the 430u volcanic island!
            for (int i = 0; i < 340; i++)
            {
                float a = i * 2.39996f + 0.4f;
                float r = 24f + Mathf.Sqrt((i + 1) / 340f) * 172f;
                float x = Mathf.Cos(a) * r, z = IslandCZ + Mathf.Sin(a) * r;
                if (Mathf.Abs(x) < 12f && z < TempleZ + 28f) continue;
                if (Mathf.Abs(z - CrossRoadZ) < 11f && Mathf.Abs(x) < 130f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(0f, PlazaZ)) < 28f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(0f, TempleZ)) < 32f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(-115f, 160f)) < 16f) continue;
                if (Vector2.Distance(new Vector2(x, z), new Vector2(115f, 160f)) < 16f) continue;
                float maxR = HellCoastRadius(Mathf.Atan2(z - IslandCZ, x));
                if (Vector2.Distance(new Vector2(x, z), new Vector2(0f, IslandCZ)) > maxR - 10f) continue;

                float y = SampleHellHeight(x, z);
                if (y < 0.15f) continue;

                float sc = 1.0f + (float)rng.NextDouble() * 1.15f;
                b.SetTRS(new Vector3(x, y - 0.20f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), Vector3.one * sc);
                if (i % 2 == 0)
                {
                    float h = 3.2f + (i % 4) * 0.55f;
                    b.Cylinder(Vector3.zero, 0.36f, 0.14f, h, 6, bark, barkDark, 0.16f, rng, barkDark);
                    b.Beam(new Vector3(0f, h * 0.60f, 0f), new Vector3(1.15f, h * 1.06f, 0.35f), 0.085f, 4, bark);
                    b.Beam(new Vector3(0f, h * 0.54f, 0f), new Vector3(-0.98f, h * 0.98f, -0.42f), 0.08f, 4, barkDark);
                }
                else
                {
                    float h = 3.2f + (i % 5) * 1.8f;
                    b.Cylinder(Vector3.zero, 1.25f, 0.28f, h, 6, basaltA, basaltB, 0.18f, rng, basaltB);
                    b.Cylinder(new Vector3(1.0f, 0f, 0.45f), 0.78f, 0.18f, h * 0.62f, 6, basaltB, basaltA, 0.16f, rng);
                }
            }

            // 700 scorched rocks & glowing ember pebbles
            for (int i = 0; i < 700; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = 16f + Mathf.Sqrt((float)rng.NextDouble()) * 176f;
                float x = Mathf.Cos(a) * r, z = IslandCZ + Mathf.Sin(a) * r;
                if (Mathf.Abs(x) < 7.5f && z < TempleZ + 20f) continue;
                float y = SampleHellHeight(x, z);
                if (y < 0.08f) continue;
                b.SetTRS(new Vector3(x, y + 0.03f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), Vector3.one * (1.0f + (float)rng.NextDouble() * 0.8f));
                if (i % 8 == 0) b.Octa(Vector3.zero, 0.14f, ember);
                else b.Blob(Vector3.zero, new Vector3(0.28f, 0.16f, 0.24f), 0, 0.3f, i + 77, basaltA);
            }

            b.ResetTransform();
            return b.Build("HellBatchedLandscape59");
        }

        // Stage 74 (report 164728): 100% mathematically periodic tileable 2D value noise (zero rectangular tile seams!)
        static float TileHash74(int ix, int iy, int seed)
        {
            uint h = (uint)(ix * 374761393 + iy * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xFFFFu) / 65535f;
        }

        static float TileNoise74(float u, float v, int period, int seed)
        {
            float gx = (u - Mathf.Floor(u)) * period;
            float gy = (v - Mathf.Floor(v)) * period;
            int x0 = Mathf.FloorToInt(gx) % period;
            int y0 = Mathf.FloorToInt(gy) % period;
            if (x0 < 0) x0 += period;
            if (y0 < 0) y0 += period;
            int x1 = (x0 + 1) % period;
            int y1 = (y0 + 1) % period;
            float tx = gx - Mathf.Floor(gx); tx = tx * tx * (3f - 2f * tx);
            float ty = gy - Mathf.Floor(gy); ty = ty * ty * (3f - 2f * ty);
            float a = Mathf.Lerp(TileHash74(x0, y0, seed), TileHash74(x1, y0, seed), tx);
            float b = Mathf.Lerp(TileHash74(x0, y1, seed), TileHash74(x1, y1, seed), tx);
            return Mathf.Lerp(a, b, ty);
        }

        /// <summary>Stage 90 (report_20261210_114253): Colossal 360-degree obsidian volcanic caldera mountain wall encircling Hell so map edges are completely hidden!</summary>
        void SpawnHellCalderaWall90(Transform root)
        {
            const int Segs = 72;
            const float InnerR = 540f, OuterR = 720f;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var rng = new System.Random(6661);
            float[] heights = new float[Segs];
            for (int i = 0; i < Segs; i++)
            {
                float a = i * Mathf.PI * 2f / Segs;
                float n = Mathf.PerlinNoise(Mathf.Cos(a) * 2.2f + 4.1f, Mathf.Sin(a) * 2.2f + 2.7f);
                float spike = (i % 5 == 0) ? 55f : 0f;
                heights[i] = 125f + n * 115f + spike + (float)rng.NextDouble() * 25f;
            }

            // Build jagged volcanic cliff curtain (inner foot -> jagged ridge peak -> outer foot)
            for (int i = 0; i < Segs; i++)
            {
                float a = i * Mathf.PI * 2f / Segs;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float midR = (InnerR + OuterR) * 0.5f + ((i % 2 == 0) ? -18f : 18f);
                verts.Add(new Vector3(ca * InnerR, -18f, IslandCZ + sa * InnerR));
                verts.Add(new Vector3(ca * midR, heights[i], IslandCZ + sa * midR));
                verts.Add(new Vector3(ca * OuterR, -24f, IslandCZ + sa * OuterR));
            }
            for (int i = 0; i < Segs; i++)
            {
                int i1 = (i + 1) % Segs;
                int a0 = i * 3, b0 = a0 + 1, c0 = a0 + 2;
                int a1 = i1 * 3, b1 = a1 + 1, c1 = a1 + 2;
                // Inner cliff face (facing inward toward Hell island!)
                tris.Add(a0); tris.Add(a1); tris.Add(b0);
                tris.Add(b0); tris.Add(a1); tris.Add(b1);
                // Outer slope
                tris.Add(b0); tris.Add(b1); tris.Add(c0);
                tris.Add(c0); tris.Add(b1); tris.Add(c1);
            }

            var mesh = new Mesh { name = "HellCalderaWall90" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();

            var go = new GameObject("HellCalderaWall90");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            // Stage 90 (report_20261210_115209): blend caldera wall smoothly into volcanic obsidian + subtle warm magma underglow so it never looks like a flat cutout!
            mr.sharedMaterial = MaterialFactory.GetLit(new Color(0.14f, 0.055f, 0.042f), 0.12f, 0.04f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        void SpawnOrganicMagmaSea74(Transform root, Vector3 pos)
        {
            var go = new GameObject("MagmaCalderaSea");
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;

            // Smooth subdivided plane with clean tiling UVs
            var mesh = new Mesh { name = "OrganicMagmaSea74" };
            // Stage 90 (report_20261210_114253): compact magma caldera sea encircled by a colossal 360-degree obsidian volcanic mountain wall!
            const int S = 18;
            const float Size = 1500f;
            var verts = new Vector3[(S + 1) * (S + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[S * S * 6];
            for (int iz = 0; iz <= S; iz++)
                for (int ix = 0; ix <= S; ix++)
                {
                    int idx = iz * (S + 1) + ix;
                    float u = ix / (float)S, v = iz / (float)S;
                    verts[idx] = new Vector3((u - 0.5f) * Size, 0f, (v - 0.5f) * Size);
                    uvs[idx] = new Vector2(u * 14f, v * 14f);
                }
            int t = 0;
            for (int iz = 0; iz < S; iz++)
                for (int ix = 0; ix < S; ix++)
                {
                    int a = iz * (S + 1) + ix, b = a + 1, c = a + S + 1, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = d;
                    tris[t++] = a; tris[t++] = d; tris[t++] = b;
                }
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
            mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;

            // High-resolution 256x256 100% seamless periodic domain-warped flowing lava texture (zero grid seams!)
            const int W = 256;
            var tex = new Texture2D(W, W, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color[W * W];
            for (int y = 0; y < W; y++)
            {
                float fy = y / (float)W;
                for (int x = 0; x < W; x++)
                {
                    float fx = x / (float)W;
                    // Strictly periodic domain warp + 4-octave periodic fBM so fx=0..1 and fy=0..1 wrap with zero visible seams
                    float wx = (TileNoise74(fx, fy, 4, 11) - 0.5f) * 0.24f + (TileNoise74(fx, fy, 8, 23) - 0.5f) * 0.08f;
                    float wy = (TileNoise74(fx, fy, 4, 37) - 0.5f) * 0.24f + (TileNoise74(fx, fy, 8, 53) - 0.5f) * 0.08f;
                    float u = fx + wx, v = fy + wy;
                    float n1 = TileNoise74(u, v, 6, 71);
                    float n2 = TileNoise74(u, v, 12, 97);
                    float n3 = TileNoise74(u, v, 24, 131);
                    float n4 = TileNoise74(fx, fy, 48, 173);
                    float h = n1 * 0.50f + n2 * 0.28f + n3 * 0.15f + n4 * 0.07f;
                    // Smooth organic gradient: dark cooled basalt crust -> glowing crimson -> molten orange -> white-hot veins
                    Color c;
                    if (h < 0.44f) c = Color.Lerp(new Color(0.10f, 0.05f, 0.05f), new Color(0.24f, 0.08f, 0.05f), h / 0.44f);
                    else if (h < 0.64f) c = Color.Lerp(new Color(0.24f, 0.08f, 0.05f), new Color(0.95f, 0.28f, 0.04f), (h - 0.44f) / 0.20f);
                    else c = Color.Lerp(new Color(0.95f, 0.28f, 0.04f), new Color(1.0f, 0.80f, 0.24f), Mathf.Clamp01((h - 0.64f) / 0.30f));
                    px[y * W + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);

            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", tex);
            if (mat.HasProperty("_EmissionColor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(1.5f, 0.75f, 0.28f)); }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.38f);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _magmaPulseMat = mat;
        }

        AssetMesh BuildMagmaSeaMesh()
        {
            var b = new MeshBuilder();
            int lava = b.Col(new Color(0.95f, 0.32f, 0.06f), 0.25f, 2.0f);
            int lavaHot = b.Col(new Color(1.0f, 0.56f, 0.12f), 0.30f, 2.8f);
            int crust = b.Col(new Color(0.15f, 0.11f, 0.11f), 0.15f);
            const int N = 34;
            const float Size = 1100f;
            float step = Size / N;
            var grid = new Vector3[N + 1, N + 1];
            for (int iz = 0; iz <= N; iz++)
                for (int ix = 0; ix <= N; ix++)
                {
                    float x = (ix - N * 0.5f) * step, z = (iz - N * 0.5f) * step;
                    float y = (Noise3D.Value(new Vector3(x * 0.015f, 0f, z * 0.015f), 711) - 0.5f) * 2.2f;
                    grid[ix, iz] = new Vector3(x, y, z);
                }
            for (int iz = 0; iz < N; iz++)
                for (int ix = 0; ix < N; ix++)
                {
                    Vector3 a = grid[ix, iz], d = grid[ix + 1, iz], c = grid[ix + 1, iz + 1], e = grid[ix, iz + 1];
                    float nv = Noise3D.Value(new Vector3(ix * 0.35f, 1.2f, iz * 0.35f), 719);
                    int col = nv > 0.60f ? crust : (nv < 0.28f ? lavaHot : lava);
                    b.RawTri(a, e, c, col);
                    b.RawTri(a, c, d, col);
                }
            var am = b.Build("MagmaSea59");
            if (am.Materials != null && am.Materials.Length > 0) _magmaPulseMat = am.Materials[0];
            return am;
        }

        static AssetMesh BuildVolcanoMountain(float scale, int seed)
        {
            var b = new MeshBuilder();
            int rockA = b.Col(new Color(0.17f, 0.13f, 0.14f), 0.14f);
            int rockB = b.Col(new Color(0.24f, 0.17f, 0.16f), 0.14f);
            int scorch = b.Col(new Color(0.36f, 0.18f, 0.12f), 0.15f);
            int lava = b.Col(new Color(1.0f, 0.42f, 0.08f), 0.25f, 2.6f);

            const int Rings = 12, Segs = 28;
            var ring = new Vector3[Rings + 1, Segs];
            for (int r = 0; r <= Rings; r++)
            {
                float t = r / (float)Rings;
                float baseRad = Mathf.Lerp(118f, 18f, Mathf.Pow(t, 0.85f)) * scale;
                float y = Mathf.Pow(t, 1.12f) * 96f * scale;
                for (int s = 0; s < Segs; s++)
                {
                    float a = s * Mathf.PI * 2f / Segs;
                    float n = Noise3D.Value(new Vector3(Mathf.Cos(a) * 2.4f, t * 3.0f, Mathf.Sin(a) * 2.4f), seed);
                    float rad = baseRad * (0.85f + n * 0.30f);
                    ring[r, s] = new Vector3(Mathf.Cos(a) * rad, y + (n - 0.5f) * 4.5f * scale, Mathf.Sin(a) * rad);
                }
            }
            Vector3 inside = new Vector3(0f, 25f * scale, 0f);
            for (int r = 0; r < Rings; r++)
                for (int s = 0; s < Segs; s++)
                {
                    int sn = (s + 1) % Segs;
                    bool isLavaVein = (s == 19 || s == 21 || s == 23) && r >= 2;
                    int col = isLavaVein ? lava : (r >= Rings - 2 ? scorch : ((r + s) & 1) == 0 ? rockA : rockB);
                    b.Quad(ring[r, s], ring[r, sn], ring[r + 1, sn], ring[r + 1, s], col, inside);
                }
            Vector3 craterCenter = new Vector3(0f, 90f * scale, 0f);
            for (int s = 0; s < Segs; s++)
                b.RawTri(craterCenter, ring[Rings, (s + 1) % Segs], ring[Rings, s], lava);

            return b.Build("HellVolcano59_" + seed);
        }

        static AssetMesh BuildHellBridge()
        {
            var b = new MeshBuilder { TwoSided = true };
            int basalt = b.Col(new Color(0.20f, 0.16f, 0.17f), 0.15f);
            int stoneTop = b.Col(new Color(0.29f, 0.24f, 0.23f), 0.12f);
            int iron = b.Col(new Color(0.25f, 0.22f, 0.23f), 0.52f);
            int ember = b.Col(new Color(0.88f, 0.34f, 0.08f), 0.25f, 1.4f);

            float len = GateZ - BridgeStartZ + 4f; // 164 units long!
            float midZ = (BridgeStartZ + GateZ) * 0.5f;

            b.Box(new Vector3(0f, -0.55f, midZ), new Vector3(12.5f, 1.15f, len), basalt, stoneTop);
            for (int k = 0; k < 22; k++)
            {
                float ez = GateZ - 5f - k * 7.5f;
                if (ez < BridgeStartZ + 2f) break;
                b.Box(new Vector3(0f, 0.04f, ez), new Vector3(0.9f, 0.06f, 3.2f), ember);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 5.9f;
                b.Box(new Vector3(sx, 0.26f, midZ), new Vector3(0.68f, 0.54f, len), basalt, stoneTop);
                for (int p = 0; p < 28; p++)
                {
                    float pz = GateZ - 4f - p * 6.0f;
                    if (pz < BridgeStartZ) break;
                    b.Box(new Vector3(sx, 0.98f, pz), new Vector3(0.30f, 1.25f, 0.30f), iron);
                    b.Cylinder(new Vector3(sx, 1.60f, pz), 0.16f, 0f, 0.42f, 4, iron);
                    if (pz - 6.0f >= BridgeStartZ)
                        b.Beam(new Vector3(sx, 1.25f, pz), new Vector3(sx, 1.25f, pz - 6.0f), 0.06f, 4, iron);
                }
            }
            for (int k = 0; k < 10; k++)
            {
                float pz = GateZ - 12f - k * 16.5f;
                if (pz < BridgeStartZ) break;
                b.Box(new Vector3(-4.6f, -6.5f, pz), new Vector3(2.4f, 12.5f, 2.8f), basalt);
                b.Box(new Vector3(4.6f, -6.5f, pz), new Vector3(2.4f, 12.5f, 2.8f), basalt);
                b.Box(new Vector3(0f, -1.8f, pz), new Vector3(11.6f, 1.6f, 2.4f), basalt);
            }
            return b.Build("HellBridge59");
        }

        static AssetMesh BuildMagmaFootbridge()
        {
            var b = new MeshBuilder { TwoSided = true };
            int basalt = b.Col(new Color(0.20f, 0.16f, 0.17f), 0.15f);
            int stone = b.Col(new Color(0.30f, 0.25f, 0.24f), 0.12f);
            int iron = b.Col(new Color(0.24f, 0.22f, 0.24f), 0.52f);
            b.Box(new Vector3(0f, 0.35f, 0f), new Vector3(24f, 0.85f, 9.5f), basalt, stone);
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(new Vector3(0f, 1.05f, side * 4.4f), new Vector3(24f, 0.55f, 0.5f), basalt, iron);
                b.Box(new Vector3(-9f, -1.8f, side * 3.5f), new Vector3(2.2f, 4.0f, 2.2f), basalt);
                b.Box(new Vector3(9f, -1.8f, side * 3.5f), new Vector3(2.2f, 4.0f, 2.2f), basalt);
            }
            return b.Build("MagmaFootbridge59");
        }

        static AssetMesh BuildHellGate()
        {
            var b = new MeshBuilder { TwoSided = true };
            int basalt = b.Col(new Color(0.19f, 0.15f, 0.16f), 0.18f);
            int stone = b.Col(new Color(0.28f, 0.22f, 0.22f), 0.15f);
            int iron = b.Col(new Color(0.24f, 0.22f, 0.24f), 0.55f);
            int rune = b.Col(new Color(1.0f, 0.42f, 0.08f), 0.25f, 2.2f);

            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * 5.0f;
                b.Box(new Vector3(px, 0.38f, 0f), new Vector3(3.0f, 0.76f, 3.0f), basalt, stone);
                b.Box(new Vector3(px, 5.2f, 0f), new Vector3(2.1f, 9.2f, 2.1f), basalt, stone);
                b.Box(new Vector3(px, 2.8f, 0f), new Vector3(2.35f, 0.34f, 2.35f), iron);
                b.Box(new Vector3(px, 6.8f, 0f), new Vector3(2.35f, 0.34f, 2.35f), iron);
                b.Box(new Vector3(px, 10.1f, 0f), new Vector3(2.55f, 0.52f, 2.55f), stone, iron);
                b.Cylinder(new Vector3(px, 10.35f, 0f), 0.80f, 0f, 3.8f, 4, iron);
                b.Box(new Vector3(side * 7.4f, 0.26f, -0.3f), new Vector3(2.4f, 0.52f, 2.4f), basalt, stone);
            }

            const int Half = 7;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < Half; i++)
                {
                    float t = (i + 0.5f) / Half;
                    float ax = side * Mathf.Lerp(4.9f, 0.40f, t);
                    float ay = 9.5f + Mathf.Sin(t * Mathf.PI * 0.5f) * 4.2f;
                    float tilt = side * Mathf.Lerp(18f, 58f, t);
                    b.SetTRS(new Vector3(ax, ay, 0f), Quaternion.Euler(0f, 0f, tilt), Vector3.one);
                    b.Box(Vector3.zero, new Vector3(1.30f, 0.95f, 1.55f), (i & 1) == 0 ? basalt : stone);
                }
            }
            b.ResetTransform();

            b.Box(new Vector3(0f, 13.8f, 0f), new Vector3(1.45f, 1.9f, 1.75f), iron);
            b.Octa(new Vector3(0f, 13.8f, -0.92f), 0.52f, rune);
            b.Cylinder(new Vector3(0f, 14.8f, 0f), 0.52f, 0f, 2.6f, 4, iron);
            return b.Build("HellGate59");
        }

        static AssetMesh BuildHellDais(float scale)
        {
            var b = new MeshBuilder { TwoSided = true };
            b.SetTRS(Vector3.zero, Quaternion.identity, Vector3.one * scale);
            int basalt = b.Col(new Color(0.18f, 0.15f, 0.16f), 0.18f);
            int stone = b.Col(new Color(0.28f, 0.23f, 0.22f), 0.14f);
            int iron = b.Col(new Color(0.24f, 0.22f, 0.24f), 0.55f);
            int lava = b.Col(new Color(1.0f, 0.44f, 0.08f), 0.25f, 2.4f);

            b.Cylinder(new Vector3(0f, -0.55f, 0f), 7.0f, 6.8f, 0.75f, 8, basalt, stone);
            b.Cylinder(new Vector3(0f, 0.20f, 0f), 5.9f, 5.7f, 0.38f, 8, stone, basalt);
            b.Cylinder(new Vector3(0f, 0.58f, 0f), 4.8f, 4.7f, 0.30f, 8, basalt, stone);

            for (int k = -2; k <= 2; k++)
            {
                float ang = (90f + k * 26f) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(ang) * 4.0f, 0.88f, Mathf.Sin(ang) * 4.0f);
                float h = 6.2f - Mathf.Abs(k) * 0.8f;
                b.Cylinder(p, 0.56f, 0.36f, h, 6, basalt, stone);
                b.Cylinder(p + Vector3.up * h, 0.36f, 0f, 1.4f, 6, iron);
            }
            b.Cylinder(new Vector3(0f, 0.88f, 0f), 1.15f, 1.45f, 0.92f, 8, iron, lava);
            b.Octa(new Vector3(0f, 2.25f, 0f), 0.54f, lava);
            b.ResetTransform();
            return b.Build("HellDais59_" + Mathf.RoundToInt(scale * 100f));
        }

        void SpawnBrazier(Transform parent, Vector3 pos, bool withLight)
        {
            var b = new MeshBuilder();
            int iron = b.Col(new Color(0.24f, 0.21f, 0.22f), 0.55f);
            int coal = b.Col(new Color(1.0f, 0.45f, 0.08f), 0.25f, 2.4f);
            b.Cylinder(Vector3.zero, 0.40f, 0.26f, 1.15f, 6, iron);
            b.Cylinder(new Vector3(0f, 1.12f, 0f), 0.30f, 0.54f, 0.36f, 6, iron, coal);
            var go = b.Build("Brazier59").Spawn("Brazier", parent, pos, Quaternion.identity, Vector3.one);

            var fb = new MeshBuilder();
            int f1 = fb.Col(new Color(1.0f, 0.48f, 0.08f), 0.2f, 2.6f);
            int f2 = fb.Col(new Color(1.0f, 0.82f, 0.24f), 0.2f, 3.0f);
            fb.Cylinder(Vector3.zero, 0.26f, 0f, 0.78f, 5, f1);
            fb.Cylinder(new Vector3(0.07f, 0f, 0.05f), 0.15f, 0f, 0.50f, 5, f2);
            var flame = fb.Build("BrazierFlame59").Spawn("Flame", go.transform, new Vector3(0f, 1.44f, 0f), Quaternion.identity, Vector3.one, false);
            _flameTips.Add(flame.transform);
            _flameBase.Add(flame.transform.localScale);

            if (withLight)
            {
                var l = new GameObject("BrazierLight").AddComponent<Light>();
                l.transform.SetParent(go.transform, false);
                l.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.48f, 0.16f);
                l.range = 24f;
                l.intensity = 2.4f;
                _hellFlickerLights.Add(l);
            }
        }

        void SpawnFirePit(Transform parent, Vector3 pos, bool withLight)
        {
            var b = new MeshBuilder();
            int stone = b.Col(new Color(0.24f, 0.20f, 0.20f), 0.15f);
            int iron = b.Col(new Color(0.26f, 0.23f, 0.24f), 0.50f);
            int lava = b.Col(new Color(1.0f, 0.46f, 0.10f), 0.25f, 2.5f);
            b.Cylinder(new Vector3(0f, -0.06f, 0f), 2.1f, 1.95f, 0.48f, 8, stone, lava);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                b.Box(new Vector3(Mathf.Cos(a) * 1.92f, 0.42f, Mathf.Sin(a) * 1.92f), new Vector3(0.38f, 0.30f, 0.38f), iron);
            }
            var go = b.Build("FirePit59").Spawn("FirePit", parent, pos, Quaternion.identity, Vector3.one);

            var fb = new MeshBuilder();
            int f1 = fb.Col(new Color(1.0f, 0.42f, 0.08f), 0.2f, 2.8f);
            int f2 = fb.Col(new Color(1.0f, 0.80f, 0.22f), 0.2f, 3.2f);
            fb.Cylinder(Vector3.zero, 0.72f, 0f, 1.85f, 6, f1);
            fb.Cylinder(new Vector3(0.32f, 0f, -0.20f), 0.40f, 0f, 1.15f, 5, f2);
            fb.Cylinder(new Vector3(-0.28f, 0f, 0.24f), 0.36f, 0f, 1.05f, 5, f2);
            var flame = fb.Build("PitFlame59").Spawn("Flame", go.transform, new Vector3(0f, 0.36f, 0f), Quaternion.identity, Vector3.one, false);
            _flameTips.Add(flame.transform);
            _flameBase.Add(flame.transform.localScale);

            if (withLight)
            {
                var l = new GameObject("PitLight").AddComponent<Light>();
                l.transform.SetParent(go.transform, false);
                l.transform.localPosition = new Vector3(0f, 2.8f, 0f);
                l.type = LightType.Point;
                l.color = new Color(1.0f, 0.45f, 0.14f);
                l.range = 28f;
                l.intensity = 2.8f;
                _hellFlickerLights.Add(l);
            }
        }

        // ------------------------------------------------------------------ Water, Quads & Particles

        static void SpawnOvalWater(string name, Transform parent, Vector3 pos, float rx, float rz)
        {
            var mat = MaterialFactory.Water();
            if (mat == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = BuildOvalMesh(name + "_M", rx, rz, 28);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void SpawnRectWater(string name, Transform parent, Vector3 pos, float w, float d)
        {
            var mat = MaterialFactory.Water();
            if (mat == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = BuildHorizontalQuadMesh(name + "_M", w, d);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Mesh BuildHorizontalQuadMesh(string name, float w, float d)
        {
            float hw = w * 0.5f, hd = d * 0.5f;
            var m = new Mesh { name = name };
            m.vertices = new[] { new Vector3(-hw, 0f, -hd), new Vector3(-hw, 0f, hd), new Vector3(hw, 0f, hd), new Vector3(hw, 0f, -hd) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildOvalMesh(string name, float rx, float rz, int segs)
        {
            var verts = new Vector3[segs + 1];
            var norms = new Vector3[segs + 1];
            var uvs = new Vector2[segs + 1];
            var tris = new int[segs * 3];
            verts[0] = Vector3.zero; norms[0] = Vector3.up; uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz);
                norms[i + 1] = Vector3.up;
                uvs[i + 1] = new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f);
                tris[i * 3] = 0; tris[i * 3 + 1] = (i + 1) % segs + 1; tris[i * 3 + 2] = i + 1;
            }
            var m = new Mesh { name = name, vertices = verts, normals = norms, uv = uvs, triangles = tris };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildQuadMesh(string name, float w, float h)
        {
            float hw = w * 0.5f, hh = h * 0.5f;
            var m = new Mesh { name = name };
            m.vertices = new[]
            {
                new Vector3(-hw, -hh, 0f), new Vector3(-hw, hh, 0f), new Vector3(hw, hh, 0f), new Vector3(hw, -hh, 0f),
                new Vector3(-hw, -hh, 0f), new Vector3(hw, -hh, 0f), new Vector3(hw, hh, 0f), new Vector3(-hw, hh, 0f)
            };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back, Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
            m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
            m.RecalculateBounds();
            return m;
        }

        static void SpawnAmbientParticles(string name, Transform parent, Vector3 pos, Vector3 boxSize, Color col, float sizeMin, float sizeMax, float life, float rate, float speed)
        {
            var mat = MaterialFactory.NewGlow(col, 1.35f, false, true, 1);
            if (mat == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.65f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = col;
            main.maxParticles = 420;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.gravityModifier = -0.04f;
            var em = ps.emission;
            em.rateOverTime = rate;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = boxSize;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mat;
            pr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ Angels & Demons via CharacterBuilder!

        static void HideAllProps(CharacterRig r)
        {
            if (r == null) return;
            GameObject[] props =
            {
                r.Axe, r.Hammer, r.Rod, r.Spear, r.Club, r.Staff, r.Stick, r.Scroll, r.Shovel, r.Pick,
                r.BronzeSpear, r.IronSpear, r.ShortSword, r.IronSword, r.Shield, r.Belly,
                r.FishingNet41, r.ArmorHelmet41, r.ArmorChest41, r.ArmorCape41, r.Crown41,
                r.Trowel46, r.Wrench46, r.ModernTool46, r.HardHat46, r.Herbs34, r.RodCarry34
            };
            for (int i = 0; i < props.Length; i++) if (props[i] != null) props[i].SetActive(false);
        }

        static AssetMesh BuildAngelWingMesh(bool left)
        {
            var b = new MeshBuilder { TwoSided = true };
            int feather = b.Col(new Color(0.98f, 0.97f, 0.94f), 0.14f, 0.12f);
            int shade = b.Col(new Color(0.90f, 0.88f, 0.84f), 0.12f);
            int gold = b.Col(new Color(0.95f, 0.80f, 0.34f), 0.55f, 0.18f);
            float s = left ? -1f : 1f;
            b.Beam(new Vector3(0f, 0f, 0f), new Vector3(s * 0.55f, 0.35f, -0.15f), 0.045f, 5, gold);
            for (int f = 0; f < 7; f++)
            {
                float t = f / 6f;
                float len = Mathf.Lerp(1.15f, 0.42f, t);
                float ang = Mathf.Lerp(18f, -52f, t) * Mathf.Deg2Rad;
                Vector3 root = new Vector3(s * (0.14f + t * 0.38f), 0.22f - t * 0.28f, -0.04f - t * 0.05f);
                Vector3 tip = root + new Vector3(s * Mathf.Cos(ang) * len, Mathf.Sin(ang) * len, -0.10f - t * 0.06f);
                Vector3 side = new Vector3(0f, 0.10f, 0.03f);
                b.TriDouble(root - side * 0.6f, root + side * 0.6f, tip, (f & 1) == 0 ? feather : shade);
                b.TriDouble(root + side * 0.6f, tip + Vector3.down * 0.06f, tip, feather);
            }
            return b.Build(left ? "AngelWingL59" : "AngelWingR59");
        }

        static AssetMesh BuildDemonWingMesh(bool left)
        {
            var b = new MeshBuilder { TwoSided = true };
            int bone = b.Col(new Color(0.22f, 0.15f, 0.16f), 0.22f);
            int web = b.Col(new Color(0.42f, 0.12f, 0.10f), 0.12f);
            float s = left ? -1f : 1f;
            Vector3 shoulder = Vector3.zero;
            Vector3 elbow = new Vector3(s * 0.52f, 0.42f, -0.16f);
            Vector3 tip0 = new Vector3(s * 1.18f, 0.58f, -0.26f);
            Vector3 tip1 = new Vector3(s * 1.05f, 0.05f, -0.24f);
            Vector3 tip2 = new Vector3(s * 0.68f, -0.40f, -0.18f);
            Vector3 hip = new Vector3(s * 0.12f, -0.35f, -0.05f);

            b.Beam(shoulder, elbow, 0.042f, 5, bone);
            b.Beam(elbow, tip0, 0.032f, 5, bone);
            b.Beam(elbow, tip1, 0.026f, 4, bone);
            b.Beam(elbow, tip2, 0.024f, 4, bone);
            b.TriDouble(shoulder, elbow, hip, web);
            b.TriDouble(elbow, tip0, tip1, web);
            b.TriDouble(elbow, tip1, tip2, web);
            b.TriDouble(elbow, tip2, hip, web);
            return b.Build(left ? "DemonWingL59" : "DemonWingR59");
        }

        static AssetMesh _angelWingL, _angelWingR, _demonWingL, _demonWingR;

        /// <summary>Stage 82: Spawns the exact Heaven Guardian Angel or Hell Demon character rig (scaled for world companion use).</summary>
        public static GameObject SpawnCompanionSpirit82(Transform parent, bool isAngel, float scale, out Transform wingL, out Transform wingR)
        {
            wingL = null;
            wingR = null;
            var root = new GameObject(isAngel ? "GuardianAngelSpirit82" : "TempterDemonSpirit82");
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;

            var vd = isAngel
                ? new VillagerData
                {
                    Id = -8201,
                    Gender = Gender.Male,
                    AgeYears = 26f,
                    Appearance = new Appearance
                    {
                        Skin = new Color(0.97f, 0.85f, 0.74f),
                        Hair = new Color(0.94f, 0.80f, 0.44f),
                        Clothes = new Color(0.96f, 0.94f, 0.88f),
                        Pants = new Color(0.88f, 0.82f, 0.66f),
                        Height = 1.06f,
                        Build = 1.0f,
                        HairCut = 6,
                        Beard = 1,
                        EyeColor = 6
                    }
                }
                : new VillagerData
                {
                    Id = -8202,
                    Gender = Gender.Male,
                    AgeYears = 34f,
                    Appearance = new Appearance
                    {
                        Skin = new Color(0.54f, 0.16f, 0.14f),
                        Hair = new Color(0.12f, 0.09f, 0.10f),
                        Clothes = new Color(0.20f, 0.14f, 0.16f),
                        Pants = new Color(0.14f, 0.11f, 0.14f),
                        Height = 1.08f,
                        Build = 1.15f,
                        Horns = 2,
                        HornColor = new Color(0.22f, 0.18f, 0.16f, 1f),
                        Tail = 1,
                        Ears = 1,
                        HairCut = 1,
                        Beard = 1,
                        EyeColor = 6
                    }
                };

            var rig = CharacterBuilder.Create(root.transform, vd, LifeStage.Adult);
            HideAllProps(rig);
            var J = rig.Joints;
            if (isAngel)
            {
                if (rig.MouthFilter != null && rig.MouthMeshes[2] != null) rig.MouthFilter.sharedMesh = rig.MouthMeshes[2];
                if (rig.Staff != null) rig.Staff.SetActive(true);
                J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-38f, 0f, 12f);
                J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-48f, 0f, 0f);
                J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-24f, 0f, -12f);
                if (J[CharacterRig.JHead] != null)
                    AssetLibrary.Halo34().Spawn("Halo", J[CharacterRig.JHead], new Vector3(0f, 0.30f, -0.02f), Quaternion.Euler(-10f, 0f, 0f), Vector3.one, false);
                if (_angelWingL == null) _angelWingL = BuildAngelWingMesh(true);
                if (_angelWingR == null) _angelWingR = BuildAngelWingMesh(false);
                var chest = J[CharacterRig.JChest];
                if (chest != null)
                {
                    wingL = _angelWingL.Spawn("WingL", chest, new Vector3(-0.10f, 0.24f, -0.12f), Quaternion.identity, Vector3.one).transform;
                    wingR = _angelWingR.Spawn("WingR", chest, new Vector3(0.10f, 0.24f, -0.12f), Quaternion.identity, Vector3.one).transform;
                }
            }
            else
            {
                if (rig.MouthFilter != null && rig.MouthMeshes[0] != null) rig.MouthFilter.sharedMesh = rig.MouthMeshes[0];
                if (rig.IronSpear != null) rig.IronSpear.SetActive(true);
                J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-38f, 0f, 12f);
                J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-52f, 0f, 0f);
                if (_demonWingL == null) _demonWingL = BuildDemonWingMesh(true);
                if (_demonWingR == null) _demonWingR = BuildDemonWingMesh(false);
                var chest = J[CharacterRig.JChest];
                if (chest != null)
                {
                    wingL = _demonWingL.Spawn("WingL", chest, new Vector3(-0.11f, 0.24f, -0.14f), Quaternion.identity, Vector3.one).transform;
                    wingR = _demonWingR.Spawn("WingR", chest, new Vector3(0.11f, 0.24f, -0.14f), Quaternion.identity, Vector3.one).transform;
                }
            }
            return root;
        }

        void BuildAngelCharacter(Transform parent, Vector3 pos, float yaw, float scale, int variant)
        {
            var root = new GameObject("GuardianAngel" + variant).transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            root.localScale = Vector3.one * scale;

            var vd = new VillagerData
            {
                Id = 9000 + variant * 13 + _angelWingsL.Count,
                Gender = variant == 1 ? Gender.Female : Gender.Male,
                AgeYears = 26f,
                Appearance = new Appearance
                {
                    Skin = new Color(0.97f, 0.85f, 0.74f),
                    Hair = new Color(0.94f, 0.80f, 0.44f),
                    Clothes = new Color(0.96f, 0.94f, 0.88f),
                    Pants = new Color(0.88f, 0.82f, 0.66f),
                    Height = 1.06f,
                    Build = 1.0f,
                    HairCut = variant == 1 ? 7 : 6,
                    Beard = 1,
                    EyeColor = 6
                }
            };
            var rig = CharacterBuilder.Create(root, vd, LifeStage.Adult);
            _realmCharacterRigs.Add(rig);
            HideAllProps(rig);

            var J = rig.Joints;
            if (rig.MouthFilter != null && rig.MouthMeshes[2] != null) rig.MouthFilter.sharedMesh = rig.MouthMeshes[2];
            if (variant == 0)
            {
                if (rig.IronSword != null) rig.IronSword.SetActive(true);
                J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-48f, 0f, 10f);
                J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-42f, 0f, 0f);
                J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-18f, 0f, -8f);
            }
            else if (variant == 1)
            {
                if (rig.Staff != null) rig.Staff.SetActive(true);
                J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-38f, 0f, 12f);
                J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-48f, 0f, 0f);
                J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-28f, 0f, -14f);
            }
            else
            {
                if (rig.Scroll != null) rig.Scroll.SetActive(true);
                J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-65f, 0f, 10f);
                J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-35f, 0f, 0f);
                J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-35f, 0f, -10f);
            }

            if (J[CharacterRig.JHead] != null)
            {
                var h = AssetLibrary.Halo34().Spawn("Halo", J[CharacterRig.JHead], new Vector3(0f, 0.30f, -0.02f), Quaternion.Euler(-10f, 0f, 0f), Vector3.one, false);
                _haloSpinners.Add(h.transform);
            }

            if (_angelWingL == null) _angelWingL = BuildAngelWingMesh(true);
            if (_angelWingR == null) _angelWingR = BuildAngelWingMesh(false);
            var chest = J[CharacterRig.JChest];
            var wL = _angelWingL.Spawn("WingL", chest, new Vector3(-0.10f, 0.24f, -0.12f), Quaternion.identity, Vector3.one).transform;
            var wR = _angelWingR.Spawn("WingR", chest, new Vector3(0.10f, 0.24f, -0.12f), Quaternion.identity, Vector3.one).transform;
            _angelWingsL.Add(wL);
            _angelWingsR.Add(wR);
        }

        void BuildDemonCharacter(Transform parent, Vector3 pos, float yaw, float scale, bool patrol)
        {
            var root = new GameObject(patrol ? "HellPatrolGuard" : "HellGateGuard").transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            root.localScale = Vector3.one * scale;

            var vd = new VillagerData
            {
                Id = 9500 + _demonWingsL.Count * 17 + (patrol ? 3 : 0),
                Gender = Gender.Male,
                AgeYears = 34f,
                Appearance = new Appearance
                {
                    Skin = new Color(0.48f, 0.16f, 0.14f),
                    Hair = new Color(0.12f, 0.09f, 0.10f),
                    Clothes = new Color(0.20f, 0.16f, 0.18f),
                    Pants = new Color(0.14f, 0.12f, 0.14f),
                    Height = 1.08f,
                    Build = 1.15f,
                    Horns = 2,
                    HornColor = new Color(0.22f, 0.18f, 0.16f, 1f),
                    Tail = 1,
                    Ears = 1,
                    HairCut = 1,
                    Beard = 1,
                    EyeColor = 6
                }
            };
            var rig = CharacterBuilder.Create(root, vd, LifeStage.Adult);
            _realmCharacterRigs.Add(rig);
            HideAllProps(rig);

            var J = rig.Joints;
            if (rig.MouthFilter != null && rig.MouthMeshes[0] != null) rig.MouthFilter.sharedMesh = rig.MouthMeshes[0];
            if (rig.IronSpear != null) rig.IronSpear.SetActive(true);
            J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-38f, 0f, 12f);
            J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-52f, 0f, 0f);

            if (_demonWingL == null) _demonWingL = BuildDemonWingMesh(true);
            if (_demonWingR == null) _demonWingR = BuildDemonWingMesh(false);
            var chest = J[CharacterRig.JChest];
            var wL = _demonWingL.Spawn("WingL", chest, new Vector3(-0.11f, 0.24f, -0.14f), Quaternion.identity, Vector3.one).transform;
            var wR = _demonWingR.Spawn("WingR", chest, new Vector3(0.11f, 0.24f, -0.14f), Quaternion.identity, Vector3.one).transform;
            _demonWingsL.Add(wL);
            _demonWingsR.Add(wR);

            if (patrol)
            {
                _hellDemons.Add(root);
                _hellDemonRigs.Add(rig);
            }
        }

        // ------------------------------------------------------------------ Slots & Souls (Real CharacterBuilder!)

        static Vector3 QueueSlot(int i)
        {
            int clamped = Mathf.Clamp(i, 0, MaxVisibleQueueOnBridge - 1);
            float z = Mathf.Max(BridgeStartZ + 5f, GateZ - 3.6f - clamped * 2.15f);
            float x = (clamped % 2 == 0 ? -1.15f : 1.15f);
            return new Vector3(x, 0.08f, z);
        }

        // Stage 61: Wide anti-clustering distribution across the entire 420-unit islands!
        static readonly Vector2[] HeavenZones61 =
        {
            new Vector2(0f, 40f),     new Vector2(-42f, 95f),   new Vector2(42f, 95f),
            new Vector2(-88f, 95f),   new Vector2(88f, 95f),    new Vector2(0f, 128f),
            new Vector2(-115f, 160f), new Vector2(115f, 160f),  new Vector2(0f, 160f),
            new Vector2(-48f, 145f),  new Vector2(48f, 145f),   new Vector2(-38f, 32f),
            new Vector2(38f, 32f),    new Vector2(-110f, 215f), new Vector2(110f, 215f),
            new Vector2(0f, 245f)
        };

        static readonly Vector2[] HellZones61 =
        {
            new Vector2(0f, 40f),     new Vector2(-36f, 95f),   new Vector2(36f, 95f),
            new Vector2(-104f, 95f),  new Vector2(104f, 95f),   new Vector2(0f, 125f),
            new Vector2(-115f, 160f), new Vector2(115f, 160f),  new Vector2(0f, 155f),
            new Vector2(-45f, 150f),  new Vector2(45f, 150f),   new Vector2(-42f, 34f),
            new Vector2(42f, 34f),    new Vector2(-108f, 220f), new Vector2(108f, 220f),
            new Vector2(0f, 240f)
        };

        Vector3 HeavenCourtyardSlot(int i)
        {
            // Stage 74 (report 171033): spread admitted souls across ALL 15 outer garden & pavilion zones (not piling up at zone 0 near the gate!)
            int zCount = Mathf.Max(1, HeavenZones61.Length - 1);
            var zone = HeavenZones61[1 + (Mathf.Abs(i) % zCount)];
            int ring = i / zCount;
            float a = i * 2.39996f + ring * 1.1f;
            float r = 10.5f + (ring % 4) * 7.5f + (i % 3) * 4.5f;
            Vector3 p = new Vector3(zone.x + Mathf.Cos(a) * r, 0f, zone.y + Mathf.Sin(a) * r);
            return ResolveWalkablePos63(true, p, false);
        }

        Vector3 HellCourtyardSlot(int i)
        {
            var zone = HellZones61[Mathf.Abs(i) % HellZones61.Length];
            int ring = i / HellZones61.Length;
            float a = i * 2.39996f + ring * 1.3f;
            float r = 9.0f + ring * 6.5f + (i % 3) * 4.0f;
            Vector3 p = new Vector3(zone.x + Mathf.Cos(a) * r, 0f, zone.y + Mathf.Sin(a) * r);
            return ResolveWalkablePos63(false, p, false);
        }

        Vector3 WanderTarget(int soulId, int step, bool heaven)
        {
            var zones = heaven ? HeavenZones61 : HellZones61;
            var zone = zones[Mathf.Abs(soulId * 7 + step * 3) % zones.Length];
            float ang = ((soulId * 37 + step * 19) * 1.618f) % (Mathf.PI * 2f);
            float r = 10f + ((soulId * 13 + step * 7) % 10) * 2.4f;
            Vector3 p = new Vector3(zone.x + Mathf.Cos(ang) * r, 0f, zone.y + Mathf.Sin(ang) * r);
            return ResolveWalkablePos63(heaven, p, false);
        }

        void RebuildSoulViews()
        {
            ClearSoulRigs();
            _haloSpinners.RemoveAll(x => x == null);
            if (_heavenRoot == null || _hellRoot == null) return;

            int qIdx = 0, hIdx = 0, dIdx = 0;
            for (int i = 0; i < _souls.Count; i++)
            {
                var s = _souls[i];
                if (s.Realm == (int)AfterlifeRealm55.Queue)
                {
                    if (qIdx >= MaxVisibleQueueOnBridge) { qIdx++; continue; }
                    CreateSingleSoulRig63(s, QueueSlot(qIdx++));
                }
                else if (s.Realm == (int)AfterlifeRealm55.Heaven)
                {
                    CreateSingleSoulRig63(s, HeavenCourtyardSlot(hIdx++));
                }
                else
                {
                    CreateSingleSoulRig63(s, HellCourtyardSlot(dIdx++));
                }
            }
        }

        // ------------------------------------------------------------------ World & Character Animation

        void AnimateWorld3D(float dt)
        {
            float t = Time.unscaledTime;

            for (int i = 0; i < _angelWingsL.Count; i++)
            {
                float flap = Mathf.Sin(t * 1.4f + i * 1.2f) * 7f;
                if (_angelWingsL[i] != null) _angelWingsL[i].localRotation = Quaternion.Euler(0f, 16f + flap, flap * 0.4f);
                if (_angelWingsR[i] != null) _angelWingsR[i].localRotation = Quaternion.Euler(0f, -(16f + flap), -flap * 0.4f);
            }
            for (int i = 0; i < _demonWingsL.Count; i++)
            {
                float flap = Mathf.Sin(t * 2.0f + i * 1.5f) * 10f;
                if (_demonWingsL[i] != null) _demonWingsL[i].localRotation = Quaternion.Euler(0f, 18f + flap, flap * 0.5f);
                if (_demonWingsR[i] != null) _demonWingsR[i].localRotation = Quaternion.Euler(0f, -(18f + flap), -flap * 0.5f);
            }

            if (ViewingRealm == 1)
            {
                for (int i = 0; i < _driftingClouds.Count; i++)
                {
                    var c = _driftingClouds[i];
                    if (c != null) c.RotateAround(HeavenOrigin + new Vector3(0f, 0f, IslandCZ), Vector3.up, dt * 0.25f);
                }
                for (int i = 0; i < _haloSpinners.Count; i++)
                    if (_haloSpinners[i] != null) _haloSpinners[i].Rotate(0f, dt * 22f, 0f, Space.Self);
            }

            if (ViewingRealm == 2)
            {
                for (int i = 0; i < _flameTips.Count && i < _flameBase.Count; i++)
                {
                    var f = _flameTips[i];
                    if (f == null) continue;
                    float sy = 1f + Mathf.Sin(t * 8.5f + i * 1.9f) * 0.16f + Mathf.Sin(t * 13.7f + i) * 0.08f;
                    float sx = 1f + Mathf.Cos(t * 6.2f + i * 1.3f) * 0.08f;
                    f.localScale = new Vector3(_flameBase[i].x * sx, _flameBase[i].y * sy, _flameBase[i].z * sx);
                }
                for (int i = 0; i < _hellFlickerLights.Count; i++)
                    if (_hellFlickerLights[i] != null)
                        _hellFlickerLights[i].intensity = 2.2f + Mathf.Sin(t * 7.2f + i * 2.1f) * 0.45f + Mathf.Sin(t * 12.3f + i) * 0.2f;

                if (_magmaPulseMat != null && _magmaPulseMat.HasProperty("_EmissionColor"))
                {
                    float p = 1.8f + Mathf.Sin(t * 1.4f) * 0.35f;
                    _magmaPulseMat.SetColor("_EmissionColor", new Color(0.95f, 0.32f, 0.06f) * p);
                }

                for (int i = 0; i < _hellDemons.Count; i++)
                {
                    var dm = _hellDemons[i];
                    if (dm == null) continue;
                    float a = t * 0.09f + i * (Mathf.PI * 2f / Mathf.Max(1, _hellDemons.Count));
                    float nx = Mathf.Cos(a) * 28f, nz = PlazaZ + Mathf.Sin(a) * 24f;
                    Vector3 next = ResolveWalkablePos63(false, new Vector3(nx, 0f, nz), false);
                    Vector3 dir = next - dm.localPosition; dir.y = 0f;
                    if (dir.sqrMagnitude > 1e-6f)
                        dm.localRotation = Quaternion.Slerp(dm.localRotation, Quaternion.LookRotation(dir.normalized, Vector3.up), dt * 4.5f);
                    dm.localPosition = next;
                    if (i < _hellDemonRigs.Count) AnimateWalkCycle(_hellDemonRigs[i], t * 4.2f + i * 2f, 1f, false);
                }
            }

            int qSlotIdx = 0;
            for (int i = 0; i < _souls.Count; i++)
            {
                var s = _souls[i];
                bool isQueue = s.Realm == (int)AfterlifeRealm55.Queue;
                int myQSlot = isQueue ? qSlotIdx++ : -1;
                if (ViewingRealm == 1 && s.Realm == (int)AfterlifeRealm55.Hell) continue;
                if (ViewingRealm == 2 && s.Realm != (int)AfterlifeRealm55.Hell) continue;
                if (!_rigs.TryGetValue(s.SoulId, out var sr) || sr.Root == null || sr.Rig == null) continue;

                sr.BlinkTimer -= dt;
                if (sr.BlinkTimer <= 0f) { sr.BlinkT = 0.16f; sr.BlinkTimer = 2.6f + (s.SoulId % 5) * 0.8f; }
                if (sr.BlinkT > 0f) sr.BlinkT = Mathf.Max(0f, sr.BlinkT - dt);
                if (sr.Rig.Eyelids != null)
                {
                    float lid = sr.BlinkT > 0f ? Mathf.Lerp(CharacterRig.LidOpen, CharacterRig.LidClosed, Mathf.Sin((sr.BlinkT / 0.16f) * Mathf.PI)) : CharacterRig.LidOpen;
                    sr.Rig.Eyelids.localRotation = Quaternion.Euler(lid, 0f, 0f);
                }

                // 1) Queue souls: smoothly march forward along the Golden Bridge deck toward their live QueueSlot!
                if (isQueue)
                {
                    Vector3 slotTarget = QueueSlot(myQSlot);
                    Vector3 curQ = sr.Root.localPosition;
                    Vector3 toQ = slotTarget - curQ; toQ.y = 0f;
                    if (toQ.sqrMagnitude > 0.04f)
                    {
                        float qSpeed = 3.2f;
                        Vector3 nextQ = Vector3.MoveTowards(curQ, slotTarget, dt * qSpeed);
                        nextQ = ResolveWalkablePos63(true, nextQ, true);
                        sr.Root.localPosition = nextQ;
                        sr.Root.localRotation = Quaternion.Slerp(sr.Root.localRotation, Quaternion.LookRotation(toQ.normalized, Vector3.up), dt * 5f);
                        sr.WalkPhase += dt * qSpeed * 2.1f;   // Stage 71: serene natural stride
                        AnimateWalkCycle(sr.Rig, sr.WalkPhase, 0.85f, false);
                    }
                    else
                    {
                        curQ = ResolveWalkablePos63(true, curQ, true);
                        sr.Root.localPosition = curQ;
                        sr.Root.localRotation = Quaternion.Slerp(sr.Root.localRotation, Quaternion.identity, dt * 4f);
                        AnimateIdle(sr.Rig, t + s.SoulId * 0.7f, false);
                    }
                    continue;
                }

                bool inHeaven = s.Realm == (int)AfterlifeRealm55.Heaven;
                Vector3 cur = sr.Root.localPosition;
                Vector3 toTgt = sr.Target - cur; toTgt.y = 0f;

                if (toTgt.sqrMagnitude < 0.65f || (sr.GatePhase == 1 && cur.z >= GateZ + 3.5f))
                {
                    // Stage 63 + 74 (report 163802): once past the Golden Arch, fan out immediately to wide Heaven garden zones!
                    if (sr.GatePhase == 1)
                    {
                        sr.GatePhase = 0;
                        sr.WalkingThroughGate = false;
                        sr.Target = sr.FinalTarget.sqrMagnitude > 1f ? sr.FinalTarget : HeavenCourtyardSlot(Mathf.Abs(s.SoulId * 17 + i * 7));
                        sr.PauseTimer = 0f;
                    }
                    else
                    {
                        sr.WalkingThroughGate = false;
                        if (sr.PauseTimer > 0f)
                        {
                            sr.PauseTimer -= dt;
                            AnimateIdle(sr.Rig, t + s.SoulId * 0.7f, !inHeaven);
                            continue;
                        }
                        sr.WanderStep++;
                        sr.Target = WanderTarget(s.SoulId, sr.WanderStep, inHeaven);
                        sr.PauseTimer = 2.0f + ((s.SoulId + sr.WanderStep) % 4) * 1.1f;
                    }
                }

                float speed = sr.GatePhase == 1 ? (2.3f + (s.SoulId % 5) * 0.16f) : ((inHeaven ? 1.35f : 1.18f) + (s.SoulId % 7) * 0.14f);
                Vector3 stepPos = Vector3.MoveTowards(cur, sr.Target, dt * speed);
                if (sr.GatePhase == 1)
                {
                    // Stage 71 + 74 optimization: staggered anti-clustering check (every 4th frame per soul -> 4x faster in crowded Heaven!)
                    if (((i + Time.frameCount) & 3) == 0)
                    {
                        for (int j = 0; j < _souls.Count; j++)
                        {
                            if (j == i || _souls[j].Realm != s.Realm) continue;
                            if (!_rigs.TryGetValue(_souls[j].SoulId, out var other) || other.Root == null) continue;
                            Vector3 diff = stepPos - other.Root.localPosition; diff.y = 0f;
                            float d2 = diff.sqrMagnitude;
                            if (d2 > 1e-4f && d2 < 2.25f)
                                stepPos += diff.normalized * (dt * 4.2f);
                        }
                    }
                    stepPos = ResolveWalkablePos63(true, stepPos, stepPos.z < GateZ + 1.5f);
                }
                else
                {
                    // Gentle anti-clustering repulsion (staggered every 4th frame per soul -> 4x lower CPU cost!)
                    if (((i + Time.frameCount) & 3) == 0)
                    {
                        for (int j = 0; j < _souls.Count; j++)
                        {
                            if (j == i || _souls[j].Realm != s.Realm) continue;
                            if (!_rigs.TryGetValue(_souls[j].SoulId, out var other) || other.Root == null) continue;
                            Vector3 diff = stepPos - other.Root.localPosition; diff.y = 0f;
                            float d2 = diff.sqrMagnitude;
                            if (d2 > 1e-4f && d2 < 12.25f)
                                stepPos += diff.normalized * (dt * 4.5f);
                        }
                    }
                    stepPos = ResolveWalkablePos63(inHeaven, stepPos, false);
                }

                Vector3 moveDir = toTgt.sqrMagnitude > 0.04f ? toTgt : (stepPos - cur);
                moveDir.y = 0f;
                if (moveDir.sqrMagnitude > 1e-5f)
                    sr.Root.localRotation = Quaternion.Slerp(sr.Root.localRotation, Quaternion.LookRotation(moveDir.normalized, Vector3.up), dt * 4.5f);
                sr.Root.localPosition = stepPos;
                sr.WalkPhase += dt * speed * 2.1f;   // Stage 71: calm, natural walking stride
                AnimateWalkCycle(sr.Rig, sr.WalkPhase, 0.85f, !inHeaven);
            }

            AnimateDecor60(dt);
            AnimateStage63(dt);
        }

        static void AnimateIdle(CharacterRig r, float t, bool somber)
        {
            var J = r.Joints;
            float breath = Mathf.Sin(t * 1.9f) * 2.2f;
            float headYaw = Mathf.Sin(t * 0.55f) * 10f;
            J[CharacterRig.JHips].localPosition = r.HipsRest;
            J[CharacterRig.JSpine].localRotation = Quaternion.Euler(somber ? 9f + breath * 0.4f : breath * 0.5f, 0f, 0f);
            J[CharacterRig.JHead].localRotation = Quaternion.Euler(somber ? 14f : -3f, headYaw, 0f);
            J[CharacterRig.JUpperLegL].localRotation = Quaternion.identity;
            J[CharacterRig.JUpperLegR].localRotation = Quaternion.identity;
            J[CharacterRig.JLowerLegL].localRotation = Quaternion.identity;
            J[CharacterRig.JLowerLegR].localRotation = Quaternion.identity;
            J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(0f, 0f, -4f - breath * 0.5f);
            J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(0f, 0f, 4f + breath * 0.5f);
            J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-10f, 0f, 0f);
            J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-10f, 0f, 0f);
        }

        static void AnimateWalkCycle(CharacterRig r, float phase, float weight, bool somber)
        {
            var J = r.Joints;
            float s = Mathf.Sin(phase) * weight;
            float c = Mathf.Cos(phase) * weight;
            J[CharacterRig.JHips].localPosition = r.HipsRest + Vector3.up * (Mathf.Abs(c) * 0.035f);
            J[CharacterRig.JSpine].localRotation = Quaternion.Euler(somber ? 10f : 3f, s * 4f, 0f);
            J[CharacterRig.JHead].localRotation = Quaternion.Euler(somber ? 12f : -2f, -s * 3f, 0f);
            J[CharacterRig.JUpperLegL].localRotation = Quaternion.Euler(s * 26f, 0f, 0f);
            J[CharacterRig.JUpperLegR].localRotation = Quaternion.Euler(-s * 26f, 0f, 0f);
            J[CharacterRig.JLowerLegL].localRotation = Quaternion.Euler(Mathf.Max(0f, -c) * 32f, 0f, 0f);
            J[CharacterRig.JLowerLegR].localRotation = Quaternion.Euler(Mathf.Max(0f, c) * 32f, 0f, 0f);
            J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-s * 20f, 0f, -5f);
            J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(s * 20f, 0f, 5f);
            J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-14f - Mathf.Max(0f, s) * 10f, 0f, 0f);
            J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-14f - Mathf.Max(0f, -s) * 10f, 0f, 0f);
        }
    }
}
