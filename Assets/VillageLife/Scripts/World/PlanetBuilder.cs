using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;

namespace VillageLife.World
{
    /// <summary>
    /// Generates a real spherical planet: a subdivided icosahedron split into 20 region chunks (stylized
    /// flat-shaded low-poly terrain with per-face colour variation, cliffs on steep slopes, depth-tinted seabed,
    /// MeshCollider for picking) plus an animated transparent ocean sphere.
    /// </summary>
    public static class PlanetBuilder
    {
        static readonly int[] Faces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };

        static readonly Color Cliff = new Color(0.50f, 0.46f, 0.42f);
        static readonly Color CliffDark = new Color(0.40f, 0.37f, 0.35f);
        static readonly Color DeepSea = new Color(0.20f, 0.36f, 0.42f);

        // Unit icosahedron corners, shared by chunk builds and rebuilds (never modified).
        static readonly Vector3[] Ico = IcoVertices();

        static Vector3[] IcoVertices()
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var v = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            for (int i = 0; i < v.Length; i++) v[i] = v[i].normalized;
            return v;
        }

        public static Planet Build(PlanetSettings settings)
        {
            var root = new GameObject("Planet");
            var planet = root.AddComponent<Planet>();
            var data = new PlanetData(settings);
            planet.Initialize(settings, data);

            for (int f = 0; f < 20; f++)
                BuildChunk(planet, data, Faces[f * 3], Faces[f * 3 + 1], Faces[f * 3 + 2], f, settings.ChunkResolution);

            var ocean = new GameObject("Ocean");
            ocean.transform.SetParent(root.transform, false);
            ocean.AddComponent<MeshFilter>().sharedMesh = BuildSphere(settings.WaterResolution, settings.Radius, "Ocean");
            var mr = ocean.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialFactory.Water();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return planet;
        }

        // Canonical edge points so neighbouring chunks share bit-identical vertices (no cracks).
        static Vector3 Edge(int a, int b, int k, int n, Vector3[] v)
        {
            if (a > b) { int t = a; a = b; b = t; k = n - k; }
            if (k == 0) return v[a];
            if (k == n) return v[b];
            return (v[a] + (v[b] - v[a]) * (k / (float)n)).normalized;
        }

        static Vector3 GridDir(int ia, int ib, int ic, int i, int j, int n, Vector3[] v)
        {
            if (j == 0) return Edge(ia, ib, i, n, v);
            if (i == 0) return Edge(ia, ic, j, n, v);
            if (i + j == n) return Edge(ib, ic, j, n, v);
            return (v[ia] + (v[ib] - v[ia]) * (i / (float)n) + (v[ic] - v[ia]) * (j / (float)n)).normalized;
        }

        // Stage 90 (reports 203708 & 203733): unique alien surface palette per non-home planet
        public static bool AlienPaletteActive90;
        public static Color AlienMain90 = new Color(0.68f, 0.36f, 0.24f);
        public static Color AlienAccent90 = new Color(0.42f, 0.24f, 0.20f);
        public static float AlienTerra01_90;

        /// <summary>Stylized face colour: biome base, 3 quantised shades from noise, cliffs, depth-tinted seabed.</summary>
        static Color FaceColor(PlanetData data, Vector3 dir, Vector3 normal)
        {
            var s = data.Sample(dir);
            float shadeNoise = Noise3D.Value(dir * 55f, data.Settings.Seed + 7);
            float shade = shadeNoise < 0.38f ? 0.93f : shadeNoise > 0.62f ? 1.06f : 1f;
            Color c;
            if (s.IsWater)
            {
                float depth = Mathf.Clamp01(-s.Elevation / data.Settings.OceanDepth);
                depth = Mathf.Round(depth * 4f) / 4f;
                c = Color.Lerp(BiomeInfo.GetColor(Biome.Seabed), DeepSea, depth);
                if (AlienPaletteActive90)
                    c = Color.Lerp(c, Color.Lerp(AlienAccent90, new Color(0.10f, 0.34f, 0.56f), 0.65f), 0.32f);
            }
            else if (AlienPaletteActive90)
            {
                // Unique alien terrain palette driven by this planet's own ColorMain & ColorAccent,
                // elevation strata, craters/ridges, and latitude — gradually blending with terraforming!
                float elev01 = Mathf.Clamp01(s.Elevation / Mathf.Max(1f, data.Settings.LandHeight));
                float steep = 1f - Mathf.Clamp01(Vector3.Dot(normal, dir));
                float macro = Noise3D.Value(dir * 8f, data.Settings.Seed + 31);
                Color low = Color.Lerp(AlienAccent90, AlienMain90, 0.35f) * 0.85f;
                Color mid = AlienMain90;
                Color high = Color.Lerp(AlienMain90, AlienAccent90, 0.68f) * 1.12f;
                c = elev01 < 0.45f ? Color.Lerp(low, mid, elev01 / 0.45f) : Color.Lerp(mid, high, (elev01 - 0.45f) / 0.55f);
                c = Color.Lerp(c, AlienAccent90 * 0.72f, Mathf.Clamp01(steep * 2.4f));
                c = Color.Lerp(c, AlienMain90 * 1.16f, (macro - 0.5f) * 0.28f);
                if (Mathf.Abs(dir.y) > 0.82f)
                    c = Color.Lerp(c, Color.Lerp(AlienAccent90, new Color(0.88f, 0.92f, 0.96f), 0.62f), Mathf.InverseLerp(0.82f, 0.96f, Mathf.Abs(dir.y)));

                // Only after 70% terraforming (Biosphere stage) do living biomes emerge — while keeping ~42% of the planet's unique alien tint!
                if (AlienTerra01_90 >= 0.70f && steep <= 0.22f)
                {
                    float bio01 = Mathf.InverseLerp(0.70f, 1.0f, AlienTerra01_90);
                    Color bio = BiomeInfo.GetColor(s.Biome);
                    Color uniqueBio = Color.Lerp(bio, Color.Lerp(AlienMain90, bio, 0.52f), 0.42f);
                    c = Color.Lerp(c, uniqueBio, bio01 * 0.78f);
                }
            }
            else
            {
                c = BiomeInfo.GetColor(s.Biome);
                float steep = 1f - Mathf.Clamp01(Vector3.Dot(normal, dir));
                bool cliffable = s.Biome != Biome.Snow && s.Biome != Biome.Beach;
                if (cliffable && steep > 0.16f) c = shadeNoise > 0.5f ? Cliff : CliffDark;
                else if (s.Biome == Biome.Grassland && s.Moisture > 0.5f) c = Color.Lerp(c, BiomeInfo.GetColor(Biome.Forest), 0.25f);
                else if (s.Biome == Biome.Grassland && s.TemperatureC > 20f) c = Color.Lerp(c, new Color(0.72f, 0.74f, 0.35f), 0.35f);
                // Stage 67: crisp localized tint for God-edited climate zones so Warm/Cool show ONLY inside the brush radius!
                float tShift = data.TemperatureShiftAt67(dir);
                if (tShift <= -3f && !cliffable || (tShift <= -4f && steep <= 0.25f))
                {
                    float cool01 = Mathf.Clamp01((-tShift - 2f) / 14f);
                    // Distinct cool glacier-blue tint (preserved across seasons so summer never erases localized Cool)
                    c = Color.Lerp(c, new Color(0.84f, 0.90f, 0.99f), cool01 * 0.85f);
                }
                else if (tShift >= 3f && steep <= 0.25f)
                {
                    float warm01 = Mathf.Clamp01((tShift - 2f) / 14f);
                    // Warm sunlit savanna/ochre hue (preserved even in winter so Warm stays visibly warm!)
                    c = Color.Lerp(c, new Color(0.76f, 0.68f, 0.34f), warm01 * 0.72f);
                }
            }
            return new Color(c.r * shade, c.g * shade, c.b * shade);
        }

        static void BuildChunk(Planet planet, PlanetData data, int ia, int ib, int ic, int region, int n)
        {
            var go = new GameObject("Region_" + region);
            go.transform.SetParent(planet.transform, false);
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            go.AddComponent<MeshCollider>();
            var chunk = go.AddComponent<PlanetChunk>();
            chunk.RegionIndex = region;
            chunk.Renderer = mr;
            chunk.CornerA = ia;
            chunk.CornerB = ib;
            chunk.CornerC = ic;
            chunk.Resolution = n;
            FillChunk(chunk, data);
            planet.AddChunk(chunk);
        }

        /// <summary>
        /// (Re)generates the terrain mesh of a chunk from the current PlanetData (including terrain edits):
        /// replaces the shared mesh of its MeshFilter and MeshCollider and its materials, destroys the old mesh.
        /// </summary>
        static void FillChunk(PlanetChunk chunk, PlanetData data)
        {
            int n = chunk.Resolution > 0 ? chunk.Resolution : data.Settings.ChunkResolution;
            var asset = BuildChunkMesh(data, chunk.CornerA, chunk.CornerB, chunk.CornerC, chunk.RegionIndex, n);
            var go = chunk.gameObject;

            var mf = go.GetComponent<MeshFilter>();
            if (mf == null) mf = go.AddComponent<MeshFilter>();
            Mesh old = mf.sharedMesh;
            mf.sharedMesh = asset.Mesh;

            if (chunk.Renderer == null) chunk.Renderer = go.GetComponent<MeshRenderer>();
            if (chunk.Renderer == null) chunk.Renderer = go.AddComponent<MeshRenderer>();
            // Stage 91: upgrade flat untextured planet submesh materials to our seamless painterly procedural terrain shader!
            var terrainMats = new Material[asset.Materials.Length];
            for (int mi = 0; mi < asset.Materials.Length; mi++)
            {
                var srcMat = asset.Materials[mi];
                Color c = (srcMat != null && srcMat.HasProperty("_BaseColor")) ? srcMat.GetColor("_BaseColor") : Color.gray;
                float sm = (srcMat != null && srcMat.HasProperty("_Smoothness")) ? srcMat.GetFloat("_Smoothness") : 0.08f;
                terrainMats[mi] = MaterialFactory.GetTerrain91(c, sm);
            }
            chunk.Renderer.sharedMaterials = terrainMats;
            // Stage 67: apply current seasonal tint synchronously right now so rebuilt chunks NEVER flash white or raw-colored!
            if (SeasonSystem.Instance != null) SeasonSystem.Instance.ApplyChunkImmediate67(chunk);

            var mc = go.GetComponent<MeshCollider>();
            if (mc == null) mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = null;               // force the collider to re-cook
            mc.sharedMesh = asset.Mesh;
            Planet.CollidersDirty = true;       // fix pack: ground queries see the new collider at once

            if (old != null && old != asset.Mesh)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(old);
                else UnityEngine.Object.DestroyImmediate(old);
            }
        }

        static AssetMesh BuildChunkMesh(PlanetData data, int ia, int ib, int ic, int region, int n)
        {
            var ico = Ico;
            int w = n + 1;
            var dirs = new Vector3[w * w];
            var radius = new float[w * w];
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n - i; j++)
                {
                    Vector3 d = GridDir(ia, ib, ic, i, j, n, ico);
                    dirs[i * w + j] = d;
                    radius[i * w + j] = data.Radius + data.ElevationAt(d);
                }

            var builder = new MeshBuilder();
            var colorIndex = new Dictionary<int, int>();

            void AddTri(int p, int q, int r)
            {
                Vector3 a = dirs[p] * radius[p], b = dirs[q] * radius[q], c = dirs[r] * radius[r];
                Vector3 nrm = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(nrm, a + b + c) < 0f) { Vector3 tmp = b; b = c; c = tmp; nrm = -nrm; }
                Vector3 centre = (dirs[p] + dirs[q] + dirs[r]).normalized;
                Color col = FaceColor(data, centre, nrm.normalized);
                Color32 c32 = col;
                int key = (c32.r << 16) | (c32.g << 8) | c32.b;
                if (!colorIndex.TryGetValue(key, out int idx))
                {
                    idx = builder.Col(col, 0.04f);
                    colorIndex[key] = idx;
                }
                builder.RawTri(a, b, c, idx);
            }

            for (int i = 0; i < n; i++)
                for (int j = 0; j < n - i; j++)
                {
                    AddTri(i * w + j, (i + 1) * w + j, i * w + j + 1);
                    if (i + j < n - 1) AddTri((i + 1) * w + j, (i + 1) * w + j + 1, i * w + j + 1);
                }

            return builder.Build("PlanetChunk_" + region);
        }

        /// <summary>
        /// Regenerates mesh + MeshCollider of every chunk whose icosahedron face can intersect the spherical cap
        /// (centre direction, radius in world units), then raises Planet.TerrainChanged.
        /// </summary>
        public static void RebuildRegions(Planet planet, Vector3 center, float radius)
        {
            if (planet == null || planet.Data == null) return;
            if (center.sqrMagnitude < 1e-12f) return;
            center.Normalize();
            var data = planet.Data;
            data.CommitEdits();   // Stage 29: new edits go into the per-area store first
            var chunks = planet.Chunks;
            for (int k = 0; k < chunks.Count; k++)
            {
                var chunk = chunks[k];
                if (chunk == null) continue;
                int n = chunk.Resolution > 0 ? chunk.Resolution : data.Settings.ChunkResolution;
                if (CapTouchesFace(chunk, center, radius, data.Radius, n)) FillChunk(chunk, data);
            }
            planet.RaiseTerrainChanged(center, radius);
        }

        /// <summary>Regenerates every chunk of the planet, then raises Planet.TerrainChanged with an infinite radius.</summary>
        public static void RebuildAll(Planet planet)
        {
            if (planet == null || planet.Data == null) return;
            planet.Data.CommitEdits();   // Stage 29
            var chunks = planet.Chunks;
            for (int k = 0; k < chunks.Count; k++)
                if (chunks[k] != null) FillChunk(chunks[k], planet.Data);
            planet.RaiseTerrainChanged(Vector3.up, float.PositiveInfinity);
        }

        /// <summary>Stage 90: async frame-spread rebuild (1 chunk per frame) so Warp Tunnel animates at 60 FPS with ZERO freeze!</summary>
        public static System.Collections.IEnumerator RebuildAllAsync90(Planet planet)
        {
            if (planet == null || planet.Data == null) yield break;
            planet.Data.CommitEdits();
            var chunks = planet.Chunks;
            for (int k = 0; k < chunks.Count; k++)
            {
                if (chunks[k] != null) FillChunk(chunks[k], planet.Data);
                yield return null;
            }
            planet.RaiseTerrainChanged(Vector3.up, float.PositiveInfinity);
        }

        /// <summary>
        /// Conservative test: the cap reaches the face if it is within the face's angular circumradius (plus a
        /// margin of two grid cells, because face colours and slopes use neighbouring samples) of the face centre,
        /// or reaches one of the 3 corners.
        /// </summary>
        static bool CapTouchesFace(PlanetChunk chunk, Vector3 center, float radius, float planetRadius, int n)
        {
            int count = Ico.Length;
            if (chunk.CornerA < 0 || chunk.CornerA >= count || chunk.CornerB < 0 || chunk.CornerB >= count ||
                chunk.CornerC < 0 || chunk.CornerC >= count) return true; // unknown face: rebuild to be safe
            Vector3 a = Ico[chunk.CornerA], b = Ico[chunk.CornerB], c = Ico[chunk.CornerC];
            float edgeAngle = SphericalMath.AngleRad(a, b);
            float margin = 2f * edgeAngle / Mathf.Max(1, n) + 0.01f;
            float reach = (float.IsInfinity(radius) ? Mathf.PI : Mathf.Max(0f, radius) / Mathf.Max(1e-3f, planetRadius)) + margin;
            if (SphericalMath.AngleRad(center, a) <= reach || SphericalMath.AngleRad(center, b) <= reach ||
                SphericalMath.AngleRad(center, c) <= reach) return true;
            Vector3 fc = (a + b + c).normalized;
            float circum = Mathf.Max(SphericalMath.AngleRad(fc, a), Mathf.Max(SphericalMath.AngleRad(fc, b), SphericalMath.AngleRad(fc, c)));
            return SphericalMath.AngleRad(center, fc) <= circum + reach;
        }

        /// <summary>Smooth-shaded geodesic sphere (ocean, atmosphere).</summary>
        public static Mesh BuildSphere(int n, float sphereRadius, string name)
        {
            var ico = IcoVertices();
            int w = n + 1;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            for (int f = 0; f < 20; f++)
            {
                int ia = Faces[f * 3], ib = Faces[f * 3 + 1], ic = Faces[f * 3 + 2];
                var map = new int[w * w];
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= n - i; j++)
                    {
                        Vector3 d = GridDir(ia, ib, ic, i, j, n, ico);
                        map[i * w + j] = verts.Count;
                        verts.Add(d * sphereRadius);
                        normals.Add(d);
                    }
                void Tri(int p, int q, int r)
                {
                    Vector3 a = verts[map[p]], b = verts[map[q]], c = verts[map[r]];
                    if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f) { tris.Add(map[p]); tris.Add(map[r]); tris.Add(map[q]); }
                    else { tris.Add(map[p]); tris.Add(map[q]); tris.Add(map[r]); }
                }
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n - i; j++)
                    {
                        Tri(i * w + j, (i + 1) * w + j, i * w + j + 1);
                        if (i + j < n - 1) Tri((i + 1) * w + j, (i + 1) * w + j + 1, i * w + j + 1);
                    }
            }
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
